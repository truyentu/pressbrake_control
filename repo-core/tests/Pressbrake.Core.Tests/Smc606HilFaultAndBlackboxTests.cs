using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Smc606Modbus;
using Xunit;

namespace Pressbrake.Core.Tests;

public sealed class Smc606HilFaultAndBlackboxTests : IDisposable
{
    private readonly string _sandboxDir = Path.Combine(Path.GetTempPath(), $"pb-m2u3-f-{Guid.NewGuid():N}");

    public Smc606HilFaultAndBlackboxTests() => Directory.CreateDirectory(_sandboxDir);
    public void Dispose() { }

    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
    private static TelemetryFrame FromJsonFrame(string line) => JsonSerializer.Deserialize<TelemetryFrame>(line, ContractJson.DefaultOptions)!;
    private static SessionBinding Bind(string bootId = "BOOT-1", string machineId = "M-HIL-01") => new(machineId, "Y1Y2", "hil-f-1", bootId);

    private static Smc606StepRecipeDto BuildRecipe(long seqId)
    {
        var drive = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.DualScrewY1Y2);
        var calib = MachineSettingsDefaults.CreateDefaultCalibration();
        var advisory = new ForceAdvisoryDto(
            "NOMINAL_UTS", 250_000.0, 250.0, 25.49, 25.49, 100.0, 80.0, ForceAdvisoryDto.RequiredBadge, []);
        var calc = new BendCalculationDto(
            CalculationStatus.CalculatedSim, 90.0, 8.5, 8.0, 8.0, 0.45, advisory, []);
        var step = new BendStepDto(1, 90.0, 1000.0, 120.0, 25.0, 300.0, 2100.0, 50.0, 10.0, 20, 0.0, 0.0, null, null, 1, null, calc);
        var punch = new PunchDto("P1", "Std86", 1, 120.0, 1.0, 86.0, 80.0, true, "DEMO");
        var die = new DieDto("D1", "V24", 1, 24.0, 60.0, 2.0, 88.0, 100.0, true, "DEMO");
        return StepRecipeBuilder.Build(seqId, step, punch, die, 10.0, drive, calib, TriggerModeKind.OperatorPedal);
    }

    private static async Task StartIntoFastApproachAsync(VirtualPlcStateEngine engine, ITransport tx, long startSeq)
    {
        var recipe = BuildRecipe(startSeq);
        Assert.True((await tx.SendCommandAsync(new(startSeq, $"st-{startSeq}", Bind(), "StageStepRecipe", ToJson(recipe)), CancellationToken.None)).Accepted);
        Assert.True((await tx.SendCommandAsync(new(startSeq + 1, $"go-{startSeq}", Bind(), "StartCycle", "{}"), CancellationToken.None)).Accepted);
        for (int i = 0; i < 400; i++)
        {
            var f = await tx.ReadTelemetryAsync(CancellationToken.None);
            if (f.SubPhase == "WaitLoadAndTrigger") break;
            engine.StepTick(10);
        }
        Assert.True((await tx.SendCommandAsync(new(startSeq + 2, $"pd-{startSeq}", Bind(), "SetPedal", "{\"pedal\":\"DownBend\"}"), CancellationToken.None)).Accepted);
        engine.StepTick(10);
        var active = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal("FastApproach", active.SubPhase);
    }

    [Fact]
    public async Task Hil07_InjectedY1Y2SkewExceedingLimit_TripsFaultStoppedAndFlushesBlackboxJsonl()
    {
        string outDir = Path.Combine(_sandboxDir, "hil07");
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));
        var recorder = new BlackboxFlightRecorder(outDir);
        await using var tx = new FlightRecordingTransport(rawTx, recorder);

        await StartIntoFastApproachAsync(twin.Engine, tx, 1);
        twin.Faults.InjectedSkewNm = 1_250_000;
        twin.Engine.StepTick(2);

        var faultFrame = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal("FaultStopped", faultFrame.CyclePhase);
        Assert.True(faultFrame.SafetyStoLatched);
        Assert.Equal(1.25, faultFrame.Y1Y2SkewMm!.Value, precision: 3);
        Assert.Contains("SMC606_Y1_Y2_SKEW_FAULT", faultFrame.ActiveFaultCodes!);

        string[] files = Directory.GetFiles(outDir, "blackbox-*-FAULT_STOPPED.jsonl");
        Assert.Single(files);
        string[] lines = await File.ReadAllLinesAsync(files[0]);
        Assert.True(lines.Length >= 2);
        var last = FromJsonFrame(lines[^1]);
        Assert.Equal("FaultStopped", last.CyclePhase);
        Assert.Contains("SMC606_Y1_Y2_SKEW_FAULT", last.ActiveFaultCodes!);
    }

    [Fact]
    public async Task Hil08_InjectedBeltSlipExceedingLimit_TripsFaultStoppedAndFlushesBlackboxWithBeltSlipCode()
    {
        string outDir = Path.Combine(_sandboxDir, "hil08");
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));
        await using var tx = new FlightRecordingTransport(rawTx, new BlackboxFlightRecorder(outDir));

        _ = await tx.ReadTelemetryAsync(CancellationToken.None);
        twin.Faults.InjectedBeltSlipUm = 1_800;
        twin.Engine.StepTick(2);

        var faultFrame = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal("FaultStopped", faultFrame.CyclePhase);
        Assert.Contains(faultFrame.ActiveFaultCodes!, c => c.Contains("BELT_SLIP", StringComparison.Ordinal));

        string[] files = Directory.GetFiles(outDir, "blackbox-*.jsonl");
        Assert.Single(files);
        string content = await File.ReadAllTextAsync(files[0]);
        Assert.Contains("BELT_SLIP", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hil09_PedalEmergencyStop_LatchesStoFlushesBlackboxAndEnforcesResetFaultsGuards()
    {
        string outDir = Path.Combine(_sandboxDir, "hil09");
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));
        await using var tx = new FlightRecordingTransport(rawTx, new BlackboxFlightRecorder(outDir));

        long seq = 1;
        Assert.True((await tx.SendCommandAsync(new(seq++, "p-es", Bind(), "SetPedal", "{\"pedal\":\"EmergencyStop\"}"), CancellationToken.None)).Accepted);
        var f = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.True(f.CyclePhase == "FaultStopped" && f.SafetyStoLatched && f.Pedal == "EmergencyStop");
        Assert.Single(Directory.GetFiles(outDir, "blackbox-*.jsonl"));

        var r1 = await tx.SendCommandAsync(new(seq++, "rst-1", Bind(), "ResetFaults", "{}"), CancellationToken.None);
        Assert.True(!r1.Accepted && r1.RejectionCode == "SMC606_RESET_PRECONDITION_FAILED");

        Assert.True((await tx.SendCommandAsync(new(seq++, "p-dn", Bind(), "SetPedal", "{\"pedal\":\"DownBend\"}"), CancellationToken.None)).Accepted);
        var r2 = await tx.SendCommandAsync(new(seq++, "rst-2", Bind(), "ResetFaults", "{}"), CancellationToken.None);
        Assert.True(!r2.Accepted && r2.RejectionCode == "SMC606_RESET_PRECONDITION_FAILED");

        Assert.True((await tx.SendCommandAsync(new(seq++, "p-rel", Bind(), "SetPedal", "{\"pedal\":\"Released\"}"), CancellationToken.None)).Accepted);
        var r3 = await tx.SendCommandAsync(new(seq++, "rst-3", Bind(), "ResetFaults", "{}"), CancellationToken.None);
        Assert.True(r3.Accepted);
        var clean = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.True(clean.CyclePhase == "Idle" && !clean.SafetyStoLatched);
    }

    [Fact]
    public async Task Hil10_AopdBeamBlockedDuringApproach_TripsSafetyAndFlushesBlackbox_AndForbidsIndependentYJog()
    {
        string outDir = Path.Combine(_sandboxDir, "hil10");
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));
        await using var tx = new FlightRecordingTransport(rawTx, new BlackboxFlightRecorder(outDir));

        await StartIntoFastApproachAsync(twin.Engine, tx, 1);
        twin.Faults.AopdBeamBlocked = true;
        twin.Engine.StepTick(2);

        var faultFrame = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal("FaultStopped", faultFrame.CyclePhase);
        Assert.Contains("SMC606_AOPD_VIOLATION", faultFrame.ActiveFaultCodes!);
        Assert.Single(Directory.GetFiles(outDir, "blackbox-*.jsonl"));

        twin.Faults.AopdBeamBlocked = false;
        Assert.True((await tx.SendCommandAsync(new(10, "p-rel", Bind(), "SetPedal", "{\"pedal\":\"Released\"}"), CancellationToken.None)).Accepted);
        Assert.True((await tx.SendCommandAsync(new(11, "rst", Bind(), "ResetFaults", "{}"), CancellationToken.None)).Accepted);

        var jogY1 = await tx.SendCommandAsync(new(12, "jy1", Bind(), "JogAxis", "{\"axis\":\"Y1\",\"targetMm\":180.0}"), CancellationToken.None);
        var jogY2 = await tx.SendCommandAsync(new(13, "jy2", Bind(), "JogAxis", "{\"axis\":\"Y2\",\"targetMm\":180.0}"), CancellationToken.None);
        Assert.True(!jogY1.Accepted && jogY1.RejectionCode == "SMC606_INDEPENDENT_Y_JOG_FORBIDDEN");
        Assert.True(!jogY2.Accepted && jogY2.RejectionCode == "SMC606_INDEPENDENT_Y_JOG_FORBIDDEN");
        var jogX = await tx.SendCommandAsync(new(14, "jx", Bind(), "JogAxis", "{\"axis\":\"X\",\"targetMm\":155.0}"), CancellationToken.None);
        Assert.True(jogX.Accepted);
        Assert.Equal(155.0, (await tx.ReadTelemetryAsync(CancellationToken.None)).Axes.Single(a => a.AxisId == "X").EncoderMm!.Value, precision: 3);
    }

    [Fact]
    public async Task Hil11_TcpDropMidSession_FlushesDisconnectBlackboxAndAutoReconnectsOnNextCommand()
    {
        string outDir = Path.Combine(_sandboxDir, "hil11");
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));
        await using var tx = new FlightRecordingTransport(rawTx, new BlackboxFlightRecorder(outDir));

        _ = await tx.ReadTelemetryAsync(CancellationToken.None);
        twin.Faults.DropNextClientFrame = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => tx.ReadTelemetryAsync(CancellationToken.None));

        string[] files = Directory.GetFiles(outDir, "blackbox-*DISCONNECT*.jsonl");
        Assert.Single(files);

        var hb = await tx.SendCommandAsync(new(1, "hb-after-drop", Bind(), "Heartbeat", "{}"), CancellationToken.None);
        Assert.True(hb.Accepted);
        var reconnected = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal("Idle", reconnected.CyclePhase);
    }

    [Fact]
    public async Task Hil12_WarmRebootIncrementsBootCounter_RejectsStaleBootIdPreservesRetain_AndRingBufferKeepsNewest512Of650()
    {
        string outDir = Path.Combine(_sandboxDir, "hil12");
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var tx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));

        var drive = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.DualScrewY1Y2);
        var calib = MachineSettingsDefaults.CreateDefaultCalibration();
        var env = MachineSettingsDefaults.BuildPlcEnvelope(drive, calib, MachineSettingsDefaults.ComputeDerivedAxes(drive, calib), false);
        var syncRec = await tx.SendCommandAsync(new(1, "cfg-1", Bind("BOOT-1"), "SyncMachineSettings", ToJson(env)), CancellationToken.None);
        Assert.True(syncRec.Accepted);

        twin.Faults.SimulateWarmReboot();
        var postBoot = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal(2L, postBoot.BootCounter);
        int[] rb = twin.Engine.ReadDdsRange(Smc606RegisterMap.DdsConfigReadbackActiveRevision, 3);
        Assert.Equal(unchecked((int)env.ExpectedCrc32), rb[1]);
        Assert.Equal(Smc606RegisterMap.ConfigSyncState.RetainVerified, rb[2]);

        var staleRec = await tx.SendCommandAsync(new(2, "stale-1", Bind("BOOT-1"), "Heartbeat", "{}"), CancellationToken.None);
        Assert.True(!staleRec.Accepted && staleRec.RejectionCode == "SMC606_BOOT_COUNTER_MISMATCH");

        var freshRec = await tx.SendCommandAsync(new(1, "fresh-2", Bind("BOOT-2"), "Heartbeat", "{}"), CancellationToken.None);
        Assert.True(freshRec.Accepted && freshRec.BootCounter == 2L);

        var recorder = new BlackboxFlightRecorder(outDir);
        for (int s = 1; s <= 650; s++)
            recorder.Record(new TelemetryFrame(2, s, s * 2, s * 2, "VALID_SIM", "Idle", true, []));
        var buffered = recorder.SnapshotChronological();
        Assert.Equal(BlackboxFlightRecorder.DefaultCapacity, buffered.Count);
        Assert.Equal(139L, buffered[0].Sequence);
        Assert.Equal(650L, buffered[^1].Sequence);

        string flushed = recorder.Flush("RING_AUDIT");
        string[] lines = await File.ReadAllLinesAsync(flushed);
        Assert.Equal(512, lines.Length);
        Assert.Equal(139L, FromJsonFrame(lines[0]).Sequence);
        Assert.Equal(650L, FromJsonFrame(lines[^1]).Sequence);
    }
}
