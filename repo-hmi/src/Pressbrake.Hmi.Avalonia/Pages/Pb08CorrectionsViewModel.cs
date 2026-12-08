using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record AnglePreviewTicket(string TicketId, string ObservationId, string PartId, string BendId, long InputRevision, string SetupFingerprint, bool IsSampleMode, double TargetAngleDeg, double MeasuredAngleDeg, double OldCorrMm, double ProposedAngleDeltaDeg, double? ProposedCorrMm)
{
    public bool Consumed { get; internal set; }
    public string ProposedDisplayText => ProposedCorrMm is double pm ? $"{pm.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)} mm" : Math.Abs(ProposedAngleDeltaDeg) < 1e-6 ? "0.00 mm" : $"Δ{ProposedAngleDeltaDeg.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)}° (CORE_ON_APPLY)";
}
public sealed record CopyTargetCandidate(string BendId, int StepNumber, bool Included, string? ExcludeReason, string TargetSignature, string TargetSetupFingerprint);
public sealed record AngleCopyTicket(string TicketId, string PartId, string SourceBendId, long InputRevision, string SourceSetupFingerprint, double AngleCorrDeg, double DepthCorrMm, IReadOnlyList<CopyTargetCandidate> Candidates, IReadOnlyDictionary<string, string> AllBendSignatures) { public bool Consumed { get; internal set; } }

public sealed class Pb08CorrectionsViewModel : IDisposable
{
    private AnglePreviewTicket? _previewTicket;
    private string _initialFieldText = string.Empty;
    private bool _inRefresh, _hasCrown, _zMap = true, _syncFault;
    private int _disposed;
    private long _txSeq;

    public Pb08CorrectionsViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        Shell.PropertyChanged += OnShellPropertyChanged;
        RefreshOrArchiveStaleSetup();
    }

    public KioskShellViewModel Shell { get; }
    public WorkingBendState? ActiveBend => Shell.WorkingPart?.Bends.FirstOrDefault(b => b.BendId == Shell.ActiveBendId) ?? Shell.WorkingPart?.Bends.FirstOrDefault();
    public bool IsDualYProfile => Shell.CurrentProfileCode == "Y1Y2";
    public bool HasSessionChanges => Shell.IsPartDirty;
    public bool IsBendLengthValid => ActiveBend is { BendLengthEnabled: true, BendLengthTicks: > 0 };
    public string? PreconditionHintCode => IsBendLengthValid ? null : "CONFIGURE_BEND_LENGTH_IN_PB04";
    public bool HasCrowningCapability { get => _hasCrown; set { _hasCrown = value; Shell.RaiseShellChanged(); } }
    public bool IsZMappingAvailable { get => _zMap; set { _zMap = value; Shell.RaiseShellChanged(); } }
    public bool HasSyncFault { get => _syncFault; set { _syncFault = value; Shell.RaiseShellChanged(); } }
    public bool UseSampleTableOnly { get; set; }
    public bool CopyFilterAngle { get; private set; } = true; public bool CopyFilterPunch { get; private set; } = true;
    public bool CopyFilterDie { get; private set; } = true; public bool CopyFilterLength { get; private set; }
    public string EffectiveBeamMode => !IsDualYProfile ? "COMMON_Y" : ActiveBend?.BeamCorrectionMode ?? "COMMON_Y";
    public bool IsPinchPointAvailable => IsBendLengthValid && ActiveBend is { } b && b.CalculationStatus is not (CalculationStatus.NeedsData or CalculationStatus.OutOfDomain) && IsLiveToolsMatching(b);
    public string NominalAngleDisplay => ActiveBend is { } b ? $"{(b.AngleTicks / 10.0).ToString("0.0", CultureInfo.InvariantCulture)}°" : "—";
    public string MeasuredAngleDisplay => ActiveBend?.LastMeasuredAngleDeg is double m ? $"{m.ToString("0.0", CultureInfo.InvariantCulture)}°" : "—";
    public string CommonAngleCorrDisplay => ActiveBend is { HasAngleCorrectionApplied: true } b ? FmtSignedMm(b.DepthCorrectionMm) : "—";
    public string LeftAngleCorrDisplay => EffectiveBeamMode == "COMMON_Y" ? CommonAngleCorrDisplay : ActiveBend is { HasAngleCorrectionApplied: true, Y1IndepCorrMm: double y1 } ? FmtSignedMm(y1) : "—";
    public string RightAngleCorrDisplay => EffectiveBeamMode == "COMMON_Y" ? CommonAngleCorrDisplay : ActiveBend is { HasAngleCorrectionApplied: true, Y2IndepCorrMm: double y2 } ? FmtSignedMm(y2) : "—";
    public string CrowningTrimDisplay => IsDualYProfile && EffectiveBeamMode == "INDEP_Y1_Y2_CROWNING" && HasCrowningCapability && ActiveBend is { } b ? FmtSignedMm(b.ManualCrowningTrimMm) : "—";
    public string PinchPointBaseDisplay => IsPinchPointAvailable ? "161.00" : "—";
    public string PinchPointTrimDisplay => IsPinchPointAvailable && ActiveBend is { PinchPointTrimSet: true } b ? FmtSignedMm(b.PinchPointTrimMm) : "—";
    public string NominalThicknessDisplay => Shell.WorkingPart is { } wp ? $"{(wp.ThicknessTicks / 100.0).ToString("0.00", CultureInfo.InvariantCulture)} mm" : "—";
    public string BendLengthDisplay => IsBendLengthValid && ActiveBend is { } b ? $"{(b.BendLengthTicks / 100.0).ToString("0.00", CultureInfo.InvariantCulture)} mm" : "—";
    public string ToolGuidanceDegPerMmDisplay => "—";
    public string MachineTargetYDisplay => "—";
    public bool IsCopyVisible => EffectiveBeamMode == "COMMON_Y";
    public string? ActiveFieldId { get; private set; }
    public string FieldBufferText { get; private set; } = string.Empty;
    public bool IsImeComposing { get; private set; }
    public bool IsBufferDirty => ActiveFieldId is not null && FieldBufferText != _initialFieldText;
    public AnglePreviewTicket? ActivePreview => _previewTicket is { Consumed: false } t ? t : null;
    public bool IsResetConfirmOpen { get; private set; }
    public AngleCopyTicket? ActiveCopyTicket { get; private set; }
    public bool HasModalDialog => ActivePreview is not null || IsResetConfirmOpen || ActiveCopyTicket is not null;
    public bool HasActiveSubModal => HasModalDialog || IsBufferDirty;
    public IReadOnlyList<CorrectionHistoryEntry> CorrectionHistory => Shell.WorkingPart?.CorrectionHistory ?? [];
    public string? LastGateNoticeCode { get; private set; }
    public string? LastErrorCode { get; private set; }
    public string SubModalDetailText => ActivePreview is { } pv ? $"{FmtSignedMm(pv.OldCorrMm)} -> {pv.ProposedDisplayText}" : ActiveCopyTicket is { } ct ? string.Join(" | ", ct.Candidates.Select(c => $"{c.BendId}:{(c.Included ? "OK" : c.ExcludeReason)}")) : IsResetConfirmOpen ? "RESET_CONFIRM" : string.Empty;

    private void OnShellPropertyChanged(object? s, PropertyChangedEventArgs e)
    {
        if (Volatile.Read(ref _disposed) != 0) return;
        if (Dispatcher.UIThread.CheckAccess()) RefreshOrArchiveStaleSetup(); else Dispatcher.UIThread.Post(RefreshOrArchiveStaleSetup);
    }

    public void RefreshOrArchiveStaleSetup()
    {
        if (Volatile.Read(ref _disposed) != 0 || _inRefresh || Shell.WorkingPart is not { } wp) return;
        _inRefresh = true;
        try
        {
            bool changed = false;
            foreach (var b in wp.Bends)
            {
                if (!b.HasAngleCorrectionApplied || b.AppliedSetupFingerprint is not { } fp || fp == ComputeLiveSetupFingerprint(wp, b)) continue;
                ArchiveAndClearBendAngleCorr(wp, b, "SETUP_REVISION_CHANGED"); changed = true;
            }
            if (changed) { wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.SyncWorkflowPartCommit(); }
            if (ActivePreview is { } pv && (wp.PartId != pv.PartId || ActiveBend?.BendId != pv.BendId || wp.InputRevision != pv.InputRevision || (ActiveBend is { } ab && ComputeLiveSetupFingerprint(wp, ab) != pv.SetupFingerprint)))
                LastGateNoticeCode = "PREVIEW_STALE";
            if (changed) Shell.RaiseShellChanged();
        }
        finally { _inRefresh = false; }
    }

    public bool SelectBend(string bendId) => HasModalDialog ? Fail("MODAL_OPEN") : IsBufferDirty ? Fail("BUFFER_DIRTY_LOCK") : Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || Shell.WorkingPart is not { } wp || wp.Bends.All(b => b.BendId != bendId) ? Fail("BEND_SELECTION_BLOCKED") : SelectBendCore(bendId);
    private bool SelectBendCore(string bendId) { ClearFieldState(); Shell.SelectWorkflowBend(bendId); RefreshOrArchiveStaleSetup(); return Ok(); }
    public bool NavigateBack() => HasModalDialog ? Fail("MODAL_OPEN") : IsBufferDirty ? Fail("BUFFER_DIRTY_LOCK") : ClearFieldAndReturn();
    private bool ClearFieldAndReturn() { ClearFieldState(); return Shell.ReturnToCaller(Shell.CreatePageViewModel); }

    public bool SetBeamCorrectionMode(string mode)
    {
        RefreshOrArchiveStaleSetup();
        if (HasModalDialog) return Fail("MODAL_OPEN");
        if (IsBufferDirty) return Fail("BUFFER_DIRTY_LOCK");
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (mode is not ("COMMON_Y" or "INDEP_Y1_Y2" or "INDEP_Y1_Y2_CROWNING")) return Fail("INVALID_BEAM_MODE");
        if (!IsDualYProfile && mode != "COMMON_Y") return Fail("MODE_NOT_SUPPORTED_ON_PROFILE");
        if (mode == "INDEP_Y1_Y2_CROWNING" && !HasCrowningCapability) return Fail("CROWNING_CAPABILITY_MISSING");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b) return Fail("BEND_NOT_EDITABLE");
        if (b.BeamCorrectionMode == mode) return Ok();
        if (b.HasAngleCorrectionApplied) ArchiveAndClearBendAngleCorr(wp, b, "MODE_SWITCH");
        b.BeamCorrectionMode = mode; _previewTicket = null; ClearFieldState();
        return CommitLocalPartMutation(wp);
    }

    public bool BeginFieldEdit(string fieldId)
    {
        RefreshOrArchiveStaleSetup();
        if (HasModalDialog) return Fail("MODAL_OPEN");
        if (IsBufferDirty && fieldId != ActiveFieldId) return Fail("BUFFER_DIRTY_LOCK");
        if (fieldId == "ThicknessComp") return Fail("THICKNESS_COMP_LOCKED");
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (ActiveBend is not { IsLocked: false } b) return Fail("BEND_NOT_EDITABLE");
        if (fieldId == "TrimCrowning" && (!IsDualYProfile || EffectiveBeamMode != "INDEP_Y1_Y2_CROWNING" || !HasCrowningCapability)) return Fail("CROWNING_CAPABILITY_MISSING");
        if (fieldId == "TrimPinchPoint" && !IsPinchPointAvailable) return Fail("PINCH_POINT_UNAVAILABLE");
        if (fieldId is "CZ1" or "CZ2" && !IsZMappingAvailable) return Fail("Z_MAPPING_UNAVAILABLE");
        if (fieldId is not ("MeasuredAngle" or "TrimY" or "TrimY1" or "TrimY2" or "TrimCrowning" or "TrimPinchPoint" or "CX" or "CR" or "CZ1" or "CZ2")) return Fail("INVALID_FIELD");
        FieldBufferText = fieldId switch { "MeasuredAngle" => b.LastMeasuredAngleDeg?.ToString("0.0", CultureInfo.InvariantCulture) ?? string.Empty, "TrimY" => b.ManualYTrimMm.ToString("0.##", CultureInfo.InvariantCulture), "TrimY1" => b.ManualY1TrimMm.ToString("0.##", CultureInfo.InvariantCulture), "TrimY2" => b.ManualY2TrimMm.ToString("0.##", CultureInfo.InvariantCulture), "TrimCrowning" => b.ManualCrowningTrimMm.ToString("0.##", CultureInfo.InvariantCulture), "TrimPinchPoint" => b.PinchPointTrimSet ? b.PinchPointTrimMm.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty, "CX" => (b.CxTicks / 100.0).ToString("0.##", CultureInfo.InvariantCulture), "CR" => (b.CrTicks / 100.0).ToString("0.##", CultureInfo.InvariantCulture), "CZ1" => (b.Cz1Ticks / 100.0).ToString("0.##", CultureInfo.InvariantCulture), "CZ2" => (b.Cz2Ticks / 100.0).ToString("0.##", CultureInfo.InvariantCulture), _ => string.Empty };
        _initialFieldText = FieldBufferText; ActiveFieldId = fieldId; IsImeComposing = false; return Ok();
    }

    public void SetFieldBuffer(string raw, bool imeComposing = false) { FieldBufferText = raw ?? string.Empty; IsImeComposing = imeComposing; Shell.RaiseShellChanged(); }
    public void CancelFieldEdit() { ClearFieldState(); LastErrorCode = null; Shell.RaiseShellChanged(); }
    private void ClearFieldState() { ActiveFieldId = null; FieldBufferText = string.Empty; _initialFieldText = string.Empty; IsImeComposing = false; }

    public Task<bool> TryConfirmFieldAsync(CancellationToken ct = default)
    {
        if (ActiveFieldId is not { } fid) return Task.FromResult(Fail("NO_ACTIVE_FIELD"));
        if (HasModalDialog) return Task.FromResult(Fail("MODAL_OPEN"));
        if (IsImeComposing) return Task.FromResult(false);
        if (fid == "MeasuredAngle") return Task.FromResult(PreviewCommonAngle(FieldBufferText));
        if (!TryParseStrictDecimal(FieldBufferText, out double mm) || Math.Abs(mm) > 9999.99) return Task.FromResult(Fail("INVALID_MM_INPUT"));
        bool ok = fid switch { "TrimY" => CommitManualBeamTrim("Y", mm), "TrimY1" => CommitManualBeamTrim("Y1", mm), "TrimY2" => CommitManualBeamTrim("Y2", mm), "TrimCrowning" => CommitCrowningTrim(mm), "TrimPinchPoint" => CommitPinchPointTrim(mm), "CX" or "CR" or "CZ1" or "CZ2" => CommitBackgaugeTrim(fid, mm), _ => false };
        if (ok) ClearFieldState();
        return Task.FromResult(ok);
    }

    public bool PreviewCommonAngle(string rawMeasuredDeg)
    {
        RefreshOrArchiveStaleSetup();
        if (IsResetConfirmOpen || ActiveCopyTicket is not null) return Fail("MODAL_OPEN");
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (HasSyncFault) return Fail("SYNC_FAULT_ACTIVE");
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b) return Fail("BEND_NOT_EDITABLE");
        if (EffectiveBeamMode != "COMMON_Y") return Fail("MODEL_MISSING");
        if (!TryParseStrictDecimal(rawMeasuredDeg, out double mAng) || mAng <= 0.0 || (UseSampleTableOnly ? mAng > 180.0 : mAng >= 180.0)) return Fail("MEASURED_ANGLE_OUT_OF_DOMAIN");
        double target = b.AngleTicks / 10.0, oldMm = b.DepthCorrectionMm; double? propMm = null;
        if (UseSampleTableOnly)
        {
            if (b.AngleTicks != 900 || !IsLiveToolsMatching(b) || b.BendLengthTicks is not (50_000 or 65_000)) return Fail("SAMPLE_RESPONSE_MISSING");
            if (Math.Abs(mAng - 90.0) < 1e-6) propMm = 0.0;
            else if (Math.Abs(mAng - 92.0) < 1e-6) propMm = b.BendLengthTicks == 65_000 ? 0.09 : 0.12;
            else return Fail("SAMPLE_RESPONSE_MISSING");
        }
        else
        {
            int idx0 = wp.Bends.FindIndex(x => x.BendId == b.BendId);
            if (!TryFindMatchingSavedBend(wp, b, idx0, out _, out _)) return Fail("SAVED_CALCULATION_REQUIRED");
        }
        long seq = ++_txSeq; ClearFieldState();
        _previewTicket = new($"prv-{seq:D4}", $"OBS-{wp.PartId}-{b.BendId}-{seq:D4}", wp.PartId, b.BendId, wp.InputRevision, ComputeLiveSetupFingerprint(wp, b), UseSampleTableOnly, target, mAng, oldMm, Math.Round(target - mAng, 3), propMm);
        return Ok();
    }

    public async Task<bool> ApplyPreviewAsync(CancellationToken ct = default)
    {
        RefreshOrArchiveStaleSetup();
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (_previewTicket is null) return Fail("NO_PREVIEW_TICKET");
        if (_previewTicket.Consumed || Shell.WorkingPart?.ConsumedObservationIds.Contains(_previewTicket.ObservationId) == true) return Fail("OBSERVATION_ALREADY_APPLIED");
        if (CheckWriteGates() is { } g) return Fail(g);
        var t = _previewTicket;
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b || wp.PartId != t.PartId || b.BendId != t.BendId || wp.InputRevision != t.InputRevision || ComputeLiveSetupFingerprint(wp, b) != t.SetupFingerprint)
            return Fail("PREVIEW_STALE");
        int idx0 = wp.Bends.FindIndex(x => x.BendId == b.BendId); double pen = 0;
        if (!t.IsSampleMode)
        {
            if (!TryFindMatchingSavedBend(wp, b, idx0, out _, out var savedStep) || savedStep.Calculation is not { Status: CalculationStatus.CalculatedSim, PenetrationDepthMm: double spPen }) return Fail("SAVED_CALCULATION_REQUIRED");
            pen = spPen;
        }
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            double finalDepth = t.ProposedCorrMm ?? 0.0, finalAngCorr = t.ProposedAngleDeltaDeg;
            if (!t.IsSampleMode)
            {
                var res = await Shell.IpcClient.SendCommandAsync("ApplyAngleCorrection", JsonSerializer.Serialize(new { partId = wp.PartId, bendIndex = idx0 + 1, observationId = t.ObservationId, measuredAngleDeg = t.MeasuredAngleDeg, measuredLocation = "CENTER", observedAppliedDepthMm = pen }, ContractJson.DefaultOptions), ct: ct);
                if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "APPLY_CORRECTION_REJECTED");
                if (Shell.LatestSnapshot?.Parts.FirstOrDefault(p => p.PartId == wp.PartId)?.Bends.ElementAtOrDefault(idx0) is not { } sb) return Fail("SAVED_CALCULATION_REQUIRED");
                finalDepth = sb.DepthCorrectionMm; finalAngCorr = sb.AngleCorrectionDeg; b.Calculation = sb.Calculation; b.CalculationStatus = sb.Calculation?.Status ?? CalculationStatus.CalculatedSim;
            }
            if (b.HasAngleCorrectionApplied) ArchiveBendAngleCorr(wp, b, "SUPERSEDED");
            b.HasAngleCorrectionApplied = true; b.LastMeasuredAngleDeg = t.MeasuredAngleDeg; b.AngleCorrectionDeg = finalAngCorr; b.DepthCorrectionMm = finalDepth;
            b.Y1IndepCorrMm = null; b.Y2IndepCorrMm = null; b.CopiedFromBendId = null; b.AppliedSetupFingerprint = ComputeLiveSetupFingerprint(wp, b);
            t.Consumed = true; wp.TryRecordObservation(t.ObservationId); LastGateNoticeCode = null;
            return CommitLocalPartMutation(wp);
        }
        finally { Shell.EndIpcBusy(); }
    }

    public void CancelPreview() { _previewTicket = null; LastErrorCode = null; LastGateNoticeCode = null; Shell.RaiseShellChanged(); }

    public async Task<bool> ApplyDualMeasuredAnglesAsync(string obsId, double leftDeg, double rightDeg, CancellationToken ct = default)
    {
        RefreshOrArchiveStaleSetup();
        if (HasActiveSubModal) return Fail("MODAL_OPEN");
        if (!IsDualYProfile) return Fail("INDEPENDENT_Y1Y2_CORRECTION_FORBIDDEN");
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (EffectiveBeamMode is not ("INDEP_Y1_Y2" or "INDEP_Y1_Y2_CROWNING")) return Fail("DUAL_MODE_REQUIRED");
        if (string.IsNullOrWhiteSpace(obsId) || Shell.WorkingPart?.ConsumedObservationIds.Contains(obsId) == true) return Fail("OBSERVATION_ALREADY_APPLIED");
        if (!double.IsFinite(leftDeg) || leftDeg <= 0.0 || leftDeg >= 180.0 || !double.IsFinite(rightDeg) || rightDeg <= 0.0 || rightDeg >= 180.0) return Fail("MEASURED_ANGLE_OUT_OF_DOMAIN");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b) return Fail("BEND_NOT_EDITABLE");
        int idx0 = wp.Bends.FindIndex(x => x.BendId == b.BendId);
        if (!TryFindMatchingSavedBend(wp, b, idx0, out _, out var savedStep) || savedStep.Calculation is not { Status: CalculationStatus.CalculatedSim, PenetrationDepthMm: double pen }) return Fail("SAVED_CALCULATION_REQUIRED");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("ApplyDualAngleCorrection", JsonSerializer.Serialize(new { partId = wp.PartId, bendIndex = idx0 + 1, observationId = obsId, measuredAngleLeftDeg = leftDeg, measuredAngleRightDeg = rightDeg, observedAppliedDepthMm = pen }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "DUAL_CORRECTION_REJECTED");
            if (b.HasAngleCorrectionApplied) ArchiveBendAngleCorr(wp, b, "SUPERSEDED");
            if (Shell.LatestSnapshot?.Parts.FirstOrDefault(p => p.PartId == wp.PartId)?.Bends.ElementAtOrDefault(idx0) is { } sb) { b.Y1IndepCorrMm = sb.Y1IndepCorrMm; b.Y2IndepCorrMm = sb.Y2IndepCorrMm; b.AngleCorrectionDeg = sb.AngleCorrectionDeg; b.Calculation = sb.Calculation; b.CalculationStatus = sb.Calculation?.Status ?? CalculationStatus.CalculatedSim; }
            b.HasAngleCorrectionApplied = true; b.CopiedFromBendId = null; b.AppliedSetupFingerprint = ComputeLiveSetupFingerprint(wp, b);
            wp.TryRecordObservation(obsId); return CommitLocalPartMutation(wp);
        }
        finally { Shell.EndIpcBusy(); }
    }

    public bool SetManualBeamTrim(string target, double mm) => HasActiveSubModal ? Fail("MODAL_OPEN") : CommitManualBeamTrim(target, mm);
    private bool CommitManualBeamTrim(string target, double mm)
    {
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (!double.IsFinite(mm) || Math.Abs(mm) > 9999.99) return Fail("INVALID_MM_INPUT");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b) return Fail("BEND_NOT_EDITABLE");
        if (EffectiveBeamMode == "COMMON_Y") { if (target != "Y") return Fail("TRIM_TARGET_MODE_MISMATCH"); b.ManualYTrimMm = Math.Round(mm, 4); }
        else { if (target == "Y1") b.ManualY1TrimMm = Math.Round(mm, 4); else if (target == "Y2") b.ManualY2TrimMm = Math.Round(mm, 4); else return Fail("TRIM_TARGET_MODE_MISMATCH"); }
        return CommitLocalPartMutation(wp);
    }

    public bool SetCrowningTrim(double mm) => HasActiveSubModal ? Fail("MODAL_OPEN") : CommitCrowningTrim(mm);
    private bool CommitCrowningTrim(double mm) => !IsDualYProfile || EffectiveBeamMode != "INDEP_Y1_Y2_CROWNING" || !HasCrowningCapability ? Fail("CROWNING_CAPABILITY_MISSING") : !IsBendLengthValid ? Fail("BEND_LENGTH_REQUIRED") : !double.IsFinite(mm) || Math.Abs(mm) > 9999.99 ? Fail("INVALID_MM_INPUT") : CheckWriteGates() is { } g ? Fail(g) : Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b ? Fail("BEND_NOT_EDITABLE") : ((b.ManualCrowningTrimMm = Math.Round(mm, 4)) is var _) && CommitLocalPartMutation(wp);
    public bool SetPinchPointTrim(double mm) => HasActiveSubModal ? Fail("MODAL_OPEN") : CommitPinchPointTrim(mm);
    private bool CommitPinchPointTrim(double mm) => !IsBendLengthValid ? Fail("BEND_LENGTH_REQUIRED") : !IsPinchPointAvailable ? Fail("PINCH_POINT_UNAVAILABLE") : !double.IsFinite(mm) || Math.Abs(mm) > 9999.99 ? Fail("INVALID_MM_INPUT") : CheckWriteGates() is { } g ? Fail(g) : Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b ? Fail("BEND_NOT_EDITABLE") : (b.PinchPointTrimSet = true) && ((b.PinchPointTrimMm = Math.Round(mm, 4)) is var _) && CommitLocalPartMutation(wp);
    public bool SetBackgaugeTrim(string axis, double mm) => HasActiveSubModal ? Fail("MODAL_OPEN") : CommitBackgaugeTrim(axis, mm);
    private bool CommitBackgaugeTrim(string axis, double mm)
    {
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (axis is "CZ1" or "CZ2" && !IsZMappingAvailable) return Fail("Z_MAPPING_UNAVAILABLE");
        if (axis is not ("CX" or "CR" or "CZ1" or "CZ2") || !double.IsFinite(mm) || Math.Abs(mm) > 9999.99) return Fail("INVALID_MM_INPUT");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b) return Fail("BEND_NOT_EDITABLE");
        b.SetTicks(axis, (long)Math.Round(mm * 100.0, MidpointRounding.AwayFromZero)); return CommitLocalPartMutation(wp);
    }

    public bool TrySetThicknessCompensation(string? _) => Fail("THICKNESS_COMP_LOCKED");
    public bool OpenResetConfirm() { RefreshOrArchiveStaleSetup(); if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED"); if (IsBufferDirty) return Fail("BUFFER_DIRTY_LOCK"); if (HasModalDialog) return Fail("MODAL_OPEN"); if (ActiveBend is not { HasAngleCorrectionApplied: true }) return Fail("NO_APPLIED_CORRECTION"); ClearFieldState(); IsResetConfirmOpen = true; return Ok(); }
    public void CancelReset() { IsResetConfirmOpen = false; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public async Task<bool> ConfirmResetAsync(CancellationToken ct = default)
    {
        RefreshOrArchiveStaleSetup();
        if (!IsResetConfirmOpen) return Fail("NO_RESET_CONFIRM");
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (IsBufferDirty) return Fail("BUFFER_DIRTY_LOCK");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false, HasAngleCorrectionApplied: true } b) return Fail("NO_APPLIED_CORRECTION");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            int idx0 = wp.Bends.FindIndex(x => x.BendId == b.BendId);
            if (TryFindMatchingSavedBend(wp, b, idx0, out var sp, out _) && sp.Bends.Count == wp.Bends.Count)
            {
                var res = await Shell.IpcClient.SendCommandAsync("ResetAngleCorrection", JsonSerializer.Serialize(new { partId = wp.PartId, bendIndex = idx0 + 1 }, ContractJson.DefaultOptions), ct: ct);
                if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "RESET_CORRECTION_REJECTED");
                if (Shell.LatestSnapshot?.Parts.FirstOrDefault(p => p.PartId == wp.PartId)?.Bends.ElementAtOrDefault(idx0) is { } sb) { b.Calculation = sb.Calculation; b.CalculationStatus = sb.Calculation?.Status ?? b.CalculationStatus; }
            }
            ArchiveAndClearBendAngleCorr(wp, b, "RESET"); IsResetConfirmOpen = false;
            return CommitLocalPartMutation(wp);
        }
        finally { Shell.EndIpcBusy(); }
    }

    public bool OpenCopyDialog(bool filterAngle = true, bool filterPunch = true, bool filterDie = true, bool filterLength = false)
    {
        RefreshOrArchiveStaleSetup();
        if (!IsCopyVisible) return Fail("COPY_COMMON_MODE_ONLY");
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (IsBufferDirty) return Fail("BUFFER_DIRTY_LOCK");
        if (HasModalDialog) return Fail("MODAL_OPEN");
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { HasAngleCorrectionApplied: true } src) return Fail("NO_APPLIED_CORRECTION");
        ClearFieldState(); CopyFilterAngle = filterAngle; CopyFilterPunch = filterPunch; CopyFilterDie = filterDie; CopyFilterLength = filterLength;
        return RebuildCopyTicket(wp, src);
    }

    public bool ToggleCopyFilter(string filterName)
    {
        if (ActiveCopyTicket is null || Shell.WorkingPart is not { } wp || ActiveBend is not { HasAngleCorrectionApplied: true } src) return Fail("NO_COPY_TICKET");
        switch (filterName) { case "ANGLE": CopyFilterAngle = !CopyFilterAngle; break; case "PUNCH": CopyFilterPunch = !CopyFilterPunch; break; case "DIE": CopyFilterDie = !CopyFilterDie; break; case "LENGTH": CopyFilterLength = !CopyFilterLength; break; default: return Fail("INVALID_FILTER"); }
        return RebuildCopyTicket(wp, src);
    }

    private bool RebuildCopyTicket(WorkingPartState wp, WorkingBendState src)
    {
        long srcPRev = LivePunchRev(src), srcDRev = LiveDieRev(src);
        var list = new List<CopyTargetCandidate>(wp.Bends.Count);
        for (int i = 0; i < wp.Bends.Count; i++)
        {
            var tb = wp.Bends[i]; if (tb.BendId == src.BendId) continue;
            string? reason = tb.IsLocked ? "TARGET_LOCKED"
                : !tb.BendLengthEnabled || tb.BendLengthTicks <= 0 ? "TARGET_BEND_LENGTH_MISSING" : tb.BeamCorrectionMode != "COMMON_Y" ? "TARGET_INDEPENDENT_MODE"
                : tb.AngleTicks != src.AngleTicks ? "TECH_INCOMPATIBLE_ANGLE"
                : tb.PunchId != src.PunchId || tb.PunchToolRevision != src.PunchToolRevision || LivePunchRev(tb) != srcPRev ? "TECH_INCOMPATIBLE_PUNCH"
                : tb.DieId != src.DieId || tb.DieToolRevision != src.DieToolRevision || LiveDieRev(tb) != srcDRev || !IsLiveToolsMatching(tb) ? "TECH_INCOMPATIBLE_DIE"
                : CopyFilterAngle && tb.AngleTicks != src.AngleTicks ? "DIFF_ANGLE"
                : CopyFilterPunch && tb.PunchId != src.PunchId ? "DIFF_PUNCH"
                : CopyFilterDie && tb.DieId != src.DieId ? "DIFF_DIE"
                : CopyFilterLength && tb.BendLengthTicks != src.BendLengthTicks ? "DIFF_LENGTH" : null;
            list.Add(new(tb.BendId, i + 1, reason is null, reason, tb.FormatSig(), ComputeLiveSetupFingerprint(wp, tb)));
        }
        var allSigs = wp.Bends.ToDictionary(b => b.BendId, b => $"{b.FormatSig()}#{ComputeLiveSetupFingerprint(wp, b)}", StringComparer.Ordinal);
        ActiveCopyTicket = new($"cpy-{++_txSeq:D4}", wp.PartId, src.BendId, wp.InputRevision, ComputeLiveSetupFingerprint(wp, src), src.AngleCorrectionDeg, src.DepthCorrectionMm, list, allSigs);
        return Ok();
    }

    public void CancelCopy() { ActiveCopyTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public async Task<bool> ConfirmCopyAsync(CancellationToken ct = default)
    {
        RefreshOrArchiveStaleSetup();
        if (ActiveCopyTicket is not { Consumed: false } t) return Fail("NO_COPY_TICKET");
        if (!IsBendLengthValid) return Fail("BEND_LENGTH_REQUIRED");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || wp.PartId != t.PartId || wp.InputRevision != t.InputRevision || wp.Bends.Count != t.AllBendSignatures.Count) return Fail("COPY_CONFLICT_ABORTED");
        var src = wp.Bends.FirstOrDefault(b => b.BendId == t.SourceBendId);
        if (src is not { HasAngleCorrectionApplied: true } || ComputeLiveSetupFingerprint(wp, src) != t.SourceSetupFingerprint) return Fail("COPY_CONFLICT_ABORTED");
        if (wp.Bends.Any(b => !t.AllBendSignatures.TryGetValue(b.BendId, out string? sig) || $"{b.FormatSig()}#{ComputeLiveSetupFingerprint(wp, b)}" != sig)) return Fail("COPY_CONFLICT_ABORTED");
        var inc = t.Candidates.Where(c => c.Included).ToArray();
        if (inc.Length == 0) return Fail("ZERO_COPY_TARGETS");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            int srcIdx0 = wp.Bends.FindIndex(b => b.BendId == src.BendId);
            int[] tgtIdx0 = inc.Select(c => wp.Bends.FindIndex(b => b.BendId == c.BendId)).ToArray();
            bool canSyncIpc = TryFindMatchingSavedBend(wp, src, srcIdx0, out var sp0, out _) && sp0.Bends.Count == wp.Bends.Count && tgtIdx0.All(ti => TryFindMatchingSavedBend(wp, wp.Bends[ti], ti, out _, out _));
            if (canSyncIpc)
            {
                var res = await Shell.IpcClient.SendCommandAsync("CopyAngleCorrection", JsonSerializer.Serialize(new { partId = wp.PartId, sourceBendIndex = srcIdx0 + 1, targetBendIndices = tgtIdx0.Select(i => i + 1).ToArray() }, ContractJson.DefaultOptions), ct: ct);
                if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "COPY_CORRECTION_REJECTED");
            }
            var savedNow = canSyncIpc ? Shell.LatestSnapshot?.Parts.FirstOrDefault(p => p.PartId == wp.PartId) : null;
            foreach (int idx in tgtIdx0)
            {
                var tb = wp.Bends[idx];
                if (tb.HasAngleCorrectionApplied) ArchiveBendAngleCorr(wp, tb, "COPY_OVERWRITE");
                tb.HasAngleCorrectionApplied = true; tb.AngleCorrectionDeg = t.AngleCorrDeg; tb.DepthCorrectionMm = t.DepthCorrMm;
                tb.Y1IndepCorrMm = null; tb.Y2IndepCorrMm = null; tb.CopiedFromBendId = src.BendId; tb.LastMeasuredAngleDeg = null;
                tb.AppliedSetupFingerprint = ComputeLiveSetupFingerprint(wp, tb);
                if (savedNow is not null && idx < savedNow.Bends.Count) { tb.Calculation = savedNow.Bends[idx].Calculation; tb.CalculationStatus = tb.Calculation?.Status ?? tb.CalculationStatus; }
            }
            t.Consumed = true; ActiveCopyTicket = null;
            return CommitLocalPartMutation(wp);
        }
        finally { Shell.EndIpcBusy(); }
    }

    public void CancelActiveSubModal() { if (ActiveCopyTicket is not null) CancelCopy(); else if (IsResetConfirmOpen) CancelReset(); else if (ActivePreview is not null) CancelPreview(); else CancelFieldEdit(); }

    private bool TryFindMatchingSavedBend(WorkingPartState wp, WorkingBendState b, int idx0, out PartProgramDto sp, out BendStepDto sb)
    {
        sp = null!; sb = null!;
        if (Shell.LatestSnapshot?.Parts.FirstOrDefault(p => p.PartId == wp.PartId) is not { } fsp || idx0 < 0 || idx0 >= fsp.Bends.Count) return false;
        var fsb = fsp.Bends[idx0];
        if (b.CalculationStatus != CalculationStatus.CalculatedSim || fsb.Calculation is not { Status: CalculationStatus.CalculatedSim } || !IsLiveToolsMatching(b)) return false;
        if (fsp.MaterialId != wp.MaterialId || Math.Abs(fsp.ThicknessMm - wp.ThicknessTicks / 100.0) >= 1e-6 || fsp.PunchId != b.PunchId || fsp.DieId != b.DieId || Math.Abs(fsb.TargetAngleDeg - b.AngleTicks / 10.0) >= 1e-6 || Math.Abs(fsb.BendLengthMm - b.BendLengthTicks / 100.0) >= 1e-6) return false;
        sp = fsp; sb = fsb; return true;
    }

    private void ArchiveBendAngleCorr(WorkingPartState wp, WorkingBendState b, string reason) => wp.ArchiveCorrection(new(b.BendId, reason, b.BeamCorrectionMode, b.LastMeasuredAngleDeg, b.AngleCorrectionDeg, b.DepthCorrectionMm, b.Y1IndepCorrMm, b.Y2IndepCorrMm, b.CopiedFromBendId, b.AppliedSetupFingerprint));
    private void ArchiveAndClearBendAngleCorr(WorkingPartState wp, WorkingBendState b, string reason) { ArchiveBendAngleCorr(wp, b, reason); b.HasAngleCorrectionApplied = false; b.ArchivedMeasuredAngleDeg = b.LastMeasuredAngleDeg ?? b.ArchivedMeasuredAngleDeg; b.LastMeasuredAngleDeg = null; b.AngleCorrectionDeg = 0; b.DepthCorrectionMm = 0; b.Y1IndepCorrMm = null; b.Y2IndepCorrMm = null; b.CopiedFromBendId = null; b.AppliedSetupFingerprint = null; }
    private bool CommitLocalPartMutation(WorkingPartState wp) { wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.SyncWorkflowPartCommit(); return Ok(); }
    private long LivePunchRev(WorkingBendState b) => Shell.Tools.GetPunch(b.PunchId)?.Revision ?? b.PunchToolRevision;
    private long LiveDieRev(WorkingBendState b) => Shell.Tools.GetDie(b.DieId)?.Revision ?? b.DieToolRevision;
    private bool IsLiveToolsMatching(WorkingBendState b) => Shell.Tools.GetPunch(b.PunchId) is { GeometryUsable: true } p && p.Revision == b.PunchToolRevision && Shell.Tools.GetDie(b.DieId) is { GeometryUsable: true } d && d.Revision == b.DieToolRevision;
    private string ComputeLiveSetupFingerprint(WorkingPartState wp, WorkingBendState b) => FormattableString.Invariant($"{b.PunchId}@{LivePunchRev(b)}:{b.DieId}@{LiveDieRev(b)}:{wp.MaterialId}@{Shell.Materials.GetMaterial(wp.MaterialId)?.Revision ?? 1}:{wp.ThicknessTicks}:{wp.SigmaTicks}:{b.AngleTicks}:{b.BendLengthTicks}");
    private static string FmtSignedMm(double v) => $"{v.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)} mm";

    private static bool TryParseStrictDecimal(string? raw, out double value)
    {
        value = 0; if (string.IsNullOrWhiteSpace(raw)) return false;
        string s = raw.Trim(); if (s.Contains('e') || s.Contains('E')) return false;
        s = s.Replace(',', '.'); int dots = 0, digits = 0;
        for (int i = 0; i < s.Length; i++) { char c = s[i]; if (c is '+' or '-') { if (i != 0) return false; } else if (c == '.') { if (++dots > 1) return false; } else if (char.IsAsciiDigit(c)) digits++; else return false; }
        return digits > 0 && double.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    private string? CheckWriteGates() => HasSyncFault ? "SYNC_FAULT_ACTIVE" : Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { if (Interlocked.Exchange(ref _disposed, 1) == 0) Shell.PropertyChanged -= OnShellPropertyChanged; }
}
