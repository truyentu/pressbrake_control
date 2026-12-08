using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

public static partial class DelemStepBrepClientEngine
{
    private static readonly Regex RefRx = new(@"#(\d+)", RegexOptions.Compiled);
    private static readonly Regex NumRx = new(
        @"[+-]?\d+(?:\.\d*)?(?:[Ee][+-]?\d+)?|[+-]?\.\d+(?:[Ee][+-]?\d+)?",
        RegexOptions.Compiled);

    private static List<PlanarCluster> ParsePlanarFaces(
        Dictionary<int, string> ent, float scale, out List<Vector3> allPts)
    {
        var pts = new Dictionary<int, Vector3>();
        var dirs = new Dictionary<int, Vector3>();
        var verts = new Dictionary<int, int>();
        var rawEdges = new Dictionary<int, (int Rv1, int Rv2)>();
        var rawOEdges = new Dictionary<int, (int EdgeId, bool Sense)>();
        var loops = new Dictionary<int, int[]>();
        var bounds = new Dictionary<int, int>();
        var planes = new Dictionary<int, int>();
        var axes = new Dictionary<int, Vector3>();

        foreach (var (id, body) in ent)
        {
            if (body.StartsWith("CARTESIAN_POINT", StringComparison.OrdinalIgnoreCase) && TryVec3(body, scale, out var cp))
                pts[id] = cp;
            else if (body.StartsWith("DIRECTION", StringComparison.OrdinalIgnoreCase)
                && TryVec3(body, 1.0f, out var dv) && dv.LengthSquared() > 1e-8f)
                dirs[id] = Vector3.Normalize(dv);
            else if (body.StartsWith("VERTEX_POINT", StringComparison.OrdinalIgnoreCase) && Refs(body) is [int vp, ..])
                verts[id] = vp;
            else if (body.StartsWith("EDGE_CURVE", StringComparison.OrdinalIgnoreCase) && Refs(body) is [int va, int vb, ..])
                rawEdges[id] = (va, vb);
            else if (body.StartsWith("ORIENTED_EDGE", StringComparison.OrdinalIgnoreCase) && Refs(body) is { Length: > 0 } orf)
                rawOEdges[id] = (orf[^1], !body.EndsWith(".F.)", StringComparison.OrdinalIgnoreCase));
            else if (body.StartsWith("EDGE_LOOP", StringComparison.OrdinalIgnoreCase))
                loops[id] = Refs(body);
            else if (body.StartsWith("FACE_OUTER_BOUND", StringComparison.OrdinalIgnoreCase) && Refs(body) is [int lp, ..])
                bounds[id] = lp;
            else if (body.StartsWith("PLANE", StringComparison.OrdinalIgnoreCase) && Refs(body) is [int ax, ..])
                planes[id] = ax;
        }
        foreach (var (id, body) in ent)
            if (body.StartsWith("AXIS2_PLACEMENT_3D", StringComparison.OrdinalIgnoreCase)
                && Refs(body) is [_, int dn, ..] && dirs.TryGetValue(dn, out var nv))
                axes[id] = nv;

        allPts = pts.Values.ToList();
        var faces = new List<PlanarCluster>();
        foreach (var (_, body) in ent)
        {
            if (!body.StartsWith("ADVANCED_FACE", StringComparison.OrdinalIgnoreCase)) continue;
            var rf = Refs(body);
            if (rf.Length < 2 || !bounds.TryGetValue(rf[0], out int lid) || !loops.TryGetValue(lid, out var oes)) continue;
            if (!planes.TryGetValue(rf[^1], out int axId) || !axes.TryGetValue(axId, out var norm)) continue;
            if (body.EndsWith(".F.)", StringComparison.OrdinalIgnoreCase)) norm = -norm;

            var poly = new List<Vector3>();
            foreach (int oe in oes)
                if (rawOEdges.TryGetValue(oe, out var oInfo) && rawEdges.TryGetValue(oInfo.EdgeId, out var ev))
                {
                    int vStart = oInfo.Sense ? ev.Rv1 : ev.Rv2;
                    if (verts.TryGetValue(vStart, out int pid) && pts.TryGetValue(pid, out var pv))
                        poly.Add(pv);
                }
            if (poly.Count < 3) continue;

            Vector3 crossSum = Vector3.Zero, cent = Vector3.Zero;
            for (int i = 1; i < poly.Count - 1; i++)
                crossSum += Vector3.Cross(poly[i] - poly[0], poly[i + 1] - poly[0]);
            double area = 0.5 * crossSum.Length();
            if (area < 5.0) continue;
            foreach (var v in poly) cent += v;
            cent /= poly.Count;
            faces.Add(new PlanarCluster(norm, DotD(norm, cent), area, cent, poly));
        }
        return faces;
    }

    private static List<PlanarCluster> ClusterCoplanarFaces(List<PlanarCluster> raw)
    {
        var sorted = raw.OrderByDescending(f => f.Area).ToList();
        var used = new bool[sorted.Count];
        var res = new List<PlanarCluster>();
        for (int i = 0; i < sorted.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            var seed = sorted[i];
            double areaSum = seed.Area;
            Vector3 nSum = seed.Normal * (float)seed.Area, cSum = seed.Centroid * (float)seed.Area;
            var pts = new List<Vector3>(seed.Points);
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int j = i + 1; j < sorted.Count; j++)
                {
                    if (used[j] || DotD(seed.Normal, sorted[j].Normal) <= 0.996 || Math.Abs(seed.Offset - sorted[j].Offset) >= 0.08)
                        continue;
                    if (MinPointDist(pts, sorted[j].Points, out _) > 0.5) continue;
                    used[j] = true; merged = true;
                    areaSum += sorted[j].Area;
                    nSum += sorted[j].Normal * (float)sorted[j].Area;
                    cSum += sorted[j].Centroid * (float)sorted[j].Area;
                    pts.AddRange(sorted[j].Points);
                }
            }
            if (areaSum < 15.0 || nSum.LengthSquared() < 1e-8f) continue;
            var nUnit = Vector3.Normalize(nSum);
            var cAvg = cSum / (float)areaSum;
            res.Add(new PlanarCluster(nUnit, DotD(nUnit, cAvg), areaSum, cAvg, pts));
        }
        return res.OrderByDescending(c => c.Area).ToList();
    }

    private static bool TryFindUniformWebs(
        List<PlanarCluster> clusters, double maxSpan, out double thicknessMm, out List<SheetWeb> webs)
    {
        thicknessMm = 0.0; webs = [];
        if (clusters.Count < 2) return false;
        double minWebArea = Math.Max(35.0, 0.02 * clusters.Sum(c => c.Area));
        var paired = new HashSet<int>();
        for (int i = 0; i < clusters.Count; i++)
        {
            if (paired.Contains(i) || clusters[i].Area < minWebArea) continue;
            int bestJ = -1; double bestScore = double.PositiveInfinity;
            for (int j = i + 1; j < clusters.Count; j++)
            {
                if (paired.Contains(j) || clusters[j].Area < minWebArea * 0.40) continue;
                if (DotD(clusters[i].Normal, clusters[j].Normal) > -0.994) continue;
                double tCand = Math.Abs(DotD(clusters[i].Normal, clusters[i].Centroid - clusters[j].Centroid));
                if (tCand is < 0.3 or > 25.0) continue;
                if (Math.Min(clusters[i].Area, clusters[j].Area) / Math.Max(clusters[i].Area, clusters[j].Area) < 0.40) continue;
                Vector3 dc = clusters[j].Centroid - clusters[i].Centroid;
                double tang = (dc - (float)DotD(dc, clusters[i].Normal) * clusters[i].Normal).Length();
                if (tang > Math.Max(4.0 * tCand, 0.22 * maxSpan)) continue;
                double sc = tCand + 0.25 * tang;
                if (sc < bestScore) { bestScore = sc; bestJ = j; }
            }
            if (bestJ >= 0)
            {
                paired.Add(i); paired.Add(bestJ);
                double tv = Math.Abs(DotD(clusters[i].Normal, clusters[i].Centroid - clusters[bestJ].Centroid));
                webs.Add(new SheetWeb(
                    clusters[i].Normal, tv, 0.5 * (clusters[i].Area + clusters[bestJ].Area),
                    0.5f * (clusters[i].Centroid + clusters[bestJ].Centroid),
                    [.. clusters[i].Points, .. clusters[bestJ].Points]));
            }
        }
        if (webs.Count == 0) return false;
        var sortedT = webs.Select(w => w.Thickness).OrderBy(x => x).ToArray();
        double tMed = sortedT[sortedT.Length / 2];
        if (maxSpan / Math.Max(tMed, 1e-6) < 4.0 || sortedT.Any(t => Math.Abs(t - tMed) > Math.Max(0.18, 0.06 * tMed)))
            return false;
        thicknessMm = Math.Round(tMed, 4);
        return true;
    }

    private static List<BendEdgeCand> BuildBendSpanningTree(
        List<SheetWeb> webs, double gapLimit, out int startWeb, out bool isClosedTube)
    {
        isClosedTube = false;
        var cands = new List<BendEdgeCand>();
        for (int i = 0; i < webs.Count; i++)
            for (int j = i + 1; j < webs.Count; j++)
            {
                Vector3 cr = Vector3.Cross(webs[i].Normal, webs[j].Normal);
                if (cr.Length() < 0.08f) continue;
                Vector3 ax = Vector3.Normalize(cr);
                float dom = MathF.Abs(ax.Z) >= MathF.Abs(ax.X) && MathF.Abs(ax.Z) >= MathF.Abs(ax.Y) ? ax.Z
                    : (MathF.Abs(ax.X) >= MathF.Abs(ax.Y) ? ax.X : ax.Y);
                if (dom < 0f) ax = -ax;
                double minD = MinPointDist(webs[i].Points, webs[j].Points, out Vector3 jp);
                if (minD > gapLimit) continue;
                double overlap = Math.Min(webs[i].Points.Max(p => DotD(p, ax)), webs[j].Points.Max(p => DotD(p, ax)))
                    - Math.Max(webs[i].Points.Min(p => DotD(p, ax)), webs[j].Points.Min(p => DotD(p, ax)));
                if (overlap >= 5.0) cands.Add(new BendEdgeCand(overlap - 0.5 * minD, i, j, minD, ax, jp));
            }
        cands.Sort((a, b) => b.Score.CompareTo(a.Score));
        isClosedTube = IsClosedTubeGraph(webs, cands);
        if (isClosedTube) { startWeb = 0; return []; }

        int[] uf = Enumerable.Range(0, webs.Count).ToArray();
        int Find(int x) { while (uf[x] != x) { uf[x] = uf[uf[x]]; x = uf[x]; } return x; }
        var adj = Enumerable.Range(0, webs.Count).Select(_ => new List<BendEdgeCand>()).ToArray();
        foreach (var c in cands)
        {
            int ru = Find(c.U), rv = Find(c.V);
            if (ru == rv) continue;
            uf[ru] = rv;
            adj[c.U].Add(c);
            adj[c.V].Add(c with { U = c.V, V = c.U });
        }

        int maxDeg = adj.Max(l => l.Count);
        startWeb = webs.Count >= 2 && maxDeg <= 2
            ? Enumerable.Range(0, webs.Count).Where(k => adj[k].Count == 1)
                .OrderBy(k => Math.Round(webs[k].Centroid.X, 2)).ThenBy(k => Math.Round(webs[k].Centroid.Y, 2))
                .DefaultIfEmpty(0).First()
            : Enumerable.Range(0, webs.Count).MaxBy(k => webs[k].Area);

        var visited = new HashSet<int> { startWeb };
        var q = new Queue<int>([startWeb]);
        var bfs = new List<BendEdgeCand>();
        while (q.Count > 0)
        {
            int u = q.Dequeue();
            foreach (var e in adj[u])
                if (visited.Add(e.V)) { bfs.Add(e); q.Enqueue(e.V); }
        }
        return bfs;
    }

    private static bool IsClosedTubeGraph(List<SheetWeb> webs, List<BendEdgeCand> cands)
    {
        if (webs.Count < 3 || cands.Count < 3) return false;
        foreach (var seed in cands)
        {
            var gEdges = cands.Where(c => MathF.Abs(Vector3.Dot(c.Axis, seed.Axis)) > 0.985f).ToList();
            var nodes = gEdges.SelectMany(e => new[] { e.U, e.V }).Distinct().ToList();
            if (nodes.Count < 3 || gEdges.Count < nodes.Count) continue;
            // Reject only if ALL webs in the part wrap around this axis (no perpendicular base web)
            if (nodes.Count != webs.Count) continue;
            Vector3 ax = seed.Axis;
            Vector3 u1 = SafeCrossNorm(ax, MathF.Abs(ax.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX);
            Vector3 u2 = SafeCrossNorm(ax, u1);
            Vector3 ctr = nodes.Aggregate(Vector3.Zero, (acc, id) => acc + webs[id].Centroid) / nodes.Count;
            var angs = nodes.Select(id => Math.Atan2(DotD(webs[id].Centroid - ctr, u2), DotD(webs[id].Centroid - ctr, u1))).OrderBy(a => a).ToArray();
            double maxGap = (angs[0] + 2.0 * Math.PI) - angs[^1];
            for (int i = 1; i < angs.Length; i++) maxGap = Math.Max(maxGap, angs[i] - angs[i - 1]);
            if (maxGap < 175.0 * Math.PI / 180.0) return true;
        }
        return false;
    }

    private static double MinPointDist(List<Vector3> a, List<Vector3> b, out Vector3 mid)
    {
        double best = double.PositiveInfinity; mid = Vector3.Zero;
        foreach (var pa in a)
            foreach (var pb in b)
            {
                double d = Vector3.Distance(pa, pb);
                if (d < best) { best = d; mid = 0.5f * (pa + pb); }
            }
        return best;
    }

    private static int[] Refs(string s) =>
        RefRx.Matches(s).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();

    private static bool TryVec3(string s, float scale, out Vector3 v)
    {
        v = Vector3.Zero;
        int lp = s.LastIndexOf('('), rp = s.IndexOf(')', Math.Max(0, lp));
        if (lp < 0 || rp <= lp) return false;
        var nums = NumRx.Matches(s[(lp + 1)..rp]);
        if (nums.Count < 3) return false;
        if (!float.TryParse(nums[0].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
            !float.TryParse(nums[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float y) ||
            !float.TryParse(nums[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float z) ||
            !float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z))
            return false;
        v = new Vector3(x * scale, y * scale, z * scale);
        return true;
    }
}
