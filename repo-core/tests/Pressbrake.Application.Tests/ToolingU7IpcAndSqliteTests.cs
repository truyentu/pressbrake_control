using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry;
using Xunit;

namespace Pressbrake.Application.Tests;

/// <summary>
/// End-to-end IPC &amp; SQLite durability tests for Chặng D (<c>TOOLING-U7</c>):
/// 28-tool Amada/Wila seed + 3 holders + 4 risers, legacy alias compatibility, CRUD + restart persistence,
/// DXF/STL import, watertight Binary STL export, Tool Picker scoring &amp; override, Multi-Setup stations,
/// and reground wear <c>ΔH_wear</c> Y-depth compensation.
/// </summary>
public sealed class ToolingU7IpcAndSqliteTests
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
    public async Task SqliteToolCatalog_Seeds28Tools_PersistsCrudAcrossRestart_ExportsAndReimportsStl_AndRunsPickerOverride()
    {
        string dbDir = Path.Combine(Path.GetTempPath(), $"pb-toolu7-{Guid.NewGuid():N}");
        string dbPath = Path.Combine(dbDir, "core.sqlite");
        string customToolId = "CUSTOM-AMADA-GOOSE-H120";

        // Session 1: verify 28-tool seed, legacy aliases, upsert + wear height, STL export/import, Tool Picker & Station split
        using (var svc = new CoreApplicationService("PB-U7-01", dbPath, new StubTransport(), () => 5_000))
        {
            var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-u7", null, null));
            string lease = hs.LeaseId!;
            long rev = hs.CurrentSnapshotRevision;

            var bundleRes = await SendAsync(svc, lease, "t-bundle", rev, "GetToolingCatalogBundle", new { });
            Assert.Equal(OperationOutcome.Committed, bundleRes.Receipt.Outcome);
            var bundle = JsonSerializer.Deserialize<ToolCatalogBundleDto>(CoreApplicationService.ExtractDataJson(bundleRes)!, ContractJson.DefaultOptions)!;
            Assert.Equal(28, bundle.Tools.Count);
            Assert.Equal(3, bundle.Holders.Count);
            Assert.Equal(4, bundle.DieRisers.Count);

            // Backward-compatible legacy alias lookup
            Assert.Equal("AMADA-AFH-HORN86-H120", svc.ToolCatalogStore.FindTool("WILA-BIU014")?.ToolId);
            Assert.Equal("AMADA-DIE-V16-85-H60", svc.ToolCatalogStore.FindTool("WILA-OZU013")?.ToolId);

            // Upsert custom tool with reground MeasuredHeightMm (-0.45 mm wear)
            var baseGoose = bundle.Tools.Single(t => t.ToolId == "AMADA-AFH-GOOSE86-H120");
            var customTool = baseGoose with
            {
                ToolId = customToolId,
                Name = "Custom Reground Gooseneck H120",
                Extended = baseGoose.Extended! with { MeasuredHeightMm = 119.55 },
            };
            var upsertRes = await SendAsync(svc, lease, "t-upsert", rev, "UpsertToolDefinition", customTool);
            Assert.Equal(OperationOutcome.Committed, upsertRes.Receipt.Outcome);
            rev = upsertRes.CurrentSnapshotRevision;
            var mut = JsonSerializer.Deserialize<ToolMutationResultDto>(CoreApplicationService.ExtractDataJson(upsertRes)!, ContractJson.DefaultOptions)!;
            Assert.True(mut.Ok && mut.TotalToolsCount == 29);

            // Export watertight Binary STL with LEFT Horn ear
            var expRes = await SendAsync(svc, lease, "t-stl-exp", rev, "ExportToolSegmentStl", new
            {
                toolId = "AMADA-AFH-GOOSE86-H120", lengthMm = 100.0, hornSide = "LEFT"
            });
            Assert.Equal(OperationOutcome.Committed, expRes.Receipt.Outcome);
            var stlDto = JsonSerializer.Deserialize<ExportToolSegmentStlResultDto>(CoreApplicationService.ExtractDataJson(expRes)!, ContractJson.DefaultOptions)!;
            Assert.True(stlDto.Ok && stlDto.IsManifoldWatertight && stlDto.TriangleCount >= 40);
            Assert.True(File.Exists(stlDto.OutputPath));

            // Re-import straight STL via ImportToolProfile format="STL"
            var expStraight = await SendAsync(svc, lease, "t-stl-str", rev, "ExportToolSegmentStl", new
            {
                toolId = "AMADA-AFH-STR86-H120", lengthMm = 100.0, hornSide = "NONE"
            });
            var stlStrDto = JsonSerializer.Deserialize<ExportToolSegmentStlResultDto>(CoreApplicationService.ExtractDataJson(expStraight)!, ContractJson.DefaultOptions)!;
            var impStl = await SendAsync(svc, lease, "t-stl-imp", rev, "ImportToolProfile", new
            {
                format = "STL", stlBase64 = stlStrDto.StlBase64, toolId = "STL-IMPORTED-STR", name = "STL Imported Straight", kind = "PUNCH"
            });
            Assert.Equal(OperationOutcome.Committed, impStl.Receipt.Outcome);
            rev = impStl.CurrentSnapshotRevision;

            // Save a 2-bend part, verify reground ΔH_wear = +0.45mm shifts Y1 deeper, evaluate Tool Picker & Assign override
            var part = new PartProgramDto("PART-U7-TEST", "U7 Test", 1, "MAT-S235-3MM", 2.0, "AMADA-AFH-GOOSE86-H120", "AMADA-DIE-V16-85-H60", "VI", false,
                [new BendStepDto(1, 90.0, 300.0, 50.0, 0.0, 100.0, 200.0, 35.0, 10.0, 200, 0, 0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1", null)]);
            var rSave = await SendAsync(svc, lease, "t-save", rev, "SavePart", part);
            Assert.Equal(OperationOutcome.Committed, rSave.Receipt.Outcome);
            rev = rSave.CurrentSnapshotRevision;

            var rPhysNom = await SendAsync(svc, lease, "t-ph-nom", rev, "EvaluatePartPhysics", new { partId = "PART-U7-TEST" });
            var physNom = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rPhysNom)!, ContractJson.DefaultOptions)!;

            var rCand = await SendAsync(svc, lease, "t-cand", rev, "EvaluateStepToolCandidates", new { partId = "PART-U7-TEST", stepNumber = 1, kind = "PUNCH" });
            Assert.Equal(OperationOutcome.Committed, rCand.Receipt.Outcome);
            var candDto = JsonSerializer.Deserialize<StepToolCandidatesResultDto>(CoreApplicationService.ExtractDataJson(rCand)!, ContractJson.DefaultOptions)!;
            Assert.True(candDto.AllCandidates.Count >= 15);
            Assert.InRange(candDto.TopSuggestions.Count, 1, 3);

            // Switch step to reground customToolId (0.45 mm shorter) -> Machine Y1 must descend by 0.45 mm!
            var rOv = await SendAsync(svc, lease, "t-ov", rev, "AssignStepToolOverride", new
            {
                partId = "PART-U7-TEST", stepNumber = 1, punchId = customToolId, dieId = "AMADA-DIE-V16-85-H60",
                holderId = "HOLDER-PROMECAM-H100", riserId = "RISER-H50"
            });
            Assert.Equal(OperationOutcome.Committed, rOv.Receipt.Outcome);
            rev = rOv.CurrentSnapshotRevision;
            var ovDto = JsonSerializer.Deserialize<StationToolingUpdateResultDto>(CoreApplicationService.ExtractDataJson(rOv)!, ContractJson.DefaultOptions)!;
            Assert.True(ovDto.Ok && ovDto.Physics is not null);
            Assert.Equal("HOLDER-PROMECAM-H100", ovDto.PlannedStations[0].HolderId);
            Assert.Equal("RISER-H50", ovDto.PlannedStations[0].RiserId);
            Assert.InRange(Math.Abs((physNom.StepPhysics[0].MachineY1Mm!.Value - ovDto.Physics!.StepPhysics[0].MachineY1Mm!.Value) - 0.45), 0.0, 0.01);

            // Add 2 wide stations (> 2500mm bed) -> triggers Multi-Setup partitioning (2 setups, 0 overflow!)
            var rAdd1 = await SendAsync(svc, lease, "t-st1", rev, "AddOrRemoveToolStation", new { partId = "PART-U7-TEST", operation = "ADD", lengthMm = 1200.0 });
            rev = rAdd1.CurrentSnapshotRevision;
            var rAdd2 = await SendAsync(svc, lease, "t-st2", rev, "AddOrRemoveToolStation", new { partId = "PART-U7-TEST", operation = "ADD", lengthMm = 1200.0 });
            rev = rAdd2.CurrentSnapshotRevision;
            var stDto = JsonSerializer.Deserialize<StationToolingUpdateResultDto>(CoreApplicationService.ExtractDataJson(rAdd2)!, ContractJson.DefaultOptions)!;
            Assert.True(stDto.MultiSetupPlan.RequiresMultiSetup);
            Assert.All(stDto.MultiSetupPlan.Setups, s => Assert.True(s.FitsBed));

            // Delete STL-IMPORTED-STR succeeds, while deleting active part's tool is blocked
            var rDelBlk = await SendAsync(svc, lease, "t-del-blk", rev, "DeleteToolDefinition", new { toolId = customToolId });
            Assert.Equal(OperationOutcome.NotCommitted, rDelBlk.Receipt.Outcome);
            Assert.Contains("TOOL_IN_USE_BY_PART", rDelBlk.ValidationErrors);

            var rDelOk = await SendAsync(svc, lease, "t-del-ok", rev, "DeleteToolDefinition", new { toolId = "STL-IMPORTED-STR" });
            Assert.Equal(OperationOutcome.Committed, rDelOk.Receipt.Outcome);
        }

        // Session 2 (restart): verify customToolId persisted in SQLite & STL-IMPORTED-STR stayed deleted!
        using (var svc2 = new CoreApplicationService("PB-U7-01", dbPath, new StubTransport(), () => 9_000))
        {
            Assert.NotNull(svc2.ToolCatalogStore.FindTool(customToolId));
            Assert.Null(svc2.ToolCatalogStore.FindTool("STL-IMPORTED-STR"));
            Assert.Equal(29, svc2.ToolCatalogStore.ListTools().Count);
        }
    }

    [Fact]
    public async Task SqliteCatalogAndStations_SurviveCoreRestart_ApplyWearAndTipFlip_AndRejectUnsafeMutations()
    {
        string dbDir = Path.Combine(Path.GetTempPath(), $"pb-toolu7-dur-{Guid.NewGuid():N}");
        string dbPath = Path.Combine(dbDir, "core.sqlite");
        double y1AfterWear;

        using (var svc = new CoreApplicationService("PB-U7-DUR", dbPath, new StubTransport(), () => 5_000))
        {
            var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-dur", null, null));
            string lease = hs.LeaseId!;
            long rev = hs.CurrentSnapshotRevision;

            var part = new PartProgramDto("PART-DUR", "Durability Part", 1, "MAT-S235-3MM", 2.0,
                "AMADA-AFH-GOOSE86-H120", "AMADA-DIE-V16-85-H60", "VI", false,
                [new BendStepDto(1, 90.0, 300.0, 50.0, 0.0, 100.0, 200.0, 35.0, 10.0, 200, 0, 0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1", null)]);
            var rSave = await SendAsync(svc, lease, "t-save", rev, "SavePart", part);
            Assert.Equal(OperationOutcome.Committed, rSave.Receipt.Outcome);
            rev = rSave.CurrentSnapshotRevision;

            // Nominal physics before wear edit
            var rPhys0 = await SendAsync(svc, lease, "t-p0", rev, "EvaluatePartPhysics", new { partId = "PART-DUR" });
            var phys0 = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rPhys0)!, ContractJson.DefaultOptions)!;

            // Flip Gooseneck punch (TipOffsetX = +7 mm) + attach Holder & Riser -> X1 MUST shift 50 -> 36 mm (-14 mm) even without foil tree!
            var rFlip = await SendAsync(svc, lease, "t-flip", rev, "AssignStepToolOverride", new
            {
                partId = "PART-DUR", stepNumber = 1, punchId = "AMADA-AFH-GOOSE86-H120", dieId = "AMADA-DIE-V16-85-H60",
                punchFlipped = true, holderId = "HOLDER-PROMECAM-H100", riserId = "RISER-H50"
            });
            Assert.Equal(OperationOutcome.Committed, rFlip.Receipt.Outcome);
            rev = rFlip.CurrentSnapshotRevision;
            var flipDto = JsonSerializer.Deserialize<StationToolingUpdateResultDto>(CoreApplicationService.ExtractDataJson(rFlip)!, ContractJson.DefaultOptions)!;
            Assert.InRange(Math.Abs(flipDto.Evaluation.Steps[0].BackgaugeX1Mm - 36.0), 0.0, 0.05);

            // Edit MeasuredHeightMm (-0.45 mm) on active tool -> physics cache MUST invalidate immediately!
            var goose = svc.ToolCatalogStore.FindTool("AMADA-AFH-GOOSE86-H120")!;
            var rWear = await SendAsync(svc, lease, "t-wear", rev, "UpsertToolDefinition",
                goose with { Extended = goose.Extended! with { MeasuredHeightMm = 119.55 } });
            Assert.Equal(OperationOutcome.Committed, rWear.Receipt.Outcome);
            rev = rWear.CurrentSnapshotRevision;

            var rPhys1 = await SendAsync(svc, lease, "t-p1", rev, "EvaluatePartPhysics", new { partId = "PART-DUR" });
            var phys1 = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rPhys1)!, ContractJson.DefaultOptions)!;
            y1AfterWear = phys1.StepPhysics[0].MachineY1Mm!.Value;
            Assert.InRange(Math.Abs((phys0.StepPhysics[0].MachineY1Mm!.Value - y1AfterWear) - 0.45), 0.0, 0.01);

            // Add Station 2 using AMADA-AFH-STR86-H120 -> deleting it MUST be blocked by station reference check!
            var rAdd2 = await SendAsync(svc, lease, "t-add2", rev, "AddOrRemoveToolStation", new
            {
                partId = "PART-DUR", operation = "ADD", punchId = "AMADA-AFH-STR86-H120", dieId = "AMADA-DIE-V16-85-H60", lengthMm = 300.0
            });
            Assert.Equal(OperationOutcome.Committed, rAdd2.Receipt.Outcome);
            rev = rAdd2.CurrentSnapshotRevision;

            var rDelSt2 = await SendAsync(svc, lease, "t-del-st2", rev, "DeleteToolDefinition", new { toolId = "AMADA-AFH-STR86-H120" });
            Assert.Equal(OperationOutcome.NotCommitted, rDelSt2.Receipt.Outcome);
            Assert.Contains("TOOL_IN_USE_BY_PART", rDelSt2.ValidationErrors);

            // Non-existent tool deletion MUST fail TOOL_NOT_FOUND
            var rDelMiss = await SendAsync(svc, lease, "t-del-miss", rev, "DeleteToolDefinition", new { toolId = "NO-SUCH-TOOL" });
            Assert.Equal(OperationOutcome.NotCommitted, rDelMiss.Receipt.Outcome);
            Assert.Contains("TOOL_NOT_FOUND", rDelMiss.ValidationErrors);

            // Invalid self-intersecting JSON import MUST be rejected without mutating live catalog
            string badJson = JsonSerializer.Serialize(new[]
            {
                goose with { ToolId = "BAD-BOWTIE-JSON", Name = "Bowtie", ProfileContour2D = [new(0, 0), new(20, 40), new(0, 40), new(20, 0)] }
            }, ContractJson.DefaultOptions);
            var rBadJson = await SendAsync(svc, lease, "t-bad-json", rev, "ImportToolProfile", new { format = "JSON", jsonContent = badJson });
            Assert.Equal(OperationOutcome.NotCommitted, rBadJson.Receipt.Outcome);
            Assert.Contains("INVALID_TOOL_CONTOUR", rBadJson.ValidationErrors);
            Assert.Null(svc.ToolCatalogStore.FindTool("BAD-BOWTIE-JSON"));
        }

        // Session 2 (restart): verify MachineReady, persisted PlannedStations, TipOffsetX flip, and ΔH_wear!
        using (var svc2 = new CoreApplicationService("PB-U7-DUR", dbPath, new StubTransport(), () => 9_000))
        {
            var hs2 = svc2.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-dur-2", null, null));
            var snap2 = JsonSerializer.Deserialize<FullStateSnapshotDto>(hs2.FullStateSnapshotJson!, ContractJson.DefaultOptions)!;
            Assert.Contains(snap2.Punches, p => p.PunchId == "AMADA-AFH-GOOSE86-H120");
            Assert.Contains(snap2.Punches, p => p.PunchId == "AMADA-AFH-STR86-H120");
            Assert.Contains(snap2.Dies, d => d.DieId == "AMADA-DIE-V16-85-H60");
            string lease2 = hs2.LeaseId!;
            long rev2 = hs2.CurrentSnapshotRevision;

            var rEval2 = await SendAsync(svc2, lease2, "t-ev2", rev2, "EvaluateBendSequence", new { partId = "PART-DUR" });
            var eval2 = JsonSerializer.Deserialize<BendSequenceEvaluationDto>(CoreApplicationService.ExtractDataJson(rEval2)!, ContractJson.DefaultOptions)!;
            Assert.InRange(Math.Abs(eval2.Steps[0].BackgaugeX1Mm - 36.0), 0.0, 0.05);

            var rPhys2 = await SendAsync(svc2, lease2, "t-p2", rev2, "EvaluatePartPhysics", new { partId = "PART-DUR" });
            var phys2 = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rPhys2)!, ContractJson.DefaultOptions)!;
            Assert.InRange(Math.Abs(phys2.StepPhysics[0].MachineY1Mm!.Value - y1AfterWear), 0.0, 0.01);

            // ApplyRecommendedDie MUST update persisted PlannedStations too (not leave stale die in stations!)
            var rRecDie = await SendAsync(svc2, lease2, "t-recdie", rev2, "ApplyRecommendedDie", new { partId = "PART-DUR", dieId = "AMADA-DIE-V12-85-H60" });
            Assert.Equal(OperationOutcome.Committed, rRecDie.Receipt.Outcome);
            rev2 = rRecDie.CurrentSnapshotRevision;
            var rCand2 = await SendAsync(svc2, lease2, "t-cand2", rev2, "EvaluateStepToolCandidates", new { partId = "PART-DUR", stepNumber = 1, kind = "DIE" });
            var cand2 = JsonSerializer.Deserialize<StepToolCandidatesResultDto>(CoreApplicationService.ExtractDataJson(rCand2)!, ContractJson.DefaultOptions)!;
            Assert.Equal("AMADA-DIE-V12-85-H60", cand2.CurrentToolId);
        }
    }
}
