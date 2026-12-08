using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record StatMetricRow(string Key, string LabelKey, string LifetimeText, string PeriodText, string SessionText, string Quality, string RawDetail, bool ResettablePeriod);

public sealed class StatisticsViewModel : IDisposable
{
    private string _lastMachine, _lastProfile;
    private string? _lastBoot, _pinMachine, _pinProfile, _pinBoot, _pinEpoch;
    private UserRole _lastRole, _pinRole;
    private (string BootId, long Rev)? _lastSnapKey;
    private long? _lastFreshMonoMs;
    private long _pinSnapRev;
    private bool _wasDisc, _disposed;

    public StatisticsViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _lastMachine = Shell.LatestSnapshot?.MachineId ?? Shell.IpcClient.MachineId ?? "DEMO";
        _lastProfile = Shell.CurrentProfileCode; _lastBoot = Shell.LatestSnapshot?.CurrentBootId; _lastRole = Shell.CurrentRole; _wasDisc = Shell.IsCoreDisconnected;
        if (!Shell.IsCoreDisconnected && Shell.LatestSnapshot is { } s0) { _lastSnapKey = (s0.CurrentBootId, s0.SnapshotRevision); _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs); }
        Shell.PropertyChanged += OnShellChanged;
    }

    public KioskShellViewModel Shell { get; }
    public static string FormatHoursTruncated(long ms) => ms < 0 ? "—" : FormattableString.Invariant($"{ms / 3_600_000L}.{((ms % 3_600_000L) * 100L) / 3_600_000L:D2} h");
    public bool IsStale => Shell.IsCoreDisconnected || _lastFreshMonoMs is null || Math.Max(0L, Shell.NowMonoMs - Math.Max(_lastFreshMonoMs.Value, Shell.IpcClient.LastPongMonoMs)) > IpcProtocolV1.HeartbeatTimeoutMs;
    public string OverallQuality => Shell.LatestSnapshot?.Statistics is not { } s ? "UNAVAILABLE" : IsStale ? "STALE" : s.IncompletePowerLossFlag ? "PARTIAL" : "CURRENT_DEMO";
    public bool HasIncompleteWarning => Shell.LatestSnapshot?.Statistics?.IncompletePowerLossFlag ?? false;
    public string BindingSummary => Shell.LatestSnapshot is { } s ? $"{s.MachineId} | {Shell.CurrentProfileCode} | {s.CurrentBootId} | r{s.SnapshotRevision}" : $"{Shell.IpcClient.MachineId ?? "—"} | {Shell.CurrentProfileCode} | — | r0";
    public IReadOnlyList<StatMetricRow> Metrics => BuildMetrics();
    public StatMetricRow? GetMetric(string key) => Metrics.FirstOrDefault(m => m.Key == key);
    public bool IsDetailOpen { get; private set; }
    public string? SelectedMetricKey { get; private set; }
    public StatMetricRow? SelectedMetric => SelectedMetricKey is { } k ? GetMetric(k) : null;
    public bool IsResetPreviewOpen { get; private set; }
    public bool IsCommittingReset { get; private set; }
    public string UiPhase { get; private set; } = "IDLE";
    public string ConfirmationInput { get; set; } = string.Empty;
    public string PreviewSummaryText => Shell.LatestSnapshot is not { } s ? string.Empty : $"{s.MachineId} | {Shell.SessionEpoch} | {s.CurrentBootId} | r{s.SnapshotRevision} | Period: {string.Join(", ", Metrics.Where(m => m.ResettablePeriod).Select(m => $"{m.Key}={m.PeriodText}"))}";
    public string ResetPreviewSummary => PreviewSummaryText;
    public bool CanResetPeriod => CheckResetGate() is null;
    public bool HasActiveModalOrBusy => IsDetailOpen || IsResetPreviewOpen || IsCommittingReset;
    public string? LastErrorCode { get; private set; }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (UiPhase == "UNKNOWN" && !Shell.HasPendingUnknown) UiPhase = "IDLE";
        if (!Shell.IsCoreDisconnected && Shell.LatestSnapshot is { } cs && (_wasDisc || _lastSnapKey != (cs.CurrentBootId, cs.SnapshotRevision))) { _lastSnapKey = (cs.CurrentBootId, cs.SnapshotRevision); _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs); }
        _wasDisc = Shell.IsCoreDisconnected;
        string mach = Shell.LatestSnapshot?.MachineId ?? _lastMachine, prof = Shell.CurrentProfileCode;
        string? boot = Shell.LatestSnapshot?.CurrentBootId ?? _lastBoot; var role = Shell.CurrentRole;
        _lastMachine = mach; _lastProfile = prof; _lastBoot = boot; _lastRole = role;
        if (IsResetPreviewOpen && !IsCommittingReset && (Shell.LatestSnapshot is not { } sn || (sn.MachineId, prof, sn.CurrentBootId, role, sn.SnapshotRevision, Shell.SessionEpoch) != (_pinMachine, _pinProfile, _pinBoot, _pinRole, _pinSnapRev, _pinEpoch)))
        {
            IsResetPreviewOpen = false; ConfirmationInput = string.Empty; UiPhase = "IDLE";
            LastErrorCode = role != UserRole.Service ? IpcProtocolV1.AuthRoleForbiddenCode : "PREVIEW_SCOPE_CHANGED";
        }
    }

    public bool SelectMetric(string key) { if (GetMetric(key) is null) return false; SelectedMetricKey = key; IsDetailOpen = true; Shell.RaiseShellChanged(); return true; }
    public void CloseDetail() { IsDetailOpen = false; SelectedMetricKey = null; Shell.RaiseShellChanged(); }

    public bool BeginResetPreview()
    {
        string? g = CheckResetGate(); if (g is not null || Shell.LatestSnapshot is not { } s) return Fail(g ?? "STATS_UNAVAILABLE");
        _pinMachine = s.MachineId; _pinProfile = Shell.CurrentProfileCode; _pinBoot = s.CurrentBootId; _pinRole = Shell.CurrentRole; _pinSnapRev = s.SnapshotRevision; _pinEpoch = Shell.SessionEpoch;
        IsDetailOpen = false; SelectedMetricKey = null; ConfirmationInput = string.Empty; IsResetPreviewOpen = true; UiPhase = "PREVIEW"; return Ok();
    }

    public void CancelResetPreview() { if (!IsCommittingReset) { IsResetPreviewOpen = false; ConfirmationInput = string.Empty; if (UiPhase == "PREVIEW") UiPhase = "IDLE"; LastErrorCode = null; Shell.RaiseShellChanged(); } }

    public async Task<bool> ConfirmResetPeriodAsync(CancellationToken ct = default)
    {
        if (!IsResetPreviewOpen) return Fail("NO_RESET_PREVIEW");
        string? g = CheckResetGate(); if (g is not null || Shell.LatestSnapshot is not { } s) return Fail(g ?? "STATS_UNAVAILABLE");
        if ((s.MachineId, Shell.CurrentProfileCode, s.CurrentBootId, Shell.CurrentRole, s.SnapshotRevision, Shell.SessionEpoch) != (_pinMachine, _pinProfile, _pinBoot, _pinRole, _pinSnapRev, _pinEpoch)) { IsResetPreviewOpen = false; ConfirmationInput = string.Empty; UiPhase = "IDLE"; return Fail(Shell.CurrentRole != UserRole.Service ? IpcProtocolV1.AuthRoleForbiddenCode : "PREVIEW_SCOPE_CHANGED"); }
        if (!string.Equals(ConfirmationInput, "RESET", StringComparison.Ordinal)) return Fail("CONFIRMATION_MISMATCH");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            IsCommittingReset = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
            var res = await Shell.IpcClient.SendCommandAsync("StatisticsResetPeriod", JsonSerializer.Serialize(new { confirmationText = "RESET" }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; IsResetPreviewOpen = false; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed) { UiPhase = "ERROR"; return Fail(res.ValidationErrors.FirstOrDefault(x => !x.StartsWith("DATA:", StringComparison.Ordinal)) ?? "STATS_RESET_REJECTED"); }
            _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs); IsResetPreviewOpen = false; ConfirmationInput = string.Empty; UiPhase = "COMPLETED"; return Ok();
        }
        finally { IsCommittingReset = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public bool HandleEscape() { if (IsDetailOpen) { CloseDetail(); return true; } if (IsResetPreviewOpen && !IsCommittingReset) { CancelResetPreview(); return true; } return !IsCommittingReset && NavigateBack(); }
    public bool NavigateBack() { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || IsCommittingReset) return Fail("MODAL_OPEN"); IsDetailOpen = false; SelectedMetricKey = null; if (IsResetPreviewOpen) { IsResetPreviewOpen = false; ConfirmationInput = string.Empty; UiPhase = "IDLE"; } return Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("PB01", pushReturnTicket: false); }

    private string? CheckResetGate() => IsCommittingReset ? "IO_BUSY" : Shell.CurrentRole != UserRole.Service ? IpcProtocolV1.AuthRoleForbiddenCode : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.LatestSnapshot?.Statistics is null ? "STATS_UNAVAILABLE" : IsStale ? "STATISTICS_STALE" : Shell.LatestSnapshot?.ParametersQuit?.RestartRequired == true ? "RESTART_REQUIRED_PENDING" : !Shell.IsMachineStopped || Shell.LatestSnapshot?.LatestTelemetry?.CyclePhase is not (null or "Idle" or "Stopped" or "Completed") ? IpcProtocolV1.MachineNotStoppedCode : Shell.HasPendingUnknown ? "PENDING_UNKNOWN_OPERATION" : Shell.IsIpcBusy ? "IO_BUSY" : Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || Shell.HasExternalDirtyOwner ? "DIRTY_OWNER_BLOCKED" : null;

    private IReadOnlyList<StatMetricRow> BuildMetrics()
    {
        var s = Shell.LatestSnapshot?.Statistics; string q = OverallQuality, pNote = Shell.Localizer["stat.pump_note"];
        if (s is null) return [new("bends", "stat.bends", "—", "—", "—", "UNAVAILABLE", "Snapshot unavailable", true), new("poweredMs", "stat.powered", "—", "—", "—", "UNAVAILABLE", "Snapshot unavailable", true), new("pumpMs", "stat.pump", "N/A", "N/A", "N/A", "N/A", pNote, false), new("runningMs", "stat.running", "—", "—", "—", "UNAVAILABLE", "Snapshot unavailable", true), new("alarmMs", "stat.alarm", "—", "—", "—", "UNAVAILABLE", "Snapshot unavailable", true), new("manualMs", "stat.manual", "—", "—", "—", "UNKNOWN", "Mode=MANUAL | UNKNOWN", true), new("programMs", "stat.program", "—", "—", "—", "UNKNOWN", "Mode=PROGRAM | UNKNOWN", true), new("autoMs", "stat.auto", "—", "—", "—", "UNKNOWN", "Mode=AUTO | UNKNOWN", true)];
        string lb = s.LifetimeBends.ToString(CultureInfo.InvariantCulture), pb = s.PeriodBends.ToString(CultureInfo.InvariantCulture), sb = s.SessionBends.ToString(CultureInfo.InvariantCulture);
        return [new("bends", "stat.bends", lb, pb, sb, q, $"Lifetime={lb}, Period={pb}, Session={sb} cycles", true), new("poweredMs", "stat.powered", FormatHoursTruncated(s.LifetimePowerMs), "—", "—", q, $"Lifetime={s.LifetimePowerMs} ms | Period/Session=UNKNOWN", true), new("pumpMs", "stat.pump", "N/A", "N/A", "N/A", "N/A", pNote, false), new("runningMs", "stat.running", "—", FormatHoursTruncated(s.PeriodRunningMs), "—", q, $"Period={s.PeriodRunningMs} ms | Lifetime/Session=UNKNOWN", true), new("alarmMs", "stat.alarm", "—", FormatHoursTruncated(s.PeriodAlarmMs), "—", q, $"Period={s.PeriodAlarmMs} ms | Lifetime/Session=UNKNOWN", true), new("manualMs", "stat.manual", "—", "—", "—", "UNKNOWN", "Mode=MANUAL | Duration=UNKNOWN", true), new("programMs", "stat.program", "—", "—", "—", "UNKNOWN", "Mode=PROGRAM | Duration=UNKNOWN", true), new("autoMs", "stat.auto", "—", "—", "—", "UNKNOWN", "Mode=AUTO | Duration=UNKNOWN", true)];
    }

    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { if (!_disposed) { _disposed = true; Shell.PropertyChanged -= OnShellChanged; } }
}
