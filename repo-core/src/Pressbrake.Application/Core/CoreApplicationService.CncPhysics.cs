using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry.Planning;

namespace Pressbrake.Application;

/// <summary>
/// Live IPC handlers for Chặng C (<c>CNC-U6</c>):
/// <c>EvaluatePartPhysics</c>, <c>ApplyOneTrialJacobian</c>, <c>ApplyRecommendedDie</c>,
/// <c>ListShopBdt</c>, <c>UpsertShopBdtEntry</c>, <c>ListLotCalibrations</c>,
/// <c>PlanBumpBend</c>, and <c>PlanTwoStageHem</c>.
/// </summary>
public sealed partial class CoreApplicationService
{
    private CommandResult ExecuteCncPhysicsAction(CommandEnvelope env, RequestKey reqKey, UserRole role) => env.Action switch
    {
        "EvaluatePartPhysics" => ExecuteEvaluatePartPhysics(env, reqKey),
        "ApplyOneTrialJacobian" => ExecuteApplyOneTrialJacobian(env, reqKey, role),
        "ApplyRecommendedDie" => ExecuteApplyRecommendedDie(env, reqKey, role),
        "ListShopBdt" => ExecuteListShopBdt(env, reqKey),
        "UpsertShopBdtEntry" => ExecuteUpsertShopBdtEntry(env, reqKey, role),
        "ListLotCalibrations" => ExecuteListLotCalibrations(env, reqKey),
        "PlanBumpBend" => ExecutePlanBumpBend(env, reqKey),
        "PlanTwoStageHem" => ExecutePlanTwoStageHem(env, reqKey),
        _ => ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, "UNKNOWN_COMMAND_ACTION"),
    };

    private CommandResult ExecuteEvaluatePartPhysics(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseOptionalCmd(env.PayloadJson, new EvalPartPhysicsCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        if (!TryResolveUiV2Part(p.PartId, out var part))
            return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");
        var mat = _materials.TryGetValue(part.MaterialId, out var m) ? m : _materials.Values.First();
        try
        {
            var summary = _uiV2.EvaluatePartPhysics(
                part, _profile, mat, _punches, _dies, ShopBdtStore,
                MachineSettings.GetBundle(), p.LotCode ?? DefaultDemoLot, p.MaterialCode, p.DieIdOverride);
            return ReadCommittedWithData(env, reqKey, ToJson(summary));
        }
        catch (DomainException dex) { return NotCommitted(env, reqKey, dex.ErrorCode); }
    }

    private CommandResult ExecuteApplyOneTrialJacobian(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<OneTrialJacobianCmdPayload>(env.PayloadJson, out var p))
            return InvalidPayloadJson(env, reqKey);
        if (!TryResolveUiV2Part(p.PartId, out var part) || p.BendIndex < 1 || p.BendIndex > part.Bends.Count)
            return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");
        if (!double.IsFinite(p.MeasuredAngleBetaDeg) || p.MeasuredAngleBetaDeg <= 5.0 || p.MeasuredAngleBetaDeg >= 179.5)
            return NotCommitted(env, reqKey, "INVALID_MEASURED_ANGLE");

        var mat = _materials.TryGetValue(part.MaterialId, out var m) ? m : _materials.Values.First();
        string lot = string.IsNullOrWhiteSpace(p.LotCode) ? DefaultDemoLot : p.LotCode.Trim();
        PartPhysicsSummaryDto summaryBefore;
        try
        {
            summaryBefore = _uiV2.EvaluatePartPhysics(
                part, _profile, mat, _punches, _dies, ShopBdtStore, MachineSettings.GetBundle(), lot, p.MaterialCode);
        }
        catch (DomainException dex) { return NotCommitted(env, reqKey, dex.ErrorCode); }
        var stepPhys = summaryBefore.StepPhysics[p.BendIndex - 1];
        var stepDto = part.Bends[p.BendIndex - 1];

        string obsId = string.IsNullOrWhiteSpace(p.ObservationId) ? $"TRIAL-{Guid.NewGuid():N}"[..18] : p.ObservationId.Trim();
        var stations = _uiV2.GetStations(part, _profile);
        var evalSeq = _uiV2.Evaluate(part, _profile, _punches, _dies);
        int stNum = p.BendIndex - 1 < evalSeq.Steps.Count ? evalSeq.Steps[p.BendIndex - 1].StationNumber : 1;
        string activePunchId = stations.FirstOrDefault(s => s.StationNumber == stNum)?.PunchId ?? part.PunchId;
        string activeDieId = stations.FirstOrDefault(s => s.StationNumber == stNum)?.DieId ?? part.DieId;
        var pCat = _uiV2.Catalog.FindById(activePunchId);
        var dCat = _uiV2.Catalog.FindById(activeDieId);
        double activeRd = dCat?.TipRadiusMm ?? (_dies.TryGetValue(activeDieId, out var ds) ? ds.RadiusMm : 2.0);
        double wearDeltaY = ToolingPhysicsRules.ComputeRegroundWearDeltaYMm(pCat, dCat, out _);
        double trialDepth = stepPhys.PunchDepthMm + stepDto.DepthCorrectionMm + wearDeltaY + stepPhys.NoScaleDeflectionMm;

        TrialStrokeCorrectionDto corr;
        try
        {
            corr = JacobianAngleCorrectionSolver.ComputeOneTrialCorrection(new JacobianAngleCorrectionSolver.TrialCorrectionRequest(
                obsId, summaryBefore.MaterialCode, lot,
                trialDepth, p.MeasuredAngleBetaDeg, stepPhys.TargetAngleBetaDeg,
                stepPhys.DieOpeningVMm, activeRd, stepPhys.DieAngleDeg, stepPhys.PunchRadiusMm, part.ThicknessMm,
                _profile, p.PreviousTrialDepthYMm, p.PreviousMeasuredAngleBetaDeg));
        }
        catch (DomainException dex) { return NotCommitted(env, reqKey, dex.ErrorCode); }

        // Keep DepthCorrectionMm anchored to uncalibrated nominal depth (prevents losing learnedLotDelta on Step 2+!)
        double dUncal = stepPhys.PunchDepthMm;
        if (Math.Abs(stepDto.DepthCorrectionMm) <= 1e-6 && Math.Abs(summaryBefore.LearnedLotSpringbackDeltaDeg) > 1e-6)
        {
            var matModel = MaterialConstitutiveCatalog.Resolve(p.MaterialCode ?? mat.Name ?? mat.MaterialId, mat.NominalUtsMpa);
            dUncal = AirBendingPhysicsSolver.SolveCompensated(new AirBendingPhysicsRequest(
                p.BendIndex, part.ThicknessMm, Math.Max(10.0, stepDto.BendLengthMm), stepPhys.TargetAngleBetaDeg,
                stepPhys.DieOpeningVMm, activeRd, stepPhys.DieAngleDeg, stepPhys.PunchRadiusMm, stepPhys.PunchAngleDeg, matModel)).PunchDepthMm;
        }
        bool withinTol = corr.MethodUsed == JacobianAngleCorrectionSolver.MethodWithinTolerance;
        double newTotalOffset = withinTol && Math.Abs(stepDto.DepthCorrectionMm) <= 1e-6
            ? 0.0
            : Math.Round((stepPhys.PunchDepthMm - dUncal) + stepDto.DepthCorrectionMm + corr.DeltaDepthYMm, 4);
        double newAngleCorr = withinTol ? stepDto.AngleCorrectionDeg : Math.Round(stepDto.AngleCorrectionDeg + (-corr.AngleErrorCoreDeg), 3);
        double learnedSbDelta = withinTol ? summaryBefore.LearnedLotSpringbackDeltaDeg : Math.Round(summaryBefore.LearnedLotSpringbackDeltaDeg + (-corr.AngleErrorCoreDeg), 3);
        string utc = UtcNowIso();

        var bends = part.Bends.ToArray();
        var oldCalc = stepDto.Calculation;
        var updatedCalc = oldCalc is null ? null : oldCalc with
        {
            PenetrationDepthMm = Math.Round(corr.NextPunchDepthYMm, 4),
            TargetYLeftMm = corr.NewMachineY1Mm ?? oldCalc.TargetYLeftMm,
            TargetYRightMm = corr.NewMachineY2Mm ?? oldCalc.TargetYRightMm,
        };
        bends[p.BendIndex - 1] = stepDto with { DepthCorrectionMm = newTotalOffset, AngleCorrectionDeg = newAngleCorr, Calculation = updatedCalc };
        var nextPart = part with { Revision = part.Revision + 1, Bends = bends };
        var calRec = new MaterialLotCalibrationDto(
            obsId, summaryBefore.MaterialCode, lot, part.ThicknessMm, stepPhys.DieOpeningVMm,
            stepPhys.TargetAngleBetaDeg, p.MeasuredAngleBetaDeg, corr.AngleErrorCoreDeg,
            corr.DeltaDepthYMm, newTotalOffset, learnedSbDelta, corr.MethodUsed, utc);

        var finalCorr = corr with { PersistedToSqlite = p.PersistToSqlite && !Store.Context.IsReadOnlyFallback };
        long nextSnapRev = _snapshotRevision + 1;
        string partJson = ToJson(nextPart);
        var companion = p.PersistToSqlite ? ShopBdtStore.CreateLotCalibrationCompanionWriter(calRec) : null;

        return ExecuteMasterCas(
            env, reqKey, role, nextSnapRev, CurrentRtJson(nextSnapRev), $"trial_jacobian={obsId}", utc,
            conn => { companion?.Invoke(conn); UpsertObject(conn, PartKind, nextPart.PartId, nextPart.Revision, partJson, utc); },
            () =>
            {
                _parts[nextPart.PartId] = nextPart;
                _ = _uiV2.EvaluatePartPhysics(nextPart, _profile, mat, _punches, _dies, ShopBdtStore, MachineSettings.GetBundle(), lot, p.MaterialCode);
            },
            ["DATA:" + ToJson(finalCorr)]);
    }

    private CommandResult ExecuteApplyRecommendedDie(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<ApplyRecDieCmdPayload>(env.PayloadJson, out var p) || string.IsNullOrWhiteSpace(p.DieId))
            return InvalidPayloadJson(env, reqKey);
        if (!TryResolveUiV2Part(p.PartId, out var part))
            return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");
        var catalogDie = _uiV2.Catalog.FindById(p.DieId) is { Kind: "DIE" } dc ? dc : null;
        if (!_dies.ContainsKey(p.DieId) && catalogDie is null)
            return NotCommitted(env, reqKey, "LIBRARY_REFERENCE_NOT_FOUND");

        var cleanBends = part.Bends.Select(b => b with { DepthCorrectionMm = 0.0, AngleCorrectionDeg = 0.0 }).ToArray();
        var nextPart = part with { Revision = part.Revision + 1, DieId = p.DieId, Bends = cleanBends };
        var mat = _materials.TryGetValue(part.MaterialId, out var m) ? m : _materials.Values.First();
        string lot = string.IsNullOrWhiteSpace(p.LotCode) ? DefaultDemoLot : p.LotCode.Trim();
        long nextRev = _snapshotRevision + 1;
        string utc = UtcNowIso(), partJson = ToJson(nextPart);
        var plannedNext = _uiV2.GetPlannedStations(part.PartId).Select(st => st with
        {
            DieId = catalogDie?.ToolId ?? p.DieId, DieName = catalogDie?.Name ?? p.DieId,
            DieHeightMm = catalogDie?.WorkingHeightMm ?? st.DieHeightMm,
            ShutHeightMm = ToolingPhysicsRules.ComputeCommonShutHeightMm(st.WorkingHeightMm, _uiV2.Catalog.FindHolder(st.HolderId)?.HeightMm ?? 0.0, catalogDie?.WorkingHeightMm ?? st.DieHeightMm, st.RiserHeightMm),
        }).ToArray();
        long stRev = ObjRev(PlannedStationsKind, nextPart.PartId) + 1;
        string stJson = plannedNext.Length > 0 ? ToJson(plannedNext) : "";

        PartPhysicsSummaryDto? refreshed = null;
        var res = ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"switch_die={p.DieId}", utc,
            conn =>
            {
                UpsertObject(conn, PartKind, nextPart.PartId, nextPart.Revision, partJson, utc);
                if (plannedNext.Length > 0) UpsertObject(conn, PlannedStationsKind, nextPart.PartId, stRev, stJson, utc);
            },
            () =>
            {
                if (catalogDie is not null && !_dies.ContainsKey(p.DieId)) _dies[p.DieId] = ToolingCatalog.ToDieSnapshot(catalogDie) with { DieId = p.DieId };
                _parts[nextPart.PartId] = nextPart;
                _uiV2.UpdateStationsDie(nextPart.PartId, p.DieId, _profile);
                RefreshActiveSceneNoLock();
                refreshed = _uiV2.EvaluatePartPhysics(nextPart, _profile, mat, _punches, _dies, ShopBdtStore, MachineSettings.GetBundle(), lot, p.MaterialCode);
            });
        return res.Receipt.Outcome == OperationOutcome.Committed && refreshed is not null
            ? CacheCompleted(env.Token, res with { ValidationErrors = ["DATA:" + ToJson(refreshed)] })
            : res;
    }

    private CommandResult ExecuteListShopBdt(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseOptionalCmd(env.PayloadJson, new ListShopBdtCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        return ReadCommittedWithData(env, reqKey, ToJson(ShopBdtStore.ListBdtEntries(p.MaterialCode)));
    }

    private CommandResult ExecuteUpsertShopBdtEntry(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<ShopBdtEntryDto>(env.PayloadJson, out var entry) || string.IsNullOrWhiteSpace(entry.MaterialCode)
            || entry.ThicknessMm <= 0.0 || entry.DieOpeningVMm <= 0.0)
            return InvalidPayloadJson(env, reqKey);

        string utc = UtcNowIso();
        var stamped = entry with
        {
            UpdatedUtc = string.IsNullOrWhiteSpace(entry.UpdatedUtc) ? utc : entry.UpdatedUtc,
            Source = string.IsNullOrWhiteSpace(entry.Source) ? "SHOP_OPERATOR" : entry.Source,
        };
        long nextRev = _snapshotRevision + 1;
        var res = ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"shop_bdt={stamped.MaterialCode}", utc,
            ShopBdtStore.CreateBdtCompanionWriter(stamped), static () => { });
        return res.Receipt.Outcome == OperationOutcome.Committed
            ? CacheCompleted(env.Token, res with { ValidationErrors = ["DATA:" + ToJson(ShopBdtStore.ListBdtEntries())] })
            : res;
    }

    private CommandResult ExecuteListLotCalibrations(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseOptionalCmd(env.PayloadJson, new ListLotCalibCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        return ReadCommittedWithData(env, reqKey, ToJson(ShopBdtStore.ListLotCalibrations(p.MaterialCode, p.Limit)));
    }

    private CommandResult ExecutePlanBumpBend(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseOptionalCmd(env.PayloadJson, new PlanBumpCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        try
        {
            var mat = MaterialConstitutiveCatalog.Resolve(p.MaterialCode);
            double k = p.KFactor ?? ShopBdtStore.LookupBendDeduction(mat.MaterialCode, p.ThicknessMm, p.DieOpeningVMm, p.TotalIncludedBetaDeg, p.InnerRadiusMm).EffectiveKFactor;
            var plan = HemmingAndBumpPlanner.PlanBumpBend(
                p.InnerRadiusMm, p.TotalIncludedBetaDeg, p.ThicknessMm, p.BendLengthMm, p.DieOpeningVMm, k, mat, p.MaxSagittaErrMm);
            return ReadCommittedWithData(env, reqKey, ToJson(plan));
        }
        catch (DomainException dex) { return NotCommitted(env, reqKey, dex.ErrorCode); }
    }

    private CommandResult ExecutePlanTwoStageHem(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseOptionalCmd(env.PayloadJson, new PlanHemCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        try
        {
            var mat = MaterialConstitutiveCatalog.Resolve(p.MaterialCode);
            var plan = HemmingAndBumpPlanner.PlanTwoStageHem(
                p.HemKind, p.ThicknessMm, p.BendLengthMm, mat, p.PreBendDieOpeningVMm, p.InnerGapMm, p.KHem);
            return ReadCommittedWithData(env, reqKey, ToJson(plan));
        }
        catch (DomainException dex) { return NotCommitted(env, reqKey, dex.ErrorCode); }
    }
}
