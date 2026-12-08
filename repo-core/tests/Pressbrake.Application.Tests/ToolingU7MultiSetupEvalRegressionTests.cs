using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry.Planning;
using Xunit;

namespace Pressbrake.Application.Tests;

/// <summary>
/// Round-2 regression tests for <see cref="UiV2CadCamService.Evaluate"/> and <c>AddOrRemoveToolStation</c>:
/// ensures adding a 4th station that splits into Setup 1 (S1..S3) + Setup 2 (S4) does NOT trigger
/// false <c>STATION_OVERLAP</c> (<c>TOOL_STATION</c>) collisions on Steps 1–2, while genuine
/// intra-setup overlap in Setup 1 still blocks with <c>STATION_OVERLAP</c>.
/// </summary>
public sealed class ToolingU7MultiSetupEvalRegressionTests
{
    private sealed class StubTransport : ITransport
    {
        private long _seq = 1;
        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct = default) =>
            Task.FromResult(new TelemetryFrame(1, ++_seq, 100, 100, "MONOTONIC_OK", "Idle", true, []));
        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct = default) =>
            Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, 1));
    }

    private static Task<CommandResult> SendAsync(
        CoreApplicationService svc, string lease, string token, long rev, string action, object payload) =>
        svc.ExecuteCommandAsync(new CommandEnvelope(
            token, ProtocolVersion.Current, new SessionBinding(svc.MachineId, "Y1Y2", lease, svc.CurrentBootId),
            rev, lease, action, JsonSerializer.Serialize(payload, ContractJson.DefaultOptions)), CancellationToken.None);

    [Fact]
    public void UiV2CadCamService_Add4StationsSplittingIntoTwoSetups_PreservesStep1And2Clear_WhileSameSetupOverlapBlocks()
    {
        var svc = new UiV2CadCamService();
        var profile = MachineProfileState.CreateDefaultDualY1Y2("PB-1250") with { BedLengthMm = 1250.0 };
        var pCat = svc.Catalog.FindById("AMADA-AFH-ACUTE30-H120")!;
        var dCat = svc.Catalog.FindById("AMADA-DIE-V16-85-H60")!;
        var punches = new Dictionary<string, PunchSnapshot> { [pCat.ToolId] = ToolingCatalog.ToPunchSnapshot(pCat) };
        var dies = new Dictionary<string, DieSnapshot> { [dCat.ToolId] = ToolingCatalog.ToDieSnapshot(dCat) };

        var part = new PartProgramDto(
            "PART-L405-MS", "Multi-Setup Live Repro", 1, "MAT-S235-3MM", 2.0,
            pCat.ToolId, dCat.ToolId, "VI", false,
            [
                new BendStepDto(1, 90.0, 240.0, 40.0, 0.0, 120.0, 300.0, 35.0, 10.0, 200, 0, 0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1;LEG=40.00", null),
                new BendStepDto(2, 90.0, 240.0, 140.0, 0.0, 120.0, 300.0, 35.0, 10.0, 200, 0, 0, null, null, 1, "C=2;DIR=UP;FLIP=0;ST=1;LEG=140.00", null),
            ]);

        // Initial 1 station (250 mm) -> Steps 1 & 2 clear
        var evalInitial = svc.Evaluate(part, profile, punches, dies);
        Assert.True(evalInitial.AllStepsClear);

        // Add 3 stations of 350 mm each on 1250 mm bed -> S1(250)+S2(350)+S3(350)+2*60=1070 in Setup 1, S4(350) in Setup 2 (z=625)
        svc.AddOrRemoveToolStation(part, profile, "ADD", punchId: pCat.ToolId, dieId: dCat.ToolId, lengthMm: 350.0);
        svc.AddOrRemoveToolStation(part, profile, "ADD", punchId: pCat.ToolId, dieId: dCat.ToolId, lengthMm: 350.0);
        var (stations, multiPlan, _) = svc.AddOrRemoveToolStation(part, profile, "ADD", punchId: pCat.ToolId, dieId: dCat.ToolId, lengthMm: 350.0);

        Assert.Equal(4, stations.Count);
        Assert.True(multiPlan.RequiresMultiSetup);
        Assert.Equal(2, multiPlan.TotalSetups);
        Assert.Equal(1, stations[0].SetupNumber);
        Assert.Equal(2, stations[3].SetupNumber);

        // Evaluate after multi-setup split: Steps 1 & 2 MUST remain clear (no false STATION_OVERLAP!)
        var evalMulti = svc.Evaluate(part, profile, punches, dies);
        Assert.True(evalMulti.AllStepsClear, $"False collision after 2-setup split: {evalMulti.Steps[0].CollisionCode}");
        Assert.Equal(0, evalMulti.FirstCollisionStep);
        Assert.All(evalMulti.Steps, s => Assert.False(s.HasCollision));

        // Now force 2 stations in the SAME Setup 1 to overlap physically -> MUST block with STATION_OVERLAP
        PlannedStationDto[] overlappingSameSetup =
        [
            stations[0] with { SetupNumber = 1, ZStartMm = 100.0, ZCenterMm = 275.0, LengthMm = 350.0 },
            stations[1] with { SetupNumber = 1, ZStartMm = 300.0, ZCenterMm = 475.0, LengthMm = 350.0 },
        ];
        svc.SetPlannedStations(part.PartId, overlappingSameSetup);
        var evalOverlap = svc.Evaluate(part, profile, punches, dies);
        Assert.False(evalOverlap.AllStepsClear);
        Assert.Equal(1, evalOverlap.FirstCollisionStep);
        Assert.Equal("STATION_OVERLAP", evalOverlap.Steps[0].CollisionCode);
        Assert.Equal("TOOL_STATION", evalOverlap.Steps[0].CollidingElement);
    }

    [Fact]
    public async Task CoreIpc_AddOrRemoveToolStation_TwoSetupSplit_ReturnsClearEvaluationOnSetup1Steps()
    {
        string dbDir = Path.Combine(Path.GetTempPath(), $"pb-ms-ipc-{Guid.NewGuid():N}");
        string dbPath = Path.Combine(dbDir, "core.sqlite");
        using var svc = new CoreApplicationService("PB-MS-IPC", dbPath, new StubTransport(), () => 5_000);
        var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-ms", null, null));
        string lease = hs.LeaseId!;
        long rev = hs.CurrentSnapshotRevision;

        var part = new PartProgramDto("PART-MS-IPC", "IPC Multi-Setup", 1, "MAT-S235-3MM", 2.0,
            "AMADA-AFH-ACUTE30-H120", "AMADA-DIE-V16-85-H60", "VI", false,
            [
                new BendStepDto(1, 90.0, 240.0, 40.0, 0.0, 120.0, 300.0, 35.0, 10.0, 200, 0, 0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1;LEG=40.00", null),
                new BendStepDto(2, 90.0, 240.0, 140.0, 0.0, 120.0, 300.0, 35.0, 10.0, 200, 0, 0, null, null, 1, "C=2;DIR=UP;FLIP=0;ST=1;LEG=140.00", null),
            ]);
        var rSave = await SendAsync(svc, lease, "t-s", rev, "SavePart", part);
        Assert.Equal(OperationOutcome.Committed, rSave.Receipt.Outcome);
        rev = rSave.CurrentSnapshotRevision;

        // Default bed is 1250 mm: S1(250) + S2(350) + S3(350) = 1070 mm (Setup 1), S4(350) -> Setup 2 (z=625)
        var r1 = await SendAsync(svc, lease, "t-a1", rev, "AddOrRemoveToolStation", new { partId = part.PartId, operation = "ADD", lengthMm = 350.0 });
        rev = r1.CurrentSnapshotRevision;
        var r2 = await SendAsync(svc, lease, "t-a2", rev, "AddOrRemoveToolStation", new { partId = part.PartId, operation = "ADD", lengthMm = 350.0 });
        rev = r2.CurrentSnapshotRevision;
        var r3 = await SendAsync(svc, lease, "t-a3", rev, "AddOrRemoveToolStation", new { partId = part.PartId, operation = "ADD", lengthMm = 350.0 });
        Assert.Equal(OperationOutcome.Committed, r3.Receipt.Outcome);
        var dto = JsonSerializer.Deserialize<StationToolingUpdateResultDto>(CoreApplicationService.ExtractDataJson(r3)!, ContractJson.DefaultOptions)!;

        Assert.True(dto.MultiSetupPlan.RequiresMultiSetup);
        Assert.Equal(2, dto.MultiSetupPlan.TotalSetups);
        Assert.True(dto.Evaluation.AllStepsClear, $"Expected clear eval across 2 setups, got {dto.Evaluation.Steps[0].CollisionCode}");
        Assert.All(dto.Evaluation.Steps, s => Assert.False(s.HasCollision));
    }

    [Fact]
    public async Task CoreIpc_EvaluateStepToolCandidates_RespectsStationNumberOverride_AndSetupReferenceShutHeight()
    {
        string dbDir = Path.Combine(Path.GetTempPath(), $"pb-ms-cand-{Guid.NewGuid():N}");
        string dbPath = Path.Combine(dbDir, "core.sqlite");
        using var svc = new CoreApplicationService("PB-MS-CAND", dbPath, new StubTransport(), () => 5_000);
        var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-cand", null, null));
        string lease = hs.LeaseId!;
        long rev = hs.CurrentSnapshotRevision;

        var part = new PartProgramDto("PART-MS-CAND", "Station Override Picker", 1, "MAT-S235-3MM", 2.0,
            "AMADA-AFH-GOOSE86-H120", "AMADA-DIE-V16-85-H60", "VI", false,
            [new BendStepDto(1, 90.0, 240.0, 50.0, 0.0, 120.0, 300.0, 35.0, 10.0, 200, 0, 0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1;LEG=50.00", null)]);
        var rSave = await SendAsync(svc, lease, "t-s", rev, "SavePart", part);
        rev = rSave.CurrentSnapshotRevision;

        // Add Station 2 with V32 die + RISER-H50 (Shut-H = 120 + 60 + 50 = 230 mm -> Setup 2!)
        var rAdd = await SendAsync(svc, lease, "t-add2", rev, "AddOrRemoveToolStation", new
        {
            partId = part.PartId, operation = "ADD",
            punchId = "AMADA-AFH-GOOSE86-H120", dieId = "AMADA-DIE-V32-85-H60", riserId = "RISER-H50", lengthMm = 350.0,
        });
        Assert.Equal(OperationOutcome.Committed, rAdd.Receipt.Outcome);
        rev = rAdd.CurrentSnapshotRevision;

        // Evaluate candidates specifically for Station 2 (Setup 2, V32, Shut-H 230 mm)
        var rCand = await SendAsync(svc, lease, "t-c2", rev, "EvaluateStepToolCandidates", new
        {
            partId = part.PartId, stepNumber = 1, kind = "DIE", stationNumber = 2,
        });
        Assert.Equal(OperationOutcome.Committed, rCand.Receipt.Outcome);
        var cand = JsonSerializer.Deserialize<StepToolCandidatesResultDto>(CoreApplicationService.ExtractDataJson(rCand)!, ContractJson.DefaultOptions)!;
        Assert.Equal("AMADA-DIE-V32-85-H60", cand.CurrentToolId);
        Assert.Equal(230.0, cand.ReferenceShutHeightMm, 1);

        // Overwriting via legacy SetStations MUST clear stale Setup 2 mapping so overlapping [S1, S2] blocks!
        var rCfg = await SendAsync(svc, lease, "t-cfg", rev, "ConfigureToolStations", new
        {
            partId = part.PartId,
            stations = new ToolStationSegmentDto[]
            {
                new("ST-1", 1, "AMADA-AFH-GOOSE86-H120", "AMADA-DIE-V16-85-H60", 100.0, 350.0, false, 25.0, [350.0]),
                new("ST-2", 2, "AMADA-AFH-GOOSE86-H120", "AMADA-DIE-V32-85-H60", 250.0, 350.0, false, 25.0, [350.0]),
            },
        });
        Assert.Equal(OperationOutcome.Committed, rCfg.Receipt.Outcome);
        var evCfg = JsonSerializer.Deserialize<BendSequenceEvaluationDto>(CoreApplicationService.ExtractDataJson(rCfg)!, ContractJson.DefaultOptions)!;
        Assert.False(evCfg.AllStepsClear);
        Assert.Equal("STATION_OVERLAP", evCfg.Steps[0].CollisionCode);
    }
}
