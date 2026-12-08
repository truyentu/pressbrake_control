using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry.Planning;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

/// <summary>
/// Chặng C (<c>CNC-U6</c>) commercial Air-Bending physics, ToolingCatalog die-bottoming recommendation,
/// Shop BDT integration, Bump/Hem planning, and BenDFM/Ballegeer effort evaluation on <see cref="UiV2CadCamService"/>.
/// </summary>
public sealed partial class UiV2CadCamService
{
    public (string DieId, string DieName)? RecommendNonBottomingDie(double loadedBetaDeg, double preferredVOpeningMm)
    {
        var dies = Catalog.ListDies()
            .Where(d => d.TipAngleDeg < loadedBetaDeg - 0.25)
            .OrderBy(d => Math.Abs((d.DieOpeningVMm ?? preferredVOpeningMm) - preferredVOpeningMm))
            .ThenByDescending(d => d.ShopPreferenceScore)
            .ToArray();
        return dies.Length > 0 ? (dies[0].ToolId, dies[0].Name) : null;
    }

    /// <summary>
    /// Physics-aware die recommender: evaluates candidate dies in <see cref="ToolingCatalog"/> with their actual
    /// <c>V</c>, <c>R_d</c>, and <c>α_d</c> so an oversized 88° die recommends a proper 85°/86° V-die
    /// (e.g. <c>Wila OZU-013 V16 85°</c>) when safe, rather than unnecessarily dropping to a 30° acute die.
    /// </summary>
    public (string DieId, string DieName)? RecommendNonBottomingDieForStep(
        double targetBetaDeg, double thicknessMm, double bendLengthMm,
        double punchRadiusMm, double punchAngleDeg, MaterialConstitutiveDto matModel,
        double currentVOpeningMm, double learnedSbDeltaDeg = 0.0)
    {
        double idealV = Math.Clamp(8.0 * thicknessMm, 8.0, 64.0);
        bool preferStandardAirDie = targetBetaDeg >= 86.0;
        var valid = new List<(ToolCatalogEntryDto Die, int Tier, double DistV)>();

        foreach (var d in Catalog.ListDies())
        {
            double vCand = d.DieOpeningVMm ?? currentVOpeningMm;
            try
            {
                var probe = AirBendingPhysicsSolver.SolveCompensated(new AirBendingPhysicsRequest(
                    1, thicknessMm, Math.Max(10.0, bendLengthMm), targetBetaDeg,
                    vCand, d.TipRadiusMm, d.TipAngleDeg, punchRadiusMm, punchAngleDeg, matModel,
                    LearnedSpringbackDeltaDeg: learnedSbDeltaDeg));
                if (probe.DieBottomingInterlock || probe.LoadedAngleBetaDeg <= d.TipAngleDeg + 0.25) continue;
                double vt = vCand / Math.Max(0.2, thicknessMm);
                bool goodVt = vt is >= 6.0 and <= 12.0;
                bool isStdAir = d.TipAngleDeg is >= 80.0 and <= 86.5;
                int tier = (preferStandardAirDie ? (isStdAir ? 0 : 2) : 0) + (goodVt ? 0 : 1);
                valid.Add((d, tier, Math.Abs(vCand - idealV)));
            }
            catch (DomainException) { }
        }
        if (valid.Count == 0) return RecommendNonBottomingDie(targetBetaDeg - 2.0, idealV);
        var best = valid.OrderBy(x => x.Tier).ThenBy(x => x.DistV).ThenByDescending(x => x.Die.ShopPreferenceScore).First().Die;
        return (best.ToolId, best.Name);
    }

    public PartPhysicsSummaryDto EvaluatePartPhysics(
        PartProgramDto part,
        MachineProfileState profile,
        MaterialSnapshot material,
        IReadOnlyDictionary<string, PunchSnapshot> punches,
        IReadOnlyDictionary<string, DieSnapshot> dies,
        ShopBdtCalibrationStore? bdtStore = null,
        MachineSettingsBundleDto? machineSettings = null,
        string lotCode = "LOT-DEMO",
        string? materialCodeOverride = null,
        string? dieIdOverride = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        var matModel = MaterialConstitutiveCatalog.Resolve(materialCodeOverride ?? material.Name ?? material.MaterialId, material.NominalUtsMpa);
        var stations = GetStations(part, profile);
        var plannedStations = GetPlannedStations(part.PartId);
        var foil = GetFoilTree(part.PartId);
        var evalSeq = Evaluate(part, profile, punches, dies);

        double maxMachineKn = (machineSettings?.StoredCalib.MaxMachineTonnageTon is double mt && mt > 0 ? mt : (profile.MaxForceTon > 0 ? profile.MaxForceTon : 100.0)) * AirBendingForceEstimator.GravityNPerKgf;
        var fbMode = machineSettings?.StoredDrive.YFeedbackMode ?? YFeedbackModeKind.WithLinearScale;
        double compMmPerTon = machineSettings?.StoredCalib.NoScaleComplianceMmPerTon ?? 0.0;
        double capMm = machineSettings?.StoredCalib.MaxCompensationCapMm ?? 1.5;
        bool crownOn = machineSettings?.StoredDrive.Axes.Any(a => a.AxisId == "CROWN" && a.Enabled) ?? true;
        double crownGain = machineSettings?.StoredCalib.CrowningGainMmPerTonPerM ?? 0.015;
        if (crownGain <= 0.0) crownGain = 0.015;

        var stepPhysics = new List<AirBendingPhysicsResultDto>(part.Bends.Count);
        var bumpPlans = new List<BumpBendPlanDto>();
        var hemPlans = new List<HemmingTwoStagePlanDto>();
        var flangeLengths = new List<double>(part.Bends.Count);
        var stepFlips = new List<bool>(part.Bends.Count);
        var stepStations = new List<int>(part.Bends.Count);

        double firstV = 16.0;
        double learnedLotDelta = 0.0;
        string bdtSummary = "DIN_6935_FALLBACK";

        for (int i = 0; i < part.Bends.Count; i++)
        {
            var b = part.Bends[i];
            var seqStep = i < evalSeq.Steps.Count ? evalSeq.Steps[i] : null;
            var st = stations.FirstOrDefault(s => s.StationNumber == (seqStep?.StationNumber ?? 1)) ?? stations.FirstOrDefault();

            string punchId = st?.PunchId ?? part.PunchId;
            string dieId = !string.IsNullOrWhiteSpace(dieIdOverride) ? dieIdOverride! : (st?.DieId ?? part.DieId);

            var pCat = Catalog.FindById(punchId);
            var dCat = Catalog.FindById(dieId);
            var pSnap = punches.TryGetValue(punchId, out var ps) ? ps : (pCat is not null ? ToolingCatalog.ToPunchSnapshot(pCat) : punches.Values.First());
            var dSnap = dies.TryGetValue(dieId, out var ds) ? ds : (dCat is not null ? ToolingCatalog.ToDieSnapshot(dCat) : dies.Values.First());

            double vOpen = dCat?.DieOpeningVMm ?? dSnap.VOpeningMm;
            double rD = dCat?.TipRadiusMm ?? dSnap.RadiusMm;
            double alphaD = dCat?.TipAngleDeg ?? dSnap.AngleDeg;
            double rP = pCat?.TipRadiusMm ?? pSnap.RadiusMm;
            double alphaP = pCat?.TipAngleDeg ?? pSnap.AngleDeg;
            double toolMaxKnM = Math.Min(
                pCat?.MaxLoadKnPerM ?? ((pSnap.MaxLoadTonPerMeter ?? 100.0) * AirBendingForceEstimator.GravityNPerKgf),
                dCat?.MaxLoadKnPerM ?? ((dSnap.MaxLoadTonPerMeter ?? 100.0) * AirBendingForceEstimator.GravityNPerKgf));
            var plSt = plannedStations.FirstOrDefault(s => s.StationNumber == (seqStep?.StationNumber ?? 1)) ?? plannedStations.FirstOrDefault();
            if (Catalog.FindHolder(plSt?.HolderId) is { } hCat) toolMaxKnM = Math.Min(toolMaxKnM, hCat.MaxLoadKnPerM);
            if (Catalog.FindDieRiser(plSt?.RiserId) is { } rCat) toolMaxKnM = Math.Min(toolMaxKnM, rCat.MaxLoadKnPerM);

            if (i == 0)
            {
                firstV = vOpen;
                learnedLotDelta = bdtStore?.GetLatestLearnedSpringbackDeltaDeg(matModel.MaterialCode, lotCode, part.ThicknessMm, vOpen) ?? 0.0;
            }

            var hinge = foil?.Hinges.ElementAtOrDefault(i);
            bool isHem = hinge is { BendKind: "HEM_CLOSED" or "HEM_OPEN" or "TEARDROP" } || b.TargetAngleDeg <= 5.0;
            bool isBump = hinge is { BendKind: "BUMP_ARC" } || (hinge is not null && hinge.InnerRadiusMm > 4.0 * part.ThicknessMm && !isHem);

            double targetBeta = isHem ? HemmingAndBumpPlanner.DefaultPreHemIncludedBetaDeg : Math.Clamp(b.TargetAngleDeg, 15.0, 179.0);
            double stepLearnedSb = Math.Abs(b.DepthCorrectionMm) > 1e-6 ? 0.0 : learnedLotDelta;
            double wearDeltaY = ToolingPhysicsRules.ComputeRegroundWearDeltaYMm(pCat, dCat, out bool wearExceeded);

            var phys = AirBendingPhysicsSolver.SolveCompensated(new AirBendingPhysicsRequest(
                StepNumber: i + 1,
                ThicknessMm: part.ThicknessMm,
                BendLengthMm: Math.Max(10.0, b.BendLengthMm),
                TargetAngleBetaDeg: targetBeta,
                DieOpeningVMm: vOpen,
                DieShoulderRadiusMm: rD,
                DieAngleDeg: alphaD,
                PunchTipRadiusMm: rP,
                PunchAngleDeg: alphaP,
                Material: matModel,
                ToolMaxLoadKnPerM: toolMaxKnM,
                MachineMaxTonnageKn: maxMachineKn,
                MachineProfile: profile,
                FeedbackMode: fbMode,
                ComplianceMmPerTon: compMmPerTon,
                NoScaleMaxCapMm: capMm,
                CrowningEnabled: crownOn,
                CrowningGainMmPerTonPerM: crownGain,
                AppliedDepthOffsetMm: b.DepthCorrectionMm + wearDeltaY,
                LearnedSpringbackDeltaDeg: stepLearnedSb,
                DieRecommender: (_, _) => RecommendNonBottomingDieForStep(
                    targetBeta, part.ThicknessMm, b.BendLengthMm, rP, alphaP, matModel, vOpen, stepLearnedSb)));

            double tonMult = ToolingPhysicsRules.ResolveEffectiveTonnageMultiplier(pCat, dCat);
            var extraWarns = new List<string>();
            bool extraOverload = false;
            if (wearExceeded) extraWarns.Add($"REGROUND_WEAR_LIMIT_EXCEEDED: ΔH_wear={wearDeltaY:F2}mm > 3.0mm");
            if (Math.Abs(tonMult - 1.0) > 1e-3 && !isHem)
            {
                double scaledGuard = Math.Round(phys.ForceGuardKn * tonMult, 2);
                double scaledLoad = Math.Round(phys.LoadPerMeterKnPerM * tonMult, 2);
                extraOverload = scaledLoad > toolMaxKnM || scaledGuard > maxMachineKn;
                if (extraOverload) extraWarns.Add($"SPECIAL_TOOL_TONNAGE_OVERLOAD: {scaledLoad:F0} kN/m ({tonMult:F1}×) > {toolMaxKnM:F0} kN/m");
                phys = phys with { ForceGuardKn = scaledGuard, LoadPerMeterKnPerM = scaledLoad, TonnageOverloadLock = phys.TonnageOverloadLock || extraOverload };
            }
            if (!ToolingPhysicsRules.IsRollaVThicknessAllowed(dCat, part.ThicknessMm, out double maxRollaT))
                extraWarns.Add($"ROLLA_V_THICKNESS_EXCEEDED: t={part.ThicknessMm:F1}mm > {maxRollaT:F1}mm");
            double minFlangeMm = ToolingPhysicsRules.ComputeMinOutsideFlangeMm(dCat, vOpen);
            if (b.BackgaugeXMm > 0.5 && b.BackgaugeXMm < minFlangeMm - 0.1)
                extraWarns.Add($"FLANGE_BELOW_MIN: b={b.BackgaugeXMm:F1}mm < b_min={minFlangeMm:F1}mm");
            if (extraWarns.Count > 0)
                phys = phys with { SafetyWarnings = [.. phys.SafetyWarnings, .. extraWarns] };

            if (bdtStore is not null && i == 0 && !isHem)
            {
                var lookup = bdtStore.LookupBendDeduction(matModel.MaterialCode, part.ThicknessMm, vOpen, targetBeta, 0.16 * vOpen);
                bdtSummary = $"{lookup.Source} (BD={lookup.BendDeductionMm:F2} mm · K={lookup.EffectiveKFactor:F3})";
            }

            if (isBump && hinge is not null)
            {
                double kEff = bdtStore?.LookupBendDeduction(matModel.MaterialCode, part.ThicknessMm, vOpen, hinge.IncludedAngleBetaDeg, hinge.InnerRadiusMm).EffectiveKFactor
                    ?? BendCompensationMath.Din6935KIso(hinge.InnerRadiusMm, part.ThicknessMm);
                bumpPlans.Add(HemmingAndBumpPlanner.PlanBumpBend(
                    hinge.InnerRadiusMm, hinge.IncludedAngleBetaDeg, part.ThicknessMm, b.BendLengthMm, vOpen, kEff, matModel,
                    dieShoulderRadiusMm: rD, dieAngleDeg: alphaD, punchTipRadiusMm: rP, punchAngleDeg: alphaP));
            }
            if (isHem)
            {
                string hk = hinge?.BendKind ?? "CLOSED_HEM";
                double gap = hk == "HEM_OPEN" && hinge is not null ? Math.Max(0.0, 2.0 * hinge.InnerRadiusMm) : 0.0;
                var hPlan = HemmingAndBumpPlanner.PlanTwoStageHem(
                    hk, part.ThicknessMm, b.BendLengthMm, matModel, vOpen, gap,
                    machineMaxTonnageKn: maxMachineKn, hemmingDieMaxKnPerM: Math.Max(600.0, toolMaxKnM));
                hemPlans.Add(hPlan);
                if (!hPlan.TonnageSafetyApproved)
                    phys = phys with { TonnageOverloadLock = true, SafetyWarnings = [.. phys.SafetyWarnings, .. hPlan.SafetyWarnings] };
            }

            stepPhysics.Add(phys);
            flangeLengths.Add(b.BackgaugeXMm);
            stepFlips.Add(seqStep?.PartFlipped ?? false);
            stepStations.Add(seqStep?.StationNumber ?? 1);
        }

        var latestPlan = GetLatestPlan(part.PartId);
        double flatW = part.Bends.Count > 0 ? part.Bends.Max(x => x.BendLengthMm) : 200.0;
        double flatL = Math.Max(100.0, flangeLengths.Sum() + 60.0);
        var dfm = DfmAndEffortEstimator.Evaluate(new DfmAndEffortEstimator.DfmEffortInput(
            part.ThicknessMm, flatL, flatW,
            Has2DSelfOverlap: false, IsClosedTube: false,
            AllStepsCollisionFree: evalSeq.AllStepsClear,
            StepPhysics: stepPhysics, FlangeLengthsMm: flangeLengths,
            StepFlips: stepFlips, StepStations: stepStations,
            TotalOperatorWalkMm: latestPlan?.TotalOperatorWalkMm ?? 0.0,
            HemCount: hemPlans.Count,
            BumpTotalHits: bumpPlans.Sum(p => p.HitCountN),
            AllBendsParallel: foil?.AllBendsParallel ?? true));

        var summary = new PartPhysicsSummaryDto(
            part.PartId, matModel.MaterialCode, lotCode, part.ThicknessMm,
            AnyDieBottomingInterlock: stepPhysics.Any(s => s.DieBottomingInterlock),
            AnyPunchAngleCollision: stepPhysics.Any(s => s.PunchAngleCollision),
            AnyTonnageOverload: stepPhysics.Any(s => s.TonnageOverloadLock) || hemPlans.Any(h => !h.TonnageSafetyApproved),
            MaxPeakForceKn: stepPhysics.Count > 0 ? Math.Max(stepPhysics.Max(s => s.ForcePeakStrokeKn), hemPlans.Count > 0 ? hemPlans.Max(h => h.EstimatedHemForceKn) : 0.0) : 0.0,
            MaxLoadKnPerM: stepPhysics.Count > 0 ? Math.Max(stepPhysics.Max(s => s.LoadPerMeterKnPerM), hemPlans.Count > 0 ? hemPlans.Max(h => h.HemLoadKnPerM) : 0.0) : 0.0,
            LearnedLotSpringbackDeltaDeg: learnedLotDelta,
            BdtSourceSummary: bdtSummary,
            StepPhysics: stepPhysics,
            BumpPlans: bumpPlans,
            HemPlans: hemPlans,
            DfmEffort: dfm);
        if (string.IsNullOrWhiteSpace(dieIdOverride)) CacheLatestPhysics(part.PartId, part.Revision, summary);
        return summary;
    }
}
