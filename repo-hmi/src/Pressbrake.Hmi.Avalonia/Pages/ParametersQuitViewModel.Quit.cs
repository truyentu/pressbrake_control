using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed partial class ParametersQuitViewModel
{
    public async Task<bool> ApplyDemoAsync(CancellationToken ct = default)
    {
        if (!IsParametersMode) return Fail("WRONG_ENTRY_MODE");
        if (!IsDiffPreviewOpen || ActiveDiffPreview is null || _previewPin is not { } pin) return Fail("PREVIEW_REQUIRED");
        if (IsDemoEditorRestricted)
        { IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null; return Fail(IpcProtocolV1.AuthRoleForbiddenCode); }
        if (Shell.LatestSnapshot is not { } s0 || MakePreviewPin(s0, StoredDemo.DemoRevision) != pin)
        { IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null; return Fail("PREVIEW_BINDING_CHANGED"); }
        if (CheckDemoGate() is { } g) return Fail(g);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            Shell.LastDemoRecoveryPreimage = StoredDemo;
            _isSelfCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
            string payload = JsonSerializer.Serialize(new
            {
                expectedDemoRevision = pin.BaseRev, demoLabel = pin.RawLabel,
                demoTimeoutMs = pin.RawTimeout, demoModeEnum = pin.RawMode,
            }, ContractJson.DefaultOptions);
            var res = await Shell.IpcClient.SendCommandAsync("ParametersApplyDemo", payload, ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown)
            { UiPhase = "UNKNOWN"; IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<DemoParametersWire>(res) is not { } next)
            { UiPhase = "ERROR"; return Fail(FirstErr(res, "APPLY_DEMO_REJECTED")); }
            Shell.RecordDemoApplyCommitted(next, Shell.LatestSnapshot?.CurrentBootId ?? pin.BootId);
            _rawLabel = next.DemoLabel;
            _rawTimeout = next.DemoTimeoutMs.ToString(CultureInfo.InvariantCulture);
            _rawMode = next.DemoModeEnum;
            _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs);
            IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null; UiPhase = "COMPLETED"; return Ok();
        }
        finally { _isSelfCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> VerifyRuntimeReadbackAsync(CancellationToken ct = default)
    {
        if (!IsParametersMode) return Fail("WRONG_ENTRY_MODE");
        if (CheckDemoGate() is { } g) return Fail(g);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            _isSelfCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
            var res = await Shell.IpcClient.SendCommandAsync("ParametersVerifyReadback", "{}", ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<DemoParametersWire>(res) is not { } ver)
            { UiPhase = "ERROR"; return Fail(FirstErr(res, "VERIFY_READBACK_REJECTED")); }
            bool wasClean = !IsDemoDirty; Shell.RecordDemoVerified(ver);
            if (wasClean)
            { _rawLabel = ver.DemoLabel; _rawTimeout = ver.DemoTimeoutMs.ToString(CultureInfo.InvariantCulture); _rawMode = ver.DemoModeEnum; }
            _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs);
            UiPhase = "VERIFIED_SIM"; return Ok();
        }
        finally { _isSelfCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public bool NavigateToDirtyOwner(string ownerId)
    {
        if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return Fail("MODAL_OPEN");
        if (IsCommitting || Shell.HasPendingUnknown || QuitStage == "UNKNOWN") return Fail("PENDING_OPERATION_BLOCKED");
        return ownerId switch
        {
            "PART" => Shell.NavigateTo("PB01", rawBuffer: _entryMode),
            "PARAMETERS_DEMO" or "PARAMETERS" or "PARAMETERS_MACHINE" =>
                Shell.NavigateTo("PARAMETERS-QUIT", new ParametersQuitViewModel(Shell, "PARAMETERS"), rawBuffer: _entryMode),
            "PB05_PUNCH" or "PUNCH_LIB" => Shell.NavigateTo("PB05", rawBuffer: _entryMode),
            "PB06_DIE" or "DIE_LIB" => Shell.NavigateTo("PB06", rawBuffer: _entryMode),
            "PB07_MATERIAL" or "MATERIAL_LIB" => Shell.NavigateTo("PB07-CUSTOM", rawBuffer: _entryMode),
            "PB11_PREFERENCES" => Shell.NavigateTo("PB11-P1", rawBuffer: _entryMode),
            _ => Fail("UNKNOWN_DIRTY_OWNER"),
        };
    }

    public async Task<bool> PrepareQuitAsync(CancellationToken ct = default)
    {
        if (_inflightQuitCancel is { IsCompleted: false } inflight) await inflight;
        if (!IsQuitMode) return Fail("WRONG_ENTRY_MODE");
        string? g = CheckQuitGate();
        if (g is not null || Shell.LatestSnapshot is not { } s0) return Fail(g ?? IpcProtocolV1.CoreDisconnectedCode);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            _isSelfCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
            var res = await Shell.IpcClient.SendCommandAsync("QuitPrepare", "{}", ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { QuitStage = "UNKNOWN"; UiPhase = "UNKNOWN"; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<QuitTicketWire>(res) is not { } qt)
            { UiPhase = "ERROR"; return Fail(FirstErr(res, "QUIT_PREPARE_REJECTED")); }
            _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs);
            var sPost = Shell.LatestSnapshot ?? s0;
            QuitTicketId = qt.TicketId; _quitPin = MakeQuitPin(sPost, qt.PinnedBootId, qt.PinnedRole);
            QuitStage = "PREPARING_QUIT"; UiPhase = "PREPARED_QUIT"; return Ok();
        }
        finally { _isSelfCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> CancelQuitAsync(CancellationToken ct = default)
    {
        if (_inflightQuitCancel is { IsCompleted: false } inflight) await inflight;
        if (!IsQuitMode) return Fail("WRONG_ENTRY_MODE");
        if (IsCommitting || Shell.HasPendingUnknown || QuitStage == "UNKNOWN") return Fail("PENDING_OPERATION_BLOCKED");
        if (QuitStage is "PREPARING_QUIT" or "RELEASED_WAIT_GATES"
            && !Shell.IsCoreDisconnected && !IsOwnershipReleased && Shell.TryBeginIpcBusy())
        {
            async Task RunCancelIpcAsync()
            {
                try { _ = await Shell.IpcClient.SendCommandAsync("QuitCancel", "{}", ct: ct); }
                finally { Shell.EndIpcBusy(); }
            }
            var cancelTask = RunCancelIpcAsync();
            _inflightQuitCancel = cancelTask;
            try { await cancelTask; }
            finally { if (ReferenceEquals(_inflightQuitCancel, cancelTask)) _inflightQuitCancel = null; }
        }
        QuitTicketId = null; _quitPin = null;
        if (!IsOwnershipReleased && QuitStage != "CLOSED_SIM") QuitStage = "OPEN";
        UiPhase = "IDLE"; return Ok();
    }

    public async Task<bool> ConfirmQuitAsync(CancellationToken ct = default)
    {
        if (_inflightQuitCancel is { IsCompleted: false } inflight) await inflight;
        if (!IsQuitMode) return Fail("WRONG_ENTRY_MODE");
        if (QuitStage != "PREPARING_QUIT" || string.IsNullOrWhiteSpace(QuitTicketId) || _quitPin is not { } qp) return Fail("STALE_QUIT_TICKET");
        if (Shell.LatestSnapshot is not { } s0 || MakeQuitPin(s0, s0.CurrentBootId, Shell.CurrentRole) != qp)
        { QuitTicketId = null; _quitPin = null; QuitStage = "OPEN"; return Fail("STALE_QUIT_TICKET"); }
        if (CheckQuitGate() is { } g) return Fail(g);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            string? leaseBefore = Shell.IpcClient.LeaseId;
            _isSelfCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
            string payload = JsonSerializer.Serialize(new { ticketId = QuitTicketId }, ContractJson.DefaultOptions);
            var res = await Shell.IpcClient.SendCommandAsync("QuitConfirm", payload, ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { QuitStage = "UNKNOWN"; UiPhase = "UNKNOWN"; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed)
            {
                if (QuitLifecyclePhase == "RELEASED_WAIT_GATES")
                { IsOwnershipReleased = true; _releasedLeaseId = leaseBefore; QuitTicketId = null; QuitStage = "RELEASED_WAIT_GATES"; }
                UiPhase = "ERROR"; return Fail(FirstErr(res, "QUIT_CONFIRM_REJECTED"));
            }
            QuitTicketId = null; _quitPin = null; IsOwnershipReleased = true; _releasedLeaseId = leaseBefore;
            QuitStage = "CLOSED_SIM"; UiPhase = "CLOSED_SIM"; return Ok();
        }
        finally { _isSelfCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> ReconnectSessionAsync(CancellationToken ct = default)
    {
        if (_inflightQuitCancel is { IsCompleted: false } inflight) await inflight;
        if (IsCommitting || Shell.IsIpcBusy || !Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try
        {
            var hs = await Shell.IpcClient.ConnectAndHandshakeAsync(ct);
            if (!hs.Accepted) return Fail(hs.RejectionCode ?? IpcProtocolV1.CoreDisconnectedCode);
            IsOwnershipReleased = false; _releasedLeaseId = null; QuitTicketId = null; _quitPin = null;
            string ph = QuitLifecyclePhase;
            QuitStage = ph is "CLOSED_SIM" or "RELEASED_WAIT_GATES" or "PREPARING_QUIT" ? ph : "OPEN"; UiPhase = "IDLE";
            _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs); return Ok();
        }
        finally { Shell.EndIpcBusy(); }
    }

    public bool NavigateBack()
    {
        if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return Fail("MODAL_OPEN");
        if (IsCommitting || Shell.HasPendingUnknown || QuitStage == "UNKNOWN") return Fail("PENDING_OPERATION_BLOCKED");
        if (IsParametersMode && IsDirty) { IsBackDirtyGuardOpen = true; Shell.RaiseShellChanged(); return false; }
        if (_isSelfPendingRead) { _abandonedReadGen = ReadGeneration; _isSelfPendingRead = false; }
        MachineSettings.AbandonPendingRead();
        IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null; IsBackDirtyGuardOpen = false;
        return Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("PB01", pushReturnTicket: false);
    }

    public async Task<bool> HandleEscapeAsync(CancellationToken ct = default)
    {
        if (IsCommitting || Shell.HasPendingUnknown || QuitStage == "UNKNOWN") return Fail("PENDING_OPERATION_BLOCKED");
        if (IsParametersMode)
        {
            if (MachineSettings.IsDiffPreviewOpen) { MachineSettings.CancelDiffPreview(); return true; }
            if (IsDiffPreviewOpen) { CancelDiffPreview(); return true; }
            if (IsBackDirtyGuardOpen) { KeepEditing(); return true; }
            return NavigateBack();
        }
        return QuitStage == "PREPARING_QUIT" ? await CancelQuitAsync(ct) : NavigateBack();
    }

    private IReadOnlyList<string> BuildDirtyOwners()
    {
        var list = new List<string>();
        foreach (string o in Shell.LatestSnapshot?.ParametersQuit?.DirtyOwners ?? [])
        {
            if (string.IsNullOrWhiteSpace(o)) continue;
            string norm = o == "PARAMETERS" ? "PARAMETERS_DEMO" : o;
            if (!list.Contains(norm, StringComparer.Ordinal)) list.Add(norm);
        }
        if (Shell.IsPartDirty && !list.Contains("PART", StringComparer.Ordinal)) list.Add("PART");
        if ((IsDemoDirty || Shell.HasDirtyDemoDraft) && !list.Contains("PARAMETERS_DEMO", StringComparer.Ordinal)) list.Add("PARAMETERS_DEMO");
        if ((MachineSettings.IsDirty || Shell.HasDirtyMachineSettingsDraft) && !list.Contains("PARAMETERS_MACHINE", StringComparer.Ordinal))
            list.Add("PARAMETERS_MACHINE");
        return list;
    }

    internal string? CheckMachineSettingsGate() => CheckDemoGate();
    internal bool ReportMachineSettingsError(string code) => Fail(code);
    internal bool ReportMachineSettingsUnknown() { UiPhase = "UNKNOWN"; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
    internal bool ReportMachineSettingsSuccess()
    { if (!Shell.IsCoreDisconnected) _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs); return Ok(); }

    private bool IsFreshStopped()
    {
        if (!Shell.IsMachineStopped || Shell.LatestSnapshot?.LatestTelemetry is not
            { StoppedEvidence: true, CyclePhase: "Idle" or "Stopped" or "Completed", ClockQuality: "VALID_SIM" })
            return false;
        if (Shell.LatestSimFrame is { } sf && (!sf.StoppedEvidence || sf.Axes?.Any(a => a.Moving) == true)) return false;
        if (_lastFreshMonoMs is not { } fm) return false;
        long lastFresh = Math.Max(fm, Shell.IpcClient.LastPongMonoMs);
        return Shell.NowMonoMs >= lastFresh && Shell.NowMonoMs - lastFresh <= IpcProtocolV1.HeartbeatTimeoutMs;
    }

    private string? CheckDemoGate() => IsDemoEditorRestricted ? IpcProtocolV1.AuthRoleForbiddenCode
        : Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive ? "MODAL_OPEN"
        : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode
        : QuitLifecyclePhase == "CLOSED_SIM" || IsOwnershipReleased ? "SESSION_CLOSED_SIM"
        : IsCommitting || IsPendingRead || Shell.IsIpcBusy ? "IO_BUSY"
        : Shell.HasPendingUnknown || Shell.HasPendingStop ? "PENDING_OPERATION_BLOCKED"
        : !IsFreshStopped() ? IpcProtocolV1.MachineNotStoppedCode : null;

    private string? CheckQuitGate() => !Enum.IsDefined(Shell.CurrentRole) ? IpcProtocolV1.AuthRoleForbiddenCode
        : Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive ? "MODAL_OPEN"
        : QuitStage == "CLOSED_SIM" || QuitLifecyclePhase == "CLOSED_SIM" ? "ALREADY_CLOSED"
        : Shell.IsCoreDisconnected || IsOwnershipReleased ? IpcProtocolV1.CoreDisconnectedCode
        : Shell.LatestSnapshot?.ParametersQuit is null ? "OWNER_STATE_UNKNOWN"
        : IsCommitting || IsPendingRead || Shell.HasPendingUnknown || Shell.HasPendingStop || Shell.IsIpcBusy ? "PENDING_OPERATION_BLOCKED"
        : ActiveDirtyOwners.Count > 0 ? "DIRTY_OWNER_BLOCKED"
        : !IsFreshStopped() ? IpcProtocolV1.MachineNotStoppedCode : null;

    private static T? ParseData<T>(CommandResult r) where T : class
    {
        if (r.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal)) is not { } d) return null;
        try { return JsonSerializer.Deserialize<T>(d[5..], WireJson); } catch (JsonException) { return null; }
    }
    private static string FirstErr(CommandResult r, string fb) =>
        r.ValidationErrors.FirstOrDefault(e => !e.StartsWith("DATA:", StringComparison.Ordinal)) ?? fb;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true; Shell.PropertyChanged -= OnShellChanged;
        if (_isSelfPendingRead) { _abandonedReadGen = ReadGeneration; _isSelfPendingRead = false; }
        MachineSettings.AbandonPendingRead();
    }
}
