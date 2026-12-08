using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Features.MachineSettings;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record DemoParametersWire(string DemoLabel, int DemoTimeoutMs, string DemoModeEnum, long DemoRevision);
public sealed record DemoParametersPreviewWire(DemoParametersWire Before, DemoParametersWire After, bool WillRequireRestart);
public sealed record QuitTicketWire(string TicketId, string PinnedBootId, UserRole PinnedRole);

public sealed partial class ParametersQuitViewModel : IDisposable
{
    private static readonly JsonSerializerOptions WireJson = new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };
    private static readonly IReadOnlyList<string> RealGroups = ["CONTROLLER_DRIVE", "CALIBRATION_LIMITS", "SAFETY_GAINS"];
    private sealed record PreviewPin(
        string MachineId, string ProfileCode, string SessionEpoch, string BootId, string AuthSessionId,
        string SchemaStatus, UserRole Role, long BaseRev, string RawLabel, string RawTimeout, string RawMode);
    private sealed record QuitPin(
        string MachineId, string ProfileCode, string SessionEpoch, string BootId,
        string AuthSessionId, string SchemaStatus, UserRole Role);

    private string _entryMode, _rawLabel, _rawTimeout, _rawMode;
    private string _lastMachine, _lastProfile, _lastEpoch, _lastAuthSid, _lastSchema;
    private string? _lastBoot, _releasedLeaseId;
    private UserRole _lastRole;
    private (string BootId, long Rev)? _lastSnapKey;
    private long? _lastFreshMonoMs;
    private PreviewPin? _previewPin;
    private QuitPin? _quitPin;
    private Task? _inflightQuitCancel;
    private long _abandonedReadGen;
    private bool _wasDisc, _disposed, _isSelfCommitting, _isSelfPendingRead;

    public ParametersQuitViewModel(KioskShellViewModel shell, string entryMode = "PARAMETERS")
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        if (entryMode is not ("PARAMETERS" or "QUIT")) throw new ArgumentOutOfRangeException(nameof(entryMode));
        _entryMode = entryMode;
        var st = Shell.GetOrInitStoredDemo();
        var draft = Shell.DemoDraftRaw;
        _rawLabel = draft?.Label ?? st.DemoLabel;
        _rawTimeout = draft?.TimeoutMs ?? st.DemoTimeoutMs.ToString(CultureInfo.InvariantCulture);
        _rawMode = draft?.ModeEnum ?? st.DemoModeEnum;
        _lastMachine = Shell.LatestSnapshot?.MachineId ?? Shell.IpcClient.MachineId ?? "DEMO";
        _lastProfile = Shell.CurrentProfileCode; _lastEpoch = Shell.SessionEpoch;
        _lastAuthSid = Shell.LatestSnapshot?.Auth.SessionId ?? string.Empty; _lastSchema = SchemaStatus;
        _lastBoot = Shell.LatestSnapshot?.CurrentBootId; _lastRole = Shell.CurrentRole; _wasDisc = Shell.IsCoreDisconnected;
        if (!Shell.IsCoreDisconnected && Shell.LatestSnapshot is { } s0)
        {
            _lastSnapKey = (s0.CurrentBootId, s0.SnapshotRevision);
            _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs);
        }
        string initPhase = QuitLifecyclePhase;
        QuitStage = initPhase is "CLOSED_SIM" or "RELEASED_WAIT_GATES" or "PREPARING_QUIT" ? initPhase : "OPEN";
        if (initPhase is "CLOSED_SIM" or "RELEASED_WAIT_GATES")
        {
            IsOwnershipReleased = true;
            _releasedLeaseId = Shell.IpcClient.LeaseId;
        }
        MachineSettings = new MachineSettingsViewModel(this);
        Shell.PropertyChanged += OnShellChanged;
    }

    public KioskShellViewModel Shell { get; }
    public MachineSettingsViewModel MachineSettings { get; }
    public string EntryMode => _entryMode;
    public bool IsParametersMode => _entryMode == "PARAMETERS";
    public bool IsQuitMode => _entryMode == "QUIT";
    public string SchemaStatus => Shell.LatestSnapshot?.ParametersQuit?.SchemaStatus ?? "NO_SCHEMA";
    public IReadOnlyList<string> LockedRealGroups => RealGroups;
    public bool IsDemoEditorRestricted => Shell.CurrentRole != UserRole.Service;
    public DemoParametersWire StoredDemo => Shell.GetOrInitStoredDemo();
    public DemoParametersWire RuntimeDemo => Shell.GetOrInitRuntimeDemo();
    public bool IsStoredMatchingRuntime =>
        (StoredDemo.DemoLabel, StoredDemo.DemoTimeoutMs, StoredDemo.DemoModeEnum)
        == (RuntimeDemo.DemoLabel, RuntimeDemo.DemoTimeoutMs, RuntimeDemo.DemoModeEnum);
    public bool RestartRequired => Shell.LatestSnapshot?.ParametersQuit?.RestartRequired ?? false;
    public string DemoStage => Shell.KnownDemoStage;
    public bool IsBackupRecommended => Shell.IsDemoBackupRecommended;
    public DemoParametersWire? LastRecoveryPreimage => Shell.LastDemoRecoveryPreimage;
    public string RawDemoLabel { get => IsDemoEditorRestricted ? string.Empty : _rawLabel; set => SetRaw(ref _rawLabel, value); }
    public string RawDemoTimeoutMs { get => IsDemoEditorRestricted ? string.Empty : _rawTimeout; set => SetRaw(ref _rawTimeout, value); }
    public string RawDemoModeEnum { get => IsDemoEditorRestricted ? string.Empty : _rawMode; set => SetRaw(ref _rawMode, value); }
    private bool IsDemoDirty => IsParametersMode && !IsDemoEditorRestricted && (_rawLabel, _rawTimeout, _rawMode) != StoredRawTuple(StoredDemo);
    public bool IsDirty => IsDemoDirty || (IsParametersMode && MachineSettings.IsDirty);
    public long ReadGeneration { get; private set; }
    public bool IsPendingRead => _isSelfPendingRead || MachineSettings.IsPendingRead;
    public bool IsCommitting => _isSelfCommitting || MachineSettings.IsCommitting;
    public bool IsDiffPreviewOpen { get; private set; }
    public DemoParametersPreviewWire? ActiveDiffPreview { get; private set; }
    public bool IsBackDirtyGuardOpen { get; private set; }
    public string QuitLifecyclePhase => Shell.LatestSnapshot?.ParametersQuit?.QuitLifecyclePhase ?? "OPEN";
    public string QuitStage { get; private set; }
    public string? QuitTicketId { get; private set; }
    public bool IsOwnershipReleased { get; private set; }
    public bool IsOwnerRegistryKnown => !Shell.IsCoreDisconnected && !IsOwnershipReleased && Shell.LatestSnapshot?.ParametersQuit is not null;
    public IReadOnlyList<string> ActiveDirtyOwners => BuildDirtyOwners();
    public string UiPhase { get; private set; } = "IDLE";
    public string? LastErrorCode { get; private set; }
    public bool HasActiveModal => IsDiffPreviewOpen || MachineSettings.IsDiffPreviewOpen || IsBackDirtyGuardOpen
        || IsCommitting || QuitStage is "PREPARING_QUIT" or "RELEASED_WAIT_GATES" or "UNKNOWN";
    public bool HasActiveModalOrDirty => HasActiveModal || IsPendingRead || IsDirty;
    internal bool IsDisposed => _disposed;

    internal void RestoreEntryMode(string mode) { if (mode is "PARAMETERS" or "QUIT") _entryMode = mode; }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (UiPhase == "UNKNOWN" && !Shell.HasPendingUnknown) UiPhase = "IDLE";
        if (!Shell.IsCoreDisconnected && Shell.LatestSnapshot is { } cs
            && (_wasDisc || _lastSnapKey != (cs.CurrentBootId, cs.SnapshotRevision)))
        {
            _lastSnapKey = (cs.CurrentBootId, cs.SnapshotRevision);
            _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs);
        }
        _wasDisc = Shell.IsCoreDisconnected;
        if (!Shell.IsCoreDisconnected && Shell.IpcClient.LeaseId is { } lid && lid != _releasedLeaseId
            && QuitLifecyclePhase == "OPEN" && (IsOwnershipReleased || QuitStage == "CLOSED_SIM"))
        {
            IsOwnershipReleased = false; _releasedLeaseId = null; QuitStage = "OPEN";
        }
        string mach = Shell.LatestSnapshot?.MachineId ?? _lastMachine, prof = Shell.CurrentProfileCode, ep = Shell.SessionEpoch;
        string authSid = Shell.LatestSnapshot?.Auth.SessionId ?? _lastAuthSid, schema = SchemaStatus;
        string? boot = Shell.LatestSnapshot?.CurrentBootId ?? _lastBoot; var role = Shell.CurrentRole;
        bool scopeChg = (mach, prof, boot, ep, authSid, schema)
            != (_lastMachine, _lastProfile, _lastBoot, _lastEpoch, _lastAuthSid, _lastSchema);
        bool roleChg = role != _lastRole;
        _lastMachine = mach; _lastProfile = prof; _lastBoot = boot; _lastEpoch = ep;
        _lastAuthSid = authSid; _lastSchema = schema; _lastRole = role;
        if ((scopeChg || roleChg) && IsParametersMode)
        {
            bool msPv = MachineSettings.HasPreviewOrPin;
            MachineSettings.OnScopeOrRoleChanged(IsDemoEditorRestricted);
            if (_isSelfPendingRead) { _abandonedReadGen = ReadGeneration; _isSelfPendingRead = false; }
            if (msPv || IsDiffPreviewOpen || ActiveDiffPreview is not null || _previewPin is not null)
            {
                IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null;
                if (!IsCommitting) UiPhase = "IDLE";
                LastErrorCode = IsDemoEditorRestricted ? IpcProtocolV1.AuthRoleForbiddenCode : "PREVIEW_BINDING_CHANGED";
            }
            if (IsDemoEditorRestricted) IsBackDirtyGuardOpen = false;
        }
        if ((scopeChg || roleChg) && IsQuitMode && QuitStage == "PREPARING_QUIT" && !IsCommitting)
        {
            QuitTicketId = null; _quitPin = null; QuitStage = "OPEN"; LastErrorCode = "STALE_QUIT_TICKET";
        }
    }

    private void SetRaw(ref string field, string? val)
    {
        if (!IsParametersMode || IsDemoEditorRestricted || IsCommitting)
        {
            if (IsDemoEditorRestricted) LastErrorCode = IpcProtocolV1.AuthRoleForbiddenCode;
            Shell.RaiseShellChanged(); return;
        }
        string v = val ?? string.Empty; if (field == v) return; field = v;
        SyncDraftToShell();
        if (_previewPin is { } p && (_rawLabel, _rawTimeout, _rawMode) != (p.RawLabel, p.RawTimeout, p.RawMode))
        {
            IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null;
            if (UiPhase == "PREVIEWED") UiPhase = "IDLE";
        }
        Shell.RaiseShellChanged();
    }

    private void SyncDraftToShell() =>
        Shell.DemoDraftRaw = (_rawLabel, _rawTimeout, _rawMode) == StoredRawTuple(StoredDemo)
            ? null : (_rawLabel, _rawTimeout, _rawMode);

    private static (string, string, string) StoredRawTuple(DemoParametersWire s) =>
        (s.DemoLabel, s.DemoTimeoutMs.ToString(CultureInfo.InvariantCulture), s.DemoModeEnum);

    private PreviewPin MakePreviewPin(FullStateSnapshotDto s, long baseRev) =>
        new(s.MachineId, Shell.CurrentProfileCode, Shell.SessionEpoch, s.CurrentBootId, s.Auth.SessionId,
            s.ParametersQuit?.SchemaStatus ?? "NO_SCHEMA", Shell.CurrentRole, baseRev, _rawLabel, _rawTimeout, _rawMode);

    private QuitPin MakeQuitPin(FullStateSnapshotDto s, string bootId, UserRole role) =>
        new(s.MachineId, Shell.CurrentProfileCode, Shell.SessionEpoch, bootId, s.Auth.SessionId,
            s.ParametersQuit?.SchemaStatus ?? "NO_SCHEMA", role);

    public async Task<bool> TryWriteRealParametersAsync(CancellationToken ct = default)
    {
        if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return Fail("MODAL_OPEN");
        if (Shell.IsCoreDisconnected || IsOwnershipReleased) return Fail(IpcProtocolV1.CoreDisconnectedCode);
        if (IsCommitting || IsPendingRead || Shell.HasPendingUnknown || !Shell.TryBeginIpcBusy())
            return Fail(Shell.HasPendingUnknown ? "PENDING_OPERATION_BLOCKED" : "IO_BUSY");
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("ParametersWriteReal", "{}", ct: ct);
            return Fail(FirstErr(res, "REAL_PARAMETERS_NO_SCHEMA_LOCKED"));
        }
        finally { Shell.EndIpcBusy(); }
    }

    public async Task<bool> PreviewDiffAsync(CancellationToken ct = default)
    {
        if (!IsParametersMode) return Fail("WRONG_ENTRY_MODE");
        string? g = CheckDemoGate();
        if (g is not null || Shell.LatestSnapshot is not { } s0) return Fail(g ?? IpcProtocolV1.CoreDisconnectedCode);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        long gen = 0;
        try
        {
            gen = ++ReadGeneration; _isSelfPendingRead = true;
            var st = StoredDemo; var pin = MakePreviewPin(s0, st.DemoRevision);
            Shell.RaiseShellChanged();
            string payload = JsonSerializer.Serialize(new
            {
                expectedDemoRevision = st.DemoRevision, demoLabel = pin.RawLabel,
                demoTimeoutMs = pin.RawTimeout, demoModeEnum = pin.RawMode,
            }, ContractJson.DefaultOptions);
            var res = await Shell.IpcClient.SendCommandAsync("ParametersPreviewDemo", payload, ct: ct);
            if (_disposed || _abandonedReadGen >= gen || IsDemoEditorRestricted) return false;
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<DemoParametersPreviewWire>(res) is not { } pv)
            {
                IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null;
                return Fail(FirstErr(res, "PREVIEW_REJECTED"));
            }
            if (Shell.LatestSnapshot is not { } s1 || MakePreviewPin(s1, StoredDemo.DemoRevision) != pin)
            {
                IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null;
                return Fail("PREVIEW_BINDING_CHANGED");
            }
            _lastFreshMonoMs = Math.Max(Shell.NowMonoMs, Shell.IpcClient.LastPongMonoMs);
            _previewPin = pin; ActiveDiffPreview = pv; IsDiffPreviewOpen = true; UiPhase = "PREVIEWED"; return Ok();
        }
        finally { if (gen != 0 && ReadGeneration == gen) _isSelfPendingRead = false; Shell.EndIpcBusy(); }
    }

    public void CancelDiffPreview()
    {
        if (IsCommitting) return;
        IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null;
        if (UiPhase == "PREVIEWED") UiPhase = "IDLE";
        LastErrorCode = null; Shell.RaiseShellChanged();
    }

    public bool DiscardOwnDraft()
    {
        if (IsCommitting || Shell.HasPendingUnknown) return Fail("PENDING_OPERATION_BLOCKED");
        var st = StoredDemo;
        _rawLabel = st.DemoLabel;
        _rawTimeout = st.DemoTimeoutMs.ToString(CultureInfo.InvariantCulture);
        _rawMode = st.DemoModeEnum;
        Shell.DemoDraftRaw = null; MachineSettings.DiscardAllDrafts();
        IsDiffPreviewOpen = false; ActiveDiffPreview = null; _previewPin = null; IsBackDirtyGuardOpen = false;
        if (UiPhase == "PREVIEWED") UiPhase = "IDLE";
        return Ok();
    }

    public void KeepEditing() { IsBackDirtyGuardOpen = false; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool DiscardOwnAndBack() => DiscardOwnDraft() && NavigateBack();
}
