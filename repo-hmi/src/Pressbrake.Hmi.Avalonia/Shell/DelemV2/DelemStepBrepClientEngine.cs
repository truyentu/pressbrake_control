using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Client-side ISO-10303-21 (<c>.STEP</c>) B-Rep sheet-metal recognizer and neutral-axis unfolder
/// (<c>UP-01</c> / <c>GB-02</c>). Converges 1:1 with Core &amp; Sidecar across filleted/mitered CAD,
/// acute/obtuse angles (<c>0°..180°</c>), return C-channels, and <c>mm/inch/metre</c> unit headers.
/// </summary>
public static partial class DelemStepBrepClientEngine
{
    public const string InvalidStepErrorCode = "ERR_INVALID_STEP_GEOMETRY";
    private static readonly Regex EntityRx = new(@"#(\d+)\s*=\s*([^;]+);", RegexOptions.Compiled);
    private static readonly Regex CylRx = new(
        @"CYLINDRICAL_SURFACE\s*\(\s*'[^']*'\s*,\s*#\d+\s*,\s*([+-]?\d+(?:\.\d+)?(?:[Ee][+-]?\d+)?)\s*\)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ProdRx = new(
        @"PRODUCT\s*\(\s*'([^']*)'\s*,\s*'([^']*)'",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex InchUnitRx = new(
        @"(?:'INCH'|\.INCH\.|\bCONVERSION_BASED_UNIT\s*\(\s*'INCH')",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private sealed record PlanarCluster(Vector3 Normal, double Offset, double Area, Vector3 Centroid, List<Vector3> Points);
    private sealed record SheetWeb(Vector3 Normal, double Thickness, double Area, Vector3 Centroid, List<Vector3> Points);
    private sealed record BendEdgeCand(double Score, int U, int V, double MinDist, Vector3 Axis, Vector3 JointPt);

    public static StepUnfoldResultDto UnfoldStepContent(string? stepText, string fileName, double kFactor = 0.44)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName);
        if (string.IsNullOrWhiteSpace(stem)) stem = "STEP_PART";
        double safeK = double.IsFinite(kFactor) ? Math.Clamp(kFactor, 0.20, 0.50) : 0.44;
        if (string.IsNullOrWhiteSpace(stepText)
            || !stepText.Contains("ISO-10303-21", StringComparison.OrdinalIgnoreCase)
            || !stepText.Contains("DATA;", StringComparison.OrdinalIgnoreCase))
            return Fail(InvalidStepErrorCode, stem, safeK);

        double unitScale = DetectUnitScaleToMm(stepText);
        if (ProdRx.Match(stepText) is { Success: true } pm && pm.Groups[2].Value is { Length: > 0 } pn && pn != "Part")
            stem = pn.Trim();

        var ent = new Dictionary<int, string>();
        foreach (Match m in EntityRx.Matches(stepText))
            if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                ent[id] = m.Groups[2].Value.Trim();

        var rawFaces = ParsePlanarFaces(ent, (float)unitScale, out var allPts);
        if (rawFaces.Count < 2 || allPts.Count < 4) return Fail(InvalidStepErrorCode, stem, safeK);

        Vector3 bMin = allPts[0], bMax = allPts[0];
        foreach (var p in allPts) { bMin = Vector3.Min(bMin, p); bMax = Vector3.Max(bMax, p); }
        Vector3 ext = bMax - bMin;
        double maxSpan = Math.Max(ext.X, Math.Max(ext.Y, ext.Z));

        var clusters = ClusterCoplanarFaces(rawFaces);
        if (!TryFindUniformWebs(clusters, maxSpan, out double tMed, out var webs))
            return Fail(StepUnfoldResultDto.NonSheetMetalErrorCode, stem, safeK);

        double rIn = ResolveInnerRadius(ExtractCylRadiiMm(stepText, unitScale), tMed);
        var bfsEdges = BuildBendSpanningTree(webs, 2.6 * (rIn + tMed) + 2.0, out int startWeb, out bool isClosedTube);
        if (isClosedTube) return Fail(StepUnfoldResultDto.NonSheetMetalErrorCode, stem, safeK);

        Vector3 domAxis = bfsEdges.Count > 0 ? bfsEdges[0].Axis : Vector3.UnitZ;
        double minProj = allPts.Min(p => DotD(p, domAxis)), maxProj = allPts.Max(p => DotD(p, domAxis));
        double bendLen = Math.Round(Math.Max(1.0, maxProj - minProj), 3);

        var orientedNormals = new Dictionary<int, Vector3>();
        if (bfsEdges.Count > 0)
        {
            var e0 = bfsEdges[0];
            Vector3 tv0 = InteriorTangent(e0.Axis, webs[e0.V], e0.JointPt);
            orientedNormals[e0.U] = DotD(tv0, webs[e0.U].Normal) >= 0.0 ? webs[e0.U].Normal : -webs[e0.U].Normal;
        }
        else orientedNormals[startWeb] = webs[startWeb].Normal;

        var legDeduct = new double[webs.Count];
        var legAxes = new Dictionary<int, Vector3>();
        var bendsOut = new List<StepBendFeatureDto>(bfsEdges.Count);
        double totalBa = 0.0;

        for (int idx = 0; idx < bfsEdges.Count; idx++)
        {
            var e = bfsEdges[idx];
            Vector3 tu = InteriorTangent(e.Axis, webs[e.U], e.JointPt);
            Vector3 tv = InteriorTangent(e.Axis, webs[e.V], e.JointPt);
            legAxes.TryAdd(e.U, e.Axis);
            legAxes.TryAdd(e.V, e.Axis);

            double incDeg = Math.Round(Math.Acos(Math.Clamp(DotD(tu, tv), -1.0, 1.0)) * (180.0 / Math.PI), 3);
            double thetaDeg = 180.0 - incDeg;
            double theta = thetaDeg * (Math.PI / 180.0);
            bool isHem = thetaDeg > 175.0;
            double ba = isHem ? Math.PI * (rIn + Math.Clamp(safeK, 0.25, 0.50) * tMed) : theta * (rIn + safeK * tMed);
            double ossb = isHem ? (rIn + tMed) : Math.Tan(0.5 * theta) * (rIn + tMed);
            if (e.MinDist < 0.06) { legDeduct[e.U] += ossb; legDeduct[e.V] += ossb; }

            Vector3 nu = orientedNormals.TryGetValue(e.U, out var nPrev) ? nPrev : webs[e.U].Normal;
            bool isUp = DotD(tv, nu) >= -1e-6;
            Vector3 bRot = Vector3.Cross(-tu, tv);
            if (bRot.LengthSquared() > 1e-8f)
            {
                Vector3 bHat = Vector3.Normalize(bRot);
                Vector3 nv = isUp ? Vector3.Cross(bHat, tv) : -Vector3.Cross(bHat, tv);
                orientedNormals[e.V] = nv.LengthSquared() > 1e-8f ? Vector3.Normalize(nv) : nu;
            }
            else orientedNormals[e.V] = nu;

            double eMin = webs[e.U].Points.Concat(webs[e.V].Points).Min(p => DotD(p, e.Axis));
            double eMax = webs[e.U].Points.Concat(webs[e.V].Points).Max(p => DotD(p, e.Axis));
            bendsOut.Add(new StepBendFeatureDto(
                idx + 1, incDeg, Math.Round(rIn, 4), Math.Round(Math.Max(1.0, eMax - eMin), 3), 0.0,
                Math.Round(ba, 4), Math.Round(2.0 * ossb - ba, 4), isUp ? "UP" : "DOWN"));
            totalBa += ba;
        }

        var orderedNodes = new List<int>(1 + bfsEdges.Count) { startWeb };
        orderedNodes.AddRange(bfsEdges.Select(e => e.V));
        var legs = new double[orderedNodes.Count];
        for (int i = 0; i < orderedNodes.Count; i++)
        {
            int k = orderedNodes[i];
            Vector3 tan = SafeCrossNorm(legAxes.TryGetValue(k, out var la) ? la : domAxis, webs[k].Normal);
            double sMin = webs[k].Points.Min(p => DotD(p, tan));
            double sMax = webs[k].Points.Max(p => DotD(p, tan));
            legs[i] = Math.Max(0.5, (sMax - sMin) - legDeduct[k]);
        }

        double runPos = legs.Length > 0 ? legs[0] : 0.0;
        for (int i = 0; i < bendsOut.Count; i++)
        {
            bendsOut[i] = bendsOut[i] with { BendPositionMm = Math.Round(runPos + 0.5 * bendsOut[i].BendAllowanceMm, 3) };
            if (i + 1 < legs.Length) runPos += bendsOut[i].BendAllowanceMm + legs[i + 1];
        }

        double flatLen = Math.Round(legs.Sum() + totalBa, 4);
        var genSteps = bendsOut.Select((b, idx) =>
        {
            double thDeg = 180.0 - b.BendAngleDeg;
            double ossb = thDeg > 175.0 ? (b.InnerRadiusMm + tMed) : Math.Tan(0.5 * thDeg * Math.PI / 180.0) * (rIn + tMed);
            return new BendStepDto(
                idx + 1, thDeg > 175.0 ? 30.0 : b.BendAngleDeg, b.BendLengthMm, Math.Round(Math.Max(15.0, legs[idx] + ossb), 3),
                0.0, Math.Round(bendLen * 0.2, 1), Math.Round(bendLen * 0.8, 1), 35.0, 10.0, 200, 0.0, 0.0,
                null, null, 1, b.Direction, null);
        }).ToArray();
        var part = new PartProgramDto(
            stem, stem, 1, "MAT-S235-3MM", Math.Round(tMed, 3), "PUNCH-STD-86", "DIE-V24-88", "VI", false, genSteps);
        var (flat2d, foilTree) = BuildFlatAndFoilFromLegs(stem, tMed, bendLen, safeK, legs, bendsOut);
        return new StepUnfoldResultDto(
            true, null, stem, Math.Round(tMed, 4), flatLen, bendLen, safeK,
            [new(0, 0), new(flatLen, 0), new(flatLen, bendLen), new(0, bendLen)], bendsOut, part,
            FlatPattern2D: flat2d, FoilTree: foilTree, Classification: "SHEET_METAL", Diagnostics: []);
    }

    private static StepUnfoldResultDto Fail(string err, string name, double k) =>
        new(false, err, name, 0.0, 0.0, 0.0, k, [], [], null);

    private static double DetectUnitScaleToMm(string txt) =>
        InchUnitRx.IsMatch(txt) ? 25.4
        : txt.Contains(".MILLI.", StringComparison.OrdinalIgnoreCase) ? 1.0
        : txt.Contains("SI_UNIT($,.METRE.)", StringComparison.OrdinalIgnoreCase) ? 1000.0 : 1.0;

    private static List<double> ExtractCylRadiiMm(string txt, double scale) =>
        CylRx.Matches(txt)
            .Select(m => double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) ? Math.Round(r * scale, 5) : 0.0)
            .Where(mm => mm is >= 0.05 and <= 500.0).Distinct().OrderBy(x => x).ToList();

    private static double ResolveInnerRadius(List<double> radii, double t)
    {
        foreach (double rIn in radii)
            foreach (double rOut in radii)
                if (Math.Abs((rOut - rIn) - t) <= 0.18) return rIn;
        var small = radii.Where(r => r <= 20.0).ToList();
        return small.Count > 0 ? small[0] : Math.Round(t, 3);
    }

    private static double DotD(Vector3 a, Vector3 b) => (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z;
    private static Vector3 SafeCrossNorm(Vector3 a, Vector3 b) =>
        Vector3.Cross(a, b) is var c && c.LengthSquared() >= 1e-8f ? Vector3.Normalize(c) : Vector3.UnitX;
    private static Vector3 InteriorTangent(Vector3 axis, SheetWeb web, Vector3 jp) =>
        SafeCrossNorm(axis, web.Normal) is var t && DotD(t, web.Centroid - jp) >= 0.0 ? t : -t;
}
