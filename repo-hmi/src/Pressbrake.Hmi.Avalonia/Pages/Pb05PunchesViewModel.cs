using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record DxfToolDraftTicket(string TicketId, string ToolKind, string NormalizedName) { public bool Consumed { get; internal set; } }

public abstract class ToolWorkflowBase : IDisposable
{
    private string _pickerFilter = string.Empty, _cleanSig = string.Empty;
    private string? _pendingDirtyIntent;
    private bool _editorDirty;
    private UserRole? _stagedRole;
    private (string TargetId, long TargetRev, string Name)? _stagedOverwrite;
    private (string TargetId, long? Ang, string? FPunch, string? FDie, long? Len)? _stagedReplace;
    private long _dxfSeq;
    protected long PinnedEditRevision, CallerInputRevision;
    protected string? CallerPartSignature;
    protected (string Id, long Rev)? PinnedUseTool;

    protected ToolWorkflowBase(KioskShellViewModel shell, bool isPunch)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell)); IsPunch = isPunch;
        var cb = Shell.WorkingPart?.Bends.FirstOrDefault(b => b.BendId == Shell.ActiveBendId) ?? Shell.WorkingPart?.Bends.FirstOrDefault();
        CallerPartId = Shell.WorkingPart?.PartId; CallerBendId = cb?.BendId; CallerProfileCode = Shell.CurrentProfileCode; RefreshCallerPin();
        string? initId = isPunch ? cb?.PunchId : cb?.DieId;
        CandidateId = initId is not null ? (HasTool(initId) ? initId : null) : ToolIds().FirstOrDefault();
    }

    public KioskShellViewModel Shell { get; }
    protected bool IsPunch { get; }
    protected string? CallerPartId { get; } protected string? CallerBendId { get; } protected string CallerProfileCode { get; }
    protected WorkingBendState? CallerBend => CallerPartId is null ? null : Shell.WorkingPart?.PartId == CallerPartId ? Shell.WorkingPart.Bends.FirstOrDefault(b => b.BendId == CallerBendId) : null;
    public string? CandidateId { get; protected set; } public bool IsMorePage { get; protected set; } public bool IsEditing { get; protected set; }
    public bool IsEditorDirty { get => IsEditing && (_editorDirty || BufferSig() != _cleanSig); protected set => _editorDirty = value; }
    public bool IsDirtyGuardOpen => _pendingDirtyIntent is not null;
    public bool IsPickerOpen { get; private set; } public string? SelectedPickerToolId { get; private set; }
    public bool IsUseConfirmOpen { get; protected set; } public bool IsDeleteConfirmOpen { get; private set; }
    public bool IsSaveAsDialogOpen { get; private set; } public string? StagedSaveAsName { get; private set; }
    public bool IsOverwriteConfirmOpen => _stagedOverwrite is not null;
    public bool IsReplacePanelOpen { get; private set; } public bool IsToolFileManagementOpen { get; private set; }
    public bool HasActiveSubModal => IsPickerOpen || IsUseConfirmOpen || IsDeleteConfirmOpen || IsSaveAsDialogOpen || IsOverwriteConfirmOpen || IsReplacePanelOpen || IsToolFileManagementOpen || ActiveDxfTicket is not null || ActiveReplaceTicket is not null;
    public string? ToolFileManagementSourceKind => IsToolFileManagementOpen ? (IsPunch ? "PUNCH" : "DIE") : null;
    public DxfToolDraftTicket? ActiveDxfTicket { get; private set; } public ToolReplaceTicket? ActiveReplaceTicket { get; private set; }
    public string? BlockedReferenceSummary { get; private set; } public string? LastGateNoticeCode { get; protected set; } public string? LastErrorCode { get; protected set; }

    protected abstract int MaxNameCodePoints { get; } protected abstract string BufferSig();
    protected abstract IReadOnlyList<(string Id, string Name, long Rev)> ToolCatalog();
    protected abstract bool HasTool(string id); protected abstract void LoadBufferFromCandidate(bool createEmpty);
    protected abstract bool ValidateAndCommitSaveAsync(string? targetId, string? targetName, long baseRev, bool isSaveAs, out Task<bool> task);
    protected abstract void CommitDxfDraftRecord(string id, string normName); protected abstract bool ConfirmUseSubModal();
    protected virtual bool StartNewDraft() => false;
    protected void SyncCleanSig() => _cleanSig = BufferSig();
    protected static string Fmt(double? v) => v.HasValue ? v.Value.ToString("0.##", CultureInfo.InvariantCulture) : "—";
    private IReadOnlyList<string> ToolIds() => ToolCatalog().Select(t => t.Id).ToArray();
    protected void RefreshCallerPin() { CallerInputRevision = Shell.WorkingPart?.InputRevision ?? 0; CallerPartSignature = Shell.WorkingPart?.ComputeSignature(); }
    protected bool IsCallerPinFresh() => Shell.CurrentProfileCode == CallerProfileCode && Shell.WorkingPart?.PartId == CallerPartId && (CallerPartId is null || (Shell.WorkingPart!.InputRevision == CallerInputRevision && Shell.WorkingPart.ComputeSignature() == CallerPartSignature));

    public bool BrowseNext() => BrowseStep(1); public bool BrowsePrev() => BrowseStep(-1);
    private bool BrowseStep(int delta) { if (!IsPunch && IsMorePage) return Fail("MORE_PAGE_BROWSE_FORBIDDEN"); if (HasModalBlockingBrowse()) return Fail("MODAL_OPEN"); var ids = ToolIds(); if (ids.Count == 0) return Fail("LIBRARY_EMPTY"); if (IsEditorDirty) return Guard(delta > 0 ? "BROWSE_NEXT" : "BROWSE_PREV"); int cur = CandidateId is null ? (delta > 0 ? -1 : ids.Count) : ids.ToList().IndexOf(CandidateId); CandidateId = ids[((cur + delta) % ids.Count + ids.Count) % ids.Count]; IsEditing = false; return Ok(); }
    public bool OpenPicker() { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return Fail("MODAL_OPEN"); if (IsEditorDirty) return Guard("PICKER"); _pickerFilter = string.Empty; SelectedPickerToolId = CandidateId; IsPickerOpen = true; return Ok(); }
    public void SetPickerFilter(string query) { _pickerFilter = (query ?? string.Empty).Trim(); if (SelectedPickerToolId is not null && !VisiblePickerIds().Contains(SelectedPickerToolId, StringComparer.Ordinal)) SelectedPickerToolId = null; Shell.RaiseShellChanged(); }
    public bool SelectPickerRow(string toolId) { if (!IsPickerOpen || !VisiblePickerIds().Contains(toolId, StringComparer.Ordinal)) return Fail("PICKER_ROW_NOT_VISIBLE"); SelectedPickerToolId = toolId; return Ok(); }
    public bool ConfirmPickerLoad() { if (!IsPickerOpen || SelectedPickerToolId is not { } id || !HasTool(id)) return Fail("NO_PICKER_SELECTION"); CandidateId = id; IsPickerOpen = false; IsEditing = false; return Ok(); }
    public void CancelPicker() { IsPickerOpen = false; SelectedPickerToolId = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    private IReadOnlyList<string> VisiblePickerIds() => ToolCatalog().Where(t => _pickerFilter.Length == 0 || t.Name.Contains(_pickerFilter, StringComparison.OrdinalIgnoreCase) || t.Id.Contains(_pickerFilter, StringComparison.OrdinalIgnoreCase)).Select(t => t.Id).ToArray();
    public bool OpenMorePage() => ToolIds().Count == 0 && !IsEditing ? Fail("LIBRARY_EMPTY") : (IsMorePage = true) && Ok();
    public void MarkEditorModified() { if (IsEditing) { IsEditorDirty = true; Shell.RaiseShellChanged(); } }
    public void TapPackageTransferDeferred() { LastGateNoticeCode = "PACKAGE_TRANSFER_DEFERRED_GAP12"; Shell.RaiseShellChanged(); }
    public bool OpenPackageTransfer() => Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || HasActiveSubModal || IsDirtyGuardOpen ? Fail("MODAL_OPEN") : IsEditorDirty || Shell.IsPartDirty ? Fail("DIRTY_OWNER_BLOCKED") : !IsCallerPinFresh() ? Fail("CALLER_CONTEXT_STALE") : Shell.NavigateTo("TRANSFER", new TransferViewModel(Shell));

    public bool BeginEdit() { if (CheckSetupGates() is { } g) return Fail(g); if (IsEditing) return Ok(); bool empty = CandidateId is null || !HasTool(CandidateId); LoadBufferFromCandidate(empty); SyncCleanSig(); IsEditing = true; IsEditorDirty = empty; return Ok(); }
    public Task<bool> SaveAsync(CancellationToken ct = default)
    {
        if (CheckSetupGates() is { } g) return Task.FromResult(Fail(g));
        if (!IsEditing) return Task.FromResult(Fail("NOT_EDITING"));
        if (CandidateId is null || !HasTool(CandidateId)) { IsSaveAsDialogOpen = true; return Task.FromResult(Fail("UNNAMED_TOOL_REQUIRES_SAVE_AS")); }
        var cur = ToolCatalog().First(t => t.Id == CandidateId);
        return cur.Rev != PinnedEditRevision ? Task.FromResult(Fail("TOOL_REVISION_CONFLICT")) : ValidateAndCommitSaveAsync(cur.Id, cur.Name, cur.Rev, false, out var task) ? task : Task.FromResult(false);
    }

    public Task<bool> SaveAsAsync(string rawName, CancellationToken ct = default)
    {
        if (CheckSetupGates() is { } g) return Task.FromResult(Fail(g));
        if (!IsEditing && !BeginEdit()) return Task.FromResult(false);
        StagedSaveAsName = rawName; IsSaveAsDialogOpen = true;
        if (!ToolLibraryStore.TryValidateToolName(rawName, MaxNameCodePoints, out string norm)) return Task.FromResult(Fail("INVALID_TOOL_NAME"));
        StagedSaveAsName = norm;
        var dup = ToolCatalog().FirstOrDefault(t => string.Equals(t.Name, norm, StringComparison.OrdinalIgnoreCase));
        if (dup.Id is null) return ValidateAndCommitSaveAsync(null, norm, 0, true, out var task) ? ClearDialogAndRun(task) : Task.FromResult(false);
        if (!Shell.Tools.IsReferenceIndexComplete || Shell.Tools.FindToolReferences(IsPunch, dup.Id, Shell.WorkingPart).Count > 0) return Task.FromResult(Fail("REFERENCED_TOOL_OVERWRITE_BLOCKED"));
        if (dup.Id != CandidateId) { IsSaveAsDialogOpen = false; _stagedOverwrite = (dup.Id, dup.Rev, norm); Shell.RaiseShellChanged(); return Task.FromResult(false); }
        return ValidateAndCommitSaveAsync(dup.Id, norm, dup.Rev, true, out var sameTask) ? ClearDialogAndRun(sameTask) : Task.FromResult(false);
    }
    private Task<bool> ClearDialogAndRun(Task<bool> task) { IsSaveAsDialogOpen = false; return task; }

    public Task<bool> ConfirmSaveAsOverwriteAsync(CancellationToken ct = default)
    {
        if (_stagedOverwrite is not { } st) return Task.FromResult(false);
        if (CheckSetupGates() is { } g) return Task.FromResult(Fail(g));
        if (!Shell.Tools.IsReferenceIndexComplete || Shell.Tools.FindToolReferences(IsPunch, st.TargetId, Shell.WorkingPart).Count > 0) return Task.FromResult(Fail("REFERENCED_TOOL_OVERWRITE_BLOCKED"));
        if (ToolCatalog().FirstOrDefault(t => t.Id == st.TargetId).Rev != st.TargetRev || (CandidateId is not null && HasTool(CandidateId) && ToolCatalog().First(t => t.Id == CandidateId).Rev != PinnedEditRevision))
            return Task.FromResult(Fail("TOOL_REVISION_CONFLICT"));
        if (!ValidateAndCommitSaveAsync(st.TargetId, st.Name, st.TargetRev, true, out var task)) return Task.FromResult(false);
        _stagedOverwrite = null; StagedSaveAsName = null; return task;
    }
    public void CancelSaveAsOverwrite() { if (_stagedOverwrite is { } st) StagedSaveAsName = st.Name; _stagedOverwrite = null; IsSaveAsDialogOpen = true; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public void CancelSaveAsDialog() { IsSaveAsDialogOpen = false; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public Task<bool> ConfirmActiveSubModalAsync(CancellationToken ct = default) => IsOverwriteConfirmOpen ? ConfirmSaveAsOverwriteAsync(ct) : IsSaveAsDialogOpen ? SaveAsAsync(StagedSaveAsName ?? string.Empty, ct) : ActiveReplaceTicket is not null ? ConfirmReplaceAsync(ct) : Task.FromResult(ConfirmSyncSubModal());
    public bool ConfirmActiveSubModal() { var t = ConfirmActiveSubModalAsync(); return t.IsCompletedSuccessfully ? t.Result : !t.IsFaulted && !t.IsCanceled; }
    private bool ConfirmSyncSubModal() => IsPickerOpen ? ConfirmPickerLoad() : IsDeleteConfirmOpen ? ConfirmDeleteCandidate() : ActiveDxfTicket is not null ? ConfirmImportDxfDraft() : IsUseConfirmOpen ? ConfirmUseSubModal() : IsToolFileManagementOpen ? CloseSubOk() : false;
    private bool CloseSubOk() { CloseToolFileManagement(); return true; }
    public void CancelActiveSubModal()
    {
        if (IsOverwriteConfirmOpen) CancelSaveAsOverwrite(); else if (IsSaveAsDialogOpen) CancelSaveAsDialog(); else if (IsPickerOpen) CancelPicker();
        else if (IsDeleteConfirmOpen) CancelDeleteConfirm(); else if (ActiveReplaceTicket is not null || IsReplacePanelOpen) CancelReplace();
        else if (IsToolFileManagementOpen) CloseToolFileManagement(); else if (ActiveDxfTicket is not null) CancelImportDxfDraft();
        else if (IsUseConfirmOpen) { IsUseConfirmOpen = false; PinnedUseTool = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    }

    public bool RequestRoleChange(UserRole nextRole) { if (IsEditorDirty && nextRole is not (UserRole.Setup or UserRole.Service)) { _stagedRole = nextRole; return Guard("ROLE_DROP"); } Shell.SetRoleForSession(nextRole); if (nextRole is not (UserRole.Setup or UserRole.Service)) IsEditing = false; return true; }
    public async Task<bool> DirtyGuardSaveAsync(CancellationToken ct = default) => _pendingDirtyIntent is not null && await SaveAsync(ct);
    public bool DirtyGuardDiscard() { string? act = _pendingDirtyIntent; _pendingDirtyIntent = null; IsEditorDirty = false; IsEditing = false; IsSaveAsDialogOpen = false; _stagedOverwrite = null; StagedSaveAsName = null; if (CandidateId is not null && HasTool(CandidateId)) { LoadBufferFromCandidate(false); SyncCleanSig(); } return act is null ? Ok() : CompleteDirtyIntent(act); }
    public void DirtyGuardCancel() { _pendingDirtyIntent = null; _stagedRole = null; _stagedReplace = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    protected void CompletePendingDirtyIntentAfterSave() { StagedSaveAsName = null; if (_pendingDirtyIntent is { } act) { _pendingDirtyIntent = null; CompleteDirtyIntent(act); } }
    private bool CompleteDirtyIntent(string act) => act switch { "BACK" => NavigateBack(), "BROWSE_NEXT" => BrowseNext(), "BROWSE_PREV" => BrowsePrev(), "PICKER" => OpenPicker(), "DELETE" => RequestDeleteCandidate(), "FILE_MGR" => OpenToolFileManagement(), "REPLACE_PANEL" => OpenReplacePanel(), "REPLACE" => _stagedReplace is { } r && ClearStagedReplace(r), "NEW_DRAFT" => StartNewDraft(), "ROLE_DROP" => ApplyStagedRole(), _ => true };
    private bool ClearStagedReplace((string TargetId, long? Ang, string? FPunch, string? FDie, long? Len) r) { _stagedReplace = null; return PreviewReplace(r.TargetId, r.Ang, r.FPunch, r.FDie, r.Len); }
    private bool ApplyStagedRole() { if (_stagedRole is { } r) { _stagedRole = null; Shell.SetRoleForSession(r); IsEditing = false; } return Ok(); }
    public abstract bool NavigateBack();

    public bool RequestDeleteCandidate() { if (CheckSetupGates() is { } g) return Fail(g); if (IsEditorDirty) return Guard("DELETE"); if (CandidateId is not { } id || !HasTool(id)) return Fail("NO_CANDIDATE_TOOL"); if (!Shell.Tools.IsReferenceIndexComplete) return Fail("REFERENCE_INDEX_INCOMPLETE"); var refs = Shell.Tools.FindToolReferences(IsPunch, id, Shell.WorkingPart); if (refs.Count > 0) { BlockedReferenceSummary = string.Join(", ", refs.Select(r => $"{r.PartId}:{r.BendId}")); return Fail("TOOL_IN_USE_DELETE_BLOCKED"); } BlockedReferenceSummary = null; IsDeleteConfirmOpen = true; return Ok(); }
    public bool ConfirmDeleteCandidate() { if (!IsDeleteConfirmOpen || CandidateId is not { } id) return Fail("NO_DELETE_CONFIRM"); if (CheckSetupGates() is { } g) return Fail(g); long rev = ToolCatalog().FirstOrDefault(t => t.Id == id).Rev; if (!Shell.Tools.TryDeleteTool(IsPunch, id, rev, Shell.WorkingPart, out string? summary, out string? err)) { BlockedReferenceSummary = summary; return Fail(err!); } IsDeleteConfirmOpen = false; IsEditing = false; IsEditorDirty = false; string? cid = IsPunch ? CallerBend?.PunchId : CallerBend?.DieId; CandidateId = cid is not null && HasTool(cid) ? cid : null; return Ok(); }
    public void CancelDeleteConfirm() { IsDeleteConfirmOpen = false; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public bool OpenReplacePanel() => CheckOperatorGates() is { } g ? Fail(g) : IsEditorDirty ? Guard("REPLACE_PANEL") : (IsReplacePanelOpen = true) && Ok();
    public bool PreviewReplace(string targetToolId, long? filterAngleTicks = null, string? filterPunchId = null, string? filterDieId = null, long? filterLengthTicks = null)
    {
        if (CheckOperatorGates() is { } g) return Fail(g);
        if (IsEditorDirty) { _stagedReplace = (targetToolId, filterAngleTicks, filterPunchId, filterDieId, filterLengthTicks); return Guard("REPLACE"); }
        if (CandidateId is not { } srcId) return Fail("NO_SOURCE_CANDIDATE");
        string? fp = filterPunchId ?? (filterAngleTicks is null && filterDieId is null && filterLengthTicks is null && IsPunch ? srcId : filterPunchId);
        string? fd = filterDieId ?? (filterAngleTicks is null && filterPunchId is null && filterLengthTicks is null && !IsPunch ? srcId : filterDieId);
        return Shell.Tools.TryPreviewReplace(IsPunch, Shell.CurrentProfileCode, srcId, targetToolId, filterAngleTicks, fp, fd, filterLengthTicks, Shell.WorkingPart, out var t, out string? err) ? (IsReplacePanelOpen = true) && (ActiveReplaceTicket = t) is not null && Ok() : Fail(err!);
    }

    public Task<bool> ConfirmReplaceAsync(CancellationToken ct = default) { if (ActiveReplaceTicket is not { } t) return Task.FromResult(Fail("NO_REPLACE_TICKET")); if (CheckOperatorGates() is { } g) return Task.FromResult(Fail(g)); if (IsEditorDirty) return Task.FromResult(Fail("EDITOR_DIRTY")); if (!Shell.Tools.TryCommitReplace(t, Shell, out string? err)) return Task.FromResult(Fail(err!)); ActiveReplaceTicket = null; IsReplacePanelOpen = false; RefreshCallerPin(); return Task.FromResult(Ok()); }
    public void CancelReplace() { ActiveReplaceTicket = null; IsReplacePanelOpen = false; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool OpenToolFileManagement() => Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive ? Fail("MODAL_OPEN") : IsEditorDirty ? Guard("FILE_MGR") : Shell.IsPartDirty ? Fail("CALLER_PART_DIRTY") : !IsCallerPinFresh() ? Fail("CALLER_CONTEXT_STALE") : (IsToolFileManagementOpen = true) && Ok();
    public void CloseToolFileManagement() { IsToolFileManagementOpen = false; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool PreviewImportDxfDraft(string rawName, bool unitMmConfirmed, bool closedSingleContour) => CheckSetupGates() is { } g ? Fail(g) : IsEditorDirty ? Fail("EDITOR_DIRTY") : Shell.IsPartDirty ? Fail("CALLER_PART_DIRTY") : !IsCallerPinFresh() ? Fail("CALLER_CONTEXT_STALE") : !unitMmConfirmed || !closedSingleContour ? Fail("DXF_RECEIPT_INVALID") : !ToolLibraryStore.TryValidateToolName(rawName, MaxNameCodePoints, out string norm) || ToolCatalog().Any(t => string.Equals(t.Name, norm, StringComparison.OrdinalIgnoreCase)) ? Fail("INVALID_OR_DUPLICATE_DXF_NAME") : (ActiveDxfTicket = new($"dxf-{++_dxfSeq:D4}", IsPunch ? "PUNCH" : "DIE", norm)) is not null && Ok();
    public bool ConfirmImportDxfDraft() { if (ActiveDxfTicket is not { Consumed: false } t) return Fail("NO_DXF_TICKET"); if (CheckSetupGates() is { } g) return Fail(g); if (Shell.IsPartDirty) return Fail("CALLER_PART_DIRTY"); if (!IsCallerPinFresh()) return Fail("CALLER_CONTEXT_STALE"); if (IsEditorDirty || ToolCatalog().Any(x => string.Equals(x.Name, t.NormalizedName, StringComparison.OrdinalIgnoreCase))) return Fail("DXF_TICKET_STALE"); CommitDxfDraftRecord(Shell.Tools.NextToolId(IsPunch), t.NormalizedName); t.Consumed = true; ActiveDxfTicket = null; return Ok(); }
    public void CancelImportDxfDraft() { ActiveDxfTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }

    protected bool HasModalBlockingBrowse() => Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || HasActiveSubModal || IsDirtyGuardOpen;
    protected string? CheckOperatorGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    protected string? CheckSetupGates() => CheckOperatorGates() ?? (Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : null);
    protected static bool ChkRange(double? v, double lo, double hi, bool excl) => !v.HasValue || (double.IsFinite(v.Value) && (excl ? v.Value > lo && v.Value < hi : v.Value >= lo && v.Value <= hi));
    protected static bool ChkMin(double? v, double min, bool excl) => !v.HasValue || (double.IsFinite(v.Value) && (excl ? v.Value > min : v.Value >= min));
    protected bool Guard(string intent) { _pendingDirtyIntent = intent; Shell.RaiseShellChanged(); return false; }
    protected bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    protected bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}

public sealed class PunchEditorBuffer
{
    public string? SourcePunchId { get; set; } public bool IsUnnamedNew { get; set; } public string Name { get; set; } = string.Empty;
    public double? AngleDeg { get; set; } public double? RadiusMm { get; set; } public double? HeightMm { get; set; }
    public double? H1ShoulderMm { get; set; } public double? H2HeadMm { get; set; }
    public string PunchReference { get; set; } = "UNKNOWN"; public string Orientation { get; set; } = "NORMAL"; public string PunchType { get; set; } = "NORMAL";
    public double?[] RawGooseneckL { get; } = new double?[13];
    public double? MaxLoadTonPerMeter { get; set; } public double? SafetyXsMm { get; set; } public double? ToolXCorrMm { get; set; }
}

public sealed class Pb05PunchesViewModel(KioskShellViewModel shell) : ToolWorkflowBase(shell, isPunch: true)
{
    public PunchRecord? Candidate => Shell.Tools.GetPunch(CandidateId);
    public PunchEditorBuffer Buffer { get; } = new();
    public bool BottomingGated => true;
    protected override int MaxNameCodePoints => 80;
    protected override string BufferSig() => $"{Buffer.AngleDeg}|{Buffer.RadiusMm}|{Buffer.HeightMm}|{Buffer.H1ShoulderMm}|{Buffer.H2HeadMm}|{Buffer.PunchReference}|{Buffer.Orientation}|{Buffer.PunchType}|{string.Join(',', Buffer.RawGooseneckL)}|{Buffer.MaxLoadTonPerMeter}|{Buffer.SafetyXsMm}|{Buffer.ToolXCorrMm}";
    public string HeaderTitleText => Shell.Tools.GetPunches().Count == 0 ? "EMPTY" : Candidate is { } c ? c.Name : "MISSING";
    public string MaxLoadDisplayText => (IsEditing ? Buffer.MaxLoadTonPerMeter : Candidate?.MaxLoadTonPerMeter) is double v ? $"{v.ToString("0.0", CultureInfo.InvariantCulture)} ton/m" : "TOOL_LIMIT_UNKNOWN";
    public string GeometrySummaryText => Candidate is { } c ? $"α:{Fmt(c.AngleDeg)}° R:{Fmt(c.RadiusMm)} H:{Fmt(c.HeightMm)} H1:{Fmt(c.H1ShoulderMm)} H2:{Fmt(c.H2HeadMm)} Ref:{c.PunchReference} Type:{c.PunchType} r{c.Revision} [{c.Provenance}]" : "α:— R:— H:— H1:— H2:— Ref:— Type:—";

    protected override IReadOnlyList<(string Id, string Name, long Rev)> ToolCatalog() => Shell.Tools.GetPunches().Select(p => (p.PunchId, p.Name, p.Revision)).ToArray();
    protected override bool HasTool(string id) => Shell.Tools.GetPunch(id) is not null;
    protected override bool ConfirmUseSubModal() => ConfirmUseForBend();
    protected override bool StartNewDraft() => CreateNewPunchDraft();
    public void TapBottomingGated() { LastGateNoticeCode = "BOTTOMING_OUT_OF_AIR_BEND_SCOPE"; Shell.RaiseShellChanged(); }
    public bool CreateNewPunchDraft() { if (CheckSetupGates() is { } g) return Fail(g); if (IsEditorDirty) return Guard("NEW_DRAFT"); CandidateId = null; LoadBufferFromCandidate(true); SyncCleanSig(); IsEditing = true; IsEditorDirty = true; return Ok(); }
    public bool SetPunchReference(string refKind) { if (!IsEditing || refKind is not ("UNKNOWN" or "H1" or "H2")) return Fail("INVALID_PUNCH_REFERENCE"); Buffer.PunchReference = refKind; IsEditorDirty = true; return Ok(); }
    public bool SetPunchType(string punchType) { if (!IsEditing || punchType is not ("STRAIGHT" or "NORMAL" or "GOOSENECK")) return Fail("INVALID_PUNCH_TYPE"); Buffer.PunchType = punchType; IsEditorDirty = true; return Ok(); }
    public bool SetRawGooseneckL(int oneBasedIdx, double? value) { if (!IsEditing || Buffer.PunchType != "GOOSENECK" || oneBasedIdx is < 1 or > 13 || (value.HasValue && !double.IsFinite(value.Value))) return Fail("GOOSENECK_SCHEMA_ONLY"); Buffer.RawGooseneckL[oneBasedIdx - 1] = value; IsEditorDirty = true; return Ok(); }
    public bool FlipOrientationInEditor() { if (!IsEditing) return Fail("NOT_EDITING"); Buffer.Orientation = Buffer.Orientation == "NORMAL" ? "INVERTED" : "NORMAL"; IsEditorDirty = true; return Ok(); }
    public override bool NavigateBack() => HasActiveSubModal || IsDirtyGuardOpen ? Fail("MODAL_OPEN") : IsMorePage ? !(IsMorePage = false) && Ok() : IsEditorDirty ? Guard("BACK") : Shell.ReturnToCaller(Shell.CreatePageViewModel);

    public bool RequestUseForBend() { if (CheckOperatorGates() is { } g) return Fail(g); if (IsEditorDirty) return Fail("EDITOR_DIRTY"); if (Candidate is not { } c) return Fail("NO_CANDIDATE_TOOL"); if (!c.GeometryUsable) return Fail("TOOL_GEOMETRY_NOT_USABLE"); if (!IsCallerPinFresh() || CallerBend is not { IsLocked: false }) return Fail("CALLER_BEND_INVALID"); PinnedUseTool = (c.PunchId, c.Revision); IsUseConfirmOpen = true; return Ok(); }
    public bool ConfirmUseForBend() { if (!IsUseConfirmOpen || Candidate is not { GeometryUsable: true } c || PinnedUseTool != (c.PunchId, c.Revision)) return Fail("TOOL_GEOMETRY_NOT_USABLE"); if (CheckOperatorGates() is { } g) return Fail(g); if (!IsCallerPinFresh() || Shell.WorkingPart is not { } wp || CallerBend is not { IsLocked: false } b) return Fail("CALLER_BEND_INVALID"); b.PunchId = c.PunchId; b.PunchToolRevision = c.Revision; b.ApplyScopedInvalidation(); wp.SyncPartTools(Shell.Tools); wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.Tools.SetLastUsedPunch(c.PunchId); Shell.SyncWorkflowPartCommit(); RefreshCallerPin(); IsUseConfirmOpen = false; PinnedUseTool = null; return Ok(); }
    public void CancelUseConfirm() { IsUseConfirmOpen = false; PinnedUseTool = null; LastErrorCode = null; Shell.RaiseShellChanged(); }

    protected override void LoadBufferFromCandidate(bool createEmpty)
    {
        var c = createEmpty ? null : Candidate; PinnedEditRevision = c?.Revision ?? 0;
        Buffer.SourcePunchId = c?.PunchId; Buffer.IsUnnamedNew = c is null; Buffer.Name = c?.Name ?? string.Empty;
        Buffer.AngleDeg = c?.AngleDeg; Buffer.RadiusMm = c?.RadiusMm; Buffer.HeightMm = c?.HeightMm; Buffer.H1ShoulderMm = c?.H1ShoulderMm; Buffer.H2HeadMm = c?.H2HeadMm;
        Buffer.PunchReference = c?.PunchReference ?? "UNKNOWN"; Buffer.Orientation = c?.Orientation ?? "NORMAL"; Buffer.PunchType = c?.PunchType ?? "NORMAL";
        Array.Clear(Buffer.RawGooseneckL); if (c is not null) for (int i = 0; i < Math.Min(13, c.RawGooseneckL.Count); i++) Buffer.RawGooseneckL[i] = c.RawGooseneckL[i];
        Buffer.MaxLoadTonPerMeter = c?.MaxLoadTonPerMeter; Buffer.SafetyXsMm = c?.SafetyXsMm; Buffer.ToolXCorrMm = c?.ToolXCorrMm;
    }

    protected override bool ValidateAndCommitSaveAsync(string? targetId, string? targetName, long baseRev, bool isSaveAs, out Task<bool> task)
    {
        task = Task.FromResult(false);
        if (!ChkRange(Buffer.AngleDeg, 0, 180, true) || !ChkMin(Buffer.RadiusMm, 0, false) || !ChkMin(Buffer.HeightMm, 0, true) || !ChkMin(Buffer.H1ShoulderMm, 0, true) || !ChkMin(Buffer.H2HeadMm, 0, true) || !ChkMin(Buffer.MaxLoadTonPerMeter, 0, true) || !ChkMin(Buffer.SafetyXsMm, 0, false) || (Buffer.ToolXCorrMm.HasValue && !double.IsFinite(Buffer.ToolXCorrMm.Value)) || Buffer.RawGooseneckL.Any(x => x.HasValue && !double.IsFinite(x.Value)))
            return Fail("INVALID_PUNCH_METADATA");
        task = CommitPunchAsync(targetId ?? Shell.Tools.NextToolId(true), targetName!, baseRev, isSaveAs); return true;
    }

    private async Task<bool> CommitPunchAsync(string id, string name, long baseRev, bool isSaveAs)
    {
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            var beforeRec = Shell.Tools.GetPunch(id); var srcRec = Shell.Tools.GetPunch(Buffer.SourcePunchId);
            string prov = isSaveAs || IsEditorDirty || srcRec is null ? "OPERATOR_INPUT_UNVERIFIED" : srcRec.Provenance;
            bool usable = Buffer.AngleDeg.HasValue && Buffer.RadiusMm.HasValue && Buffer.HeightMm is > 0; long nextRev = baseRev + 1;
            if (usable) { var dto = new PunchDto(id, name, nextRev, Buffer.HeightMm!.Value, Buffer.RadiusMm!.Value, Buffer.AngleDeg!.Value, Buffer.MaxLoadTonPerMeter, true, prov); var res = await Shell.IpcClient.SendCommandAsync("SavePunch", JsonSerializer.Serialize(dto, ContractJson.DefaultOptions)); if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "SAVE_PUNCH_REJECTED"); nextRev = Math.Max(nextRev, Shell.LatestSnapshot?.Punches.FirstOrDefault(p => p.PunchId == id)?.Revision ?? 0); }
            Shell.Tools.UpsertPunch(new(id, name, nextRev, Buffer.AngleDeg, Buffer.RadiusMm, Buffer.HeightMm, Buffer.H1ShoulderMm, Buffer.H2HeadMm, Buffer.PunchReference, Buffer.Orientation, Buffer.PunchType, Buffer.RawGooseneckL.ToArray(), Buffer.MaxLoadTonPerMeter, Buffer.SafetyXsMm, Buffer.ToolXCorrMm, true, usable, prov, Buffer.SourcePunchId is null ? null : $"{Buffer.SourcePunchId}@r{PinnedEditRevision}", srcRec?.ReferenceEvidence), isSaveAs ? "SAVE_AS" : "SAVE", beforeRec);
            CandidateId = id; PinnedEditRevision = nextRev; SyncCleanSig(); IsEditorDirty = false; IsEditing = false; CompletePendingDirtyIntentAfterSave(); return Ok();
        }
        finally { Shell.EndIpcBusy(); }
    }

    protected override void CommitDxfDraftRecord(string id, string normName) => Shell.Tools.UpsertPunch(new(id, normName, 1, null, null, null, null, null, "UNKNOWN", "NORMAL", "NORMAL", new double?[13], null, null, null, true, false, "DXF_RECEIPT_FIXTURE_UNVERIFIED"), "IMPORT_DXF", null);
}
