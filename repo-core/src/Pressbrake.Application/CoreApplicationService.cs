using System.Text.Json;
using Microsoft.Data.Sqlite;
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public interface IProfileSwitchableTransport
{
    void SetActiveProfile(MachineProfileKind profile);
}

public sealed partial class CoreApplicationService : IDisposable
{
    private const int MaxCompletedEntries = 512;
    private const string DefaultDemoLot = "LOT-DEMO";
    private const string RuntimeKind = "RUNTIME_STATE";
    private const string GlobalId = "GLOBAL";
    private const string MasterScope = "RUNTIME_STATE:GLOBAL";
    private const string PartKind = "PART";
    private const string PunchKind = "PUNCH";
    private const string DieKind = "DIE";
    private const string MaterialKind = "MATERIAL";
    private const string PartPinsKind = "PART_PINS";
    private const string MachineProfileObjKind = "MACHINE_PROFILE";
    private static readonly JsonSerializerOptions CmdJson =
        new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };

    private readonly SemaphoreSlim _commandGate = new(1, 1);
    private readonly object _stateSync = new();
    private readonly ITransport _transport;
    private readonly Func<long> _monoClockMs;
    private readonly ICalibrationCatalog _calibrationCatalog;
    private readonly BendCalculationEngine _calcEngine;
    private readonly AngleCorrectionCalculator.ObservationLedger _observationLedger = new();
    private readonly SqliteConnection? _walAnchor;
    private readonly Dictionary<string, MaterialSnapshot> _materials = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PunchSnapshot> _punches = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DieSnapshot> _dies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PartProgramDto> _parts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PartDependencyPin> _pinnedPartRevisions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CommandResult> _completedResults = new(StringComparer.Ordinal);
    private readonly Queue<string> _completedOrder = new();
    private readonly HashSet<string> _consumedObservationIds = new(StringComparer.Ordinal);
    private readonly List<ActiveMessageDto> _messages = [];
    private MachineProfileState _profile;
    private RenderSceneDto? _currentScene;
    private TelemetryFrame? _latestTelemetry;
    private readonly bool _allowTestRoleOverride;
    private string _languageCode = "VI";
    private string _operatingMode = "AUTO";
    private string _lastCyclePhase = "Idle";
    private string? _activePartId;
    private bool _machineReady;
    private bool _hasTransportFault;
    private long _snapshotRevision = 1;
    private long _renderSceneRevision;
    private long _transportCmdSeq;
    private long _messageSeq;
    private (long BootCounter, long Sequence)? _lastCountedTelemetry;
    private int _disposed;

    public string MachineId { get; }
    public string CurrentBootId { get; } = $"boot-{Guid.NewGuid():N}";
    public MachineProfileKind TransferProfileKind { get { lock (_stateSync) return _profile.Kind; } }
    public UserRole CurrentAuthRole => Auth.EvaluateRole(_monoClockMs());
    public ActiveHmiLeaseManager LeaseManager { get; } = new();
    public OwnerRegistry Owners { get; } = new();
    public OperationJournal Journal { get; } = new();
    public SqliteAtomicStore Store { get; }
    public BendObservationFlywheelStore FlywheelStore { get; }
    public ShopBdtCalibrationStore ShopBdtStore { get; }
    public AuthService Auth { get; }
    public EventCursorService Events { get; }
    public ParametersQuitService ParametersQuit { get; }
    public MachineSettingsService MachineSettings { get; }
    public TransferZoneRoots TransferRoots { get; }
    public FileTransferService FileTransfer { get; }
    public ConfigBackupRestoreService BackupRestore { get; }
    public long CurrentSnapshotRevision { get { lock (_stateSync) return _snapshotRevision; } }

    public static TransferZoneRoots CreateDefaultZoneRoots(string baseDir)
        => new(Path.Combine(baseDir, "local"), Path.Combine(baseDir, "usb"), Path.Combine(baseDir, "smb-lan2"));

    public static string? ExtractDataJson(CommandResult result)
        => result.ValidationErrors.FirstOrDefault(x => x.StartsWith("DATA:", StringComparison.Ordinal))?[5..];

    public ConfigBackupPayload GetCommittedConfig()
    {
        lock (_stateSync)
            return BackupRestore.PendingOrActiveStoredConfig ?? BuildActiveConfigNoLock();
    }

    public CoreApplicationService(
        string machineId,
        string dbPath,
        ITransport transport,
        Func<long>? monoClockMs = null,
        MachineProfileKind initialProfile = MachineProfileKind.DualY1Y2,
        TransferZoneRoots? transferRoots = null,
        bool allowTestRoleOverride = false,
        string? devSeedFlag = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(machineId);
        ArgumentException.ThrowIfNullOrWhiteSpace(dbPath);
        ArgumentNullException.ThrowIfNull(transport);
        if (initialProfile is not (MachineProfileKind.SingleY or MachineProfileKind.DualY1Y2))
            throw new DomainException("INVALID_MACHINE_PROFILE", $"Unsupported profile: {initialProfile}.");

        MachineId = machineId;
        _transport = transport;
        _monoClockMs = monoClockMs ?? (() => Environment.TickCount64);
        _allowTestRoleOverride = allowTestRoleOverride;
        _profile = BuildProfileState(machineId, initialProfile, 1);

        var tables = DemoCalibrationCatalog.CreateDefault().Tables.ToDictionary(t => t.Key, t => t);
        var demoKey = new CalibrationKey(
            machineId, "MAT-S235-3MM", DefaultDemoLot, 3.0,
            "DIE-V24-88", "PUNCH-STD-86", 1, CalibrationDatasetKind.Demo);
        tables[demoKey] = new MonotoneCalibrationTable(
            demoKey, DemoCalibrationCatalog.CreateS235Thickness3MmV24Table().Knots);
        _calibrationCatalog = new InMemoryCalibrationCatalog(tables.Values);
        _calcEngine = new BendCalculationEngine(_calibrationCatalog);

        string fallbackZones = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(dbPath)) ?? Path.GetTempPath(), "zones");
        TransferRoots = transferRoots ?? CreateDefaultZoneRoots(fallbackZones);
        try
        {
            Directory.CreateDirectory(TransferRoots.LocalRoot);
            Directory.CreateDirectory(TransferRoots.UsbRoot);
            Directory.CreateDirectory(TransferRoots.SmbLan2Root);
        }
        catch { }

        FileTransfer = new FileTransferService(TransferRoots);
        Store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));
        FlywheelStore = new BendObservationFlywheelStore(Store);
        ShopBdtStore = new ShopBdtCalibrationStore(Store);
        Auth = new AuthService(Store);
        Events = new EventCursorService(machineId, initialProfile, Store);
        ParametersQuit = new ParametersQuitService(Store);
        MachineSettings = new MachineSettingsService(Store, initialProfile, machineId);
        BackupRestore = new ConfigBackupRestoreService(machineId, initialProfile, Store, FileTransfer);
        ReloadOrSeedInitialState();
        if (devSeedFlag is not null &&
            Auth.SeedForAutomatedTest(devSeedFlag, nowMonoMs: _monoClockMs()) is { Succeeded: false } seedErr)
            throw new DomainException(seedErr.ErrorCode!, "Invalid dev seed flag.");
        if (!Store.Context.IsReadOnlyFallback)
            _walAnchor = SqliteDatabaseManager.OpenConnection(Store.Context, writeRequired: false);
    }

    public HandshakeResponse HandleHandshake(HandshakeRequest? request)
    {
        ThrowIfDisposed(); _commandGate.Wait();
        try { return HandshakeCore(request); }
        finally { _commandGate.Release(); }
    }

    public async Task<HandshakeResponse> HandleHandshakeAsync(HandshakeRequest? request, CancellationToken ct = default)
    {
        ThrowIfDisposed(); await _commandGate.WaitAsync(ct).ConfigureAwait(false);
        try { return HandshakeCore(request); }
        finally { _commandGate.Release(); }
    }

    public (HeartbeatPong? Pong, string? ErrorCode) HandleHeartbeat(HeartbeatPing? ping)
    {
        ThrowIfDisposed();
        return LeaseManager.ProcessHeartbeat(ping, _monoClockMs(), CurrentBootId) is { } pong
            ? (pong, null)
            : (null, IpcProtocolV1.InvalidLeaseCode);
    }

    public InspectOperationResponse HandleInspect(InspectOperationRequest? request)
    {
        ThrowIfDisposed();
        _commandGate.Wait();
        try { return InspectCore(request); }
        finally { _commandGate.Release(); }
    }

    public async Task<InspectOperationResponse> HandleInspectAsync(
        InspectOperationRequest? request, CancellationToken ct = default)
    {
        ThrowIfDisposed();
        await _commandGate.WaitAsync(ct).ConfigureAwait(false);
        try { return InspectCore(request); }
        finally { _commandGate.Release(); }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _commandGate.Wait();
            _walAnchor?.Dispose();
            _commandGate.Dispose();
        }
    }

    private HandshakeResponse HandshakeCore(HandshakeRequest? request)
        => LeaseManager.NegotiateHandshake(
            request,
            _monoClockMs(),
            CurrentBootId,
            () => CurrentSnapshotRevision,
            () =>
            {
                ParametersQuit.ResetForNewSession();
                return CaptureSnapshotThreadSafe();
            },
            Journal.GetPendingOperations);

    private InspectOperationResponse InspectCore(InspectOperationRequest? request)
    {
        long now = _monoClockMs();
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Token) ||
            !LeaseManager.BeginValidatedCommand(request.LeaseId, now))
            return new InspectOperationResponse(request?.Token ?? string.Empty, null, CurrentSnapshotRevision);
        try
        {
            var receipt = _completedResults.TryGetValue(request.Token, out var cr)
                ? cr.Receipt
                : Journal.ResolveFromStorage(Store, request.Token);
            return new InspectOperationResponse(request.Token, receipt, CurrentSnapshotRevision);
        }
        finally
        {
            LeaseManager.EndValidatedCommand(request.LeaseId, _monoClockMs());
        }
    }
}
