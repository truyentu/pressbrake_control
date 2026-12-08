using System.Buffers;
using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Ipc;

public sealed class LocalIpcClient : IAsyncDisposable, IDisposable
{
    private const int MaxReconciled = 512;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly SemaphoreSlim _ioGate = new(1, 1);
    private readonly object _stateSync = new();
    private readonly string _pipeName, _unixSocketPath;
    private readonly string _tokenNonce = Guid.NewGuid().ToString("N")[..8];
    private readonly Func<CancellationToken, Task<Stream>>? _customConnector;
    private readonly int _requestTimeoutMs;
    private readonly Func<long> _monoClockMs;
    private readonly HashSet<string> _pendingUnknown = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OperationReceipt> _reconciled = new(StringComparer.Ordinal);
    private readonly Queue<string> _reconciledOrder = new();
    private Stream? _stream;
    private CancellationTokenSource? _hbCts;
    private Task? _hbTask;
    private string? _leaseId, _currentBootId, _lastSeenBootId, _machineId, _profileCode, _bannerCode = IpcProtocolV1.CoreDisconnectedCode;
    private FullStateSnapshotDto? _latestSnapshot;
    private long _snapshotRevision, _lastPongMonoMs, _frameSeq, _cmdSeq;
    private long? _lastSeenRevision;
    private bool _isCoreDisconnected = true;
    private int _disposed;

    public LocalIpcClient(string clientInstanceId, string? pipeName = null, string? unixSocketPath = null, Func<CancellationToken, Task<Stream>>? customConnector = null, int requestTimeoutMs = 5_000, Func<long>? monoClockMs = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientInstanceId);
        if (requestTimeoutMs <= 0) throw new ArgumentOutOfRangeException(nameof(requestTimeoutMs));
        ClientInstanceId = clientInstanceId; _customConnector = customConnector; _requestTimeoutMs = requestTimeoutMs;
        _pipeName = string.IsNullOrWhiteSpace(pipeName) ? IpcProtocolV1.DefaultNamedPipeName : pipeName;
        _unixSocketPath = string.IsNullOrWhiteSpace(unixSocketPath) ? IpcProtocolV1.DefaultUnixSocketPath : unixSocketPath;
        _monoClockMs = monoClockMs ?? (() => Environment.TickCount64);
    }

    public string ClientInstanceId { get; }
    public bool IsConnected { get { lock (_stateSync) return !_isCoreDisconnected && _stream is not null && !string.IsNullOrWhiteSpace(_leaseId); } }
    public bool IsCoreDisconnected { get { lock (_stateSync) return _isCoreDisconnected; } }
    public string? BannerCode { get { lock (_stateSync) return _bannerCode; } }
    public string? LeaseId { get { lock (_stateSync) return _leaseId; } }
    public string? CurrentBootId { get { lock (_stateSync) return _currentBootId; } }
    public long CurrentSnapshotRevision { get { lock (_stateSync) return _snapshotRevision; } }
    public string? MachineId { get { lock (_stateSync) return _machineId; } }
    public string? ProfileCode { get { lock (_stateSync) return _profileCode; } }
    public FullStateSnapshotDto? LatestSnapshot { get { lock (_stateSync) return _latestSnapshot; } }
    public long LastPongMonoMs { get { lock (_stateSync) return _lastPongMonoMs; } }
    public IReadOnlyCollection<string> PendingUnknownTokens { get { lock (_stateSync) return _pendingUnknown.ToArray(); } }
    public IReadOnlyDictionary<string, OperationReceipt> ReconciledOperations { get { lock (_stateSync) return new ReadOnlyDictionary<string, OperationReceipt>(new Dictionary<string, OperationReceipt>(_reconciled, StringComparer.Ordinal)); } }
    public event Action? StateChanged;

    public async Task<HandshakeResponse> ConnectAndHandshakeAsync(CancellationToken ct = default)
    {
        ThrowIfDisposed(); bool gateAcquired = false, streamAdopted = false, notify = false; Stream? stream = null;
        try
        {
            using (var hsCts = CreateTimeoutCts(ct))
            {
                await _ioGate.WaitAsync(hsCts.Token).ConfigureAwait(false); gateAcquired = true;
                SetDisconnectedNoGate(IpcProtocolV1.CoreDisconnectedCode, out _);
                stream = await OpenStreamAsync(hsCts.Token).ConfigureAwait(false);
                string? seenBoot; long? seenRev; lock (_stateSync) { seenBoot = _lastSeenBootId; seenRev = _lastSeenRevision; }
                var reply = await ExchangeAsync(stream, IpcFrameKind.HandshakeRequest, new HandshakeRequest(ProtocolVersion.Current, ClientInstanceId, seenBoot, seenRev), hsCts.Token).ConfigureAwait(false);
                if (reply.Kind != IpcFrameKind.HandshakeResponse) throw new InvalidDataException($"Unexpected handshake frame: {reply.Kind}.");
                var hs = DeserializeRequired<HandshakeResponse>(reply.PayloadJson);
                if (!hs.Accepted) { lock (_stateSync) { _isCoreDisconnected = true; _leaseId = null; _bannerCode = hs.RejectionCode ?? IpcProtocolV1.CoreDisconnectedCode; notify = true; } return hs; }
                if (!ProtocolVersion.CheckCompatibility(hs.ServerVersion, ProtocolVersion.Current).IsCompatible) throw new InvalidDataException(ProtocolVersion.MismatchRejectionCode);
                if (string.IsNullOrWhiteSpace(hs.LeaseId) || string.IsNullOrWhiteSpace(hs.CurrentBootId) || string.IsNullOrWhiteSpace(hs.FullStateSnapshotJson)) throw new InvalidDataException("Accepted handshake missing required fields.");
                var snap = DeserializeRequired<FullStateSnapshotDto>(hs.FullStateSnapshotJson); HashSet<string> toReconcile;
                lock (_stateSync) { _stream = stream; streamAdopted = true; _leaseId = hs.LeaseId; _currentBootId = hs.CurrentBootId; _lastSeenBootId = hs.CurrentBootId; _snapshotRevision = hs.CurrentSnapshotRevision; _lastSeenRevision = hs.CurrentSnapshotRevision; ApplySnapshotNoLock(snap); _lastPongMonoMs = _monoClockMs(); _isCoreDisconnected = false; _bannerCode = null; foreach (var p in hs.PendingOperations) if (!string.IsNullOrWhiteSpace(p.Token) && p.Outcome is OperationOutcome.Unknown or OperationOutcome.Requested) _pendingUnknown.Add(p.Token); toReconcile = new HashSet<string>(_pendingUnknown, StringComparer.Ordinal); foreach (var p in hs.PendingOperations) if (!string.IsNullOrWhiteSpace(p.Token)) toReconcile.Add(p.Token); notify = true; }
                foreach (string tok in toReconcile) { using var iCts = CreateTimeoutCts(ct); _ = await InspectOnStreamAsync(stream, hs.LeaseId, hs.CurrentBootId, tok, iCts.Token).ConfigureAwait(false); }
                return hs;
            }
        }
        catch (Exception ex) { SetDisconnectedNoGate(IpcProtocolV1.CoreDisconnectedCode, out _); notify = true; throw ex is OperationCanceledException && !ct.IsCancellationRequested ? new TimeoutException("Handshake timed out.", ex) : ex; }
        finally { if (!streamAdopted && stream is not null) { try { await stream.DisposeAsync().ConfigureAwait(false); } catch { } } if (gateAcquired) _ioGate.Release(); if (notify) StateChanged?.Invoke(); }
    }

    public async Task<CommandResult> SendCommandAsync(string action, string payloadJson, string? explicitToken = null, CancellationToken ct = default)
    {
        ThrowIfDisposed(); ArgumentException.ThrowIfNullOrWhiteSpace(action);
        string token = string.IsNullOrWhiteSpace(explicitToken) ? $"cmd-{ClientInstanceId}-{_tokenNonce}-{Interlocked.Increment(ref _cmdSeq):D6}" : explicitToken;
        using var tCts = CreateTimeoutCts(ct); bool gateAcquired = false, sentOnWire = false, notify = false; long expectedRev = 0;
        try
        {
            await _ioGate.WaitAsync(tCts.Token).ConfigureAwait(false); gateAcquired = true;
            Stream stream; string lease, boot, machine, profile;
            lock (_stateSync)
            {
                expectedRev = _snapshotRevision;
                if (_isCoreDisconnected || _stream is null || string.IsNullOrWhiteSpace(_leaseId) || string.IsNullOrWhiteSpace(_currentBootId) || string.IsNullOrWhiteSpace(_machineId) || string.IsNullOrWhiteSpace(_profileCode)) return new(new(token, OperationOutcome.Error, expectedRev, null, string.Empty), expectedRev, null, [IpcProtocolV1.CoreDisconnectedCode]);
                if (IsHeartbeatExpired(_monoClockMs(), _lastPongMonoMs)) { DisposeStreamNoLock(); _isCoreDisconnected = true; _leaseId = null; _bannerCode = IpcProtocolV1.CoreDisconnectedCode; notify = true; return new(new(token, OperationOutcome.Error, expectedRev, null, string.Empty), expectedRev, null, [IpcProtocolV1.CoreDisconnectedCode]); }
                if (_pendingUnknown.Count > 0) return new(new(token, OperationOutcome.Error, expectedRev, null, string.Empty), expectedRev, null, ["OPERATION_OUTCOME_UNKNOWN_RECONCILE_REQUIRED"]);
                stream = _stream; lease = _leaseId; boot = _currentBootId; machine = _machineId; profile = _profileCode;
            }
            sentOnWire = true;
            var reply = await ExchangeAsync(stream, IpcFrameKind.CommandEnvelope, new CommandEnvelope(token, ProtocolVersion.Current, new(machine, profile, lease, boot), expectedRev, lease, action, payloadJson ?? "{}"), tCts.Token).ConfigureAwait(false);
            if (reply.Kind != IpcFrameKind.CommandResult) throw new InvalidDataException($"Unexpected command reply kind: {reply.Kind}.");
            var res = DeserializeRequired<CommandResult>(reply.PayloadJson);
            lock (_stateSync)
            {
                _snapshotRevision = res.CurrentSnapshotRevision; _lastSeenRevision = res.CurrentSnapshotRevision;
                if (!string.IsNullOrWhiteSpace(res.SnapshotJson)) ApplySnapshotNoLock(DeserializeRequired<FullStateSnapshotDto>(res.SnapshotJson));
                if (res.Receipt.Outcome == OperationOutcome.Unknown) _pendingUnknown.Add(res.Receipt.Token);
                if (res.ValidationErrors.Contains(IpcProtocolV1.InvalidLeaseCode, StringComparer.Ordinal)) { DisposeStreamNoLock(); _isCoreDisconnected = true; _leaseId = null; _bannerCode = IpcProtocolV1.CoreDisconnectedCode; }
                else if (!_isCoreDisconnected && _stream is not null && _latestSnapshot?.ParametersQuit?.QuitLifecyclePhase is not ("CLOSED_SIM" or "RELEASED_WAIT_GATES")
                    && !res.ValidationErrors.Any(static e => e is "SESSION_BINDING_MISMATCH" or "INVALID_COMMAND_ENVELOPE" || string.Equals(e, ProtocolVersion.MismatchRejectionCode, StringComparison.Ordinal)))
                    _lastPongMonoMs = Math.Max(_lastPongMonoMs, _monoClockMs());
                notify = true;
            }
            return res;
        }
        catch (Exception ex) when (sentOnWire || ex is IOException or InvalidDataException or TimeoutException or SocketException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            long curRev; lock (_stateSync) { if (sentOnWire) _pendingUnknown.Add(token); curRev = _snapshotRevision; }
            SetDisconnectedNoGate(IpcProtocolV1.CoreDisconnectedCode, out _); notify = true;
            return new(new(token, sentOnWire ? OperationOutcome.Unknown : OperationOutcome.Error, expectedRev, null, string.Empty), curRev, null, [IpcProtocolV1.CoreDisconnectedCode]);
        }
        finally { if (gateAcquired) _ioGate.Release(); if (notify) StateChanged?.Invoke(); }
    }

    public Task<bool> SendHeartbeatTickAsync(long clientMonoMs, CancellationToken ct = default) => SendHeartbeatCoreAsync(clientMonoMs, ct, ct);

    private async Task<bool> SendHeartbeatCoreAsync(long? explicitClientMonoMs, CancellationToken gateCt, CancellationToken wireCt)
    {
        ThrowIfDisposed(); using var gateCts = CancellationTokenSource.CreateLinkedTokenSource(gateCt); gateCts.CancelAfter(Math.Max(_requestTimeoutMs, IpcProtocolV1.HeartbeatTimeoutMs));
        bool gateAcquired = false, ioStarted = false, notify = false;
        try
        {
            await _ioGate.WaitAsync(gateCts.Token).ConfigureAwait(false); gateAcquired = true;
            gateCt.ThrowIfCancellationRequested();
            Stream stream; string lease; string? boot; long lastPong;
            lock (_stateSync) { if (_isCoreDisconnected || _stream is null || string.IsNullOrWhiteSpace(_leaseId)) return false; stream = _stream; lease = _leaseId; boot = _currentBootId; lastPong = _lastPongMonoMs; }
            long nowAfterGate = _monoClockMs();
            if (IsHeartbeatExpired(nowAfterGate, lastPong) || (explicitClientMonoMs is { } exp && IsHeartbeatExpired(exp, lastPong))) { SetDisconnectedNoGate(IpcProtocolV1.CoreDisconnectedCode, out notify); return false; }
            using var wireCts = CancellationTokenSource.CreateLinkedTokenSource(wireCt); wireCts.CancelAfter(Math.Min(_requestTimeoutMs, IpcProtocolV1.HeartbeatTimeoutMs));
            ioStarted = true;
            var reply = await ExchangeAsync(stream, IpcFrameKind.HeartbeatPing, new HeartbeatPing(lease, explicitClientMonoMs ?? nowAfterGate), wireCts.Token).ConfigureAwait(false);
            if (reply.Kind == IpcFrameKind.HeartbeatPong && DeserializeRequired<HeartbeatPong>(reply.PayloadJson) is var pong && pong.LeaseId == lease && pong.CurrentBootId == boot) { lock (_stateSync) _lastPongMonoMs = Math.Max(_lastPongMonoMs, _monoClockMs()); return true; }
            SetDisconnectedNoGate(IpcProtocolV1.CoreDisconnectedCode, out notify); return false;
        }
        catch (Exception ex) { if (!ioStarted && ex is OperationCanceledException && gateCt.IsCancellationRequested) throw; SetDisconnectedNoGate(IpcProtocolV1.CoreDisconnectedCode, out notify); return false; }
        finally { if (gateAcquired) _ioGate.Release(); if (notify) StateChanged?.Invoke(); }
    }

    public async Task<InspectOperationResponse> InspectOperationAsync(string token, CancellationToken ct = default)
    {
        ThrowIfDisposed(); ArgumentException.ThrowIfNullOrWhiteSpace(token);
        using var tCts = CreateTimeoutCts(ct); bool gateAcquired = false, ioStarted = false, notify = false;
        try
        {
            await _ioGate.WaitAsync(tCts.Token).ConfigureAwait(false); gateAcquired = true;
            Stream stream; string lease, boot;
            lock (_stateSync) { if (_isCoreDisconnected || _stream is null || string.IsNullOrWhiteSpace(_leaseId) || string.IsNullOrWhiteSpace(_currentBootId)) throw new InvalidOperationException(IpcProtocolV1.CoreDisconnectedCode); if (IsHeartbeatExpired(_monoClockMs(), _lastPongMonoMs)) { DisposeStreamNoLock(); _isCoreDisconnected = true; _leaseId = null; _bannerCode = IpcProtocolV1.CoreDisconnectedCode; notify = true; throw new InvalidOperationException(IpcProtocolV1.CoreDisconnectedCode); } stream = _stream; lease = _leaseId; boot = _currentBootId; }
            ioStarted = true;
            var res = await InspectOnStreamAsync(stream, lease, boot, token, tCts.Token).ConfigureAwait(false); notify = true; return res;
        }
        catch (Exception ex) when (ioStarted || ex is IOException or InvalidDataException || (ex is OperationCanceledException && !ct.IsCancellationRequested)) { SetDisconnectedNoGate(IpcProtocolV1.CoreDisconnectedCode, out _); notify = true; throw ex is OperationCanceledException && !ct.IsCancellationRequested ? new TimeoutException("Inspect timed out.", ex) : ex; }
        finally { if (gateAcquired) _ioGate.Release(); if (notify) StateChanged?.Invoke(); }
    }

    public void StartHeartbeatLoop(int intervalMs = IpcProtocolV1.HeartbeatIntervalMs) { ThrowIfDisposed(); if (intervalMs <= 0) throw new ArgumentOutOfRangeException(nameof(intervalMs)); lock (_stateSync) { if (_hbCts is not null) return; var cts = _hbCts = new CancellationTokenSource(); _hbTask = Task.Run(async () => { using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(intervalMs)); try { while (await timer.WaitForNextTickAsync(cts.Token).ConfigureAwait(false)) _ = await SendHeartbeatCoreAsync(null, cts.Token, CancellationToken.None).ConfigureAwait(false); } catch (OperationCanceledException) when (cts.IsCancellationRequested) { } }); } }
    public async Task StopHeartbeatLoopAsync() { CancellationTokenSource? cts; Task? task; lock (_stateSync) { cts = _hbCts; task = _hbTask; _hbCts = null; _hbTask = null; } if (cts is not null) { await cts.CancelAsync().ConfigureAwait(false); if (task is not null) { try { await task.ConfigureAwait(false); } catch { } } cts.Dispose(); } }
    public void MarkDisconnected(string code = IpcProtocolV1.CoreDisconnectedCode) { SetDisconnectedNoGate(string.IsNullOrWhiteSpace(code) ? IpcProtocolV1.CoreDisconnectedCode : code, out bool notify); if (notify) StateChanged?.Invoke(); }
    public async ValueTask DisposeAsync() { if (Interlocked.Exchange(ref _disposed, 1) == 0) { await StopHeartbeatLoopAsync().ConfigureAwait(false); await _ioGate.WaitAsync().ConfigureAwait(false); try { lock (_stateSync) DisposeStreamNoLock(); } finally { _ioGate.Release(); _ioGate.Dispose(); } } }
    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    private async Task<InspectOperationResponse> InspectOnStreamAsync(Stream stream, string leaseId, string bootId, string token, CancellationToken ct)
    {
        var reply = await ExchangeAsync(stream, IpcFrameKind.InspectRequest, new InspectOperationRequest(leaseId, token), ct).ConfigureAwait(false);
        if (reply.Kind != IpcFrameKind.InspectResponse) throw new InvalidDataException($"Unexpected inspect reply: {reply.Kind}.");
        var res = DeserializeRequired<InspectOperationResponse>(reply.PayloadJson);
        OperationReceipt resolved;
        if (res.Receipt is not null) { lock (_stateSync) { if (!_isCoreDisconnected && _stream is not null) _lastPongMonoMs = Math.Max(_lastPongMonoMs, _monoClockMs()); } resolved = res.Receipt; }
        else
        {
            var hb = await ExchangeAsync(stream, IpcFrameKind.HeartbeatPing, new HeartbeatPing(leaseId, _monoClockMs()), ct).ConfigureAwait(false);
            if (hb.Kind != IpcFrameKind.HeartbeatPong) throw new InvalidDataException(IpcProtocolV1.InvalidLeaseCode);
            var pong = DeserializeRequired<HeartbeatPong>(hb.PayloadJson);
            if (pong.LeaseId != leaseId || pong.CurrentBootId != bootId) throw new InvalidDataException(IpcProtocolV1.InvalidLeaseCode);
            lock (_stateSync) _lastPongMonoMs = Math.Max(_lastPongMonoMs, _monoClockMs());
            resolved = new OperationReceipt(token, OperationOutcome.NotCommitted, Math.Max(_snapshotRevision, res.CurrentSnapshotRevision), null, string.Empty);
        }
        lock (_stateSync) { _snapshotRevision = Math.Max(_snapshotRevision, res.CurrentSnapshotRevision); _lastSeenRevision = _snapshotRevision; if (resolved.Outcome is not (OperationOutcome.Unknown or OperationOutcome.Requested)) { _pendingUnknown.Remove(token); if (!_reconciled.ContainsKey(token)) { while (_reconciled.Count >= MaxReconciled && _reconciledOrder.Count > 0) _reconciled.Remove(_reconciledOrder.Dequeue()); _reconciledOrder.Enqueue(token); } _reconciled[token] = resolved; } }
        return res;
    }

    private async Task<Stream> OpenStreamAsync(CancellationToken ct)
    {
        if (_customConnector is not null) return await _customConnector(ct).ConfigureAwait(false);
        if (OperatingSystem.IsWindows()) { var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous); try { await pipe.ConnectAsync(ct).ConfigureAwait(false); return pipe; } catch { await pipe.DisposeAsync().ConfigureAwait(false); throw; } }
        if (OperatingSystem.IsLinux()) { var sock = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified); try { await sock.ConnectAsync(new UnixDomainSocketEndPoint(_unixSocketPath), ct).ConfigureAwait(false); return new NetworkStream(sock, true); } catch { sock.Dispose(); throw; } }
        throw new PlatformNotSupportedException("LocalIpcClient requires Windows, Linux, or customConnector.");
    }

    private async Task<IpcFrameEnvelope> ExchangeAsync<T>(Stream stream, IpcFrameKind kind, T payload, CancellationToken ct)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new IpcFrameEnvelope(kind, Interlocked.Increment(ref _frameSeq), JsonSerializer.Serialize(payload, ContractJson.DefaultOptions)), ContractJson.DefaultOptions);
        if (bytes.Length <= 0 || bytes.Length > IpcProtocolV1.MaxFrameBytes) throw new InvalidDataException("Outgoing IPC frame size out of bounds.");
        byte[] wBuf = ArrayPool<byte>.Shared.Rent(4 + bytes.Length);
        try { BinaryPrimitives.WriteInt32LittleEndian(wBuf.AsSpan(0, 4), bytes.Length); bytes.CopyTo(wBuf.AsSpan(4)); await stream.WriteAsync(wBuf.AsMemory(0, 4 + bytes.Length), ct).ConfigureAwait(false); await stream.FlushAsync(ct).ConfigureAwait(false); } finally { ArrayPool<byte>.Shared.Return(wBuf); }
        byte[] hdr = ArrayPool<byte>.Shared.Rent(4); int len;
        try { await ReadExactAsync(stream, hdr.AsMemory(0, 4), ct).ConfigureAwait(false); len = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0, 4)); } finally { ArrayPool<byte>.Shared.Return(hdr); }
        if (len <= 0 || len > IpcProtocolV1.MaxFrameBytes) throw new InvalidDataException($"Invalid incoming IPC frame length: {len}.");
        byte[] rBuf = ArrayPool<byte>.Shared.Rent(len);
        try { await ReadExactAsync(stream, rBuf.AsMemory(0, len), ct).ConfigureAwait(false); try { _ = StrictUtf8.GetCharCount(rBuf, 0, len); var env = JsonSerializer.Deserialize<IpcFrameEnvelope>(rBuf.AsSpan(0, len), ContractJson.DefaultOptions); return env is not null && env.Kind != IpcFrameKind.Unknown && Enum.IsDefined(env.Kind) ? env : throw new InvalidDataException("Unknown incoming IPC frame kind."); } catch (Exception ex) when (ex is DecoderFallbackException or JsonException or ArgumentException or NotSupportedException) { throw new InvalidDataException("Malformed incoming IPC frame.", ex); } } finally { ArrayPool<byte>.Shared.Return(rBuf); }
    }

    private static bool IsHeartbeatExpired(long now, long lastPong) => now < lastPong || (ulong)(now - lastPong) > IpcProtocolV1.HeartbeatTimeoutMs;
    private static async Task ReadExactAsync(Stream s, Memory<byte> dst, CancellationToken ct) { for (int r = 0; r < dst.Length;) { int n = await s.ReadAsync(dst[r..], ct).ConfigureAwait(false); if (n == 0) throw new EndOfStreamException("IPC stream closed."); r += n; } }
    private void ApplySnapshotNoLock(FullStateSnapshotDto snap) { _latestSnapshot = snap; _machineId = snap.MachineId; _profileCode = snap.Profile.Kind == MachineProfileKind.SingleY ? "Y" : "Y1Y2"; }
    private void SetDisconnectedNoGate(string code, out bool notify) { lock (_stateSync) { notify = !_isCoreDisconnected || _bannerCode != code || _stream is not null; DisposeStreamNoLock(); _isCoreDisconnected = true; _leaseId = null; _bannerCode = code; } }
    private void DisposeStreamNoLock() { var s = _stream; _stream = null; try { s?.Dispose(); } catch { } }
    private CancellationTokenSource CreateTimeoutCts(CancellationToken ct) { var c = CancellationTokenSource.CreateLinkedTokenSource(ct); c.CancelAfter(_requestTimeoutMs); return c; }
    private static T DeserializeRequired<T>(string json) => JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions) ?? throw new InvalidDataException($"Null payload for {typeof(T).Name}.");
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
}
