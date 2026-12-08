using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Core;

public sealed class LocalIpcServer : IAsyncDisposable, IDisposable
{
    private readonly CoreApplicationService _app;
    private readonly string _pipeName, _unixSocketPath;
    private readonly int _frameTimeoutMs;
    private readonly SemaphoreSlim _sessionSlots;
    private readonly ConcurrentDictionary<long, Task> _sessions = new();
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;
    private Socket? _unixListenSocket;
    private long _sessionSeq;
    private int _disposed;

    public LocalIpcServer(
        CoreApplicationService app,
        string? pipeName = null,
        string? unixSocketPath = null,
        int frameTimeoutMs = 15_000,
        int maxConcurrentSessions = 8)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (frameTimeoutMs <= 0) throw new ArgumentOutOfRangeException(nameof(frameTimeoutMs));
        if (maxConcurrentSessions <= 0) throw new ArgumentOutOfRangeException(nameof(maxConcurrentSessions));
        _app = app;
        _pipeName = string.IsNullOrWhiteSpace(pipeName) ? IpcProtocolV1.DefaultNamedPipeName : pipeName;
        _unixSocketPath = string.IsNullOrWhiteSpace(unixSocketPath)
            ? IpcProtocolV1.DefaultUnixSocketPath : unixSocketPath;
        _frameTimeoutMs = frameTimeoutMs;
        _sessionSlots = new SemaphoreSlim(maxConcurrentSessions, maxConcurrentSessions);
    }

    public void Start(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_cts is not null) throw new InvalidOperationException("LocalIpcServer is already started.");
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        NamedPipeServerStream? pipe = null;
        Socket? sock = null;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                pipe = CreateWindowsPipe(_pipeName);
                _cts = cts;
                _acceptTask = AcceptPipesLoopAsync(pipe, cts.Token);
            }
            else if (OperatingSystem.IsLinux())
            {
                if (Path.GetDirectoryName(_unixSocketPath) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
                sock = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                sock.Bind(new UnixDomainSocketEndPoint(_unixSocketPath));
                File.SetUnixFileMode(
                    _unixSocketPath,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite |
                    UnixFileMode.GroupRead | UnixFileMode.GroupWrite);
                sock.Listen(16);
                _unixListenSocket = sock;
                _cts = cts;
                _acceptTask = AcceptUnixLoopAsync(sock, cts.Token);
            }
            else
                throw new PlatformNotSupportedException(
                    "LocalIpcServer requires Windows NamedPipe or Linux UnixDomainSocket.");
        }
        catch
        {
            sock?.Dispose(); pipe?.Dispose(); _unixListenSocket = null;
            cts.Dispose(); _cts = null;
            throw;
        }
    }

    public async Task HandleStreamSessionAsync(Stream stream, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            while (!ct.IsCancellationRequested)
            {
                IpcFrameEnvelope? incoming;
                using (var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    readCts.CancelAfter(_frameTimeoutMs);
                    incoming = await IpcFrameCodec.ReadFrameAsync(stream, readCts.Token).ConfigureAwait(false);
                }
                if (incoming is null) break;
                var outgoing = await DispatchFrameAsync(incoming, ct).ConfigureAwait(false);
                if (outgoing is null) break;
                using var writeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                writeCts.CancelAfter(_frameTimeoutMs);
                await IpcFrameCodec.WriteFrameAsync(stream, outgoing, writeCts.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException
            or OperationCanceledException or ObjectDisposedException) { }
    }

    public async Task StopAsync()
    {
        if (_cts is { } cts) await cts.CancelAsync().ConfigureAwait(false);
        try { _unixListenSocket?.Dispose(); } catch { }
        if (_acceptTask is { } at) { try { await at.ConfigureAwait(false); } catch { } }
        var running = _sessions.Values.ToArray();
        if (running.Length > 0) { try { await Task.WhenAll(running).ConfigureAwait(false); } catch { } }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            await StopAsync().ConfigureAwait(false);
            _cts?.Dispose();
            _sessionSlots.Dispose();
        }
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    private async Task<IpcFrameEnvelope?> DispatchFrameAsync(IpcFrameEnvelope frame, CancellationToken ct)
    {
        switch (frame.Kind)
        {
            case IpcFrameKind.HandshakeRequest:
                return MakeFrame(IpcFrameKind.HandshakeResponse, frame.Sequence,
                    await _app.HandleHandshakeAsync(TryParse<HandshakeRequest>(frame.PayloadJson), ct).ConfigureAwait(false));
            case IpcFrameKind.CommandEnvelope:
                return MakeFrame(IpcFrameKind.CommandResult, frame.Sequence,
                    await _app.ExecuteCommandAsync(TryParse<CommandEnvelope>(frame.PayloadJson), ct).ConfigureAwait(false));
            case IpcFrameKind.InspectRequest:
                return MakeFrame(IpcFrameKind.InspectResponse, frame.Sequence,
                    await _app.HandleInspectAsync(TryParse<InspectOperationRequest>(frame.PayloadJson), ct).ConfigureAwait(false));
            case IpcFrameKind.HeartbeatPing:
                var (pong, err) = _app.HandleHeartbeat(TryParse<HeartbeatPing>(frame.PayloadJson));
                return pong is not null
                    ? MakeFrame(IpcFrameKind.HeartbeatPong, frame.Sequence, pong)
                    : MakeFrame(IpcFrameKind.ServerEvent, frame.Sequence, new IpcServerEventDto(
                        frame.Sequence, err ?? IpcProtocolV1.InvalidLeaseCode, _app.CurrentSnapshotRevision, 0, null, null));
            default: return null;
        }
    }

    private async Task AcceptPipesLoopAsync(NamedPipeServerStream? initialPipe, CancellationToken ct)
    {
        NamedPipeServerStream? pipe = initialPipe, standby = null;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                while (pipe is null && !ct.IsCancellationRequested)
                {
                    try { pipe = CreateWindowsPipe(_pipeName); }
                    catch when (!ct.IsCancellationRequested) { await Task.Delay(25, ct).ConfigureAwait(false); }
                }
                if (pipe is null || ct.IsCancellationRequested) break;
                if (standby is null) { try { standby = CreateWindowsPipe(_pipeName); } catch { } }
                try { await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false); }
                catch when (ct.IsCancellationRequested) { break; }
                catch { await pipe.DisposeAsync().ConfigureAwait(false); pipe = null; continue; }
                var connected = pipe; pipe = standby; standby = null;
                TrackSession(RunGuardedSessionAsync(connected, ct));
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (pipe is not null) await pipe.DisposeAsync().ConfigureAwait(false);
            if (standby is not null) await standby.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task AcceptUnixLoopAsync(Socket listenSock, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            Socket client;
            try { client = await listenSock.AcceptAsync(ct).ConfigureAwait(false); }
            catch when (ct.IsCancellationRequested) { break; }
            catch { if (ct.IsCancellationRequested) break; continue; }
            TrackSession(RunGuardedSessionAsync(new NetworkStream(client, ownsSocket: true), ct));
        }
    }

    private async Task RunGuardedSessionAsync(Stream stream, CancellationToken ct)
    {
        await using (stream.ConfigureAwait(false))
        {
            bool slot = false;
            try
            {
                await _sessionSlots.WaitAsync(ct).ConfigureAwait(false);
                slot = true;
                await HandleStreamSessionAsync(stream, ct).ConfigureAwait(false);
            }
            catch { }
            finally { if (slot) _sessionSlots.Release(); }
        }
    }

    private void TrackSession(Task task)
    {
        long id = Interlocked.Increment(ref _sessionSeq);
        _sessions[id] = task;
        _ = task.ContinueWith(_ => _sessions.TryRemove(id, out Task? _), TaskScheduler.Default);
    }

    private static NamedPipeServerStream CreateWindowsPipe(string name)
        => OperatingSystem.IsWindows()
            ? new(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly)
            : throw new PlatformNotSupportedException();

    private static IpcFrameEnvelope MakeFrame<T>(IpcFrameKind kind, long seq, T payload)
        => new(kind, seq, JsonSerializer.Serialize(payload, ContractJson.DefaultOptions));

    private static T? TryParse<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions); }
        catch { return null; }
    }
}
