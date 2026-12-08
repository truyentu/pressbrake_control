using System.Net;
using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Smc606Modbus;
using Xunit;

namespace Pressbrake.Core.Tests;

public sealed class Smc606HilCycleAndConfigTests : IDisposable
{
    private readonly string _sandboxDir = Path.Combine(Path.GetTempPath(), $"pb-m2u3-c-{Guid.NewGuid():N}");

    public Smc606HilCycleAndConfigTests() => Directory.CreateDirectory(_sandboxDir);
    public void Dispose() { }

    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
    private static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions)!;
    private static SessionBinding Bind(string bootId = "BOOT-1", string machineId = "M-HIL-01", string profile = "Y1Y2")
        => new(machineId, profile, "hil-sess-1", bootId);

    private static Smc606StepRecipeDto BuildSampleRecipe(
        long seqId, TriggerModeKind mode, double retractXMm = 12.0, int dwellMs = 20)
    {
        var drive = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.DualScrewY1Y2);
        var calib = MachineSettingsDefaults.CreateDefaultCalibration();
        var advisory = new ForceAdvisoryDto(
            "NOMINAL_UTS", 250_000.0, 250.0, 25.49, 25.49, 100.0, 80.0, ForceAdvisoryDto.RequiredBadge, []);
        var calc = new BendCalculationDto(
            CalculationStatus.CalculatedSim, 90.0, 8.5, 8.0, 8.0, 0.45, advisory, []);
        var step = new BendStepDto(1, 90.0, 1000.0, 120.0, 25.0, 300.0, 2100.0, 50.0, 10.0, dwellMs, 0.0, 0.0, null, null, 1, null, calc);
        var punch = new PunchDto("P1", "Std86", 1, 120.0, 1.0, 86.0, 80.0, true, "DEMO");
        var die = new DieDto("D1", "V24", 1, 24.0, 60.0, 2.0, 88.0, 100.0, true, "DEMO");
        return StepRecipeBuilder.Build(seqId, step, punch, die, 10.0, drive, calib, mode, false, retractXMm);
    }

    private static async Task<TelemetryFrame> TickUntilAsync(
        VirtualPlcStateEngine engine, ITransport tx, Func<TelemetryFrame, bool> pred, int maxTicks = 1500, int dtMs = 10)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            var f = await tx.ReadTelemetryAsync(CancellationToken.None);
            if (pred(f)) return f;
            engine.StepTick(dtMs);
        }
        var last = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Fail($"Condition not met after {maxTicks} ticks (phase={last.CyclePhase}, sub={last.SubPhase}).");
        return last;
    }

    [Fact]
    public void Hil01_RejectsExternalIp19216813_WhenHardwareAuthorizedFalse()
    {
        var opts = new Smc606ModbusOptions(new IPEndPoint(IPAddress.Parse("192.168.1.3"), 502), MachineId: "M-HIL-01");
        Assert.False(opts.HardwareAuthorized);
        var ex = Assert.Throws<ModbusTcpException>(() => new Smc606ModbusTransport(opts));
        Assert.Equal(ModbusTcpException.HardwareNotAuthorized, ex.ErrorCode);
    }

    [Fact]
    public async Task Hil02_StepRecipeBuilder_StageAndStartCycle_Completes10PhasesOperatorPedalOverLoopbackTcp()
    {
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));
        await using var tx = new FlightRecordingTransport(rawTx, new BlackboxFlightRecorder(Path.Combine(_sandboxDir, "hil02")));

        var recipe = BuildSampleRecipe(seqId: 1, TriggerModeKind.OperatorPedal, retractXMm: 12.0);
        long seq = 1;
        var stageRec = await tx.SendCommandAsync(new(seq++, "tok-stage", Bind(), "StageStepRecipe", ToJson(recipe)), CancellationToken.None);
        Assert.True(stageRec.Accepted);

        var startRec = await tx.SendCommandAsync(new(seq++, "tok-start", Bind(), "StartCycle", "{}"), CancellationToken.None);
        Assert.True(startRec.Accepted);

        var h1 = await TickUntilAsync(twin.Engine, tx, f => f.SubPhase == "WaitLoadAndTrigger");
        Assert.True(h1.AutomationHandshake is { ReadyToLoad: true });

        var pedRec = await tx.SendCommandAsync(new(seq++, "tok-ped", Bind(), "SetPedal", "{\"pedal\":\"DownBend\"}"), CancellationToken.None);
        Assert.True(pedRec.Accepted);

        bool sawBending = false, sawDecomp = false, sawCompleted = false;
        double xAtBend = 0.0;
        for (int i = 0; i < 600; i++)
        {
            twin.Engine.StepTick(10);
            var f = await tx.ReadTelemetryAsync(CancellationToken.None);
            if (f.SubPhase == "BendingPress") { sawBending = true; xAtBend = f.Axes.Single(a => a.AxisId == "X").EncoderMm!.Value; }
            if (f.SubPhase == "Decompression") sawDecomp = true;
            if (f.CyclePhase == "Completed") sawCompleted = true;
            if (sawCompleted && f.CyclePhase == "Idle") break;
        }
        Assert.True(sawBending && sawDecomp && sawCompleted);
        Assert.Equal(132.0, xAtBend, precision: 3); // 120.0 + 12.0 retract at PinchPointClamp
        var finalFrame = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal("Idle", finalFrame.CyclePhase);
        Assert.Equal(Smc606RegisterMap.SlotCount, finalFrame.Axes.Count);
    }

    [Fact]
    public async Task Hil03_RobotAutoCell_EnforcesH1H2WithBackgaugeRetractAndH3ToCompleted()
    {
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));
        await using var tx = new FlightRecordingTransport(rawTx, new BlackboxFlightRecorder(Path.Combine(_sandboxDir, "hil03")));

        var recipe = BuildSampleRecipe(seqId: 2, TriggerModeKind.RobotAutoCell, retractXMm: 15.0, dwellMs: 10);
        long seq = 1;
        Assert.True((await tx.SendCommandAsync(new(seq++, "r-stage", Bind(), "StageStepRecipe", ToJson(recipe)), CancellationToken.None)).Accepted);
        Assert.True((await tx.SendCommandAsync(new(seq++, "r-start", Bind(), "StartCycle", "{}"), CancellationToken.None)).Accepted);

        var h1 = await TickUntilAsync(twin.Engine, tx, f => f.SubPhase == "WaitLoadAndTrigger");
        Assert.Equal(TriggerModeKind.RobotAutoCell, h1.TriggerMode);
        Assert.True(h1.AutomationHandshake is { ReadyToLoad: true });

        Assert.True((await tx.SendCommandAsync(
            new(seq++, "r-h1", Bind(), "SetRobotSignals", "{\"partSeated\":true,\"permitApproach\":true}"), CancellationToken.None)).Accepted);

        var h2 = await TickUntilAsync(twin.Engine, tx, f => f.SubPhase == "PinchPointClamp");
        Assert.True(h2.AutomationHandshake is { AtPinchPointClamped: true });
        twin.Engine.StepTick(10);
        var h2Retracted = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal(135.0, h2Retracted.Axes.Single(a => a.AxisId == "X").EncoderMm!.Value, precision: 3);

        Assert.True((await tx.SendCommandAsync(
            new(seq++, "r-h2", Bind(), "SetRobotSignals", "{\"partSeated\":true,\"permitApproach\":true,\"readyToBend\":true}"), CancellationToken.None)).Accepted);

        var h3 = await TickUntilAsync(twin.Engine, tx, f => f.SubPhase == "WaitUnloadHold");
        Assert.True(h3.AutomationHandshake is { AtBdcWaitRobotGrip: true });

        string h3Json = "{\"partSeated\":true,\"permitApproach\":true,\"readyToBend\":true,\"holdingPart\":true}";
        Assert.True((await tx.SendCommandAsync(
            new(seq++, "r-h3", Bind(), "SetRobotSignals", h3Json), CancellationToken.None)).Accepted);

        var done = await TickUntilAsync(twin.Engine, tx, f => f.CyclePhase == "Completed");
        Assert.True(done.StoppedEvidence);
    }

    [Fact]
    public async Task Hil04_CoreApplicationService_MachineSettingsApplyDriveAndCalib_Syncs16SlotCrc32AndHomeUnlocksVerifiedRuntime()
    {
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-04"));
        await using var recTx = new FlightRecordingTransport(rawTx, new BlackboxFlightRecorder(Path.Combine(_sandboxDir, "hil04")), rawTx.SetActiveProfile);

        string dbPath = Path.Combine(_sandboxDir, "hil04.db");
        using var app = new CoreApplicationService("M-HIL-04", dbPath, recTx, () => 1_000L, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag);
        string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-hil", null, null)).LeaseId!;
        int seq = 1;
        Task<CommandResult> SendAsync(string action, object? payload = null)
        {
            string json = payload is null ? "{}" : ToJson(payload);
            var env = new CommandEnvelope($"tok-h4-{seq++:D3}", ProtocolVersion.Current,
                new SessionBinding(app.MachineId, "Y1Y2", lease, app.CurrentBootId), app.CurrentSnapshotRevision, lease, action, json);
            return app.ExecuteCommandAsync(env, CancellationToken.None);
        }

        await SendAsync("SetTestRole", new { Role = UserRole.Service });
        var curBundle = app.MachineSettings.GetBundle();
        var driveMod = curBundle.StoredDrive with { BendingLengthMm = 3200.0 };
        var dRes = await SendAsync("MachineSettingsApplyDrive", new { ExpectedRevision = curBundle.StoredDrive.Revision, Drive = driveMod });
        Assert.Equal(OperationOutcome.Committed, dRes.Receipt.Outcome);
        var dBundle = FromJson<MachineSettingsBundleDto>(CoreApplicationService.ExtractDataJson(dRes)!);
        Assert.True(dBundle.RehomeNeeded && dBundle.PlcVerifiedCrc32 == dBundle.StoredCrc32 && dBundle.SyncStage == "VERIFIED_PLC_REHOME_NEEDED");

        int[] rb = twin.Engine.ReadDdsRange(Smc606RegisterMap.DdsConfigReadbackActiveRevision, 3);
        Assert.Equal(unchecked((int)dBundle.StoredCrc32), rb[1]);
        Assert.Equal(Smc606RegisterMap.ConfigSyncState.RehomePending, rb[2]);

        var homeRes = await SendAsync("TransportCommand", new { Operation = "HomeAllAxes", ParametersJson = "{}" });
        Assert.Equal(OperationOutcome.Committed, homeRes.Receipt.Outcome);
        Assert.Equal("VERIFIED_RUNTIME", app.MachineSettings.GetSummary().SyncStage);
        Assert.False(app.MachineSettings.RehomeNeeded);

        var hotCalib = app.MachineSettings.GetBundle().StoredCalib with { FastApproachSpeedMmS = 90.0 };
        var cRes = await SendAsync("MachineSettingsApplyCalib", new { ExpectedRevision = hotCalib.Revision, Calib = hotCalib });
        Assert.Equal(OperationOutcome.Committed, cRes.Receipt.Outcome);
        var cBundle = FromJson<MachineSettingsBundleDto>(CoreApplicationService.ExtractDataJson(cRes)!);
        Assert.True(!cBundle.RehomeNeeded && cBundle.PlcVerifiedCrc32 == cBundle.StoredCrc32 && cBundle.SyncStage == "VERIFIED_RUNTIME");
    }

    [Fact]
    public async Task Hil05_StageStepRecipe_CorruptedCrc32_RejectedFailClosedAndMachineStaysStopped()
    {
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var tx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01"));

        var recipe = BuildSampleRecipe(seqId: 5, TriggerModeKind.OperatorPedal);
        twin.Faults.CorruptNextStagedCrc = true;
        var rec = await tx.SendCommandAsync(new(1, "tok-bad-crc", Bind(), "StageStepRecipe", ToJson(recipe)), CancellationToken.None);
        Assert.False(rec.Accepted);
        Assert.Equal("SMC606_RECIPE_CRC32_MISMATCH", rec.RejectionCode);

        var tel = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal("Idle", tel.CyclePhase);
        Assert.True(tel.StoppedEvidence);
        Assert.Contains("SMC606_RECIPE_CRC32_MISMATCH", tel.ActiveFaultCodes!);
    }

    [Fact]
    public async Task Hil06_TornFrameRead_RetriesAutomaticallyViaSeqHeadTailAndReturnsCleanSnapshot()
    {
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var rawTx = new Smc606ModbusTransport(new Smc606ModbusOptions(twin.EndPoint, MachineId: "M-HIL-01", AtomicReadMaxAttempts: 5));
        await using var tx = new FlightRecordingTransport(rawTx, new BlackboxFlightRecorder(Path.Combine(_sandboxDir, "hil06")));

        twin.Faults.RemainingTornReads = 2;
        var tel = await tx.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal(0, twin.Faults.RemainingTornReads);
        Assert.Equal(1L, tel.BootCounter);
        Assert.Equal("Idle", tel.CyclePhase);
        Assert.True(tel.StoppedEvidence);
        Assert.Equal(Smc606RegisterMap.SlotCount, tel.Axes.Count);
    }
}
