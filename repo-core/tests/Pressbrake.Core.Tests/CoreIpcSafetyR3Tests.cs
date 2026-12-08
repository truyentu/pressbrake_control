using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Core;
using Xunit;

namespace Pressbrake.Core.Tests;

public sealed class CoreIpcSafetyR3Tests
{
    private static string NewTempDbPath() => Path.Combine(Path.GetTempPath(), "pb-b1-u6b-tests", Guid.NewGuid().ToString("N") + ".db");
    private static string NewPipeName() => "pb-ipc-test-" + Guid.NewGuid().ToString("N");
    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
    private static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions)!;

    private static async Task<NamedPipeClientStream> ConnectPipeAsync(string pipeName, CancellationToken ct)
    {
        var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(15_000, ct);
        return client;
    }

    private static async Task<IpcFrameEnvelope> RoundTripAsync(Stream s, IpcFrameKind kind, long seq, object payload, CancellationToken ct)
    {
        await IpcFrameCodec.WriteFrameAsync(s, new IpcFrameEnvelope(kind, seq, ToJson(payload)), ct);
        return (await IpcFrameCodec.ReadFrameAsync(s, ct))!;
    }

    private static string DemoPartJson(string partId = "PART-IPC-01") => ToJson(new PartProgramDto(partId, "IPC Bracket", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", true, [new BendStepDto(1, 90.0, 500.0, 50.0, 0.0, 150.0, 350.0, 20.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]));

    [Fact, Trait("SafetyGroup", "Unit")]
    public async Task Unit_CliFailClosed_AndNamedPipeFullLifecycle_EnforceHardwareGateMultiPhaseCycleP13AndFramingBounds()
    {
        foreach (var badArgs in new string[][] { ["--transport=live"], ["--transport=smc606"], ["--transport="], ["--unknown-flag=1"] })
        {
            using var so = new StringWriter(); using var se = new StringWriter();
            Assert.True(await CoreDaemonRunner.RunAsync(badArgs, so, se, CancellationToken.None) == 2 && so.ToString().Length == 0);
        }
        using (var so = new StringWriter()) using (var se = new StringWriter())
        {
            Assert.Equal(2, await CoreDaemonRunner.RunAsync(["--transport=live"], so, se, CancellationToken.None));
            Assert.Contains("HARDWARE_TRANSPORT_FORBIDDEN", se.ToString(), StringComparison.Ordinal);
        }

        var daemonPipe = NewPipeName();
        using (var ctsDaemon = new CancellationTokenSource(5_000))
        using (var daemonOut = new StringWriter()) using (var daemonErr = new StringWriter())
        {
            var daemonTask = CoreDaemonRunner.RunAsync(["--transport=fake", $"--pipe={daemonPipe}", $"--db={NewTempDbPath()}", "--machine-id=PB-CLI-01", "--profile=Y"], daemonOut, daemonErr, ctsDaemon.Token);
            await using (var probe = await ConnectPipeAsync(daemonPipe, ctsDaemon.Token))
            {
                var hsP = FromJson<HandshakeResponse>((await RoundTripAsync(probe, IpcFrameKind.HandshakeRequest, 1, new HandshakeRequest(ProtocolVersion.Current, "cli-probe", null, null), ctsDaemon.Token)).PayloadJson);
                var hbCmd = new CommandEnvelope("tok-cli-hb", ProtocolVersion.Current, new SessionBinding("PB-CLI-01", "Y", hsP.LeaseId!, hsP.CurrentBootId), hsP.CurrentSnapshotRevision, hsP.LeaseId!, "TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}");
                var hbSnap = FromJson<FullStateSnapshotDto>(FromJson<CommandResult>((await RoundTripAsync(probe, IpcFrameKind.CommandEnvelope, 2, hbCmd, ctsDaemon.Token)).PayloadJson).SnapshotJson!);
                var y2Axis = Assert.Single(hbSnap.LatestTelemetry!.Axes, a => a.AxisId == "Y2");
                Assert.True(hsP.Accepted && y2Axis.CommandMm is null && y2Axis.EncoderMm is null && y2Axis.Quality == "UNMAPPED");
            }
            Assert.Contains("PRESSBRAKE_CORE_READY", daemonOut.ToString(), StringComparison.Ordinal);
            await ctsDaemon.CancelAsync();
            Assert.Equal(0, await daemonTask);
        }

        using var cts = new CancellationTokenSource(15_000);
        var pipeName = NewPipeName();
        using var app = new CoreApplicationService("PB-IPC-01", NewTempDbPath(), new CoreFakeTransport("PB-IPC-01"));
        await using var server = new LocalIpcServer(app, pipeName: pipeName);
        server.Start(cts.Token);

        await using var c1 = await ConnectPipeAsync(pipeName, cts.Token);
        var hs1Frame = await RoundTripAsync(c1, IpcFrameKind.HandshakeRequest, 10, new HandshakeRequest(ProtocolVersion.Current, "hmi-primary", null, null), cts.Token);
        var hs1 = FromJson<HandshakeResponse>(hs1Frame.PayloadJson);
        Assert.True(hs1Frame.Kind == IpcFrameKind.HandshakeResponse && hs1Frame.Sequence == 10 && hs1.Accepted && !string.IsNullOrWhiteSpace(hs1.LeaseId));
        string lease = hs1.LeaseId!;
        long seq = 11;

        await using (var c2 = await ConnectPipeAsync(pipeName, cts.Token))
        {
            var hs2 = FromJson<HandshakeResponse>((await RoundTripAsync(c2, IpcFrameKind.HandshakeRequest, seq++, new HandshakeRequest(ProtocolVersion.Current, "hmi-intruder", null, null), cts.Token)).PayloadJson);
            Assert.True(!hs2.Accepted && hs2.RejectionCode == IpcProtocolV1.ActiveLeaseBusyCode && hs2.FullStateSnapshotJson is null);
        }

        async Task<CommandResult> SendCmdAsync(string tok, long r, string action, string json)
            => FromJson<CommandResult>((await RoundTripAsync(c1, IpcFrameKind.CommandEnvelope, seq++, new CommandEnvelope(tok, ProtocolVersion.Current, new SessionBinding(app.MachineId, "Y1Y2", lease, app.CurrentBootId), r, lease, action, json), cts.Token)).PayloadJson);

        string nullBendJson = "{\"PartId\":\"P-NULL\",\"Name\":\"NullBend\",\"Revision\":1,\"MaterialId\":\"MAT-S235-3MM\",\"ThicknessMm\":3.0,\"PunchId\":\"PUNCH-STD-86\",\"DieId\":\"DIE-V24-88\",\"LanguageHint\":\"VI\",\"ValidationRequired\":true,\"Bends\":[null]}";
        var nullBendRes = await SendCmdAsync("tok-null-b", hs1.CurrentSnapshotRevision, "SavePart", nullBendJson);
        Assert.True(nullBendRes.Receipt.Outcome == OperationOutcome.NotCommitted && nullBendRes.ValidationErrors.Contains("INVALID_PART_PAYLOAD"));

        var rSave = await SendCmdAsync("tok-ipc-save", hs1.CurrentSnapshotRevision, "SavePart", DemoPartJson());
        Assert.Equal(OperationOutcome.Committed, rSave.Receipt.Outcome);
        long rev = rSave.CurrentSnapshotRevision;

        Assert.Contains("SMC606_INVALID_PARAMETERS", (await SendCmdAsync("tok-ped-empty", rev, "TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{}\"}")).ValidationErrors);
        Assert.Contains("SMC606_INVALID_PARAMETERS", (await SendCmdAsync("tok-ped-bad", rev, "TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"not-json\"}")).ValidationErrors);
        Assert.Contains("SMC606_PEDAL_NOT_ENGAGED", (await SendCmdAsync("tok-cyc-noped", rev, "TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}")).ValidationErrors);
        Assert.Contains("SMC606_INDEPENDENT_Y_JOG_FORBIDDEN", (await SendCmdAsync("tok-jog-y1", rev, "TransportCommand", "{\"operation\":\"JogAxis\",\"parametersJson\":\"{\\\"axis\\\":\\\"Y1\\\",\\\"targetMm\\\":95.0}\"}")).ValidationErrors);
        Assert.Contains("SMC606_INDEPENDENT_Y_JOG_FORBIDDEN", (await SendCmdAsync("tok-jog-y2", rev, "TransportCommand", "{\"operation\":\"JogAxis\",\"parametersJson\":\"{\\\"axis\\\":\\\"Y2\\\",\\\"targetMm\\\":95.0}\"}")).ValidationErrors);
        rev = (await SendCmdAsync("tok-jog-y", rev, "TransportCommand", "{\"operation\":\"JogAxis\",\"parametersJson\":\"{\\\"axis\\\":\\\"Y\\\",\\\"targetMm\\\":98.0}\"}")).CurrentSnapshotRevision;

        rev = (await SendCmdAsync("tok-ped-estop", rev, "TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"EmergencyStop\\\"}\"}")).CurrentSnapshotRevision;
        Assert.Contains("SMC606_FAULT_ACTIVE", (await SendCmdAsync("tok-cyc-fault", rev, "TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}")).ValidationErrors);
        rev = (await SendCmdAsync("tok-rst-estop", rev, "TransportCommand", "{\"operation\":\"ResetFaults\",\"parametersJson\":\"{}\"}")).CurrentSnapshotRevision;
        rev = (await SendCmdAsync("tok-ped-down", rev, "TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"DownBend\\\"}\"}")).CurrentSnapshotRevision;

        async Task<(long NextRev, FullStateSnapshotDto Snap)> RunFullCycleAsync(string prefix, long startRev)
        {
            var r0 = await SendCmdAsync($"{prefix}-start", startRev, "TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}");
            var s0 = FromJson<FullStateSnapshotDto>(r0.SnapshotJson!);
            Assert.True(s0.LatestTelemetry!.CyclePhase == "Preparing" && !s0.LatestTelemetry.StoppedEvidence);
            long cur = r0.CurrentSnapshotRevision; FullStateSnapshotDto last = s0;
            string[] phases = ["Positioning", "Bending", "Returning", "Completed"];
            for (int p = 0; p < phases.Length; p++)
            {
                var rh = await SendCmdAsync($"{prefix}-hb-{p}", cur, "TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}");
                cur = rh.CurrentSnapshotRevision; last = FromJson<FullStateSnapshotDto>(rh.SnapshotJson!);
                Assert.True(last.LatestTelemetry!.CyclePhase == phases[p] && last.LatestTelemetry.StoppedEvidence == (p == 3));
            }
            return (cur, last);
        }

        var (revAfterC1, snapC1) = await RunFullCycleAsync("tok-c1", rev);
        Assert.Equal(1L, snapC1.Statistics!.LifetimeBends);
        var (revAfterC2, snapC2) = await RunFullCycleAsync("tok-c2", revAfterC1);
        Assert.Equal(2L, snapC2.Statistics!.LifetimeBends);

        var rC3 = await SendCmdAsync("tok-c3-start", revAfterC2, "TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}");
        var rStopReq = await SendCmdAsync("tok-c3-stop", rC3.CurrentSnapshotRevision, "TransportCommand", "{\"operation\":\"RequestStop\",\"parametersJson\":\"{}\"}");
        var snapStopReq = FromJson<FullStateSnapshotDto>(rStopReq.SnapshotJson!);
        Assert.True(snapStopReq.LatestTelemetry!.CyclePhase == "StopRequested" && !snapStopReq.LatestTelemetry.StoppedEvidence);
        var rStopped = await SendCmdAsync("tok-c3-stopped", rStopReq.CurrentSnapshotRevision, "TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}");
        var snapStopped = FromJson<FullStateSnapshotDto>(rStopped.SnapshotJson!);
        Assert.True(snapStopped.LatestTelemetry!.CyclePhase == "Stopped" && snapStopped.LatestTelemetry.StoppedEvidence && snapStopped.Statistics!.LifetimeBends == 2);
        rev = (await SendCmdAsync("tok-ped-rel", rStopped.CurrentSnapshotRevision, "TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"Released\\\"}\"}")).CurrentSnapshotRevision;

        var rCorr = await SendCmdAsync("tok-ipc-corr", rev, "ApplyAngleCorrection", "{\"partId\":\"PART-IPC-01\",\"bendIndex\":1,\"observationId\":\"OBS-IPC-01\",\"measuredAngleDeg\":92.0,\"measuredLocation\":\"CENTER\",\"observedAppliedDepthMm\":9.1}");
        Assert.True(rCorr.Receipt.Outcome == OperationOutcome.Committed && app.FlywheelStore.ListObservations("SIM_DEMO").Count == 1);

        var pongFrame = await RoundTripAsync(c1, IpcFrameKind.HeartbeatPing, seq++, new HeartbeatPing(lease, 100), cts.Token);
        Assert.True(pongFrame.Kind == IpcFrameKind.HeartbeatPong && FromJson<HeartbeatPong>(pongFrame.PayloadJson).LeaseId == lease);
        var badHbFrame = await RoundTripAsync(c1, IpcFrameKind.HeartbeatPing, seq++, new HeartbeatPing("expired-lease", 100), cts.Token);
        Assert.True(badHbFrame.Kind == IpcFrameKind.ServerEvent && FromJson<IpcServerEventDto>(badHbFrame.PayloadJson).EventKind == IpcProtocolV1.InvalidLeaseCode);
        var inspFrame = await RoundTripAsync(c1, IpcFrameKind.InspectRequest, seq++, new InspectOperationRequest(lease, "tok-ipc-save"), cts.Token);
        Assert.True(inspFrame.Kind == IpcFrameKind.InspectResponse && FromJson<InspectOperationResponse>(inspFrame.PayloadJson).Receipt == rSave.Receipt);

        foreach (int badLen in new[] { 0, -5, IpcProtocolV1.MaxFrameBytes + 1 })
        {
            byte[] hdr = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(hdr, badLen);
            await Assert.ThrowsAsync<InvalidDataException>(() => IpcFrameCodec.ReadFrameAsync(new MemoryStream(hdr)));
            await using var badClient = await ConnectPipeAsync(pipeName, cts.Token);
            await badClient.WriteAsync(hdr, cts.Token); await badClient.FlushAsync(cts.Token);
        }
        await using (var truncClient = await ConnectPipeAsync(pipeName, cts.Token))
        {
            byte[] trunc = new byte[8]; BinaryPrimitives.WriteInt32LittleEndian(trunc, 64);
            await truncClient.WriteAsync(trunc, cts.Token); await truncClient.FlushAsync(cts.Token);
        }
        await using var healthyAfter = await ConnectPipeAsync(pipeName, cts.Token);
        Assert.True(FromJson<HandshakeResponse>((await RoundTripAsync(healthyAfter, IpcFrameKind.HandshakeRequest, 99, new HandshakeRequest(ProtocolVersion.Current, "hmi-primary", null, null), cts.Token)).PayloadJson).Accepted);
    }

    [Fact, Trait("SafetyGroup", "Property")]
    public async Task Property_FrameRoundtrip_AndEightWorkerConcurrentContention_PreserveMonotonicityAndSqliteInvariant()
    {
        var rng = new Random(20261123);
        IpcFrameKind[] validKinds = [IpcFrameKind.HandshakeRequest, IpcFrameKind.HandshakeResponse, IpcFrameKind.CommandEnvelope, IpcFrameKind.CommandResult, IpcFrameKind.InspectRequest, IpcFrameKind.InspectResponse, IpcFrameKind.HeartbeatPing, IpcFrameKind.HeartbeatPong, IpcFrameKind.ServerEvent];
        using (var ms = new MemoryStream())
        {
            var expected = new List<IpcFrameEnvelope>(250);
            for (int i = 0; i < 250; i++) { var f = new IpcFrameEnvelope(validKinds[i % validKinds.Length], i * 17L, $"{{\"idx\":{i},\"vi\":\"Chấn mẫu {rng.Next(10_000)}\"}}"); expected.Add(f); await IpcFrameCodec.WriteFrameAsync(ms, f, CancellationToken.None); }
            ms.Position = 0;
            for (int i = 0; i < 250; i++) Assert.Equal(expected[i], await IpcFrameCodec.ReadFrameAsync(ms, CancellationToken.None));
            Assert.Null(await IpcFrameCodec.ReadFrameAsync(ms, CancellationToken.None));
        }

        using var cts = new CancellationTokenSource(20_000);
        var pipeName = NewPipeName();
        using var app = new CoreApplicationService("PB-PROP-01", NewTempDbPath(), new CoreFakeTransport("PB-PROP-01"), monoClockMs: static () => 1_000L);
        await using var server = new LocalIpcServer(app, pipeName: pipeName, maxConcurrentSessions: 12);
        server.Start(cts.Token);
        string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "prop-owner", null, null)).LeaseId!;
        var committedRevs = new ConcurrentBag<long>();

        var workers = Enumerable.Range(0, 8).Select(w => Task.Run(async () =>
        {
            await using var client = await ConnectPipeAsync(pipeName, cts.Token);
            for (int step = 0; step < 12; step++)
            {
                Assert.Equal(IpcFrameKind.HeartbeatPong, (await RoundTripAsync(client, IpcFrameKind.HeartbeatPing, step, new HeartbeatPing(lease, step), cts.Token)).Kind);
                var env = new CommandEnvelope($"tok-w{w}-s{step}", ProtocolVersion.Current, new SessionBinding(app.MachineId, "Y1Y2", lease, app.CurrentBootId), app.CurrentSnapshotRevision, lease, "SetLanguage", step % 2 == 0 ? "{\"languageCode\":\"EN\"}" : "{\"languageCode\":\"VI\"}");
                var res = FromJson<CommandResult>((await RoundTripAsync(client, IpcFrameKind.CommandEnvelope, step + 100, env, cts.Token)).PayloadJson);
                if (res.Receipt.Outcome == OperationOutcome.Committed && res.Receipt.NewRevision is { } nr)
                {
                    committedRevs.Add(nr);
                    Assert.Equal(res.Receipt, FromJson<CommandResult>((await RoundTripAsync(client, IpcFrameKind.CommandEnvelope, step + 200, env, cts.Token)).PayloadJson).Receipt);
                }
                _ = await RoundTripAsync(client, IpcFrameKind.InspectRequest, step + 300, new InspectOperationRequest(lease, env.Token), cts.Token);
            }
        }, cts.Token)).ToArray();

        await Task.WhenAll(workers);
        var sorted = committedRevs.OrderBy(x => x).ToArray();
        Assert.True(sorted.Length > 0 && sorted.Distinct().Count() == sorted.Length && app.CurrentSnapshotRevision == app.Store.GetObject("RUNTIME_STATE", "GLOBAL")!.Revision);
    }

    [Fact, Trait("SafetyGroup", "Fuzz")]
    public async Task Fuzz_2500SeededCorruptedFramesAndPayloads_ZeroUnhandledExceptionsAndHealthyRecovery()
    {
        var rng = new Random(20261122);
        using var app = new CoreApplicationService("PB-FUZZ-01", NewTempDbPath(), new CoreFakeTransport("PB-FUZZ-01"));
        await using var server = new LocalIpcServer(app, pipeName: NewPipeName(), frameTimeoutMs: 2_000);

        for (int i = 0; i < 2_500; i++)
        {
            using var duplex = new DuplexMemoryStream();
            int mode = i % 7;
            if (mode == 0) { int[] bad = [int.MinValue, -1, 0, IpcProtocolV1.MaxFrameBytes + 1, int.MaxValue]; byte[] hdr = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(hdr, bad[rng.Next(bad.Length)]); duplex.SetClientBytes(hdr); }
            else if (mode == 1) { byte[] partial = new byte[rng.Next(1, 4)]; rng.NextBytes(partial); duplex.SetClientBytes(partial); }
            else if (mode == 2) { byte[] hdr = new byte[12]; BinaryPrimitives.WriteInt32LittleEndian(hdr, 64); rng.NextBytes(hdr.AsSpan(4)); duplex.SetClientBytes(hdr); }
            else if (mode == 3) { byte[] badUtf8 = [0xFF, 0xFE, 0xC0, 0xAF, 0x80]; byte[] buf = new byte[9]; BinaryPrimitives.WriteInt32LittleEndian(buf, 5); badUtf8.CopyTo(buf.AsSpan(4)); duplex.SetClientBytes(buf); }
            else if (mode == 4) { byte[] rawJson = Encoding.UTF8.GetBytes(i % 2 == 0 ? "{\"Kind\":\"Unknown\",\"Sequence\":1,\"PayloadJson\":\"{}\"}" : "{broken_json_" + rng.Next()); byte[] buf = new byte[4 + rawJson.Length]; BinaryPrimitives.WriteInt32LittleEndian(buf, rawJson.Length); rawJson.CopyTo(buf.AsSpan(4)); duplex.SetClientBytes(buf); }
            else if (mode == 5) await duplex.SetClientFrameAsync(new IpcFrameEnvelope(IpcFrameKind.ServerEvent, i, "{}"));
            else { IpcFrameKind k = (i / 7 % 4) switch { 0 => IpcFrameKind.HandshakeRequest, 1 => IpcFrameKind.CommandEnvelope, 2 => IpcFrameKind.HeartbeatPing, _ => IpcFrameKind.InspectRequest }; await duplex.SetClientFrameAsync(new IpcFrameEnvelope(k, i, "{corrupt-inner-" + rng.Next())); }
            await server.HandleStreamSessionAsync(duplex, CancellationToken.None);
        }

        using var cleanStream = new DuplexMemoryStream();
        await cleanStream.SetClientFrameAsync(new IpcFrameEnvelope(IpcFrameKind.HandshakeRequest, 777, ToJson(new HandshakeRequest(ProtocolVersion.Current, "fuzz-survivor", null, null))));
        await server.HandleStreamSessionAsync(cleanStream, CancellationToken.None);
        cleanStream.ServerResponses.Position = 0;
        var okFrame = await IpcFrameCodec.ReadFrameAsync(cleanStream.ServerResponses, CancellationToken.None);
        Assert.True(okFrame is not null && FromJson<HandshakeResponse>(okFrame.PayloadJson).Accepted);
    }

    [Fact, Trait("SafetyGroup", "TimingResource")]
    public async Task TimingResource_700SequentialNamedPipeFrames_BoundedLatencyAndSixteenMegabytes()
    {
        using var cts = new CancellationTokenSource(30_000);
        var pipeName = NewPipeName();
        using var app = new CoreApplicationService("PB-PERF-01", NewTempDbPath(), new CoreFakeTransport("PB-PERF-01"), monoClockMs: static () => 1_000L);
        await using var server = new LocalIpcServer(app, pipeName: pipeName);
        server.Start(cts.Token);

        await using var client = await ConnectPipeAsync(pipeName, cts.Token);
        var hs = FromJson<HandshakeResponse>((await RoundTripAsync(client, IpcFrameKind.HandshakeRequest, 1, new HandshakeRequest(ProtocolVersion.Current, "perf-hmi", null, null), cts.Token)).PayloadJson);
        string lease = hs.LeaseId!;
        long rev = FromJson<CommandResult>((await RoundTripAsync(client, IpcFrameKind.CommandEnvelope, 2, new CommandEnvelope("tok-warm", ProtocolVersion.Current, new SessionBinding(app.MachineId, "Y1Y2", lease, app.CurrentBootId), hs.CurrentSnapshotRevision, lease, "SetLanguage", "{\"languageCode\":\"EN\"}"), cts.Token)).PayloadJson).CurrentSnapshotRevision;

        long memBefore = GC.GetTotalMemory(forceFullCollection: true);
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 700; i++)
        {
            if (i % 10 == 0) Assert.Equal(IpcFrameKind.HeartbeatPong, (await RoundTripAsync(client, IpcFrameKind.HeartbeatPing, i + 10, new HeartbeatPing(lease, i), cts.Token)).Kind);
            else if (i % 10 == 5) Assert.Equal(IpcFrameKind.InspectResponse, (await RoundTripAsync(client, IpcFrameKind.InspectRequest, i + 10, new InspectOperationRequest(lease, "tok-warm"), cts.Token)).Kind);
            else if (i % 120 == 1)
            {
                var env = new CommandEnvelope($"tok-perf-{i}", ProtocolVersion.Current, new SessionBinding(app.MachineId, "Y1Y2", lease, app.CurrentBootId), rev, lease, "SetLanguage", (i / 120 & 1) == 0 ? "{\"languageCode\":\"VI\"}" : "{\"languageCode\":\"EN\"}");
                var res = FromJson<CommandResult>((await RoundTripAsync(client, IpcFrameKind.CommandEnvelope, i + 10, env, cts.Token)).PayloadJson);
                Assert.Equal(OperationOutcome.Committed, res.Receipt.Outcome); rev = res.CurrentSnapshotRevision;
            }
            else
            {
                var ncEnv = new CommandEnvelope($"tok-perf-{i}", ProtocolVersion.Current, new SessionBinding(app.MachineId, "Y1Y2", lease, app.CurrentBootId), 0, lease, "SetLanguage", "{\"languageCode\":\"VI\"}");
                Assert.Equal(OperationOutcome.NotCommitted, FromJson<CommandResult>((await RoundTripAsync(client, IpcFrameKind.CommandEnvelope, i + 10, ncEnv, cts.Token)).PayloadJson).Receipt.Outcome);
            }
        }
        sw.Stop();
        long memDelta = Math.Max(0L, GC.GetTotalMemory(forceFullCollection: true) - memBefore);
        Assert.True(sw.ElapsedMilliseconds < 20_000 && memDelta < 16L * 1024 * 1024 && app.HandleInspect(new(lease, "tok-perf-2")).Receipt is null && app.HandleInspect(new(lease, "tok-perf-699")).Receipt is not null, $"elapsed={sw.ElapsedMilliseconds}ms, memDelta={memDelta}");
    }

    [Fact, Trait("SafetyGroup", "Unit")]
    public async Task Unit_ActiveBoundCommandsAndInspect_RenewSequentialStreamLease_WithoutResurrectingExpiredOrReleasedLease()
    {
        long nowMs = 1_000L;
        long advanceOnTransportMs = 0L;
        var innerTransport = new CoreFakeTransport("PB-LEASE-01");
        var transport = new ClockAdvancingTransport(innerTransport, () => nowMs += advanceOnTransportMs);
        using var app = new CoreApplicationService("PB-LEASE-01", NewTempDbPath(), transport, monoClockMs: () => nowMs, devSeedFlag: "DEV_SEED_ONLY");

        // (d) SESSION_BINDING_MISMATCH must NOT renew lease
        var hsBad = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-seq-bad", null, null));
        Assert.True(hsBad.Accepted);
        string leaseBad = hsBad.LeaseId!;
        nowMs = 2_800L;
        var mismatchEnv = new CommandEnvelope("tok-bad-bind", ProtocolVersion.Current,
            new SessionBinding("PB-WRONG-MACHINE", "Y1Y2", leaseBad, app.CurrentBootId),
            hsBad.CurrentSnapshotRevision, leaseBad, "SetLanguage", "{\"languageCode\":\"EN\"}");
        var mismatchRes = await app.ExecuteCommandAsync(mismatchEnv);
        Assert.Equal(OperationOutcome.Error, mismatchRes.Receipt.Outcome);
        Assert.Contains("SESSION_BINDING_MISMATCH", mismatchRes.ValidationErrors);
        nowMs = 4_001L; // 3001ms since handshake at 1000ms (would be valid if 2800ms had renewed)
        Assert.False(app.LeaseManager.IsValidActiveLease(leaseBad, nowMs));

        // (a) Valid CommandEnvelope + InspectRequest spaced 2000ms apart across 8000ms keep lease alive without HeartbeatPing
        nowMs = 5_000L;
        var hs = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-seq-01", null, null));
        Assert.True(hs.Accepted);
        string lease = hs.LeaseId!;
        long rev = hs.CurrentSnapshotRevision;
        SessionBinding Bind(string lid) => new(app.MachineId, "Y1Y2", lid, app.CurrentBootId);

        nowMs = 7_000L;
        var r1 = await app.ExecuteCommandAsync(new CommandEnvelope("tok-seq-1", ProtocolVersion.Current, Bind(lease), rev, lease, "SetLanguage", "{\"languageCode\":\"EN\"}"));
        Assert.Equal(OperationOutcome.Committed, r1.Receipt.Outcome);
        rev = r1.CurrentSnapshotRevision;

        nowMs = 9_000L; // +4000ms after handshake
        var i1 = await app.HandleInspectAsync(new InspectOperationRequest(lease, "tok-seq-1"));
        Assert.Equal(r1.Receipt, i1.Receipt);

        nowMs = 11_000L; // +6000ms after handshake
        var r2 = await app.ExecuteCommandAsync(new CommandEnvelope("tok-seq-2", ProtocolVersion.Current, Bind(lease), rev, lease, "SetLanguage", "{\"languageCode\":\"VI\"}"));
        Assert.Equal(OperationOutcome.Committed, r2.Receipt.Outcome);
        rev = r2.CurrentSnapshotRevision;

        nowMs = 13_000L; // +8000ms after handshake
        var i2 = await app.HandleInspectAsync(new InspectOperationRequest(lease, "tok-seq-2"));
        Assert.Equal(r2.Receipt, i2.Receipt);
        Assert.True(app.LeaseManager.IsValidActiveLease(lease, nowMs));

        // (b) Slow command advancing clock by 3500ms (> 3000ms) during execution keeps InFlight lease alive and renews LastHeartbeatMonoMs at completion
        Assert.False(app.LeaseManager.TouchActiveLease(lease, nowMs - 10L)); // regressed clock rejected without mutating
        nowMs = 13_800L;
        advanceOnTransportMs = 3_500L;
        var rSlow = await app.ExecuteCommandAsync(new CommandEnvelope("tok-seq-slow", ProtocolVersion.Current, Bind(lease), rev, lease, "TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}"));
        Assert.Equal(OperationOutcome.Committed, rSlow.Receipt.Outcome);
        Assert.Equal(17_300L, nowMs);
        rev = rSlow.CurrentSnapshotRevision;
        advanceOnTransportMs = 0L;

        nowMs = 19_800L; // +2500ms after completion (would be 6000ms > 3000ms if only renewed at entry!)
        var rAfterSlow = await app.ExecuteCommandAsync(new CommandEnvelope("tok-seq-after-slow", ProtocolVersion.Current, Bind(lease), rev, lease, "SetLanguage", "{\"languageCode\":\"EN\"}"));
        Assert.Equal(OperationOutcome.Committed, rAfterSlow.Receipt.Outcome);
        rev = rAfterSlow.CurrentSnapshotRevision;

        // (e) QuitPrepare + QuitConfirm releases lease and finally MUST NOT resurrect it
        nowMs = 20_000L;
        var rQp = await app.ExecuteCommandAsync(new CommandEnvelope("tok-seq-qp", ProtocolVersion.Current, Bind(lease), rev, lease, "QuitPrepare", "{}"));
        Assert.Equal(OperationOutcome.Committed, rQp.Receipt.Outcome);
        rev = rQp.CurrentSnapshotRevision;
        var quitTicket = FromJson<QuitTicket>(CoreApplicationService.ExtractDataJson(rQp)!);

        nowMs = 20_100L;
        var rQc = await app.ExecuteCommandAsync(new CommandEnvelope("tok-seq-qc", ProtocolVersion.Current, Bind(lease), rev, lease, "QuitConfirm", ToJson(new { quitTicket.TicketId })));
        Assert.Equal(OperationOutcome.Committed, rQc.Receipt.Outcome);
        Assert.Equal("CLOSED_SIM", app.ParametersQuit.QuitLifecyclePhase);
        Assert.False(app.LeaseManager.TouchActiveLease(lease, nowMs));
        Assert.False(app.LeaseManager.IsValidActiveLease(lease, nowMs));

        // (c) True 3001ms silence still expires lease (both direct TouchActiveLease and ExecuteCommandAsync)
        nowMs = 21_000L;
        var hsQuiet = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-seq-quiet", null, null));
        Assert.True(hsQuiet.Accepted);
        string leaseQuiet = hsQuiet.LeaseId!;
        nowMs = 24_001L;
        Assert.False(app.LeaseManager.TouchActiveLease(leaseQuiet, nowMs));
        var rExpired = await app.ExecuteCommandAsync(new CommandEnvelope("tok-seq-exp", ProtocolVersion.Current, Bind(leaseQuiet), hsQuiet.CurrentSnapshotRevision, leaseQuiet, "SetLanguage", "{\"languageCode\":\"VI\"}"));
        Assert.Equal(OperationOutcome.Error, rExpired.Receipt.Outcome);
        Assert.Contains(IpcProtocolV1.InvalidLeaseCode, rExpired.ValidationErrors);
        Assert.False(app.LeaseManager.IsValidActiveLease(leaseQuiet, nowMs));
    }

    private sealed class ClockAdvancingTransport(CoreFakeTransport inner, Action onSend) : Pressbrake.Contracts.Transport.ITransport
    {
        public Task<Pressbrake.Contracts.Transport.TransportReceipt> SendCommandAsync(Pressbrake.Contracts.Transport.TransportCommand command, CancellationToken ct)
        {
            onSend();
            return inner.SendCommandAsync(command, ct);
        }

        public Task<Pressbrake.Contracts.Transport.TelemetryFrame> ReadTelemetryAsync(CancellationToken ct) => inner.ReadTelemetryAsync(ct);
    }

    private sealed class DuplexMemoryStream : Stream
    {
        private readonly MemoryStream _in = new();
        public MemoryStream ServerResponses { get; } = new();
        public void SetClientBytes(ReadOnlySpan<byte> bytes) { _in.SetLength(0); _in.Write(bytes); _in.Position = 0; }
        public async Task SetClientFrameAsync(IpcFrameEnvelope frame) { _in.SetLength(0); await IpcFrameCodec.WriteFrameAsync(_in, frame, CancellationToken.None); _in.Position = 0; }
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => ServerResponses.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _in.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => _in.ReadAsync(buffer, ct);
        public override void Write(byte[] buffer, int offset, int count) => ServerResponses.Write(buffer, offset, count);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default) => ServerResponses.WriteAsync(buffer, ct);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
