using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.IpcMockServer;

public sealed class MockIpcServer : IAsyncDisposable, IDisposable
{
    private const int MaxLedger = 512;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions CmdJson = new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };
    private static readonly string[] AxisIds = ["Y1", "Y2", "X", "R", "Z1", "Z2"], SceneRoles = ["UPPER_BEAM", "PUNCH", "SHEET", "DIE", "LOWER_BED", "BACKGAUGE_FINGER"];
    private sealed class DropSessionException : Exception;
    private sealed record LeaseRecord(string LeaseId, string ClientInstanceId, long LastMonoMs);
    private sealed record SimplePayload(string? LanguageCode = null, string? Mode = null, string? PartId = null, string? MessageId = null, string? Operation = null, string? ParametersJson = null, string? SourcePunchId = null, string? TargetPunchId = null, string? SourceDieId = null, string? TargetDieId = null, string? SetupPin = null, string? ServicePin = null, string? ServiceKeyToken = null, string? Pin = null, UserRole? TargetRole = null, string? CurrentPin = null, string? NewPin = null, string? TargetProfile = null);
    private sealed record TransferDecisionWire(int Action = 0, string? NewName = null);
    private sealed record TransferPayload(TransferZoneKind Zone = TransferZoneKind.Unknown, string? PackageName = null, IReadOnlyList<string>? SelectedKeys = null, bool IncludeDependenciesConsent = false, string? Comment = null, string? RelativeFileName = null, Dictionary<string, TransferDecisionWire>? ConflictDecisions = null, string? ToolKind = null, string? ToolId = null, string? Name = null, double? VOpeningMm = null, double RadiusMm = 0, double AngleDeg = 0);
    private sealed record TransferZoneFileWire(string FileName, long SizeBytes);
    private sealed record PkgItemWire(string Key, string Kind, string SourceId, string Name, long Revision, string? Profile, string Path, long SizeBytes, string Sha256Hex, IReadOnlyList<string> Deps);
    private sealed record PkgEntryWire(string Path, string PayloadJson);
    private sealed record PkgEnvelopeWire(TransferManifestDto Manifest, string Unit, string Profile, string Purpose, string Comment, IReadOnlyList<PkgItemWire> Items, IReadOnlyList<PkgEntryWire> Entries);
    private sealed record CanonicalManifestWire(string PackageId, string SchemaVersion, string Unit, string Profile, string Purpose, string Comment, IReadOnlyList<PkgItemWire> Items);
    private sealed record PkgReceiptWire(string SourceKey, string? LocalId, string Action);
    private sealed record PartPinWire(long MaterialRevision, long PunchRevision, long DieRevision);
    private static readonly char[] BadFileChars = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];
    private static readonly Regex SecretDiagRx = new(@"(?i)(?:[""']?[a-z0-9_-]*(?:pin|pass(?:word)?|secret|token|key)[a-z0-9_-]*[""']?\s*[:=]\s*[""']?[^\s,""'}\]]+|\b(?:pin|pass(?:word)?|secret|token|key|bearer)\s+[^\s,""'}\]]+)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex PathDiagRx = new(@"(?:[A-Za-z]:[\\/][^\s,;<>""']+|\\\\[^\s,;<>""']+|/(?:home|Users|etc|var|mnt|media|opt|srv|dev|proc|sys|run|tmp|root)/[^\s,;<>""']*)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly string[] AllowedZoneExts = [".pbpart.json", ".pblib.json", ".pbcfg.json", ".dxf"];
    private static readonly HashSet<string> DosReserved = new(["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"], StringComparer.OrdinalIgnoreCase);
    private sealed record CorrPayload(string PartId, int BendIndex = 0, string? ObservationId = null, double MeasuredAngleDeg = 0, string? MeasuredLocation = null, double ObservedAppliedDepthMm = 0, double MeasuredAngleLeftDeg = 0, double? MeasuredAngleRightDeg = null, int SourceBendIndex = 0, IReadOnlyList<int>? TargetBendIndices = null, double RadiusMm = 0, int StepCount = 0);
    private sealed record BackupMachineDefWire(string MachineId, string ProfileCode, string ControllerKind, string Unit, long ProfileRevision);
    private sealed record BackupCalibWire(string DatasetId, long DatasetRevision);
    private sealed record BackupPrefsWire(string LanguageCode, string OperatingMode, int DisplayClockOffsetMinutes);
    private sealed record ConfigBackupPayloadWire(BackupMachineDefWire MachineDefinition, BackupCalibWire Calibration, BackupPrefsWire Preferences);
    private sealed record ConfigBackupEnvelopeWire(string BackupId, string Name, string Comment, string CreatedUtc, string SchemaVersion, long SizeBytes, string PayloadSha256Hex, string Sha256Hex, ConfigBackupPayloadWire Payload);
    private sealed record CanonicalBackupDigestWire(string BackupId, string Name, string Comment, string CreatedUtc, string SchemaVersion, long SizeBytes, string PayloadSha256Hex);
    private sealed record BackupStatusWire(string RestoreStage, bool RestartRequired, string? LastBackupId, string? PreparedForBackupId, string? PreimageBackupId, string? ActiveRestoredBackupId, IReadOnlyList<BackupEntryDto> Entries);
    private sealed record BackupDryRunDiffWire(string BackupId, string TargetSha256Hex, ConfigBackupPayloadWire Before, ConfigBackupPayloadWire After, IReadOnlyList<string> ChangedTokens);
    private sealed record BackupCatalogWire(string BackupId, string Name, string Comment, string FileName, string CreatedUtc, string MachineId, string ProfileCode, long ProfileRevision, string Sha256Hex, bool ProtectedCopy, bool Tombstoned);
    private sealed record PersistedBackupStateWire(int NextSeq, string RestoreStage, bool RestartRequired, string? LastBackupId, string? PreparedForBackupId, string? PreparedTargetSha256Hex, string? PreimageBackupId, string? PreimageSha256Hex, string? ActiveRestoredBackupId, string? CommittedAtBootId, string? StoredConfigSha256Hex, ConfigBackupPayloadWire? StoredConfig);
    private sealed record BackupCmdPayload(string? Name = null, string? Comment = null, string? BackupId = null, string? MachineIdConfirmation = null, string? PreimageBackupId = null, string? NameConfirmation = null);
    private sealed record DiagLogItem(long SequenceId, string RecordedUtc, string Code, string Severity, string Source, string RedactedSummary, bool IsProtected);
    private sealed record ServiceLogQueryWire(IReadOnlyList<ServiceLogEntryDto> Items, int TotalMatched, int PageIndex, int PageSize, bool IsFull, long DroppedCount);
    private sealed record ServiceLogExportWire(string Schema, bool Redacted, string MachineId, string ProfileCode, long StoreRevision, IReadOnlyList<ServiceLogEntryDto> Items);
    private sealed record StatsLogsCmdPayload(string? ConfirmationText = null, int PageIndex = 0, int PageSize = 6, string? SearchText = null, string? SeverityFilter = null, string? FromUtc = null, string? ToUtc = null, long SequenceId = 0, int? KeepLatestUnprotectedCount = null);
    private sealed record DemoParametersWire(string DemoLabel, int DemoTimeoutMs, string DemoModeEnum, long DemoRevision);
    private sealed record DemoParametersPreviewWire(DemoParametersWire Before, DemoParametersWire After, bool WillRequireRestart);
    private sealed record QuitTicketWire(string TicketId, string PinnedBootId, UserRole PinnedRole);
    private sealed record PersistedDemoStateWire(DemoParametersWire Stored, DemoParametersWire Runtime, string Stage, bool RestartRequired, string? CommittedBootId);
    private sealed record ParamsQuitCmdPayload(long ExpectedDemoRevision = 0, string? DemoLabel = null, string? DemoTimeoutMs = null, string? DemoModeEnum = null, string? TicketId = null);
    private sealed record PersistedMockState(long SnapshotRevision, string LanguageCode, string OperatingMode, string? ActivePartId, IReadOnlyList<PartProgramDto> Parts, IReadOnlyList<PunchDto> Punches, IReadOnlyList<DieDto> Dies, IReadOnlyList<MaterialDto> Materials, StatisticsSnapshotDto Stats, IReadOnlyList<string> ConsumedObservations, IReadOnlyList<FlywheelExportRecordDto> FlywheelRecords, IReadOnlyList<ActiveMessageDto> Messages, MachineProfileKind? ProfileKind = null, long ProfileRevision = 1, bool? FirstBootPinRequired = null, string? SetupPin = null, string? ServicePin = null, string? ServiceKey = null, Dictionary<string, PartPinWire>? PartPins = null, IReadOnlyList<BackupCatalogWire>? BackupCatalog = null, PersistedBackupStateWire? BackupState = null, IReadOnlyList<DiagLogItem>? DiagLogs = null, long DiagDroppedCount = 0, PersistedDemoStateWire? DemoState = null);
    private const int MaxDiagLogs = 256;
    private readonly object _sync = new();
    private readonly string? _persistenceFilePath;
    private readonly Func<long> _monoClockMs;
    private readonly int _frameTimeoutMs;
    private readonly ConcurrentDictionary<long, Stream> _activeStreams = new();
    private readonly ConcurrentDictionary<long, Task> _sessions = new();
    private readonly Dictionary<string, MaterialDto> _materials = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PunchDto> _punches = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DieDto> _dies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PartProgramDto> _parts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PartPinWire> _pinnedPartRevisions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BackupCatalogWire> _bkpCatalog = new(StringComparer.Ordinal);
    private PersistedBackupStateWire _bkpState = new(1, "IDLE", false, null, null, null, null, null, null, null, null, null);
    private readonly Dictionary<string, CommandResult> _completed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OperationReceipt> _pendingUnknown = new(StringComparer.Ordinal), _reconciled = new(StringComparer.Ordinal);
    private readonly Queue<string> _completedQ = new(), _pendingQ = new(), _reconciledQ = new();
    private readonly HashSet<string> _consumedObservations = new(StringComparer.Ordinal);
    private readonly List<FlywheelExportRecordDto> _flywheel = [];
    private readonly List<ActiveMessageDto> _messages = [];
    private readonly List<DiagLogItem> _diagLogs = [];
    private readonly List<string> _dirtyOwners = [];
    private readonly MockMachineSettingsStore _msStore;
    private PersistedDemoStateWire _demoState = new(new("DEMO", 1000, "A", 1), new("DEMO", 1000, "A", 1), "IDLE", false, null);
    private QuitTicketWire? _quitTicket;
    private string _quitPhase = "OPEN";
    private readonly double[] _axisMm = [100.0, 100.0, 50.0, 0.0, 150.0, 350.0];
    private LeaseRecord? _activeLease;
    private HandshakeRequest? _lastHandshake;
    private RenderSceneDto? _currentScene;
    private string _currentBootId;
    private string _languageCode = "VI", _operatingMode = "AUTO", _cyclePhase = "Idle", _authSessionId = "auth-mock";
    private string? _activePartId, _setupPin = "2468", _servicePin = "975310", _serviceKey = "DEV-SVC-KEY-01";
    private bool _pedalPressed, _faulted, _machineReady, _firstBootPinReq, _svcKeyPresent, _incompletePowerLoss;
    private MachineProfileKind _profileKind;
    private UserRole _authRole = UserRole.Setup;
    private long _snapshotRevision = 1, _profileRevision = 1, _sceneRevision, _telemetrySeq = 1, _bootCounter = 1, _leaseSeq, _msgSeq, _sessionSeq, _authSeq, _impSeq, _cooldownStartMonoMs;
    private long _lifeBends, _periodBaseBends, _sessionBends, _lifePowerMs, _lifeRunMs, _periodBaseRunMs, _lifeAlarmMs, _periodBaseAlarmMs, _diagSeq, _diagDroppedCount;
    private long? _authExpiresMonoMs, _cooldownUntilMonoMs;
    private int _failedAuth;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;
    private Socket? _unixListenSocket;
    private int _disposed;

    public MockIpcServer(string machineId = "PB-MOCK-01", MachineProfileKind initialProfile = MachineProfileKind.DualY1Y2, string? pipeName = null, string? unixSocketPath = null, Func<long>? monoClockMs = null, int frameTimeoutMs = 15_000, bool seedDemoCatalog = true, string? persistenceFilePath = null, bool requireFirstBootPin = false, string? zonesBaseDir = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(machineId);
        if (initialProfile is not (MachineProfileKind.SingleY or MachineProfileKind.DualY1Y2)) throw new ArgumentOutOfRangeException(nameof(initialProfile));
        if (frameTimeoutMs <= 0) throw new ArgumentOutOfRangeException(nameof(frameTimeoutMs));
        MachineId = machineId; _profileKind = initialProfile; _msStore = new(initialProfile); _frameTimeoutMs = frameTimeoutMs; _firstBootPinReq = requireFirstBootPin;
        if (requireFirstBootPin) { _authRole = UserRole.Operator; _setupPin = null; _servicePin = null; _serviceKey = null; }
        _persistenceFilePath = string.IsNullOrWhiteSpace(persistenceFilePath) ? null : persistenceFilePath;
        PipeName = string.IsNullOrWhiteSpace(pipeName) ? IpcProtocolV1.DefaultNamedPipeName : pipeName;
        UnixSocketPath = string.IsNullOrWhiteSpace(unixSocketPath) ? IpcProtocolV1.DefaultUnixSocketPath : unixSocketPath;
        ZonesBaseDir = string.IsNullOrWhiteSpace(zonesBaseDir) ? Path.Combine(Path.GetTempPath(), "pressbrake-mock-zones", $"{machineId}-{Guid.NewGuid():N}") : Path.GetFullPath(zonesBaseDir);
        foreach (var z in new[] { TransferZoneKind.Local, TransferZoneKind.Usb, TransferZoneKind.SmbLan2 }) _ = GetZoneDirectory(z);
        _monoClockMs = monoClockMs ?? (() => Environment.TickCount64); _currentBootId = $"boot-mock-{Guid.NewGuid():N}";
        if (seedDemoCatalog) { _materials["MAT-S235-3MM"] = new("MAT-S235-3MM", "S235JR 3mm DEMO", 1, 420.0, 210.0, 0.44, false, "DEMO"); _punches["PUNCH-STD-86"] = new("PUNCH-STD-86", "Standard Punch 86 DEMO", 1, 120.0, 1.0, 86.0, 50.0, true, "DEMO"); _dies["DIE-V24-88"] = new("DIE-V24-88", "Standard Die V24 88 DEMO", 1, 24.0, 60.0, 2.0, 88.0, 80.0, true, "DEMO"); }
        SeedDefaultDiagLogsNoLock();
        LoadOrInitializePersistedStateNoLock();
    }

    public string MachineId { get; }
    public string ZonesBaseDir { get; }
    public string GetZoneDirectory(TransferZoneKind zone) => Directory.CreateDirectory(Path.Combine(ZonesBaseDir, zone switch { TransferZoneKind.Local => "local", TransferZoneKind.Usb => "usb", TransferZoneKind.SmbLan2 => "smb-lan2", _ => throw new ArgumentOutOfRangeException(nameof(zone)) })).FullName;
    public MachineProfileKind ProfileKind { get { lock (_sync) return _profileKind; } }
    public string CurrentBootId { get { lock (_sync) return _currentBootId; } }
    public string PipeName { get; }
    public string UnixSocketPath { get; }
    public long CurrentSnapshotRevision { get { lock (_sync) return _snapshotRevision; } }
    public HandshakeRequest? LastHandshakeRequest { get { lock (_sync) return _lastHandshake; } }
    public IReadOnlyList<FlywheelExportRecordDto> FlywheelRecords { get { lock (_sync) return _flywheel.ToArray(); } }
    public bool FreezeHeartbeat { get; set; }
    public bool DropAfterNextCommit { get; set; }
    public bool DropBeforeNextCommit { get; set; }
    public bool SimulateUnknownNextCommand { get; set; }
    public int SimulatedCommandDelayMs { get; set; }
    public void SeedStatisticsForTest(long lifetimeBends, long periodBaseBends, long sessionBends, long lifetimePowerMs, long lifetimeRunningMs = 0, long periodBaseRunningMs = 0, long lifetimeAlarmMs = 0, long periodBaseAlarmMs = 0, bool incompletePowerLossFlag = false) { lock (_sync) { _lifeBends = lifetimeBends; _periodBaseBends = periodBaseBends; _sessionBends = sessionBends; _lifePowerMs = lifetimePowerMs; _lifeRunMs = lifetimeRunningMs; _periodBaseRunMs = periodBaseRunningMs; _lifeAlarmMs = lifetimeAlarmMs; _periodBaseAlarmMs = periodBaseAlarmMs; _incompletePowerLoss = incompletePowerLossFlag; SaveStateNoLock(); } }
    public long AppendDiagnosticLogForTest(string? code, string? severity, string? source, string? rawSummary, string? recordedUtc = null, bool isProtected = false) { lock (_sync) return AppendDiagNoLock(code, severity, source, rawSummary, recordedUtc, isProtected); }
    public void SetDirtyOwnersForTest(params string[] owners) { lock (_sync) { _dirtyOwners.Clear(); foreach (var o in owners ?? []) if (!string.IsNullOrWhiteSpace(o) && !_dirtyOwners.Contains(o, StringComparer.Ordinal)) _dirtyOwners.Add(o); } }
    public void SimulateReboot() { lock (_sync) { _bootCounter++; _currentBootId = $"boot-mock-{Guid.NewGuid():N}"; _sessionBends = 0; _activeLease = null; _quitTicket = null; _quitPhase = "OPEN"; _pedalPressed = false; if (_cyclePhase is not "Faulted") _cyclePhase = "Idle"; if (_demoState.RestartRequired) _machineReady = false; SaveStateNoLock(); } DropActiveConnections(); }

    public void Start(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_cts is not null) throw new InvalidOperationException("MockIpcServer is already started.");
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); NamedPipeServerStream? pipe = null; Socket? sock = null;
        try
        {
            if (OperatingSystem.IsWindows()) { pipe = CreateWindowsPipe(PipeName); _cts = cts; _acceptTask = AcceptPipesAsync(pipe, cts.Token); }
            else if (OperatingSystem.IsLinux()) { if (Path.GetDirectoryName(UnixSocketPath) is { Length: > 0 } dir) Directory.CreateDirectory(dir); sock = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified); sock.Bind(new UnixDomainSocketEndPoint(UnixSocketPath)); File.SetUnixFileMode(UnixSocketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite); sock.Listen(16); _unixListenSocket = sock; _cts = cts; _acceptTask = AcceptUnixAsync(sock, cts.Token); }
            else throw new PlatformNotSupportedException("MockIpcServer requires Windows or Linux.");
        }
        catch { sock?.Dispose(); pipe?.Dispose(); _unixListenSocket = null; cts.Dispose(); _cts = null; throw; }
    }

    public async Task HandleStreamSessionAsync(Stream stream, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream); long id = Interlocked.Increment(ref _sessionSeq); _activeStreams[id] = stream;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                IpcFrameEnvelope? req; using (var rCts = CancellationTokenSource.CreateLinkedTokenSource(ct)) { rCts.CancelAfter(_frameTimeoutMs); req = await ReadFrameAsync(stream, rCts.Token).ConfigureAwait(false); }
                if (req is null || await DispatchAsync(req, ct).ConfigureAwait(false) is not { } res) break;
                using var wCts = CancellationTokenSource.CreateLinkedTokenSource(ct); wCts.CancelAfter(_frameTimeoutMs); await WriteFrameAsync(stream, res, wCts.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is DropSessionException or InvalidDataException or IOException or OperationCanceledException or ObjectDisposedException) { }
        finally { _activeStreams.TryRemove(id, out _); }
    }

    public void DropActiveConnections() { foreach (var kv in _activeStreams) { try { kv.Value.Dispose(); } catch { } } }
    public async Task StopAsync() { if (_cts is { } cts) await cts.CancelAsync().ConfigureAwait(false); try { _unixListenSocket?.Dispose(); } catch { } DropActiveConnections(); if (_acceptTask is { } at) { try { await at.ConfigureAwait(false); } catch { } } if (_sessions.Values.ToArray() is { Length: > 0 } tasks) { try { await Task.WhenAll(tasks).ConfigureAwait(false); } catch { } } }
    public async ValueTask DisposeAsync() { if (Interlocked.Exchange(ref _disposed, 1) == 0) { await StopAsync().ConfigureAwait(false); _cts?.Dispose(); } }
    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();
    private async Task<IpcFrameEnvelope?> DispatchAsync(IpcFrameEnvelope frame, CancellationToken ct)
    {
        switch (frame.Kind)
        {
            case IpcFrameKind.HandshakeRequest: return MakeFrame(IpcFrameKind.HandshakeResponse, frame.Sequence, HandleHandshake(TryParse<HandshakeRequest>(frame.PayloadJson)));
            case IpcFrameKind.CommandEnvelope:
                var cmdRes = HandleCommand(TryParse<CommandEnvelope>(frame.PayloadJson), out bool drop, out string? renewedLease);
                if (SimulatedCommandDelayMs > 0)
                {
                    await Task.Delay(SimulatedCommandDelayMs, ct).ConfigureAwait(false);
                    if (renewedLease is not null) { lock (_sync) { if (_activeLease is not null && _activeLease.LeaseId == renewedLease) _activeLease = _activeLease with { LastMonoMs = Math.Max(_activeLease.LastMonoMs, _monoClockMs()) }; } }
                }
                return drop ? throw new DropSessionException() : MakeFrame(IpcFrameKind.CommandResult, frame.Sequence, cmdRes);
            case IpcFrameKind.InspectRequest: return MakeFrame(IpcFrameKind.InspectResponse, frame.Sequence, HandleInspect(TryParse<InspectOperationRequest>(frame.PayloadJson)));
            case IpcFrameKind.HeartbeatPing:
                if (FreezeHeartbeat) await Task.Delay(Timeout.InfiniteTimeSpan, ct).ConfigureAwait(false);
                return HandleHeartbeat(TryParse<HeartbeatPing>(frame.PayloadJson)) is { } pong ? MakeFrame(IpcFrameKind.HeartbeatPong, frame.Sequence, pong) : MakeFrame(IpcFrameKind.ServerEvent, frame.Sequence, new IpcServerEventDto(frame.Sequence, IpcProtocolV1.InvalidLeaseCode, CurrentSnapshotRevision, 0, null, null));
            default: return null;
        }
    }
    private HandshakeResponse HandleHandshake(HandshakeRequest? req)
    {
        lock (_sync)
        {
            _lastHandshake = req; var compat = ProtocolVersion.CheckCompatibility(ProtocolVersion.Current, req?.Protocol);
            if (!compat.IsCompatible || req is null) return new(false, compat.RejectionCode ?? ProtocolVersion.MismatchRejectionCode, ProtocolVersion.Current, null, CurrentBootId, _snapshotRevision, null, []);
            if (string.IsNullOrWhiteSpace(req.ClientInstanceId)) return new(false, "INVALID_CLIENT_INSTANCE_ID", ProtocolVersion.Current, null, CurrentBootId, _snapshotRevision, null, []);
            long now = _monoClockMs();
            if (_activeLease is not null && IsLeaseValid(_activeLease, now) && _activeLease.ClientInstanceId != req.ClientInstanceId) return new(false, IpcProtocolV1.ActiveLeaseBusyCode, ProtocolVersion.Current, null, CurrentBootId, _snapshotRevision, null, []);
            _activeLease = new($"lease-{++_leaseSeq:D4}", req.ClientInstanceId, now); _quitTicket = null; _quitPhase = "OPEN";
            return new(true, null, ProtocolVersion.Current, _activeLease.LeaseId, CurrentBootId, _snapshotRevision, SnapshotJsonNoLock(), _pendingUnknown.Values.ToArray());
        }
    }
    private HeartbeatPong? HandleHeartbeat(HeartbeatPing? ping) { lock (_sync) { long now = _monoClockMs(); if (_activeLease is not null && !IsLeaseValid(_activeLease, now)) _activeLease = null; if (ping is null || _activeLease is null || _activeLease.LeaseId != ping.LeaseId) return null; _activeLease = _activeLease with { LastMonoMs = now }; return new(ping.LeaseId, now, CurrentBootId); } }
    private InspectOperationResponse HandleInspect(InspectOperationRequest? req)
    {
        lock (_sync)
        {
            long now = _monoClockMs();
            if (req is null || string.IsNullOrWhiteSpace(req.Token) || !HasValidLeaseNoLock(req.LeaseId, now)) return new(req?.Token ?? string.Empty, null, _snapshotRevision);
            _activeLease = _activeLease! with { LastMonoMs = Math.Max(_activeLease.LastMonoMs, now) };
            var receipt = _completed.TryGetValue(req.Token, out var done) ? (_pendingUnknown.Remove(req.Token) ? done.Receipt : done.Receipt)
                : _pendingUnknown.Remove(req.Token, out var pend) ? BoundedPut(_reconciled, _reconciledQ, req.Token, new(req.Token, OperationOutcome.NotCommitted, pend.ExpectedRevision, null, pend.RequestDigest))
                : _reconciled.GetValueOrDefault(req.Token);
            if (_activeLease is not null && _activeLease.LeaseId == req.LeaseId) _activeLease = _activeLease with { LastMonoMs = Math.Max(_activeLease.LastMonoMs, _monoClockMs()) };
            return new(req.Token, receipt, _snapshotRevision);
        }
    }
    private CommandResult HandleCommand(CommandEnvelope? env, out bool dropAfterCommit, out string? renewedLeaseId)
    {
        dropAfterCommit = false; renewedLeaseId = null;
        lock (_sync)
        {
            long now = _monoClockMs();
            if (env is null || string.IsNullOrWhiteSpace(env.Token) || string.IsNullOrWhiteSpace(env.Action) || env.ExpectedRevision < 0) return ErrNoSnap(env?.Token ?? string.Empty, Math.Max(0, env?.ExpectedRevision ?? 0), "INVALID_COMMAND_ENVELOPE");
            var compat = ProtocolVersion.CheckCompatibility(ProtocolVersion.Current, env.Protocol);
            if (!compat.IsCompatible) return ErrNoSnap(env.Token, env.ExpectedRevision, compat.RejectionCode ?? ProtocolVersion.MismatchRejectionCode);
            if (!HasValidLeaseNoLock(env.ActorSessionId, now)) return ErrNoSnap(env.Token, env.ExpectedRevision, IpcProtocolV1.InvalidLeaseCode);
            if (env.Binding is null || env.Binding.SessionId != env.ActorSessionId || env.Binding.MachineId != MachineId || env.Binding.BootId != CurrentBootId || env.Binding.Profile != ProfileCode()) return ErrNoSnap(env.Token, env.ExpectedRevision, "SESSION_BINDING_MISMATCH");
            _activeLease = _activeLease! with { LastMonoMs = Math.Max(_activeLease.LastMonoMs, now) }; renewedLeaseId = env.ActorSessionId;
            try
            {
                string digest = ComputeDigest(env);
                if (_completed.TryGetValue(env.Token, out var c)) return c.Receipt.RequestDigest == digest ? c : ErrSnap(env, digest, IpcProtocolV1.TokenDigestMismatchCode);
                if (_pendingUnknown.TryGetValue(env.Token, out var u)) return u.RequestDigest == digest ? new(u, _snapshotRevision, SnapshotJsonNoLock(), ["OPERATION_OUTCOME_UNKNOWN_RECONCILE_REQUIRED"]) : ErrSnap(env, digest, IpcProtocolV1.TokenDigestMismatchCode);
                if (_reconciled.TryGetValue(env.Token, out var r)) return r.RequestDigest == digest ? new(r, _snapshotRevision, SnapshotJsonNoLock(), ["NOT_COMMITTED_REPLAY"]) : ErrSnap(env, digest, IpcProtocolV1.TokenDigestMismatchCode);
                if (DropBeforeNextCommit) { DropBeforeNextCommit = false; throw new DropSessionException(); }
                if (SimulateUnknownNextCommand) { SimulateUnknownNextCommand = false; return new(BoundedPut(_pendingUnknown, _pendingQ, env.Token, new(env.Token, OperationOutcome.Unknown, env.ExpectedRevision, null, digest)), _snapshotRevision, SnapshotJsonNoLock(), ["SIMULATED_TRANSPORT_UNKNOWN"]); }
                if (env.ExpectedRevision != _snapshotRevision) return RejectCmd(env, digest, IpcProtocolV1.RevisionConflictCode);
                if (_quitPhase == "CLOSED_SIM") return RejectCmd(env, digest, "SESSION_CLOSED_SIM");
                CheckAuthTimerNoLock(now);
                if (_authRole != UserRole.Operator && _authExpiresMonoMs is not null && env.Action is not ("AuthLock" or "AuthUnlockSetup" or "AuthUnlockService")) _authExpiresMonoMs = AddClamped(now, 600_000L);
                CommandResult res; try { res = DispatchActionNoLock(env, digest, now); } catch (ArgumentException) { return RejectCmd(env, digest, "INVALID_DOMAIN_VALUE"); }
                if (DropAfterNextCommit && res.Receipt.Outcome == OperationOutcome.Committed) { DropAfterNextCommit = false; dropAfterCommit = true; }
                return res;
            }
            finally { if (_activeLease is not null && _activeLease.LeaseId == env.ActorSessionId) _activeLease = _activeLease with { LastMonoMs = Math.Max(_activeLease.LastMonoMs, _monoClockMs()) }; }
        }
    }

    private CommandResult DispatchActionNoLock(CommandEnvelope env, string digest, long now)
    {
        if (IsAnyRestartRequiredNoLock() && env.Action is "SavePart" or "DeletePart" or "SavePunch" or "ReplacePunch" or "SaveDie" or "ReplaceDie" or "SaveMaterial" or "SetLanguage" or "SetOperatingMode" or "ApplyAngleCorrection" or "ApplyDualAngleCorrection" or "ResetAngleCorrection" or "CopyAngleCorrection" or "ExpandStepBend" or "SwitchMachineProfile")
            return RejectCmd(env, digest, "RESTART_REQUIRED_PENDING");
        return env.Action switch
        {
            "SavePart" => ExecSavePart(env, digest),
            "DeletePart" => !TryCmd<SimplePayload>(env.PayloadJson, out var dp) || string.IsNullOrWhiteSpace(dp.PartId) ? ErrSnap(env, digest, "INVALID_PAYLOAD_JSON") : !_parts.Remove(dp.PartId) ? RejectCmd(env, digest, "PART_NOT_FOUND") : CommitMutation(env, digest, () => { if (_activePartId == dp.PartId) _activePartId = _parts.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault(); _dirtyOwners.Remove("PART"); RefreshSceneAndReady(); }),
            "SavePunch" => !TryCmd<PunchDto>(env.PayloadJson, out var pu) || string.IsNullOrWhiteSpace(pu.PunchId) || string.IsNullOrWhiteSpace(pu.Name) || pu.HeightMm <= 0 ? RejectCmd(env, digest, "INVALID_PUNCH_PAYLOAD") : CommitMutation(env, digest, () => { var next = pu with { Revision = (_punches.TryGetValue(pu.PunchId, out var o) ? o.Revision : 0) + 1 }; var np = PreviewRecalcParts(punchOverride: next); _punches[pu.PunchId] = next; _dirtyOwners.Remove("PUNCH_LIB"); _dirtyOwners.Remove("PB05_PUNCH"); ApplyParts(np); }),
            "ReplacePunch" => !TryCmd<SimplePayload>(env.PayloadJson, out var rp) || string.IsNullOrWhiteSpace(rp.TargetPunchId) || !_punches.TryGetValue(rp.TargetPunchId, out var tpu) || !tpu.GeometryUsable ? RejectCmd(env, digest, "INVALID_TOOL_REPLACE") : CommitMutation(env, digest, () => ApplyParts(_parts.ToDictionary(kv => kv.Key, kv => (string.IsNullOrWhiteSpace(rp.PartId) || kv.Key == rp.PartId) && kv.Value.PunchId == rp.SourcePunchId ? RecalcPart(kv.Value with { PunchId = rp.TargetPunchId, Revision = kv.Value.Revision + 1 }) : kv.Value, StringComparer.Ordinal))),
            "SaveDie" => !TryCmd<DieDto>(env.PayloadJson, out var di) || string.IsNullOrWhiteSpace(di.DieId) || string.IsNullOrWhiteSpace(di.Name) || di.VOpeningMm <= 0 || di.HeightMm <= 0 ? RejectCmd(env, digest, "INVALID_DIE_PAYLOAD") : CommitMutation(env, digest, () => { var next = di with { Revision = (_dies.TryGetValue(di.DieId, out var o) ? o.Revision : 0) + 1 }; var np = PreviewRecalcParts(dieOverride: next); _dies[di.DieId] = next; _dirtyOwners.Remove("DIE_LIB"); _dirtyOwners.Remove("PB06_DIE"); ApplyParts(np); }),
            "ReplaceDie" => !TryCmd<SimplePayload>(env.PayloadJson, out var rd) || string.IsNullOrWhiteSpace(rd.TargetDieId) || !_dies.TryGetValue(rd.TargetDieId, out var tdi) || !tdi.GeometryUsable ? RejectCmd(env, digest, "INVALID_TOOL_REPLACE") : CommitMutation(env, digest, () => ApplyParts(_parts.ToDictionary(kv => kv.Key, kv => (string.IsNullOrWhiteSpace(rd.PartId) || kv.Key == rd.PartId) && kv.Value.DieId == rd.SourceDieId ? RecalcPart(kv.Value with { DieId = rd.TargetDieId, Revision = kv.Value.Revision + 1 }) : kv.Value, StringComparer.Ordinal))),
            "SaveMaterial" => !TryCmd<MaterialDto>(env.PayloadJson, out var mt) || string.IsNullOrWhiteSpace(mt.MaterialId) || string.IsNullOrWhiteSpace(mt.Name) || mt.NominalUtsMpa <= 0 ? RejectCmd(env, digest, "INVALID_MATERIAL_PAYLOAD") : _materials.TryGetValue(mt.MaterialId, out var curMt) && !curMt.IsCustom ? RejectCmd(env, digest, "SYSTEM_MATERIAL_READONLY") : CommitMutation(env, digest, () => { _materials[mt.MaterialId] = mt with { Revision = (_materials.TryGetValue(mt.MaterialId, out var o) ? o.Revision : 0) + 1 }; _dirtyOwners.Remove("MATERIAL_LIB"); _dirtyOwners.Remove("PB07_MATERIAL"); }),
            "SetLanguage" => !TryCmd<SimplePayload>(env.PayloadJson, out var lp) ? ErrSnap(env, digest, "INVALID_PAYLOAD_JSON") : lp.LanguageCode is "VI" or "EN" ? CommitMutation(env, digest, () => _languageCode = lp.LanguageCode) : RejectCmd(env, digest, "INVALID_LANGUAGE_CODE"),
            "SetOperatingMode" => !TryCmd<SimplePayload>(env.PayloadJson, out var mp) ? ErrSnap(env, digest, "INVALID_PAYLOAD_JSON") : mp.Mode is "AUTO" or "SEMI" or "MANUAL" ? CommitMutation(env, digest, () => _operatingMode = mp.Mode) : RejectCmd(env, digest, "INVALID_OPERATING_MODE"),
            "AcknowledgeMessage" => !TryCmd<SimplePayload>(env.PayloadJson, out var ap) ? ErrSnap(env, digest, "INVALID_PAYLOAD_JSON") : _messages.FindIndex(m => m.MessageId == ap.MessageId) is var idx && idx >= 0 ? CommitMutation(env, digest, () => _messages[idx] = _messages[idx] with { Acknowledged = true }) : RejectCmd(env, digest, "MESSAGE_NOT_FOUND"),
            "ApplyAngleCorrection" => ExecApplyCorrection(env, digest, dual: false),
            "ApplyDualAngleCorrection" => ExecApplyCorrection(env, digest, dual: true),
            "ResetAngleCorrection" => !TryCmd<CorrPayload>(env.PayloadJson, out var rc) || !_parts.TryGetValue(rc.PartId, out var rp0) || rc.BendIndex < 1 || rc.BendIndex > rp0.Bends.Count ? RejectCmd(env, digest, "PART_OR_BEND_NOT_FOUND") : CommitMutation(env, digest, () => { var bs = rp0.Bends.ToArray(); bs[rc.BendIndex - 1] = bs[rc.BendIndex - 1] with { AngleCorrectionDeg = 0, DepthCorrectionMm = 0, Y1IndepCorrMm = null, Y2IndepCorrMm = null }; _parts[rp0.PartId] = RecalcPart(rp0 with { Revision = rp0.Revision + 1, Bends = bs }); RefreshSceneAndReady(); }),
            "CopyAngleCorrection" => !TryCmd<CorrPayload>(env.PayloadJson, out var cc) || !_parts.TryGetValue(cc.PartId, out var cp0) || cc.SourceBendIndex < 1 || cc.SourceBendIndex > cp0.Bends.Count || cc.TargetBendIndices is not { Count: > 0 } || cc.TargetBendIndices.Any(i => i < 1 || i > cp0.Bends.Count || i == cc.SourceBendIndex) ? RejectCmd(env, digest, "INVALID_COPY_TARGETS") : CommitMutation(env, digest, () => { var bs = cp0.Bends.ToArray(); var s = bs[cc.SourceBendIndex - 1]; foreach (int ti in cc.TargetBendIndices) bs[ti - 1] = bs[ti - 1] with { AngleCorrectionDeg = s.AngleCorrectionDeg, DepthCorrectionMm = s.DepthCorrectionMm, Y1IndepCorrMm = null, Y2IndepCorrMm = null }; _parts[cp0.PartId] = RecalcPart(cp0 with { Revision = cp0.Revision + 1, Bends = bs }); RefreshSceneAndReady(); }),
            "ExpandStepBend" => !TryCmd<CorrPayload>(env.PayloadJson, out var ep) || !_parts.TryGetValue(ep.PartId, out var ep0) || ep.BendIndex < 1 || ep.BendIndex > ep0.Bends.Count || (ep.StepCount != 99 && ep.StepCount is < 2 or > 50) || !double.IsFinite(ep.RadiusMm) || ep.RadiusMm <= 0 ? RejectCmd(env, digest, "STEP_EXPAND_OUT_OF_DOMAIN") : CommitMutation(env, digest, () => { var src = ep0.Bends[ep.BendIndex - 1]; int cnt = ep.StepCount == 99 ? Math.Clamp((int)Math.Ceiling(Math.Max(2.0, src.TargetAngleDeg / 15.0)), 2, 98) : ep.StepCount; double subAng = Math.Round(180.0 - (180.0 - src.TargetAngleDeg) / cnt, 3), pitch = Math.Round(ep.RadiusMm * Math.PI * (180.0 - src.TargetAngleDeg) / (180.0 * cnt), 3); var list = ep0.Bends.Take(ep.BendIndex - 1).ToList(); for (int k = 0; k < cnt; k++) list.Add(src with { TargetAngleDeg = subAng, BackgaugeXMm = Math.Round(src.BackgaugeXMm + k * pitch, 3), AngleCorrectionDeg = 0, DepthCorrectionMm = 0, Y1IndepCorrMm = null, Y2IndepCorrMm = null, RepeatCount = 1, StepGroupId = $"STEP-{ep.BendIndex}" }); list.AddRange(ep0.Bends.Skip(ep.BendIndex)); _parts[ep0.PartId] = RecalcPart(ep0 with { Revision = ep0.Revision + 1, Bends = list.Select((b, i) => b with { BendIndex = i + 1 }).ToArray() }); RefreshSceneAndReady(); }),
            "AuthProvisionFirstBoot" or "AuthUnlockSetup" or "AuthUnlockService" or "AuthChangePin" or "AuthLock" => ExecAuthNoLock(env, digest, now),
            "SwitchMachineProfile" => ExecSwitchProfileNoLock(env, digest),
            "SystemGetInfo" => CommitReadOnly(env, digest, JsonSerializer.Serialize(new SystemInfoDto("1.1.0", IpcProtocolV1.PackageSemVer, "SMC606_SIM", OperatingSystem.IsLinux() ? "linux-x64" : "win-x64", false, "DEMO_CALIBRATION"), ContractJson.DefaultOptions)),
            "TransferListZone" or "TransferExportPackage" or "TransferInspectPackage" or "TransferImportPackage" or "TransferImportDxfTool" => ExecTransferNoLock(env, digest),
            "BackupList" or "BackupCreate" or "BackupDryRun" or "BackupSavePreimage" or "BackupApplyRestore" or "BackupRollback" or "BackupPostVerify" or "BackupDelete" => ExecBackupNoLock(env, digest),
            "StatisticsResetPeriod" or "ServiceLogsQuery" or "ServiceLogsExport" or "ServiceLogsDelete" or "ServiceLogsRotate" => ExecStatsAndLogsNoLock(env, digest),
            "ParametersWriteReal" or "ParametersPreviewDemo" or "ParametersApplyDemo" or "ParametersVerifyReadback" or "QuitPrepare" or "QuitConfirm" or "QuitCancel" => ExecParamsQuitNoLock(env, digest),
            "MachineSettingsGet" or "MachineSettingsPreviewDrive" or "MachineSettingsApplyDrive" or "MachineSettingsPreviewCalib" or "MachineSettingsApplyCalib" or "MachineSettingsVerifyPlc" => ExecMachineSettingsNoLock(env, digest),
            "TransportCommand" => ExecTransport(env, digest),
            _ => ErrSnap(env, digest, "UNKNOWN_COMMAND_ACTION")
        };
    }

    private StatisticsSnapshotDto BuildStatsNoLock() => new(_lifeBends, Math.Max(0L, _lifeBends - _periodBaseBends), _sessionBends, _lifePowerMs, Math.Max(0L, _lifeRunMs - _periodBaseRunMs), Math.Max(0L, _lifeAlarmMs - _periodBaseAlarmMs), _incompletePowerLoss);
    private static ServiceLogEntryDto ToLogDto(DiagLogItem x) => new(x.SequenceId, x.RecordedUtc, x.Code, x.Severity, x.Source, x.RedactedSummary);
    private void SeedDefaultDiagLogsNoLock() { foreach (var (c, sv, sr, sm, u, pr) in new[] { ("BOOT_INIT", "INFO", "BOOT", "Controller boot session initialized", "2026-11-20T08:00:00Z", true), ("PROFILE_SYNC", "INFO", "CONFIG", "Machine profile synchronized", "2026-11-20T08:05:00Z", false), ("CLOCK_UNVERIFIED", "WARN", "RTC", "Source timestamp unavailable at ingress", "UNKNOWN", false), ("BACKGAUGE_REF", "WARN", "AXIS", "Backgauge reference check advisory", "2026-11-20T08:15:00Z", false), ("IPC_LEASE_RENEW", "INFO", "IPC", "Active HMI lease heartbeat verified", "2026-11-20T08:20:00Z", false), ("CALC_DOMAIN_WARN", "ERROR", "CALC", "Out-of-domain bend calculation rejected", "2026-11-20T08:25:00Z", false), ("SAFETY_LATCH", "FATAL", "SAFETY", "Simulated safety latch recorded", "2026-11-20T08:30:00Z", true), ("UNMAPPED_DIAG", "UNKNOWN", "COLLECTOR", "Unmapped diagnostic telemetry code", "2026-11-20T08:35:00Z", false), ("STORAGE_CHECK", "INFO", "STORAGE", "Diagnostic ring buffer ready", "2026-11-20T08:40:00Z", false) }) _ = AppendDiagNoLock(c, sv, sr, sm, u, pr); }
    private static bool TryParseExplicitUtc(string s, out DateTimeOffset utc) { utc = default; int t = s.IndexOf('T'); if (t <= 0 || t >= s.Length - 1) return false; var tp = s.AsSpan(t + 1); return (s.EndsWith('Z') || s.EndsWith('z') || tp.IndexOf('+') >= 0 || tp.IndexOf('-') >= 0) && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) && (utc = d.ToUniversalTime()) == utc; }
    private static bool TryCheckedAdd(long cur, long delta, out long sum) { if (delta < 0 || cur > long.MaxValue - delta) { sum = cur; return false; } sum = cur + delta; return true; }
    private long AppendDiagNoLock(string? code, string? sev, string? src, string? rawSummary, string? recordedUtc, bool isProtected)
    {
        if (_diagLogs.Count >= MaxDiagLogs) { _diagDroppedCount++; return -1L; }
        string nc = string.Concat((code ?? string.Empty).Trim().ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or ':')); if (nc.Length == 0) nc = "DIAG_UNMAPPED";
        string nsv = (sev ?? string.Empty).Trim().ToUpperInvariant(); if (nsv is not ("INFO" or "WARN" or "ERROR" or "FATAL")) nsv = "UNKNOWN";
        string nsr = string.Concat((src ?? string.Empty).Trim().ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or ':')); if (nsr.Length == 0) nsr = "COLLECTOR";
        string nutc = recordedUtc is null ? UtcIso() : recordedUtc != "UNKNOWN" && TryParseExplicitUtc(recordedUtc, out _) ? recordedUtc : "UNKNOWN";
        string bounded = string.IsNullOrWhiteSpace(rawSummary) ? string.Empty : (rawSummary.Length > 512 ? rawSummary[..512] : rawSummary);
        var sb = new StringBuilder(bounded.Length); foreach (char c in bounded) sb.Append(c <= 0x1F || c == 0x7F || c is '<' or '>' ? ' ' : c);
        string clean = bounded.Length == 0 ? string.Empty : string.Join(' ', PathDiagRx.Replace(SecretDiagRx.Replace(sb.ToString(), "[REDACTED]"), "[REDACTED_PATH]").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length > 160) clean = clean[..160]; if (clean.Length == 0) clean = $"DEMO:{nc}";
        long id = ++_diagSeq; _diagLogs.Add(new(id, nutc, nc, nsv, nsr, clean, isProtected)); return id;
    }
    private bool TryFilterDiagNoLock(StatsLogsCmdPayload p, out List<DiagLogItem> matched, out string? err)
    {
        matched = []; err = null; DateTimeOffset fUtc = default, tUtc = default;
        bool hasF = !string.IsNullOrEmpty(p.FromUtc), hasT = !string.IsNullOrEmpty(p.ToUtc);
        if ((hasF && !TryParseExplicitUtc(p.FromUtc!, out fUtc)) || (hasT && !TryParseExplicitUtc(p.ToUtc!, out tUtc)) || (hasF && hasT && fUtc > tUtc)) { err = "INVALID_UTC_RANGE"; return false; }
        string? sv = string.IsNullOrWhiteSpace(p.SeverityFilter) || string.Equals(p.SeverityFilter, "ALL", StringComparison.OrdinalIgnoreCase) ? null : p.SeverityFilter.Trim();
        string? q = string.IsNullOrWhiteSpace(p.SearchText) ? null : p.SearchText.Trim();
        foreach (var x in _diagLogs.OrderByDescending(i => i.SequenceId))
        {
            if (hasF || hasT) { if (x.RecordedUtc == "UNKNOWN" || !TryParseExplicitUtc(x.RecordedUtc, out var ru) || (hasF && ru < fUtc) || (hasT && ru > tUtc)) continue; }
            if (sv is not null && !string.Equals(x.Severity, sv, StringComparison.OrdinalIgnoreCase)) continue;
            if (q is not null && !x.Code.Contains(q, StringComparison.OrdinalIgnoreCase) && !x.Source.Contains(q, StringComparison.OrdinalIgnoreCase) && !x.RedactedSummary.Contains(q, StringComparison.OrdinalIgnoreCase) && !$"DEMO:{x.Source}:{_currentBootId}:{x.SequenceId}".Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            matched.Add(x);
        }
        return true;
    }
    private CommandResult ExecStatsAndLogsNoLock(CommandEnvelope env, string digest)
    {
        if (_authRole != UserRole.Service) return RejectCmd(env, digest, IpcProtocolV1.AuthRoleForbiddenCode);
        if (!TryCmd<StatsLogsCmdPayload>(env.PayloadJson, out var p)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        switch (env.Action)
        {
            case "StatisticsResetPeriod":
                string? rg = IsAnyRestartRequiredNoLock() ? "RESTART_REQUIRED_PENDING" : !IsStoppedNoLock() ? IpcProtocolV1.MachineNotStoppedCode : _pendingUnknown.Count > 0 ? "PENDING_OPERATION_BLOCKED" : !string.Equals(p.ConfirmationText, "RESET", StringComparison.Ordinal) ? "CONFIRMATION_MISMATCH" : null;
                if (rg is not null) return RejectCmd(env, digest, rg);
                StatisticsSnapshotDto snap = default!;
                return CommitMutation(env, digest, () => { _periodBaseBends = _lifeBends; _periodBaseRunMs = _lifeRunMs; _periodBaseAlarmMs = _lifeAlarmMs; _ = AppendDiagNoLock("STATS_PERIOD_RESET", "INFO", "STATS", "Period counters baseline reset", UtcIso(), true); snap = BuildStatsNoLock(); }, () => ["DATA:" + JsonSerializer.Serialize(snap, ContractJson.DefaultOptions)]);
            case "ServiceLogsQuery":
                if (p.PageIndex < 0 || p.PageSize is < 1 or > 64) return RejectCmd(env, digest, "INVALID_LOG_PAGE");
                if (!TryFilterDiagNoLock(p, out var qm, out string? qErr)) return RejectCmd(env, digest, qErr!);
                long skip = (long)p.PageIndex * p.PageSize;
                return CommitReadOnly(env, digest, JsonSerializer.Serialize(new ServiceLogQueryWire(skip >= qm.Count ? [] : qm.Skip((int)skip).Take(p.PageSize).Select(ToLogDto).ToArray(), qm.Count, p.PageIndex, p.PageSize, _diagLogs.Count >= MaxDiagLogs, _diagDroppedCount), ContractJson.DefaultOptions));
            case "ServiceLogsExport":
                return !TryFilterDiagNoLock(p, out var em, out string? eErr) ? RejectCmd(env, digest, eErr!) : CommitReadOnly(env, digest, JsonSerializer.Serialize(new ServiceLogExportWire("DEMO_SERVICE_LOGS/1", true, MachineId, ProfileCode(), _snapshotRevision, em.Select(ToLogDto).ToArray()), ContractJson.DefaultOptions));
            case "ServiceLogsDelete":
                if (_pendingUnknown.Count > 0) return RejectCmd(env, digest, "PENDING_OPERATION_BLOCKED");
                if (!string.Equals(p.ConfirmationText, "DELETE", StringComparison.Ordinal)) return RejectCmd(env, digest, "CONFIRMATION_MISMATCH");
                int idx = _diagLogs.FindIndex(x => x.SequenceId == p.SequenceId);
                return idx < 0 ? RejectCmd(env, digest, "LOG_ENTRY_NOT_FOUND") : _diagLogs[idx].IsProtected ? RejectCmd(env, digest, "LOG_ENTRY_PROTECTED") : CommitMutation(env, digest, () => _diagLogs.RemoveAt(idx), () => ["DATA:1"]);
            default:
                if (_pendingUnknown.Count > 0) return RejectCmd(env, digest, "PENDING_OPERATION_BLOCKED");
                int keep = p.KeepLatestUnprotectedCount ?? 0;
                if (keep < 0) return RejectCmd(env, digest, "INVALID_RETENTION_COUNT");
                var purge = _diagLogs.Where(x => !x.IsProtected && x.RecordedUtc != "UNKNOWN" && TryParseExplicitUtc(x.RecordedUtc, out _)).OrderByDescending(x => x.SequenceId).Skip(keep).Select(x => x.SequenceId).ToHashSet();
                int purged = 0;
                return CommitMutation(env, digest, () => purged = _diagLogs.RemoveAll(x => purge.Contains(x.SequenceId)), () => ["DATA:" + purged.ToString(CultureInfo.InvariantCulture)]);
        }
    }

    private static bool ValidDemoLabel(string? raw, out string norm)
    {
        norm = string.Empty; if (string.IsNullOrWhiteSpace(raw) || raw != raw.Trim()) return false;
        for (int i = 0; i < raw.Length; i++) if (char.IsSurrogate(raw[i]) && !(char.IsHighSurrogate(raw[i]) && i + 1 < raw.Length && char.IsLowSurrogate(raw[++i]))) return false;
        try { norm = raw.Normalize(NormalizationForm.FormC); } catch { return false; }
        int n = 0; foreach (var r in norm.EnumerateRunes()) if (++n > 24 || r.Value <= 0x1F || r.Value == 0x7F || r.Value is >= 0x202A and <= 0x202E or >= 0x2066 and <= 0x2069) return false;
        return n >= 1;
    }
    private static bool StrictDemoTimeout(string? raw, out int ms)
    {
        ms = 0; if (string.IsNullOrEmpty(raw) || raw.Length > 4 || (raw.Length > 1 && raw[0] == '0')) return false;
        int v = 0; foreach (char c in raw) { if (c is < '0' or > '9') return false; v = v * 10 + (c - '0'); }
        if (v is < 100 or > 5_000) return false; ms = v; return true;
    }
    private string? ValidateDemoNoLock(ParamsQuitCmdPayload p, out DemoParametersWire cand, out bool needRestart)
    {
        cand = _demoState.Stored; needRestart = false;
        if (_authRole != UserRole.Service) return IpcProtocolV1.AuthRoleForbiddenCode;
        if (_pendingUnknown.Count > 0) return "PENDING_OPERATION_BLOCKED";
        if (!IsStoppedNoLock()) return IpcProtocolV1.MachineNotStoppedCode;
        if (p.ExpectedDemoRevision != _demoState.Stored.DemoRevision) return IpcProtocolV1.RevisionConflictCode;
        if (!ValidDemoLabel(p.DemoLabel, out string nl)) return "INVALID_DEMO_LABEL";
        if (!StrictDemoTimeout(p.DemoTimeoutMs, out int ms)) return "INVALID_DEMO_TIMEOUT";
        if (p.DemoModeEnum is not ("A" or "B")) return "INVALID_DEMO_MODE";
        if (nl == _demoState.Stored.DemoLabel && ms == _demoState.Stored.DemoTimeoutMs && p.DemoModeEnum == _demoState.Stored.DemoModeEnum) return "DEMO_EDIT_NO_OP";
        needRestart = p.DemoModeEnum != _demoState.Stored.DemoModeEnum; cand = new(nl, ms, p.DemoModeEnum, _demoState.Stored.DemoRevision + 1); return null;
    }
    private string? ValidateQuitNoLock() => !Enum.IsDefined(_authRole) ? IpcProtocolV1.AuthRoleForbiddenCode : _quitPhase == "CLOSED_SIM" ? "ALREADY_CLOSED" : !IsStoppedNoLock() ? IpcProtocolV1.MachineNotStoppedCode : _pendingUnknown.Count > 0 ? "PENDING_OPERATION_BLOCKED" : _dirtyOwners.Count > 0 ? "DIRTY_OWNER_BLOCKED" : null;
    private CommandResult ExecParamsQuitNoLock(CommandEnvelope env, string digest)
    {
        if (env.Action == "ParametersWriteReal") return RejectCmd(env, digest, "REAL_PARAMETERS_NO_SCHEMA_LOCKED");
        if (env.Action == "QuitCancel") return CommitMutation(env, digest, () => { if (_quitPhase is "PREPARING_QUIT" or "RELEASED_WAIT_GATES") { _quitTicket = null; _quitPhase = "OPEN"; } });
        ParamsQuitCmdPayload p = new();
        if (env.Action is "ParametersPreviewDemo" or "ParametersApplyDemo" or "QuitConfirm" && !TryCmd(env.PayloadJson, out p)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        switch (env.Action)
        {
            case "ParametersPreviewDemo":
                return ValidateDemoNoLock(p, out var pvCand, out bool pvRst) is { } pvErr ? RejectCmd(env, digest, pvErr) : CommitReadOnly(env, digest, JsonSerializer.Serialize(new DemoParametersPreviewWire(_demoState.Stored, pvCand, pvRst), ContractJson.DefaultOptions));
            case "ParametersApplyDemo":
                if (_bkpState.RestartRequired) return RejectCmd(env, digest, "RESTART_REQUIRED_PENDING");
                if (ValidateDemoNoLock(p, out var apCand, out bool apRst) is { } apErr) return RejectCmd(env, digest, apErr);
                bool combRst = _demoState.RestartRequired || apRst; string bootPin = apRst ? _currentBootId : (_demoState.CommittedBootId ?? _currentBootId);
                return CommitMutation(env, digest, () => { _demoState = new(apCand, _demoState.Runtime, combRst ? "RESTART_REQUIRED" : "VERIFY_REQUIRED", combRst, bootPin); _dirtyOwners.Remove("PARAMETERS"); _dirtyOwners.Remove("PARAMETERS_DEMO"); if (combRst) _machineReady = false; }, () => ["DATA:" + JsonSerializer.Serialize(apCand, ContractJson.DefaultOptions)]);
            case "ParametersVerifyReadback":
                string? vErr = _authRole != UserRole.Service ? IpcProtocolV1.AuthRoleForbiddenCode : !IsStoppedNoLock() ? IpcProtocolV1.MachineNotStoppedCode : _demoState.Stage is not ("VERIFY_REQUIRED" or "RESTART_REQUIRED") ? "VERIFY_NOT_PENDING" : _demoState.RestartRequired && _demoState.CommittedBootId == _currentBootId ? "RESTART_REQUIRED_BEFORE_VERIFY" : null;
                if (vErr is not null) return RejectCmd(env, digest, vErr);
                DemoParametersWire verified = _demoState.Stored; bool wasRst = _demoState.RestartRequired;
                return CommitMutation(env, digest, () => { _demoState = _demoState with { Runtime = verified, Stage = "VERIFIED_SIM", RestartRequired = false }; if (wasRst) _machineReady = false; }, () => ["DATA:" + JsonSerializer.Serialize(verified, ContractJson.DefaultOptions)]);
            case "QuitPrepare":
                if (ValidateQuitNoLock() is { } qpErr) return RejectCmd(env, digest, qpErr);
                var qt = new QuitTicketWire($"quit-{Guid.NewGuid():N}", _currentBootId, _authRole);
                return CommitMutation(env, digest, () => { _quitTicket = qt; _quitPhase = "PREPARING_QUIT"; }, () => ["DATA:" + JsonSerializer.Serialize(qt, ContractJson.DefaultOptions)]);
            default:
                if (_quitPhase != "PREPARING_QUIT" || _quitTicket is not { } curQt || curQt.TicketId != p.TicketId || curQt.PinnedBootId != _currentBootId || curQt.PinnedRole != _authRole) return RejectCmd(env, digest, "STALE_QUIT_TICKET");
                if (ValidateQuitNoLock() is { } qcErr) return RejectCmd(env, digest, qcErr);
                return CommitMutation(env, digest, () => { _activeLease = null; _quitTicket = null; _quitPhase = "CLOSED_SIM"; _machineReady = false; }, () => ["DATA:\"CLOSED_SIM\""]);
        }
    }

    private CommandResult ExecMachineSettingsNoLock(CommandEnvelope env, string digest)
    {
        bool rst = IsAnyRestartRequiredNoLock() || SuppressReadyNoLock() || _bkpState.RestoreStage == "PREPARED";
        var r = _msStore.Execute(env.Action, env.PayloadJson, _authRole, IsStoppedNoLock(), _pendingUnknown.Count > 0, rst);
        return r.BadJson ? ErrSnap(env, digest, r.Error!) : r.Error is not null ? RejectCmd(env, digest, r.Error)
            : !r.Mutates ? CommitReadOnly(env, digest, r.DataJson)
            : CommitMutation(env, digest, () => { if (r.NextProfile is { } nk && nk != _profileKind) { _profileKind = nk; _profileRevision++; if (nk == MachineProfileKind.DualY1Y2) _axisMm[1] = _axisMm[0]; _telemetrySeq++; foreach (var k in _parts.Keys.ToArray()) _parts[k] = _parts[k] with { Revision = _parts[k].Revision + 1, ValidationRequired = true }; _currentScene = null; } _dirtyOwners.Remove("PARAMETERS"); _dirtyOwners.Remove("PARAMETERS_MACHINE"); RefreshSceneAndReady(); }, () => ["DATA:" + r.DataJson]);
    }

    private CommandResult CommitReadOnly(CommandEnvelope env, string digest, string dataJson) => BoundedPut(_completed, _completedQ, env.Token, new(new(env.Token, OperationOutcome.Committed, env.ExpectedRevision, _snapshotRevision, digest), _snapshotRevision, SnapshotJsonNoLock(), ["DATA:" + dataJson]));
    private bool IsStoppedNoLock() => !_faulted && _cyclePhase is "Idle" or "Completed" or "Stopped";
    private static bool HasReparse(FileSystemInfo fsi) { try { if (fsi.LinkTarget is not null) return true; } catch { } try { var a = fsi.Attributes; return a != (FileAttributes)(-1) && (a & FileAttributes.ReparsePoint) != 0; } catch { return false; } }
    private static bool HasAllowedExt(string name) => AllowedZoneExts.Any(ext => name.Length > ext.Length && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
    private bool CheckZoneNoLock(TransferZoneKind z, out string dir, out string? err) { dir = string.Empty; err = z is not (TransferZoneKind.Local or TransferZoneKind.Usb or TransferZoneKind.SmbLan2) ? "INVALID_TRANSFER_ZONE" : z == TransferZoneKind.SmbLan2 && _authRole is not (UserRole.Setup or UserRole.Service) ? "ROLE_FORBIDDEN" : null; if (err is not null) return false; dir = GetZoneDirectory(z); if (HasReparse(new DirectoryInfo(ZonesBaseDir)) || HasReparse(new DirectoryInfo(dir))) { err = "SYMLINK_REPARSE_REJECTED"; return false; } return true; }
    private static bool IsPortableStem(string? raw, int maxCp, out string norm) { norm = string.Empty; if (string.IsNullOrWhiteSpace(raw) || raw != raw.Trim() || raw[0] == '.' || raw[^1] == '.' || raw.Any(char.IsControl)) return false; try { norm = raw.Normalize(NormalizationForm.FormC); } catch { return false; } int cp = norm.EnumerateRunes().Count(); int dot = norm.IndexOf('.'); string bs = dot >= 0 ? norm[..dot] : norm; return cp >= 1 && cp <= maxCp && bs.Length > 0 && !norm.Any(char.IsControl) && !norm.Contains("..", StringComparison.Ordinal) && norm.IndexOfAny(BadFileChars) < 0 && !DosReserved.Contains(bs); }
    private static bool ResolveExportName(string? raw, out string stem, out string fileName, out string err) { stem = fileName = string.Empty; err = "INVALID_PACKAGE_NAME"; if (string.IsNullOrWhiteSpace(raw) || raw != raw.Trim()) return false; string ext = ".pblib.json", cand = raw; if (raw.EndsWith(".pbpart.json", StringComparison.OrdinalIgnoreCase)) { ext = ".pbpart.json"; cand = raw[..^12]; } else if (raw.EndsWith(".pblib.json", StringComparison.OrdinalIgnoreCase)) { ext = ".pblib.json"; cand = raw[..^11]; } else if (raw.Contains('.')) { err = HasAllowedExt(raw) ? "EXTENSION_NOT_ALLOWED" : "INVALID_PACKAGE_NAME"; return false; } if (!IsPortableStem(cand, 64, out stem)) return false; fileName = stem + ext; return true; }
    private static string? ResolveZoneFile(string dir, string? rel, out string fullPath) { fullPath = string.Empty; if (string.IsNullOrWhiteSpace(rel)) return "INVALID_TRANSFER_FILE_NAME"; if (rel[0] is '/' or '\\' || rel.Contains(':') || Path.IsPathRooted(rel) || rel.Contains("..", StringComparison.Ordinal) || rel.IndexOfAny(['/', '\\']) >= 0) return "PATH_TRAVERSAL_REJECTED"; if (!IsPortableStem(rel, 128, out _)) return "INVALID_TRANSFER_FILE_NAME"; if (!HasAllowedExt(rel)) return "EXTENSION_NOT_ALLOWED"; string cand = Path.GetFullPath(Path.Combine(dir, rel)); if (!string.Equals(Path.GetDirectoryName(cand), Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) return "PATH_TRAVERSAL_REJECTED"; if (HasReparse(new DirectoryInfo(cand)) || HasReparse(new FileInfo(cand))) return "SYMLINK_REPARSE_REJECTED"; if (Directory.Exists(cand)) return "INVALID_TRANSFER_FILE_NAME"; fullPath = cand; return null; }
    private static string ShaUtf8(string s) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    private static string PkgManifestSha(string pkgId, string prof, string comment, IReadOnlyList<PkgItemWire> items) => ShaUtf8(JsonSerializer.Serialize(new CanonicalManifestWire(pkgId, "PB_TRANSFER_FIXTURE/1", "mm", prof, "production-data", comment, items), ContractJson.DefaultOptions));

    private CommandResult ExecTransferNoLock(CommandEnvelope env, string digest)
    {
        try
        {
            if (!TryCmd<TransferPayload>(env.PayloadJson, out var p)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
            if (!CheckZoneNoLock(p.Zone, out string dir, out string? zErr)) return RejectCmd(env, digest, zErr!);
            if (env.Action == "TransferListZone") return CommitReadOnly(env, digest, JsonSerializer.Serialize(new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.TopDirectoryOnly).Where(f => !HasReparse(f) && f.Length is >= 0 and <= 10_485_760 && HasAllowedExt(f.Name)).OrderBy(f => f.Name, StringComparer.Ordinal).Select(f => new TransferZoneFileWire(f.Name, f.Length)).ToArray(), ContractJson.DefaultOptions));
            if (env.Action == "TransferInspectPackage") return TryReadPackageNoLock(dir, p.RelativeFileName, out var ipkg, out string? iErr) ? CommitReadOnly(env, digest, JsonSerializer.Serialize(ipkg, ContractJson.DefaultOptions)) : RejectCmd(env, digest, iErr!);
            if (IsAnyRestartRequiredNoLock()) return RejectCmd(env, digest, "RESTART_REQUIRED_PENDING");
            if (!IsStoppedNoLock()) return RejectCmd(env, digest, IpcProtocolV1.MachineNotStoppedCode);
            return env.Action == "TransferImportDxfTool" ? ExecImportDxfNoLock(env, digest, dir, p) : env.Action == "TransferExportPackage" ? ExecExportPkgNoLock(env, digest, dir, p) : ExecImportPkgNoLock(env, digest, dir, p);
        }
        catch (UnauthorizedAccessException) { return RejectCmd(env, digest, "TRANSFER_ACCESS_DENIED"); }
        catch (IOException) { return RejectCmd(env, digest, "TRANSFER_IO_ERROR"); }
    }

    private CommandResult ExecExportPkgNoLock(CommandEnvelope env, string digest, string dir, TransferPayload p)
    {
        if (!ResolveExportName(p.PackageName, out string stem, out string outFile, out string nErr)) return RejectCmd(env, digest, nErr);
        if (ResolveZoneFile(dir, outFile, out string dst) is { } pErr) return RejectCmd(env, digest, pErr);
        string comment = (p.Comment ?? string.Empty).Normalize(NormalizationForm.FormC);
        if (comment.Any(char.IsControl) || comment.EnumerateRunes().Count() > 160) return RejectCmd(env, digest, "INVALID_PACKAGE_COMMENT");
        if (p.SelectedKeys is not { Count: > 0 and <= 64 }) return RejectCmd(env, digest, "INVALID_TRANSFER_SELECTION");
        var chosen = new List<string>(); var chosenSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (string k in p.SelectedKeys) { if (string.IsNullOrWhiteSpace(k) || !chosenSet.Add(k)) return RejectCmd(env, digest, "INVALID_TRANSFER_SELECTION"); if (k.StartsWith("PARAM_", StringComparison.Ordinal) || k.StartsWith("BACKUP_", StringComparison.Ordinal) || k.StartsWith("LOG_", StringComparison.Ordinal) || k.StartsWith("TRACE_", StringComparison.Ordinal) || k.StartsWith("OFFLINE_", StringComparison.Ordinal)) return RejectCmd(env, digest, "RESTRICTED_GROUP_FORBIDDEN"); chosen.Add(k); }
        foreach (var pt in _parts.Values.OrderBy(x => x.PartId, StringComparer.Ordinal))
        {
            if (!chosenSet.Contains("PART_" + pt.PartId)) continue;
            if (!_materials.TryGetValue(pt.MaterialId, out var mat) || !_punches.TryGetValue(pt.PunchId, out var pu) || !_dies.TryGetValue(pt.DieId, out var di)) return RejectCmd(env, digest, "DEPENDENCY_SNAPSHOT_MISMATCH");
            if (_pinnedPartRevisions.TryGetValue(pt.PartId, out var pin) && (mat.Revision != pin.MaterialRevision || pu.Revision != pin.PunchRevision || di.Revision != pin.DieRevision)) return RejectCmd(env, digest, "DEPENDENCY_SNAPSHOT_MISMATCH");
            foreach (string dep in new[] { "MATERIAL_" + mat.MaterialId, "PUNCH_" + pu.PunchId, "DIE_" + di.DieId }) if (!chosenSet.Contains(dep)) { if (!p.IncludeDependenciesConsent) return RejectCmd(env, digest, "DEPENDENCY_CLOSURE_REQUIRED"); chosenSet.Add(dep); chosen.Add(dep); }
        }
        if (chosen.Count > 64) return RejectCmd(env, digest, "PACKAGE_ITEM_LIMIT_EXCEEDED");
        var items = new List<PkgItemWire>(chosen.Count); var entries = new List<PkgEntryWire>(chosen.Count); long total = 0; string prof = ProfileCode();
        foreach (string k in chosen)
        {
            string kind, sid, nm, json; long rev; string? itemProf = null; IReadOnlyList<string> deps = [];
            if (k.StartsWith("MATERIAL_", StringComparison.Ordinal) && _materials.TryGetValue(sid = k[9..], out var m)) { kind = "material"; nm = m.Name; rev = m.Revision; json = JsonSerializer.Serialize(m, ContractJson.DefaultOptions); }
            else if (k.StartsWith("PUNCH_", StringComparison.Ordinal) && _punches.TryGetValue(sid = k[6..], out var pu)) { kind = "punch"; nm = pu.Name; rev = pu.Revision; json = JsonSerializer.Serialize(pu, ContractJson.DefaultOptions); }
            else if (k.StartsWith("DIE_", StringComparison.Ordinal) && _dies.TryGetValue(sid = k[4..], out var di)) { kind = "die"; nm = di.Name; rev = di.Revision; json = JsonSerializer.Serialize(di, ContractJson.DefaultOptions); }
            else if (k.StartsWith("PART_", StringComparison.Ordinal) && _parts.TryGetValue(sid = k[5..], out var pt)) { kind = "part"; nm = pt.Name; rev = pt.Revision; itemProf = prof; deps = ["MATERIAL_" + pt.MaterialId, "PUNCH_" + pt.PunchId, "DIE_" + pt.DieId]; json = JsonSerializer.Serialize(pt with { ValidationRequired = true, Bends = pt.Bends.Select(b => b with { Calculation = null }).ToArray() }, ContractJson.DefaultOptions); }
            else return RejectCmd(env, digest, "INVALID_TRANSFER_SELECTION");
            int bLen = Encoding.UTF8.GetByteCount(json); total += bLen;
            if (bLen <= 0 || bLen > 131_072 || total > 2_097_152) return RejectCmd(env, digest, "PACKAGE_SIZE_EXCEEDED");
            string ep = $"data/{k}.json"; items.Add(new(k, kind, sid, nm, rev, itemProf, ep, bLen, ShaUtf8(json), deps)); entries.Add(new(ep, json));
        }
        if (File.Exists(dst)) return RejectCmd(env, digest, "PACKAGE_ALREADY_EXISTS");
        var man = new TransferManifestDto(stem, "PB_TRANSFER_FIXTURE/1", PkgManifestSha(stem, prof, comment, items), total, items.Select(i => i.Key).ToArray());
        string envJson = JsonSerializer.Serialize(new PkgEnvelopeWire(man, "mm", prof, "production-data", comment, items, entries), ContractJson.DefaultOptions);
        return CommitMutation(env, digest, () => { string tmp = Path.Combine(dir, $".staging.{Guid.NewGuid():N}.tmp"); File.WriteAllText(tmp, envJson, Encoding.UTF8); File.Move(tmp, dst, overwrite: false); }, () => ["DATA:" + JsonSerializer.Serialize(man, ContractJson.DefaultOptions)]);
    }

    private bool TryReadPackageNoLock(string dir, string? relFile, out PkgEnvelopeWire? pkg, out string? err)
    {
        pkg = null; if ((err = ResolveZoneFile(dir, relFile, out string full)) is not null) return false;
        if (full.EndsWith(".pbcfg.json", StringComparison.OrdinalIgnoreCase)) { err = "RESTRICTED_GROUP_FORBIDDEN"; return false; }
        if (!full.EndsWith(".pbpart.json", StringComparison.OrdinalIgnoreCase) && !full.EndsWith(".pblib.json", StringComparison.OrdinalIgnoreCase)) { err = "EXTENSION_NOT_ALLOWED"; return false; }
        var fi = new FileInfo(full); if (!fi.Exists) { err = "TRANSFER_FILE_NOT_FOUND"; return false; }
        if (fi.Length > 10_485_760) { err = "FILE_SIZE_LIMIT_EXCEEDED"; return false; }
        if (!TryCmd<PkgEnvelopeWire>(File.ReadAllText(full, Encoding.UTF8), out var w) || w.Manifest is null || w.Items is null || w.Entries is null) { err = "INVALID_PACKAGE_SCHEMA"; return false; }
        err = w.Purpose is "parameters" or "machine-config" or "offline-full" or "backups" or "backup" or "logs" or "traces" ? "RESTRICTED_GROUP_FORBIDDEN" : w.Manifest.SchemaVersion != "PB_TRANSFER_FIXTURE/1" ? "UNSUPPORTED_PACKAGE_SCHEMA" : w.Purpose != "production-data" || w.Unit != "mm" ? "INVALID_PACKAGE_SCHEMA" : w.Profile != ProfileCode() ? "PROFILE_MISMATCH" : w.Items.Count is < 1 or > 64 || w.Entries.Count != w.Items.Count ? "PACKAGE_ENTRY_MISMATCH" : null;
        if (err is not null) return false;
        var map = new Dictionary<string, string>(StringComparer.Ordinal); foreach (var e in w.Entries) if (e is null || string.IsNullOrEmpty(e.Path) || !map.TryAdd(e.Path, e.PayloadJson)) { err = "INVALID_PACKAGE_SCHEMA"; return false; }
        long total = 0;
        foreach (var it in w.Items) { if (it is null || it.Path != $"data/{it.Key}.json" || !map.TryGetValue(it.Path, out string? ej) || (it.Kind == "part" ? it.Profile != w.Profile : it.Profile is not null)) { err = "INVALID_PACKAGE_SCHEMA"; return false; } int bLen = Encoding.UTF8.GetByteCount(ej); total += bLen; if (bLen <= 0 || bLen > 131_072 || total > 2_097_152 || ShaUtf8(ej) != it.Sha256Hex) { err = "SHA256_MISMATCH"; return false; } if (bLen != it.SizeBytes) { err = "PACKAGE_SIZE_MISMATCH"; return false; } }
        if (total != w.Manifest.SizeBytes || !string.Equals(PkgManifestSha(w.Manifest.PackageId, w.Profile, w.Comment ?? string.Empty, w.Items), w.Manifest.Sha256Hex, StringComparison.OrdinalIgnoreCase)) { err = "SHA256_MISMATCH"; return false; }
        pkg = w; return true;
    }

    private CommandResult ExecImportPkgNoLock(CommandEnvelope env, string digest, string dir, TransferPayload p)
    {
        if (!TryReadPackageNoLock(dir, p.RelativeFileName, out var pkg, out string? iErr) || pkg is null) return RejectCmd(env, digest, iErr ?? "INVALID_PACKAGE_SCHEMA");
        var byKey = pkg.Items.ToDictionary(i => i.Key, StringComparer.Ordinal);
        var selected = p.SelectedKeys is { Count: > 0 } ? p.SelectedKeys : pkg.Items.Select(i => i.Key).ToArray();
        var selSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (string k in selected) if (string.IsNullOrWhiteSpace(k) || !byKey.ContainsKey(k) || !selSet.Add(k)) return RejectCmd(env, digest, "INVALID_TRANSFER_SELECTION");
        var dec = p.ConflictDecisions ?? []; int Act(string k) => dec.TryGetValue(k, out var d) ? d.Action : 0;
        var active = new HashSet<string>(StringComparer.Ordinal);
        foreach (string k in selected) { int a = Act(k); if (a is < 0 or > 3) return RejectCmd(env, digest, "UNRESOLVED_CONFLICT"); if (a == 1) continue; if (byKey[k].Kind != "part" && _authRole == UserRole.Operator) return RejectCmd(env, digest, "ROLE_FORBIDDEN"); active.Add(k); }
        if (active.Count == 0) return RejectCmd(env, digest, "ALL_ITEMS_SKIPPED");
        var entMap = pkg.Entries.ToDictionary(e => e.Path, e => e.PayloadJson, StringComparer.Ordinal);
        var nm = new Dictionary<string, MaterialDto>(_materials, StringComparer.Ordinal); var npu = new Dictionary<string, PunchDto>(_punches, StringComparer.Ordinal);
        var ndi = new Dictionary<string, DieDto>(_dies, StringComparer.Ordinal); var npt = new Dictionary<string, PartProgramDto>(_parts, StringComparer.Ordinal);
        var npin = new Dictionary<string, PartPinWire>(_pinnedPartRevisions, StringComparer.Ordinal);
        var k2id = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string k in active.Where(x => byKey[x].Kind == "part"))
            foreach (string dep in byKey[k].Deps)
                if (Act(dep) == 1) return RejectCmd(env, digest, "DEPENDENCY_CLOSURE_MISSING");
                else if (!active.Contains(dep))
                {
                    if (!byKey.TryGetValue(dep, out var di) || !entMap.TryGetValue(di.Path, out string? dj)) return RejectCmd(env, digest, "DEPENDENCY_CLOSURE_MISSING");
                    string? exId = di.Kind == "material" && TryCmd<MaterialDto>(dj, out var pm) && nm.TryGetValue(pm.MaterialId, out var lm) && lm.Revision == pm.Revision && lm.NominalUtsMpa == pm.NominalUtsMpa && lm.EModulusGpa == pm.EModulusGpa && lm.KFactor == pm.KFactor && lm.DatasetKind == pm.DatasetKind ? lm.MaterialId
                        : di.Kind == "punch" && TryCmd<PunchDto>(dj, out var pp) && npu.TryGetValue(pp.PunchId, out var lp) && lp.Revision == pp.Revision && lp.HeightMm == pp.HeightMm && lp.RadiusMm == pp.RadiusMm && lp.AngleDeg == pp.AngleDeg && lp.MaxLoadTonPerMeter == pp.MaxLoadTonPerMeter ? lp.PunchId
                        : di.Kind == "die" && TryCmd<DieDto>(dj, out var pd) && ndi.TryGetValue(pd.DieId, out var ld) && ld.Revision == pd.Revision && ld.VOpeningMm == pd.VOpeningMm && ld.HeightMm == pd.HeightMm && ld.RadiusMm == pd.RadiusMm && ld.AngleDeg == pd.AngleDeg && ld.MaxLoadTonPerMeter == pd.MaxLoadTonPerMeter ? ld.DieId : null;
                    if (exId is null) return RejectCmd(env, digest, "DEPENDENCY_CLOSURE_MISSING");
                    k2id[dep] = exId;
                }
        var refIds = new HashSet<string>(npt.Values.SelectMany(pt => new[] { pt.MaterialId, pt.PunchId, pt.DieId }), StringComparer.Ordinal);
        var batchNames = new HashSet<string>(StringComparer.Ordinal); var rcpMap = new Dictionary<string, PkgReceiptWire>(StringComparer.Ordinal); long seq = _impSeq;
        foreach (string k in selected.OrderBy(x => byKey[x].Kind == "part" ? 1 : 0))
        {
            var it = byKey[k]; int act = Act(k);
            if (act == 1) { rcpMap[k] = new(k, null, "SKIPPED"); continue; }
            string rawName = act == 2 ? (dec.GetValueOrDefault(k)?.NewName ?? string.Empty) : it.Name;
            if (!IsPortableStem(rawName, 64, out string targetName)) return RejectCmd(env, digest, "INVALID_PACKAGE_NAME");
            if (!batchNames.Add($"{it.Kind}:{targetName.ToUpperInvariant()}")) return RejectCmd(env, digest, "DUPLICATE_BATCH_NAME");
            string? cfId = it.Kind switch { "material" => nm.Values.FirstOrDefault(x => string.Equals(x.Name, targetName, StringComparison.OrdinalIgnoreCase))?.MaterialId, "punch" => npu.Values.FirstOrDefault(x => string.Equals(x.Name, targetName, StringComparison.OrdinalIgnoreCase))?.PunchId, "die" => ndi.Values.FirstOrDefault(x => string.Equals(x.Name, targetName, StringComparison.OrdinalIgnoreCase))?.DieId, _ => npt.Values.FirstOrDefault(x => string.Equals(x.Name, targetName, StringComparison.OrdinalIgnoreCase))?.PartId };
            if (cfId is not null && act != 3) return RejectCmd(env, digest, "UNRESOLVED_CONFLICT");
            if (cfId is null && act == 3) return RejectCmd(env, digest, "OVERWRITE_TARGET_NOT_FOUND");
            if (cfId is not null && ((it.Kind == "part" && cfId == _activePartId) || (it.Kind != "part" && refIds.Contains(cfId)) || (it.Kind == "material" && !nm[cfId].IsCustom))) return RejectCmd(env, digest, "OVERWRITE_ACTIVE_OR_REFERENCED_FORBIDDEN");
            string localId = cfId ?? $"{it.Kind.ToUpperInvariant()}-IMP-{++seq:D4}", ej = entMap[it.Path], prov = "TRANSFER_IMPORT:" + k;
            if (it.Kind == "material" && TryCmd<MaterialDto>(ej, out var mDto)) nm[localId] = mDto with { MaterialId = localId, Name = targetName, Revision = cfId is null ? 1 : nm[cfId].Revision + 1, IsCustom = true };
            else if (it.Kind == "punch" && TryCmd<PunchDto>(ej, out var pDto)) npu[localId] = pDto with { PunchId = localId, Name = targetName, Revision = cfId is null ? 1 : npu[cfId].Revision + 1, GeometryUsable = false, Provenance = prov };
            else if (it.Kind == "die" && TryCmd<DieDto>(ej, out var dDto)) ndi[localId] = dDto with { DieId = localId, Name = targetName, Revision = cfId is null ? 1 : ndi[cfId].Revision + 1, GeometryUsable = false, Provenance = prov };
            else if (it.Kind == "part" && TryCmd<PartProgramDto>(ej, out var ptDto))
            {
                if (!k2id.TryGetValue("MATERIAL_" + ptDto.MaterialId, out string? mid) || !k2id.TryGetValue("PUNCH_" + ptDto.PunchId, out string? pid) || !k2id.TryGetValue("DIE_" + ptDto.DieId, out string? did) || !nm.ContainsKey(mid) || !npu.ContainsKey(pid) || !ndi.ContainsKey(did)) return RejectCmd(env, digest, "DEPENDENCY_CLOSURE_MISSING");
                npt[localId] = ptDto with { PartId = localId, Name = targetName, Revision = cfId is null ? 1 : npt[cfId].Revision + 1, MaterialId = mid, PunchId = pid, DieId = did, ValidationRequired = true, Bends = ptDto.Bends.Select(b => b with { Calculation = null }).ToArray() };
                npin[localId] = new(nm[mid].Revision, npu[pid].Revision, ndi[did].Revision);
            }
            else return RejectCmd(env, digest, "INVALID_PACKAGE_SCHEMA");
            k2id[k] = localId; rcpMap[k] = new(k, localId, cfId is null ? "CREATED" : "OVERWRITTEN");
        }
        var receipts = selected.Select(k => rcpMap[k]).ToArray();
        return CommitMutation(env, digest, () => { _impSeq = seq; _materials.Clear(); foreach (var kv in nm) _materials[kv.Key] = kv.Value; _punches.Clear(); foreach (var kv in npu) _punches[kv.Key] = kv.Value; _dies.Clear(); foreach (var kv in ndi) _dies[kv.Key] = kv.Value; _parts.Clear(); foreach (var kv in npt) _parts[kv.Key] = kv.Value; _pinnedPartRevisions.Clear(); foreach (var kv in npin) _pinnedPartRevisions[kv.Key] = kv.Value; }, () => ["DATA:" + JsonSerializer.Serialize(receipts, ContractJson.DefaultOptions)]);
    }

    private static bool TryParseClosedDxf(string dxf, out double widthMm, out double heightMm, out string err)
    {
        widthMm = heightMm = 0; err = "DXF_MALFORMED_SYNTAX";
        var lines = dxf.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        int len = lines.Length; while (len > 0 && string.IsNullOrWhiteSpace(lines[len - 1])) len--;
        if (len < 4 || len % 2 != 0) return false;
        string? sec = null; bool closedPoly = false; var pts = new List<(double X, double Y)>(); double? cx = null;
        for (int i = 0; i + 1 < len; i += 2)
        {
            if (!int.TryParse(lines[i].AsSpan().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int c)) return false;
            string v = lines[i + 1].Trim();
            if (c == 0 && v.Equals("EOF", StringComparison.OrdinalIgnoreCase)) break;
            if (c == 0 && v.Equals("SECTION", StringComparison.OrdinalIgnoreCase) && i + 3 < len) { sec = lines[i + 3].Trim().ToUpperInvariant(); i += 2; continue; }
            if (c == 0 && v.Equals("ENDSEC", StringComparison.OrdinalIgnoreCase)) { sec = null; continue; }
            if (sec != "ENTITIES") continue;
            if (c is 30 or 31 or 38 && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double z) && Math.Abs(z) > 1e-6) { err = "DXF_UNSUPPORTED_3D_OR_EXTRUSION"; return false; }
            if (c == 0 && !v.Equals("LWPOLYLINE", StringComparison.OrdinalIgnoreCase) && !v.Equals("LINE", StringComparison.OrdinalIgnoreCase)) { err = "DXF_UNSUPPORTED_ENTITY"; return false; }
            if (c == 70 && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fl) && (fl & 1) != 0) closedPoly = true;
            if (c is 10 or 11 && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double x) && double.IsFinite(x)) cx = x;
            else if (c is 20 or 21 && cx.HasValue && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double y) && double.IsFinite(y)) { pts.Add((cx.Value, y)); cx = null; }
        }
        bool loop = closedPoly || (pts.Count >= 6 && Math.Sqrt(Math.Pow(pts[0].X - pts[^1].X, 2) + Math.Pow(pts[0].Y - pts[^1].Y, 2)) <= 0.05);
        if (!loop) { err = "DXF_OPEN_CONTOUR"; return false; }
        var uniq = pts.Distinct().ToArray(); if (uniq.Length < 3) { err = "DXF_DEGENERATE_CONTOUR"; return false; }
        widthMm = uniq.Max(p => p.X) - uniq.Min(p => p.X); heightMm = uniq.Max(p => p.Y) - uniq.Min(p => p.Y);
        if (widthMm <= 1e-6 || heightMm <= 1e-6) { err = "DXF_DEGENERATE_CONTOUR"; return false; }
        err = string.Empty; return true;
    }

    private CommandResult ExecImportDxfNoLock(CommandEnvelope env, string digest, string dir, TransferPayload p)
    {
        if (_authRole == UserRole.Operator) return RejectCmd(env, digest, "ROLE_FORBIDDEN");
        if (ResolveZoneFile(dir, p.RelativeFileName, out string full) is { } pErr) return RejectCmd(env, digest, pErr);
        if (!full.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase)) return RejectCmd(env, digest, "EXTENSION_NOT_ALLOWED");
        var fi = new FileInfo(full); if (!fi.Exists) return RejectCmd(env, digest, "TRANSFER_FILE_NOT_FOUND");
        if (fi.Length > 10_485_760) return RejectCmd(env, digest, "FILE_SIZE_LIMIT_EXCEEDED");
        if (!TryParseClosedDxf(File.ReadAllText(full, Encoding.UTF8), out double wMm, out double hMm, out string dErr)) return RejectCmd(env, digest, dErr);
        string tid = (p.ToolId ?? string.Empty).Trim();
        if (tid.Length is < 1 or > 64 || tid.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')) || !IsPortableStem(p.Name, 64, out string tname) || !double.IsFinite(p.RadiusMm) || p.RadiusMm < 0 || !double.IsFinite(p.AngleDeg) || p.AngleDeg is <= 0 or >= 180) return RejectCmd(env, digest, "INVALID_DRAFT_TOOL");
        if (string.Equals(p.ToolKind, "PUNCH", StringComparison.OrdinalIgnoreCase)) { if (_punches.ContainsKey(tid) || _punches.Values.Any(x => string.Equals(x.Name, tname, StringComparison.OrdinalIgnoreCase))) return RejectCmd(env, digest, "TOOL_ALREADY_EXISTS"); var pu = new PunchDto(tid, tname, 1, hMm, p.RadiusMm, p.AngleDeg, null, false, "DXF_IMPORT_UNVERIFIED"); return CommitMutation(env, digest, () => _punches[tid] = pu, () => ["DATA:" + JsonSerializer.Serialize(pu, ContractJson.DefaultOptions)]); }
        double vo = p.VOpeningMm ?? Math.Max(1.0, Math.Round(wMm * 0.5, 3));
        if (string.Equals(p.ToolKind, "DIE", StringComparison.OrdinalIgnoreCase) && double.IsFinite(vo) && vo > 0) { if (_dies.ContainsKey(tid) || _dies.Values.Any(x => string.Equals(x.Name, tname, StringComparison.OrdinalIgnoreCase))) return RejectCmd(env, digest, "TOOL_ALREADY_EXISTS"); var di = new DieDto(tid, tname, 1, vo, hMm, p.RadiusMm, p.AngleDeg, null, false, "DXF_IMPORT_UNVERIFIED"); return CommitMutation(env, digest, () => _dies[tid] = di, () => ["DATA:" + JsonSerializer.Serialize(di, ContractJson.DefaultOptions)]); }
        return RejectCmd(env, digest, "INVALID_DRAFT_TOOL");
    }

    private CommandResult ExecAuthNoLock(CommandEnvelope env, string digest, long now)
    {
        if (env.Action == "AuthLock") { AuthSessionDto lk = default!; return CommitMutation(env, digest, () => { _authRole = UserRole.Operator; _authExpiresMonoMs = null; _svcKeyPresent = false; _authSessionId = $"auth-{++_authSeq:D4}"; lk = BuildAuthNoLock(); }, () => [ AuthData(lk) ]); }
        if (!TryCmd<SimplePayload>(env.PayloadJson, out var p)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        if (env.Action == "AuthProvisionFirstBoot")
        {
            string? perr = !_firstBootPinReq ? "ALREADY_PROVISIONED" : !IsValidPin(p.SetupPin) || !IsValidPin(p.ServicePin) ? "INVALID_PIN_FORMAT" : p.SetupPin == p.ServicePin ? "SETUP_SERVICE_PIN_MUST_DIFFER" : !IsValidSvcKey(p.ServiceKeyToken) ? "INVALID_SERVICE_KEY_FORMAT" : null;
            if (perr is not null) return RejectCmd(env, digest, perr);
            AuthSessionDto pr = default!;
            return CommitMutation(env, digest, () => { _setupPin = p.SetupPin; _servicePin = p.ServicePin; _serviceKey = p.ServiceKeyToken; _firstBootPinReq = false; _authRole = UserRole.Operator; _authExpiresMonoMs = null; _svcKeyPresent = false; _failedAuth = 0; _cooldownUntilMonoMs = null; pr = BuildAuthNoLock(); }, () => [ AuthData(pr) ]);
        }
        if (_firstBootPinReq) return RejectCmd(env, digest, IpcProtocolV1.FirstBootPinRequiredCode);
        if (_cooldownUntilMonoMs is long until) { if (now < _cooldownStartMonoMs || now < until) return RejectCmd(env, digest, "AUTH_COOLDOWN_ACTIVE"); _cooldownUntilMonoMs = null; _failedAuth = 0; }
        if (env.Action is "AuthUnlockSetup" or "AuthUnlockService")
        {
            bool svc = env.Action == "AuthUnlockService";
            if (svc ? (p.Pin != _servicePin || p.ServiceKeyToken != _serviceKey) : p.Pin != _setupPin) return FailCredNoLock(env, digest, now);
            AuthSessionDto ul = default!;
            return CommitMutation(env, digest, () => { _authRole = svc ? UserRole.Service : UserRole.Setup; _svcKeyPresent = svc; _authExpiresMonoMs = AddClamped(now, 600_000L); _failedAuth = 0; _cooldownUntilMonoMs = null; _authSessionId = $"auth-{++_authSeq:D4}"; ul = BuildAuthNoLock(); }, () => [ AuthData(ul) ]);
        }
        if (p.TargetRole is not (UserRole.Setup or UserRole.Service) || _authRole == UserRole.Operator || (_authRole == UserRole.Setup && p.TargetRole != UserRole.Setup)) return RejectCmd(env, digest, IpcProtocolV1.AuthRoleForbiddenCode);
        if (!(_authRole == UserRole.Service ? (p.CurrentPin == _servicePin || (p.TargetRole == UserRole.Setup && p.CurrentPin == _setupPin)) : p.CurrentPin == _setupPin)) return FailCredNoLock(env, digest, now);
        string? cerr = !IsValidPin(p.NewPin) ? "INVALID_PIN_FORMAT" : (p.TargetRole == UserRole.Setup ? p.NewPin == _servicePin : p.NewPin == _setupPin) ? "SETUP_SERVICE_PIN_MUST_DIFFER" : null;
        if (cerr is not null) return RejectCmd(env, digest, cerr);
        AuthSessionDto ch = default!;
        return CommitMutation(env, digest, () => { if (p.TargetRole == UserRole.Setup) _setupPin = p.NewPin; else _servicePin = p.NewPin; _failedAuth = 0; _cooldownUntilMonoMs = null; _authExpiresMonoMs = AddClamped(now, 600_000L); ch = BuildAuthNoLock(); }, () => [ AuthData(ch) ]);
    }

    private CommandResult ExecSwitchProfileNoLock(CommandEnvelope env, string digest)
    {
        if (_authRole != UserRole.Service) return RejectCmd(env, digest, IpcProtocolV1.AuthRoleForbiddenCode);
        if (!TryCmd<SimplePayload>(env.PayloadJson, out var p)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        string? g = p.TargetProfile is not ("Y" or "Y1Y2") ? "INVALID_MACHINE_PROFILE" : SuppressReadyNoLock() || _bkpState.RestoreStage == "PREPARED" ? "RESTORE_VERIFICATION_PENDING" : _pendingUnknown.Count > 0 ? "PENDING_OPERATION_BLOCKED" : _faulted || _cyclePhase is not ("Idle" or "Completed" or "Stopped") ? IpcProtocolV1.MachineNotStoppedCode : null;
        if (g is not null) return RejectCmd(env, digest, g);
        var nk = p.TargetProfile == "Y" ? MachineProfileKind.SingleY : MachineProfileKind.DualY1Y2;
        if (nk == _profileKind) return RejectCmd(env, digest, "PROFILE_SWITCH_NO_OP");
        MachineProfileDto profDto = default!;
        return CommitMutation(env, digest, () => { _profileKind = nk; _profileRevision++; _msStore.SyncFromProfileSwitch(nk); if (nk == MachineProfileKind.DualY1Y2) _axisMm[1] = _axisMm[0]; _telemetrySeq++; foreach (var k in _parts.Keys.ToArray()) { var pt = _parts[k]; _parts[k] = pt with { Revision = pt.Revision + 1, ValidationRequired = true, Bends = pt.Bends.Select(b => b with { AngleCorrectionDeg = 0, DepthCorrectionMm = 0, Y1IndepCorrMm = null, Y2IndepCorrMm = null, Calculation = null }).ToArray() }; } _currentScene = null; _machineReady = false; profDto = BuildProfileNoLock(); }, () => ["DATA:" + JsonSerializer.Serialize(profDto, ContractJson.DefaultOptions)]);
    }
    private static string AuthData(AuthSessionDto d) => "DATA:" + JsonSerializer.Serialize(d, ContractJson.DefaultOptions);
    private bool IsAnyRestartRequiredNoLock() => _bkpState.RestartRequired || _demoState.RestartRequired;
    private bool SuppressReadyNoLock() => _bkpState.RestartRequired || _bkpState.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED";
    private ConfigBackupPayloadWire BuildActiveConfigNoLock() => new(new(MachineId, ProfileCode(), "SMC606_SIM", "mm", _profileRevision), new("DEMO_CALIBRATION", 1), new(_languageCode, _operatingMode, 0));
    private ConfigBackupPayloadWire GetCommittedConfigNoLock() => (_bkpState.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" ? _bkpState.StoredConfig : null) ?? BuildActiveConfigNoLock();
    private static BackupEntryDto ToBkpDto(BackupCatalogWire r) => new(r.BackupId, r.CreatedUtc, r.MachineId, r.ProfileRevision, r.Sha256Hex, r.ProtectedCopy);
    private BackupStatusWire BuildBackupStatusNoLock(PersistedBackupStateWire? st = null, IEnumerable<BackupCatalogWire>? cats = null) { var s = st ?? _bkpState; return new(s.RestoreStage, s.RestartRequired, s.LastBackupId, s.PreparedForBackupId, s.PreimageBackupId, s.ActiveRestoredBackupId, (cats ?? _bkpCatalog.Values).Where(x => !x.Tombstoned).OrderBy(x => x.BackupId, StringComparer.Ordinal).Select(ToBkpDto).ToArray()); }
    private static bool ValidBkpPayload(ConfigBackupPayloadWire? p) => p?.MachineDefinition is { ProfileCode: "Y" or "Y1Y2", ControllerKind: "SMC606_SIM", Unit: "mm", ProfileRevision: >= 1 } md && !string.IsNullOrWhiteSpace(md.MachineId) && p.Calibration is { DatasetId: "DEMO_CALIBRATION", DatasetRevision: >= 1 } && p.Preferences is { LanguageCode: "VI" or "EN", OperatingMode: "AUTO" or "SEMI" or "MANUAL", DisplayClockOffsetMinutes: >= -840 and <= 840 };
    private static List<string> BuildBkpDiff(ConfigBackupPayloadWire b, ConfigBackupPayloadWire a)
    {
        var l = new List<string>();
        if (b.MachineDefinition.ProfileRevision != a.MachineDefinition.ProfileRevision) l.Add($"MachineDefinition.ProfileRevision:{b.MachineDefinition.ProfileRevision}->{a.MachineDefinition.ProfileRevision}");
        if (b.Calibration.DatasetRevision != a.Calibration.DatasetRevision) l.Add($"Calibration.DatasetRevision:{b.Calibration.DatasetRevision}->{a.Calibration.DatasetRevision}");
        if (b.Preferences.LanguageCode != a.Preferences.LanguageCode) l.Add($"Preferences.LanguageCode:{b.Preferences.LanguageCode}->{a.Preferences.LanguageCode}");
        if (b.Preferences.OperatingMode != a.Preferences.OperatingMode) l.Add($"Preferences.OperatingMode:{b.Preferences.OperatingMode}->{a.Preferences.OperatingMode}");
        if (b.Preferences.DisplayClockOffsetMinutes != a.Preferences.DisplayClockOffsetMinutes) l.Add($"Preferences.DisplayClockOffsetMinutes:{b.Preferences.DisplayClockOffsetMinutes}->{a.Preferences.DisplayClockOffsetMinutes}");
        return l;
    }

    private bool TryWriteBkpNoLock(string id, string name, string comment, string utc, ConfigBackupPayloadWire payload, out ConfigBackupEnvelopeWire env, out string err)
    {
        env = default!; err = string.Empty;
        if (!CheckZoneNoLock(TransferZoneKind.Local, out string dir, out string? zErr)) { err = zErr!; return false; }
        if (ResolveZoneFile(dir, id + ".pbcfg.json", out string dst) is { } pErr) { err = pErr; return false; }
        string payJson = JsonSerializer.Serialize(payload, ContractJson.DefaultOptions), paySha = ShaUtf8(payJson); long payBytes = Encoding.UTF8.GetByteCount(payJson);
        string envSha = ShaUtf8(JsonSerializer.Serialize(new CanonicalBackupDigestWire(id, name, comment, utc, "PB_CONFIG_BACKUP_FIXTURE/1", payBytes, paySha), ContractJson.DefaultOptions));
        env = new(id, name, comment, utc, "PB_CONFIG_BACKUP_FIXTURE/1", payBytes, paySha, envSha, payload);
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(env, ContractJson.DefaultOptions));
        if (bytes.Length > 32_768) { err = "BACKUP_SIZE_LIMIT_EXCEEDED"; return false; }
        string tmp = Path.Combine(dir, $".staging.{Guid.NewGuid():N}.tmp"); File.WriteAllBytes(tmp, bytes); File.Move(tmp, dst, overwrite: true);
        return true;
    }

    private bool TryLoadBkpNoLock(string? idOrFile, out ConfigBackupEnvelopeWire env, out string err)
    {
        env = default!; err = "BACKUP_NOT_FOUND";
        if (string.IsNullOrWhiteSpace(idOrFile)) return false;
        BackupCatalogWire? cat = null; string fileName;
        if (_bkpCatalog.TryGetValue(idOrFile, out var found)) { if (found.Tombstoned) return false; cat = found; fileName = found.FileName; }
        else if (idOrFile.EndsWith(".pbcfg.json", StringComparison.OrdinalIgnoreCase)) fileName = idOrFile;
        else return false;
        if (!CheckZoneNoLock(TransferZoneKind.Local, out string dir, out string? zErr)) { err = zErr!; return false; }
        if (ResolveZoneFile(dir, fileName, out string full) is { } pErr) { err = pErr; return false; }
        var fi = new FileInfo(full); if (!fi.Exists) { err = "TRANSFER_FILE_NOT_FOUND"; return false; }
        if (fi.Length > 32_768) { err = "BACKUP_SIZE_LIMIT_EXCEEDED"; return false; }
        byte[] raw = File.ReadAllBytes(full); ReadOnlySpan<byte> sp = raw.AsSpan(); if (sp.Length >= 3 && sp[0] == 0xEF && sp[1] == 0xBB && sp[2] == 0xBF) sp = sp[3..];
        ConfigBackupEnvelopeWire? parsed; try { _ = StrictUtf8.GetCharCount(sp); parsed = JsonSerializer.Deserialize<ConfigBackupEnvelopeWire>(sp, ContractJson.DefaultOptions); } catch { err = "INVALID_BACKUP_SCHEMA"; return false; }
        if (parsed?.Payload?.MachineDefinition is null || parsed.Payload.Calibration is null || parsed.Payload.Preferences is null) { err = "INVALID_BACKUP_SCHEMA"; return false; }
        if (parsed.SchemaVersion != "PB_CONFIG_BACKUP_FIXTURE/1") { err = "UNSUPPORTED_BACKUP_SCHEMA"; return false; }
        if (parsed.Payload.MachineDefinition.Unit != "mm") { err = "UNSUPPORTED_BACKUP_UNIT"; return false; }
        string cmt; try { cmt = (parsed.Comment ?? string.Empty).Normalize(NormalizationForm.FormC); } catch { err = "INVALID_BACKUP_SCHEMA"; return false; }
        if (!ValidBkpPayload(parsed.Payload) || !IsPortableStem(parsed.BackupId, 64, out _) || string.IsNullOrWhiteSpace(parsed.CreatedUtc) || !IsPortableStem(parsed.Name, 64, out _) || parsed.Comment is null || cmt.Any(char.IsControl) || cmt.EnumerateRunes().Count() > 160 || (cat is not null && cat.BackupId != parsed.BackupId)) { err = "INVALID_BACKUP_SCHEMA"; return false; }
        string payJson = JsonSerializer.Serialize(parsed.Payload, ContractJson.DefaultOptions), paySha = ShaUtf8(payJson);
        string envSha = ShaUtf8(JsonSerializer.Serialize(new CanonicalBackupDigestWire(parsed.BackupId, parsed.Name, parsed.Comment, parsed.CreatedUtc, parsed.SchemaVersion, parsed.SizeBytes, paySha), ContractJson.DefaultOptions));
        if (parsed.SizeBytes != Encoding.UTF8.GetByteCount(payJson) || !string.Equals(paySha, parsed.PayloadSha256Hex, StringComparison.OrdinalIgnoreCase) || !string.Equals(envSha, parsed.Sha256Hex, StringComparison.OrdinalIgnoreCase)) { err = "SHA256_MISMATCH"; return false; }
        if (parsed.Payload.MachineDefinition.MachineId != MachineId) { err = "MACHINE_BINDING_MISMATCH"; return false; }
        if (parsed.Payload.MachineDefinition.ProfileCode != ProfileCode()) { err = "PROFILE_MISMATCH"; return false; }
        if (cat is not null && !string.Equals(cat.Sha256Hex, parsed.Sha256Hex, StringComparison.OrdinalIgnoreCase)) { err = "SHA256_MISMATCH"; return false; }
        env = parsed; err = string.Empty; return true;
    }

    private CommandResult ExecBackupNoLock(CommandEnvelope env, string digest)
    {
        if (env.Action == "BackupList") return CommitReadOnly(env, digest, JsonSerializer.Serialize(BuildBackupStatusNoLock(), ContractJson.DefaultOptions));
        if (!(env.Action == "BackupCreate" ? _authRole is UserRole.Setup or UserRole.Service : _authRole == UserRole.Service)) return RejectCmd(env, digest, IpcProtocolV1.AuthRoleForbiddenCode);
        if (env.Action == "BackupDelete" && IsAnyRestartRequiredNoLock()) return RejectCmd(env, digest, "RESTART_REQUIRED_PENDING");
        if (!IsStoppedNoLock()) return RejectCmd(env, digest, IpcProtocolV1.MachineNotStoppedCode);
        string utc = UtcIso();
        BackupCmdPayload p = new();
        if (env.Action is not ("BackupRollback" or "BackupPostVerify") && !TryCmd(env.PayloadJson, out p)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        if (env.Action == "BackupRollback" && !string.IsNullOrWhiteSpace(env.PayloadJson) && env.PayloadJson.Trim() != "{}" && !TryCmd(env.PayloadJson, out p)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        switch (env.Action)
        {
            case "BackupCreate":
                if (p.Name is null) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
                if (!IsPortableStem(p.Name, 64, out string nm)) return RejectCmd(env, digest, "INVALID_BACKUP_NAME");
                string cmt; try { cmt = (p.Comment ?? string.Empty).Normalize(NormalizationForm.FormC); } catch { return RejectCmd(env, digest, "INVALID_BACKUP_COMMENT"); }
                if (cmt.Any(char.IsControl) || cmt.EnumerateRunes().Count() > 160) return RejectCmd(env, digest, "INVALID_BACKUP_COMMENT");
                if (_bkpState.RestartRequired || _bkpState.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") return RejectCmd(env, digest, "RESTORE_VERIFICATION_PENDING");
                if (_bkpCatalog.Values.Any(c => !c.Tombstoned && string.Equals(c.Name, nm, StringComparison.OrdinalIgnoreCase))) return RejectCmd(env, digest, "DUPLICATE_BACKUP_NAME");
                string lDir = GetZoneDirectory(TransferZoneKind.Local); int seq = _bkpState.NextSeq;
                while (_bkpCatalog.ContainsKey($"BKP-{seq:D4}") || File.Exists(Path.Combine(lDir, $"BKP-{seq:D4}.pbcfg.json"))) seq++;
                string bid = $"BKP-{seq:D4}"; var committed = GetCommittedConfigNoLock();
                if (!TryWriteBkpNoLock(bid, nm, cmt, utc, committed, out var bEnv, out string wErr)) return RejectCmd(env, digest, wErr);
                var rec = new BackupCatalogWire(bid, nm, cmt, bid + ".pbcfg.json", utc, MachineId, ProfileCode(), committed.MachineDefinition.ProfileRevision, bEnv.Sha256Hex, false, false);
                return CommitMutation(env, digest, () => { _bkpCatalog[bid] = rec; _bkpState = _bkpState with { NextSeq = seq + 1, LastBackupId = bid }; }, () => ["DATA:" + JsonSerializer.Serialize(ToBkpDto(rec), ContractJson.DefaultOptions)]);
            case "BackupDryRun":
                if (p.BackupId is null) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
                if (!TryLoadBkpNoLock(p.BackupId, out var dEnv, out string dErr)) return RejectCmd(env, digest, dErr);
                var curCfg = GetCommittedConfigNoLock(); var chg = BuildBkpDiff(curCfg, dEnv.Payload);
                return chg.Count == 0 ? RejectCmd(env, digest, "RESTORE_NO_OP") : CommitReadOnly(env, digest, JsonSerializer.Serialize(new BackupDryRunDiffWire(dEnv.BackupId, dEnv.Sha256Hex, curCfg, dEnv.Payload, chg), ContractJson.DefaultOptions));
            case "BackupSavePreimage":
                if (p.BackupId is null) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
                if (_bkpState.RestartRequired || _bkpState.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") return RejectCmd(env, digest, "RESTORE_VERIFICATION_PENDING");
                if (string.IsNullOrWhiteSpace(p.BackupId) || !_bkpCatalog.TryGetValue(p.BackupId, out var tCat) || tCat.Tombstoned) return RejectCmd(env, digest, "BACKUP_NOT_FOUND");
                if (!TryLoadBkpNoLock(p.BackupId, out var tEnv, out string tErr)) return RejectCmd(env, digest, tErr);
                var preCfg = GetCommittedConfigNoLock();
                if (BuildBkpDiff(preCfg, tEnv.Payload).Count == 0) return RejectCmd(env, digest, "RESTORE_NO_OP");
                string pDir = GetZoneDirectory(TransferZoneKind.Local); int pSeq = _bkpState.NextSeq;
                while (_bkpCatalog.ContainsKey($"BKP-{pSeq:D4}") || File.Exists(Path.Combine(pDir, $"BKP-{pSeq:D4}.pbcfg.json"))) pSeq++;
                string preId = $"BKP-{pSeq:D4}", basePre = "Preimage_" + p.BackupId, preName = _bkpCatalog.Values.Any(c => !c.Tombstoned && string.Equals(c.Name, basePre, StringComparison.OrdinalIgnoreCase)) ? $"{basePre}_{pSeq:D4}" : basePre;
                if (!TryWriteBkpNoLock(preId, preName, "Protected recovery preimage", utc, preCfg, out var preEnv, out string pwErr)) return RejectCmd(env, digest, pwErr);
                var preRec = new BackupCatalogWire(preId, preName, "Protected recovery preimage", preId + ".pbcfg.json", utc, MachineId, ProfileCode(), preCfg.MachineDefinition.ProfileRevision, preEnv.Sha256Hex, true, false);
                return CommitMutation(env, digest, () => { _bkpCatalog[preId] = preRec; _bkpState = _bkpState with { NextSeq = pSeq + 1, RestoreStage = "PREPARED", PreparedForBackupId = p.BackupId, PreparedTargetSha256Hex = tEnv.Sha256Hex, PreimageBackupId = preId, PreimageSha256Hex = preEnv.Sha256Hex }; }, () => ["DATA:" + JsonSerializer.Serialize(ToBkpDto(preRec), ContractJson.DefaultOptions)]);
            case "BackupApplyRestore":
                if (p.BackupId is null || p.MachineIdConfirmation is null) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
                if (_bkpState.RestoreStage != "PREPARED" || _bkpState.PreparedForBackupId != p.BackupId || _bkpState.PreimageBackupId is not { } pid || !_bkpCatalog.TryGetValue(pid, out var pc) || pc.Tombstoned || !pc.ProtectedCopy) return RejectCmd(env, digest, "PREIMAGE_REQUIRED");
                if (p.MachineIdConfirmation != MachineId) return RejectCmd(env, digest, "CONFIRMATION_MISMATCH");
                if (!TryLoadBkpNoLock(p.BackupId, out var aTarget, out string aErr)) return RejectCmd(env, digest, aErr);
                if (!TryLoadBkpNoLock(pid, out var aPre, out string apErr)) return RejectCmd(env, digest, apErr);
                if (!string.Equals(aTarget.Sha256Hex, _bkpState.PreparedTargetSha256Hex, StringComparison.OrdinalIgnoreCase) || !string.Equals(aPre.Sha256Hex, _bkpState.PreimageSha256Hex, StringComparison.OrdinalIgnoreCase)) return RejectCmd(env, digest, "SHA256_MISMATCH");
                var curApplyCfg = GetCommittedConfigNoLock();
                if (BuildBkpDiff(curApplyCfg, aPre.Payload).Count > 0) return RejectCmd(env, digest, "STALE_PREIMAGE_CONTEXT_DRIFT");
                if (BuildBkpDiff(curApplyCfg, aTarget.Payload).Count == 0) return RejectCmd(env, digest, "RESTORE_NO_OP");
                return CommitMutation(env, digest, () => { _bkpState = _bkpState with { RestoreStage = "PENDING_RESTART", RestartRequired = true, ActiveRestoredBackupId = p.BackupId, CommittedAtBootId = CurrentBootId, StoredConfigSha256Hex = aTarget.PayloadSha256Hex, StoredConfig = aTarget.Payload }; foreach (var k in _parts.Keys.ToArray()) _parts[k] = _parts[k] with { Revision = _parts[k].Revision + 1, ValidationRequired = true }; _machineReady = false; }, () => ["DATA:" + JsonSerializer.Serialize(BuildBackupStatusNoLock(), ContractJson.DefaultOptions)]);
            case "BackupRollback":
                if (_bkpState.RestoreStage is not ("PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") || _bkpState.PreimageBackupId is not { } rPid || (!string.IsNullOrWhiteSpace(p.PreimageBackupId) && p.PreimageBackupId != rPid) || !_bkpCatalog.TryGetValue(rPid, out var rPc) || rPc.Tombstoned || !rPc.ProtectedCopy) return RejectCmd(env, digest, "PREIMAGE_REQUIRED");
                if (!TryLoadBkpNoLock(rPid, out var rPre, out string rErr)) return RejectCmd(env, digest, rErr);
                if (!string.Equals(rPre.Sha256Hex, _bkpState.PreimageSha256Hex, StringComparison.OrdinalIgnoreCase)) return RejectCmd(env, digest, "SHA256_MISMATCH");
                return CommitMutation(env, digest, () => { _bkpState = _bkpState with { RestoreStage = "PENDING_RESTART", RestartRequired = true, ActiveRestoredBackupId = rPid, CommittedAtBootId = CurrentBootId, StoredConfigSha256Hex = rPre.PayloadSha256Hex, StoredConfig = rPre.Payload }; foreach (var k in _parts.Keys.ToArray()) _parts[k] = _parts[k] with { Revision = _parts[k].Revision + 1, ValidationRequired = true }; _machineReady = false; }, () => ["DATA:" + JsonSerializer.Serialize(BuildBackupStatusNoLock(), ContractJson.DefaultOptions)]);
            case "BackupPostVerify":
                if (_bkpState.RestoreStage == "PENDING_RESTART" || _bkpState.CommittedAtBootId == CurrentBootId) return RejectCmd(env, digest, "RESTART_REQUIRED_BEFORE_VERIFY");
                if (_bkpState.RestoreStage != "VERIFY_REQUIRED" || _bkpState.StoredConfig is not { } vSc) return RejectCmd(env, digest, "VERIFY_NOT_PENDING");
                if (vSc.MachineDefinition.MachineId != MachineId || vSc.MachineDefinition.ProfileCode != ProfileCode() || !string.Equals(ShaUtf8(JsonSerializer.Serialize(vSc, ContractJson.DefaultOptions)), _bkpState.StoredConfigSha256Hex, StringComparison.OrdinalIgnoreCase) || BuildBkpDiff(BuildActiveConfigNoLock(), vSc).Count > 0) return RejectCmd(env, digest, "POST_VERIFY_DRIFT");
                return CommitMutation(env, digest, () => { _bkpState = _bkpState with { RestoreStage = "VERIFIED_SIM", RestartRequired = false }; _machineReady = false; }, () => ["DATA:" + JsonSerializer.Serialize(BuildBackupStatusNoLock(), ContractJson.DefaultOptions)]);
            default:
                if (p.BackupId is null || p.NameConfirmation is null) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
                if (string.IsNullOrWhiteSpace(p.BackupId) || !_bkpCatalog.TryGetValue(p.BackupId, out var dCat) || dCat.Tombstoned) return RejectCmd(env, digest, "BACKUP_NOT_FOUND");
                if (dCat.ProtectedCopy || _bkpState.PreimageBackupId == p.BackupId || _bkpState.ActiveRestoredBackupId == p.BackupId || (_bkpState.RestoreStage == "PREPARED" && _bkpState.PreparedForBackupId == p.BackupId)) return RejectCmd(env, digest, "PROTECTED_BACKUP_CANNOT_DELETE");
                if (p.NameConfirmation != dCat.Name) return RejectCmd(env, digest, "CONFIRMATION_MISMATCH");
                return CommitMutation(env, digest, () => { _bkpCatalog[p.BackupId] = dCat with { Tombstoned = true }; if (_bkpState.LastBackupId == p.BackupId) _bkpState = _bkpState with { LastBackupId = _bkpCatalog.Values.Where(x => !x.Tombstoned && !x.ProtectedCopy).OrderBy(x => x.BackupId, StringComparer.Ordinal).LastOrDefault()?.BackupId }; }, () => ["DATA:" + JsonSerializer.Serialize(BuildBackupStatusNoLock(), ContractJson.DefaultOptions)]);
        }
    }

    private CommandResult ExecSavePart(CommandEnvelope env, string digest)
    {
        if (!TryCmd<PartProgramDto>(env.PayloadJson, out var dto)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        if (string.IsNullOrWhiteSpace(dto.PartId) || string.IsNullOrWhiteSpace(dto.Name) || dto.Bends is not { Count: > 0 } || dto.Bends.Any(b => b is null)) return RejectCmd(env, digest, "INVALID_PART_PAYLOAD");
        if (!_materials.TryGetValue(dto.MaterialId, out var mat) || !_punches.TryGetValue(dto.PunchId, out var pu) || !_dies.TryGetValue(dto.DieId, out var di)) return RejectCmd(env, digest, "LIBRARY_REFERENCE_NOT_FOUND");
        return CommitMutation(env, digest, () => { _parts.TryGetValue(dto.PartId, out var prev); bool same = prev is not null && prev.MaterialId == dto.MaterialId && prev.ThicknessMm == dto.ThicknessMm && prev.PunchId == dto.PunchId && prev.DieId == dto.DieId && prev.Bends.Count == dto.Bends.Count; var bends = dto.Bends.Select((b, i) => same && prev!.Bends[i].TargetAngleDeg == b.TargetAngleDeg && prev.Bends[i].BendLengthMm == b.BendLengthMm ? b with { BendIndex = i + 1 } : b with { BendIndex = i + 1, AngleCorrectionDeg = 0, DepthCorrectionMm = 0, Y1IndepCorrMm = null, Y2IndepCorrMm = null }).ToArray(); var saved = RecalcPart(dto with { Revision = (prev?.Revision ?? 0) + 1, Bends = bends }); var sc = BuildScene(saved); _parts[saved.PartId] = saved; _pinnedPartRevisions[saved.PartId] = new(mat.Revision, pu.Revision, di.Revision); _activePartId = saved.PartId; _dirtyOwners.Remove("PART"); _currentScene = sc; _machineReady = !saved.ValidationRequired && !_faulted && !SuppressReadyNoLock() && !_demoState.RestartRequired && !_msStore.RehomeNeeded; });
    }

    private CommandResult ExecApplyCorrection(CommandEnvelope env, string digest, bool dual)
    {
        if (!TryCmd<CorrPayload>(env.PayloadJson, out var p)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        if (string.IsNullOrWhiteSpace(p.PartId) || string.IsNullOrWhiteSpace(p.ObservationId) || !_parts.TryGetValue(p.PartId, out var part) || p.BendIndex < 1 || p.BendIndex > part.Bends.Count) return RejectCmd(env, digest, "PART_OR_BEND_NOT_FOUND");
        if (_consumedObservations.Contains(p.ObservationId)) return RejectCmd(env, digest, "DUPLICATE_OBSERVATION_ID");
        var step = part.Bends[p.BendIndex - 1];
        if (!double.IsFinite(p.ObservedAppliedDepthMm) || step.Calculation is not { Status: CalculationStatus.CalculatedSim, PenetrationDepthMm: double curPen } || !(Math.Abs(p.ObservedAppliedDepthMm - curPen) <= 1e-6)) return RejectCmd(env, digest, "STALE_OBSERVED_APPLIED_DEPTH");
        double mAng = dual ? p.MeasuredAngleLeftDeg : p.MeasuredAngleDeg;
        if (!double.IsFinite(mAng) || mAng <= 0.0 || mAng >= 180.0) return RejectCmd(env, digest, "MEASURED_ANGLE_OUT_OF_DOMAIN");
        if (!dual && p.MeasuredLocation != "CENTER") return RejectCmd(env, digest, "SINGLE_SIDE_TILT_FORBIDDEN");
        if (dual && (ProfileKind != MachineProfileKind.DualY1Y2 || p.MeasuredAngleRightDeg is not double mr0 || !double.IsFinite(mr0) || mr0 <= 0.0 || mr0 >= 180.0)) return RejectCmd(env, digest, "INDEPENDENT_Y1Y2_CORRECTION_FORBIDDEN");
        return CommitMutation(env, digest, () =>
        {
            double nom = Math.Round((180.0 - step.TargetAngleDeg) * 0.05, 4), delta = Math.Round((mAng - step.TargetAngleDeg) * 0.05, 4);
            double? y1 = step.Y1IndepCorrMm, y2 = step.Y2IndepCorrMm; double nextCorr = dual ? step.DepthCorrectionMm : Math.Round(step.DepthCorrectionMm + delta, 4);
            if (dual) { y1 = Math.Round((y1 ?? 0) + delta, 4); y2 = Math.Round((y2 ?? 0) + (p.MeasuredAngleRightDeg!.Value - step.TargetAngleDeg) * 0.05, 4); }
            var bs = part.Bends.ToArray(); bs[p.BendIndex - 1] = step with { AngleCorrectionDeg = Math.Round(step.TargetAngleDeg - mAng, 3), DepthCorrectionMm = nextCorr, Y1IndepCorrMm = y1, Y2IndepCorrMm = y2 };
            var updated = RecalcPart(part with { Revision = part.Revision + 1, Bends = bs });
            if (updated.Bends[p.BendIndex - 1].Calculation is not { Status: CalculationStatus.CalculatedSim, PenetrationDepthMm: double newPen } nc) throw new ArgumentException("CORRECTION_CALCULATION_OUT_OF_DOMAIN");
            _parts[part.PartId] = updated; _consumedObservations.Add(p.ObservationId!);
            var mat = _materials[part.MaterialId]; var pu = _punches[part.PunchId]; var di = _dies[part.DieId];
            _flywheel.Add(new(FlywheelExportRecordDto.RequiredExportSchema, p.ObservationId!, UtcIso(), MachineId, ProfileCode(), "SIM_DEMO", 1, mat.MaterialId, mat.Name, "LOT-MOCK", mat.NominalUtsMpa, part.ThicknessMm, step.BendLengthMm, pu.PunchId, pu.RadiusMm, pu.AngleDeg, di.DieId, di.VOpeningMm, di.RadiusMm, di.AngleDeg, step.SpeedMmPerSec, step.DwellMs, step.TargetAngleDeg, "MOCK_LINEAR_V1", "MOCK_DEMO", mat.Revision, nom, nextCorr, newPen, nc.ForceAdvisory?.ForceN, mAng, dual ? "LEFT_Y1" : "CENTER", delta, Math.Round(mAng - step.TargetAngleDeg, 3), "APPLIED"));
            RefreshSceneAndReady();
        });
    }

    private CommandResult ExecTransport(CommandEnvelope env, string digest)
    {
        if (!TryCmd<SimplePayload>(env.PayloadJson, out var p) || string.IsNullOrWhiteSpace(p.Operation)) return ErrSnap(env, digest, "INVALID_PAYLOAD_JSON");
        using var doc = TryObj(p.ParametersJson ?? "{}"); if (doc is null) return RejectCmd(env, digest, "SMC606_INVALID_PARAMETERS");
        var root = doc.RootElement; string prev = _cyclePhase;
        string? err = p.Operation switch
        {
            "Heartbeat" => SetPhase(_cyclePhase switch { "Preparing" => "Positioning", "Positioning" => BeamY("Bending", 95.5), "Bending" => "Returning", "Returning" => BeamY("Completed", 100.0), "StopRequested" => "Stopped", _ => _cyclePhase }),
            "SetPedal" => SetPedalOp(root),
            "StartCycle" => SuppressReadyNoLock() ? "RESTORE_VERIFICATION_PENDING" : _demoState.RestartRequired ? "RESTART_REQUIRED_PENDING" : _faulted ? "SMC606_FAULT_ACTIVE" : _msStore.RehomeNeeded ? "SMC606_AXES_NOT_HOMED" : !_pedalPressed ? "SMC606_PEDAL_NOT_ENGAGED" : _cyclePhase is not ("Idle" or "Completed" or "Stopped") ? "SMC606_CYCLE_BUSY" : SetPhase("Preparing"),
            "HomeAllAxes" => SuppressReadyNoLock() ? "RESTORE_VERIFICATION_PENDING" : _demoState.RestartRequired ? "RESTART_REQUIRED_PENDING" : _faulted ? "SMC606_FAULT_ACTIVE" : _cyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning" or "StopRequested" ? "SMC606_NOT_STOPPED" : HomeAllAxesOp(),
            "JogAxis" => SuppressReadyNoLock() ? "RESTORE_VERIFICATION_PENDING" : _demoState.RestartRequired ? "RESTART_REQUIRED_PENDING" : JogAxisOp(root),
            "RequestStop" => SetPhase(_cyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning" ? "StopRequested" : (_faulted ? "Faulted" : "Stopped")),
            "ResetFaults" => _cyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning" or "StopRequested" ? "SMC606_NOT_STOPPED" : ClearFaults(),
            _ => "INVALID_TRANSPORT_OPERATION"
        };
        return err is not null ? RejectCmd(env, digest, err) : CommitMutation(env, digest, () => { _telemetrySeq++; if (prev != "Completed" && _cyclePhase == "Completed") { if (!TryCheckedAdd(_lifeBends, 1L, out long nb) || !TryCheckedAdd(_sessionBends, 1L, out long ns) || !TryCheckedAdd(_lifePowerMs, 250L, out long npw) || !TryCheckedAdd(_lifeRunMs, 250L, out long nrn)) _incompletePowerLoss = true; else { _lifeBends = nb; _sessionBends = ns; _lifePowerMs = npw; _lifeRunMs = nrn; } } RefreshSceneAndReady(); });
    }

    private string? SetPhase(string ph) { _cyclePhase = ph; return null; }
    private string? ClearFaults() { _faulted = false; _cyclePhase = BeamY("Idle", 100.0); return null; }
    private string? HomeAllAxesOp() { _msStore.MarkHomed(); _cyclePhase = BeamY("Idle", 100.0); return null; }
    private string BeamY(string ph, double y) { _axisMm[0] = y; if (ProfileKind == MachineProfileKind.DualY1Y2) _axisMm[1] = y; return ph; }

    private string? SetPedalOp(JsonElement root)
    {
        if (root.TryGetProperty("pedal", out var ped) && ped.ValueKind == JsonValueKind.String)
            switch (ped.GetString()) { case "DownBend": _pedalPressed = true; return null; case "Released" or "ReadyMid": _pedalPressed = false; return null; case "EmergencyStop": _faulted = true; _pedalPressed = false; _cyclePhase = "Faulted"; _messages.Add(new($"MSG-{++_msgSeq:D4}", "PB12_ESTOP", "ALARM", "PB12", "Dừng khẩn cấp", "Emergency stop latched", true, false, UtcIso())); return null; default: return "SMC606_INVALID_PARAMETERS"; }
        if (root.TryGetProperty("pressed", out var pr) && pr.ValueKind is JsonValueKind.True or JsonValueKind.False) { _pedalPressed = pr.GetBoolean(); return null; }
        return "SMC606_INVALID_PARAMETERS";
    }

    private string? JogAxisOp(JsonElement root)
    {
        if (_faulted) return "SMC606_FAULT_ACTIVE";
        if (_cyclePhase is not ("Idle" or "Completed" or "Stopped")) return "SMC606_NOT_STOPPED";
        if (!root.TryGetProperty("axis", out var ax) || ax.ValueKind != JsonValueKind.String || !root.TryGetProperty("targetMm", out var tg) || tg.ValueKind != JsonValueKind.Number || !tg.TryGetDouble(out double mm) || !double.IsFinite(mm)) return "SMC606_INVALID_PARAMETERS";
        string? axis = ax.GetString(); if (axis is "Y1" or "Y2") return "SMC606_INDEPENDENT_Y_JOG_FORBIDDEN";
        switch (axis) { case "Y": BeamY("Idle", mm); break; case "X": _axisMm[2] = mm; break; case "R": _axisMm[3] = mm; break; case "Z1": _axisMm[4] = mm; break; case "Z2": _axisMm[5] = mm; break; default: return "SMC606_INVALID_PARAMETERS"; }
        _cyclePhase = "Idle"; return null;
    }

    private PartProgramDto RecalcPart(PartProgramDto p, MaterialDto? matOv = null, PunchDto? puOv = null, DieDto? diOv = null) { var mat = matOv is not null && matOv.MaterialId == p.MaterialId ? matOv : _materials[p.MaterialId]; var pu = puOv is not null && puOv.PunchId == p.PunchId ? puOv : _punches[p.PunchId]; var di = diOv is not null && diOv.DieId == p.DieId ? diOv : _dies[p.DieId]; var bends = p.Bends.Select((b, i) => b with { BendIndex = i + 1, Calculation = CalcBend(b, p, mat, pu, di) }).ToArray(); return p with { ValidationRequired = !pu.GeometryUsable || !di.GeometryUsable || bends.Any(b => b.Calculation?.Status != CalculationStatus.CalculatedSim), Bends = bends }; }
    private Dictionary<string, PartProgramDto> PreviewRecalcParts(MaterialDto? matOverride = null, PunchDto? punchOverride = null, DieDto? dieOverride = null) => _parts.ToDictionary(kv => kv.Key, kv => RecalcPart(kv.Value, matOverride, punchOverride, dieOverride), StringComparer.Ordinal);
    private void ApplyParts(Dictionary<string, PartProgramDto> np) { RenderSceneDto? sc = _activePartId is not null && np.TryGetValue(_activePartId, out var ap) && !ap.ValidationRequired ? BuildScene(ap) : null; foreach (var kv in np) _parts[kv.Key] = kv.Value; _currentScene = sc; _machineReady = _activePartId is not null && _parts.TryGetValue(_activePartId, out var cur) && !cur.ValidationRequired && !_faulted && !SuppressReadyNoLock() && !_demoState.RestartRequired && !_msStore.RehomeNeeded; }
    private RenderSceneDto BuildScene(PartProgramDto ap) { var sq = new[] { new Point2DDto(0, 0), new Point2DDto(24, 0), new Point2DDto(24, 12), new Point2DDto(0, 12) }; return new(++_sceneRevision, SceneRoles.Select(r => new Polygon2DDto(r, sq)).ToArray(), SceneRoles.Select(r => new ExtrudedMesh3DDto(r, 0, Math.Max(50.0, ap.Bends[0].BendLengthMm), sq)).ToArray(), RenderSceneDto.RequiredCollisionBadge, []); }
    private void RefreshSceneAndReady() { if (_activePartId is not null && _parts.TryGetValue(_activePartId, out var ap)) { _currentScene = ap.ValidationRequired ? null : BuildScene(ap); _machineReady = !ap.ValidationRequired && !_faulted && !SuppressReadyNoLock() && !_demoState.RestartRequired && !_msStore.RehomeNeeded; } else { _machineReady = false; _currentScene = null; } }

    private BendCalculationDto CalcBend(BendStepDto s, PartProgramDto p, MaterialDto mat, PunchDto pu, DieDto di)
    {
        if (!pu.GeometryUsable || !di.GeometryUsable) return new(CalculationStatus.NeedsData, null, null, null, null, null, null, ["UNUSABLE_TOOL_GEOMETRY"]);
        if (s.TargetAngleDeg < 30.0 || s.TargetAngleDeg > 179.0 || s.BendLengthMm <= 0 || p.ThicknessMm <= 0 || di.VOpeningMm <= 0) return new(CalculationStatus.OutOfDomain, null, null, null, null, null, null, ["OUT_OF_DOMAIN"]);
        double pen = Math.Round((180.0 - s.TargetAngleDeg) * 0.05 + s.DepthCorrectionMm, 4);
        double y1 = Math.Round(100.0 - (pen + (s.Y1IndepCorrMm ?? 0)), 4), fN = Math.Round(1.33 * mat.NominalUtsMpa * s.BendLengthMm * p.ThicknessMm * p.ThicknessMm / di.VOpeningMm, 2);
        double? y2 = ProfileKind == MachineProfileKind.DualY1Y2 ? Math.Round(100.0 - (pen + (s.Y2IndepCorrMm ?? 0)), 4) : null;
        double fTon = Math.Round((fN / 1000.0) / 9.80665, 4), loadTm = Math.Round(fTon / (s.BendLengthMm / 1000.0), 4);
        double? lim = pu.MaxLoadTonPerMeter.HasValue && di.MaxLoadTonPerMeter.HasValue ? Math.Min(pu.MaxLoadTonPerMeter.Value, di.MaxLoadTonPerMeter.Value) : (pu.MaxLoadTonPerMeter ?? di.MaxLoadTonPerMeter);
        var warns = new List<string>(); double vt = di.VOpeningMm / p.ThicknessMm; if (vt < 6.0 || vt > 12.0) warns.Add("FORCE_DOMAIN_WARNING"); if (!lim.HasValue) warns.Add("TOOL_LIMIT_UNKNOWN");
        return new(CalculationStatus.CalculatedSim, s.TargetAngleDeg, pen, y1, y2, null, new("UTS_TENSILE_NOMINAL", fN, Math.Round(fN / s.BendLengthMm, 4), fTon, loadTm, ProfileKind == MachineProfileKind.SingleY ? 6.0 : 12.0, lim, ForceAdvisoryDto.RequiredBadge, warns), ["MOCK_DEMO_CALIBRATION"]);
    }

    private CommandResult CommitMutation(CommandEnvelope env, string digest, Action mutate, Func<IReadOnlyList<string>>? diag = null) { mutate(); _snapshotRevision++; SaveStateNoLock(); return BoundedPut(_completed, _completedQ, env.Token, new(new(env.Token, OperationOutcome.Committed, env.ExpectedRevision, _snapshotRevision, digest), _snapshotRevision, SnapshotJsonNoLock(), diag?.Invoke() ?? [])); }
    private CommandResult FailCredNoLock(CommandEnvelope env, string digest, long now) { if (++_failedAuth >= 5) { _cooldownStartMonoMs = now; _cooldownUntilMonoMs = AddClamped(now, 30_000L); } return RejectCmd(env, digest, "AUTH_INVALID_CREDENTIALS"); }
    private void CheckAuthTimerNoLock(long now) { if (_authRole != UserRole.Operator && _authExpiresMonoMs is long exp && now >= exp) { _authRole = UserRole.Operator; _authExpiresMonoMs = null; _svcKeyPresent = false; _authSessionId = $"auth-{++_authSeq:D4}"; } }
    private AuthSessionDto BuildAuthNoLock() => new(_authSessionId, _authRole, _firstBootPinReq, _authExpiresMonoMs, _svcKeyPresent);
    private MachineProfileDto BuildProfileNoLock() => _profileKind == MachineProfileKind.SingleY ? new(MachineId, MachineProfileKind.SingleY, _profileRevision, 6.0, 1000.0, ["Y1", "X", "R", "Z1", "Z2"], 100.0, 0.0, -1, null, null, null) : new(MachineId, MachineProfileKind.DualY1Y2, _profileRevision, 12.0, 1250.0, AxisIds, 100.0, 0.0, -1, 100.0, 0.0, -1);
    private static bool IsValidPin(string? pin) => pin is { Length: >= 4 and <= 8 } && pin.All(c => c is >= '0' and <= '9');
    private static bool IsValidSvcKey(string? k) => k is { Length: >= 8 and <= 64 } && k.All(c => c is >= '!' and <= '~');
    private static long AddClamped(long a, long d) => a > long.MaxValue - d ? long.MaxValue : a + d;

    private void LoadOrInitializePersistedStateNoLock()
    {
        if (_persistenceFilePath is null) return;
        if (File.Exists(_persistenceFilePath) && File.ReadAllText(_persistenceFilePath, Encoding.UTF8) is { Length: > 0 } raw && TryParse<PersistedMockState>(raw) is { } st)
        {
            _languageCode = st.LanguageCode ?? "VI"; _operatingMode = st.OperatingMode ?? "AUTO"; _activePartId = st.ActivePartId;
            if (st.ProfileKind is MachineProfileKind pk) { _profileKind = pk; _msStore.SyncFromProfileSwitch(pk); }
            if (st.ProfileRevision > 0) _profileRevision = st.ProfileRevision;
            if (st.FirstBootPinRequired is bool fb) { _firstBootPinReq = fb; _setupPin = st.SetupPin; _servicePin = st.ServicePin; _serviceKey = st.ServiceKey; }
            if (st.Stats is not null) { _lifeBends = st.Stats.LifetimeBends; _periodBaseBends = Math.Max(0L, st.Stats.LifetimeBends - st.Stats.PeriodBends); _sessionBends = 0; _lifePowerMs = st.Stats.LifetimePowerMs; _lifeRunMs = st.Stats.PeriodRunningMs; _periodBaseRunMs = 0; _lifeAlarmMs = st.Stats.PeriodAlarmMs; _periodBaseAlarmMs = 0; _incompletePowerLoss = st.Stats.IncompletePowerLossFlag; }
            if (st.DiagLogs is { Count: > 0 } dl) { _diagLogs.Clear(); _diagLogs.AddRange(dl); _diagSeq = dl.Max(x => x.SequenceId); _diagDroppedCount = st.DiagDroppedCount; }
            foreach (var m in st.Materials ?? []) _materials[m.MaterialId] = m;
            foreach (var p in st.Punches ?? []) _punches[p.PunchId] = p;
            foreach (var d in st.Dies ?? []) _dies[d.DieId] = d;
            foreach (var pt in st.Parts ?? []) _parts[pt.PartId] = pt;
            _pinnedPartRevisions.Clear(); foreach (var kv in st.PartPins ?? []) _pinnedPartRevisions[kv.Key] = kv.Value;
            _consumedObservations.Clear(); foreach (var o in st.ConsumedObservations ?? []) _consumedObservations.Add(o);
            _flywheel.Clear(); _flywheel.AddRange(st.FlywheelRecords ?? []);
            _messages.Clear(); _messages.AddRange(st.Messages ?? []); _msgSeq = _messages.Count;
            _bkpCatalog.Clear(); foreach (var b in st.BackupCatalog ?? []) _bkpCatalog[b.BackupId] = b;
            if (st.BackupState is not null) _bkpState = st.BackupState;
            if (st.DemoState is not null) _demoState = st.DemoState;
            _quitTicket = null; _quitPhase = "OPEN";
            if (_bkpState.RestoreStage == "PENDING_RESTART" && _bkpState.StoredConfig is { } sc && _bkpState.CommittedAtBootId != CurrentBootId && ValidBkpPayload(sc) && sc.MachineDefinition.MachineId == MachineId && sc.MachineDefinition.ProfileCode == ProfileCode())
            {
                _languageCode = sc.Preferences.LanguageCode; _operatingMode = sc.Preferences.OperatingMode;
                foreach (var partKey in _parts.Keys.ToArray()) _parts[partKey] = _parts[partKey] with { ValidationRequired = true };
                _bkpState = _bkpState with { RestoreStage = "VERIFY_REQUIRED", RestartRequired = false };
            }
            _activePartId ??= _parts.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault();
            RefreshSceneAndReady();
            _snapshotRevision = Math.Max(1L, st.SnapshotRevision) + 1L;
        }
        SaveStateNoLock();
    }

    private void SaveStateNoLock()
    {
        if (_persistenceFilePath is null) return;
        if (Path.GetDirectoryName(_persistenceFilePath) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
        var st = new PersistedMockState(_snapshotRevision, _languageCode, _operatingMode, _activePartId, _parts.Values.OrderBy(x => x.PartId, StringComparer.Ordinal).ToArray(), _punches.Values.OrderBy(x => x.PunchId, StringComparer.Ordinal).ToArray(), _dies.Values.OrderBy(x => x.DieId, StringComparer.Ordinal).ToArray(), _materials.Values.OrderBy(x => x.MaterialId, StringComparer.Ordinal).ToArray(), BuildStatsNoLock(), _consumedObservations.OrderBy(x => x, StringComparer.Ordinal).ToArray(), _flywheel.ToArray(), _messages.ToArray(), _profileKind, _profileRevision, _firstBootPinReq, _setupPin, _servicePin, _serviceKey, new(_pinnedPartRevisions, StringComparer.Ordinal), _bkpCatalog.Values.OrderBy(x => x.BackupId, StringComparer.Ordinal).ToArray(), _bkpState, _diagLogs.ToArray(), _diagDroppedCount, _demoState);
        string json = JsonSerializer.Serialize(st, ContractJson.DefaultOptions), tmp = $"{_persistenceFilePath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, json, Encoding.UTF8);
        File.Move(tmp, _persistenceFilePath, overwrite: true);
    }
    private CommandResult RejectCmd(CommandEnvelope env, string digest, string code) => new(BoundedPut(_reconciled, _reconciledQ, env.Token, new(env.Token, OperationOutcome.NotCommitted, env.ExpectedRevision, null, digest)), _snapshotRevision, SnapshotJsonNoLock(), [code]);
    private CommandResult ErrNoSnap(string tok, long rev, string code) => new(new(tok, OperationOutcome.Error, rev, null, string.Empty), _snapshotRevision, null, [code]);
    private CommandResult ErrSnap(CommandEnvelope env, string digest, string code) => new(new(env.Token, OperationOutcome.Error, env.ExpectedRevision, null, digest), _snapshotRevision, SnapshotJsonNoLock(), [code]);
    private static T BoundedPut<T>(Dictionary<string, T> map, Queue<string> q, string k, T v) { if (!map.ContainsKey(k)) { while (map.Count >= MaxLedger && q.Count > 0) map.Remove(q.Dequeue()); q.Enqueue(k); } return map[k] = v; }

    private string SnapshotJsonNoLock()
    {
        long now = _monoClockMs(); CheckAuthTimerNoLock(now); bool stopped = _cyclePhase is "Idle" or "Completed" or "Stopped" or "Faulted";
        var axes = AxisIds.Select((a, i) => i == 1 && _profileKind == MachineProfileKind.SingleY ? new AxisFeedbackDto("Y2", null, null, "UNMAPPED") : new AxisFeedbackDto(a, _axisMm[i], _axisMm[i], "VALID_SIM")).ToArray();
        return JsonSerializer.Serialize(new FullStateSnapshotDto(MachineId, _snapshotRevision, _currentBootId, BuildProfileNoLock(), BuildAuthNoLock(), _languageCode, _operatingMode, _machineReady, _activePartId, _parts.Values.OrderBy(x => x.PartId, StringComparer.Ordinal).ToArray(), _punches.Values.OrderBy(x => x.PunchId, StringComparer.Ordinal).ToArray(), _dies.Values.OrderBy(x => x.DieId, StringComparer.Ordinal).ToArray(), _materials.Values.OrderBy(x => x.MaterialId, StringComparer.Ordinal).ToArray(), _messages.ToArray(), _currentScene, new(_bootCounter, _telemetrySeq, now, now, "VALID_SIM", _cyclePhase, stopped, axes), BuildStatsNoLock(), new("NO_SCHEMA", _demoState.Runtime.DemoLabel, _demoState.Runtime.DemoTimeoutMs, _demoState.Runtime.DemoModeEnum, IsAnyRestartRequiredNoLock(), _quitPhase, _dirtyOwners.ToArray(), _msStore.GetSummary())), ContractJson.DefaultOptions);
    }

    private bool HasValidLeaseNoLock(string? leaseId, long now) { if (_activeLease is not null && !IsLeaseValid(_activeLease, now)) _activeLease = null; return _activeLease is not null && !string.IsNullOrWhiteSpace(leaseId) && _activeLease.LeaseId == leaseId; }
    private static bool IsLeaseValid(LeaseRecord l, long now) => now >= l.LastMonoMs && (ulong)(now - l.LastMonoMs) <= IpcProtocolV1.HeartbeatTimeoutMs;
    private string ProfileCode() => ProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
    private static string UtcIso() => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
    private static string ComputeDigest(CommandEnvelope e) => $"sha256:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{e.Action}\n{e.ExpectedRevision}\n{e.PayloadJson}")))}";
    private static IpcFrameEnvelope MakeFrame<T>(IpcFrameKind kind, long seq, T payload) => new(kind, seq, JsonSerializer.Serialize(payload, ContractJson.DefaultOptions));
    private static T? TryParse<T>(string? json) where T : class { if (string.IsNullOrWhiteSpace(json)) return null; try { return JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions); } catch { return null; } }
    private static bool TryCmd<T>(string? json, out T value) where T : class { value = null!; if (string.IsNullOrWhiteSpace(json)) return false; try { value = JsonSerializer.Deserialize<T>(json, CmdJson)!; return value is not null; } catch { return false; } }
    private static JsonDocument? TryObj(string json) { try { var d = JsonDocument.Parse(json); if (d.RootElement.ValueKind == JsonValueKind.Object) return d; d.Dispose(); } catch { } return null; }
    private async Task AcceptPipesAsync(NamedPipeServerStream? first, CancellationToken ct) { var p = first; try { while (!ct.IsCancellationRequested) { while (p is null && !ct.IsCancellationRequested) { try { p = CreateWindowsPipe(PipeName); } catch when (!ct.IsCancellationRequested) { await Task.Delay(25, ct).ConfigureAwait(false); } } if (p is null || ct.IsCancellationRequested) break; try { await p.WaitForConnectionAsync(ct).ConfigureAwait(false); } catch when (ct.IsCancellationRequested) { break; } catch { await p.DisposeAsync().ConfigureAwait(false); p = null; continue; } var c = p; p = null; TrackSession(RunStreamAsync(c, ct)); } } finally { if (p is not null) await p.DisposeAsync().ConfigureAwait(false); } }
    private async Task AcceptUnixAsync(Socket sock, CancellationToken ct) { while (!ct.IsCancellationRequested) { try { TrackSession(RunStreamAsync(new NetworkStream(await sock.AcceptAsync(ct).ConfigureAwait(false), true), ct)); } catch when (ct.IsCancellationRequested) { break; } catch { } } }
    private async Task RunStreamAsync(Stream s, CancellationToken ct) { await using (s.ConfigureAwait(false)) await HandleStreamSessionAsync(s, ct).ConfigureAwait(false); }
    private void TrackSession(Task t) { long id = Interlocked.Increment(ref _sessionSeq); _sessions[id] = t; _ = t.ContinueWith(_ => _sessions.TryRemove(id, out Task? _), TaskScheduler.Default); }
    private static NamedPipeServerStream CreateWindowsPipe(string name) => OperatingSystem.IsWindows() ? new(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly) : throw new PlatformNotSupportedException();

    public static async Task WriteFrameAsync(Stream stream, IpcFrameEnvelope frame, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream); ArgumentNullException.ThrowIfNull(frame);
        if (frame.Kind == IpcFrameKind.Unknown || !Enum.IsDefined(frame.Kind)) throw new InvalidDataException("Invalid IPC frame kind.");
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(frame, ContractJson.DefaultOptions);
        if (payload.Length <= 0 || payload.Length > IpcProtocolV1.MaxFrameBytes) throw new InvalidDataException("IPC frame size out of bounds.");
        byte[] buf = ArrayPool<byte>.Shared.Rent(4 + payload.Length);
        try { BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0, 4), payload.Length); payload.CopyTo(buf.AsSpan(4)); await stream.WriteAsync(buf.AsMemory(0, 4 + payload.Length), ct).ConfigureAwait(false); await stream.FlushAsync(ct).ConfigureAwait(false); } finally { ArrayPool<byte>.Shared.Return(buf); }
    }

    public static async Task<IpcFrameEnvelope?> ReadFrameAsync(Stream stream, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream); byte[] hdr = ArrayPool<byte>.Shared.Rent(4); int len;
        try { for (int r = 0; r < 4;) { int n = await stream.ReadAsync(hdr.AsMemory(r, 4 - r), ct).ConfigureAwait(false); if (n == 0) return r == 0 ? null : throw new InvalidDataException("Truncated IPC header."); r += n; } len = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0, 4)); } finally { ArrayPool<byte>.Shared.Return(hdr); }
        if (len <= 0 || len > IpcProtocolV1.MaxFrameBytes) throw new InvalidDataException($"Invalid IPC frame length: {len}.");
        byte[] body = ArrayPool<byte>.Shared.Rent(len);
        try { for (int r = 0; r < len;) { int n = await stream.ReadAsync(body.AsMemory(r, len - r), ct).ConfigureAwait(false); if (n == 0) throw new InvalidDataException("Truncated IPC body."); r += n; } try { _ = StrictUtf8.GetCharCount(body, 0, len); var env = JsonSerializer.Deserialize<IpcFrameEnvelope>(body.AsSpan(0, len), ContractJson.DefaultOptions); return env is not null && env.Kind != IpcFrameKind.Unknown && Enum.IsDefined(env.Kind) ? env : throw new InvalidDataException("Unknown IPC frame kind."); } catch (Exception ex) when (ex is DecoderFallbackException or JsonException or ArgumentException or NotSupportedException) { throw new InvalidDataException("Malformed IPC frame.", ex); } } finally { ArrayPool<byte>.Shared.Return(body); }
    }
}
