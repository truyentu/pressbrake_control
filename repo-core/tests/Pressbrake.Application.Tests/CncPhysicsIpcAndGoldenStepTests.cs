using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry;
using Xunit;

namespace Pressbrake.Application.Tests;

/// <summary>
/// Live Core IPC integration for Chặng C (<c>CNC-U6</c>) + real Golden STEP verification on
/// <c>L3_08_Bump_LargeRadius_Arc_R60_2mm.step</c>, <c>L3_06_Hem_180deg_Closed_2mm.step</c>, and
/// <c>L3_07_Hem_180deg_Open_Gap2mm_2mm.step</c>.
/// </summary>
public sealed class CncPhysicsIpcAndGoldenStepTests
{
    private sealed class StubTransport : ITransport
    {
        private long _seq = 1;
        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct = default) =>
            Task.FromResult(new TelemetryFrame(1, ++_seq, 100, 100, "MONOTONIC_OK", "Idle", true, []));
        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct = default) =>
            Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, 1));
    }

    private static string TempDb()
    {
        string d = Path.Combine(Path.GetTempPath(), $"pb-cncu6-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        return Path.Combine(d, "core.sqlite");
    }

    private static string FindGoldenStep(string fileName)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string p = Path.Combine(dir.FullName, "sidecar-g2-overlay", "backend", "tests", "golden_step", "parts", fileName);
            if (File.Exists(p)) return p;
        }
        throw new FileNotFoundException(fileName);
    }

    private static async Task<CommandResult> SendAsync(
        CoreApplicationService svc, string lease, string token, long rev, string action, object payload)
    {
        var env = new CommandEnvelope(
            token, ProtocolVersion.Current,
            new SessionBinding(svc.MachineId, "Y1Y2", lease, svc.CurrentBootId),
            rev, lease, action, JsonSerializer.Serialize(payload, ContractJson.DefaultOptions));
        return await svc.ExecuteCommandAsync(env);
    }

    [Fact]
    public async Task LiveCoreIpc_PhysicsBottomingInterlock_RecommendedDie_1TrialJacobian_AndShopBdtPersistAcrossRestart()
    {
        string dbPath = TempDb();
        double? y1BeforeTrial = null, y1AfterTrial = null;
        using (var svc = new CoreApplicationService("PB-CNC-U6", dbPath, new StubTransport(), () => 5_000))
        {
            var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-cnc", null, null));
            Assert.True(hs.Accepted && hs.LeaseId is not null);
            string lease = hs.LeaseId!;
            long rev = hs.CurrentSnapshotRevision;

            // 1. Seed a 2-bend 2mm S235 part with 88-deg die (DIE-V24-88) -> MUST trigger DIE_BOTTOMING_INTERLOCK, recommend DIE-V16-85, & BLOCK StartCycle!
            var part = new PartProgramDto(
                "PART-S235-2MM", "S235 2mm 90deg", 1, "MAT-S235-3MM", 2.0,
                "PUNCH-STD-86", "DIE-V24-88", "VI", false,
                [
                    new BendStepDto(1, 90.0, 1000.0, 120.0, 0.0, 200.0, 800.0, 35.0, 10.0, 200, 0.0, 0.0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1;LEG=120.00", null),
                    new BendStepDto(2, 90.0, 1000.0, 120.0, 0.0, 200.0, 800.0, 35.0, 10.0, 200, 0.0, 0.0, null, null, 1, "C=2;DIR=DOWN;FLIP=0;ST=1;LEG=120.00", null),
                ]);
            var rSave = await SendAsync(svc, lease, "t-save", rev, "SavePart", part);
            Assert.Equal(OperationOutcome.Committed, rSave.Receipt.Outcome);
            rev = rSave.CurrentSnapshotRevision;

            var rPhys88 = await SendAsync(svc, lease, "t-phys88", rev, "EvaluatePartPhysics", new { partId = "PART-S235-2MM" });
            var phys88 = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rPhys88)!, ContractJson.DefaultOptions)!;
            Assert.True(phys88.AnyDieBottomingInterlock);
            Assert.Equal("DIE-V16-85", phys88.StepPhysics[0].RecommendedDieId);
            Assert.True(phys88.StepPhysics[0].LoadedAngleBetaDeg < 88.0);
            Assert.True(phys88.StepPhysics[0].ForcePeakStrokeKn >= phys88.StepPhysics[0].ForceBdcKn);

            // StartCycle MUST be blocked by DIE_BOTTOMING_INTERLOCK!
            var rBlocked = await SendAsync(svc, lease, "t-start-blk", rev, "TransportCommand", new { operation = "StartCycle", parametersJson = "{}" });
            Assert.Equal(OperationOutcome.NotCommitted, rBlocked.Receipt.Outcome);
            Assert.Contains("DIE_BOTTOMING_INTERLOCK", rBlocked.ValidationErrors);

            // 2. Apply recommended 85° die (DIE-V16-85) -> DIE_BOTTOMING_INTERLOCK clears & StartCycle unblocks!
            var rSwitch = await SendAsync(svc, lease, "t-die85", rev, "ApplyRecommendedDie", new { partId = "PART-S235-2MM", dieId = "DIE-V16-85", lotCode = "LOT-U6" });
            Assert.Equal(OperationOutcome.Committed, rSwitch.Receipt.Outcome);
            rev = rSwitch.CurrentSnapshotRevision;
            var phys85 = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rSwitch)!, ContractJson.DefaultOptions)!;
            Assert.False(phys85.AnyDieBottomingInterlock);
            Assert.Equal(16.0, phys85.StepPhysics[0].DieOpeningVMm, 3);
            var rStartOk = await SendAsync(svc, lease, "t-start-ok", rev, "TransportCommand", new { operation = "StartCycle", parametersJson = "{}" });
            Assert.Equal(OperationOutcome.Committed, rStartOk.Receipt.Outcome);
            rev = rStartOk.CurrentSnapshotRevision;
            var expectedDirect = AirBendingPhysicsSolver.SolveCompensated(new AirBendingPhysicsRequest(
                1, 2.0, 1000.0, 90.0, 16.0, 2.0, 85.0, 1.0, 86.0, MaterialConstitutiveCatalog.S235Jr));
            Assert.InRange(Math.Abs(phys85.StepPhysics[0].ForceBdcKn - expectedDirect.ForceBdcKn), 0.0, 1e-3);
            Assert.True(phys85.StepPhysics[0].ForcePeakStrokeKn > phys85.StepPhysics[0].ForceBdcKn);
            y1BeforeTrial = phys85.StepPhysics[0].MachineY1Mm;

            // 3. Trial #1 on Bend 1 (92.0° -> ANALYTICAL_JACOBIAN) + Trial #2 on Bend 1 (90.4° -> SECANT_2TRIAL)
            //    + Trial #1 on Bend 2 (90.5° while Bend 2 already inherited learnedLotDelta -> MUST NOT regress!)
            var rJac = await SendAsync(svc, lease, "t-jac1", rev, "ApplyOneTrialJacobian", new
            {
                partId = "PART-S235-2MM", bendIndex = 1, measuredAngleBetaDeg = 92.0,
                observationId = "OBS-U6-01", lotCode = "LOT-U6", persistToSqlite = true,
            });
            Assert.Equal(OperationOutcome.Committed, rJac.Receipt.Outcome);
            rev = rJac.CurrentSnapshotRevision;
            var corr = JsonSerializer.Deserialize<TrialStrokeCorrectionDto>(CoreApplicationService.ExtractDataJson(rJac)!, ContractJson.DefaultOptions)!;
            Assert.Equal(-2.0, corr.AngleErrorCoreDeg, 4);
            Assert.True(corr.DeltaDepthYMm > 0.10 && corr.DeltaDepthYMm < 0.25);
            Assert.Equal(JacobianAngleCorrectionSolver.MethodAnalyticalJacobian, corr.MethodUsed);
            Assert.True(corr.PersistedToSqlite);
            y1AfterTrial = corr.NewMachineY1Mm;

            var rSec = await SendAsync(svc, lease, "t-sec2", rev, "ApplyOneTrialJacobian", new
            {
                partId = "PART-S235-2MM", bendIndex = 1, measuredAngleBetaDeg = 90.4,
                observationId = "OBS-U6-02", lotCode = "LOT-U6",
                previousTrialDepthYMm = corr.NextPunchDepthYMm - corr.DeltaDepthYMm, previousMeasuredAngleBetaDeg = 92.0,
                persistToSqlite = true,
            });
            Assert.Equal(OperationOutcome.Committed, rSec.Receipt.Outcome);
            rev = rSec.CurrentSnapshotRevision;
            var corrSec = JsonSerializer.Deserialize<TrialStrokeCorrectionDto>(CoreApplicationService.ExtractDataJson(rSec)!, ContractJson.DefaultOptions)!;
            Assert.Equal(JacobianAngleCorrectionSolver.MethodSecant2Trial, corrSec.MethodUsed);
            Assert.True(corrSec.DeltaDepthYMm > 0.0);
            y1AfterTrial = corrSec.NewMachineY1Mm;

            // Bend 2 already inherited learnedLotDelta (+2.4°); applying +0.5° more underbend MUST push Y1 deeper (lower Y1 with Sign=-1), NEVER regress!
            var rPhysB2Before = await SendAsync(svc, lease, "t-phys-b2", rev, "EvaluatePartPhysics", new { partId = "PART-S235-2MM", lotCode = "LOT-U6" });
            var physB2Before = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rPhysB2Before)!, ContractJson.DefaultOptions)!;
            double b2Y1Before = physB2Before.StepPhysics[1].MachineY1Mm!.Value;
            var rB2Corr = await SendAsync(svc, lease, "t-jac-b2", rev, "ApplyOneTrialJacobian", new
            {
                partId = "PART-S235-2MM", bendIndex = 2, measuredAngleBetaDeg = 90.5,
                observationId = "OBS-U6-03", lotCode = "LOT-U6", persistToSqlite = true,
            });
            Assert.Equal(OperationOutcome.Committed, rB2Corr.Receipt.Outcome);
            rev = rB2Corr.CurrentSnapshotRevision;
            var rPhysB2After = await SendAsync(svc, lease, "t-phys-b2-aft", rev, "EvaluatePartPhysics", new { partId = "PART-S235-2MM", lotCode = "LOT-U6" });
            var physB2After = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rPhysB2After)!, ContractJson.DefaultOptions)!;
            Assert.True(physB2After.StepPhysics[1].MachineY1Mm!.Value < b2Y1Before, $"Bend 2 regressed from {b2Y1Before} to {physB2After.StepPhysics[1].MachineY1Mm}");

            // 4. Upsert a Shop BDT entry via IPC
            var rBdt = await SendAsync(svc, lease, "t-bdt1", rev, "UpsertShopBdtEntry", new ShopBdtEntryDto(
                "BDT-IPC-TEST", "S235JR", 2.0, 16.0, 90.0, 2.56, 3.81, 0.40, "OPERATOR_HMI", ""));
            Assert.Equal(OperationOutcome.Committed, rBdt.Receipt.Outcome);
            rev = rBdt.CurrentSnapshotRevision;
        }

        // 5. Reopen Core on the SAME SQLite file -> verify Shop BDT + Lot Calibration persisted & applied on next evaluation!
        using var svc2 = new CoreApplicationService("PB-CNC-U6", dbPath, new StubTransport(), () => 10_000);
        var hs2 = svc2.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-cnc-2", null, null));
        string lease2 = hs2.LeaseId!;
        long rev2 = hs2.CurrentSnapshotRevision;

        var rListBdt = await SendAsync(svc2, lease2, "t-list-bdt", rev2, "ListShopBdt", new { materialCode = "S235JR" });
        var bdtRows = JsonSerializer.Deserialize<ShopBdtEntryDto[]>(CoreApplicationService.ExtractDataJson(rListBdt)!, ContractJson.DefaultOptions)!;
        Assert.Contains(bdtRows, b => b.EntryId == "BDT-IPC-TEST" && Math.Abs(b.BendDeductionMm - 3.81) < 1e-4);

        var rListCal = await SendAsync(svc2, lease2, "t-list-cal", rev2, "ListLotCalibrations", new { materialCode = "S235JR" });
        var calRows = JsonSerializer.Deserialize<MaterialLotCalibrationDto[]>(CoreApplicationService.ExtractDataJson(rListCal)!, ContractJson.DefaultOptions)!;
        Assert.Contains(calRows, c => c.CalibrationId == "OBS-U6-01" && Math.Abs(c.LearnedSpringbackDeltaDeg - 2.0) < 1e-3);

        var rPhysNext = await SendAsync(svc2, lease2, "t-phys-next", rev2, "EvaluatePartPhysics", new { partId = "PART-S235-2MM", lotCode = "LOT-U6" });
        var physNext = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rPhysNext)!, ContractJson.DefaultOptions)!;
        Assert.Equal(2.9, physNext.LearnedLotSpringbackDeltaDeg, 2);
        Assert.NotNull(physNext.StepPhysics[0].MachineY1Mm);
        Assert.NotEqual(y1BeforeTrial!.Value, physNext.StepPhysics[0].MachineY1Mm!.Value);
        Assert.InRange(Math.Abs(physNext.StepPhysics[0].MachineY1Mm!.Value - y1AfterTrial!.Value), 0.0, 1e-2);
    }

    [Fact]
    public async Task GoldenStep_L3_08_BumpArc_And_L3_06_L3_07_Hem180_EndToEndViaCoreIpc()
    {
        using var svc = new CoreApplicationService("PB-GOLD-U6", TempDb(), new StubTransport(), () => 5_000);
        var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-gold", null, null));
        string lease = hs.LeaseId!;
        long rev = hs.CurrentSnapshotRevision;

        // 1. Golden STEP L3_08 Bump -> ImportStepPart + EvaluatePartPhysics produces real BumpBendPlanDto
        string bumpStep = File.ReadAllText(FindGoldenStep("L3_08_Bump_LargeRadius_Arc_R60_2mm.step"));
        var rImpBump = await SendAsync(svc, lease, "g-bump-imp", rev, "ImportStepPart", new
        {
            stepContent = bumpStep, fileName = "L3_08_Bump_LargeRadius_Arc_R60_2mm.step",
            kFactor = 0.44, materialId = "MAT-S235-3MM", punchId = "PUNCH-STD-86", dieId = "DIE-V24-88", commitPart = true,
        });
        Assert.Equal(OperationOutcome.Committed, rImpBump.Receipt.Outcome);
        rev = rImpBump.CurrentSnapshotRevision;
        var bumpUnfold = JsonSerializer.Deserialize<StepUnfoldResultDto>(CoreApplicationService.ExtractDataJson(rImpBump)!, ContractJson.DefaultOptions)!;
        Assert.Single(bumpUnfold.DetectedBends);
        Assert.InRange(bumpUnfold.DetectedBends[0].InnerRadiusMm, 58.5, 61.5);
        Assert.Equal("BUMP_ARC", bumpUnfold.FoilTree!.Hinges[0].BendKind);

        var rBumpPhys = await SendAsync(svc, lease, "g-bump-phys", rev, "EvaluatePartPhysics", new { partId = bumpUnfold.GeneratedPart!.PartId });
        var bumpPhys = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rBumpPhys)!, ContractJson.DefaultOptions)!;
        var bumpPlan = Assert.Single(bumpPhys.BumpPlans);
        Assert.True(bumpPlan.HitCountN >= 7 && bumpPlan.ArcIncrementMm > bumpPlan.ChordPitchMm);
        Assert.True(bumpPlan.ArcIncrementMm >= bumpPlan.MinDiePitchMm - 1e-6 && bumpPlan.CumulativeSpringbackDeg > 0.0);

        // 2. Golden STEP L3_06 (Closed Hem 180°) -> REAL C# detection (1 hem bend!), 88° die triggers bottoming -> switch to DIE-V16-24!
        string hemClosedStep = File.ReadAllText(FindGoldenStep("L3_06_Hem_180deg_Closed_2mm.step"));
        var rImpHemC = await SendAsync(svc, lease, "g-hemc-imp", rev, "ImportStepPart", new
        {
            stepContent = hemClosedStep, fileName = "L3_06_Hem_180deg_Closed_2mm.step",
            kFactor = 0.38, materialId = "MAT-S235-3MM", punchId = "PUNCH-STD-86", dieId = "DIE-V24-88", commitPart = true,
        });
        Assert.Equal(OperationOutcome.Committed, rImpHemC.Receipt.Outcome);
        rev = rImpHemC.CurrentSnapshotRevision;
        var hemCUnfold = JsonSerializer.Deserialize<StepUnfoldResultDto>(CoreApplicationService.ExtractDataJson(rImpHemC)!, ContractJson.DefaultOptions)!;
        var hcFeat = Assert.Single(hemCUnfold.DetectedBends);
        Assert.Equal(0.0, hcFeat.BendAngleDeg, 3);
        Assert.Equal("HEM_CLOSED", hemCUnfold.FoilTree!.Hinges[0].BendKind);
        Assert.True(double.IsFinite(hemCUnfold.FlatLengthMm) && hemCUnfold.FlatLengthMm > 100.0);

        var rHemCPhys = await SendAsync(svc, lease, "g-hemc-phys", rev, "EvaluatePartPhysics", new { partId = hemCUnfold.GeneratedPart!.PartId });
        var hemCPhys = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rHemCPhys)!, ContractJson.DefaultOptions)!;
        Assert.True(hemCPhys.AnyDieBottomingInterlock); // 88° die cannot pre-bend 30° hem!
        Assert.Equal("DIE-V16-24", hemCPhys.StepPhysics[0].RecommendedDieId);
        var hemCPlan = Assert.Single(hemCPhys.HemPlans);
        Assert.Equal("CLOSED_HEM", hemCPlan.HemKind);
        Assert.Equal(30.0, hemCPlan.PreBendIncludedBetaDeg, 6);
        Assert.InRange(Math.Abs(hemCPlan.FlattenCloseHeightMm - 4.0), 0.0, 0.1);
        Assert.InRange(Math.Abs(hemCPlan.EstimatedHemForceKn - 4.0 * hemCPlan.AirBend90ForceKn), 0.0, 1e-3);

        // 3. Golden STEP L3_07 (Open Hem Gap 2mm) -> REAL C# detection (1 HEM_OPEN bend, close height = 6.0 mm)!
        string hemOpenStep = File.ReadAllText(FindGoldenStep("L3_07_Hem_180deg_Open_Gap2mm_2mm.step"));
        var rImpHemO = await SendAsync(svc, lease, "g-hemo-imp", rev, "ImportStepPart", new
        {
            stepContent = hemOpenStep, fileName = "L3_07_Hem_180deg_Open_Gap2mm_2mm.step",
            kFactor = 0.38, materialId = "MAT-S235-3MM", punchId = "PUNCH-STD-86", dieId = "DIE-V24-88", commitPart = true,
        });
        Assert.Equal(OperationOutcome.Committed, rImpHemO.Receipt.Outcome);
        rev = rImpHemO.CurrentSnapshotRevision;
        var hemOUnfold = JsonSerializer.Deserialize<StepUnfoldResultDto>(CoreApplicationService.ExtractDataJson(rImpHemO)!, ContractJson.DefaultOptions)!;
        var hoFeat = Assert.Single(hemOUnfold.DetectedBends);
        Assert.Equal(0.0, hoFeat.BendAngleDeg, 3);
        Assert.Equal("HEM_OPEN", hemOUnfold.FoilTree!.Hinges[0].BendKind);

        var rHemOPhys = await SendAsync(svc, lease, "g-hemo-phys", rev, "EvaluatePartPhysics", new { partId = hemOUnfold.GeneratedPart!.PartId });
        var hemOPhys = JsonSerializer.Deserialize<PartPhysicsSummaryDto>(CoreApplicationService.ExtractDataJson(rHemOPhys)!, ContractJson.DefaultOptions)!;
        var hemOPlan = Assert.Single(hemOPhys.HemPlans);
        Assert.Equal("OPEN_HEM", hemOPlan.HemKind);
        Assert.InRange(Math.Abs(hemOPlan.FlattenCloseHeightMm - 6.0), 0.0, 0.15);
        Assert.True(hemOPlan.FlatBendAllowanceMm > hemCPlan.FlatBendAllowanceMm);
    }
}
