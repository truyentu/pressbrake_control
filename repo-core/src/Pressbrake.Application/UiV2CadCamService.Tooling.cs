using Pressbrake.Contracts.Dto;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry.Planning;

namespace Pressbrake.Application;

/// <summary>
/// Chặng D (<c>TOOLING-U7</c>) interactive tool candidate scoring (<c>Green/Yellow/Red</c> + Top-3 fixes),
/// per-step/per-station tool override with <c>Holder</c> &amp; <c>Die Riser</c>, station add/remove,
/// and <c>Multi-Setup</c> partitioning on <see cref="UiV2CadCamService"/>.
/// </summary>
public sealed partial class UiV2CadCamService
{
    public StepToolCandidatesResultDto EvaluateStepToolCandidates(
        PartProgramDto part,
        int stepNumber,
        string kind,
        MachineProfileState profile,
        MaterialSnapshot material,
        IReadOnlyList<ToolCatalogEntryDto>? candidatePoolOverride = null,
        int? stationNumberOverride = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        var foil = GetFoilTree(part.PartId) ?? SynthesizeFallbackFoilTree(part);
        var planned = EnsurePlannedStations(part, profile);
        int idx = Math.Clamp(stepNumber - 1, 0, Math.Max(0, part.Bends.Count - 1));
        var bend = part.Bends[idx];
        var hinge = ResolveHingeForBend(foil, bend, idx);

        int stNum = stationNumberOverride ?? ParseStationFromMeta(bend.StepGroupId) ?? (planned.Count > 0 ? planned[0].StationNumber : 1);
        var st = planned.FirstOrDefault(s => s.StationNumber == stNum) ?? planned[0];
        var curPunch = Catalog.FindById(st.PunchId) ?? Catalog.ListPunches().First();
        var curDie = Catalog.FindById(st.DieId) ?? Catalog.ListDies().First();
        var holder = Catalog.FindHolder(st.HolderId);
        var riser = Catalog.FindDieRiser(st.RiserId);
        double refShut = planned.FirstOrDefault(s => s.SetupNumber == st.SetupNumber)?.ShutHeightMm ?? st.ShutHeightMm;

        var committed = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int i = 0; i < idx && i < part.Bends.Count; i++)
        {
            var prevH = ResolveHingeForBend(foil, part.Bends[i], i);
            committed[prevH.BendId] = prevH.TargetDeflectionThetaDeg;
        }
        bool flipPart = (bend.StepGroupId ?? "").Contains("FLIP=1", StringComparison.OrdinalIgnoreCase);
        var bgCfg = new BackgaugeCpfPlanner.BackgaugeConfig(BedLengthMm: profile.BedLengthMm);
        var cpf = BackgaugeCpfPlanner.PlanStep(foil, hinge.BendId, committed, st.ZCenterMm, flipPart, bgCfg);

        var evalCatalog = candidatePoolOverride is { Count: > 0 }
            ? new ToolingCatalog(candidatePoolOverride, Catalog.ListHolders(), Catalog.ListDieRisers())
            : Catalog;

        return ToolCandidateEvaluator.Evaluate(new ToolCandidateEvaluator.EvaluationRequest(
            part.PartId, idx + 1, kind, foil, hinge.BendId, committed,
            hinge.TargetDeflectionThetaDeg, Math.Max(10.0, bend.BendLengthMm),
            Math.Max(1.0, cpf.GaugedFlangeLengthMm > 1.0 ? cpf.GaugedFlangeLengthMm : bend.BackgaugeXMm),
            part.ThicknessMm, material.NominalUtsMpa, profile, st.ToLegacySegmentDto(),
            curPunch, curDie, evalCatalog, refShut,
            cpf.Pose?.X1Mm ?? bend.BackgaugeXMm, cpf.Pose?.X2Mm ?? bend.BackgaugeXMm,
            cpf.Pose?.RMm ?? bend.BackgaugeRMm, cpf.Pose?.Z1Mm ?? bend.FingerZ1Mm, cpf.Pose?.Z2Mm ?? bend.FingerZ2Mm,
            flipPart, holder, riser,
            cpf.Pose?.RetractEnabled ?? false, cpf.Pose?.RetractDistanceMm ?? 0.0));
    }

    public (IReadOnlyList<PlannedStationDto> Stations, MultiSetupPlanDto MultiSetup, PartProgramDto UpdatedPart)
        AssignStepToolOverride(
            PartProgramDto part,
            MachineProfileState profile,
            int stepNumber,
            string? punchId,
            string? dieId,
            bool? punchFlipped = null,
            string? holderId = null,
            string? riserId = null,
            int? targetStationNumber = null,
            bool commitStations = true)
    {
        var planned = EnsurePlannedStations(part, profile, persistDefault: commitStations).ToList();
        int idx = Math.Clamp(stepNumber - 1, 0, Math.Max(0, part.Bends.Count - 1));
        int stNum = targetStationNumber ?? ParseStationFromMeta(part.Bends[idx].StepGroupId) ?? planned[0].StationNumber;
        int stIdx = planned.FindIndex(s => s.StationNumber == stNum);
        if (stIdx < 0) stIdx = 0;

        var cur = planned[stIdx];
        var nextPunch = !string.IsNullOrWhiteSpace(punchId) ? Catalog.FindById(punchId) ?? Catalog.FindById(cur.PunchId) : Catalog.FindById(cur.PunchId);
        var nextDie = !string.IsNullOrWhiteSpace(dieId) ? Catalog.FindById(dieId) ?? Catalog.FindById(cur.DieId) : Catalog.FindById(cur.DieId);
        string effHolderId = holderId is not null ? holderId : (cur.HolderId ?? string.Empty);
        string effRiserId = riserId is not null ? riserId : (cur.RiserId ?? string.Empty);
        var holder = Catalog.FindHolder(effHolderId);
        var riser = Catalog.FindDieRiser(effRiserId);

        double pH = nextPunch?.WorkingHeightMm ?? cur.WorkingHeightMm;
        double dH = nextDie?.WorkingHeightMm ?? cur.DieHeightMm;
        double rH = riser?.HeightMm ?? 0.0;
        double hH = holder?.HeightMm ?? 0.0;
        double shutH = ToolingPhysicsRules.ComputeCommonShutHeightMm(pH, hH, dH, rH);
        bool flipped = punchFlipped ?? cur.FlippedOrientation;

        planned[stIdx] = cur with
        {
            PunchId = nextPunch?.ToolId ?? cur.PunchId,
            DieId = nextDie?.ToolId ?? cur.DieId,
            PunchName = nextPunch?.Name ?? cur.PunchName,
            DieName = nextDie?.Name ?? cur.DieName,
            PunchShape = nextPunch?.Shape ?? cur.PunchShape,
            FlippedOrientation = flipped,
            WorkingHeightMm = pH,
            DieHeightMm = dH,
            ShutHeightMm = shutH,
            MaxLoadKnPerM = Math.Min(nextPunch?.MaxLoadKnPerM ?? cur.MaxLoadKnPerM, nextDie?.MaxLoadKnPerM ?? cur.MaxLoadKnPerM),
            HasLeftHorn = nextPunch?.HasHornEndSegments ?? cur.HasLeftHorn,
            HasRightHorn = nextPunch?.HasHornEndSegments ?? cur.HasRightHorn,
            CFeatures = nextPunch?.CFeatures ?? cur.CFeatures,
            HolderId = holder?.HolderId,
            RiserId = riser?.RiserId,
            RiserHeightMm = rH,
        };

        var stepMap = BuildStepNumbersByStation(part, planned);
        var multiPlan = MultiSetupPartitioner.PartitionPlannedStations(planned, null, profile.BedLengthMm, stepNumbersByStation: stepMap);
        var finalStations = MultiSetupPartitioner.ApplySetupNumbers(planned, multiPlan).ToList();
        RepositionStationsPerSetup(finalStations, profile.BedLengthMm);
        if (commitStations) SetPlannedStations(part.PartId, finalStations);

        var updatedPart = part with
        {
            PunchId = finalStations[0].PunchId,
            DieId = finalStations[0].DieId,
        };
        return (finalStations, multiPlan, updatedPart);
    }

    public (IReadOnlyList<PlannedStationDto> Stations, MultiSetupPlanDto MultiSetup, PartProgramDto UpdatedPart) AddOrRemoveToolStation(
        PartProgramDto part,
        MachineProfileState profile,
        string operation,
        int? stationNumber = null,
        string? punchId = null,
        string? dieId = null,
        double? lengthMm = null,
        bool? flippedOrientation = null,
        string? holderId = null,
        string? riserId = null,
        bool commitStations = true)
    {
        string op = (operation ?? "ADD").Trim().ToUpperInvariant();
        var list = EnsurePlannedStations(part, profile, persistDefault: commitStations).ToList();

        if (op == "REMOVE")
        {
            if (list.Count > 1)
            {
                int rmIdx = stationNumber.HasValue ? list.FindIndex(s => s.StationNumber == stationNumber.Value) : list.Count - 1;
                if (rmIdx >= 0) list.RemoveAt(rmIdx);
            }
        }
        else if (op == "UPDATE")
        {
            int uIdx = stationNumber.HasValue ? list.FindIndex(s => s.StationNumber == stationNumber.Value) : 0;
            if (uIdx >= 0)
            {
                var cur = list[uIdx];
                var p = !string.IsNullOrWhiteSpace(punchId) ? Catalog.FindById(punchId) : Catalog.FindById(cur.PunchId);
                var d = !string.IsNullOrWhiteSpace(dieId) ? Catalog.FindById(dieId) : Catalog.FindById(cur.DieId);
                var h = holderId is not null ? Catalog.FindHolder(holderId) : Catalog.FindHolder(cur.HolderId);
                var r = riserId is not null ? Catalog.FindDieRiser(riserId) : Catalog.FindDieRiser(cur.RiserId);
                double len = lengthMm is double l && l >= 20.0 ? Math.Min(l, profile.BedLengthMm) : cur.LengthMm;
                double pH = p?.WorkingHeightMm ?? cur.WorkingHeightMm, dH = d?.WorkingHeightMm ?? cur.DieHeightMm;
                double shut = ToolingPhysicsRules.ComputeCommonShutHeightMm(pH, h?.HeightMm ?? 0.0, dH, r?.HeightMm ?? 0.0);
                list[uIdx] = cur with
                {
                    PunchId = p?.ToolId ?? cur.PunchId, DieId = d?.ToolId ?? cur.DieId,
                    PunchName = p?.Name ?? cur.PunchName, DieName = d?.Name ?? cur.DieName,
                    PunchShape = p?.Shape ?? cur.PunchShape, LengthMm = len,
                    FlippedOrientation = flippedOrientation ?? cur.FlippedOrientation,
                    WorkingHeightMm = pH, DieHeightMm = dH, ShutHeightMm = shut,
                    MaxLoadKnPerM = Math.Min(p?.MaxLoadKnPerM ?? cur.MaxLoadKnPerM, d?.MaxLoadKnPerM ?? cur.MaxLoadKnPerM),
                    HasLeftHorn = p?.HasHornEndSegments ?? cur.HasLeftHorn, HasRightHorn = p?.HasHornEndSegments ?? cur.HasRightHorn,
                    CFeatures = p?.CFeatures ?? cur.CFeatures, HolderId = h?.HolderId, RiserId = r?.RiserId, RiserHeightMm = r?.HeightMm ?? 0.0,
                };
            }
        }
        else
        {
            int nextNum = list.Count > 0 ? list.Max(s => s.StationNumber) + 1 : 1;
            var p = (!string.IsNullOrWhiteSpace(punchId) ? Catalog.FindById(punchId) : null) ?? Catalog.FindById("AMADA-AFH-GOOSE86-H120") ?? Catalog.ListPunches().First();
            var d = (!string.IsNullOrWhiteSpace(dieId) ? Catalog.FindById(dieId) : null) ?? Catalog.FindById("AMADA-DIE-V16-85-H60") ?? Catalog.ListDies().First();
            var h = Catalog.FindHolder(holderId);
            var r = Catalog.FindDieRiser(riserId);
            double len = Math.Clamp(lengthMm ?? 400.0, 50.0, profile.BedLengthMm);
            double shut = ToolingPhysicsRules.ComputeCommonShutHeightMm(p.WorkingHeightMm, h?.HeightMm ?? 0.0, d.WorkingHeightMm, r?.HeightMm ?? 0.0);
            list.Add(new PlannedStationDto(
                $"ST-{nextNum}", nextNum, p.ToolId, d.ToolId, p.Name, d.Name, p.Shape,
                0.0, 0.5 * len, len, 40.0, 40.0, flippedOrientation ?? false,
                p.HasHornEndSegments ? 25.0 : 0.0, p.WorkingHeightMm, d.WorkingHeightMm, shut,
                133.0, Math.Min(p.MaxLoadKnPerM, d.MaxLoadKnPerM), p.HasHornEndSegments, p.HasHornEndSegments,
                p.CFeatures, [new ToolSegmentPieceDto("STD", len, 0.0, flippedOrientation ?? false)],
                h?.HolderId, r?.RiserId, r?.HeightMm ?? 0.0, 1));
        }

        // Partition into Setup 1 / Setup 2 if bed span exceeds L_bed or shut-heights differ, then place Z per setup
        var stepMap = BuildStepNumbersByStation(part, list);
        var multiPlan = MultiSetupPartitioner.PartitionPlannedStations(list, null, profile.BedLengthMm, stepNumbersByStation: stepMap);
        var withSetups = MultiSetupPartitioner.ApplySetupNumbers(list, multiPlan).ToList();
        RepositionStationsPerSetup(withSetups, profile.BedLengthMm);
        if (commitStations) SetPlannedStations(part.PartId, withSetups);
        var updatedPart = withSetups.Count > 0 ? part with { PunchId = withSetups[0].PunchId, DieId = withSetups[0].DieId } : part;
        return (withSetups, multiPlan, updatedPart);
    }

    public MultiSetupPlanDto GetMultiSetupPlan(PartProgramDto part, MachineProfileState profile)
    {
        var st = EnsurePlannedStations(part, profile);
        return MultiSetupPartitioner.PartitionPlannedStations(st, null, profile.BedLengthMm, stepNumbersByStation: BuildStepNumbersByStation(part, st));
    }

    private IReadOnlyList<PlannedStationDto> EnsurePlannedStations(PartProgramDto part, MachineProfileState profile, bool persistDefault = true)
    {
        var existing = GetPlannedStations(part.PartId);
        if (existing.Count > 0) return existing;
        var legacy = GetStations(part, profile);
        var built = new List<PlannedStationDto>(legacy.Count);
        foreach (var s in legacy)
        {
            var p = Catalog.FindById(s.PunchId) ?? Catalog.ListPunches().First();
            var d = Catalog.FindById(s.DieId) ?? Catalog.ListDies().First();
            double shut = ToolingPhysicsRules.ComputeCommonShutHeightMm(p.WorkingHeightMm, 0.0, d.WorkingHeightMm, 0.0);
            built.Add(new PlannedStationDto(
                s.StationId, s.StationNumber, p.ToolId, d.ToolId, p.Name, d.Name, p.Shape,
                s.ZStartMm, s.ZStartMm + 0.5 * s.LengthMm, s.LengthMm, 40.0, 40.0, s.FlippedOrientation,
                s.HornClearanceMm, p.WorkingHeightMm, d.WorkingHeightMm, shut, 133.0,
                Math.Min(p.MaxLoadKnPerM, d.MaxLoadKnPerM), p.HasHornEndSegments, p.HasHornEndSegments,
                p.CFeatures, [new ToolSegmentPieceDto("STD", s.LengthMm, s.ZStartMm, s.FlippedOrientation)]));
        }
        if (persistDefault) SetPlannedStations(part.PartId, built);
        return built;
    }

    private static FoilHingeJointDto ResolveHingeForBend(FoilHingeTreeDto foil, BendStepDto bend, int idx)
    {
        string? meta = bend.StepGroupId;
        if (!string.IsNullOrWhiteSpace(meta))
        {
            foreach (var tok in meta.Split(';'))
            {
                if (tok.StartsWith("C=", StringComparison.OrdinalIgnoreCase) && int.TryParse(tok[2..], out int ord))
                    if (foil.Hinges.FirstOrDefault(h => h.BendOrder == ord) is { } match) return match;
            }
        }
        return foil.Hinges[Math.Clamp(idx, 0, Math.Max(0, foil.Hinges.Count - 1))];
    }

    private static int? ParseStationFromMeta(string? meta)
    {
        if (string.IsNullOrWhiteSpace(meta)) return null;
        foreach (var tok in meta.Split(';'))
            if (tok.StartsWith("ST=", StringComparison.OrdinalIgnoreCase) && int.TryParse(tok[3..], out int st))
                return st;
        return null;
    }
}
