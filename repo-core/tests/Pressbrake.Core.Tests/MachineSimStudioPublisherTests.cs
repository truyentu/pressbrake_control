using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Core.Tests;

public sealed class MachineSimStudioPublisherTests
{
    private sealed class StubStoppedTransport : ITransport
    {
        private long _seq = 1;

        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct)
            => Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, ++_seq));

        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
            => Task.FromResult(new TelemetryFrame(1, _seq, _seq * 20, _seq * 20, "VALID_SIM", "Idle", true, []));
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<Uri> RequestedUris { get; } = [];
        public List<string> RequestBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            RequestedUris.Add(request.RequestUri!);
            string body = request.Content is not null ? await request.Content.ReadAsStringAsync(ct) : string.Empty;
            RequestBodies.Add(body);
            return responder(request);
        }
    }

    private static TelemetryFrame Make16SlotFrame(long seq)
    {
        var axes = new AxisFeedbackDto[Smc606RegisterMap.SlotCount];
        for (int s = 0; s < Smc606RegisterMap.SlotCount; s++)
        {
            string id = Smc606RegisterMap.CanonicalSlotIds[s];
            axes[s] = s < 7
                ? new AxisFeedbackDto(id, 145.5 + s, 145.4 + s, "VALID_SIM")
                : new AxisFeedbackDto(id, null, null, "UNMAPPED");
        }
        return new TelemetryFrame(
            BootCounter: 2,
            Sequence: seq,
            SourceMonoMs: 12_000 + seq * 16,
            ReceiveMonoMs: 12_002 + seq * 16,
            ClockQuality: "VALID_SIM",
            CyclePhase: "Bending",
            StoppedEvidence: false,
            Axes: axes,
            SubPhase: "PinchPointClamp",
            TriggerMode: TriggerModeKind.RobotAutoCell,
            Pedal: "DownBend",
            SafetyStoLatched: false,
            Y1Y2SkewMm: 0.05,
            AutomationHandshake: new AutomationHandshakeDto(false, true, true, false, true),
            ActiveFaultCodes: []);
    }

    [Fact]
    public void Options_EnforceLoopbackGuard_AndSanitizeMachineVariantId()
    {
        Assert.True(SimStudioPublisherOptions.IsLoopbackHost("127.0.0.1"));
        Assert.True(SimStudioPublisherOptions.IsLoopbackHost("localhost"));
        Assert.True(SimStudioPublisherOptions.IsLoopbackHost("::1"));
        Assert.False(SimStudioPublisherOptions.IsLoopbackHost("192.168.1.3"));
        Assert.False(SimStudioPublisherOptions.IsLoopbackHost("0.0.0.0"));
        Assert.False(SimStudioPublisherOptions.IsLoopbackHost("sim.example.com"));

        var ex = Assert.Throws<InvalidOperationException>(
            () => new SimStudioPublisherOptions(new Uri("http://192.168.1.3:8090")));
        Assert.Contains(SimStudioPublisherOptions.NonLoopbackErrorCode, ex.Message, StringComparison.Ordinal);

        Assert.Throws<ArgumentException>(
            () => new SimStudioPublisherOptions(new Uri("http://127.0.0.1:8090"), "../escape"));

        var ok = new SimStudioPublisherOptions(new Uri("http://127.0.0.1:8090"), "electric_servo_pressbrake_7axis");
        Assert.Equal("ws://127.0.0.1:8090/ws/telemetry?machine_id=electric_servo_pressbrake_7axis",
            ok.BuildTelemetryWebSocketUri().ToString());
    }

    [Fact]
    public void SerializeTelemetryUtf8_EmitsCamelCase16SlotJsonWithNullUnmappedAxes_WithoutAlteringContractJson()
    {
        TelemetryFrame frame = Make16SlotFrame(77);
        byte[] utf8 = MachineSimStudioPublisher.SerializeTelemetryUtf8(frame);
        using JsonDocument doc = JsonDocument.Parse(utf8);
        JsonElement root = doc.RootElement;

        Assert.Equal(2L, root.GetProperty("bootCounter").GetInt64());
        Assert.Equal(77L, root.GetProperty("sequence").GetInt64());
        Assert.Equal("PinchPointClamp", root.GetProperty("subPhase").GetString());
        Assert.Equal("RobotAutoCell", root.GetProperty("triggerMode").GetString());
        Assert.True(root.GetProperty("automationHandshake").GetProperty("atPinchPointClamped").GetBoolean());

        JsonElement axes = root.GetProperty("axes");
        Assert.Equal(16, axes.GetArrayLength());
        Assert.Equal("Y1", axes[0].GetProperty("axisId").GetString());
        Assert.Equal(145.5, axes[0].GetProperty("commandMm").GetDouble());
        Assert.Equal("X2", axes[7].GetProperty("axisId").GetString());
        Assert.Equal(JsonValueKind.Null, axes[7].GetProperty("commandMm").ValueKind);
        Assert.Equal(JsonValueKind.Null, axes[7].GetProperty("encoderMm").ValueKind);
        Assert.Equal("UNMAPPED", axes[7].GetProperty("quality").GetString());

        // Verify ContractJson.DefaultOptions remains untouched (PascalCase)
        string contractJson = JsonSerializer.Serialize(frame, ContractJson.DefaultOptions);
        Assert.Contains("\"BootCounter\"", contractJson, StringComparison.Ordinal);
        Assert.DoesNotContain("\"bootCounter\"", contractJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TryEnqueueTelemetry_IsNonBlockingUnder1Ms_AndSyncProgramUsesCamelCaseHttp()
    {
        var handler = new StubHttpHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/pressbrake/health")
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"ok\":true}", Encoding.UTF8, "application/json"),
            };
        });
        var opts = new SimStudioPublisherOptions(new Uri("http://127.0.0.1:18090"), "electric_servo_pressbrake_7axis");
        await using var pub = new MachineSimStudioPublisher(opts, httpHandler: handler, autoStart: false);

        // Warm up JIT then measure 100 rapid enqueues (< 1 ms average)
        pub.TryEnqueueTelemetry(Make16SlotFrame(0));
        var sw = Stopwatch.StartNew();
        for (int i = 1; i <= 100; i++)
            Assert.True(pub.TryEnqueueTelemetry(Make16SlotFrame(i)));
        sw.Stop();
        Assert.True(sw.Elapsed.TotalMilliseconds < 50.0, $"100 enqueues took {sw.Elapsed.TotalMilliseconds:F3} ms");
        Assert.Equal(101, pub.EnqueuedFrames);

        Assert.True(await pub.CheckHealthAsync());
        Assert.Contains(handler.RequestedUris, u => u.AbsolutePath == "/api/pressbrake/health");
        Assert.Contains(handler.RequestedUris, u => u.AbsolutePath == "/api/machines");

        Assert.True(await pub.SyncMachineAndProgramAsync(new { PartId = "P-1", Use10Phase = true }));
        Assert.Contains(handler.RequestBodies, b => b.Contains("\"partId\":\"P-1\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CoreApplicationService_CommitMachineSettings_TriggersNonBlockingVariantGenerateSync()
    {
        var syncedTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new StubHttpHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/api/pressbrake/variants/generate")
            {
                string txt = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty;
                syncedTcs.TrySetResult(txt);
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"ok\":true}", Encoding.UTF8, "application/json"),
            };
        });
        var opts = new SimStudioPublisherOptions(new Uri("http://127.0.0.1:18091"), "electric_servo_pressbrake_7axis");
        await using var pub = new MachineSimStudioPublisher(opts, httpHandler: handler, autoStart: false);

        string sandbox = Path.Combine(Path.GetTempPath(), $"pb-m4u4-pub-{Guid.NewGuid():N}");
        Directory.CreateDirectory(sandbox);
        var fakeTx = new StubStoppedTransport();
        await using var simTx = new SimPublishingTransport(fakeTx, pub, ownsPublisher: false);
        string dbPath = Path.Combine(sandbox, "core.db");
        using var app = new CoreApplicationService(
            "M-SYNC-01", dbPath, simTx, () => 1_000L,
            allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag);

        string lease = app.HandleHandshake(
            new HandshakeRequest(ProtocolVersion.Current, "hmi-sync", null, null)).LeaseId!;
        int seq = 1;
        Task<CommandResult> SendAsync(string action, object payload)
        {
            string json = JsonSerializer.Serialize(payload, ContractJson.DefaultOptions);
            var env = new CommandEnvelope(
                $"tok-sync-{seq++:D3}", ProtocolVersion.Current,
                new SessionBinding(app.MachineId, "Y1Y2", lease, app.CurrentBootId),
                app.CurrentSnapshotRevision, lease, action, json);
            return app.ExecuteCommandAsync(env, CancellationToken.None);
        }

        await SendAsync("SetTestRole", new { Role = UserRole.Service });
        var cur = app.MachineSettings.GetBundle();
        var nextDrive = cur.StoredDrive with { BendingLengthMm = 3200.0 };

        var sw = Stopwatch.StartNew();
        var res = await SendAsync("MachineSettingsApplyDrive",
            new { ExpectedRevision = cur.StoredDrive.Revision, Drive = nextDrive });
        sw.Stop();
        Assert.Equal(OperationOutcome.Committed, res.Receipt.Outcome);

        string variantBody = await syncedTcs.Task.WaitAsync(TimeSpan.FromSeconds(3));
        using JsonDocument doc = JsonDocument.Parse(variantBody);
        Assert.Equal("electric_servo_pressbrake_7axis", doc.RootElement.GetProperty("machine_id").GetString());
        Assert.Equal(3200.0, doc.RootElement.GetProperty("drive").GetProperty("bendingLengthMm").GetDouble());
        Assert.Equal("DualScrewY1Y2", doc.RootElement.GetProperty("drive").GetProperty("ramTopology").GetString());
        Assert.True(doc.RootElement.TryGetProperty("calibration", out _));
        Assert.Contains(handler.RequestedUris, u => u.AbsolutePath == "/api/pressbrake/variants/generate");

        // Direct TrySyncMachineVariant non-blocking check
        var swTry = Stopwatch.StartNew();
        Assert.True(pub.TrySyncMachineVariant(nextDrive, cur.StoredCalib));
        swTry.Stop();
        Assert.True(swTry.Elapsed.TotalMilliseconds < 50.0, $"TrySyncMachineVariant took {swTry.Elapsed.TotalMilliseconds:F2} ms");
    }
}
