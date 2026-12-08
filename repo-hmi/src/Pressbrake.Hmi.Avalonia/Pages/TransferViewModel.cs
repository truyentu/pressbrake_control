using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record TransferZoneFileRow(string FileName, long SizeBytes);
public sealed record TransferPackageItemRow(string Key, string Kind, string SourceId, string Name, long Revision, string? Profile, string Path, long SizeBytes, string Sha256Hex, IReadOnlyList<string> Deps);
public sealed record TransferPackageEntryRow(string Path, string PayloadJson);
public sealed record TransferConflictDecision(int Action, string? NewName = null);
public sealed record TransferImportReceiptRow(string SourceKey, string? LocalId, string Action);
public sealed record TransferStagedTicket(string TicketId, string Direction, TransferZoneKind Zone, string TargetName, string Comment, bool IncludeDepsConsent, IReadOnlyList<string> Keys, IReadOnlyDictionary<string, TransferConflictDecision> Decisions, long SnapshotRev, string ProfileCode, UserRole Role, string? BootId, string SessionEpoch);

public sealed class TransferViewModel : IDisposable
{
    private static readonly JsonSerializerOptions WireJson = new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };
    private static readonly IReadOnlyList<string> RestrictedList = ["parameters", "backups", "logs", "traces", "offline-full"];
    private sealed record InspectedPkgWire(TransferManifestDto Manifest, string Unit, string Profile, string Purpose, string Comment, IReadOnlyList<TransferPackageItemRow> Items, IReadOnlyList<TransferPackageEntryRow> Entries);
    private readonly HashSet<string> _exportKeys = new(StringComparer.Ordinal), _importKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _actions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _renameRaw = new(StringComparer.Ordinal), _entryJsonByKey = new(StringComparer.Ordinal);
    private readonly string? _callerPartId, _callerSig;
    private readonly long _callerInputRev;
    private readonly string _callerProfile;
    private UserRole _lastRole;
    private long _ticketSeq;
    private bool _disposed;

    public TransferViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _callerPartId = Shell.WorkingPart?.PartId; _callerInputRev = Shell.WorkingPart?.InputRevision ?? 0; _callerSig = Shell.WorkingPart?.ComputeSignature(); _callerProfile = Shell.CurrentProfileCode; _lastRole = Shell.CurrentRole;
        if (Shell.IsPartDirty) LastErrorCode = "DIRTY_OWNER_BLOCKED";
        Shell.PropertyChanged += OnShellChanged;
    }

    public KioskShellViewModel Shell { get; }
    public string Direction { get; private set; } = "EXPORT";
    public TransferZoneKind SelectedZone { get; private set; } = TransferZoneKind.Local;
    public string ZoneDisplayAlias => SelectedZone switch { TransferZoneKind.Usb => "USB", TransferZoneKind.SmbLan2 => "SMB_LAN2", _ => "NC" };
    public IReadOnlyList<string> RestrictedGroups => RestrictedList;
    public IReadOnlyList<string> AvailableExportKeys => Shell.LatestSnapshot is not { } s ? [] : s.Parts.Select(p => $"PART_{p.PartId}").Concat(s.Punches.Select(p => $"PUNCH_{p.PunchId}")).Concat(s.Dies.Select(d => $"DIE_{d.DieId}")).Concat(s.Materials.Select(m => $"MATERIAL_{m.MaterialId}")).ToArray();
    public IReadOnlyCollection<string> SelectedExportKeys => _exportKeys.ToArray();
    public bool IncludeDependenciesConsent { get; set; }
    public string PackageNameRaw { get; set; } = string.Empty; public string CommentRaw { get; set; } = string.Empty;
    public IReadOnlyList<TransferZoneFileRow> ZoneFiles { get; private set; } = []; public string? SelectedFileName { get; private set; }
    public TransferManifestDto? InspectedManifest { get; private set; } public string? InspectedComment { get; private set; }
    public IReadOnlyList<TransferPackageItemRow> InspectedItems { get; private set; } = [];
    public IReadOnlyCollection<string> SelectedImportKeys => _importKeys.ToArray();
    public IReadOnlyDictionary<string, TransferConflictDecision> ConflictDecisions => InspectedItems.ToDictionary(i => i.Key, i => new TransferConflictDecision(GetAction(i.Key), _renameRaw.GetValueOrDefault(i.Key)), StringComparer.Ordinal);
    public TransferStagedTicket? StagedTicket { get; private set; }
    public string Phase { get; private set; } = "IDLE";
    public bool IsStagingOrCommitting => Phase is "STAGING" or "COMMITTING";
    public bool IsDirty => PackageNameRaw.Length > 0 || CommentRaw.Length > 0 || _exportKeys.Count > 0 || InspectedManifest is not null;
    public bool IsBusyOrDirty => IsStagingOrCommitting || IsDirty;
    public string? LastSha256Badge { get; private set; } public TransferManifestDto? LastExportManifest { get; private set; }
    public IReadOnlyList<TransferImportReceiptRow> LastReceipts { get; private set; } = [];
    public string DxfToolKind { get; set; } = "PUNCH"; public string DxfToolIdRaw { get; set; } = string.Empty; public string DxfToolNameRaw { get; set; } = string.Empty;
    public string DxfVOpeningRaw { get; set; } = "24.0"; public string DxfRadiusRaw { get; set; } = "1.0"; public string DxfAngleRaw { get; set; } = "86.0";
    public string? LastImportedDxfToolId { get; private set; } public string? LastErrorCode { get; private set; }

    public int GetAction(string key) => _actions.GetValueOrDefault(key, 0);
    public string GetRenameRaw(string key) => _renameRaw.GetValueOrDefault(key, string.Empty);
    public void SetRenameRaw(string key, string? raw) { if (!IsStagingOrCommitting && InspectedItems.Any(i => i.Key == key)) { _renameRaw[key] = raw ?? string.Empty; StagedTicket = null; if (Phase == "STAGING") Phase = "IDLE"; } }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        var role = Shell.CurrentRole; if (role == _lastRole) return; _lastRole = role;
        if (role == UserRole.Operator && SelectedZone == TransferZoneKind.SmbLan2) { ZoneFiles = []; SelectedFileName = null; ClearInspected(); if (!IsStagingOrCommitting) Phase = "IDLE"; LastErrorCode = IpcProtocolV1.AuthRoleForbiddenCode; }
        else if (role == UserRole.Operator && InspectedItems.Count > 0 && !IsStagingOrCommitting) { foreach (var it in InspectedItems.Where(i => i.Kind != "part")) { _importKeys.Remove(it.Key); if (GetAction(it.Key) == 1) _actions[it.Key] = 0; } StagedTicket = null; }
    }

    public bool SetDirection(string dir) { if (IsStagingOrCommitting) return Fail("MODAL_OPEN"); if (dir is not ("EXPORT" or "IMPORT")) return Fail("INVALID_TRANSFER_DIRECTION"); Direction = dir; SelectedFileName = null; _exportKeys.Clear(); ClearInspected(); LastExportManifest = null; LastReceipts = []; LastSha256Badge = null; Phase = "IDLE"; return Ok(); }
    public bool SelectZone(TransferZoneKind z) { if (IsStagingOrCommitting) return Fail("MODAL_OPEN"); if (z is not (TransferZoneKind.Local or TransferZoneKind.Usb or TransferZoneKind.SmbLan2)) return Fail("INVALID_TRANSFER_ZONE"); if (z == TransferZoneKind.SmbLan2 && Shell.CurrentRole is not (UserRole.Setup or UserRole.Service)) return Fail(IpcProtocolV1.AuthRoleForbiddenCode); SelectedZone = z; ZoneFiles = []; SelectedFileName = null; ClearInspected(); Phase = "IDLE"; return Ok(); }
    public bool TapRestrictedGroup(string group) => Fail("RESTRICTED_GROUP_FORBIDDEN");
    public bool ToggleExportKey(string key) { if (IsStagingOrCommitting || !AvailableExportKeys.Contains(key, StringComparer.Ordinal)) return Fail("INVALID_EXPORT_KEY"); if (!_exportKeys.Remove(key)) _exportKeys.Add(key); StagedTicket = null; Phase = "IDLE"; return Ok(); }
    public bool SelectZoneFile(string fileName) { if (IsStagingOrCommitting || ZoneFiles.All(f => f.FileName != fileName)) return Fail("ZONE_FILE_NOT_FOUND"); SelectedFileName = fileName; ClearInspected(); return Ok(); }
    public void CancelStaging() { if (Phase == "STAGING") { StagedTicket = null; Phase = "IDLE"; LastErrorCode = null; Shell.RaiseShellChanged(); } }
    public bool NavigateBack() => IsStagingOrCommitting ? Fail("MODAL_OPEN") : Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("PB01", pushReturnTicket: false);

    public bool IsExactLocalMatch(string key)
    {
        if (Shell.LatestSnapshot is not { } s || !_entryJsonByKey.TryGetValue(key, out string? ej) || InspectedItems.FirstOrDefault(i => i.Key == key) is not { } it) return false;
        try
        {
            if (it.Kind == "material" && JsonSerializer.Deserialize<MaterialDto>(ej, WireJson) is { } pm) return s.Materials.FirstOrDefault(x => x.MaterialId == pm.MaterialId) is { } lm && lm.Revision == pm.Revision && lm.NominalUtsMpa == pm.NominalUtsMpa && lm.EModulusGpa == pm.EModulusGpa && lm.KFactor == pm.KFactor && lm.DatasetKind == pm.DatasetKind;
            if (it.Kind == "punch" && JsonSerializer.Deserialize<PunchDto>(ej, WireJson) is { } pp) return s.Punches.FirstOrDefault(x => x.PunchId == pp.PunchId) is { } lp && lp.Revision == pp.Revision && lp.HeightMm == pp.HeightMm && lp.RadiusMm == pp.RadiusMm && lp.AngleDeg == pp.AngleDeg && lp.MaxLoadTonPerMeter == pp.MaxLoadTonPerMeter;
            if (it.Kind == "die" && JsonSerializer.Deserialize<DieDto>(ej, WireJson) is { } pd) return s.Dies.FirstOrDefault(x => x.DieId == pd.DieId) is { } ld && ld.Revision == pd.Revision && ld.VOpeningMm == pd.VOpeningMm && ld.HeightMm == pd.HeightMm && ld.RadiusMm == pd.RadiusMm && ld.AngleDeg == pd.AngleDeg && ld.MaxLoadTonPerMeter == pd.MaxLoadTonPerMeter;
        }
        catch (JsonException) { }
        return false;
    }

    public bool BeginStageExport()
    {
        if (CheckGates(true) is { } g) return Fail(g);
        if (!TryNormalizeExportName(PackageNameRaw, out string normPkg)) return Fail("INVALID_PACKAGE_NAME");
        if (CommentRaw.Any(char.IsControl) || CommentRaw.EnumerateRunes().Count() > 160) return Fail("INVALID_PACKAGE_COMMENT");
        if (_exportKeys.Count == 0 || Shell.LatestSnapshot is not { } s) return Fail("EMPTY_EXPORT_SELECTION");
        var resolved = new List<string>(_exportKeys); var resSet = new HashSet<string>(_exportKeys, StringComparer.Ordinal);
        foreach (string k in _exportKeys.Where(x => x.StartsWith("PART_", StringComparison.Ordinal)))
        {
            if (s.Parts.FirstOrDefault(p => p.PartId == k[5..]) is not { } pt) return Fail("EXPORT_SOURCE_NOT_FOUND");
            if (s.Materials.All(m => m.MaterialId != pt.MaterialId) || s.Punches.All(p => p.PunchId != pt.PunchId) || s.Dies.All(d => d.DieId != pt.DieId)) return Fail("DEPENDENCY_SNAPSHOT_MISMATCH");
            foreach (string dep in new[] { $"MATERIAL_{pt.MaterialId}", $"PUNCH_{pt.PunchId}", $"DIE_{pt.DieId}" }) if (!resSet.Contains(dep)) { if (!IncludeDependenciesConsent) return Fail("MISSING_DEPENDENCY_CONSENT"); resSet.Add(dep); resolved.Add(dep); }
        }
        StagedTicket = new($"tr-{++_ticketSeq:D4}", "EXPORT", SelectedZone, normPkg, CommentRaw, IncludeDependenciesConsent, resolved, new Dictionary<string, TransferConflictDecision>(), s.SnapshotRevision, Shell.CurrentProfileCode, Shell.CurrentRole, s.CurrentBootId, Shell.SessionEpoch);
        Phase = "STAGING"; return Ok();
    }

    public async Task<bool> ExecuteExportAsync(CancellationToken ct = default)
    {
        if (Phase != "STAGING" && !BeginStageExport()) return false;
        if (!IsTicketValid(StagedTicket, "EXPORT")) return FailReset("TICKET_CONTEXT_DRIFT");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        var t = StagedTicket!; Phase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("TransferExportPackage", JsonSerializer.Serialize(new { zone = t.Zone, packageName = t.TargetName, selectedKeys = t.Keys, includeDependenciesConsent = t.IncludeDepsConsent, comment = t.Comment }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { Phase = "UNKNOWN"; StagedTicket = null; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<TransferManifestDto>(res) is not { } man) return FailReset(FirstErr(res, "EXPORT_REJECTED"));
            LastExportManifest = man; LastSha256Badge = man.Sha256Hex; StagedTicket = null; Phase = "COMPLETED"; return Ok();
        }
        finally { if (Phase == "COMMITTING") Phase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> RefreshZoneAsync(CancellationToken ct = default)
    {
        if (CheckGates(false) is { } g) return Fail(g);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try { var res = await Shell.IpcClient.SendCommandAsync("TransferListZone", JsonSerializer.Serialize(new { zone = SelectedZone }, ContractJson.DefaultOptions), ct: ct); if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<TransferZoneFileRow[]>(res) is not { } list) return Fail(FirstErr(res, "LIST_ZONE_FAILED")); ZoneFiles = list; if (SelectedFileName is not null && list.All(f => f.FileName != SelectedFileName)) SelectedFileName = null; return Ok(); }
        finally { Shell.EndIpcBusy(); }
    }

    public async Task<bool> InspectPackageAsync(string? fileName = null, CancellationToken ct = default)
    {
        if (CheckGates(false) is { } g) return Fail(g);
        string? fn = fileName ?? SelectedFileName; if (string.IsNullOrWhiteSpace(fn)) return Fail("NO_PACKAGE_SELECTED");
        var pin = (Shell.CurrentProfileCode, Shell.CurrentRole, Shell.LatestSnapshot?.CurrentBootId, Shell.SessionEpoch);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("TransferInspectPackage", JsonSerializer.Serialize(new { zone = SelectedZone, relativeFileName = fn }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<InspectedPkgWire>(res) is not { } pkg || pkg.Manifest is null || pkg.Items is null || pkg.Entries is null) { ClearInspected(); return Fail(FirstErr(res, "INSPECT_REJECTED")); }
            if (pin != (Shell.CurrentProfileCode, Shell.CurrentRole, Shell.LatestSnapshot?.CurrentBootId, Shell.SessionEpoch) || !IsCallerPinFresh()) { ClearInspected(); return Fail("ASYNC_INSPECT_CONTEXT_DRIFT"); }
            SelectedFileName = fn; InspectedManifest = pkg.Manifest; InspectedComment = pkg.Comment; InspectedItems = pkg.Items; LastSha256Badge = pkg.Manifest.Sha256Hex;
            _importKeys.Clear(); _actions.Clear(); _renameRaw.Clear(); _entryJsonByKey.Clear();
            var pathMap = pkg.Entries.ToDictionary(e => e.Path, e => e.PayloadJson, StringComparer.Ordinal);
            foreach (var i in pkg.Items) { if (pathMap.TryGetValue(i.Path, out string? ej)) _entryJsonByKey[i.Key] = ej; _actions[i.Key] = 0; if (Shell.CurrentRole != UserRole.Operator || i.Kind == "part") _importKeys.Add(i.Key); }
            StagedTicket = null; Phase = "IDLE"; return Ok();
        }
        finally { Shell.EndIpcBusy(); }
    }

    public bool ToggleImportKey(string key)
    {
        if (IsStagingOrCommitting || InspectedItems.FirstOrDefault(i => i.Key == key) is not { } it) return Fail("INVALID_IMPORT_KEY");
        if (!_importKeys.Contains(key)) { if (Shell.CurrentRole == UserRole.Operator && it.Kind != "part") return Fail(IpcProtocolV1.AuthRoleForbiddenCode); _importKeys.Add(key); }
        else if (InspectedItems.Any(p => p.Kind == "part" && _importKeys.Contains(p.Key) && GetAction(p.Key) != 1 && p.Deps.Contains(key, StringComparer.Ordinal)) && (!IsExactLocalMatch(key) || GetAction(key) == 1)) return Fail("MISSING_PART_DEPENDENCY");
        else _importKeys.Remove(key);
        StagedTicket = null; Phase = "IDLE"; return Ok();
    }

    public bool SetConflictDecision(string key, int action, string? newName = null) { if (IsStagingOrCommitting || action is < 0 or > 3 || InspectedItems.All(i => i.Key != key)) return Fail("INVALID_CONFLICT_DECISION"); _actions[key] = action; if (newName is not null) _renameRaw[key] = newName; StagedTicket = null; Phase = "IDLE"; return Ok(); }

    public bool BeginStageImport()
    {
        if (CheckGates(true) is { } g) return Fail(g);
        if (InspectedManifest is null || string.IsNullOrWhiteSpace(SelectedFileName) || _importKeys.Count == 0 || Shell.LatestSnapshot is not { } s) return Fail("NO_INSPECTED_PACKAGE");
        var sel = InspectedItems.Where(i => _importKeys.Contains(i.Key)).ToArray(); var active = sel.Where(i => GetAction(i.Key) != 1).ToArray();
        if (active.Length == 0) return Fail("ALL_ITEMS_SKIPPED");
        if (Shell.CurrentRole == UserRole.Operator && active.Any(i => i.Kind != "part")) return Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        var activeSet = active.Select(i => i.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var pt in active.Where(i => i.Kind == "part")) foreach (string dep in pt.Deps) if (GetAction(dep) == 1 || (!activeSet.Contains(dep) && !IsExactLocalMatch(dep))) return Fail("MISSING_PART_DEPENDENCY");
        var batchNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var it in active)
        {
            int a = GetAction(it.Key); string raw = a == 2 ? GetRenameRaw(it.Key) : it.Name;
            if (!ProgramCatalogStore.TryValidatePortableName(raw, 64, out string norm, out _)) return Fail(a == 2 ? "INVALID_RENAME_TARGET" : "INVALID_PACKAGE_NAME");
            if (!batchNames.Add($"{it.Kind}:{norm.ToUpperInvariant()}")) return Fail("DUPLICATE_BATCH_NAME");
            string? cfId = FindLocalByName(s, it.Kind, norm);
            if (cfId is not null && a != 3) return Fail(a == 2 ? "RENAME_TARGET_EXISTS" : "CONFLICT_UNRESOLVED");
            if (cfId is null && a == 3) return Fail("OVERWRITE_TARGET_NOT_FOUND");
            if (cfId is not null && (!Shell.Tools.IsReferenceIndexComplete || !Shell.Materials.IsReferenceIndexComplete)) return Fail("REFERENCE_INDEX_INCOMPLETE");
            if (cfId is not null && (it.Kind switch { "part" => cfId == s.ActivePartId || cfId == Shell.WorkingPart?.PartId, "punch" => s.Parts.Any(p => p.PunchId == cfId) || Shell.Tools.FindToolReferences(true, cfId, Shell.WorkingPart).Count > 0, "die" => s.Parts.Any(p => p.DieId == cfId) || Shell.Tools.FindToolReferences(false, cfId, Shell.WorkingPart).Count > 0, _ => s.Materials.FirstOrDefault(m => m.MaterialId == cfId) is { IsCustom: false } || s.Parts.Any(p => p.MaterialId == cfId) || Shell.Materials.FindMaterialReferences(cfId, Shell).Count > 0 })) return Fail("TARGET_IN_USE_OR_REFERENCED");
        }
        var decSnap = sel.Where(i => GetAction(i.Key) != 0).ToDictionary(i => i.Key, i => new TransferConflictDecision(GetAction(i.Key), GetAction(i.Key) == 2 ? GetRenameRaw(i.Key) : null), StringComparer.Ordinal);
        StagedTicket = new($"tr-{++_ticketSeq:D4}", "IMPORT", SelectedZone, SelectedFileName, string.Empty, false, sel.Select(i => i.Key).ToArray(), decSnap, s.SnapshotRevision, Shell.CurrentProfileCode, Shell.CurrentRole, s.CurrentBootId, Shell.SessionEpoch);
        Phase = "STAGING"; return Ok();
    }

    public async Task<bool> ExecuteImportAsync(CancellationToken ct = default)
    {
        if (Phase != "STAGING" && !BeginStageImport()) return false;
        if (!IsTicketValid(StagedTicket, "IMPORT")) return FailReset("TICKET_CONTEXT_DRIFT");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        var t = StagedTicket!; Phase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("TransferImportPackage", JsonSerializer.Serialize(new { zone = t.Zone, relativeFileName = t.TargetName, selectedKeys = t.Keys, conflictDecisions = t.Decisions.ToDictionary(kv => kv.Key, kv => new { action = kv.Value.Action, newName = kv.Value.NewName }, StringComparer.Ordinal) }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { Phase = "UNKNOWN"; StagedTicket = null; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<TransferImportReceiptRow[]>(res) is not { } rcp) return FailReset(FirstErr(res, "IMPORT_REJECTED"));
            LastReceipts = rcp; StagedTicket = null; Phase = "COMPLETED"; return Ok();
        }
        finally { if (Phase == "COMMITTING") Phase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> ImportDxfToolAsync(string? fileName = null, CancellationToken ct = default)
    {
        if (CheckGates(true) is { } g) return Fail(g);
        if (Shell.CurrentRole is not (UserRole.Setup or UserRole.Service)) return Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        string? fn = fileName ?? SelectedFileName; if (string.IsNullOrWhiteSpace(fn) || !fn.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase)) return Fail("DXF_FILE_NOT_SELECTED");
        string tid = DxfToolIdRaw.Trim();
        if (tid.Length is < 1 or > 64 || tid.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')) || !ProgramCatalogStore.TryValidatePortableName(DxfToolNameRaw, 64, out string tname, out _)) return Fail("INVALID_DRAFT_TOOL");
        if (!TryDouble(DxfRadiusRaw, out double rad) || rad < 0 || !TryDouble(DxfAngleRaw, out double ang) || ang is <= 0 or >= 180) return Fail("INVALID_DXF_METADATA");
        double? vOpen = null; if (DxfToolKind == "DIE") { if (!TryDouble(DxfVOpeningRaw, out double vo) || vo <= 0) return Fail("INVALID_DXF_METADATA"); vOpen = vo; }
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try { var res = await Shell.IpcClient.SendCommandAsync("TransferImportDxfTool", JsonSerializer.Serialize(new { zone = SelectedZone, relativeFileName = fn, toolKind = DxfToolKind, toolId = tid, name = tname, vOpeningMm = vOpen, radiusMm = rad, angleDeg = ang }, ContractJson.DefaultOptions), ct: ct); if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(FirstErr(res, "DXF_IMPORT_REJECTED")); LastImportedDxfToolId = DxfToolKind == "DIE" ? ParseData<DieDto>(res)?.DieId ?? tid : ParseData<PunchDto>(res)?.PunchId ?? tid; Phase = "COMPLETED"; return Ok(); }
        finally { Shell.EndIpcBusy(); }
    }

    private static bool TryDouble(string s, out double v) => double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && double.IsFinite(v);
    private static bool TryNormalizeExportName(string? raw, out string normOut)
    {
        normOut = string.Empty; if (string.IsNullOrWhiteSpace(raw) || raw != raw.Trim()) return false;
        (string sfx, string stem) = raw.EndsWith(".pbpart.json", StringComparison.OrdinalIgnoreCase) ? (".pbpart.json", raw[..^12]) : raw.EndsWith(".pblib.json", StringComparison.OrdinalIgnoreCase) ? (".pblib.json", raw[..^11]) : raw.Contains('.') ? ("!", string.Empty) : (string.Empty, raw);
        return sfx != "!" && ProgramCatalogStore.TryValidatePortableName(stem, 64, out string ns, out _) && (normOut = ns + sfx).Length > 0;
    }

    private void ClearInspected() { InspectedManifest = null; InspectedComment = null; InspectedItems = []; _importKeys.Clear(); _actions.Clear(); _renameRaw.Clear(); _entryJsonByKey.Clear(); StagedTicket = null; }
    private bool IsCallerPinFresh() => Shell.CurrentProfileCode == _callerProfile && Shell.WorkingPart?.PartId == _callerPartId && (_callerPartId is null || (Shell.WorkingPart!.InputRevision == _callerInputRev && Shell.WorkingPart.ComputeSignature() == _callerSig));
    private bool IsTicketValid(TransferStagedTicket? t, string dir) => t is not null && t.Direction == dir && CheckGates(true) is null && Shell.LatestSnapshot is { } s && s.SnapshotRevision == t.SnapshotRev && Shell.CurrentProfileCode == t.ProfileCode && Shell.CurrentRole == t.Role && s.CurrentBootId == t.BootId && Shell.SessionEpoch == t.SessionEpoch;
    private string? CheckGates(bool reqStop) { if (Phase == "UNKNOWN" && !Shell.HasPendingUnknown) Phase = "IDLE"; return Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive ? "MODAL_OPEN" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : Shell.IsPartDirty ? "DIRTY_OWNER_BLOCKED" : !IsCallerPinFresh() ? "CALLER_CONTEXT_STALE" : SelectedZone == TransferZoneKind.SmbLan2 && Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : reqStop && !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null; }
    private static string? FindLocalByName(FullStateSnapshotDto s, string kind, string name) => kind switch { "material" => s.Materials.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.MaterialId, "punch" => s.Punches.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.PunchId, "die" => s.Dies.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.DieId, _ => s.Parts.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.PartId };
    private static T? ParseData<T>(CommandResult r) where T : class { if (r.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal)) is not { } d) return null; try { return JsonSerializer.Deserialize<T>(d[5..], WireJson); } catch (JsonException) { return null; } }
    private static string FirstErr(CommandResult r, string fb) => r.ValidationErrors.FirstOrDefault(e => !e.StartsWith("DATA:", StringComparison.Ordinal)) ?? fb;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    private bool FailReset(string code) { StagedTicket = null; Phase = "IDLE"; return Fail(code); }
    public void Dispose() { if (!_disposed) { _disposed = true; Shell.PropertyChanged -= OnShellChanged; } }
}
