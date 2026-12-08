using System.ComponentModel;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed partial class KioskShellViewModel : INotifyPropertyChanged, IDisposable
{
    private static readonly string[] SingleAxes = ["Y", "X", "R", "Z1", "Z2"];
    private static readonly string[] DualAxes = ["Y1", "Y2", "X", "R", "Z1", "Z2"];
    private static readonly string[] ValidQuals =
        ["VALID_SIM", "UNKNOWN", "STALE", "ERROR", "UNAVAILABLE", "UNMAPPED", "UNCONFIGURED"];
    private static readonly SimIoSample[] DefDi =
    [
        new("DI.SIM1", "Safety Loop", null, "UNKNOWN"),
        new("DI.SIM2", "Foot Switch", null, "UNKNOWN"),
        new("DI.SIM3", "Guard Interlock", null, "UNKNOWN")
    ];
    private static readonly SimIoSample[] DefDo =
    [
        new("DO.SIM1", "Brake Release", null, "UNKNOWN"),
        new("DO.SIM2", "Cycle Lamp", null, "UNKNOWN")
    ];
    private static readonly SimAnalogSample[] DefAi = [new("AI.SIM1", "Ref Input", null)];
    private static readonly SimAnalogSample[] DefAo = [new("AO.SIM1", "Drive Setpoint", null)];

    private readonly object _sync = new();
    private readonly Func<long> _monoClockMs;
    private readonly Stack<ReturnTicket> _returnStack = new();
    private readonly HashSet<string> _bendEvtSet = new(StringComparer.Ordinal);
    private readonly Queue<string> _bendEvtQueue = new();
    private readonly Dictionary<string, double?> _lastRawAxis = new(StringComparer.Ordinal);
    private (string BootId, long Rev)? _lastSyncedSnap;
    private SimStatusFrame? _simFrame;
    private PendingStopRecord? _pendingStop;
    private UserRole? _roleOverride;
    private bool? _stoppedOverride;
    private string _profileCode = "Y1Y2";
    private string _operatingMode = "AUTO";
    private string _stopState = "NONE";
    private string _sessionEpoch = "SIM-EPOCH-1";
    private string? _lastBoot;
    private bool _lastDisc;
    private int _disposed;
    private int _ipcBusy;
    private long _bendSeq = 100;
    private long _bendCounter;
    private long _epochSeq = 1;
    private long _stopSeq;
    private long _simSeq;

    public KioskShellViewModel(
        LocalIpcClient ipcClient,
        HmiLocalizer? localizer = null,
        Func<long>? monoClockMs = null,
        PreferencesStateStore? preferences = null)
    {
        ArgumentNullException.ThrowIfNull(ipcClient);
        IpcClient = ipcClient;
        Localizer = localizer ?? new HmiLocalizer();
        _monoClockMs = monoClockMs ?? (() => Environment.TickCount64);
        Keypad = new TouchKeypadController(this);
        ScreenCleaning = new ScreenCleaningController(this, _monoClockMs);
        Preferences = preferences ?? new PreferencesStateStore();
        Catalog = new ProgramCatalogStore();
        ConfigStore = new ListAndShortcutConfigStore();
        Tools = new ToolLibraryStore();
        Materials = new MaterialLibraryStore();
        Messages = new MessageCenterStore(this);
        _lastDisc = IpcClient.IsCoreDisconnected;
        _lastBoot = LatestSnapshot?.CurrentBootId;
        SyncFromSnapshot();
        IpcClient.StateChanged += OnIpcStateChanged;
        Localizer.LanguageChanged += RaiseShellChanged;
    }

    internal long NowMonoMs => _monoClockMs();
    internal SimStatusFrame? LatestSimFrame { get { lock (_sync) return _simFrame; } }
    public LocalIpcClient IpcClient { get; }
    public HmiLocalizer Localizer { get; }
    public TouchKeypadController Keypad { get; }
    public ScreenCleaningController ScreenCleaning { get; }
    public PreferencesStateStore Preferences { get; }
    public ProgramCatalogStore Catalog { get; }
    public ListAndShortcutConfigStore ConfigStore { get; }
    public ToolLibraryStore Tools { get; }
    public MaterialLibraryStore Materials { get; }
    public MessageCenterStore Messages { get; }
    public GpuResourceBudget GpuBudget { get; } = new();
    public FullStateSnapshotDto? LatestSnapshot => IpcClient.LatestSnapshot;
    public WorkingPartState? WorkingPart { get; internal set; }
    public bool IsCoreDisconnected => IpcClient.IsCoreDisconnected;
    public string? BannerCode => IpcClient.BannerCode;
    public bool HasPendingUnknown => IpcClient.PendingUnknownTokens.Count > 0;
    public bool IsIpcBusy => Volatile.Read(ref _ipcBusy) != 0;
    public ActiveMessageDto? TopActiveMessage
        => LatestSnapshot?.Messages.FirstOrDefault(m => !m.Acknowledged) ?? LatestSnapshot?.Messages.FirstOrDefault();
    public string CurrentProfileCode { get { lock (_sync) return _profileCode; } }
    public UserRole CurrentRole { get { lock (_sync) return _roleOverride ?? LatestSnapshot?.Auth.Role ?? UserRole.Setup; } }
    public string OperatingMode { get { lock (_sync) return _operatingMode; } }
    public bool IsMachineStopped
    {
        get { lock (_sync) return _stoppedOverride ?? LatestSnapshot?.LatestTelemetry?.StoppedEvidence ?? false; }
    }
    public long BendCounter { get { lock (_sync) return _bendCounter; } }
    public bool IsPartDirty { get; internal set; }
    public string ManualSelectedBackgaugeAxis { get; internal set; } = "X";
    public string SessionEpoch { get { lock (_sync) return _sessionEpoch; } }
    public long LastAcceptedSimSeq { get { lock (_sync) return _simSeq; } }
    public PendingStopRecord? PendingStop { get { lock (_sync) { CheckStopTimeoutNoLock(); return _pendingStop; } } }
    public string StopState { get { lock (_sync) { CheckStopTimeoutNoLock(); return _stopState; } } }
    public bool HasPendingStop => StopState == "STOP_REQUESTED";
    public string CurrentScreenId { get; private set; } = "PB01";
    public string? ActiveBendId { get; private set; }
    public object? CurrentPageViewModel { get; private set; }
    public IReadOnlyCollection<ReturnTicket> ReturnStack => _returnStack.ToArray();
    public ReturnTicket? LastRestoredTicket { get; private set; }
    public string? NavigationRejectionCode { get; private set; }
    public event PropertyChangedEventHandler? PropertyChanged;

    internal bool TryBeginIpcBusy()
    {
        if (Interlocked.CompareExchange(ref _ipcBusy, 1, 0) != 0) return false;
        RaiseShellChanged();
        return true;
    }

    internal void EndIpcBusy()
    {
        Interlocked.Exchange(ref _ipcBusy, 0);
        RaiseShellChanged();
    }

    internal string NextBendId(WorkingPartState wp)
    {
        string id;
        do id = $"B-{++_bendSeq}";
        while (wp.Bends.Any(b => b.BendId == id));
        return id;
    }

    internal void RaiseShellChanged() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public void SetRoleForSession(UserRole role) { lock (_sync) _roleOverride = role; RaiseShellChanged(); }
    public void SetMachineStoppedForSession(bool stopped) { lock (_sync) _stoppedOverride = stopped; RaiseShellChanged(); }

    public bool IncrementBendCounter(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId)) return false;
        lock (_sync)
        {
            if (!_bendEvtSet.Add(eventId)) return false;
            _bendEvtQueue.Enqueue(eventId);
            while (_bendEvtQueue.Count > 512) _bendEvtSet.Remove(_bendEvtQueue.Dequeue());
            _bendCounter++;
        }
        RaiseShellChanged();
        return true;
    }

    public bool ResetBendCounter()
    {
        if (Keypad.IsOpen || ScreenCleaning.IsActive || IsCoreDisconnected || HasPendingUnknown || IsIpcBusy || !IsMachineStopped)
            return false;
        lock (_sync) _bendCounter = 0;
        RaiseShellChanged();
        return true;
    }

    public bool TrySetOperatingMode(string mode)
    {
        if (Keypad.IsOpen || ScreenCleaning.IsActive || IsCoreDisconnected || HasPendingUnknown || IsIpcBusy ||
            !IsMachineStopped || CurrentRole is not (UserRole.Setup or UserRole.Service) || mode is not ("AUTO" or "SEMI" or "MANUAL"))
            return false;
        lock (_sync) _operatingMode = mode;
        RaiseShellChanged();
        return true;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            IpcClient.StateChanged -= OnIpcStateChanged;
            Localizer.LanguageChanged -= RaiseShellChanged;
            (CurrentPageViewModel as IDisposable)?.Dispose();
            CurrentPageViewModel = null;
        }
    }
}
