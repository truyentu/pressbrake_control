using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Simulation.Geometry;
using Pressbrake.Simulation.Geometry.Planning;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class CamPlanningIpcTests
{
    private sealed class StubTransport : ITransport
    {
        private long _seq = 1;
        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct = default) =>
            Task.FromResult(new TelemetryFrame(1, ++_seq, 100, 100, "MONOTONIC_OK", "Idle", true, []));
        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct = default) =>
            Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, 1));
    }

    private static string TempDb() => Path.Combine(Path.GetTempPath(), $"pb-camb-ipc-{Guid.NewGuid():N}", "pb.sqlite");

    private static Task<CommandResult> SendAsync(
        CoreApplicationService svc, string lease, string token, long rev, string action, object payload) =>
        svc.ExecuteCommandAsync(new CommandEnvelope(
            token, ProtocolVersion.Current, new SessionBinding(svc.MachineId, "Y1Y2", lease, svc.CurrentBootId),
            rev, lease, action, JsonSerializer.Serialize(payload, ContractJson.DefaultOptions)), CancellationToken.None);

    [Fact]
    public async Task LiveIpc_ComputeCamSequence_ImportDxfAndJsonTool_AndManualMirrorSwap_WorkEndToEnd()
    {
        using var svc = new CoreApplicationService("PB-CAMB-01", TempDb(), new StubTransport(), () => 5_000);
        var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-camb", null, null));
        string lease = hs.LeaseId!;
        long rev = hs.CurrentSnapshotRevision;

        // 1. GetToolingCatalog returns commercial Wila/Promecam/Amada entries with C-Features
        var catRes = await SendAsync(svc, lease, "tok-cat", rev, "GetToolingCatalog", new { });
        Assert.Equal(OperationOutcome.Committed, catRes.Receipt.Outcome);
        var catalog = JsonSerializer.Deserialize<ToolCatalogEntryDto[]>(CoreApplicationService.ExtractDataJson(catRes)!, ContractJson.DefaultOptions)!;
        Assert.True(catalog.Length >= 10);
        Assert.Contains(catalog, t => t.CFeatures.Count > 0 && t.HasHornEndSegments);

        // 2. ImportToolProfile via 2D DXF extracts concave gooseneck C-Feature automatically
        const string gooseneckDxf = """
            0
            SECTION
            2
            HEADER
            9
            $INSUNITS
            70
            4
            0
            ENDSEC
            0
            SECTION
            2
            ENTITIES
            0
            LWPOLYLINE
            90
            11
            70
            1
            10
            0
            20
            0
            10
            10
            20
            18
            10
            16
            20
            22
            10
            16
            20
            100
            10
            22
            20
            105
            10
            22
            20
            120
            10
            -22
            20
            120
            10
            -22
            20
            105
            10
            5
            20
            96
            10
            5
            20
            22
            10
            -10
            20
            18
            0
            ENDSEC
            0
            EOF
            """;
        var impDxf = await SendAsync(svc, lease, "tok-imp-dxf", rev, "ImportToolProfile", new
        {
            format = "DXF", dxfContent = gooseneckDxf, toolId = "PUNCH-DXF-GOOSE-120",
            name = "Imported DXF Gooseneck H120", vendor = "CUSTOM", kind = "PUNCH", maxLoadKnPerM = 520.0
        });
        Assert.Equal(OperationOutcome.Committed, impDxf.Receipt.Outcome);
        rev = impDxf.CurrentSnapshotRevision;
        var dxfEntries = JsonSerializer.Deserialize<ToolCatalogEntryDto[]>(CoreApplicationService.ExtractDataJson(impDxf)!, ContractJson.DefaultOptions)!;
        Assert.Single(dxfEntries);
        Assert.Equal("GOOSENECK", dxfEntries[0].Shape);
        Assert.NotEmpty(dxfEntries[0].CFeatures);

        // 3. Import L4_05 return-channel STEP -> ComputeCamSequence resolves 3/3 CLEAR via Gooseneck C-Feature!
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "sidecar-g2-overlay", "backend", "tests", "golden_step", "parts", "L4_05_Trap_MidStroke_PunchBack_Collision_2mm.step")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        string stepText = File.ReadAllText(Path.Combine(dir!.FullName, "sidecar-g2-overlay", "backend", "tests", "golden_step", "parts", "L4_05_Trap_MidStroke_PunchBack_Collision_2mm.step"));

        var impStep = await SendAsync(svc, lease, "tok-l405", rev, "ImportStepPart", new
        {
            stepContent = stepText, fileName = "L4_05_Trap_MidStroke_PunchBack_Collision_2mm.step", kFactor = 0.44, commitPart = true
        });
        Assert.Equal(OperationOutcome.Committed, impStep.Receipt.Outcome);
        rev = impStep.CurrentSnapshotRevision;
        var unfold = JsonSerializer.Deserialize<StepUnfoldResultDto>(CoreApplicationService.ExtractDataJson(impStep)!, ContractJson.DefaultOptions)!;
        string partId = unfold.GeneratedPart!.PartId;

        // Pre-CAM physics with default DIE-V24-88 triggers DIE_BOTTOMING_INTERLOCK
        var prePhysRes = await SendAsync(svc, lease, "tok-pre-phys", rev, "EvaluatePartPhysics", new { partId });
        var prePhys = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(prePhysRes)!, ContractJson.DefaultOptions)!;
        Assert.True(prePhys.AnyDieBottomingInterlock);

        // Pass the FULL untruncated 44-char PartName to verify Core normalizes/resolves long STEP filenames seamlessly
        string rawPartName = unfold.PartName;
        var planRes = await SendAsync(svc, lease, "tok-plan", rev, "ComputeCamSequence", new { partId = rawPartName, timeBudgetMs = 1800, commitResult = true });
        Assert.Equal(OperationOutcome.Committed, planRes.Receipt.Outcome);
        rev = planRes.CurrentSnapshotRevision;
        var plan = JsonSerializer.Deserialize<CamSequencePlanResultDto>(CoreApplicationService.ExtractDataJson(planRes)!, ContractJson.DefaultOptions)!;
        Assert.True(plan.AllStepsClear, plan.InfeasibilityReason);
        Assert.True(plan.AutoStartPermitted);
        Assert.True(plan.ElapsedMs < 2000);
        Assert.Contains(plan.Stations, s => s.CFeatures.Count > 0);
        Assert.All(plan.Steps, s => Assert.True(s.Backgauge.Z2Mm - s.Backgauge.Z1Mm >= 60.0));

        // Post-CAM physics MUST immediately reflect CAM-selected V16 85° die (zero stale DIE_BOTTOMING_INTERLOCK!)
        var postPhysRes = await SendAsync(svc, lease, "tok-post-phys", rev, "EvaluatePartPhysics", new { partId });
        var postPhys = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(postPhysRes)!, ContractJson.DefaultOptions)!;
        Assert.False(postPhys.AnyDieBottomingInterlock);
        Assert.All(postPhys.StepPhysics, sp => { Assert.Equal(16.0, sp.DieOpeningVMm, 1); Assert.Equal(85.0, sp.DieAngleDeg, 1); });
        Assert.Contains("SHOP_BDT", postPhys.BdtSourceSummary);

        // 4. Explainable Infeasibility on impossible critical tolerance (De Vin pruning via IPC)
        var pruneRes = await SendAsync(svc, lease, "tok-prune", rev, "ComputeCamSequence", new
        {
            partId,
            commitResult = false,
            tolerances = new[] { new TolerancePruningEngine.CriticalToleranceSpec("DIM-CRIT", 0.10, 0.25, IsHardPrune: true) },
            processErrors = new TolerancePruningEngine.ProcessErrorSpec(0.20, 0.10, 0.50)
        });
        Assert.Equal(OperationOutcome.Committed, pruneRes.Receipt.Outcome);
        var prunedPlan = JsonSerializer.Deserialize<CamSequencePlanResultDto>(CoreApplicationService.ExtractDataJson(pruneRes)!, ContractJson.DefaultOptions)!;
        Assert.False(prunedPlan.AllStepsClear);
        Assert.True(prunedPlan.PrunedByTolerance > 0);
        Assert.Contains("TOL3_VIOLATION", prunedPlan.InfeasibilityReason);

        // 5. Manual Override: FLIP_PART (*1 <-> *2) and SWAP via ReorderBendSequence keeps live IPC synchronized
        var flipRes = await SendAsync(svc, lease, "tok-flip", rev, "ReorderBendSequence", new { partId, operation = "FLIP_PART", stepA = 1, stepB = 0 });
        Assert.Equal(OperationOutcome.Committed, flipRes.Receipt.Outcome);
        var evalAfterFlip = JsonSerializer.Deserialize<BendSequenceEvaluationDto>(CoreApplicationService.ExtractDataJson(flipRes)!, ContractJson.DefaultOptions)!;
        Assert.Equal(plan.Steps.Count, evalAfterFlip.Steps.Count);
    }
}
