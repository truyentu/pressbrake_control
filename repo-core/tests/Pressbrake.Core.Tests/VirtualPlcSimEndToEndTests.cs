using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Core;
using Pressbrake.Transport.Smc606Modbus;
using Xunit;

namespace Pressbrake.Core.Tests;

public sealed class VirtualPlcSimEndToEndTests
{
    private sealed class LoopbackMockWsServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _acceptTask;

        public LoopbackMockWsServer()
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _acceptTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
        }

        public int Port { get; }
        public Uri BaseUri => new($"http://127.0.0.1:{Port}");
        public ConcurrentQueue<string> ReceivedJsonFrames { get; } = new();
        public string? LastRequestPath { get; private set; }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                    _ = Task.Run(() => HandleClientAsync(client, ct), ct);
                }
                catch { break; }
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
        {
            using (client)
            using (NetworkStream stream = client.GetStream())
            {
                try
                {
                    byte[] buf = new byte[4096];
                    int read = await stream.ReadAsync(buf, ct).ConfigureAwait(false);
                    string req = Encoding.ASCII.GetString(buf, 0, read);
                    string[] lines = req.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length > 0) LastRequestPath = lines[0].Split(' ')[1];
                    string? wsKey = lines
                        .FirstOrDefault(l => l.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))
                        ?.Split(':', 2)[1].Trim();
                    if (string.IsNullOrEmpty(wsKey)) return;

                    string accept = Convert.ToBase64String(
                        SHA1.HashData(Encoding.ASCII.GetBytes(wsKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                    byte[] resp = Encoding.ASCII.GetBytes(
                        "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
                        $"Sec-WebSocket-Accept: {accept}\r\n\r\n");
                    await stream.WriteAsync(resp, ct).ConfigureAwait(false);

                    using WebSocket ws = WebSocket.CreateFromStream(
                        stream, isServer: true, subProtocol: null, keepAliveInterval: TimeSpan.FromSeconds(30));
                    byte[] recvBuf = new byte[16_384];
                    while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
                    {
                        var r = await ws.ReceiveAsync(recvBuf, ct).ConfigureAwait(false);
                        if (r.MessageType == WebSocketMessageType.Close) break;
                        if (r.MessageType == WebSocketMessageType.Text)
                            ReceivedJsonFrames.Enqueue(Encoding.UTF8.GetString(recvBuf, 0, r.Count));
                    }
                }
                catch { }
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _cts.CancelAsync().ConfigureAwait(false);
            try { _listener.Stop(); } catch { }
            try { await _acceptTask.ConfigureAwait(false); } catch { }
            _cts.Dispose();
        }
    }

    [Fact]
    public async Task EndToEnd_VirtualPlcModbusTwin_ToSimPublishingTransport_ToMockWs_AndHilBridge()
    {
        await using var wsServer = new LoopbackMockWsServer();
        await using var twin = VirtualPlcModbusTwin.StartLoopback(autoTickIntervalMs: 10);
        await using var bridge = VirtualPlcHilBridge.StartLoopback(twin.Faults);

        string recDir = Path.Combine(Path.GetTempPath(), "pb-m4u3-e2e-" + Guid.NewGuid().ToString("N"));
        var recorder = new BlackboxFlightRecorder(recDir);
        var modbus = new Smc606ModbusTransport(new Smc606ModbusOptions(
            twin.EndPoint, MachineId: "PB-E2E-01", Profile: MachineProfileKind.DualY1Y2, HardwareAuthorized: false));
        var recorded = new FlightRecordingTransport(modbus, recorder, modbus.SetActiveProfile);
        var pubOpts = new SimStudioPublisherOptions(
            wsServer.BaseUri, machineVariantId: "electric_servo_pressbrake_7axis", targetHz: 60, initialReconnectBackoffMs: 50);
        var publisher = new MachineSimStudioPublisher(pubOpts);
        await using var simTransport = new SimPublishingTransport(recorded, publisher, ownsPublisher: true);

        // Push telemetry frames via decorator seam and verify WS delivery in camelCase 16-slot format
        for (int i = 0; i < 6; i++)
        {
            TelemetryFrame tf = await simTransport.ReadTelemetryAsync(CancellationToken.None);
            Assert.Equal(Smc606RegisterMap.SlotCount, tf.Axes.Count);
            await Task.Delay(25);
        }

        long deadline = Environment.TickCount64 + 3_000;
        while (wsServer.ReceivedJsonFrames.IsEmpty && Environment.TickCount64 < deadline)
            await Task.Delay(25);

        Assert.True(wsServer.ReceivedJsonFrames.TryDequeue(out string? rawJson));
        Assert.Equal("/ws/telemetry?machine_id=electric_servo_pressbrake_7axis", wsServer.LastRequestPath);
        using (JsonDocument doc = JsonDocument.Parse(rawJson!))
        {
            Assert.Equal(16, doc.RootElement.GetProperty("axes").GetArrayLength());
            Assert.Equal("VALID_SIM", doc.RootElement.GetProperty("clockQuality").GetString());
        }

        // Verify VirtualPlcHilBridge enforces loopback + session token and updates PlcFaultInjector
        Assert.Throws<InvalidOperationException>(
            () => new VirtualPlcHilBridge(twin.Faults, IPAddress.Parse("192.168.1.3")));

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        using var badReq = new HttpRequestMessage(HttpMethod.Post, bridge.FeedbackUri)
        {
            Content = new StringContent("{\"aopdBeamBlocked\":true}", Encoding.UTF8, "application/json"),
        };
        badReq.Headers.Add("X-Hil-Session-Token", "wrong-token");
        using var badResp = await http.SendAsync(badReq);
        Assert.Equal(HttpStatusCode.Forbidden, badResp.StatusCode);
        Assert.False(twin.Faults.AopdBeamBlocked);

        using var okReq = new HttpRequestMessage(HttpMethod.Post, bridge.FeedbackUri)
        {
            Content = new StringContent(
                "{\"aopdBeamBlocked\":true,\"criticalCrash\":true,\"robotSignals\":{\"partSeated\":true,\"permitApproach\":true}}",
                Encoding.UTF8, "application/json"),
        };
        okReq.Headers.Add("X-Hil-Session-Token", bridge.SessionToken);
        using var okResp = await http.SendAsync(okReq);
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        Assert.True(twin.Faults.AopdBeamBlocked);
        Assert.True(twin.Faults.EStopActive);
        Assert.NotEqual(0u, twin.Faults.RobotInputBits & Smc606RegisterMap.HandshakeBits.PartSeated);
        Assert.NotEqual(0u, twin.Faults.RobotInputBits & Smc606RegisterMap.HandshakeBits.RobotPermitApproach);

        // Verify SchemaFingerprintCrc32 (0xE7FE7A80) remains completely intact after HIL feedback
        twin.Engine.StepTick(5);
        Assert.Equal(unchecked((int)Smc606RegisterMap.SchemaFingerprintCrc32),
            twin.Engine.ReadDdsRange(Smc606RegisterMap.DdsSchemaFingerprintCrc32, 1)[0]);
    }

    [Fact]
    public async Task CoreDaemonCli_SupportsVirtualPlcAndLoopbackSimUrl_WhileBlockingLiveAndNonLoopback()
    {
        foreach (string[] blocked in new string[][]
        {
            ["--transport=smc606-live"],
            ["--transport=virtual-plc", "--sim-studio-url=http://192.168.1.3:8090"],
            ["--sim-studio-url=http://0.0.0.0:8090"],
        })
        {
            using var so = new StringWriter();
            using var se = new StringWriter();
            Assert.Equal(2, await CoreDaemonRunner.RunAsync(blocked, so, se, CancellationToken.None));
            Assert.Contains("HARDWARE_TRANSPORT_FORBIDDEN", se.ToString(), StringComparison.Ordinal);
        }

        // Launch real daemon with --transport=virtual-plc + --sim-studio-url=http://127.0.0.1:<port>
        await using var wsServer = new LoopbackMockWsServer();
        string pipe = "pb-vplc-" + Guid.NewGuid().ToString("N");
        string db = Path.Combine(Path.GetTempPath(), "pb-vplc-tests", Guid.NewGuid().ToString("N") + ".db");
        using var cts = new CancellationTokenSource(5_000);
        using var daemonOut = new StringWriter();
        using var daemonErr = new StringWriter();
        var runTask = CoreDaemonRunner.RunAsync(
            [
                "--transport=virtual-plc",
                $"--sim-studio-url={wsServer.BaseUri}",
                $"--pipe={pipe}",
                $"--db={db}",
                "--machine-id=PB-VPLC-01",
                "--profile=Y1Y2",
            ],
            daemonOut, daemonErr, cts.Token);

        long waitEnd = Environment.TickCount64 + 3_000;
        while (!daemonOut.ToString().Contains(CoreDaemonRunner.ReadyBanner, StringComparison.Ordinal)
            && Environment.TickCount64 < waitEnd)
            await Task.Delay(25);

        Assert.Contains(CoreDaemonRunner.ReadyBanner, daemonOut.ToString(), StringComparison.Ordinal);
        await cts.CancelAsync();
        Assert.Equal(0, await runTask);
    }
}
