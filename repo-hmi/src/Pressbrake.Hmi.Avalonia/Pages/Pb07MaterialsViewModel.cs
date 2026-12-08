using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record MaterialCellEditTicket(string TicketId, string MaterialId, long MaterialRevision, string SelectedMaterialId, long LibraryVersion, string FieldId) { public bool Consumed { get; internal set; } }
public sealed record MaterialDeleteTicket(string TicketId, string MaterialId, long MaterialRevision, long LibraryVersion, string ReferenceSig) { public bool Consumed { get; internal set; } }

public sealed class Pb07MaterialsViewModel : IDisposable
{
    private const decimal NormOne = 1.000000000000000000000000000000000m;
    private long _txSeq;

    public Pb07MaterialsViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        if (Shell.Materials.HasExplicitSelection) SelectedMaterialId = Shell.Materials.LastSelectedMaterialId is { } id && Shell.Materials.GetMaterial(id) is not null ? id : null;
        else { SelectedMaterialId = Rows.FirstOrDefault()?.MaterialId; if (SelectedMaterialId is not null) Shell.Materials.SetLastSelectedMaterialId(SelectedMaterialId); }
    }

    public KioskShellViewModel Shell { get; }
    public string? SelectedMaterialId { get; private set; }
    public MaterialRecord? SelectedMaterial => Shell.Materials.GetMaterial(SelectedMaterialId);
    public IReadOnlyList<MaterialRecord> Rows => Shell.Materials.GetMaterials();
    public bool IsEmptyState => Rows.Count == 0; public bool IsAddDialogOpen { get; private set; }
    public MaterialCellEditTicket? ActiveCellTicket { get; private set; } public MaterialDeleteTicket? ActiveDeleteTicket { get; private set; }
    public string CellBufferText { get; private set; } = string.Empty; public bool IsImeComposing { get; private set; }
    public bool HasActiveSubModal => IsAddDialogOpen || ActiveCellTicket is not null || ActiveDeleteTicket is not null;
    public string? BlockedReferenceSummary { get; private set; } public string? LastErrorCode { get; private set; }
    public string SelectedRowSummaryText => SelectedMaterial is { } m ? $"{m.Name} | K:{Fmt(m.KFactor)} | σ:{Fmt(m.NominalUtsMpa)} N/mm² | t:{Fmt(m.DefaultThicknessMm)} [{Fmt(m.MinThicknessMm)}..{Fmt(m.MaxThicknessMm)}] mm | r{m.Revision} | {m.DatasetKind}" : "—";

    public bool SelectMaterial(string materialId) => ActiveDeleteTicket is not null ? Fail("MODAL_OPEN") : Shell.Materials.GetMaterial(materialId) is null ? Fail("MATERIAL_NOT_FOUND") : SetSel(materialId) && Ok();
    private bool SetSel(string? id) { SelectedMaterialId = id; Shell.Materials.SetLastSelectedMaterialId(id); return true; }
    public bool OpenAddDialog(string initialName = "") { if (ActiveDeleteTicket is not null) return Fail("MODAL_OPEN"); if (CheckSetupGates() is { } g) return Fail(g); CancelCellEdit(); IsAddDialogOpen = true; CellBufferText = initialName ?? string.Empty; return Ok(); }

    public bool AddMaterial(string rawName) => ActiveDeleteTicket is not null ? Fail("MODAL_OPEN") : CheckSetupGates() is { } g ? Fail(g) : !MaterialLibraryStore.TryNormalizeMaterialName(rawName, out string norm) ? Fail("INVALID_MATERIAL_NAME") : Shell.Materials.HasDuplicateName(norm) ? Fail("DUPLICATE_MATERIAL_NAME") : AddNormalized(norm);
    private bool AddNormalized(string norm) { string id = Shell.Materials.NextMaterialId(); IsAddDialogOpen = false; Shell.Materials.UpsertMaterial(new(id, norm, 1, null, null, null, null, null, null, true, false, "OPERATOR_CUSTOM_UNVERIFIED"), "ADD", null); return SetSel(id) && Ok(); }

    public async Task<bool> CloneToCustomAsync(string rawName, CancellationToken ct = default)
    {
        if (ActiveDeleteTicket is not null) return Fail("MODAL_OPEN");
        if (CheckSetupGates() is { } g) return Fail(g);
        if (SelectedMaterial is not { } src) return Fail("NO_SELECTION");
        if (!MaterialLibraryStore.TryNormalizeMaterialName(rawName, out string norm)) return Fail("INVALID_MATERIAL_NAME");
        if (Shell.Materials.HasDuplicateName(norm)) return Fail("DUPLICATE_MATERIAL_NAME");
        string id = Shell.Materials.NextMaterialId();
        var cand = new MaterialRecord(id, norm, 1, src.KFactor, src.NominalUtsMpa, src.EModulusGpa, src.DefaultThicknessMm, src.MinThicknessMm, src.MaxThicknessMm, true, false, "OPERATOR_CUSTOM_UNVERIFIED", $"{src.MaterialId}@r{src.Revision}");
        return await CommitMaterialRecordAsync(cand, "CLONE", null, ct) && SetSel(id);
    }

    public bool BeginCellEdit(string materialId, string fieldId)
    {
        if (ActiveDeleteTicket is not null) return Fail("MODAL_OPEN");
        if (CheckSetupGates() is { } g) return Fail(g);
        if (Shell.Materials.GetMaterial(materialId) is not { } m) return Fail("MATERIAL_NOT_FOUND");
        if (m.IsSystemDefault) return Fail("SYSTEM_MATERIAL_PROTECTED");
        if (fieldId is not ("Name" or "KFactor" or "NominalUtsMpa" or "EModulusGpa" or "DefaultThicknessMm" or "MinThicknessMm" or "MaxThicknessMm")) return Fail("INVALID_FIELD");
        IsAddDialogOpen = false; SetSel(materialId); IsImeComposing = false;
        CellBufferText = fieldId == "Name" ? m.Name : (GetNumField(m, fieldId) is double dv ? ((decimal)dv / NormOne).ToString(CultureInfo.InvariantCulture) : string.Empty);
        ActiveCellTicket = new($"mcell-{++_txSeq:D4}", m.MaterialId, m.Revision, m.MaterialId, Shell.Materials.LibraryVersion, fieldId); return Ok();
    }

    public void SetCellBuffer(string rawText, bool imeComposing = false) { CellBufferText = rawText ?? string.Empty; IsImeComposing = imeComposing; Shell.RaiseShellChanged(); }
    public Task<bool> TryConfirmOnEnterAsync(CancellationToken ct = default) => IsImeComposing ? Task.FromResult(false) : IsAddDialogOpen ? Task.FromResult(AddMaterial(CellBufferText)) : CommitCellEditAsync(null, ct);
    public void CancelCellEdit() { ActiveCellTicket = null; IsAddDialogOpen = false; CellBufferText = string.Empty; IsImeComposing = false; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public async Task<bool> CommitCellEditAsync(string? rawOverride = null, CancellationToken ct = default)
    {
        if (rawOverride is not null) CellBufferText = rawOverride;
        if (ActiveCellTicket is not { Consumed: false } t) return Fail("CELL_TICKET_CONSUMED");
        if (CheckSetupGates() is { } g) return Fail(g);
        if (SelectedMaterialId != t.SelectedMaterialId || Shell.Materials.LibraryVersion != t.LibraryVersion || Shell.Materials.GetMaterial(t.MaterialId) is not { } cur || cur.Revision != t.MaterialRevision) return Fail("MATERIAL_TICKET_STALE");
        if (cur.IsSystemDefault) return Fail("SYSTEM_MATERIAL_PROTECTED");
        MaterialRecord cand;
        if (t.FieldId == "Name")
        {
            if (!MaterialLibraryStore.TryNormalizeMaterialName(CellBufferText, out string norm)) return Fail("INVALID_MATERIAL_NAME");
            if (Shell.Materials.HasDuplicateName(norm, cur.MaterialId)) return Fail("DUPLICATE_MATERIAL_NAME");
            if (string.Equals(cur.Name, norm, StringComparison.Ordinal)) { t.Consumed = true; CancelCellEdit(); return true; }
            cand = cur with { Name = norm };
        }
        else
        {
            if (!MaterialLibraryStore.TryParseCanonicalDecimal(CellBufferText, false, false, out decimal? dec, out double? val)) return Fail("INVALID_NUMERIC_VALUE");
            double? oldVal = GetNumField(cur, t.FieldId);
            if ((!dec.HasValue && !oldVal.HasValue) || (dec.HasValue && oldVal.HasValue && dec.Value == (decimal)oldVal.Value / NormOne)) { t.Consumed = true; CancelCellEdit(); return true; }
            cand = WithNumField(cur, t.FieldId, val);
            if (!MaterialLibraryStore.ValidateThicknessBounds(cand.MinThicknessMm, cand.DefaultThicknessMm, cand.MaxThicknessMm)) return Fail("THICKNESS_RANGE_INVALID");
        }
        if (!await CommitMaterialRecordAsync(cand with { Revision = cur.Revision + 1, DatasetKind = "OPERATOR_CUSTOM_UNVERIFIED" }, "EDIT", cur, ct)) return false;
        t.Consumed = true; CancelCellEdit(); return true;
    }

    private async Task<bool> CommitMaterialRecordAsync(MaterialRecord cand, string action, MaterialRecord? beforeSnap, CancellationToken ct)
    {
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            long rev = cand.Revision;
            if (cand.NominalUtsMpa is > 0 && cand.EModulusGpa is > 0 && cand.KFactor is > 0)
            {
                var res = await Shell.IpcClient.SendCommandAsync("SaveMaterial", JsonSerializer.Serialize(new MaterialDto(cand.MaterialId, cand.Name, rev, cand.NominalUtsMpa.Value, cand.EModulusGpa.Value, cand.KFactor.Value, true, "OPERATOR_CUSTOM_UNVERIFIED"), ContractJson.DefaultOptions), ct: ct);
                if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "SAVE_MATERIAL_REJECTED");
                rev = Math.Max(rev, Shell.LatestSnapshot?.Materials.FirstOrDefault(x => x.MaterialId == cand.MaterialId)?.Revision ?? 0L);
            }
            Shell.Materials.UpsertMaterial(cand with { Revision = rev }, action, beforeSnap); return Ok();
        }
        finally { Shell.EndIpcBusy(); }
    }

    public bool PreviewDeleteSelected() => CheckSetupGates() is { } g ? Fail(g) : SelectedMaterial is not { } m ? Fail("NO_SELECTION") : m.IsSystemDefault ? Fail("SYSTEM_MATERIAL_PROTECTED") : !Shell.Materials.IsReferenceIndexComplete ? Fail("REFERENCE_INDEX_INCOMPLETE") : StageDelete(m);
    private bool StageDelete(MaterialRecord m) { var refs = Shell.Materials.FindMaterialReferences(m.MaterialId, Shell); if (refs.Count > 0) { BlockedReferenceSummary = string.Join(", ", refs); return Fail("MATERIAL_IN_USE_DELETE_BLOCKED"); } BlockedReferenceSummary = null; ActiveDeleteTicket = new($"mdel-{++_txSeq:D4}", m.MaterialId, m.Revision, Shell.Materials.LibraryVersion, ReferenceSig()); return Ok(); }
    public bool ConfirmDeleteSelected() { if (ActiveDeleteTicket is not { Consumed: false } t) return Fail("NO_DELETE_TICKET"); if (CheckSetupGates() is { } g) return Fail(g); if (ReferenceSig() != t.ReferenceSig) return Fail("DELETE_TICKET_STALE"); if (!Shell.Materials.TryDeleteMaterial(t.MaterialId, t.MaterialRevision, t.LibraryVersion, Shell, out string? summary, out string? err)) { BlockedReferenceSummary = summary; return Fail(err!); } t.Consumed = true; ActiveDeleteTicket = null; return SetSel(Rows.FirstOrDefault()?.MaterialId) && Ok(); }

    public void CancelDelete() { ActiveDeleteTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public void CancelActiveSubModal() { if (ActiveDeleteTicket is not null) CancelDelete(); else CancelCellEdit(); }
    public bool OpenCustomEditor() => ActiveDeleteTicket is not null || IsAddDialogOpen ? Fail("MODAL_OPEN") : SelectedMaterial is not { } m ? Fail("NO_SELECTION") : ClearCellAndOpenCustom(m.MaterialId);
    private bool ClearCellAndOpenCustom(string matId) { CancelCellEdit(); Shell.Materials.SetLastSelectedMaterialId(matId); return Shell.NavigateTo("PB07-CUSTOM", new Pb07CustomViewModel(Shell, matId)); }
    public bool NavigateBack() { if (ActiveDeleteTicket is not null || IsAddDialogOpen) return Fail("MODAL_OPEN"); CancelCellEdit(); return Shell.ReturnToCaller(Shell.CreatePageViewModel); }

    private string ReferenceSig() => $"{Shell.Materials.ReferenceVersion}:{Shell.Tools.IndexRevision}:{Shell.LatestSnapshot?.SnapshotRevision}:{Shell.Catalog.CatalogRevision}:{Shell.WorkingPart?.PartId}:{Shell.WorkingPart?.InputRevision}";
    private static double? GetNumField(MaterialRecord m, string f) => f switch { "KFactor" => m.KFactor, "NominalUtsMpa" => m.NominalUtsMpa, "EModulusGpa" => m.EModulusGpa, "DefaultThicknessMm" => m.DefaultThicknessMm, "MinThicknessMm" => m.MinThicknessMm, "MaxThicknessMm" => m.MaxThicknessMm, _ => null };
    private static MaterialRecord WithNumField(MaterialRecord m, string f, double? v) => f switch { "KFactor" => m with { KFactor = v }, "NominalUtsMpa" => m with { NominalUtsMpa = v }, "EModulusGpa" => m with { EModulusGpa = v }, "DefaultThicknessMm" => m with { DefaultThicknessMm = v }, "MinThicknessMm" => m with { MinThicknessMm = v }, "MaxThicknessMm" => m with { MaxThicknessMm = v }, _ => m };
    private static string Fmt(double? v) => v.HasValue ? v.Value.ToString("0.####", CultureInfo.InvariantCulture) : "—";
    private string? CheckSetupGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? "ROLE_FORBIDDEN" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}
