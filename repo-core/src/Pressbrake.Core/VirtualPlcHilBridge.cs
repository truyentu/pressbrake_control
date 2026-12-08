using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Smc606Modbus;

namespace Pressbrake.Core;

/// <summary>
/// Loopback-only HTTP bridge allowing MachineSim Studio (Mode B HIL) to inject
/// virtual AOPD / E-Stop / GuardDoor / Robot signals into PlcFaultInjector while
/// keeping Smc606RegisterMap SchemaFingerprintCrc32 (0xE7FE7A80) unchanged.
/// </summary>
public sealed class VirtualPlcHilBridge : IAsyncDisposable
{
    private const string TokenHeaderName = "x-hil-session-token";
    private const int MaxRequestBytes = 16_384;

    private readonly PlcFaultInjector _faults;
    private readonly TcpListener _listener;
    private readonly byte[] _sessionTokenBytes;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<Task> _tasks = [];
    private readonly object _taskGate = new();
    private bool _started;
    private int _disposed;

    public VirtualPlcHilBridge(
        PlcFaultInjector faults,
        IPAddress? bindAddress = null,
        int port = 0,
        string? sessionToken = null)
    {
        _faults = faults ?? throw new ArgumentNullException(nameof(faults));
        IPAddress addr = bindAddress ?? IPAddress.Loopback;
        IPAddress normalized = addr.IsIPv4MappedToIPv6 ? addr.MapToIPv4() : addr;
        if (!IPAddress.IsLoopback(normalized))
            throw new InvalidOperationException(
                $"HARDWARE_TRANSPORT_FORBIDDEN: VirtualPlcHilBridge may only bind loopback, rejected '{addr}'.");
        if (port is < 0 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), port, "Port must be within [0, 65535].");

        SessionToken = string.IsNullOrWhiteSpace(sessionToken)
            ? Convert.ToHexString(RandomNumberGenerator.GetBytes(16))
            : sessionToken.Trim();
        _sessionTokenBytes = Encoding.UTF8.GetBytes(SessionToken);
        _listener = new TcpListener(addr, port);
    }

    public string SessionToken { get; }
    public IPEndPoint EndPoint => (IPEndPoint)_listener.LocalEndpoint;
    public Uri FeedbackUri => new($"http://127.0.0.1:{EndPoint.Port}/hil/feedback");

    public static VirtualPlcHilBridge StartLoopback(
        PlcFaultInjector faults, int port = 0, string? sessionToken = null)
    {
        var bridge = new VirtualPlcHilBridge(faults, IPAddress.Loopback, port, sessionToken);
        bridge.Start();
        return bridge;
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_started) return;
        _started = true;
        _listener.Start();
        TrackTask(Task.Run(() => AcceptLoopAsync(_cts.Token)));
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                client.NoDelay = true;
                TrackTask(Task.Run(() => HandleClientAsync(client, ct)));
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { if (ct.IsCancellationRequested) break; }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        using (NetworkStream stream = client.GetStream())
        {
            try
            {
                var req = await ReadHttpRequestAsync(stream, ct).ConfigureAwait(false);
                if (req is null) { await WriteJsonAsync(stream, 400, "{\"error\":\"BAD_REQUEST\"}", ct).ConfigureAwait(false); return; }
                var (method, path, headers, body) = req.Value;
                if (method == "GET" && path == "/hil/health")
                {
                    await WriteJsonAsync(stream, 200,
                        $"{{\"ok\":true,\"schemaCrc32\":\"0x{Smc606RegisterMap.SchemaFingerprintCrc32:X8}\"}}", ct)
                        .ConfigureAwait(false);
                    return;
                }
                if (!headers.TryGetValue(TokenHeaderName, out string? supplied) || !VerifyToken(supplied))
                {
                    await WriteJsonAsync(stream, 403, "{\"error\":\"INVALID_HIL_SESSION_TOKEN\"}", ct).ConfigureAwait(false);
                    return;
                }
                if (method != "POST" || (path != "/hil/feedback" && path != "/"))
                {
                    await WriteJsonAsync(stream, 404, "{\"error\":\"NOT_FOUND\"}", ct).ConfigureAwait(false);
                    return;
                }
                if (!TryApplyFeedbackJson(body))
                {
                    await WriteJsonAsync(stream, 400, "{\"error\":\"INVALID_FEEDBACK_JSON\"}", ct).ConfigureAwait(false);
                    return;
                }
                await WriteJsonAsync(stream, 200,
                    $"{{\"accepted\":true,\"schemaCrc32\":\"0x{Smc606RegisterMap.SchemaFingerprintCrc32:X8}\"}}", ct)
                    .ConfigureAwait(false);
            }
            catch { }
        }
    }

    private bool VerifyToken(string? supplied)
    {
        if (string.IsNullOrEmpty(supplied)) return false;
        byte[] candidate = Encoding.UTF8.GetBytes(supplied.Trim());
        return candidate.Length == _sessionTokenBytes.Length
            && CryptographicOperations.FixedTimeEquals(candidate, _sessionTokenBytes);
    }

    private bool TryApplyFeedbackJson(string body)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
            JsonElement root = doc.RootElement;
            if (TryGetBool(root, "aopdBeamBlocked", out bool aopd)) _faults.AopdBeamBlocked = aopd;
            if (TryGetBool(root, "guardDoorOpen", out bool door)) _faults.GuardDoorOpen = door;
            if (TryGetBool(root, "eStopActive", out bool estop)) _faults.EStopActive = estop;
            else if (TryGetBool(root, "criticalCrash", out bool crash)) _faults.EStopActive = crash;

            if (TryGetPropertyIgnoreCase(root, "robotSignals", out JsonElement sig) && sig.ValueKind == JsonValueKind.Object)
            {
                bool? seated = TryGetBool(sig, "partSeated", out bool b1) ? b1 : null;
                bool? permit = TryGetBool(sig, "permitApproach", out bool b2) ? b2 : null;
                bool? ready = TryGetBool(sig, "readyToBend", out bool b3) ? b3 : null;
                bool? hold = TryGetBool(sig, "holdingPart", out bool b4) ? b4 : null;
                _faults.SetRobotSignals(seated, permit, ready, hold);
            }
            return true;
        }
        catch (JsonException) { return false; }
    }

    private static async Task<(string Method, string Path, Dictionary<string, string> Headers, string Body)?>
        ReadHttpRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[] buf = new byte[MaxRequestBytes];
        int total = 0, headerEnd = -1;
        while (total < buf.Length)
        {
            int n = await stream.ReadAsync(buf.AsMemory(total, buf.Length - total), ct).ConfigureAwait(false);
            if (n <= 0) break;
            total += n;
            headerEnd = FindHeaderEnd(buf.AsSpan(0, total));
            if (headerEnd >= 0) break;
        }
        if (headerEnd < 0) return null;
        string headerText = Encoding.ASCII.GetString(buf, 0, headerEnd);
        string[] lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return null;
        string[] reqParts = lines[0].Split(' ');
        if (reqParts.Length < 2) return null;
        string method = reqParts[0].ToUpperInvariant();
        string path = reqParts[1].Split('?')[0];
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < lines.Length; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon > 0) headers[lines[i][..colon].Trim().ToLowerInvariant()] = lines[i][(colon + 1)..].Trim();
        }
        int contentLen = headers.TryGetValue("content-length", out string? clStr) && int.TryParse(clStr, out int cl) ? cl : 0;
        if (contentLen is < 0 or > MaxRequestBytes) return null;
        int bodyStart = headerEnd + 4;
        while (total - bodyStart < contentLen && total < buf.Length)
        {
            int n = await stream.ReadAsync(buf.AsMemory(total, buf.Length - total), ct).ConfigureAwait(false);
            if (n <= 0) break;
            total += n;
        }
        string body = contentLen > 0 && total >= bodyStart + contentLen
            ? Encoding.UTF8.GetString(buf, bodyStart, contentLen) : "{}";
        return (method, path, headers, body);
    }

    private static int FindHeaderEnd(ReadOnlySpan<byte> data)
    {
        for (int i = 0; i <= data.Length - 4; i++)
            if (data[i] == '\r' && data[i + 1] == '\n' && data[i + 2] == '\r' && data[i + 3] == '\n') return i;
        return -1;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string name, out JsonElement value)
    {
        foreach (JsonProperty p in obj.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { value = p.Value; return true; }
        value = default;
        return false;
    }

    private static bool TryGetBool(JsonElement obj, string name, out bool value)
    {
        value = false;
        if (!TryGetPropertyIgnoreCase(obj, name, out JsonElement el)) return false;
        if (el.ValueKind is JsonValueKind.True or JsonValueKind.False) { value = el.GetBoolean(); return true; }
        return false;
    }

    private static async Task WriteJsonAsync(NetworkStream stream, int code, string json, CancellationToken ct)
    {
        string reason = code switch { 200 => "OK", 400 => "Bad Request", 403 => "Forbidden", _ => "Not Found" };
        byte[] body = Encoding.UTF8.GetBytes(json);
        byte[] hdr = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {code} {reason}\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(hdr, ct).ConfigureAwait(false);
        await stream.WriteAsync(body, ct).ConfigureAwait(false);
    }

    private void TrackTask(Task task) { lock (_taskGate) _tasks.Add(task); }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        await _cts.CancelAsync().ConfigureAwait(false);
        try { _listener.Stop(); } catch { }
        Task[] pending;
        lock (_taskGate) pending = [.. _tasks];
        try { await Task.WhenAll(pending).ConfigureAwait(false); } catch { }
        _cts.Dispose();
    }
}
