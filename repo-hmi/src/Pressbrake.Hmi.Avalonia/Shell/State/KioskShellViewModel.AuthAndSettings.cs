using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Features.MachineSettings;
using Pressbrake.Hmi.Avalonia.Pages;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed partial class KioskShellViewModel
{
    public bool FirstBootPinRequired => LatestSnapshot?.Auth.FirstBootPinRequired ?? false;
    public string? LastAuthOrProfileError { get; private set; }

    public Task<bool> ProvisionFirstBootAsync(
        string setupPin, string servicePin, string serviceKeyToken, CancellationToken ct = default)
        => SendAuthIpcAsync("AuthProvisionFirstBoot", new { setupPin, servicePin, serviceKeyToken }, ct);

    public Task<bool> UnlockSetupAsync(string pin, CancellationToken ct = default)
        => SendAuthIpcAsync("AuthUnlockSetup", new { pin }, ct);

    public Task<bool> UnlockServiceAsync(string pin, string serviceKeyToken, CancellationToken ct = default)
        => SendAuthIpcAsync("AuthUnlockService", new { pin, serviceKeyToken }, ct);

    public Task<bool> ChangePinAsync(
        UserRole targetRole, string currentPin, string newPin, CancellationToken ct = default)
        => SendAuthIpcAsync("AuthChangePin", new { targetRole, currentPin, newPin }, ct);

    public Task<bool> LockToOperatorAsync(CancellationToken ct = default)
        => SendAuthIpcAsync("AuthLock", new { }, ct);

    internal Dictionary<string, (string Name, string Comment)> KnownBackupMeta { get; } = new(StringComparer.Ordinal);
    internal DemoParametersWire? KnownStoredDemo { get; set; }
    internal DemoParametersWire? KnownRuntimeDemo { get; set; }
    internal string? KnownStoredDemoCommitBootId { get; set; }
    internal string KnownDemoStage { get; set; } = "IDLE";
    internal bool IsDemoBackupRecommended { get; set; }
    internal DemoParametersWire? LastDemoRecoveryPreimage { get; set; }
    internal (string Label, string TimeoutMs, string ModeEnum)? DemoDraftRaw { get; set; }

    internal DemoParametersWire GetOrInitStoredDemo()
        => KnownStoredDemo ??= LatestSnapshot?.ParametersQuit is { } pq
            ? new(pq.DemoLabel, pq.DemoTimeoutMs, pq.DemoModeEnum, 1) : new("DEMO", 1000, "A", 1);

    internal DemoParametersWire GetOrInitRuntimeDemo()
        => KnownRuntimeDemo ??= LatestSnapshot?.ParametersQuit is { } pq
            ? new(pq.DemoLabel, pq.DemoTimeoutMs, pq.DemoModeEnum, 1) : new("DEMO", 1000, "A", 1);

    internal bool HasDirtyDemoDraft => DemoDraftRaw is { } d && GetOrInitStoredDemo() is var st &&
        (d.Label, d.TimeoutMs, d.ModeEnum) !=
        (st.DemoLabel, st.DemoTimeoutMs.ToString(CultureInfo.InvariantCulture), st.DemoModeEnum);

    internal void RecordDemoApplyCommitted(DemoParametersWire next, string commitBootId)
    {
        var rt = GetOrInitRuntimeDemo();
        bool rst = (LatestSnapshot?.ParametersQuit?.RestartRequired ?? false) || next.DemoModeEnum != rt.DemoModeEnum;
        KnownStoredDemo = next;
        KnownStoredDemoCommitBootId = commitBootId;
        KnownDemoStage = rst ? "RESTART_REQUIRED" : "VERIFY_REQUIRED";
        IsDemoBackupRecommended = true;
        DemoDraftRaw = null;
    }

    internal void RecordDemoVerified(DemoParametersWire ver)
    {
        KnownStoredDemo = ver;
        KnownRuntimeDemo = ver;
        KnownDemoStage = "VERIFIED_SIM";
    }

    internal MachineSettingsSessionState? MachineSettingsState { get; set; }

    internal MachineSettingsSessionState GetOrInitMachineSettings()
        => MachineSettingsState ??= new(
            CurrentProfileCode == "Y" ? MachineProfileKind.SingleY : MachineProfileKind.DualY1Y2);

    internal bool HasDirtyMachineSettingsDraft => CurrentRole == UserRole.Service && MachineSettingsState?.IsDirty == true;

    internal void SyncAfterMachineSettingsProfileChange()
        => ApplyProfileSwitchPartAndReturnStack(
            CurrentProfileCode,
            WorkingPart is { } wp ? LatestSnapshot?.Parts.FirstOrDefault(p => p.PartId == wp.PartId) : null);

    internal bool HasExternalDirtyOwner => IsPartDirty || HasDirtyDemoDraft || HasDirtyMachineSettingsDraft ||
        (LatestSnapshot?.ParametersQuit?.DirtyOwners is { Count: > 0 });

    internal bool HasDirtyOwnerOrModal => HasExternalDirtyOwner || CurrentPageViewModel is
        Pb11PreferencesViewModel { IsDirty: true } or
        Pb11PreferencesViewModel { IsDirtyGuardOpen: true } or
        Pb11CustomizationViewModel { IsDirty: true } or
        Pb11CustomizationViewModel { HasActiveModal: true } or
        TransferViewModel { IsBusyOrDirty: true } or
        BackupRestoreViewModel { IsBusyOrDirty: true } or
        InformationViewModel { IsDetailOpen: true } or
        StatisticsViewModel { HasActiveModalOrBusy: true } or
        ServiceLogsViewModel { HasActiveModalOrBusy: true } or
        ParametersQuitViewModel { HasActiveModalOrDirty: true };

    public async Task<bool> SwitchMachineProfileAsync(string targetProfile, CancellationToken ct = default)
    {
        string? gate = Keypad.IsOpen || ScreenCleaning.IsActive ? "UI_MODAL_OPEN"
            : IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode
            : HasPendingUnknown || IsIpcBusy ? "PENDING_UNKNOWN_OPERATION"
            : HasDirtyOwnerOrModal ? "DIRTY_OWNER_BLOCKED"
            : CurrentRole != UserRole.Service ? IpcProtocolV1.AuthRoleForbiddenCode
            : !IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode
            : targetProfile is not ("Y" or "Y1Y2") ? "INVALID_MACHINE_PROFILE" : null;
        if (gate is not null || !TryBeginIpcBusy())
        {
            LastAuthOrProfileError = gate ?? "IO_BUSY";
            RaiseShellChanged();
            return false;
        }
        try
        {
            string payload = JsonSerializer.Serialize(new { targetProfile }, ContractJson.DefaultOptions);
            var res = await IpcClient.SendCommandAsync("SwitchMachineProfile", payload, ct: ct);
            if (res.Receipt.Outcome != OperationOutcome.Committed)
            {
                LastAuthOrProfileError = res.ValidationErrors
                    .FirstOrDefault(e => !e.StartsWith("DATA:", StringComparison.Ordinal)) ?? "SWITCH_PROFILE_REJECTED";
                return false;
            }
            LastAuthOrProfileError = null;
            var snapPart = WorkingPart is { } wp ? LatestSnapshot?.Parts.FirstOrDefault(p => p.PartId == wp.PartId) : null;
            ApplyProfileSwitchPartAndReturnStack(CurrentProfileCode, snapPart);
            (CurrentPageViewModel as Pb11CustomizationViewModel)?.SyncProfileIfClean();
            return true;
        }
        finally { EndIpcBusy(); }
    }

    public bool TrySwitchProfile(string profileCode)
    {
        if (Keypad.IsOpen || ScreenCleaning.IsActive || IsCoreDisconnected || HasPendingUnknown || IsIpcBusy ||
            !IsMachineStopped || CurrentRole != UserRole.Service || profileCode is not ("Y" or "Y1Y2") || HasDirtyOwnerOrModal)
        {
            if (HasDirtyOwnerOrModal) LastAuthOrProfileError = "DIRTY_OWNER_BLOCKED";
            return false;
        }
        lock (_sync)
        {
            _profileCode = profileCode;
            _sessionEpoch = $"SIM-EPOCH-{++_epochSeq}";
            _simSeq = 0;
            _simFrame = null;
            ResetEpochStopAndRawNoLock();
        }
        ApplyProfileSwitchPartAndReturnStack(profileCode, null);
        (CurrentPageViewModel as Pb11CustomizationViewModel)?.SyncProfileIfClean();
        RaiseShellChanged();
        return true;
    }

    private void ApplyProfileSwitchPartAndReturnStack(string nextProfile, PartProgramDto? snapPart)
    {
        if (WorkingPart is { } wp)
        {
            if (snapPart is not null) wp = WorkingPartState.FromDto(snapPart, wp.InputRevision + 1, wp);
            else wp.InputRevision++;
            foreach (var b in wp.Bends)
            {
                b.ApplyScopedInvalidation();
                b.BeamCorrectionMode = "COMMON_Y";
                b.ManualYTrimMm = 0;
                b.ManualY1TrimMm = 0;
                b.ManualY2TrimMm = 0;
                b.ManualCrowningTrimMm = 0;
                b.ManualForceOverrideKn = null;
            }
            wp.MachineReady = false;
            WorkingPart = wp;
        }
        if (_returnStack.Count > 0)
        {
            string? pid = WorkingPart?.PartId, sig = WorkingPart?.ComputeSignature();
            long rev = WorkingPart?.InputRevision ?? 0;
            var items = _returnStack.ToArray();
            Array.Reverse(items);
            _returnStack.Clear();
            foreach (var t in items)
                _returnStack.Push(pid is not null && t.PartId == pid
                    ? t with { ProfileCode = nextProfile, InputRevision = rev, PartSignature = sig, NeighborBendIds = BuildNeighbors(t.BendId) }
                    : t with { ProfileCode = nextProfile });
        }
    }

    private async Task<bool> SendAuthIpcAsync(string action, object payload, CancellationToken ct)
    {
        if (Keypad.IsOpen || ScreenCleaning.IsActive || IsCoreDisconnected || HasPendingUnknown || !TryBeginIpcBusy())
        {
            LastAuthOrProfileError = IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : "AUTH_GATED";
            RaiseShellChanged();
            return false;
        }
        try
        {
            var res = await IpcClient.SendCommandAsync(action, JsonSerializer.Serialize(payload, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome != OperationOutcome.Committed)
            {
                LastAuthOrProfileError = res.ValidationErrors
                    .FirstOrDefault(e => !e.StartsWith("DATA:", StringComparison.Ordinal)) ?? "AUTH_REJECTED";
                return false;
            }
            lock (_sync) _roleOverride = null;
            LastAuthOrProfileError = null;
            return true;
        }
        finally { EndIpcBusy(); }
    }
}
