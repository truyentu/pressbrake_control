using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Fake;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class Smc606FakeTransportTests
{
    private int _tokCounter;
    private static SessionBinding Bind(long boot = 1, string profile = "Y1Y2", string machineId = "M01", string sessionId = "S1")
        => new(machineId, profile, sessionId, $"BOOT-{boot}");
    private TransportCommand Cmd(long seq, string op, string json = "{}", string? token = null, SessionBinding? binding = null)
        => new(seq, token ?? $"tok-{++_tokCounter}", binding ?? Bind(), op, json);

    [Fact]
    public async Task FullCycle_ProgressesDeterministicallyAndSeparatesAcceptedFromCompleted()
    {
        var sim = new Smc606FakeTransport();
        var ct = CancellationToken.None;
        Assert.Equal("SMC606_PEDAL_NOT_READY", (await sim.SendCommandAsync(Cmd(1, "StartCycle", """{"targetDepthMm":10,"returnMm":1}"""), ct)).RejectionCode);
        Assert.Equal(0, sim.GetControllerSnapshot().LastCmdSeq);

        Assert.True((await sim.SendCommandAsync(Cmd(1, "SetPedal", """{"pedal":"ReadyMid"}"""), ct)).Accepted);
        Assert.Equal(1, sim.GetControllerSnapshot().LastAckSeq);

        var startJson = """{"targetDepthMm":10.0,"backgaugeXMm":10.0,"backgaugeRMm":5.0,"z1Mm":15.0,"z2Mm":20.0,"returnMm":1.0}""";
        Assert.True((await sim.SendCommandAsync(Cmd(2, "StartCycle", startJson), ct)).Accepted);
        Assert.Equal((2L, 1L), (sim.GetControllerSnapshot().LastCmdSeq, sim.GetControllerSnapshot().LastAckSeq));

        var fPrep = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Preparing", false, 1L), (fPrep.CyclePhase, fPrep.StoppedEvidence, fPrep.Sequence));

        sim.AdvanceTime(100);
        var fPos = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Positioning", false, 10.0), (fPos.CyclePhase, fPos.StoppedEvidence, fPos.Axes[2].CommandMm));
        Assert.True(fPos.Axes[2].EncoderMm is > 0.0 and < 10.0);

        Assert.True((await sim.SendCommandAsync(Cmd(3, "Heartbeat"), ct)).Accepted);
        sim.AdvanceTime(380);
        var fHold = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Positioning", false, 20.0, 1L), (fHold.CyclePhase, fHold.StoppedEvidence, fHold.Axes[5].EncoderMm, sim.GetControllerSnapshot().LastAckSeq));

        Assert.True((await sim.SendCommandAsync(Cmd(4, "SetPedal", """{"pedal":"DownBend"}"""), ct)).Accepted);
        Assert.True((await sim.SendCommandAsync(Cmd(5, "Heartbeat"), ct)).Accepted);
        sim.AdvanceTime(100);
        var fBend = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Bending", false, 10.0, 1L), (fBend.CyclePhase, fBend.StoppedEvidence, fBend.Axes[0].CommandMm, sim.GetControllerSnapshot().LastAckSeq));
        Assert.True(fBend.Axes[0].EncoderMm is > 0.0 and < 10.0);

        sim.AdvanceTime(200);
        var fRet = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Returning", false, 1.0, 1L), (fRet.CyclePhase, fRet.StoppedEvidence, fRet.Axes[0].CommandMm, sim.GetControllerSnapshot().LastAckSeq));
        Assert.True(fRet.Axes[0].EncoderMm is > 1.0 and < 10.0);

        Assert.True((await sim.SendCommandAsync(Cmd(6, "Heartbeat"), ct)).Accepted);
        sim.AdvanceTime(150);
        var fDone = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Completed", true, 1.0, 1.0, 6L), (fDone.CyclePhase, fDone.StoppedEvidence, fDone.Axes[0].EncoderMm, fDone.Axes[1].EncoderMm, sim.GetControllerSnapshot().LastAckSeq));
        Assert.True(fDone.Sequence > fRet.Sequence);
    }

    [Fact]
    public async Task SingleYDualYAndUnmappedAxes_EnforceMappingAndForbidIndependentYJog()
    {
        var sim = new Smc606FakeTransport(new Smc606FakeOptions(profile: MachineProfileKind.SingleY, mappedOptionalAxes: ["X", "R"]));
        var ct = CancellationToken.None;
        var bindY = Bind(profile: "Y");

        var f0 = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(["Y1", "Y2", "X", "R", "Z1", "Z2"], f0.Axes.Select(a => a.AxisId).ToArray());
        foreach (var idx in new[] { 1, 4, 5 })
            Assert.Equal(((double?)null, (double?)null, "UNMAPPED"), (f0.Axes[idx].CommandMm, f0.Axes[idx].EncoderMm, f0.Axes[idx].Quality));
        Assert.Equal((0.0, "VALID_SIM"), (f0.Axes[0].EncoderMm, f0.Axes[0].Quality));

        Assert.Equal("SMC606_INDEPENDENT_Y_JOG_FORBIDDEN", (await sim.SendCommandAsync(Cmd(1, "JogAxis", """{"axis":"Y1","targetMm":5}""", binding: bindY), ct)).RejectionCode);
        Assert.Equal("SMC606_INDEPENDENT_Y_JOG_FORBIDDEN", (await sim.SendCommandAsync(Cmd(1, "JogAxis", """{"axis":"Y2","targetMm":5}""", binding: bindY), ct)).RejectionCode);

        var dualSim = new Smc606FakeTransport();
        Assert.Equal("SMC606_INDEPENDENT_Y_JOG_FORBIDDEN", (await dualSim.SendCommandAsync(Cmd(1, "JogAxis", """{"axis":"Y1","targetMm":5}"""), ct)).RejectionCode);
        Assert.Equal("SMC606_INDEPENDENT_Y_JOG_FORBIDDEN", (await dualSim.SendCommandAsync(Cmd(1, "JogAxis", """{"axis":"Y2","targetMm":5}"""), ct)).RejectionCode);

        await sim.SendCommandAsync(Cmd(1, "SetPedal", """{"pedal":"ReadyMid"}""", binding: bindY), ct);
        Assert.Equal("SMC606_AXIS_UNMAPPED", (await sim.SendCommandAsync(Cmd(2, "StartCycle", """{"targetDepthMm":5.0,"z1Mm":50.0}""", binding: bindY), ct)).RejectionCode);

        Assert.True((await sim.SendCommandAsync(Cmd(2, "JogAxis", """{"axis":"Y_GROUP","targetMm":5.0}""", binding: bindY), ct)).Accepted);
        Assert.Equal(1, sim.GetControllerSnapshot().LastAckSeq);

        sim.AdvanceTime(50);
        var fMoving = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Positioning", false, (double?)null), (fMoving.CyclePhase, fMoving.StoppedEvidence, fMoving.Axes[1].EncoderMm));

        sim.AdvanceTime(100);
        var fArrived = await sim.ReadTelemetryAsync(ct);
        Assert.Equal((true, 5.0, (double?)null, 2L), (fArrived.StoppedEvidence, fArrived.Axes[0].EncoderMm, fArrived.Axes[1].EncoderMm, sim.GetControllerSnapshot().LastAckSeq));
    }

    [Fact]
    public async Task SessionBindingRebootSequenceAndIdempotency_EnforceStrictProtocolGuards()
    {
        var sim = new Smc606FakeTransport();
        var ct = CancellationToken.None;
        Assert.Equal("SMC606_PROFILE_MISMATCH", (await sim.SendCommandAsync(Cmd(1, "Heartbeat", binding: Bind(profile: "Y")), ct)).RejectionCode);
        Assert.Equal("SMC606_SESSION_INVALID", (await sim.SendCommandAsync(Cmd(1, "Heartbeat", binding: Bind(sessionId: " ")), ct)).RejectionCode);

        var r1 = await sim.SendCommandAsync(Cmd(1, "Heartbeat", "{}", "dup-1"), ct);
        Assert.True(r1.Accepted);
        Assert.Equal(r1, await sim.SendCommandAsync(Cmd(1, "Heartbeat", "{}", "dup-1"), ct));
        Assert.Equal("SMC606_TOKEN_MISMATCH", (await sim.SendCommandAsync(Cmd(1, "RequestStop", "{}", "dup-1"), ct)).RejectionCode);
        Assert.Equal("SMC606_TOKEN_MISMATCH", (await sim.SendCommandAsync(Cmd(1, "Heartbeat", "{}", "dup-1", Bind(sessionId: "S2")), ct)).RejectionCode);
        Assert.Equal("SMC606_SEQUENCE_REJECTED", (await sim.SendCommandAsync(Cmd(1, "Heartbeat"), ct)).RejectionCode);
        Assert.Equal("SMC606_SEQUENCE_REJECTED", (await sim.SendCommandAsync(Cmd(0, "Heartbeat"), ct)).RejectionCode);

        sim.SimulateControllerReboot();
        var snap = sim.GetControllerSnapshot();
        Assert.Equal((2L, 0L, 0L, PedalState.Released), (snap.BootCounter, snap.LastCmdSeq, snap.LastAckSeq, snap.Pedal));

        var staleBoot = await sim.SendCommandAsync(Cmd(1, "Heartbeat", binding: Bind(boot: 1)), ct);
        Assert.Equal(("SMC606_BOOT_COUNTER_MISMATCH", 2L), (staleBoot.RejectionCode, staleBoot.BootCounter));
        Assert.True((await sim.SendCommandAsync(Cmd(1, "Heartbeat", "{}", "dup-1", Bind(boot: 2)), ct)).Accepted);
    }

    [Fact]
    public async Task WatchdogTimeoutAndTimeStepInvariance_MatchAcrossSingleAndSplitSteps()
    {
        var ct = CancellationToken.None;

        var shortOneStep = new Smc606FakeTransport();
        var shortSplit = new Smc606FakeTransport();
        foreach (var s in new[] { shortOneStep, shortSplit })
        {
            await s.SendCommandAsync(Cmd(1, "SetPedal", """{"pedal":"DownBend"}"""), ct);
            await s.SendCommandAsync(Cmd(2, "StartCycle", """{"targetDepthMm":5.0,"returnMm":0.0}"""), ct);
        }
        shortOneStep.AdvanceTime(600);
        shortSplit.AdvanceTime(300);
        shortSplit.AdvanceTime(300);
        var fShort1 = await shortOneStep.ReadTelemetryAsync(ct);
        var fShort2 = await shortSplit.ReadTelemetryAsync(ct);
        Assert.Equal(("Completed", true, false), (fShort1.CyclePhase, fShort1.StoppedEvidence, shortOneStep.GetControllerSnapshot().SafetyStoLatched));
        Assert.Equal((fShort2.CyclePhase, fShort2.Axes[0].EncoderMm, shortSplit.CurrentMonoMs), (fShort1.CyclePhase, fShort1.Axes[0].EncoderMm, shortOneStep.CurrentMonoMs));

        var sim = new Smc606FakeTransport();
        var simFine = new Smc606FakeTransport();
        foreach (var s in new[] { sim, simFine })
        {
            await s.SendCommandAsync(Cmd(1, "SetPedal", """{"pedal":"DownBend"}"""), ct);
            await s.SendCommandAsync(Cmd(2, "StartCycle", """{"targetDepthMm":40.0,"returnMm":0.0}"""), ct);
        }
        sim.AdvanceTime(550);
        for (var i = 0; i < 11; i++) simFine.AdvanceTime(50);

        var snapFault = sim.GetControllerSnapshot();
        Assert.Equal((false, true), (snapFault.HeartbeatHealthy, snapFault.SafetyStoLatched));
        Assert.Contains("SMC606_HEARTBEAT_TIMEOUT", snapFault.ActiveFaultCodes);
        var fDecel = await sim.ReadTelemetryAsync(ct);
        var fFine = await simFine.ReadTelemetryAsync(ct);
        Assert.Equal(("FaultStopped", false), (fDecel.CyclePhase, fDecel.StoppedEvidence));
        Assert.True(fDecel.Axes[0].EncoderMm > 0.0);
        Assert.Equal(fFine.Axes[0].EncoderMm!.Value, fDecel.Axes[0].EncoderMm!.Value, 9);

        sim.AdvanceTime(120);
        Assert.True((await sim.ReadTelemetryAsync(ct)).StoppedEvidence);
        await sim.SendCommandAsync(Cmd(3, "Heartbeat"), ct);
        Assert.Equal("SMC606_STO_LATCHED", (await sim.SendCommandAsync(Cmd(4, "StartCycle", """{"targetDepthMm":5.0,"returnMm":0.0}"""), ct)).RejectionCode);
    }

    [Fact]
    public async Task DualBeamSkewAndResetFaults_EnforceThresholdAndResetPreconditions()
    {
        var sim = new Smc606FakeTransport();
        var ct = CancellationToken.None;
        sim.InjectEncoderOffset("Y2", 0.65);
        var snapSkew = sim.GetControllerSnapshot();
        Assert.True(snapSkew.SafetyStoLatched);
        Assert.Equal(0.65, snapSkew.Y1Y2SkewMm, 6);
        Assert.Contains("SMC606_Y1_Y2_SKEW_FAULT", snapSkew.ActiveFaultCodes);
        var fSkew = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("FaultStopped", 0.0), (fSkew.CyclePhase, fSkew.Axes[1].CommandMm));
        Assert.Equal(0.65, fSkew.Axes[1].EncoderMm!.Value, 6);

        Assert.Equal("SMC606_RESET_PRECONDITION_FAILED", (await sim.SendCommandAsync(Cmd(1, "ResetFaults"), ct)).RejectionCode);
        sim.InjectEncoderOffset("Y2", 0.10);
        await sim.SendCommandAsync(Cmd(1, "SetPedal", """{"pedal":"ReadyMid"}"""), ct);
        Assert.Equal("SMC606_RESET_PRECONDITION_FAILED", (await sim.SendCommandAsync(Cmd(2, "ResetFaults"), ct)).RejectionCode);

        await sim.SendCommandAsync(Cmd(2, "SetPedal", """{"pedal":"Released"}"""), ct);
        Assert.True((await sim.SendCommandAsync(Cmd(3, "ResetFaults"), ct)).Accepted);
        var snapClean = sim.GetControllerSnapshot();
        Assert.Equal((false, true, 0), (snapClean.SafetyStoLatched, snapClean.HeartbeatHealthy, snapClean.ActiveFaultCodes.Count));
        Assert.Equal("Idle", (await sim.ReadTelemetryAsync(ct)).CyclePhase);
    }

    [Fact]
    public async Task PedalReleaseEmergencyStopAndRequestStop_RequireDecelerationBeforeStopped()
    {
        var sim = new Smc606FakeTransport();
        var ct = CancellationToken.None;
        await sim.SendCommandAsync(Cmd(1, "SetPedal", """{"pedal":"DownBend"}"""), ct);
        await sim.SendCommandAsync(Cmd(2, "StartCycle", """{"targetDepthMm":20.0,"returnMm":0.0}"""), ct);
        sim.AdvanceTime(100);
        Assert.Equal("Bending", (await sim.ReadTelemetryAsync(ct)).CyclePhase);

        await sim.SendCommandAsync(Cmd(3, "SetPedal", """{"pedal":"Released"}"""), ct);
        var fStopReq = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("StopRequested", false), (fStopReq.CyclePhase, fStopReq.StoppedEvidence));
        sim.AdvanceTime(60);
        Assert.False((await sim.ReadTelemetryAsync(ct)).StoppedEvidence);
        sim.AdvanceTime(60);
        var fStopped = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Stopped", true, 3L), (fStopped.CyclePhase, fStopped.StoppedEvidence, sim.GetControllerSnapshot().LastAckSeq));

        await sim.SendCommandAsync(Cmd(4, "JogAxis", """{"axis":"X","targetMm":20.0}"""), ct);
        sim.AdvanceTime(50);
        await sim.SendCommandAsync(Cmd(5, "RequestStop"), ct);
        Assert.Equal("StopRequested", (await sim.ReadTelemetryAsync(ct)).CyclePhase);
        sim.AdvanceTime(120);
        Assert.Equal("Stopped", (await sim.ReadTelemetryAsync(ct)).CyclePhase);

        await sim.SendCommandAsync(Cmd(6, "JogAxis", """{"axis":"R","targetMm":15.0}"""), ct);
        sim.AdvanceTime(40);
        await sim.SendCommandAsync(Cmd(7, "SetPedal", """{"pedal":"EmergencyStop"}"""), ct);
        var snapEstop = sim.GetControllerSnapshot();
        Assert.Equal((PedalState.EmergencyStop, true), (snapEstop.Pedal, snapEstop.SafetyStoLatched));
        Assert.Contains("SMC606_PEDAL_EMERGENCY_STOP", snapEstop.ActiveFaultCodes);
        Assert.Equal("FaultStopped", (await sim.ReadTelemetryAsync(ct)).CyclePhase);
    }

    [Fact]
    public async Task SimulateLinkDrop_ThrowsOnIoAndPreservesEncoderPositionsOnReconnect()
    {
        var sim = new Smc606FakeTransport();
        var ct = CancellationToken.None;
        await sim.SendCommandAsync(Cmd(1, "JogAxis", """{"axis":"X","targetMm":8.0}"""), ct);
        sim.AdvanceTime(200);
        Assert.Equal(8.0, (await sim.ReadTelemetryAsync(ct)).Axes[2].EncoderMm);

        sim.SimulateLinkDrop(true);
        Assert.Equal("SMC606_FAKE_LINK_DISCONNECTED", (await Assert.ThrowsAsync<InvalidOperationException>(() => sim.SendCommandAsync(Cmd(2, "Heartbeat"), ct))).Message);
        Assert.Equal("SMC606_FAKE_LINK_DISCONNECTED", (await Assert.ThrowsAsync<InvalidOperationException>(() => sim.ReadTelemetryAsync(ct))).Message);
        sim.SimulateLinkDrop(false);
        Assert.Equal(8.0, (await sim.ReadTelemetryAsync(ct)).Axes[2].EncoderMm);
    }

    [Fact]
    public async Task OptionsValidationOverflowEvictionAndParallelThreads_BehaveDeterministically()
    {
        Assert.Equal(new Smc606FakeOptions(mappedOptionalAxes: ["X", "R"]), new Smc606FakeOptions(mappedOptionalAxes: ["X", "R"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Smc606FakeOptions(initialBootCounter: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Smc606FakeOptions(watchdogTimeoutMs: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Smc606FakeOptions(maxY1Y2SkewMm: double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Smc606FakeOptions(axisSpeedMmPerSec: -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Smc606FakeOptions(stopDecelMs: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Smc606FakeOptions(profile: MachineProfileKind.Unknown));

        var sim = new Smc606FakeTransport();
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.AdvanceTime(-1));
        sim.AdvanceTime(10);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.AdvanceTime(long.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.InjectEncoderOffset("Y2", double.PositiveInfinity));
        Assert.Equal("SMC606_UNKNOWN_OPERATION", (await sim.SendCommandAsync(Cmd(1, "UnknownOp"), CancellationToken.None)).RejectionCode);

        for (var seq = 1; seq <= 4105; seq++)
            Assert.True((await sim.SendCommandAsync(new TransportCommand(seq, $"ev-{seq}", Bind(), "Heartbeat", "{}"), CancellationToken.None)).Accepted);
        Assert.Equal("SMC606_SEQUENCE_REJECTED", (await sim.SendCommandAsync(new TransportCommand(1, "ev-1", Bind(), "Heartbeat", "{}"), CancellationToken.None)).RejectionCode);
        Assert.True((await sim.SendCommandAsync(new TransportCommand(4105, "ev-4105", Bind(), "Heartbeat", "{}"), CancellationToken.None)).Accepted);

        var frames = await Task.WhenAll(Enumerable.Range(0, 24).Select(i => Task.Run(async () =>
        {
            if (i % 3 == 0) sim.AdvanceTime(1);
            _ = sim.GetControllerSnapshot();
            return await sim.ReadTelemetryAsync(CancellationToken.None);
        })));
        Assert.Equal(24, frames.Select(f => f.Sequence).Distinct().Count());
    }
}
