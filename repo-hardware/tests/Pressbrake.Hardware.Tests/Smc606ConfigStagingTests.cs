using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Fake;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class Smc606ConfigStagingTests
{
    private int _tokCounter;

    private static SessionBinding Bind(long boot = 1, string profile = "Y1Y2", string machineId = "M01", string sessionId = "S1")
        => new(machineId, profile, sessionId, $"BOOT-{boot}");

    private TransportCommand Cmd(long seq, string op, string json = "{}", string? token = null, SessionBinding? binding = null)
        => new(seq, token ?? $"cfg-tok-{++_tokCounter}", binding ?? Bind(), op, json);

    private static string ToJson(Smc606PlcConfigEnvelopeDto env)
        => JsonSerializer.Serialize(env, ContractJson.DefaultOptions);

    private static Smc606PlcConfigEnvelopeDto MakeEnv(
        long rev, bool rehome = false, RamTopologyKind topo = RamTopologyKind.DualScrewY1Y2,
        double skewMm = 0.80, int[]? regs = null)
    {
        var r = regs ?? [10000, 1, 800, 500];
        return new(rev, Smc606ConfigStagingSimulator.ComputeCrc32(r), rehome, topo, YFeedbackModeKind.WithLinearScale, true, skewMm, r);
    }

    [Fact]
    public async Task SyncMachineSettings_ValidCrc32WhenStopped_CommitsToRetainAndSurvivesReboot()
    {
        var ct = CancellationToken.None;
        var sim = new Smc606FakeTransport();

        Assert.Equal(0x9BE3E0A3u, Smc606ConfigStagingSimulator.ComputeCrc32([0x34333231]));
        var bootRb = sim.GetPlcConfigReadback();
        Assert.Equal((1L, 0u, true, "DEFAULT_BOOT"), (bootRb.ActiveConfigRevision, bootRb.ActiveCrc32, bootRb.IsHomed, bootRb.SyncState));

        var hotEnv = MakeEnv(2, rehome: false, skewMm: 0.75);
        var hotJson = ToJson(hotEnv);
        var rHot = await sim.SendCommandAsync(Cmd(1, "SyncMachineSettings", hotJson, token: "idem-hot"), ct);
        Assert.True(rHot.Accepted);
        Assert.Equal(rHot, await sim.SendCommandAsync(Cmd(1, "SyncMachineSettings", hotJson, token: "idem-hot"), ct));
        Assert.Equal("SMC606_TOKEN_MISMATCH", (await sim.SendCommandAsync(Cmd(1, "SyncMachineSettings", "{}", token: "idem-hot"), ct)).RejectionCode);

        sim.SimulateControllerReboot();
        Assert.Equal(new Smc606PlcConfigReadbackDto(2L, hotEnv.ExpectedCrc32, true, "RETAIN_VERIFIED"), sim.GetPlcConfigReadback());

        var rehomeEnv = MakeEnv(3, rehome: true, skewMm: 0.90, regs: [83125, 12, 1000, 1500, -250]);
        Assert.True((await sim.SendCommandAsync(Cmd(1, "SyncMachineSettings", ToJson(rehomeEnv), binding: Bind(boot: 2)), ct)).Accepted);

        sim.SimulateControllerReboot();
        Assert.Equal(new Smc606PlcConfigReadbackDto(3L, rehomeEnv.ExpectedCrc32, false, "RETAIN_VERIFIED"), sim.GetPlcConfigReadback());

        Assert.True((await sim.SendCommandAsync(Cmd(1, "HomeAllAxes", "{}", binding: Bind(boot: 3)), ct)).Accepted);
        Assert.True(sim.GetPlcConfigReadback().IsHomed);
    }

    [Fact]
    public async Task SyncMachineSettings_BadCrc32_RejectsWithoutMutatingActiveRetain()
    {
        var ct = CancellationToken.None;
        var sim = new Smc606FakeTransport();
        var goodEnv = MakeEnv(4, skewMm: 0.60, regs: [5000, 1, 250]);
        Assert.True((await sim.SendCommandAsync(Cmd(1, "SyncMachineSettings", ToJson(goodEnv)), ct)).Accepted);
        var baselineRb = sim.GetPlcConfigReadback();

        var badCrcEnv = goodEnv with { ConfigRevision = 5, ExpectedCrc32 = goodEnv.ExpectedCrc32 ^ 0xFFu, RehomeRequired = true };
        var rBadCrc = await sim.SendCommandAsync(Cmd(2, "SyncMachineSettings", ToJson(badCrcEnv)), ct);
        Assert.Equal((false, "SMC606_CFG_CRC32_MISMATCH"), (rBadCrc.Accepted, rBadCrc.RejectionCode));
        Assert.Equal(baselineRb, sim.GetPlcConfigReadback());

        Assert.Equal("SMC606_CFG_PAYLOAD_INVALID", (await sim.SendCommandAsync(Cmd(2, "SyncMachineSettings", "{not-valid-json"), ct)).RejectionCode);
        var emptyEnv = goodEnv with { ConfigRevision = 6, ExpectedCrc32 = Smc606ConfigStagingSimulator.ComputeCrc32([]), DintStagingRegisters = [] };
        Assert.Equal("SMC606_CFG_LEN_INVALID", (await sim.SendCommandAsync(Cmd(2, "SyncMachineSettings", ToJson(emptyEnv)), ct)).RejectionCode);
        var overRegs = Enumerable.Range(1, Smc606ConfigStagingSimulator.MaxStagingRegisters + 1).ToArray();
        var overEnv = goodEnv with { ConfigRevision = 6, ExpectedCrc32 = Smc606ConfigStagingSimulator.ComputeCrc32(overRegs), DintStagingRegisters = overRegs };
        Assert.Equal("SMC606_CFG_LEN_INVALID", (await sim.SendCommandAsync(Cmd(2, "SyncMachineSettings", ToJson(overEnv)), ct)).RejectionCode);
        var slot16Regs = Enumerable.Range(1, 190).ToArray();
        var slot16Env = goodEnv with { ConfigRevision = 7, ExpectedCrc32 = Smc606ConfigStagingSimulator.ComputeCrc32(slot16Regs), DintStagingRegisters = slot16Regs };
        Assert.Null(new Smc606ConfigStagingSimulator().TryApplyStaging(slot16Env, stoppedEvidence: true));
        Assert.Equal("SMC606_CFG_SKEW_INVALID", (await sim.SendCommandAsync(Cmd(2, "SyncMachineSettings", ToJson(goodEnv with { CriticalSkewTripMm = 0.0 })), ct)).RejectionCode);
        Assert.Equal("SMC606_CFG_PAYLOAD_INVALID", (await sim.SendCommandAsync(Cmd(2, "SyncMachineSettings", ToJson(goodEnv with { ConfigRevision = 0 })), ct)).RejectionCode);
        Assert.Equal(baselineRb, sim.GetPlcConfigReadback());
    }

    [Fact]
    public async Task SyncMachineSettings_WhileMoving_RejectsWithAxisMovingCode()
    {
        var ct = CancellationToken.None;
        var sim = new Smc606FakeTransport();
        Assert.True((await sim.SendCommandAsync(Cmd(1, "JogAxis", """{"axis":"X","targetMm":25.0}"""), ct)).Accepted);
        sim.AdvanceTime(40);
        Assert.False((await sim.ReadTelemetryAsync(ct)).StoppedEvidence);

        var rMoving = await sim.SendCommandAsync(Cmd(2, "SyncMachineSettings", ToJson(MakeEnv(2))), ct);
        Assert.Equal((false, "SMC606_AXIS_MOVING"), (rMoving.Accepted, rMoving.RejectionCode));
        Assert.Equal(new Smc606PlcConfigReadbackDto(1L, 0u, true, "DEFAULT_BOOT"), sim.GetPlcConfigReadback());
    }

    [Fact]
    public async Task SyncMachineSettings_UpdatesCriticalSkewThresholdAndRamTopology()
    {
        var ct = CancellationToken.None;
        var sim = new Smc606FakeTransport();
        var dualEnv = MakeEnv(2, topo: RamTopologyKind.DualScrewY1Y2, skewMm: 1.20, regs: [10000, 1, 1200]);
        Assert.True((await sim.SendCommandAsync(Cmd(1, "SyncMachineSettings", ToJson(dualEnv)), ct)).Accepted);

        sim.InjectEncoderOffset("Y2", 0.80);
        Assert.False(sim.GetControllerSnapshot().SafetyStoLatched);

        sim.InjectEncoderOffset("Y2", 1.30);
        var snapFault = sim.GetControllerSnapshot();
        Assert.True(snapFault.SafetyStoLatched);
        Assert.Contains("SMC606_Y1_Y2_SKEW_FAULT", snapFault.ActiveFaultCodes);

        sim.InjectEncoderOffset("Y2", 0.80);
        Assert.True((await sim.SendCommandAsync(Cmd(2, "ResetFaults"), ct)).Accepted);
        sim.InjectEncoderOffset("Y2", 0.0);

        var singleEnv = dualEnv with { ConfigRevision = 3, RamTopology = RamTopologyKind.SingleScrewY };
        Assert.True((await sim.SendCommandAsync(Cmd(3, "SyncMachineSettings", ToJson(singleEnv)), ct)).Accepted);
        var tel = await sim.ReadTelemetryAsync(ct);
        Assert.Equal(("Y1", "VALID_SIM"), (tel.Axes[0].AxisId, tel.Axes[0].Quality));
        Assert.Equal(("Y2", (double?)null, (double?)null, "UNMAPPED"), (tel.Axes[1].AxisId, tel.Axes[1].CommandMm, tel.Axes[1].EncoderMm, tel.Axes[1].Quality));
    }

    [Fact]
    public async Task SyncMachineSettings_SingleToDualAfterYGroupJog_AlignsY2WithoutFalseSkewDeadlock()
    {
        var ct = CancellationToken.None;
        var sim = new Smc606FakeTransport();
        var bindY = Bind(profile: "Y");

        Assert.True((await sim.SendCommandAsync(Cmd(1, "SyncMachineSettings", ToJson(MakeEnv(2, topo: RamTopologyKind.SingleScrewY, skewMm: 0.50))), ct)).Accepted);
        Assert.True((await sim.SendCommandAsync(Cmd(2, "JogAxis", """{"axis":"Y_GROUP","targetMm":10.0}""", binding: bindY), ct)).Accepted);
        sim.AdvanceTime(300);
        Assert.True((await sim.ReadTelemetryAsync(ct)).StoppedEvidence);

        var envDual3 = MakeEnv(3, topo: RamTopologyKind.DualScrewY1Y2, skewMm: 0.50);
        Assert.True((await sim.SendCommandAsync(Cmd(3, "SyncMachineSettings", ToJson(envDual3), binding: bindY), ct)).Accepted);
        var snap = sim.GetControllerSnapshot();
        Assert.False(snap.SafetyStoLatched);
        Assert.Equal(0.0, snap.Y1Y2SkewMm, 6);

        var tel = await sim.ReadTelemetryAsync(ct);
        Assert.Equal((10.0, 10.0, "VALID_SIM"), (tel.Axes[1].CommandMm, tel.Axes[1].EncoderMm, tel.Axes[1].Quality));

        // Real injected encoder offset skew is still caught when transitioning back to DualScrewY1Y2
        Assert.True((await sim.SendCommandAsync(Cmd(4, "SyncMachineSettings", ToJson(MakeEnv(4, topo: RamTopologyKind.SingleScrewY, skewMm: 0.50))), ct)).Accepted);
        sim.InjectEncoderOffset("Y1", 0.75);
        var envDual5 = MakeEnv(5, topo: RamTopologyKind.DualScrewY1Y2, skewMm: 0.50);
        Assert.True((await sim.SendCommandAsync(Cmd(5, "SyncMachineSettings", ToJson(envDual5), binding: bindY), ct)).Accepted);
        Assert.True(sim.GetControllerSnapshot().SafetyStoLatched);
    }

    [Fact]
    public async Task SyncMachineSettings_RehomeRequired_BlocksStartCycleUntilHomeAllAxes()
    {
        var ct = CancellationToken.None;
        var sim = new Smc606FakeTransport();
        const string cycleJson = """{"targetDepthMm":8.0,"returnMm":1.0}""";

        Assert.True((await sim.SendCommandAsync(Cmd(1, "SetPedal", """{"pedal":"ReadyMid"}"""), ct)).Accepted);
        Assert.True((await sim.SendCommandAsync(Cmd(2, "SyncMachineSettings", ToJson(MakeEnv(2, rehome: true))), ct)).Accepted);
        Assert.False(sim.GetPlcConfigReadback().IsHomed);

        var rBlocked1 = await sim.SendCommandAsync(Cmd(3, "StartCycle", cycleJson), ct);
        Assert.Equal((false, "SMC606_AXES_NOT_HOMED"), (rBlocked1.Accepted, rBlocked1.RejectionCode));

        // Intermediate hot-apply (RehomeRequired == false) must NOT clear unhomed state
        Assert.True((await sim.SendCommandAsync(Cmd(3, "SyncMachineSettings", ToJson(MakeEnv(3, rehome: false))), ct)).Accepted);
        Assert.False(sim.GetPlcConfigReadback().IsHomed);
        var rBlocked2 = await sim.SendCommandAsync(Cmd(4, "StartCycle", cycleJson), ct);
        Assert.Equal((false, "SMC606_AXES_NOT_HOMED"), (rBlocked2.Accepted, rBlocked2.RejectionCode));

        // JogAxis remains permitted while stopped & unhomed
        Assert.True((await sim.SendCommandAsync(Cmd(4, "JogAxis", """{"axis":"X","targetMm":5.0}"""), ct)).Accepted);
        sim.AdvanceTime(200);

        Assert.True((await sim.SendCommandAsync(Cmd(5, "HomeAllAxes"), ct)).Accepted);
        Assert.True(sim.GetPlcConfigReadback().IsHomed);
        Assert.True((await sim.SendCommandAsync(Cmd(6, "StartCycle", cycleJson), ct)).Accepted);
    }

    [Fact]
    public void StagingSimulator_DirectTryApplyStaging_ValidatesInputsAndIsolatesRetainCopy()
    {
        var staging = new Smc606ConfigStagingSimulator();
        Assert.Null(staging.ConfiguredCriticalSkewTripMm);
        Assert.Empty(staging.RetainRegisters);

        int[] regs = [10000, 1, 500];
        var env = MakeEnv(5, rehome: true, skewMm: 0.95, regs: regs);

        Assert.Equal("SMC606_CFG_PAYLOAD_INVALID", staging.TryApplyStaging(null!, true));
        Assert.Equal("SMC606_CFG_PAYLOAD_INVALID", staging.TryApplyStaging(env with { ConfigRevision = 0 }, true));
        Assert.Equal("SMC606_CFG_PAYLOAD_INVALID", staging.TryApplyStaging(env with { RamTopology = (RamTopologyKind)99 }, true));
        Assert.Equal("SMC606_CFG_PAYLOAD_INVALID", staging.TryApplyStaging(env with { YFeedbackMode = (YFeedbackModeKind)99 }, true));

        Assert.Null(staging.TryApplyStaging(env, stoppedEvidence: true));
        regs[0] = -1;
        Assert.Equal((0.95, false), (staging.ConfiguredCriticalSkewTripMm, staging.IsHomed));
        Assert.Equal([10000, 1, 500], staging.RetainRegisters);

        staging.MarkHomed();
        Assert.True(staging.IsHomed);
    }
}
