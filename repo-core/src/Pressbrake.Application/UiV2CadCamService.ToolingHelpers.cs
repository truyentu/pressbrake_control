using Pressbrake.Contracts.Dto;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry.Planning;

namespace Pressbrake.Application;

public sealed partial class UiV2CadCamService
{
    public void UpdateStationsDie(string partId, string dieId, MachineProfileState profile)
    {
        var d = Catalog.FindById(dieId);
        lock (_sync)
        {
            if (_plannedStationsByPart.TryGetValue(partId, out var planned) && planned.Count > 0)
            {
                var updated = planned.Select(st =>
                {
                    var p = Catalog.FindById(st.PunchId);
                    var h = Catalog.FindHolder(st.HolderId);
                    var r = Catalog.FindDieRiser(st.RiserId);
                    double dH = d?.WorkingHeightMm ?? st.DieHeightMm;
                    double shut = ToolingPhysicsRules.ComputeCommonShutHeightMm(st.WorkingHeightMm, h?.HeightMm ?? 0.0, dH, r?.HeightMm ?? 0.0);
                    return st with
                    {
                        DieId = d?.ToolId ?? dieId,
                        DieName = d?.Name ?? dieId,
                        DieHeightMm = dH,
                        ShutHeightMm = shut,
                        MaxLoadKnPerM = Math.Min(p?.MaxLoadKnPerM ?? st.MaxLoadKnPerM, d?.MaxLoadKnPerM ?? st.MaxLoadKnPerM),
                    };
                }).ToArray();
                _plannedStationsByPart[partId] = updated;
                _stationsByPart[partId] = updated.Select(s => s.ToLegacySegmentDto()).ToArray();
            }
            else if (_stationsByPart.TryGetValue(partId, out var legacy) && legacy.Count > 0)
            {
                _stationsByPart[partId] = legacy.Select(s => s with { DieId = d?.ToolId ?? dieId }).ToArray();
            }
            _latestPhysicsByPart.Remove(partId);
        }
    }

    public void RefreshPlannedStationsFromCatalog()
    {
        lock (_sync)
        {
            foreach (string pid in _plannedStationsByPart.Keys.ToArray())
            {
                var cur = _plannedStationsByPart[pid];
                if (cur.Count == 0) continue;
                var updated = cur.Select(st =>
                {
                    var p = Catalog.FindById(st.PunchId);
                    var d = Catalog.FindById(st.DieId);
                    var h = Catalog.FindHolder(st.HolderId);
                    var r = Catalog.FindDieRiser(st.RiserId);
                    double pH = p?.WorkingHeightMm ?? st.WorkingHeightMm;
                    double dH = d?.WorkingHeightMm ?? st.DieHeightMm;
                    double shut = ToolingPhysicsRules.ComputeCommonShutHeightMm(pH, h?.HeightMm ?? 0.0, dH, r?.HeightMm ?? 0.0);
                    return st with
                    {
                        PunchName = p?.Name ?? st.PunchName,
                        DieName = d?.Name ?? st.DieName,
                        WorkingHeightMm = pH,
                        DieHeightMm = dH,
                        ShutHeightMm = shut,
                        MaxLoadKnPerM = Math.Min(p?.MaxLoadKnPerM ?? st.MaxLoadKnPerM, d?.MaxLoadKnPerM ?? st.MaxLoadKnPerM),
                    };
                }).ToArray();
                _plannedStationsByPart[pid] = updated;
                _stationsByPart[pid] = updated.Select(s => s.ToLegacySegmentDto()).ToArray();
            }
            _latestPhysicsByPart.Clear();
        }
    }

    private BendSequenceEvaluationDto ApplyTipFlipWithoutFoil(
        BendSequenceEvaluationDto eval, IReadOnlyList<ToolStationSegmentDto> stations)
    {
        if (eval.Steps.Count == 0 || stations.Count == 0) return eval;
        bool anyShift = false;
        var updated = new List<StepCollisionEntryDto>(eval.Steps.Count);
        foreach (var entry in eval.Steps)
        {
            var st = stations.FirstOrDefault(s => s.StationNumber == entry.StationNumber) ?? stations[0];
            var pCat = Catalog.FindById(st.PunchId);
            double tipOff = pCat?.Extended?.TipOffsetXMm ?? 0.0;
            if (st.FlippedOrientation && Math.Abs(tipOff) > 1e-6)
            {
                anyShift = true;
                double x1 = Math.Max(5.0, ToolingPhysicsRules.CompensateBackgaugeXForTipFlip(entry.BackgaugeX1Mm, tipOff, true));
                double x2 = Math.Max(5.0, ToolingPhysicsRules.CompensateBackgaugeXForTipFlip(entry.BackgaugeX2Mm, tipOff, true));
                updated.Add(entry with { BackgaugeX1Mm = x1, BackgaugeX2Mm = x2 });
            }
            else
            {
                updated.Add(entry);
            }
        }
        return anyShift ? eval with { Steps = updated } : eval;
    }

    internal static Dictionary<int, int[]> BuildStepNumbersByStation(PartProgramDto part, IReadOnlyList<PlannedStationDto> stations)
    {
        int defaultSt = stations.Count > 0 ? stations[0].StationNumber : 1;
        var map = new Dictionary<int, List<int>>();
        for (int i = 0; i < part.Bends.Count; i++)
        {
            int stNum = ParseStationFromMeta(part.Bends[i].StepGroupId) ?? defaultSt;
            if (stations.All(s => s.StationNumber != stNum)) stNum = defaultSt;
            if (!map.TryGetValue(stNum, out var list)) map[stNum] = list = [];
            list.Add(i + 1);
        }
        return map.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
    }

    private static void RepositionStationsPerSetup(List<PlannedStationDto> stations, double bedLen)
    {
        const double gap = 60.0;
        foreach (var grp in stations.GroupBy(s => s.SetupNumber))
        {
            var items = grp.ToArray();
            double total = items.Sum(x => x.LengthMm) + gap * Math.Max(0, items.Length - 1);
            double curZ = Math.Max(0.0, 0.5 * (bedLen - total));
            foreach (var st in items)
            {
                int idx = stations.FindIndex(x => x.StationNumber == st.StationNumber);
                double zStart = Math.Round(curZ, 2);
                double zCenter = Math.Round(curZ + 0.5 * st.LengthMm, 2);
                double segZ = zStart;
                var segs = st.Segments.Count > 0
                    ? st.Segments.Select(sg => { var ns = sg with { ZStartMm = Math.Round(segZ, 2) }; segZ += sg.LengthMm; return ns; }).ToArray()
                    : [new ToolSegmentPieceDto("STD", st.LengthMm, zStart, st.FlippedOrientation)];
                stations[idx] = st with { ZStartMm = zStart, ZCenterMm = zCenter, Segments = segs };
                curZ += st.LengthMm + gap;
            }
        }
    }
}
