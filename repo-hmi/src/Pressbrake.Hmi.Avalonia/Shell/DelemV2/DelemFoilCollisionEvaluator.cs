using System.Numerics;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Rendering;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Client-side swept-angle (<c>0° → target + overbend</c>) Foil Hinge Tree collision &amp; part-extraction
/// evaluator (<c>kb/03</c>) for instant 60 fps collision stopping &amp; red highlighting in <c>DM04</c>/<c>DM06</c>.
/// </summary>
public static class DelemFoilCollisionEvaluator
{
    public static CollisionDiagnosticDto EvaluateSweptCollision(
        FoilHingeTreeDto tree, string activeBendId, int stepIndex, IReadOnlyDictionary<string, double> committed,
        bool flipPart, double bgX, double bgR, bool externalCollisionFlag,
        IReadOnlyList<PunchCFeatureDto>? punchCFeatures = null, bool punchFlipped = false, double punchHeightMm = 170.0,
        PlannedStationDto? station = null, bool retractEnabled = false, double retractDistanceMm = 0.0)
    {
        var activeH = tree.Hinges.FirstOrDefault(h => h.BendId == activeBendId);
        double target = activeH?.TargetDeflectionThetaDeg ?? 90.0;
        double maxAng = Math.Min(182.0, target + 2.0);
        int adjP = activeH?.ParentFlangeId ?? -1, adjC = activeH?.ChildFlangeId ?? -1;
        double stCenterZ = station?.ZCenterMm ?? 1250.0;

        for (int s = 1; s <= 10; s++)
        {
            double ang = maxAng * s / 10.0;
            if (CheckFrameHit(tree, activeBendId, committed, ang, flipPart, bgX, bgR, adjP, adjC,
                punchCFeatures, punchFlipped, punchHeightMm, station, retractEnabled, retractDistanceMm,
                out string grp, out int fid, out Vector3 mn, out Vector3 mx))
            {
                double lo = maxAng * (s - 1) / 10.0, hi = ang;
                for (int b = 0; b < 5; b++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (CheckFrameHit(tree, activeBendId, committed, mid, flipPart, bgX, bgR, adjP, adjC,
                        punchCFeatures, punchFlipped, punchHeightMm, station, retractEnabled, retractDistanceMm,
                        out string mGrp, out int mFid, out Vector3 mMn, out Vector3 mMx))
                    {
                        hi = mid; grp = mGrp; fid = mFid; mn = mMn; mx = mMx;
                    }
                    else lo = mid;
                }
                string sug = grp == "PUNCH"
                    ? "USE_GOOSENECK_OR_SWAP_STEP"
                    : (grp == "BACKGAUGE" ? "RETRACT_BACKGAUGE" : "FLIP_PART_OR_SWAP_STEP");
                return new(stepIndex, activeBendId, true, "BVH_3D_4LEVEL", grp, fid,
                    Math.Round(hi, 2), target, maxAng, 0.0,
                    new(mn.X, mn.Y, mn.Z), new(mx.X, mx.Y, mx.Z), true, "DIE_CONTACT", 0.0, sug,
                    $"Va chạm {grp} (Flange F{fid}) tại góc {hi:F1}° — gợi ý: {sug}");
            }
        }

        // Part Extraction check at target angle (locked return flanges enclosing punch body)
        var endFr = FoilHingeKinematicsClient.BuildMachineReindexedFrame(
            tree, activeBendId, committed, target, stCenterZ, flipPart, bgX, bgR);
        string extMode = CheckExtraction(endFr, adjP, adjC, out int trapFlange, out Vector3 tMn, out Vector3 tMx);
        if (extMode == "LOCKED_TRAP")
        {
            return new(stepIndex, activeBendId, true, "BVH_3D_4LEVEL", "EXTRACTION", trapFlange,
                Math.Round(target, 2), target, maxAng, 0.0,
                new(tMn.X, tMn.Y, tMn.Z), new(tMx.X, tMx.Y, tMx.Z), false, "LOCKED_TRAP", 180.0,
                "USE_WINDOW_PUNCH_OR_REORDER",
                $"Khóa rút phôi (LOCKED_TRAP) quanh chày ở góc {target:F1}° — cần chày cửa sổ hoặc đổi thứ tự!");
        }

        if (externalCollisionFlag)
            return new(stepIndex, activeBendId, true, "BVH_3D_4LEVEL", "RAM", adjC >= 0 ? adjC : 0,
                Math.Round(target * 0.72, 1), target, maxAng, 0.0,
                new(-20, 90, 1230), new(20, 130, 1270), true, "DIE_CONTACT", 0.0, "SWAP_STEPS_5_6_OR_FLIP",
                $"Va chạm dầm trên (RAM) tại góc {target * 0.72:F1}° — đảo bước hoặc lật phôi!");

        return new(stepIndex, activeBendId, false, tree.AllBendsParallel ? "FAST_2D_PARALLEL" : "BVH_3D_4LEVEL",
            "NONE", null, target, target, maxAng, 25.0, null, null, true, extMode, 0.0, "NONE", "OK");
    }

    private static bool CheckFrameHit(
        FoilHingeTreeDto tree, string activeBendId, IReadOnlyDictionary<string, double> committed,
        double theta, bool flipPart, double bgX, double bgR, int adjP, int adjC,
        IReadOnlyList<PunchCFeatureDto>? punchCFeatures, bool punchFlipped, double punchHeightMm,
        PlannedStationDto? station, bool retractEnabled, double retractDistanceMm,
        out string group, out int flangeId, out Vector3 hitMin, out Vector3 hitMax)
    {
        double stCenterZ = station?.ZCenterMm ?? 1250.0;
        float zMin = station is not null && station.LengthMm >= 20.0 ? (float)station.ZStartMm : 200f;
        float zMax = station is not null && station.LengthMm >= 20.0 ? (float)(station.ZStartMm + station.LengthMm) : 2300f;
        float hornCut = station is not null && (station.HasLeftHorn || station.HasRightHorn) && station.HornClearanceMm > 0.0
            ? MathF.Min((float)station.HornClearanceMm, 0.28f * (zMax - zMin)) : 0f;
        float uzMin = station?.HasLeftHorn == true ? zMin + hornCut : zMin;
        float uzMax = station?.HasRightHorn == true ? zMax - hornCut : zMax;

        var fr = FoilHingeKinematicsClient.BuildMachineReindexedFrame(
            tree, activeBendId, committed, theta, stCenterZ, flipPart, bgX, bgR, punchHeightMm: punchHeightMm);
        float pTip = (float)fr.PunchTipYMm, pTop = pTip + (float)fr.PunchHeightMm;
        var obs = new List<(string Name, Vector3 Mn, Vector3 Mx, bool SkipAdj)>(6);
        if (punchCFeatures is { Count: > 0 })
        {
            var eff = punchCFeatures.Select(cf => punchFlipped
                ? new PunchCFeatureDto(-cf.CSide, -cf.CDepthMm, cf.CLowMm, cf.CHighMm) : cf).ToArray();
            var neg = eff.FirstOrDefault(f => f.CSide < 0);
            var pos = eff.FirstOrDefault(f => f.CSide > 0);
            float cLow = pTip + (float)Math.Max(18.0, neg is not null && pos is not null ? Math.Min(neg.CLowMm, pos.CLowMm) : (neg ?? pos)!.CLowMm);
            float cHigh = pTip + (float)Math.Min(fr.PunchHeightMm - 16.0, neg is not null && pos is not null ? Math.Max(neg.CHighMm, pos.CHighMm) : (neg ?? pos)!.CHighMm);
            float sMinX = neg is not null ? (float)neg.CDepthMm : (float)pos!.CDepthMm - 4.8f;
            float sMaxX = pos is not null ? (float)pos.CDepthMm : (float)neg!.CDepthMm + 4.8f;
            obs.Add(("PUNCH", new(sMinX, cLow, uzMin), new(sMaxX, cHigh, uzMax), true));
            obs.Add(("PUNCH", new(-20f, cHigh, uzMin), new(20f, pTop, uzMax), false));
        }
        else
        {
            obs.Add(("PUNCH", new(-13f, pTip + 16f, zMin), new(13f, pTop, zMax), true));
        }
        obs.Add(("RAM", new(-55f, pTop, 100f), new(55f, pTop + 260f, 2400f), false));
        obs.Add(("DIE", new(-32f, -58f, zMin), new(32f, -4f, zMax), true));
        float retShift = retractEnabled && theta > 0.5 ? (float)Math.Max(20.0, retractDistanceMm) : 0f;
        obs.Add(("BACKGAUGE", new((float)Math.Max(25.0, bgX) + 5f + retShift, (float)bgR - 28f, zMin),
            new((float)Math.Max(25.0, bgX) + 38f + retShift, (float)bgR - 13f, zMax), true));
        foreach (var fl in fr.Flanges)
        {
            bool isAdj = fl.FlangeId == adjP || fl.FlangeId == adjC;
            if (!TryBounds(fl, out var fMn, out var fMx)) continue;
            foreach (var (name, oMn, oMx, skipAdj) in obs)
            {
                if (skipAdj && isAdj) continue;
                if (fMn.X <= oMx.X && fMx.X >= oMn.X && fMn.Y <= oMx.Y && fMx.Y >= oMn.Y && fMn.Z <= oMx.Z && fMx.Z >= oMn.Z)
                {
                    group = name; flangeId = fl.FlangeId;
                    hitMin = Vector3.Max(fMn, oMn); hitMax = Vector3.Min(fMx, oMx);
                    return true;
                }
            }
        }
        group = "NONE"; flangeId = -1; hitMin = hitMax = Vector3.Zero;
        return false;
    }

    private static string CheckExtraction(
        FoilHingeKinematicsClient.FoilRenderFrame fr, int adjP, int adjC,
        out int trapFlange, out Vector3 mn, out Vector3 mx)
    {
        float pTip = (float)fr.PunchTipYMm, pTop = pTip + (float)fr.PunchHeightMm;
        bool blockNeg = false, blockPos = false;
        trapFlange = -1; mn = mx = Vector3.Zero;
        foreach (var fl in fr.Flanges)
        {
            if (fl.FlangeId == adjP || fl.FlangeId == adjC || !TryBounds(fl, out var fMn, out var fMx)) continue;
            if (fMx.Y > pTip + 22f && fMn.Y < pTop)
            {
                if (fMn.X < 0f && fMx.X > -18f) { blockNeg = true; trapFlange = fl.FlangeId; mn = fMn; mx = fMx; }
                if (fMx.X > 0f && fMn.X < 18f) { blockPos = true; trapFlange = fl.FlangeId; mn = fMn; mx = fMx; }
            }
        }
        if (blockNeg && blockPos) return "LOCKED_TRAP";
        if (blockNeg || blockPos) return "Z_SLIDE_LEFT";
        return "DIE_CONTACT";
    }

    private static bool TryBounds(FoilHingeKinematicsClient.FoilRenderFlange fl, out Vector3 mn, out Vector3 mx)
    {
        mn = new(float.PositiveInfinity); mx = new(float.NegativeInfinity);
        if (fl.InterleavedPosNorm.Length < 6) return false;
        for (int i = 0; i < fl.InterleavedPosNorm.Length; i += 6)
        {
            var p = new Vector3(fl.InterleavedPosNorm[i], fl.InterleavedPosNorm[i + 1], fl.InterleavedPosNorm[i + 2]);
            mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p);
        }
        return float.IsFinite(mn.X);
    }
}
