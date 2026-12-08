using System.Text.Json;
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class UiV2CadCamIpcTests
{
    private sealed class StubTransport : ITransport
    {
        public long Seq { get; set; } = 1;
        public string Phase { get; set; } = "Idle";
        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct = default) =>
            Task.FromResult(new TelemetryFrame(1, ++Seq, 100, 100, "MONOTONIC_OK", Phase, true, []));
        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct = default)
        {
            if (cmd.Operation == "StartCycle") Phase = "Completed";
            return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, 1));
        }
    }

    private static string TempDb() => Path.Combine(Path.GetTempPath(), $"pb-uiv2-{Guid.NewGuid():N}", "pb.sqlite");

    private static Task<CommandResult> SendAsync(
        CoreApplicationService svc, string lease, string token, long rev, string action, object payload) =>
        svc.ExecuteCommandAsync(new CommandEnvelope(
            token, ProtocolVersion.Current, new SessionBinding(svc.MachineId, "Y1Y2", lease, svc.CurrentBootId),
            rev, lease, action, JsonSerializer.Serialize(payload, ContractJson.DefaultOptions)), CancellationToken.None);

    [Fact]
    public void Gb01_AirBendCalculation_MatchesAnalyticalForceDepthAndSpringbackWithinBenchmarks()
    {
        var tables = DemoCalibrationCatalog.CreateDefault().Tables.ToDictionary(t => t.Key, t => t);
        var key = new CalibrationKey("PB-GB01", "MAT-S235-3MM", "LOT-DEMO", 3.0, "DIE-V24-88", "PUNCH-STD-86", 1, CalibrationDatasetKind.Demo);
        var table = new MonotoneCalibrationTable(key, DemoCalibrationCatalog.CreateS235Thickness3MmV24Table().Knots);
        tables[key] = table;
        var engine = new BendCalculationEngine(new InMemoryCalibrationCatalog(tables.Values));

        var mat = new MaterialSnapshot("MAT-S235-3MM", "S235 3mm", 1, 400.0, 210.0, 0.44, false, true, "DEMO");
        var punch = new PunchSnapshot("PUNCH-STD-86", "Std 86", 1, 86.0, 1.0, 100.0, 800.0, true, "SEED");
        var die = new DieSnapshot("DIE-V24-88", "V24 88", 1, 24.0, 88.0, 2.0, 60.0, 1200.0, true, "SEED");
        var profile = MachineProfileState.CreateDefaultDualY1Y2("PB-GB01") with
        {
            LeftDatum = new AxisDatum(100.0, 0.0, -1),
            RightDatum = new AxisDatum(100.0, 0.0, -1),
        };

        var res = engine.Calculate(new BendCalculationRequest(
            "PART-GB01", "B-1", 1, profile, mat, "LOT-DEMO", 3.0, punch, die,
            90.0, 1000.0, 0.0, false, CalibrationDatasetKind.Demo, 1, 1, 1));

        Assert.Equal(CalculationStatus.CalculatedSim, res.Status);
        double expectedDepth = table.InverseDepth(90.0).Value!.Value;
        Assert.InRange(Math.Abs(res.PenetrationDepthMm!.Value - expectedDepth), 0.0, 0.02);
        Assert.InRange(Math.Abs(res.UnloadedAngleDeg!.Value - 90.0), 0.0, 0.10);

        double expectedForceN = (AirBendingForceEstimator.StandardAirBendFactorK * 400.0 * 9.0 * 1000.0) / 24.0;
        double relForceErr = Math.Abs(res.ForceAdvisory!.ForceN!.Value - expectedForceN) / expectedForceN;
        Assert.InRange(relForceErr, 0.0, 0.01);
    }

    [Fact]
    public async Task Gb02AndGb03_CoreIpc_StepImport_NonSheetMetalPreservesState_CollisionInterlockBlocksStart_AndSwapUnblocks()
    {
        using var svc = new CoreApplicationService("PB-UIV2-01", TempDb(), new StubTransport(), () => 2_000);
        var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-uiv2", null, null));
        string lease = hs.LeaseId!;
        long rev = hs.CurrentSnapshotRevision;

        // 1. Positive .STEP import commits generated sheet-metal part
        var uChannelPoly = new (double X, double Y)[]
        {
            (0.0, 50.0), (0.0, 0.0), (100.0, 0.0), (100.0, 50.0),
            (97.0, 50.0), (97.0, 3.0), (3.0, 3.0), (3.0, 50.0),
        };
        string uStep = StepSheetMetalUnfolder.BuildExtrudedPolygonStep(uChannelPoly, 300.0, "U_Bracket_3mm", [3.0, 6.0]);
        var impOk = await SendAsync(svc, lease, "tok-step-ok", rev, "ImportStepPart", new
        {
            stepContent = uStep, fileName = "U_Bracket_3mm.step", kFactor = 0.44, commitPart = true
        });
        Assert.Equal(OperationOutcome.Committed, impOk.Receipt.Outcome);
        rev = impOk.CurrentSnapshotRevision;
        var unfoldDto = JsonSerializer.Deserialize<StepUnfoldResultDto>(CoreApplicationService.ExtractDataJson(impOk)!, ContractJson.DefaultOptions)!;
        Assert.True(unfoldDto.Ok && unfoldDto.DetectedBends.Count == 2);

        // 2. Negative .STEP import (solid cube) fails closed with ERR_NON_SHEET_METAL and preserves active part
        string solidStep = StepSheetMetalUnfolder.BuildExtrudedPolygonStep([(0, 0), (50, 0), (50, 50), (0, 50)], 50.0, "SolidCube");
        var impBad = await SendAsync(svc, lease, "tok-step-bad", rev, "ImportStepPart", new
        {
            stepContent = solidStep, fileName = "SolidCube.step", kFactor = 0.44, commitPart = true
        });
        Assert.Equal(OperationOutcome.NotCommitted, impBad.Receipt.Outcome);
        Assert.Contains(StepUnfoldResultDto.NonSheetMetalErrorCode, impBad.ValidationErrors);
        Assert.Equal(rev, impBad.CurrentSnapshotRevision);

        // 3. Save colliding 4-bend box -> StartCycle MUST be blocked by SEQUENCE_COLLISION_INTERLOCK
        var collidingPart = new PartProgramDto(
            "PART-COLLIDE-4", "Box Colliding", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
            [
                new BendStepDto(1, 90.0, 400.0, 70.0, 0.0, 800.0, 1200.0, 35.0, 10.0, 200, 0.0, 0.0, null, null, 1, "C=2;DIR=UP;FLIP=0;ST=1;LEG=70.00", null),
                new BendStepDto(2, 90.0, 400.0, 200.0, 0.0, 800.0, 1200.0, 35.0, 10.0, 200, 0.0, 0.0, null, null, 1, "C=3;DIR=UP;FLIP=0;ST=1;LEG=200.00", null),
                new BendStepDto(3, 90.0, 400.0, 30.0, 0.0, 800.0, 1200.0, 35.0, 10.0, 200, 0.0, 0.0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1;LEG=30.00", null),
                new BendStepDto(4, 90.0, 400.0, 70.0, 0.0, 800.0, 1200.0, 35.0, 10.0, 200, 0.0, 0.0, null, null, 1, "C=4;DIR=UP;FLIP=0;ST=1;LEG=70.00", null),
            ]);
        var saveCol = await SendAsync(svc, lease, "tok-save-col", rev, "SavePart", collidingPart);
        Assert.Equal(OperationOutcome.Committed, saveCol.Receipt.Outcome);
        rev = saveCol.CurrentSnapshotRevision;

        var startBlocked = await SendAsync(svc, lease, "tok-start-blk", rev, "TransportCommand", new { operation = "StartCycle", parametersJson = "{}" });
        Assert.Equal(OperationOutcome.NotCommitted, startBlocked.Receipt.Outcome);
        Assert.Contains("SEQUENCE_COLLISION_INTERLOCK", startBlocked.ValidationErrors);

        // 4. Reorder via SWAP (1<->3, 2<->4) -> clears collision and unblocks StartCycle!
        var swap1 = await SendAsync(svc, lease, "tok-swap-1", rev, "ReorderBendSequence", new { partId = "PART-COLLIDE-4", operation = "SWAP", stepA = 1, stepB = 3 });
        Assert.Equal(OperationOutcome.Committed, swap1.Receipt.Outcome);
        rev = swap1.CurrentSnapshotRevision;
        var swap2 = await SendAsync(svc, lease, "tok-swap-2", rev, "ReorderBendSequence", new { partId = "PART-COLLIDE-4", operation = "SWAP", stepA = 2, stepB = 4 });
        Assert.Equal(OperationOutcome.Committed, swap2.Receipt.Outcome);
        rev = swap2.CurrentSnapshotRevision;

        var evalAfter = JsonSerializer.Deserialize<BendSequenceEvaluationDto>(CoreApplicationService.ExtractDataJson(swap2)!, ContractJson.DefaultOptions)!;
        Assert.True(evalAfter.AllStepsClear && evalAfter.AutoStartPermitted);

        var startOk = await SendAsync(svc, lease, "tok-start-ok", rev, "TransportCommand", new { operation = "StartCycle", parametersJson = "{}" });
        Assert.Equal(OperationOutcome.Committed, startOk.Receipt.Outcome);
        rev = startOk.CurrentSnapshotRevision;

        // 5. SetViewportFocus (UP-03 Ghost Upper Tool + Crease Highlight)
        var vpRes = await SendAsync(svc, lease, "tok-vp-focus", rev, "SetViewportFocus", new { ghostUpperTool = true, creaseHighlight = true, cameraPreset = "TOOLING_FOCUS" });
        Assert.Equal(OperationOutcome.Committed, vpRes.Receipt.Outcome);
        rev = vpRes.CurrentSnapshotRevision;
        var vpDto = JsonSerializer.Deserialize<ViewportFocusStateDto>(CoreApplicationService.ExtractDataJson(vpRes)!, ContractJson.DefaultOptions)!;
        Assert.True(vpDto.GhostUpperTool && vpDto.CreaseHighlight);
        Assert.Equal("TOOLING_FOCUS", vpDto.CameraPreset);

        // 6. Safety regression check: 1-bend part on undersized tool station MUST also trigger SEQUENCE_COLLISION_INTERLOCK
        var oneBendPart = new PartProgramDto(
            "PART-1BEND-SHORT", "Single Bend 1000mm", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
            [new BendStepDto(1, 90.0, 1000.0, 50.0, 0.0, 200.0, 800.0, 35.0, 10.0, 200, 0.0, 0.0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1;LEG=50.00", null)]);
        var save1 = await SendAsync(svc, lease, "tok-save-1b", rev, "SavePart", oneBendPart);
        Assert.Equal(OperationOutcome.Committed, save1.Receipt.Outcome);
        rev = save1.CurrentSnapshotRevision;

        var cfgShort = await SendAsync(svc, lease, "tok-cfg-short", rev, "ConfigureToolStations", new
        {
            partId = "PART-1BEND-SHORT",
            stations = new[] { new ToolStationSegmentDto("ST-1", 1, "PUNCH-STD-86", "DIE-V24-88", 500.0, 200.0, false, 10.0, [200.0]) }
        });
        Assert.Equal(OperationOutcome.Committed, cfgShort.Receipt.Outcome);
        Assert.True(cfgShort.CurrentSnapshotRevision > rev);
        rev = cfgShort.CurrentSnapshotRevision;

        var start1Blocked = await SendAsync(svc, lease, "tok-start-1blk", rev, "TransportCommand", new { operation = "StartCycle", parametersJson = "{}" });
        Assert.Equal(OperationOutcome.NotCommitted, start1Blocked.Receipt.Outcome);
        Assert.Contains("SEQUENCE_COLLISION_INTERLOCK", start1Blocked.ValidationErrors);

        // 7. SidecarUnfold passthrough preserves non-parallel FoilTree + holes & blocks 2D self-overlap
        var f0 = new FoilFlangeNodeDto(0, null, null, true, [new(0, 0, 0), new(80, 0, 0), new(80, 100, 0), new(0, 100, 0)], [0, 1, 2, 0, 2, 3], [new(0, 0, 0), new(80, 0, 0)], new(0, 0, 1));
        var f1 = new FoilFlangeNodeDto(1, 0, "B1", false, [new(80, 0, 0), new(130, 0, 0), new(130, 100, 0), new(80, 100, 0)], [0, 1, 2, 0, 2, 3], [new(80, 0, 0), new(130, 0, 0)], new(0, 0, 1));
        var foilSc = new FoilHingeTreeDto("Sidecar_Hopper", 2.0, 0, false, [f0, f1], [new("B1", 1, 0, 1, new(80, 50, 0), new(0, 1, 0), new(1, 0, 0), 90, 90, 1, 2, 4.5, 100, "SIMPLE", false)]);
        var flatSc = new FlatPattern2DDto([new(0, 0), new(130, 0), new(130, 100), new(0, 100)], [[new(20, 20), new(30, 20), new(30, 30), new(20, 30)]], [], [], 130, 100, 12900, false, []);
        var scDto = new StepUnfoldResultDto(true, null, "Sidecar_Hopper", 2.0, 130, 100, 0.44, flatSc.OuterContour2D, [new(1, 90, 2, 100, 80, 4.5, 3.5, "UP")], null, flatSc, foilSc, "BENT_SHEET", []);
        var impSc = await SendAsync(svc, lease, "tok-sc-ok", rev, "ImportStepPart", new { fileName = "hopper.step", sidecarUnfold = scDto, commitPart = true });
        Assert.Equal(OperationOutcome.Committed, impSc.Receipt.Outcome);
        rev = impSc.CurrentSnapshotRevision;
        var outSc = JsonSerializer.Deserialize<StepUnfoldResultDto>(CoreApplicationService.ExtractDataJson(impSc)!, ContractJson.DefaultOptions)!;
        Assert.False(outSc.FoilTree!.AllBendsParallel);
        Assert.Single(outSc.FlatPattern2D!.InnerHoleLoops2D);

        var evalSc = await SendAsync(svc, lease, "tok-sc-eval", rev, "EvaluateBendSequence", new { partId = outSc.GeneratedPart!.PartId });
        var evalDto = JsonSerializer.Deserialize<BendSequenceEvaluationDto>(CoreApplicationService.ExtractDataJson(evalSc)!, ContractJson.DefaultOptions)!;
        Assert.NotNull(evalDto.Steps[0].Diagnostic);
        Assert.Equal("BVH_3D_4LEVEL", evalDto.Steps[0].Diagnostic!.PathMode);

        // Self-overlap blank MUST be blocked from committing a bend program (kb/02 §4.6)
        var ovDto = scDto with { PartName = "Overlap_Trap", FlatPattern2D = flatSc with { HasSelfOverlap = true, OverlapPairs = ["F0-F1"] } };
        var impOv = await SendAsync(svc, lease, "tok-sc-ov", rev, "ImportStepPart", new { fileName = "overlap.step", sidecarUnfold = ovDto, commitPart = true });
        Assert.Equal(OperationOutcome.NotCommitted, impOv.Receipt.Outcome);
        Assert.Contains("ERR_FLAT_SELF_OVERLAP", impOv.ValidationErrors);
    }
}
