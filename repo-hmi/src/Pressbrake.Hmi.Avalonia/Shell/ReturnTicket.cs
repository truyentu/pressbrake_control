using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed record ReturnTicket(string ScreenId, string? PartId, string? BendId, long InputRevision, string? PartSignature, string ProfileCode, string? FocusElementId = null, int ScrollIndex = 0, string? RawBuffer = null, IReadOnlyList<string>? NeighborBendIds = null);

public sealed class ScreenCleaningController
{
    public const long DurationMs = 10_000;
    private readonly object _sync = new();
    private readonly KioskShellViewModel _shell;
    private readonly Func<long> _monoClockMs;
    private long _startedAtMonoMs;
    private int _remainingSeconds;
    private bool _isActive;
    private string? _lastRejectionCode;

    internal ScreenCleaningController(KioskShellViewModel shell, Func<long> monoClockMs) { _shell = shell; _monoClockMs = monoClockMs; }
    public bool IsActive => RefreshClockState(notifyOnExpire: true, out _);
    public int RemainingSeconds { get { _ = RefreshClockState(notifyOnExpire: true, out _); lock (_sync) return _remainingSeconds; } }
    public string? LastRejectionCode { get { lock (_sync) return _lastRejectionCode; } }

    public bool TryStart()
    {
        if (IsActive) return Reject("SCREEN_CLEANING_ACTIVE");
        if (_shell.IsCoreDisconnected) return Reject(IpcProtocolV1.CoreDisconnectedCode);
        if (_shell.HasPendingUnknown || _shell.IsIpcBusy) return Reject("PENDING_UNKNOWN_OPERATION");
        if (_shell.CurrentRole is not (UserRole.Setup or UserRole.Service)) return Reject(IpcProtocolV1.AuthRoleForbiddenCode);
        if (!_shell.IsMachineStopped) return Reject(IpcProtocolV1.MachineNotStoppedCode);
        if (_shell.Keypad.IsOpen) return Reject("KEYPAD_BUFFER_OPEN");
        if (_shell.CurrentPageViewModel is Pages.Pb11PreferencesViewModel { IsDirtyGuardOpen: true } or Pages.Pb11CustomizationViewModel { HasActiveModal: true } or Pages.TransferViewModel { IsStagingOrCommitting: true } or Pages.BackupRestoreViewModel { IsStagingOrCommitting: true } or Pages.InformationViewModel { IsDetailOpen: true } or Pages.ParametersQuitViewModel { HasActiveModal: true }) return Reject("MODAL_OPEN");
        if ((_shell.CurrentPageViewModel is Pages.Pb11PreferencesViewModel p11 && (p11.IsDirty || _shell.IsPartDirty)) || (_shell.CurrentPageViewModel is Pages.Pb11CustomizationViewModel p56 && (p56.IsDirty || _shell.IsPartDirty)) || (_shell.CurrentPageViewModel is Pages.TransferViewModel tr && (tr.IsDirty || _shell.IsPartDirty)) || (_shell.CurrentPageViewModel is Pages.BackupRestoreViewModel br && (br.IsDirty || _shell.IsPartDirty)) || (_shell.CurrentPageViewModel is Pages.ParametersQuitViewModel pq && (pq.IsDirty || _shell.IsPartDirty))) return Reject("DIRTY_BUFFER_OPEN");
        lock (_sync) { _startedAtMonoMs = _monoClockMs(); _isActive = true; _remainingSeconds = 10; _lastRejectionCode = null; }
        _shell.RaiseShellChanged(); return true;
    }

    public void Tick() { bool active = RefreshClockState(notifyOnExpire: false, out bool expired); if (active || expired) _shell.RaiseShellChanged(); }
    private bool RefreshClockState(bool notifyOnExpire, out bool expired)
    {
        bool active; expired = false;
        lock (_sync)
        {
            if (!_isActive) return false;
            long elapsed = _monoClockMs() - _startedAtMonoMs;
            if ((ulong)elapsed >= DurationMs) { _isActive = false; _remainingSeconds = 0; expired = true; active = false; }
            else { _remainingSeconds = (int)Math.Ceiling((DurationMs - elapsed) / 1000.0); active = true; }
        }
        if (expired && notifyOnExpire) _shell.RaiseShellChanged();
        return active;
    }
    private bool Reject(string code) { lock (_sync) _lastRejectionCode = code; return false; }
}
