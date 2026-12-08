using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record PartMenuItem(string Id, string LabelKey, bool IsEnabled);

public sealed class Pb01NumericalViewModel(KioskShellViewModel shell) : IDisposable
{
    private static readonly IReadOnlyList<PartMenuItem> MenuDef = [new("PM01", "pm.save", true), new("PM02", "pm.save_as", true), new("PM03", "pm.new", true), new("PM04", "pm.load", true), new("PM05", "pm.delete", true), new("PM06", "kp.cancel", true), new("PM07", "pm.group", false), new("PM08", "pm.batch", false)];
    private (string TargetPartId, string Name, long BaseRevision)? _stagedSaveAs;
    private string? _pendingDirtyIntent, _deleteCandidatePartId;
    private long _partSeq = 1;

    public KioskShellViewModel Shell { get; } = shell ?? throw new ArgumentNullException(nameof(shell));
    public IReadOnlyList<PartMenuItem> PartMenuItems => MenuDef;
    public bool IsPartMenuOpen { get; private set; }
    public bool IsNewTypePopupOpen { get; private set; }
    public bool IsDirtyGuardOpen => _pendingDirtyIntent is not null;
    public bool IsDeleteConfirmOpen => _deleteCandidatePartId is not null;
    public bool IsOverwriteConfirmOpen => _stagedSaveAs is not null;
    public Task<bool>? LastSaveAsTask { get; private set; }
    public bool IsStepPopupOpen { get; private set; }
    public bool IsLeftMenuOpen { get; private set; }
    public bool IsStatusConflictOpen { get; private set; }
    public bool IsQuickAccessOpen { get; set; }
    public bool IsDualYProfile => Shell.CurrentProfileCode == "Y1Y2";
    public WorkingBendState? ActiveBend => Shell.WorkingPart?.Bends.FirstOrDefault(b => b.BendId == Shell.ActiveBendId) ?? Shell.WorkingPart?.Bends.FirstOrDefault();
    public int ActiveBendIndex => Shell.WorkingPart is { Bends.Count: > 0 } wp && ActiveBend is { } ab ? Math.Max(0, wp.Bends.FindIndex(b => b.BendId == ab.BendId)) : -1;
    public bool IsPreviousVisible => ActiveBendIndex > 0;
    public string StepIndicatorText => Shell.WorkingPart is { Bends.Count: > 0 } wp ? $"{ActiveBendIndex + 1}/{wp.Bends.Count}" : "0/0";
    public string PartDisplayName => Shell.WorkingPart is { IsUnnamed: false, Name.Length: > 0 } wp ? wp.Name : Shell.Localizer["pb01.unnamed"];
    public string DerivedY1TargetText => ActiveBend is { CalculationStatus: CalculationStatus.CalculatedSim, Calculation.TargetYLeftMm: double y1 } ? y1.ToString("0.00", CultureInfo.InvariantCulture) : "—";
    public string DerivedY2TargetText => IsDualYProfile && ActiveBend is { CalculationStatus: CalculationStatus.CalculatedSim, Calculation.TargetYRightMm: double y2 } ? y2.ToString("0.00", CultureInfo.InvariantCulture) : "—";
    public string DerivedY1ActualText => FormatAxisActual("Y1");
    public string DerivedY2ActualText => IsDualYProfile ? FormatAxisActual("Y2") : "—";
    public string ForceAdvisoryBadge => ActiveBend is not { BendLengthEnabled: true } b ? "—" : b.ManualForceOverrideKn is not null ? ForceAdvisoryDto.RequiredBadge : b.Calculation is { Status: CalculationStatus.CalculatedSim, ForceAdvisory: { } fa } ? fa.Badge : "—";
    public string ForceAdvisoryTonText => ActiveBend is not { BendLengthEnabled: true } b ? "—" : b.ManualForceOverrideKn is double ov ? $"{ov.ToString("0.0", CultureInfo.InvariantCulture)} kN (MANUAL)" : b.Calculation is { Status: CalculationStatus.CalculatedSim, ForceAdvisory.ForceTon: double ft } ? $"{ft.ToString("0.00", CultureInfo.InvariantCulture)} t" : "—";
    public string CrowningStatusCode => "NOT_APPLICABLE";
    public string RunSlotState { get; private set; } = "START";
    public string? LastGateNoticeCode { get; private set; }
    public string? LastErrorCode { get; private set; }

    public void OpenPartMenu() { if (!Shell.Keypad.IsOpen && !Shell.ScreenCleaning.IsActive) { IsPartMenuOpen = true; Shell.RaiseShellChanged(); } }
    public void ClosePartMenu() { IsPartMenuOpen = false; IsNewTypePopupOpen = false; _deleteCandidatePartId = null; _stagedSaveAs = null; Shell.RaiseShellChanged(); }
    public void CloseStepActionPopup() { IsStepPopupOpen = false; Shell.RaiseShellChanged(); }

    public Task<bool> SavePartAsync(CancellationToken ct = default) => CheckWriteGates() is { } g ? Task.FromResult(Fail(g)) : Shell.WorkingPart is not { } wp ? Task.FromResult(Fail("NO_ACTIVE_PART")) : wp.IsUnnamed || string.IsNullOrWhiteSpace(wp.Name) ? (OpenSavePartAs() ? Task.FromResult(false) : Task.FromResult(false)) : CommitSaveCandidateAsync(wp.Clone(), ct);
    public bool OpenSavePartAs(string? initialOverride = null)
    {
        if (Shell.WorkingPart is not { } wp) return Fail("NO_ACTIVE_PART");
        return Shell.Keypad.OpenText("SavePartAs", "pm.save_as", initialOverride ?? (wp.IsUnnamed ? string.Empty : wp.Name), 1, 64, portableFileNameOnly: true, norm =>
        {
            var dup = Shell.Catalog.GetEntries("NC", "PARTS_MAIN").FirstOrDefault(e => string.Equals(e.Name, norm, StringComparison.OrdinalIgnoreCase));
            if (dup is not null && dup.IsDxfDraft) return "DXF_OVERWRITE_FORBIDDEN";
            if (dup is not null && dup.ProfileCode != Shell.CurrentProfileCode) return "PROFILE_MISMATCH";
            if (dup is not null && dup.PartId != wp.PartId) { _stagedSaveAs = (dup.PartId, norm, dup.Revision); LastSaveAsTask = null; IsPartMenuOpen = false; Shell.RaiseShellChanged(); return null; }
            var c = wp.Clone(); string nextId = dup?.PartId ?? $"PART-{++_partSeq:D4}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
            var cand = new WorkingPartState(nextId, norm, c.InputRevision + 1, c.ThicknessTicks, c.MaterialId, c.PunchId, c.DieId, c.Bends, false) { IsUnnamed = false, SavedRevision = dup?.Revision ?? 0 }.CopyMetaFrom(c);
            IsPartMenuOpen = false; LastSaveAsTask = DeferSaveAsCommitAsync(cand); return null;
        });
    }
    private async Task<bool> DeferSaveAsCommitAsync(WorkingPartState cand) { await Task.Yield(); return await CommitSaveCandidateAsync(cand, CancellationToken.None); }
    public Task<bool> ConfirmSaveAsOverwriteAsync(CancellationToken ct = default)
    {
        if (_stagedSaveAs is not { } st || Shell.WorkingPart is not { } wp) return Task.FromResult(false);
        var dup = Shell.Catalog.GetEntries("NC", "PARTS_MAIN").FirstOrDefault(e => e.PartId == st.TargetPartId);
        if (dup is not null && (dup.IsDxfDraft || dup.ProfileCode != Shell.CurrentProfileCode)) return Task.FromResult(Fail(dup.IsDxfDraft ? "DXF_OVERWRITE_FORBIDDEN" : "PROFILE_MISMATCH"));
        var c = wp.Clone(); _stagedSaveAs = null;
        return LastSaveAsTask = CommitSaveCandidateAsync(new WorkingPartState(st.TargetPartId, st.Name, c.InputRevision + 1, c.ThicknessTicks, c.MaterialId, c.PunchId, c.DieId, c.Bends, false) { IsUnnamed = false, SavedRevision = dup?.Revision ?? st.BaseRevision }.CopyMetaFrom(c), ct);
    }
    public void CancelSaveAsOverwrite() { string? name = _stagedSaveAs?.Name; _stagedSaveAs = null; OpenSavePartAs(name); Shell.RaiseShellChanged(); }

    private async Task<bool> CommitSaveCandidateAsync(WorkingPartState cand, CancellationToken ct)
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            string? prevBendId = Shell.ActiveBendId;
            var res = await Shell.IpcClient.SendCommandAsync("SavePart", JsonSerializer.Serialize(cand.ToDto(Shell.Localizer.CurrentLanguage), ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "SAVE_PART_REJECTED");
            if (Shell.LatestSnapshot?.Parts.FirstOrDefault(p => p.PartId == cand.PartId) is { } saved)
            {
                var nextWp = WorkingPartState.FromDto(saved, cand.InputRevision, cand); nextWp.IsUnnamed = false;
                Shell.LoadWorkingPart(nextWp, prevBendId is not null && nextWp.Bends.Any(b => b.BendId == prevBendId) ? prevBendId : nextWp.Bends.FirstOrDefault()?.BendId, clearDirty: true);
            }
            else Shell.LoadWorkingPart(cand, prevBendId, clearDirty: true);
            Shell.SyncWorkflowPartCommit(); IsPartMenuOpen = false; LastErrorCode = null;
            if (_pendingDirtyIntent is { } intent) { _pendingDirtyIntent = null; CompleteDirtyIntent(intent); }
            Shell.RaiseShellChanged(); return true;
        }
        finally { Shell.EndIpcBusy(); }
    }

    public bool RequestNewPart() { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return false; IsNewTypePopupOpen = true; Shell.RaiseShellChanged(); return true; }
    public bool SelectNewPartType(string kind) { if (kind == "GRAPHICAL_2D") { LastGateNoticeCode = "GRAPHICAL_2D_DEFERRED"; Shell.RaiseShellChanged(); return false; } if (kind != "NUMERICAL") return false; if (CheckWriteGates() is { } g) return Fail(g); if (Shell.IsPartDirty) { _pendingDirtyIntent = "NEW_NUMERICAL"; Shell.RaiseShellChanged(); return false; } ExecuteNewNumericalPart(); return true; }
    public bool RequestLoadPart() { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return false; IsPartMenuOpen = false; return Shell.NavigateTo("PB02", new Pb02ProgramsViewModel(Shell)); }
    public bool RequestDeletePart(string? targetPartId = null) { if (CheckWriteGates() is { } g) return Fail(g); string? pid = targetPartId ?? Shell.WorkingPart?.PartId; if (string.IsNullOrWhiteSpace(pid)) return Fail("NO_TARGET_PART"); _deleteCandidatePartId = pid; if (Shell.WorkingPart?.PartId == pid && Shell.IsPartDirty) { _pendingDirtyIntent = "DELETE_PART"; Shell.RaiseShellChanged(); return false; } Shell.RaiseShellChanged(); return true; }

    public async Task<bool> ConfirmDeletePartAsync(CancellationToken ct = default)
    {
        if (_deleteCandidatePartId is not { } pid || CheckWriteGates() is not null || !Shell.TryBeginIpcBusy()) return false;
        try
        {
            if (Shell.LatestSnapshot?.Parts.Any(p => p.PartId == pid) == true) { var res = await Shell.IpcClient.SendCommandAsync("DeletePart", JsonSerializer.Serialize(new { partId = pid }, ContractJson.DefaultOptions), ct: ct); if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "DELETE_PART_REJECTED"); }
            if (Shell.WorkingPart?.PartId == pid) { Shell.LoadWorkingPart(null, null, clearDirty: true); Shell.SyncDeletedPartInReturnStack(pid); }
            _deleteCandidatePartId = null; IsPartMenuOpen = false; Shell.RaiseShellChanged(); return true;
        }
        finally { Shell.EndIpcBusy(); }
    }

    public async Task<bool> DirtyGuardSaveAsync(CancellationToken ct = default) => _pendingDirtyIntent is not null && await SavePartAsync(ct);
    public bool DirtyGuardDiscard() { if (_pendingDirtyIntent is not { } intent) return false; _pendingDirtyIntent = null; Shell.IsPartDirty = false; return CompleteDirtyIntent(intent); }
    public void DirtyGuardCancel() { _pendingDirtyIntent = null; _deleteCandidatePartId = null; Shell.RaiseShellChanged(); }
    private bool CompleteDirtyIntent(string intent) { if (intent == "NEW_NUMERICAL") { ExecuteNewNumericalPart(); return true; } if (intent == "DELETE_PART") { Shell.RaiseShellChanged(); return true; } return false; }
    private void ExecuteNewNumericalPart() { var wp = new WorkingPartState($"UNSAVED-{++_partSeq:D4}", string.Empty, 1, 100, "MAT-S235-3MM", "PUNCH-STD-86", "DIE-V24-88", [new("B-1", 900, 50_000, 0) { CalculationStatus = CalculationStatus.NeedsData }], false) { IsUnnamed = true }; Shell.Preferences.SeedInitialNewPart(wp); IsNewTypePopupOpen = false; IsPartMenuOpen = false; Shell.LoadWorkingPart(wp, "B-1", clearDirty: false); Shell.IsPartDirty = true; Shell.RaiseShellChanged(); }

    public bool PreviousBend() { if (Shell.WorkingPart is not { } wp || Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || ActiveBendIndex <= 0) return false; Shell.SelectWorkflowBend(wp.Bends[ActiveBendIndex - 1].BendId); return true; }
    public bool NextOrAddBend() { if (Shell.WorkingPart is not { Bends.Count: > 0 } wp || Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return false; int idx = ActiveBendIndex; if (idx < wp.Bends.Count - 1) { Shell.SelectWorkflowBend(wp.Bends[idx + 1].BendId); return true; } if (CheckWriteGates() is { } g) return Fail(g); if (wp.Bends[idx].IsLocked || wp.Bends[idx].StepGroupId is not null) return Fail("STEP_GROUP_EDIT_LOCKED"); var added = wp.Bends[idx].CloneForInsert(Shell.NextBendId(wp)); wp.Bends.Add(added); wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.SelectWorkflowBend(added.BendId); Shell.SyncWorkflowPartCommit(); return true; }
    public void OpenStepActionPopup() { if (!Shell.Keypad.IsOpen && !Shell.ScreenCleaning.IsActive) { IsStepPopupOpen = true; Shell.RaiseShellChanged(); } }
    public bool InsertBendAfterCurrent() { if (CheckWriteGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { Bends.Count: > 0 } wp || ActiveBend is not { } ab) return Fail("NO_ACTIVE_PART"); if (ab.IsLocked || ab.StepGroupId is not null) return Fail("STEP_GROUP_EDIT_LOCKED"); int idx = ActiveBendIndex; var ins = ab.CloneForInsert(Shell.NextBendId(wp)); wp.Bends.Insert(idx + 1, ins); for (int i = idx + 2; i < wp.Bends.Count; i++) { wp.Bends[i].Calculation = null; wp.Bends[i].CalculationStatus = CalculationStatus.Stale; } wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; IsStepPopupOpen = false; Shell.SelectWorkflowBend(ins.BendId); Shell.SyncWorkflowPartCommit(); return true; }
    public bool DeleteCurrentBend() { if (CheckWriteGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp || ActiveBend is not { } ab || wp.Bends.Count <= 1) return Fail("CANNOT_DELETE_LAST_BEND"); if (ab.IsLocked || ab.StepGroupId is not null) return Fail("STEP_GROUP_EDIT_LOCKED"); int idx = ActiveBendIndex; wp.Bends.RemoveAt(idx); foreach (var b in wp.Bends) { b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; } string surv = wp.Bends[Math.Min(idx, wp.Bends.Count - 1)].BendId; wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; IsStepPopupOpen = false; Shell.SelectWorkflowBend(surv); Shell.SyncWorkflowPartCommit(); return true; }
    public bool GoToBend(int oneBasedStep) { if (Shell.WorkingPart is not { } wp || Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || oneBasedStep < 1 || oneBasedStep > wp.Bends.Count) return false; IsStepPopupOpen = false; Shell.SelectWorkflowBend(wp.Bends[oneBasedStep - 1].BendId); return true; }
    public bool ToggleSkipCurrentBend() { if (CheckWriteGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp || ActiveBend is not { } b) return Fail("NO_ACTIVE_BEND"); if (b.IsLocked || b.StepGroupId is not null) return Fail("STEP_GROUP_EDIT_LOCKED"); b.IsSkipped = !b.IsSkipped; wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; IsStepPopupOpen = false; Shell.SyncWorkflowPartCommit(); Shell.RaiseShellChanged(); return true; }

    public bool CycleMaterialInPlace()
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp) return Fail("NO_ACTIVE_PART");
        var mats = Shell.Materials.GetMaterials();
        if (mats.Count < 2) { LastGateNoticeCode = "SINGLE_MATERIAL_CONFIGURED"; Shell.RaiseShellChanged(); return false; }
        int cur = mats.ToList().FindIndex(m => m.MaterialId == wp.MaterialId); var next = mats[(cur + 1) % mats.Count];
        wp.MaterialId = next.MaterialId; if (next.NominalUtsMpa is double uts) wp.SigmaTicks = (long)Math.Round(uts * 10.0, MidpointRounding.AwayFromZero); wp.InputRevision++; wp.MachineReady = false; wp.InvalidateAllBends();
        Shell.IsPartDirty = true; Shell.SyncWorkflowPartCommit(); Shell.RaiseShellChanged(); return true;
    }

    public bool EditThickness() => Shell.Keypad.Open("PB01", ActiveBend?.BendId, KeypadFieldSpecs.Thickness);
    public bool EditBendField(KeypadFieldSpec spec) => ActiveBend is { } b && Shell.Keypad.Open("PB01", b.BendId, spec);
    public bool TapDerivedDepthReadOnly() { LastGateNoticeCode = "DERIVED_DEPTH_READONLY"; Shell.RaiseShellChanged(); return false; }
    public void OpenLeftMenu() { IsLeftMenuOpen = true; Shell.RaiseShellChanged(); }
    public bool NavigateManualMovement() { IsLeftMenuOpen = false; return Shell.NavigateTo("PB09", new Pb09ManualViewModel(Shell)); }
    public bool NavigateSystemMenu() { IsLeftMenuOpen = false; return Shell.NavigateTo("NAV-MENU"); }
    public bool TapStatusZone() => Shell.NavigateTo("PB10", new Pb10StatusViewModel(Shell));
    public bool HoldStatusZone() { IsStatusConflictOpen = true; LastGateNoticeCode = "OEM_SEMI_CONFLICT_PDF12_VS_PDF32"; Shell.RaiseShellChanged(); return true; }
    public bool SelectOperatingMode(string mode) { if (Shell.IsPartDirty || mode is not ("AUTO" or "SEMI")) { LastGateNoticeCode = "MODE_SWITCH_GATED"; return false; } return Shell.TrySetOperatingMode(mode); }
    public bool OpenPunches() => Shell.NavigateTo("PB05", new Pb05PunchesViewModel(Shell));
    public bool OpenDies() => Shell.NavigateTo("PB06", new Pb06DiesViewModel(Shell));
    public bool TapPunch() => OpenPunches();
    public bool TapDie() => OpenDies();
    public bool HoldPunchOrientation() => ToggleToolOrientation(true);
    public bool HoldDieOrientation() => ToggleToolOrientation(false);
    public bool SelectBeamMode(string mode) { if (mode == "ANGLE_AIR") return true; LastGateNoticeCode = "BEAM_MODE_GATED_READONLY"; Shell.RaiseShellChanged(); return false; }
    public bool SelectXMode(string mode) { if (mode == "ABS") return true; LastGateNoticeCode = "X_MODE_MODEL_GATED"; Shell.RaiseShellChanged(); return false; }
    public bool SelectFingerKind(string kind) { if (CheckWriteGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp || ActiveBend is not { } b || kind is not ("STOP" or "SUPPORT" or "UNKNOWN")) return false; b.FingerStopKind = kind; b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.SyncWorkflowPartCommit(); Shell.RaiseShellChanged(); return true; }
    public bool OpenBendCorrections() => Shell.NavigateTo("PB08", new Pb08CorrectionsViewModel(Shell));
    public bool OpenSimulationPreview2D3D() => Shell.Keypad.IsOpen ? Fail("KEYPAD_BUFFER_OPEN") : Shell.ScreenCleaning.IsActive ? Fail("SCREEN_CLEANING_ACTIVE") : (IsPartMenuOpen || IsNewTypePopupOpen || IsDirtyGuardOpen || IsDeleteConfirmOpen || IsOverwriteConfirmOpen || IsStepPopupOpen || IsLeftMenuOpen || IsStatusConflictOpen) ? Fail("MODAL_OPEN") : Shell.NavigateTo("PB01-PREVIEW-2D3D", new Pb01Preview2D3DViewModel(Shell), focusElementId: "Pb01_Preview2D3DBtn");
    public bool OpenBendList() => Shell.NavigateTo("PB03", new Pb03BendListViewModel(Shell));
    public bool OpenBendingAttributes() => Shell.NavigateTo("PB04", new Pb04AttributesViewModel(Shell));
    public bool OpenMessagesPage() => Shell.NavigateTo("PB12", new Pb12MessagesViewModel(Shell));
    public void TriggerGatedControl(string controlId) { LastGateNoticeCode = controlId switch { "A12_STATION" => "GATE_VISI_STATION_DEFERRED", "A32_USER_BTN" => "GATE_OEM_USER_FUNCTION_UNMAPPED", "A33_UP" => "GATE_UP_HOLD_UNVERIFIED", "A35_BG_SETTING" => "GATE_BACKGAUGE_SETTING_UNMAPPED", "A36_F1" or "A37_F2" or "A38_F3" or "A39_F4" => "GATE_OEM_FUNCTION_KEY_UNMAPPED", "A41_PAGE_RIGHT" or "A42_PAGE_LEFT" => "GATE_TOOLBAR_PAGING_UNMAPPED", "A48_CAPTURE_TAP" => "CAPTURE_HOLD_2S_EXPLANATION", "A48_CAPTURE_HOLD" => CheckWriteGates() ?? (Shell.IsPartDirty ? "PART_DIRTY_LOCK" : "USB_UNAVAILABLE"), _ => "GATE_UNMAPPED" }; Shell.RaiseShellChanged(); }
    public async Task<bool> RequestStopAsync(CancellationToken ct = default) { if (Shell.WorkingPart is not null) Shell.WorkingPart.MachineReady = false; RunSlotState = "START"; Shell.RaiseShellChanged(); if (Shell.IsCoreDisconnected) return true; var res = await Shell.IpcClient.SendCommandAsync("TransportCommand", "{\"operation\":\"RequestStop\",\"parametersJson\":\"{}\"}", ct: ct); return res.Receipt.Outcome == OperationOutcome.Committed; }

    private bool ToggleToolOrientation(bool punch) { if (CheckWriteGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp) return false; if (punch) wp.PunchOrientation = wp.PunchOrientation == "STANDARD" ? "REVERSED" : "STANDARD"; else wp.DieOrientation = wp.DieOrientation == "STANDARD" ? "REVERSED" : "STANDARD"; foreach (var b in wp.Bends) { b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; } wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.SyncWorkflowPartCommit(); Shell.RaiseShellChanged(); return true; }
    private string FormatAxisActual(string axisId) => Shell.LatestSnapshot?.LatestTelemetry?.Axes.FirstOrDefault(a => a.AxisId == axisId && a.Quality == "VALID_SIM")?.EncoderMm is double mm ? mm.ToString("0.00", CultureInfo.InvariantCulture) : "—";
    private string? CheckWriteGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}