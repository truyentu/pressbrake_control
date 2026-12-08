using Microsoft.Data.Sqlite;
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private CommandResult ExecuteSavePart(CommandEnvelope env, RequestKey reqKey, Action<SqliteConnection>? extraCompanion = null)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<PartProgramDto>(env.PayloadJson, out var dto)) return InvalidPayloadJson(env, reqKey);
        if (string.IsNullOrWhiteSpace(dto.PartId) || string.IsNullOrWhiteSpace(dto.Name) ||
            dto.Bends is not { Count: > 0 } || dto.Bends.Any(b => b is null))
            return NotCommitted(env, reqKey, "INVALID_PART_PAYLOAD");
        EnsureCatalogToolsRegisteredForPartNoLock(dto.PunchId, dto.DieId);
        if (!_materials.TryGetValue(dto.MaterialId, out var mat) ||
            !_punches.TryGetValue(dto.PunchId, out var punch) ||
            !_dies.TryGetValue(dto.DieId, out var die))
            return NotCommitted(env, reqKey, "LIBRARY_REFERENCE_NOT_FOUND");

        try
        {
            _parts.TryGetValue(dto.PartId, out var prev);
            bool sameSetup = prev is not null && !prev.ValidationRequired &&
                _pinnedPartRevisions.TryGetValue(dto.PartId, out var pins) &&
                pins.MaterialRevision == mat.Revision && pins.PunchRevision == punch.Revision && pins.DieRevision == die.Revision &&
                string.Equals(prev.MaterialId, dto.MaterialId, StringComparison.Ordinal) &&
                prev.ThicknessMm == dto.ThicknessMm &&
                string.Equals(prev.PunchId, dto.PunchId, StringComparison.Ordinal) &&
                string.Equals(prev.DieId, dto.DieId, StringComparison.Ordinal) &&
                prev.Bends.Count == dto.Bends.Count;

            var rawBends = dto.Bends.Select((s, i) =>
            {
                bool keep = sameSetup && prev!.Bends[i] is var pb &&
                    pb.TargetAngleDeg == s.TargetAngleDeg && pb.BendLengthMm == s.BendLengthMm &&
                    pb.BackgaugeXMm == s.BackgaugeXMm && pb.BackgaugeRMm == s.BackgaugeRMm &&
                    pb.OpeningMm == s.OpeningMm && pb.AngleCorrectionDeg == s.AngleCorrectionDeg &&
                    pb.DepthCorrectionMm == s.DepthCorrectionMm && pb.Y1IndepCorrMm == s.Y1IndepCorrMm &&
                    pb.Y2IndepCorrMm == s.Y2IndepCorrMm;
                var normalized = keep ? s with { Calculation = null }
                    : s with
                    {
                        AngleCorrectionDeg = 0.0, DepthCorrectionMm = 0.0,
                        Y1IndepCorrMm = null, Y2IndepCorrMm = null, Calculation = null
                    };
                return ToDomainBend($"B-{i + 1}", normalized);
            }).ToArray();

            long nextPartRev = (prev?.Revision ?? ObjRev(PartKind, dto.PartId)) + 1;
            var agg = new PartAggregate(
                new SavedPartSnapshot(
                    dto.PartId, dto.Name, nextPartRev, dto.ThicknessMm,
                    mat, punch, die, dto.LanguageHint, rawBends, _profile.ProfileRevision),
                _profile.ProfileRevision);
            foreach (var b in agg.Bends)
                agg.TryAttachCalculation(
                    b.BendId, agg.InputRevision, _profile.ProfileRevision,
                    CalcBend(agg.PartId, b, agg.InputRevision, mat, agg.ThicknessMm, punch, die));
            if (!agg.ValidationRequired) agg.MarkSimulationReady(_profile.ProfileRevision);

            var savedDto = agg.ToDto() with { Revision = nextPartRev };
            var nextPins = new Dictionary<string, PartDependencyPin>(_pinnedPartRevisions, StringComparer.Ordinal)
                { [savedDto.PartId] = new(mat.Revision, punch.Revision, die.Revision) };
            long nextPinsRev = ObjRev(PartPinsKind, GlobalId) + 1;
            string utc = UtcNowIso(), pinsJson = ToJson(nextPins);
            var scene = BuildSceneForPart(savedDto, punch, die, _renderSceneRevision + 1);
            var res = PersistPartAndRuntime(
                env, reqKey, savedDto, savedDto.PartId, scene, $"part={savedDto.PartId}", utc,
                conn => { UpsertObject(conn, PartPinsKind, GlobalId, nextPinsRev, pinsJson, utc); extraCompanion?.Invoke(conn); });
            if (res.Receipt.Outcome == OperationOutcome.Committed)
            {
                lock (_stateSync) _pinnedPartRevisions[savedDto.PartId] = nextPins[savedDto.PartId];
                Owners.SetDirty(OwnerRegistry.PartOwner, false);
            }
            return res;
        }
        catch (DomainException dex) { return NotCommitted(env, reqKey, dex.ErrorCode); }
    }

    private CommandResult ExecuteApplyAngleCorrection(CommandEnvelope env, RequestKey reqKey)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<AngleCorrectionPayload>(env.PayloadJson, out var p)) return InvalidPayloadJson(env, reqKey);
        if (string.IsNullOrWhiteSpace(p.PartId) || string.IsNullOrWhiteSpace(p.ObservationId) ||
            !_parts.TryGetValue(p.PartId, out var part) || p.BendIndex < 1 || p.BendIndex > part.Bends.Count)
            return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");
        if (_consumedObservationIds.Contains(p.ObservationId))
            return NotCommitted(env, reqKey, "DUPLICATE_OBSERVATION_ID");
        if (!_materials.TryGetValue(part.MaterialId, out var mat) ||
            !_punches.TryGetValue(part.PunchId, out var punch) ||
            !_dies.TryGetValue(part.DieId, out var die))
            return NotCommitted(env, reqKey, "LIBRARY_REFERENCE_NOT_FOUND");

        var step = part.Bends[p.BendIndex - 1];
        if (step.Calculation is not { Status: CalculationStatus.CalculatedSim, PenetrationDepthMm: double currentApplied } ||
            !double.IsFinite(p.ObservedAppliedDepthMm) || Math.Abs(p.ObservedAppliedDepthMm - currentApplied) > 1e-6)
            return NotCommitted(env, reqKey, "STALE_OBSERVED_APPLIED_DEPTH");

        try
        {
            var calKey = new CalibrationKey(
                MachineId, mat.MaterialId, DefaultDemoLot, part.ThicknessMm,
                die.DieId, punch.PunchId, mat.Revision, CalibrationDatasetKind.Demo);
            if (_calibrationCatalog.Find(calKey) is not { } table)
                return NotCommitted(env, reqKey, "CALIBRATION_DATASET_NOT_FOUND");
            var invNom = table.InverseDepth(step.TargetAngleDeg);
            if (invNom.Outcome != TableEvalOutcome.Ok || !invNom.Value.HasValue)
                return NotCommitted(env, reqKey, invNom.DiagnosticCode ?? "NOMINAL_DEPTH_OUT_OF_DOMAIN");

            long inputRev = Math.Max(1L, part.Revision);
            var curBend = ToDomainBend($"B-{p.BendIndex}", step);
            var obs = new AngleObservation(
                p.ObservationId, part.PartId, curBend.BendId, inputRev, mat.Revision,
                step.TargetAngleDeg, p.MeasuredAngleDeg, p.MeasuredLocation,
                p.ObservedAppliedDepthMm, invNom.Value.Value);
            var previewRes = AngleCorrectionCalculator.PreviewCommon(obs, table, inputRev);
            if (previewRes.Outcome != CorrectionOutcome.Ok || previewRes.Preview is not { } pv)
                return NotCommitted(env, reqKey, previewRes.DiagnosticCode ?? previewRes.Outcome.ToString());

            var stagedBend = curBend with
            {
                DepthCorrectionMm = pv.ReplacementTotalCorrectionMm,
                AngleCorrectionDeg = pv.AngleErrorDeg,
                Y1IndepCorrMm = pv.Y1IndepCorrMm,
                Y2IndepCorrMm = pv.Y2IndepCorrMm,
                ConsumedObservationId = pv.ObservationIds[0],
                Calculation = curBend.Calculation is null ? null : curBend.Calculation with { Status = CalculationStatus.Stale }
            };
            var recalc = CalcBend(part.PartId, stagedBend, inputRev, mat, part.ThicknessMm, punch, die);
            if (recalc.Status != CalculationStatus.CalculatedSim || !recalc.PenetrationDepthMm.HasValue)
                return NotCommitted(env, reqKey, "CORRECTION_CALCULATION_OUT_OF_DOMAIN");

            var bends = part.Bends.ToArray();
            bends[p.BendIndex - 1] = (stagedBend with { Calculation = recalc }).ToDto(p.BendIndex);
            var nextPart = part with
            {
                Revision = part.Revision + 1,
                ValidationRequired = !punch.GeometryUsable || !die.GeometryUsable ||
                    bends.Any(b => b.Calculation?.Status != CalculationStatus.CalculatedSim),
                Bends = bends
            };
            var nextScene = string.Equals(_activePartId, part.PartId, StringComparison.Ordinal)
                ? BuildSceneForPart(nextPart, punch, die, _renderSceneRevision + 1) : _currentScene;
            string utc = UtcNowIso();

            var flywheelWriter = FlywheelStore.CreateCompanionWriter(new FlywheelExportRecordDto(
                FlywheelExportRecordDto.RequiredExportSchema, p.ObservationId, utc, MachineId, ProfileCode(),
                BendObservationFlywheelStore.SimDemoOrigin, 1, mat.MaterialId, mat.Name, DefaultDemoLot,
                mat.NominalUtsMpa, part.ThicknessMm, step.BendLengthMm, punch.PunchId, punch.RadiusMm, punch.AngleDeg,
                die.DieId, die.VOpeningMm, die.RadiusMm, die.AngleDeg, step.SpeedMmPerSec, step.DwellMs,
                step.TargetAngleDeg, "AIR_BEND_MONOTONIC_V1", "DEMO_S235_3MM_V24", mat.Revision,
                invNom.Value.Value, pv.ReplacementTotalCorrectionMm, recalc.PenetrationDepthMm.Value,
                recalc.ForceAdvisory?.ForceN, p.MeasuredAngleDeg, p.MeasuredLocation,
                pv.DeltaDepthMm, p.MeasuredAngleDeg - step.TargetAngleDeg, "APPLIED"));

            var res = PersistPartAndRuntime(
                env, reqKey, nextPart, _activePartId, nextScene, $"obs={p.ObservationId}", utc, flywheelWriter);
            if (res.Receipt.Outcome == OperationOutcome.Committed)
            {
                _ = _observationLedger.ApplyAtomic(pv, curBend, inputRev, mat.Revision, p.BendIndex);
                _consumedObservationIds.Add(p.ObservationId);
            }
            return res;
        }
        catch (DomainException dex) { return NotCommitted(env, reqKey, dex.ErrorCode); }
    }

    private CommandResult PersistPartAndRuntime(
        CommandEnvelope env, RequestKey reqKey, PartProgramDto nextPart, string? nextActivePartId,
        RenderSceneDto? nextScene, string detail, string utc, Action<SqliteConnection>? extraCompanion)
    {
        long nextSnapRev = _snapshotRevision + 1;
        string rtJson = SerializeRuntimeState(
            nextSnapRev, _languageCode, _operatingMode, nextActivePartId,
            _hasTransportFault, _lastCyclePhase, _lastCountedTelemetry, _messages);
        string partJson = ToJson(nextPart);
        return ExecuteMasterCas(
            env, reqKey, UserRole.Setup, nextSnapRev, rtJson, detail, utc,
            conn =>
            {
                extraCompanion?.Invoke(conn);
                UpsertObject(conn, PartKind, nextPart.PartId, nextPart.Revision, partJson, utc);
            },
            () =>
            {
                _parts[nextPart.PartId] = nextPart;
                _activePartId = nextActivePartId;
                if (nextScene is not null && !ReferenceEquals(nextScene, _currentScene))
                { _currentScene = nextScene; _renderSceneRevision++; }
                _machineReady = !nextPart.ValidationRequired && !_hasTransportFault &&
                    !BackupRestore.SuppressAutoMachineReady && !ParametersQuit.DemoRestartRequired &&
                    !MachineSettings.RehomeNeeded;
            });
    }

    private BendCalculationDto CalcBend(
        string partId, BendSnapshot b, long inRev, MaterialSnapshot mat,
        double tMm, PunchSnapshot punch, DieSnapshot die)
        => _calcEngine.Calculate(new BendCalculationRequest(
            partId, b.BendId, inRev, _profile, mat, DefaultDemoLot, tMm, punch, die,
            b.TargetAngleDeg, b.BendLengthMm, b.DepthCorrectionMm, false,
            CalibrationDatasetKind.Demo, mat.Revision, inRev, _profile.ProfileRevision));
}
