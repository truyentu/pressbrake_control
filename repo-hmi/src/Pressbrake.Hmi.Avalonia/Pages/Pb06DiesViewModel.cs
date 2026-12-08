using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed class DieEditorBuffer
{
    public string? SourceDieId { get; set; } public bool IsUnnamedNew { get; set; } public string Name { get; set; } = string.Empty;
    public double? VOpeningMm { get; set; } public double? VeOemMm { get; set; } public double? BracketRawMm { get; set; }
    public string OpeningConvention { get; set; } = "UNVERIFIED"; public bool OpeningMappingConfirmed => false;
    public double? AngleDeg { get; set; } public double? HeightMm { get; set; } public double? RadiusMm { get; set; } public string Orientation { get; set; } = "NORMAL";
    public double? Angle1Deg { get; set; } public double? Load1TonPerMeter { get; set; } public double? Angle2Deg { get; set; } public double? Load2TonPerMeter { get; set; } public double? MaxLoadTonPerMeter { get; set; }
    public double?[] RawDieL { get; } = new double?[9];
    public double? SafetyXsMm { get; set; } public double? SafetyRsMm { get; set; } public double? RetractZoneMm { get; set; }
}

public sealed class Pb06DiesViewModel(KioskShellViewModel shell) : ToolWorkflowBase(shell, isPunch: false)
{
    private static readonly IReadOnlyList<string> OutMReadOnly = ["—", "—", "—", "—"];

    public DieRecord? Candidate => Shell.Tools.GetDie(CandidateId);
    public DieEditorBuffer Buffer { get; } = new();
    public string HemmingOpeningText => "— mm"; public string HemmingReferenceText => "— mm";
    public IReadOnlyList<string> OutMDie1To4ReadOnly => OutMReadOnly;
    public bool BottomingGated => true; protected override int MaxNameCodePoints => 64;
    protected override string BufferSig() => $"{Buffer.VOpeningMm}|{Buffer.VeOemMm}|{Buffer.BracketRawMm}|{Buffer.OpeningConvention}|{Buffer.AngleDeg}|{Buffer.HeightMm}|{Buffer.RadiusMm}|{Buffer.Orientation}|{Buffer.Angle1Deg}|{Buffer.Load1TonPerMeter}|{Buffer.Angle2Deg}|{Buffer.Load2TonPerMeter}|{Buffer.MaxLoadTonPerMeter}|{string.Join(',', Buffer.RawDieL)}|{Buffer.SafetyXsMm}|{Buffer.SafetyRsMm}|{Buffer.RetractZoneMm}";
    public string HeaderTitleText => Shell.Tools.GetDies().Count == 0 ? "???" : Candidate is { } c ? c.Name : "MISSING-DIE";
    public string MaxLoadDisplayText => (IsEditing ? (!Buffer.Angle1Deg.HasValue && !Buffer.Angle2Deg.HasValue ? (Buffer.Load1TonPerMeter ?? Buffer.MaxLoadTonPerMeter) : null) : Candidate?.MaxLoadTonPerMeter) is double v ? $"{v.ToString("0.0", CultureInfo.InvariantCulture)} ton/m" : "TOOL_LIMIT_UNKNOWN";
    public string GeometrySummaryText => Candidate is { } c ? $"V:{Fmt(c.VOpeningMm)} Ve:{Fmt(c.VeOemMm)} ({Fmt(c.BracketRawMm)}) Conv:{c.OpeningConvention} α:{Fmt(c.AngleDeg)}° H:{Fmt(c.HeightMm)} R:{Fmt(c.RadiusMm)} r{c.Revision} [{c.Provenance}]" : "V:— Ve:— (—) Conv:— α:— H:— R:—";

    protected override IReadOnlyList<(string Id, string Name, long Rev)> ToolCatalog() => Shell.Tools.GetDies().Select(d => (d.DieId, d.Name, d.Revision)).ToArray();
    protected override bool HasTool(string id) => Shell.Tools.GetDie(id) is not null;
    protected override bool ConfirmUseSubModal() => ConfirmUseAndReturn();
    public bool SetOpeningConvention(string convention) { if (!IsEditing || convention is not ("UNVERIFIED" or "WILA_V" or "OEM_VE")) return Fail("INVALID_OPENING_CONVENTION"); Buffer.OpeningConvention = convention; IsEditorDirty = true; return Ok(); }
    public bool SetRawDieL(int oneBasedIdx, double? value) { if (!IsEditing || oneBasedIdx is < 1 or > 9 || (value.HasValue && !double.IsFinite(value.Value))) return Fail("INVALID_DIE_L_DIMENSION"); Buffer.RawDieL[oneBasedIdx - 1] = value; IsEditorDirty = true; return Ok(); }
    public bool FlipOrientationInEditor() { if (IsMorePage) return Fail("MORE_PAGE_ORIENTATION_FORBIDDEN"); if (!IsEditing) return Fail("NOT_EDITING"); Buffer.Orientation = Buffer.Orientation == "NORMAL" ? "INVERTED" : "NORMAL"; IsEditorDirty = true; return Ok(); }
    public DieRawLoadQueryResult QueryCandidateRawLoad(double queryAngleDeg) => IsEditing ? ToolLibraryStore.EvaluateDieRawLoad(Buffer.Angle1Deg, Buffer.Load1TonPerMeter, Buffer.Angle2Deg, Buffer.Load2TonPerMeter, !Buffer.Angle1Deg.HasValue && !Buffer.Angle2Deg.HasValue ? Buffer.MaxLoadTonPerMeter : null, queryAngleDeg) : CandidateId is null ? new(!double.IsFinite(queryAngleDeg) || queryAngleDeg <= 0 || queryAngleDeg >= 180 ? "INVALID_ANGLE" : "NO_DATA", null, null) : Shell.Tools.QueryDieRawLoad(CandidateId, queryAngleDeg);
    public override bool NavigateBack() { if (HasActiveSubModal || IsDirtyGuardOpen) return Fail("MODAL_OPEN"); if (IsMorePage) { IsMorePage = false; return Ok(); } if (IsEditorDirty) return Guard("BACK"); if (Candidate is { } c && CallerBend is { } cb && (c.DieId != cb.DieId || c.Revision != cb.DieToolRevision)) { PinnedUseTool = (c.DieId, c.Revision); IsUseConfirmOpen = true; Shell.RaiseShellChanged(); return false; } return Shell.ReturnToCaller(Shell.CreatePageViewModel); }

    public bool ConfirmUseAndReturn() { if (!IsUseConfirmOpen || Candidate is not { } c || PinnedUseTool != (c.DieId, c.Revision)) return Fail("NO_CANDIDATE_TOOL"); if (!c.GeometryUsable) return Fail("TOOL_GEOMETRY_NOT_USABLE"); if (CheckOperatorGates() is { } g) return Fail(g); if (!IsCallerPinFresh() || Shell.WorkingPart is not { } wp || CallerBend is not { IsLocked: false } b) return Fail("CALLER_BEND_INVALID"); b.DieId = c.DieId; b.DieToolRevision = c.Revision; b.ApplyScopedInvalidation(); wp.SyncPartTools(Shell.Tools); wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.Tools.SetLastUsedDie(c.DieId); Shell.SyncWorkflowPartCommit(); RefreshCallerPin(); IsUseConfirmOpen = false; PinnedUseTool = null; return Shell.ReturnToCaller(Shell.CreatePageViewModel); }
    public void CancelUseConfirm() { IsUseConfirmOpen = false; PinnedUseTool = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public void CancelUseModal() => CancelUseConfirm();
    public bool DiscardCandidateAndReturn() { IsUseConfirmOpen = false; PinnedUseTool = null; return Shell.ReturnToCaller(Shell.CreatePageViewModel); }

    protected override void LoadBufferFromCandidate(bool createEmpty)
    {
        var c = createEmpty ? null : Candidate; PinnedEditRevision = c?.Revision ?? 0;
        Buffer.SourceDieId = c?.DieId; Buffer.IsUnnamedNew = c is null; Buffer.Name = c?.Name ?? string.Empty;
        Buffer.VOpeningMm = c?.VOpeningMm; Buffer.VeOemMm = c?.VeOemMm; Buffer.BracketRawMm = c?.BracketRawMm; Buffer.OpeningConvention = c?.OpeningConvention ?? "UNVERIFIED";
        Buffer.AngleDeg = c?.AngleDeg; Buffer.HeightMm = c?.HeightMm; Buffer.RadiusMm = c?.RadiusMm; Buffer.Orientation = c?.Orientation ?? "NORMAL";
        Buffer.Angle1Deg = c?.Angle1Deg; Buffer.Load1TonPerMeter = c is null ? null : (c.Angle1Deg.HasValue || c.Angle2Deg.HasValue ? c.Load1TonPerMeter : c.Load1TonPerMeter ?? c.MaxLoadTonPerMeter);
        Buffer.Angle2Deg = c?.Angle2Deg; Buffer.Load2TonPerMeter = c?.Load2TonPerMeter; Buffer.MaxLoadTonPerMeter = null;
        Array.Clear(Buffer.RawDieL); if (c is not null) for (int i = 0; i < Math.Min(9, c.RawDieL.Count); i++) Buffer.RawDieL[i] = c.RawDieL[i];
        Buffer.SafetyXsMm = c?.SafetyXsMm; Buffer.SafetyRsMm = c?.SafetyRsMm; Buffer.RetractZoneMm = c?.RetractZoneMm;
    }

    protected override bool ValidateAndCommitSaveAsync(string? targetId, string? targetName, long baseRev, bool isSaveAs, out Task<bool> task)
    {
        task = Task.FromResult(false);
        if (!ChkMin(Buffer.VOpeningMm, 0, true) || !ChkMin(Buffer.VeOemMm, 0, true) || !ChkMin(Buffer.BracketRawMm, 0, true) || !ChkRange(Buffer.AngleDeg, 0, 180, true) || !ChkMin(Buffer.HeightMm, 0, true) || !ChkMin(Buffer.RadiusMm, 0, false) || !ChkRange(Buffer.Angle1Deg, 0, 180, true) || !ChkMin(Buffer.Load1TonPerMeter, 0, true) || !ChkRange(Buffer.Angle2Deg, 0, 180, true) || !ChkMin(Buffer.Load2TonPerMeter, 0, true) || !ChkMin(Buffer.MaxLoadTonPerMeter, 0, true) || !ChkMin(Buffer.SafetyXsMm, 0, false) || !ChkMin(Buffer.SafetyRsMm, 0, false) || !ChkMin(Buffer.RetractZoneMm, 0, false) || Buffer.RawDieL.Any(x => x.HasValue && !double.IsFinite(x.Value)))
            return Fail("INVALID_DIE_METADATA");
        if (Buffer.Angle1Deg.HasValue && !Buffer.Load1TonPerMeter.HasValue) return Fail("DIE_LOAD_ROW1_INCOMPLETE");
        if ((Buffer.Angle2Deg.HasValue || Buffer.Load2TonPerMeter.HasValue) && (!Buffer.Angle1Deg.HasValue || !Buffer.Load1TonPerMeter.HasValue || !Buffer.Angle2Deg.HasValue || !Buffer.Load2TonPerMeter.HasValue || Math.Abs(Math.Round(Buffer.Angle1Deg.Value, 4) - Math.Round(Buffer.Angle2Deg.Value, 4)) <= 1e-6))
            return Fail("DIE_LOAD_ROW2_INVALID");
        task = CommitDieAsync(targetId ?? Shell.Tools.NextToolId(false), targetName!, baseRev, isSaveAs); return true;
    }

    private async Task<bool> CommitDieAsync(string id, string name, long baseRev, bool isSaveAs)
    {
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            var beforeRec = Shell.Tools.GetDie(id); var srcRec = Shell.Tools.GetDie(Buffer.SourceDieId);
            string prov = isSaveAs || IsEditorDirty || srcRec is null ? "OPERATOR_INPUT_UNVERIFIED" : srcRec.Provenance;
            bool usable = Buffer.VOpeningMm is > 0 && Buffer.HeightMm is > 0 && Buffer.RadiusMm.HasValue && Buffer.AngleDeg.HasValue;
            long nextRev = baseRev + 1; double? effLoad = !Buffer.Angle1Deg.HasValue && !Buffer.Angle2Deg.HasValue ? (Buffer.Load1TonPerMeter ?? Buffer.MaxLoadTonPerMeter) : null;
            if (usable) { var dto = new DieDto(id, name, nextRev, Buffer.VOpeningMm!.Value, Buffer.HeightMm!.Value, Buffer.RadiusMm!.Value, Buffer.AngleDeg!.Value, effLoad, true, prov); var res = await Shell.IpcClient.SendCommandAsync("SaveDie", JsonSerializer.Serialize(dto, ContractJson.DefaultOptions)); if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "SAVE_DIE_REJECTED"); nextRev = Math.Max(nextRev, Shell.LatestSnapshot?.Dies.FirstOrDefault(d => d.DieId == id)?.Revision ?? 0); }
            Shell.Tools.UpsertDie(new(id, name, nextRev, Buffer.VOpeningMm, Buffer.VeOemMm, Buffer.BracketRawMm, Buffer.OpeningConvention, false, Buffer.AngleDeg, Buffer.HeightMm, Buffer.RadiusMm, Buffer.Orientation, Buffer.Angle1Deg, Buffer.Load1TonPerMeter, Buffer.Angle2Deg, Buffer.Load2TonPerMeter, effLoad, Buffer.RawDieL.ToArray(), Buffer.SafetyXsMm, Buffer.SafetyRsMm, Buffer.RetractZoneMm, usable, prov, Buffer.SourceDieId is null ? null : $"{Buffer.SourceDieId}@r{PinnedEditRevision}", srcRec?.ReferenceEvidence), isSaveAs ? "SAVE_AS" : "SAVE", beforeRec);
            CandidateId = id; PinnedEditRevision = nextRev; SyncCleanSig(); IsEditorDirty = false; IsEditing = false; CompletePendingDirtyIntentAfterSave(); return Ok();
        }
        finally { Shell.EndIpcBusy(); }
    }

    protected override void CommitDxfDraftRecord(string id, string normName) => Shell.Tools.UpsertDie(new(id, normName, 1, null, null, null, "UNVERIFIED", false, null, null, null, "NORMAL", null, null, null, null, null, new double?[9], null, null, null, false, "DXF_RECEIPT_FIXTURE_UNVERIFIED"), "IMPORT_DXF", null);
}
