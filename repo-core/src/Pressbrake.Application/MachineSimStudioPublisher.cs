using System.Diagnostics;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Application;

/// <summary>
/// Non-blocking 60 Hz telemetry publisher and program sync client targeting
/// MachineSim Studio over WebSocket (/ws/telemetry) and REST HTTP.
/// Pure .NET 10 BCL (zero Process.Start, zero third-party packages).
/// </summary>
public sealed class MachineSimStudioPublisher : IAsyncDisposable
{
    private readonly Channel<TelemetryFrame> _channel;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly Func<ClientWebSocket> _wsFactory;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _pumpTask;
    private long _enqueuedFrames;
    private long _publishedFrames;
    private long _reconnectAttempts;
    private long _syncedVariants;
    private int _connected;
    private int _disposed;

    public MachineSimStudioPublisher(
        SimStudioPublisherOptions options,
        HttpMessageHandler? httpHandler = null,
        Func<ClientWebSocket>? wsFactory = null,
        bool autoStart = true)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
        Options.EnsureEndpointAuthorized();
        _wsFactory = wsFactory ?? (() => new ClientWebSocket());
        _ownsHttpClient = httpHandler is null;
        _httpClient = httpHandler is null
            ? new HttpClient { Timeout = TimeSpan.FromMilliseconds(Options.HttpTimeoutMs) }
            : new HttpClient(httpHandler, disposeHandler: false)
            {
                Timeout = TimeSpan.FromMilliseconds(Options.HttpTimeoutMs),
            };
        _channel = Channel.CreateBounded<TelemetryFrame>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false,
        });
        _pumpTask = (autoStart && Options.Enabled)
            ? Task.Run(() => RunPumpAsync(_cts.Token))
            : Task.CompletedTask;
    }

    public SimStudioPublisherOptions Options { get; }
    public long EnqueuedFrames => Interlocked.Read(ref _enqueuedFrames);
    public long PublishedFrames => Interlocked.Read(ref _publishedFrames);
    public long ReconnectAttempts => Interlocked.Read(ref _reconnectAttempts);
    public long SyncedVariants => Interlocked.Read(ref _syncedVariants);
    public bool IsConnected => Volatile.Read(ref _connected) != 0;

    /// <summary>
    /// Enqueues the latest telemetry frame without blocking the control or IPC path.
    /// Older unconsumed frames are dropped deterministically via DropOldest.
    /// </summary>
    public bool TryEnqueueTelemetry(TelemetryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (!Options.Enabled || Volatile.Read(ref _disposed) != 0) return false;
        if (!_channel.Writer.TryWrite(frame)) return false;
        Interlocked.Increment(ref _enqueuedFrames);
        return true;
    }

    public static byte[] SerializeTelemetryUtf8(TelemetryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return JsonSerializer.SerializeToUtf8Bytes(frame, SimStudioPublisherOptions.CamelCaseJsonOptions);
    }

    public async Task<bool> CheckHealthAsync(CancellationToken ct = default)
    {
        if (!Options.Enabled || Volatile.Read(ref _disposed) != 0) return false;
        Options.EnsureEndpointAuthorized();
        try
        {
            using var resp = await _httpClient
                .GetAsync(Options.BuildEndpointUri("/api/pressbrake/health"), ct)
                .ConfigureAwait(false);
            if (resp.IsSuccessStatusCode) return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            if (ct.IsCancellationRequested) return false;
        }
        try
        {
            using var fallback = await _httpClient
                .GetAsync(Options.BuildEndpointUri("/api/machines"), ct)
                .ConfigureAwait(false);
            return fallback.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return false;
        }
    }

    public async Task<bool> SyncMachineAndProgramAsync(object? programPayload, CancellationToken ct = default)
    {
        if (!Options.Enabled || Volatile.Read(ref _disposed) != 0) return false;
        Options.EnsureEndpointAuthorized();
        if (programPayload is null) return await CheckHealthAsync(ct).ConfigureAwait(false);
        string path = $"/api/machines/{Uri.EscapeDataString(Options.MachineVariantId)}/program";
        string json = JsonSerializer.Serialize(programPayload, SimStudioPublisherOptions.CamelCaseJsonOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        try
        {
            using var resp = await _httpClient
                .PostAsync(Options.BuildEndpointUri(path), content, ct)
                .ConfigureAwait(false);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return false;
        }
    }

    public bool TrySyncMachineVariant(MachineDriveConfigDto drive, MachineCalibrationLimitsDto calibration)
    {
        ArgumentNullException.ThrowIfNull(drive);
        ArgumentNullException.ThrowIfNull(calibration);
        if (!Options.Enabled || Volatile.Read(ref _disposed) != 0) return false;
        Options.EnsureEndpointAuthorized();
        _ = Task.Run(async () =>
        {
            try { await SyncMachineVariantAsync(drive, calibration, _cts.Token).ConfigureAwait(false); }
            catch { }
        });
        return true;
    }

    public async Task<bool> SyncMachineVariantAsync(
        MachineDriveConfigDto drive, MachineCalibrationLimitsDto calibration, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(drive);
        ArgumentNullException.ThrowIfNull(calibration);
        if (!Options.Enabled || Volatile.Read(ref _disposed) != 0) return false;
        Options.EnsureEndpointAuthorized();
        var body = new Dictionary<string, object?>
        {
            ["machine_id"] = Options.MachineVariantId, ["drive"] = drive,
            ["calibration"] = calibration, ["persist"] = false, ["register_in_store"] = true,
        };
        string json = JsonSerializer.Serialize(body, SimStudioPublisherOptions.CamelCaseJsonOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        try
        {
            using var resp = await _httpClient
                .PostAsync(Options.BuildEndpointUri("/api/pressbrake/variants/generate"), content, ct)
                .ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return false;
            Interlocked.Increment(ref _syncedVariants);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return false;
        }
    }

    private async Task RunPumpAsync(CancellationToken ct)
    {
        int backoffMs = Options.InitialReconnectBackoffMs;
        double minFrameMs = 1000.0 / Options.TargetHz;
        Uri wsUri = Options.BuildTelemetryWebSocketUri();

        while (!ct.IsCancellationRequested)
        {
            using ClientWebSocket ws = _wsFactory();
            using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            try
            {
                using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                connectCts.CancelAfter(Options.HttpTimeoutMs);
                await ws.ConnectAsync(wsUri, connectCts.Token).ConfigureAwait(false);
                Volatile.Write(ref _connected, 1);
                backoffMs = Options.InitialReconnectBackoffMs;

                Task drainTask = DrainReceiveLoopAsync(ws, sessionCts.Token);
                long lastSentTicks = 0;
                double ticksPerMs = Stopwatch.Frequency / 1000.0;

                await foreach (TelemetryFrame frame in _channel.Reader.ReadAllAsync(sessionCts.Token).ConfigureAwait(false))
                {
                    if (ws.State != WebSocketState.Open) break;
                    long now = Stopwatch.GetTimestamp();
                    if (lastSentTicks != 0)
                    {
                        double elapsedMs = (now - lastSentTicks) / ticksPerMs;
                        double waitMs = minFrameMs - elapsedMs;
                        if (waitMs >= 1.0)
                            await Task.Delay((int)Math.Ceiling(waitMs), sessionCts.Token).ConfigureAwait(false);
                    }
                    byte[] payload = SerializeTelemetryUtf8(frame);
                    await ws.SendAsync(payload, WebSocketMessageType.Text, endOfMessage: true, sessionCts.Token)
                        .ConfigureAwait(false);
                    lastSentTicks = Stopwatch.GetTimestamp();
                    Interlocked.Increment(ref _publishedFrames);
                }

                await sessionCts.CancelAsync().ConfigureAwait(false);
                try { await drainTask.ConfigureAwait(false); } catch { }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                Interlocked.Increment(ref _reconnectAttempts);
            }
            finally
            {
                Volatile.Write(ref _connected, 0);
                if (ws.State == WebSocketState.Open)
                {
                    try
                    {
                        using var closeCts = new CancellationTokenSource(250);
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "shutdown", closeCts.Token)
                            .ConfigureAwait(false);
                    }
                    catch { }
                }
            }

            if (ct.IsCancellationRequested) break;
            try { await Task.Delay(backoffMs, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            backoffMs = Math.Min(Options.MaxReconnectBackoffMs, backoffMs * 2);
        }
    }

    private static async Task DrainReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        byte[] scratch = new byte[4096];
        try
        {
            while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                WebSocketReceiveResult res = await ws.ReceiveAsync(scratch, ct).ConfigureAwait(false);
                if (res.MessageType == WebSocketMessageType.Close) break;
            }
        }
        catch { }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _channel.Writer.TryComplete();
        await _cts.CancelAsync().ConfigureAwait(false);
        try { await _pumpTask.ConfigureAwait(false); } catch { }
        if (_ownsHttpClient) _httpClient.Dispose();
        _cts.Dispose();
    }
}
