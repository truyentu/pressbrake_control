using Pressbrake.Contracts.Dto;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry;
using Pressbrake.Simulation.Geometry.Planning;

namespace Pressbrake.Application;

/// <summary>
/// Stateful CAD/CAM service for UI-V2 (<c>STEP-3D-U1..U4</c> + <c>CAM-U5</c>):
/// owns the commercial <see cref="ToolingCatalog"/>, per-part multi-station setups,
/// Foil Hinge Trees, backward-unbending <see cref="BendSequencePlanner"/>, and viewport focus state.
/// </summary>
public sealed partial class UiV2CadCamService
{
    private readonly object _sync = new();
    private readonly Dictionary<string, IReadOnlyList<ToolStationSegmentDto>> _stationsByPart = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<PlannedStationDto>> _plannedStationsByPart = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CamSequencePlanResultDto> _latestPlanByPart = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (long PartRevision, PartPhysicsSummaryDto Summary)> _latestPhysicsByPart = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FoilHingeTreeDto> _foilByPart = new(StringComparer.Ordinal);
    private ViewportFocusStateDto _focus = new(
        GhostUpperTool: false, CreaseHighlight: true, CameraPreset: "ISO_FRONT_RIGHT",
        ActiveCreaseHex: ViewportFocusStateDto.DefaultActiveCreaseHex,
        CompletedCreaseHex: ViewportFocusStateDto.DefaultCompletedCreaseHex);

    public ToolingCatalog Catalog { get; } = ToolingCatalog.CreateCommercialDefault();

    public ViewportFocusStateDto GetViewportFocus() { lock (_sync) return _focus; }

    public ViewportFocusStateDto UpdateViewportFocus(bool? ghostUpperTool, bool? creaseHighlight, string? cameraPreset)
    {
        lock (_sync)
        {
            string preset = string.IsNullOrWhiteSpace(cameraPreset) ? _focus.CameraPreset : cameraPreset.Trim().ToUpperInvariant();
            _focus = _focus with
            {
                GhostUpperTool = ghostUpperTool ?? _focus.GhostUpperTool,
                CreaseHighlight = creaseHighlight ?? _focus.CreaseHighlight,
                CameraPreset = preset,
            };
            return _focus;
        }
    }

    public IReadOnlyList<ToolStationSegmentDto> GetStations(PartProgramDto part, MachineProfileState profile)
    {
        lock (_sync)
            return _stationsByPart.TryGetValue(part.PartId, out var st) && st.Count > 0
                ? st
                : MultiStationCollisionEvaluator.BuildDefaultStations(part, profile);
    }

    public IReadOnlyList<PlannedStationDto> GetPlannedStations(string partId)
    {
        lock (_sync) return _plannedStationsByPart.TryGetValue(partId, out var st) ? st : [];
    }

    public CamSequencePlanResultDto? GetLatestPlan(string partId)
    {
        lock (_sync) return _latestPlanByPart.TryGetValue(partId, out var p) ? p : null;
    }

    public PartPhysicsSummaryDto? GetLatestPhysics(string partId, long expectedPartRevision)
    {
        lock (_sync)
            return _latestPhysicsByPart.TryGetValue(partId, out var entry) && entry.PartRevision == expectedPartRevision
                ? entry.Summary
                : null;
    }

    internal void CacheLatestPhysics(string partId, long partRevision, PartPhysicsSummaryDto summary)
    {
        lock (_sync) _latestPhysicsByPart[partId] = (partRevision, summary);
    }

    public void InvalidatePhysicsCache(string? partId = null)
    {
        lock (_sync) { if (string.IsNullOrWhiteSpace(partId)) _latestPhysicsByPart.Clear(); else _latestPhysicsByPart.Remove(partId); }
    }

    public bool IsToolInUseByAnyStation(string toolId)
    {
        if (string.IsNullOrWhiteSpace(toolId)) return false;
        string id = toolId.Trim();
        lock (_sync)
        {
            return _plannedStationsByPart.Values.Any(list => list.Any(s =>
                    string.Equals(s.PunchId, id, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(s.DieId, id, StringComparison.OrdinalIgnoreCase)))
                || _stationsByPart.Values.Any(list => list.Any(s =>
                    string.Equals(s.PunchId, id, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(s.DieId, id, StringComparison.OrdinalIgnoreCase)));
        }
    }

    public void SetStations(string partId, IReadOnlyList<ToolStationSegmentDto> stations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partId);
        ArgumentNullException.ThrowIfNull(stations);
        lock (_sync) { _stationsByPart[partId] = stations.ToArray(); _plannedStationsByPart.Remove(partId); }
    }

    public void SetPlannedStations(string partId, IReadOnlyList<PlannedStationDto> planned)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partId);
        ArgumentNullException.ThrowIfNull(planned);
        lock (_sync)
        {
            _plannedStationsByPart[partId] = planned.ToArray();
            _stationsByPart[partId] = planned.Select(s => s.ToLegacySegmentDto()).ToArray();
        }
    }

    public void SetFoilTree(string partId, FoilHingeTreeDto foilTree)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partId);
        ArgumentNullException.ThrowIfNull(foilTree);
        lock (_sync) _foilByPart[partId] = foilTree;
    }

    public FoilHingeTreeDto? GetFoilTree(string partId) { lock (_sync) return _foilByPart.TryGetValue(partId, out var t) ? t : null; }

    public (CamSequencePlanResultDto Plan, PartProgramDto UpdatedPart) ComputeOptimalPlan(
        PartProgramDto part,
        MachineProfileState profile,
        MaterialSnapshot material,
        IReadOnlyList<TolerancePruningEngine.CriticalToleranceSpec>? tolerances = null,
        TolerancePruningEngine.ProcessErrorSpec? processErrors = null,
        int timeBudgetMs = 1800)
    {
        var foil = GetFoilTree(part.PartId) ?? SynthesizeFallbackFoilTree(part);
        var plan = BendSequencePlanner.PlanOptimalSequence(new BendSequencePlanner.PlanRequest(
            part.PartId, foil, profile, Catalog, material.NominalUtsMpa, 3.0,
            tolerances, processErrors, new BackgaugeCpfPlanner.BackgaugeConfig(BedLengthMm: profile.BedLengthMm),
            timeBudgetMs, EnforceEnumCCenterAnchor: true));

        if (plan.Stations.Count > 0)
            SetPlannedStations(part.PartId, plan.Stations);
        lock (_sync) _latestPlanByPart[part.PartId] = plan;

        if (!plan.Ok || plan.Steps.Count == 0)
            return (plan, part);

        var updatedBends = new List<BendStepDto>(plan.Steps.Count);
        for (int i = 0; i < plan.Steps.Count; i++)
        {
            var s = plan.Steps[i];
            var orig = part.Bends.ElementAtOrDefault(Math.Clamp(s.BendOrder - 1, 0, Math.Max(0, part.Bends.Count - 1)))
                ?? part.Bends[0];
            string dirTok = s.Diagnostic is not null && foil.Hinges.FirstOrDefault(h => h.BendId == s.BendId)?.DirectionSign < 0 ? "DOWN" : "UP";
            string metaTag = $"C={s.BendOrder};DIR={dirTok};FLIP={(s.FlippedPart ? 1 : 0)};ST={s.StationNumber};LEG={s.Backgauge.X1Mm:F2}";
            updatedBends.Add(orig with
            {
                BendIndex = i + 1,
                TargetAngleDeg = Math.Clamp(s.IncludedAngleBetaDeg, 15.0, 179.9),
                BendLengthMm = Math.Max(10.0, s.BendLengthMm),
                BackgaugeXMm = s.Backgauge.X1Mm,
                BackgaugeRMm = s.Backgauge.RMm,
                FingerZ1Mm = s.Backgauge.Z1Mm,
                FingerZ2Mm = s.Backgauge.Z2Mm,
                StepGroupId = metaTag,
            });
        }

        string primaryPunch = plan.Stations.Count > 0 ? plan.Stations[0].PunchId : part.PunchId;
        string primaryDie = plan.Stations.Count > 0 ? plan.Stations[0].DieId : part.DieId;
        var updatedPart = part with
        {
            PunchId = primaryPunch,
            DieId = primaryDie,
            Bends = updatedBends,
        };
        return (plan, updatedPart);
    }

    public BendSequenceEvaluationDto Evaluate(
        PartProgramDto part,
        MachineProfileState profile,
        IReadOnlyDictionary<string, PunchSnapshot> punches,
        IReadOnlyDictionary<string, DieSnapshot> dies)
    {
        var stations = GetStations(part, profile);
        var plannedByNum = GetPlannedStations(part.PartId).ToDictionary(s => s.StationNumber);
        var setupByStation = plannedByNum.Count > 0 ? plannedByNum.ToDictionary(kv => kv.Key, kv => kv.Value.SetupNumber) : null;
        var eval = MultiStationCollisionEvaluator.EvaluateSequence(part, profile, punches, dies, stations, setupByStation);
        var foil = GetFoilTree(part.PartId);
        if (foil is null || foil.Hinges.Count == 0)
            return ApplyTipFlipWithoutFoil(eval, stations);

        var committed = new Dictionary<string, double>(StringComparer.Ordinal);
        var bgCfg = new BackgaugeCpfPlanner.BackgaugeConfig(BedLengthMm: profile.BedLengthMm);
        var enriched = new List<StepCollisionEntryDto>(eval.Steps.Count);
        foreach (var entry in eval.Steps)
        {
            var st = stations.FirstOrDefault(s => s.StationNumber == entry.StationNumber) ?? stations[0];
            plannedByNum.TryGetValue(st.StationNumber, out var pSt);
            var pCat = Catalog.FindById(st.PunchId);
            var dCat = Catalog.FindById(st.DieId);
            var holder = Catalog.FindHolder(pSt?.HolderId);
            var riser = Catalog.FindDieRiser(pSt?.RiserId);
            var punch = pCat is not null ? ToolingCatalog.ToPunchSnapshot(pCat)
                : (punches.TryGetValue(st.PunchId, out var p) ? p : punches.Values.First());
            var die = dCat is not null ? ToolingCatalog.ToDieSnapshot(dCat)
                : (dies.TryGetValue(st.DieId, out var d) ? d : dies.Values.First());
            var hinge = foil.Hinges.FirstOrDefault(h => h.BendOrder == entry.BendId)
                ?? foil.Hinges[Math.Clamp(entry.StepNumber - 1, 0, foil.Hinges.Count - 1)];

            var cpf = BackgaugeCpfPlanner.PlanStep(foil, hinge.BendId, committed, st.ZStartMm + 0.5 * st.LengthMm, entry.PartFlipped, bgCfg);
            double tipOff = pCat?.Extended?.TipOffsetXMm ?? 0.0;
            double x1 = Math.Max(5.0, ToolingPhysicsRules.CompensateBackgaugeXForTipFlip(cpf.Pose?.X1Mm ?? entry.BackgaugeX1Mm, tipOff, st.FlippedOrientation));
            double x2 = Math.Max(5.0, ToolingPhysicsRules.CompensateBackgaugeXForTipFlip(cpf.Pose?.X2Mm ?? entry.BackgaugeX2Mm, tipOff, st.FlippedOrientation));
            double rMm = cpf.Pose?.RMm ?? entry.BackgaugeRMm;
            double z1 = cpf.Pose?.Z1Mm ?? entry.FingerZ1Mm;
            double z2 = cpf.Pose?.Z2Mm ?? entry.FingerZ2Mm;

            var diag = SweptAngleCollisionEngine.EvaluateStep(new SweptAngleCollisionEngine.SweptStepRequest(
                entry.StepNumber, hinge.BendId, foil, committed, hinge.TargetDeflectionThetaDeg, 3.0,
                profile, punch, die, st, x1, x2, rMm, z1, z2, entry.PartFlipped,
                PunchCatalog: pCat, DieCatalog: dCat,
                BackgaugeRetractEnabled: cpf.Pose?.RetractEnabled ?? false,
                BackgaugeRetractDistanceMm: cpf.Pose?.RetractDistanceMm ?? 0.0,
                Holder: holder, DieRiser: riser));
            committed[hinge.BendId] = hinge.TargetDeflectionThetaDeg;

            bool stationErr = string.Equals(entry.CollisionCode, "COLLISION_STATION_TOO_SHORT", StringComparison.Ordinal)
                || string.Equals(entry.CollisionCode, "TOOL_STATION_TOO_SHORT", StringComparison.Ordinal)
                || string.Equals(entry.CollidingElement, "TOOL_STATION", StringComparison.Ordinal);
            bool col = stationErr || diag.HasCollision;
            string? code = stationErr ? entry.CollisionCode : (diag.HasCollision ? $"COLLISION_{diag.CollidingGroup}" : null);
            string? elem = stationErr ? entry.CollidingElement : (diag.HasCollision ? diag.CollidingGroup : null);
            enriched.Add(entry with
            {
                HasCollision = col, CollisionCode = code, CollidingElement = elem,
                BackgaugeX1Mm = x1, BackgaugeX2Mm = x2, BackgaugeRMm = rMm, FingerZ1Mm = z1, FingerZ2Mm = z2,
                Diagnostic = diag,
                RetractEnabled = cpf.Pose?.RetractEnabled ?? false,
                RetractDistanceMm = cpf.Pose?.RetractDistanceMm ?? 0.0,
            });
        }
        int firstCol = enriched.FirstOrDefault(e => e.HasCollision)?.StepNumber ?? 0;
        bool allClear = firstCol == 0;
        return eval with { AllStepsClear = allClear, AutoStartPermitted = allClear && !part.ValidationRequired, FirstCollisionStep = firstCol, Steps = enriched };
    }

    public PartProgramDto MutateSequence(
        PartProgramDto part, MachineProfileState profile, string operation, int stepA, int stepB = 0, int? stationOverride = null) =>
        MultiStationCollisionEvaluator.ApplySequenceMutation(part, profile, GetStations(part, profile), operation, stepA, stepB, stationOverride);

    public StepUnfoldResultDto UnfoldStep(
        string? stepContent, string fileName, double kFactor, double vOpeningMm, string materialId, string punchId, string dieId) =>
        StepSheetMetalUnfolder.UnfoldStepContent(stepContent, fileName, kFactor, vOpeningMm, materialId, punchId, dieId);

    private static FoilHingeTreeDto SynthesizeFallbackFoilTree(PartProgramDto part)
    {
        var flanges = new List<FoilFlangeNodeDto>();
        var hinges = new List<FoilHingeJointDto>();
        double x = 0.0;
        double w = part.Bends.Count > 0 ? Math.Max(40.0, part.Bends.Max(b => b.BendLengthMm)) : 200.0;
        for (int i = 0; i <= part.Bends.Count; i++)
        {
            double leg = i < part.Bends.Count ? Math.Max(25.0, part.Bends[i].BackgaugeXMm) : 50.0;
            Vec3Dto[] v = [new(x, 0, 0), new(x + leg, 0, 0), new(x + leg, w, 0), new(x, w, 0)];
            flanges.Add(new(i, i == 0 ? null : i - 1, i == 0 ? null : $"B{i}", i == 0,
                v, [0, 1, 2, 0, 2, 3], [v[0], v[1], v[1], v[2], v[2], v[3], v[3], v[0]], new(0, 0, 1)));
            if (i < part.Bends.Count)
            {
                var b = part.Bends[i];
                int dir = (b.StepGroupId ?? "").Contains("DOWN", StringComparison.OrdinalIgnoreCase) ? -1 : 1;
                double beta = Math.Clamp(b.TargetAngleDeg, 15.0, 179.0);
                hinges.Add(new($"B{i + 1}", i + 1, i, i + 1, new(x + leg, 0.5 * w, 0), new(0, 1, 0), new(1, 0, 0),
                    beta, 180.0 - beta, dir, 2.0, 4.0, Math.Max(20.0, b.BendLengthMm), "SIMPLE", false));
            }
            x += leg;
        }
        return new FoilHingeTreeDto(part.PartId, part.ThicknessMm, 0, true, flanges, hinges);
    }
}
