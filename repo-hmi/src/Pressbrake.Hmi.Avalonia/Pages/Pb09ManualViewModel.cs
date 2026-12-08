using System.ComponentModel;
using System.Globalization;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record PendingStopRecord(string StopId, string SessionEpoch, string Scope, long MinSeq, long RequestedAtMs);
public sealed record ManualHoldIntent(int PointerId, string Target, string Direction, string SessionEpoch, long StartedAtMs, long LeaseExpiresAtMs);

public sealed class Pb09ManualViewModel : IDisposable
{
    private bool _manualPermit = true, _faultOverride, _inSync;
    private int _disposed;

    public Pb09ManualViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        BeamScope = IsDualYProfile ? "Y1_Y2_LINKED" : "Y";
        Shell.PropertyChanged += OnShellChanged;
    }

    public KioskShellViewModel Shell { get; }
    public bool IsDualYProfile => Shell.CurrentProfileCode == "Y1Y2";
    public string BeamScope { get; private set; }
    public string SelectedBackgaugeAxis => Shell.ManualSelectedBackgaugeAxis;
    public bool IsManualPermitGranted { get => _manualPermit; set { _manualPermit = value; if (!value && ActiveHold is not null) TerminateHold("PERMIT_LOST", requestStop: true); else Shell.RaiseShellChanged(); } }
    public bool HasActiveFault => _faultOverride || Shell.LatestSimFrame?.SequencerPhase == "FAULT" || Shell.LatestSnapshot?.LatestTelemetry?.CyclePhase == "Faulted" || Shell.LatestSnapshot?.Messages.Any(m => m.Severity == "ALARM" && m.Latched) == true;
    public bool IsViewAttached { get; private set; }
    public bool IsViewVisible { get; private set; } = true;
    public bool IsManualMenuOpen { get; private set; }
    public ManualHoldIntent? ActiveHold { get; private set; }
    public PendingStopRecord? PendingStop => Shell.PendingStop;
    public string StopState => Shell.StopState;
    public bool HasPendingStop => Shell.HasPendingStop;
    public string BeamYDisplay => !IsDualYProfile ? FormatFreshAxis("Y") : "—";
    public string BeamY1Display => IsDualYProfile ? FormatFreshAxis("Y1") : "—";
    public string BeamY2Display => IsDualYProfile ? FormatFreshAxis("Y2") : "—";
    public string SelectedAxisActualDisplay => FormatFreshAxis(SelectedBackgaugeAxis);
    public string ManualForceDisplay => "—";
    public string StatusLineDisplay => ActiveHold is { } h ? $"HOLD:{h.Target}:{h.Direction} | STOP:{StopState}" : $"IDLE | STOP:{StopState}{(DisabledReasonCode is { } r ? $" | {r}" : "")}";
    public string? DisabledReasonCode { get; private set; }
    public string? LastNoticeCode { get; private set; }
    public string? LastHoldEndReason { get; private set; }

    private void OnShellChanged(object? s, PropertyChangedEventArgs e) { if (Volatile.Read(ref _disposed) == 0) { if (Dispatcher.UIThread.CheckAccess()) SyncLiveGuards(); else Dispatcher.UIThread.Post(SyncLiveGuards); } }

    private void SyncLiveGuards()
    {
        if (Volatile.Read(ref _disposed) != 0 || _inSync) return;
        _inSync = true;
        try
        {
            string wantScope = IsDualYProfile ? "Y1_Y2_LINKED" : "Y";
            if (BeamScope != wantScope) BeamScope = wantScope;
            if (ActiveHold is not { } h) return;
            if (Shell.CurrentScreenId != "PB09") TerminateHold("SCREEN_LEFT");
            else if (!IsViewAttached || !IsViewVisible) TerminateHold("VIEW_HIDDEN");
            else if (Shell.Keypad.IsOpen) TerminateHold("KEYPAD_OPEN");
            else if (GetMg10AbortReason(h) is { } abort) TerminateHold(abort, requestStop: true);
            else if (Shell.NowMonoMs > h.LeaseExpiresAtMs) TerminateHold("HOLD_LEASE_EXPIRED");
        }
        finally { _inSync = false; }
    }

    private string? GetMg10AbortReason(ManualHoldIntent h) => Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE"
        : Shell.IsCoreDisconnected || h.SessionEpoch != Shell.SessionEpoch ? "CORE_DISCONNECTED"
        : Shell.HasPendingUnknown ? "PENDING_UNKNOWN_OPERATION"
        : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? "ROLE_DROPPED"
        : !_manualPermit ? "PERMIT_LOST"
        : HasActiveFault ? "FAULT_ACTIVE"
        : !HasFreshFeedbackForTarget(h.Target) ? "FEEDBACK_STALE_OR_ERROR"
        : !IsStoppedEvidenceFresh() ? IpcProtocolV1.MachineNotStoppedCode : null;

    public void AttachView(bool visible = true) { IsViewAttached = true; IsViewVisible = visible; Shell.RaiseShellChanged(); }
    public void SetViewVisible(bool visible) { IsViewVisible = visible; if (!visible) TerminateHold("VIEW_HIDDEN"); else Shell.RaiseShellChanged(); }
    public void DetachView() { IsViewAttached = false; TerminateHold("VIEW_DETACHED"); Shell.RaiseShellChanged(); }
    public void SetSimulatedFault(bool faulted) { _faultOverride = faulted; if (faulted && ActiveHold is not null) TerminateHold("FAULT_ACTIVE", requestStop: true); else Shell.RaiseShellChanged(); }

    public bool TapBrandMark() => FailNotice("NO_MACHINE_COMMAND");
    public bool TapBeamActual() => FailNotice("READONLY_FEEDBACK");
    public bool TapSelectedAxisActual() => FailNotice("READONLY_FEEDBACK");
    public bool TryEditManualForce() => FailNotice("HOLD_FORCE_MODEL_UNIT_LIMITS");
    public bool TryOperateUpperClamp() => FailNotice("HOLD_CLAMP_CAPABILITY");
    public bool TryOperateLowerClamp() => FailNotice("HOLD_CLAMP_CAPABILITY");
    public bool TryOperateCrowning() => FailNotice("HOLD_CROWNING_CAPABILITY");
    public bool TryTapRightTab() => FailNotice("HOLD_UNRESOLVED_PART");
    public bool HoldStatusZone() => FailNotice("MANUAL_STATUS_HOLD_DISABLED");

    public bool SelectBeamScope(string scope) { TerminateHold("BEAM_SCOPE_CHANGED"); if (scope is "Y1_ONLY" or "Y2_ONLY") return FailReason("HOLD_DEFERRED_INDEPENDENT_BEAM"); if ((!IsDualYProfile && scope == "Y") || (IsDualYProfile && scope == "Y1_Y2_LINKED")) { BeamScope = scope; DisabledReasonCode = null; Shell.RaiseShellChanged(); return true; } return FailReason("SCOPE_PROFILE_MISMATCH"); }
    public bool SelectBackgaugeAxis(string axisId) { TerminateHold("AXIS_CHANGED"); if (axisId is not ("X" or "R" or "Z1" or "Z2")) return FailNotice("INVALID_AXIS"); Shell.ManualSelectedBackgaugeAxis = axisId; Shell.RaiseShellChanged(); return true; }

    public bool BeginHold(int pointerId, string target, string direction)
    {
        _ = CheckHoldLease();
        if (target == "BEAM" && direction == "DOWN") return FailNotice("HOLD_PHYSICAL_PEDAL_CONTRACT");
        if (!(target == "BEAM" && direction == "UP") && !(target == SelectedBackgaugeAxis && target is "X" or "R" or "Z1" or "Z2" && direction is "MINUS" or "PLUS")) return FailReason("INVALID_HOLD_TARGET");
        if (ActiveHold is not null) return FailNotice(ActiveHold.PointerId == pointerId ? "HOLD_ALREADY_ACTIVE" : "HOLD_ALREADY_OWNED");
        string? gate = Shell.CurrentScreenId != "PB09" ? "NOT_MANUAL_SCREEN"
            : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE"
            : Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN"
            : IsManualMenuOpen ? "MANUAL_MENU_OPEN"
            : !IsViewAttached || !IsViewVisible ? "VIEW_NOT_ATTACHED"
            : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode
            : Shell.HasPendingUnknown ? "PENDING_UNKNOWN_OPERATION"
            : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode
            : !_manualPermit ? "MANUAL_PERMIT_MISSING"
            : HasActiveFault ? "FAULT_ACTIVE"
            : StopState is "STOP_REQUESTED" or "UNKNOWN_TIMEOUT" ? "PENDING_STOP_UNCONFIRMED"
            : !HasFreshFeedbackForTarget(target) ? "POSITION_FEEDBACK_STALE_OR_UNKNOWN"
            : !IsStoppedEvidenceFresh() ? IpcProtocolV1.MachineNotStoppedCode : null;
        if (gate is not null) return FailReason(gate);
        long now = Shell.NowMonoMs;
        ActiveHold = new(pointerId, target, direction, Shell.SessionEpoch, now, now + 1_200);
        DisabledReasonCode = null; LastNoticeCode = null; LastHoldEndReason = null; Shell.RaiseShellChanged(); return true;
    }

    public bool ReleaseHold(int pointerId, string reason = "POINTER_UP") { if (ActiveHold is null || ActiveHold.PointerId != pointerId) return false; TerminateHold(reason); return true; }

    public void TerminateHold(string reason, bool requestStop = false)
    {
        if (ActiveHold is { } h && !requestStop && reason == "FOCUS_LOST" && GetMg10AbortReason(h) is { } abort) { reason = abort; requestStop = true; }
        if (ActiveHold is null) { if (requestStop) { DisabledReasonCode = reason; Shell.RecordLocalStopRequest("PB09_HOLD_ABORT"); } return; }
        ActiveHold = null; LastHoldEndReason = reason;
        if (requestStop) { DisabledReasonCode = reason; Shell.RecordLocalStopRequest("PB09_HOLD_ABORT"); } else Shell.RaiseShellChanged();
    }

    public bool CheckHoldLease(long? nowMs = null) { if (ActiveHold is not { } h) return false; if ((nowMs ?? Shell.NowMonoMs) > h.LeaseExpiresAtMs || h.SessionEpoch != Shell.SessionEpoch) { TerminateHold("HOLD_LEASE_EXPIRED"); return false; } return true; }
    public void OpenManualMenu() { TerminateHold("MENU_OPENED"); IsManualMenuOpen = true; Shell.RaiseShellChanged(); }
    public void CloseManualMenu() { IsManualMenuOpen = false; Shell.RaiseShellChanged(); }
    public bool ReturnFromManual() { TerminateHold("NAVIGATE_RETURN"); IsManualMenuOpen = false; bool ok = Shell.ReturnToCaller(Shell.CreatePageViewModel); if (!ok) LastNoticeCode = Shell.NavigationRejectionCode ?? "RETURN_CONTEXT_INVALIDATED"; Shell.RaiseShellChanged(); return ok; }
    public bool OpenMachineStatusFromMenu() { TerminateHold("NAVIGATE_PB10"); IsManualMenuOpen = false; return Shell.NavigateTo("PB10", new Pb10StatusViewModel(Shell), pushReturnTicket: true, focusElementId: Shell.ManualSelectedBackgaugeAxis); }
    public bool TapStatusZone() { TerminateHold("NAVIGATE_PB10"); IsManualMenuOpen = false; return Shell.NavigateTo("PB10", new Pb10StatusViewModel(Shell), pushReturnTicket: true, focusElementId: Shell.ManualSelectedBackgaugeAxis); }
    public Task<bool> RequestStopAsync(CancellationToken ct = default) { TerminateHold("STOP_BUTTON"); return Shell.RequestCorrelatedStopAsync("PB09_MANUAL", ct); }
    public bool ConfirmCorrelatedStopEvidence(long seq, string sessionEpoch, bool stopped, bool anyMoving, string? stopId = null, string? scope = null) => Shell.ConfirmCorrelatedStopEvidence(seq, sessionEpoch, stopped, anyMoving, stopId, scope);

    private bool HasFreshFeedbackForTarget(string target) => target == "BEAM" ? (IsDualYProfile ? BeamY1Display != "—" && BeamY2Display != "—" : BeamYDisplay != "—") : FormatFreshAxis(target) != "—";
    private bool IsStoppedEvidenceFresh() => Shell.IsMachineStopped && Shell.LatestSimFrame is { StoppedEvidence: true, ClockDomain: "SIM_MONOTONIC", Source: "SIM-MAP-1" } f && f.SessionEpoch == Shell.SessionEpoch && Shell.NowMonoMs - f.SampledAtMs is >= 0 and <= 1_000 && (f.Axes?.All(a => !a.Moving) ?? true);
    private string FormatFreshAxis(string axisId) => !Shell.IsCoreDisconnected && Shell.LatestSimFrame is { ClockDomain: "SIM_MONOTONIC", Source: "SIM-MAP-1" } f && f.SessionEpoch == Shell.SessionEpoch && Shell.NowMonoMs - f.SampledAtMs is >= 0 and <= 1_000 && f.Axes?.FirstOrDefault(a => a.AxisId == axisId) is { Quality: "VALID_SIM", Source: "SIM_FEEDBACK", Unit: "mm", EncoderMm: double v } ? v.ToString("0.00", CultureInfo.InvariantCulture) : "—";
    private bool FailReason(string code) { DisabledReasonCode = code; LastNoticeCode = code; Shell.RaiseShellChanged(); return false; }
    private bool FailNotice(string code) { LastNoticeCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { if (Interlocked.Exchange(ref _disposed, 1) == 0) { Shell.PropertyChanged -= OnShellChanged; ActiveHold = null; } }
}
