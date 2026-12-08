using System.IO.Pipes;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class IpcClientAndMockServerTests
{
    private static PartProgramDto SamplePart(string partId = "PART-01", double angleDeg = 90.0) => new(
        partId, "Demo Bracket", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", true,
        [new(1, angleDeg, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 120.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);
    private static string Json<T>(T value) => JsonSerializer.Serialize(value, ContractJson.DefaultOptions);
    private static async Task<CommandResult> SendRawAsync(Stream pipe, CommandEnvelope env, long seq = 99) { await MockIpcServer.WriteFrameAsync(pipe, new(IpcFrameKind.CommandEnvelope, seq, Json(env))); return JsonSerializer.Deserialize<CommandResult>((await MockIpcServer.ReadFrameAsync(pipe))!.PayloadJson, ContractJson.DefaultOptions)!; }

    [Fact]
    public void Debt05_EmptyOrWhitespaceClientInstanceId_RejectedInAnchorAndMockHandler()
    {
        foreach (var bad in new string?[] { null, string.Empty, "   ", "\t\n" })
        {
            Assert.ThrowsAny<ArgumentException>(() => HmiContractAnchor.CreateInitialHandshake(bad!));
            var res = MockHandshakeHandler.Handle(new HandshakeRequest(ProtocolVersion.Current, bad!, null, null));
            Assert.False(res.Accepted); Assert.Equal("INVALID_CLIENT_INSTANCE_ID", res.RejectionCode); Assert.Null(res.LeaseId);
        }
    }

    [Fact]
    public async Task NamedPipe_HandshakeAndLease_EnforcesSingleActiveLeaseAndTakeoverAfterTimeout()
    {
        long nowMs = 1_000; string pipeName = $"pb-hmi-lease-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs);
        server.Start();
        await using var client1 = new LocalIpcClient("hmi-kiosk-01", pipeName: pipeName, monoClockMs: () => nowMs);
        await using var client2 = new LocalIpcClient("hmi-kiosk-02", pipeName: pipeName, monoClockMs: () => nowMs);
        int c1Changes = 0; client1.StateChanged += () => Interlocked.Increment(ref c1Changes);
        Assert.True((await client1.ConnectAndHandshakeAsync()).Accepted);
        Assert.False(client1.IsCoreDisconnected); Assert.Null(client1.BannerCode);
        Assert.Contains(client1.LatestSnapshot!.Materials, m => m.MaterialId == "MAT-S235-3MM");
        Assert.Contains(client1.LatestSnapshot.Punches, p => p.PunchId == "PUNCH-STD-86");
        Assert.Contains(client1.LatestSnapshot.Dies, d => d.DieId == "DIE-V24-88");
        nowMs = 2_500; var hs2Busy = await client2.ConnectAndHandshakeAsync();
        Assert.False(hs2Busy.Accepted); Assert.Equal(IpcProtocolV1.ActiveLeaseBusyCode, hs2Busy.RejectionCode); Assert.True(client2.IsCoreDisconnected);
        Assert.True(await client1.SendHeartbeatTickAsync(nowMs));
        nowMs = 5_400; Assert.False((await client2.ConnectAndHandshakeAsync()).Accepted);
        nowMs = 5_501; Assert.True((await client2.ConnectAndHandshakeAsync()).Accepted); Assert.False(client2.IsCoreDisconnected);
        int beforeStale = Volatile.Read(ref c1Changes);
        Assert.False(await client1.SendHeartbeatTickAsync(5_502));
        Assert.True(client1.IsCoreDisconnected); Assert.Equal(IpcProtocolV1.CoreDisconnectedCode, client1.BannerCode); Assert.True(Volatile.Read(ref c1Changes) > beforeStale);
    }

    [Fact]
    public async Task OperationalCommands_SavePart_FivePhaseCycle_Correction_Catalog_CasAndDigest()
    {
        long nowMs = 10_000; string pipeName = $"pb-hmi-ops-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-ops-01", pipeName: pipeName, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        var saveRes = await client.SendCommandAsync("SavePart", Json(SamplePart()), explicitToken: "tok-save-1");
        Assert.Equal(OperationOutcome.Committed, saveRes.Receipt.Outcome);
        var calc = client.LatestSnapshot!.Parts[0].Bends[0].Calculation!;
        Assert.Equal(CalculationStatus.CalculatedSim, calc.Status); Assert.Null(calc.CrowningMm);
        Assert.Equal(ForceAdvisoryDto.RequiredBadge, calc.ForceAdvisory!.Badge);
        Assert.Equal(RenderSceneDto.RequiredCollisionBadge, client.LatestSnapshot.CurrentScene!.CollisionBadge);
        foreach (var role in new[] { "UPPER_BEAM", "PUNCH", "SHEET", "DIE", "LOWER_BED", "BACKGAUGE_FINGER" }) { Assert.Contains(client.LatestSnapshot.CurrentScene.Polygons2D, p => p.Role == role); Assert.Contains(client.LatestSnapshot.CurrentScene.Meshes3D, m => m.Role == role); }

        var binding = new SessionBinding("PB-MOCK-01", "Y1Y2", client.LeaseId!, client.CurrentBootId!);
        using var rawPipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await rawPipe.ConnectAsync();
        Assert.Equal(saveRes.Receipt, (await SendRawAsync(rawPipe, new("tok-save-1", ProtocolVersion.Current, binding, 1, client.LeaseId!, "SavePart", Json(SamplePart())))).Receipt);
        var badDigest = await SendRawAsync(rawPipe, new("tok-save-1", ProtocolVersion.Current, binding, 1, client.LeaseId!, "SavePart", Json(SamplePart("PART-DIFF"))));
        Assert.Equal(OperationOutcome.Error, badDigest.Receipt.Outcome); Assert.Contains(IpcProtocolV1.TokenDigestMismatchCode, badDigest.ValidationErrors);

        Assert.Contains("SMC606_INDEPENDENT_Y_JOG_FORBIDDEN", (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"JogAxis\",\"ParametersJson\":\"{\\\"axis\\\":\\\"Y1\\\",\\\"targetMm\\\":95}\"}")).ValidationErrors);
        Assert.Contains("SMC606_INVALID_PARAMETERS", (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"JogAxis\",\"ParametersJson\":\"{\\\"axis\\\":\\\"Y\\\",\\\"targetMm\\\":\\\"bad\\\"}\"}")).ValidationErrors);
        Assert.Contains("SMC606_INVALID_PARAMETERS", (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"JogAxis\",\"ParametersJson\":\"{\\\"axis\\\":\\\"Y_GROUP\\\",\\\"targetMm\\\":98}\"}")).ValidationErrors);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"JogAxis\",\"ParametersJson\":\"{\\\"axis\\\":\\\"Y\\\",\\\"targetMm\\\":98.5}\"}")).Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"SetPedal\",\"ParametersJson\":\"{\\\"pedal\\\":\\\"DownBend\\\"}\"}")).Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"StartCycle\",\"ParametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.Equal("Preparing", client.LatestSnapshot!.LatestTelemetry!.CyclePhase);
        foreach (var ph in new[] { "Positioning", "Bending", "Returning", "Completed" }) { Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"Heartbeat\",\"ParametersJson\":\"{}\"}")).Receipt.Outcome); Assert.Equal(ph, client.LatestSnapshot!.LatestTelemetry!.CyclePhase); }
        Assert.Equal(1, client.LatestSnapshot!.Statistics!.LifetimeBends);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"StartCycle\",\"ParametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"RequestStop\",\"ParametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.Equal("StopRequested", client.LatestSnapshot!.LatestTelemetry!.CyclePhase);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"Heartbeat\",\"ParametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.Equal("Stopped", client.LatestSnapshot!.LatestTelemetry!.CyclePhase);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"SetPedal\",\"ParametersJson\":\"{\\\"pedal\\\":\\\"EmergencyStop\\\"}\"}")).Receipt.Outcome);
        Assert.Equal("Faulted", client.LatestSnapshot!.LatestTelemetry!.CyclePhase);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("AcknowledgeMessage", Json(new { MessageId = client.LatestSnapshot.Messages[0].MessageId }))).Receipt.Outcome);
        Assert.False(client.LatestSnapshot!.MachineReady);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"Operation\":\"ResetFaults\",\"ParametersJson\":\"{}\"}")).Receipt.Outcome);

        double appliedDepth = client.LatestSnapshot!.Parts[0].Bends[0].Calculation!.PenetrationDepthMm!.Value;
        Assert.Contains("STALE_OBSERVED_APPLIED_DEPTH", (await client.SendCommandAsync("ApplyAngleCorrection", Json(new { PartId = "PART-01", BendIndex = 1, ObservationId = "obs-stale", MeasuredAngleDeg = 91.5, MeasuredLocation = "CENTER", ObservedAppliedDepthMm = appliedDepth + 0.5 }))).ValidationErrors);
        Assert.Contains("SINGLE_SIDE_TILT_FORBIDDEN", (await client.SendCommandAsync("ApplyAngleCorrection", Json(new { PartId = "PART-01", BendIndex = 1, ObservationId = "obs-side", MeasuredAngleDeg = 91.5, MeasuredLocation = "LEFT_Y1", ObservedAppliedDepthMm = appliedDepth }))).ValidationErrors);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("ApplyAngleCorrection", Json(new { PartId = "PART-01", BendIndex = 1, ObservationId = "obs-001", MeasuredAngleDeg = 91.5, MeasuredLocation = "CENTER", ObservedAppliedDepthMm = appliedDepth }))).Receipt.Outcome);
        Assert.Equal(-1.5, client.LatestSnapshot!.Parts[0].Bends[0].AngleCorrectionDeg);
        Assert.Single(server.FlywheelRecords);
        Assert.Contains("DUPLICATE_OBSERVATION_ID", (await client.SendCommandAsync("ApplyAngleCorrection", Json(new { PartId = "PART-01", BendIndex = 1, ObservationId = "obs-001", MeasuredAngleDeg = 91.5, MeasuredLocation = "CENTER", ObservedAppliedDepthMm = client.LatestSnapshot!.Parts[0].Bends[0].Calculation!.PenetrationDepthMm!.Value }))).ValidationErrors);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("ApplyDualAngleCorrection", Json(new { PartId = "PART-01", BendIndex = 1, ObservationId = "obs-dual-1", MeasuredAngleLeftDeg = 91.0, MeasuredAngleRightDeg = 90.5, ObservedAppliedDepthMm = client.LatestSnapshot!.Parts[0].Bends[0].Calculation!.PenetrationDepthMm!.Value }))).Receipt.Outcome);

        foreach (var (act, body) in new (string, string)[]
        {
            ("CopyAngleCorrection", Json(new { PartId = "PART-01", SourceBendIndex = 1, TargetBendIndices = new[] { 2 } })), ("ResetAngleCorrection", Json(new { PartId = "PART-01", BendIndex = 1 })),
            ("ExpandStepBend", Json(new { PartId = "PART-01", BendIndex = 2, RadiusMm = 25.0, StepCount = 99 })), ("SetLanguage", "{\"LanguageCode\":\"EN\"}"), ("SetOperatingMode", "{\"Mode\":\"SEMI\"}"),
            ("SavePunch", Json(new PunchDto("PUNCH-ALT", "Alt Punch", 1, 120.0, 1.2, 86.0, 45.0, true, "CUSTOM"))), ("ReplacePunch", Json(new { SourcePunchId = "PUNCH-STD-86", TargetPunchId = "PUNCH-ALT", PartId = "PART-01" })),
            ("SaveDie", Json(new DieDto("DIE-ALT", "Alt Die", 1, 16.0, 60.0, 2.0, 88.0, 70.0, true, "CUSTOM"))), ("ReplaceDie", Json(new { SourceDieId = "DIE-V24-88", TargetDieId = "DIE-ALT", PartId = "PART-01" })),
            ("SaveMaterial", Json(new MaterialDto("MAT-CUSTOM-1", "Custom Steel", 1, 450.0, 210.0, 0.44, true, "CUSTOM"))), ("DeletePart", "{\"PartId\":\"PART-01\"}")
        }) Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync(act, body)).Receipt.Outcome);

        var casRes = await SendRawAsync(rawPipe, new("tok-cas-conflict", ProtocolVersion.Current, binding, client.CurrentSnapshotRevision - 1, client.LeaseId!, "SetLanguage", "{\"LanguageCode\":\"VI\"}"));
        Assert.Equal(OperationOutcome.NotCommitted, casRes.Receipt.Outcome); Assert.Contains(IpcProtocolV1.RevisionConflictCode, casRes.ValidationErrors);
        string singleYPipe = $"pb-hmi-singley-{Guid.NewGuid():N}";
        await using var singleYServer = new MockIpcServer("PB-SINGLE-01", MachineProfileKind.SingleY, pipeName: singleYPipe, monoClockMs: () => nowMs);
        singleYServer.Start();
        await using var singleYClient = new LocalIpcClient("hmi-single-01", pipeName: singleYPipe, monoClockMs: () => nowMs);
        Assert.True((await singleYClient.ConnectAndHandshakeAsync()).Accepted);
        Assert.Contains(singleYClient.LatestSnapshot!.LatestTelemetry!.Axes, a => a.AxisId == "Y2" && a.Quality == "UNMAPPED");
    }

    [Fact]
    public async Task DisconnectAndReconnect_BlocksCommandsWhileDisconnected_AndReconcilesUnknownTokens()
    {
        long nowMs = 1_000; string pipeName = $"pb-hmi-reconcile-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-rec-01", pipeName: pipeName, requestTimeoutMs: 2_000, monoClockMs: () => nowMs);
        Assert.Contains(IpcProtocolV1.CoreDisconnectedCode, (await client.SendCommandAsync("SetLanguage", "{\"LanguageCode\":\"EN\"}")).ValidationErrors);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        client.StartHeartbeatLoop(50); await Task.Delay(80); await client.StopHeartbeatLoopAsync();

        server.SimulateUnknownNextCommand = true;
        Assert.Equal(OperationOutcome.Unknown, (await client.SendCommandAsync("SetOperatingMode", "{\"Mode\":\"MANUAL\"}", explicitToken: "tok-srv-unknown")).Receipt.Outcome);
        Assert.Contains("tok-srv-unknown", client.PendingUnknownTokens);

        await using var freshClient = new LocalIpcClient("hmi-rec-01", pipeName: pipeName, requestTimeoutMs: 2_000, monoClockMs: () => nowMs);
        Assert.True((await freshClient.ConnectAndHandshakeAsync()).Accepted);
        Assert.Empty(freshClient.PendingUnknownTokens); Assert.Equal(OperationOutcome.NotCommitted, freshClient.ReconciledOperations["tok-srv-unknown"].Outcome);

        await Assert.ThrowsAnyAsync<Exception>(() => client.InspectOperationAsync("tok-srv-unknown"));
        Assert.Contains("tok-srv-unknown", client.PendingUnknownTokens); Assert.False(client.ReconciledOperations.ContainsKey("tok-srv-unknown"));
        Assert.True(client.IsCoreDisconnected); Assert.Equal(IpcProtocolV1.CoreDisconnectedCode, client.BannerCode);

        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal(server.CurrentBootId, server.LastHandshakeRequest!.LastSeenBootId);
        Assert.Equal(1L, server.LastHandshakeRequest.LastSeenSnapshotRevision);
        Assert.Empty(client.PendingUnknownTokens); Assert.Equal(OperationOutcome.NotCommitted, client.ReconciledOperations["tok-srv-unknown"].Outcome);

        server.DropAfterNextCommit = true;
        var midDrop = await client.SendCommandAsync("SetLanguage", "{\"LanguageCode\":\"EN\"}", explicitToken: "tok-drop-after-commit");
        Assert.Equal(OperationOutcome.Unknown, midDrop.Receipt.Outcome);
        Assert.True(client.IsCoreDisconnected); Assert.Equal(IpcProtocolV1.CoreDisconnectedCode, client.BannerCode);
        Assert.Contains("tok-drop-after-commit", client.PendingUnknownTokens);
        Assert.Equal(OperationOutcome.Error, (await client.SendCommandAsync("SetOperatingMode", "{\"Mode\":\"SEMI\"}")).Receipt.Outcome);

        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.False(client.IsCoreDisconnected); Assert.Empty(client.PendingUnknownTokens);
        Assert.Equal(OperationOutcome.Committed, client.ReconciledOperations["tok-drop-after-commit"].Outcome);
        Assert.Equal("EN", client.LatestSnapshot!.LanguageCode);

        nowMs = 4_001;
        var staleWindowCmd = await client.SendCommandAsync("SetOperatingMode", "{\"Mode\":\"AUTO\"}");
        Assert.Equal(OperationOutcome.Error, staleWindowCmd.Receipt.Outcome); Assert.Contains(IpcProtocolV1.CoreDisconnectedCode, staleWindowCmd.ValidationErrors);
        Assert.True(client.IsCoreDisconnected); Assert.Empty(client.PendingUnknownTokens);

        await using var fastClient = new LocalIpcClient("hmi-rec-01", pipeName: pipeName, requestTimeoutMs: 300, monoClockMs: () => nowMs);
        Assert.True((await fastClient.ConnectAndHandshakeAsync()).Accepted);
        server.FreezeHeartbeat = true; nowMs = 4_500;
        Assert.False(await fastClient.SendHeartbeatTickAsync(nowMs));
        Assert.True(fastClient.IsCoreDisconnected); Assert.Equal(IpcProtocolV1.CoreDisconnectedCode, fastClient.BannerCode);
    }

    [Fact]
    public async Task SequentialStream_SlowCommandDuringActiveHeartbeatLoop_RenewsLeaseWithoutFalseDisconnect()
    {
        string pipeName = $"pb-hmi-seq-hb-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-SEQ", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: null)
        {
            SimulatedCommandDelayMs = 2_300
        };
        server.Start();

        await using var client = new LocalIpcClient("hmi-seq-01", pipeName: pipeName, requestTimeoutMs: 10_000, monoClockMs: null);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        client.StartHeartbeatLoop(200);

        var cmd1Task = client.SendCommandAsync("SetLanguage", "{\"LanguageCode\":\"EN\"}");
        await Task.Delay(25);
        var cmd2Task = client.SendCommandAsync("SetLanguage", "{\"LanguageCode\":\"VI\"}");
        var cmd1 = await cmd1Task;
        var cmd2 = await cmd2Task;

        server.SimulatedCommandDelayMs = 500;
        var cmd3Task = client.SendCommandAsync("SetOperatingMode", "{\"Mode\":\"SEMI\"}");
        await Task.Delay(250);
        await client.StopHeartbeatLoopAsync();
        var cmd3 = await cmd3Task;

        Assert.Equal(OperationOutcome.Committed, cmd1.Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, cmd2.Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, cmd3.Receipt.Outcome);
        Assert.False(client.IsCoreDisconnected);
        Assert.Null(client.BannerCode);

        for (int i = 0; i < 8; i++)
        {
            client.StartHeartbeatLoop(5);
            await Task.Delay(6);
            await client.StopHeartbeatLoopAsync();
            Assert.False(client.IsCoreDisconnected);
        }

        server.SimulatedCommandDelayMs = 2_300;
        var cmd4 = await client.SendCommandAsync("SetLanguage", "{\"LanguageCode\":\"EN\"}");
        Assert.Equal(OperationOutcome.Committed, cmd4.Receipt.Outcome);
        await Task.Delay(900); // 3200ms after cmd4 started, 900ms after cmd4 completed (with heartbeat loop stopped)
        Assert.True(await client.SendHeartbeatTickAsync(Environment.TickCount64));
    }

    [Fact]
    public async Task OversizedOrCorruptedFrame_RejectedFailClosed()
    {
        foreach (byte[] badPayload in new[] { BitConverter.GetBytes(IpcProtocolV1.MaxFrameBytes + 1), BitConverter.GetBytes(0), BitConverter.GetBytes(-42), [4, 0, 0, 0, 0xFF, 0xFE, 0xFD, 0xFC], [5, 0, 0, 0, (byte)'{', (byte)'b', (byte)'a', (byte)'d', (byte)'!'] })
        {
            await using var client = new LocalIpcClient("hmi-bad-frame", customConnector: _ => Task.FromResult<Stream>(new DuplexFakeStream(badPayload)), requestTimeoutMs: 500);
            await Assert.ThrowsAnyAsync<Exception>(() => client.ConnectAndHandshakeAsync());
            Assert.True(client.IsCoreDisconnected); Assert.Equal(IpcProtocolV1.CoreDisconnectedCode, client.BannerCode);
        }
        await using var server = new MockIpcServer();
        Assert.Null(await Record.ExceptionAsync(() => server.HandleStreamSessionAsync(new MemoryStream([0xFF, 0xFF, 0xFF, 0x0F]))));
    }

    private sealed class DuplexFakeStream(byte[] readBytes) : Stream
    {
        private readonly MemoryStream _read = new(readBytes), _write = new();
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => _write.Flush();
        public override int Read(byte[] b, int o, int c) => _read.Read(b, o, c);
        public override ValueTask<int> ReadAsync(Memory<byte> b, CancellationToken ct = default) => _read.ReadAsync(b, ct);
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => _write.Write(b, o, c);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> b, CancellationToken ct = default) => _write.WriteAsync(b, ct);
    }
}
