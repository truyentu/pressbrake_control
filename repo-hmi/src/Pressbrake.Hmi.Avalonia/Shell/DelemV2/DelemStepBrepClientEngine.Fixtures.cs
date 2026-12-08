using System.Globalization;
using System.Numerics;
using System.Text;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

public static partial class DelemStepBrepClientEngine
{
    public static string BuildSampleStepContent(int sampleIndex)
    {
        int idx = Math.Clamp(sampleIndex, 0, 3);
        return idx switch
        {
            0 => BuildOpenProfileStep(
                "5050_Bracket_2mm", 200.0, 2.0, 2.0,
                [(0, 50), (0, 0), (100, 0), (100, 50)]),
            1 => BuildOpenProfileStep(
                "6100_Container_Box", 250.0, 1.5, 1.5,
                [(0, 30), (0, 50), (60, 50), (60, 0), (180, 0), (180, 50), (240, 50), (240, 30)]),
            2 => BuildOpenProfileStep(
                "8100_MotorCover", 400.0, 2.0, 2.0,
                [(0, 35), (0, 0), (80, 0), (80, 45), (160, 45), (160, 110),
                 (340, 110), (340, 45), (420, 45), (420, 0), (500, 0), (500, 35)]),
            _ => BuildExtrudedPolygonStep(
                [(0, 0), (50, 0), (50, 50), (0, 50)], 50.0, "99_Solid_Cube_50mm", []),
        };
    }

    private static string BuildOpenProfileStep(
        string partName, double extrudeZMm, double t, double rIn, IReadOnlyList<(double X, double Y)> spine)
    {
        var left = new List<(double X, double Y)>();
        var right = new List<(double X, double Y)>();
        int m = spine.Count;
        for (int i = 0; i < m; i++)
        {
            Vector2 nSum = Vector2.Zero;
            if (i > 0)
            {
                var d0 = Vector2.Normalize(new Vector2(
                    (float)(spine[i].X - spine[i - 1].X), (float)(spine[i].Y - spine[i - 1].Y)));
                nSum += new Vector2(-d0.Y, d0.X);
            }
            if (i + 1 < m)
            {
                var d1 = Vector2.Normalize(new Vector2(
                    (float)(spine[i + 1].X - spine[i].X), (float)(spine[i + 1].Y - spine[i].Y)));
                nSum += new Vector2(-d1.Y, d1.X);
            }
            float denom = Math.Max(0.35f, 0.5f * nSum.LengthSquared());
            Vector2 off = (i == 0 || i == m - 1 ? Vector2.Normalize(nSum) : nSum / denom) * (float)(0.5 * t);
            left.Add((spine[i].X + off.X, spine[i].Y + off.Y));
            right.Add((spine[i].X - off.X, spine[i].Y - off.Y));
        }
        right.Reverse();
        left.AddRange(right);
        return BuildExtrudedPolygonStep(left, extrudeZMm, partName, [rIn, rIn + t]);
    }

    public static string BuildExtrudedPolygonStep(
        IReadOnlyList<(double X, double Y)> polyXy, double extrudeZMm, string partName, IReadOnlyList<double> radii)
    {
        var sb = new StringBuilder(4096);
        sb.AppendLine("ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION(('Pressbrake Sheet Metal'),'2;1');");
        sb.AppendLine($"FILE_NAME('{partName}.step','2026-12-06T00:00:00',('PB'),('PB'),'PB','PB','');");
        sb.AppendLine("FILE_SCHEMA(('AUTOMOTIVE_DESIGN'));\nENDSEC;\nDATA;");
        sb.AppendLine($"#7 = PRODUCT('{partName}','{partName}','',(#8));");
        sb.AppendLine("#12 = ( LENGTH_UNIT() NAMED_UNIT(*) SI_UNIT(.MILLI.,.METRE.) );");
        int eid = 30, n = polyXy.Count;
        int Add(string expr)
        {
            eid++; sb.Append('#').Append(eid).Append(" = ").Append(expr).AppendLine(";"); return eid;
        }
        static string F(double v) => v.ToString("F5", CultureInfo.InvariantCulture);

        var bP = polyXy.Select(p => Add($"CARTESIAN_POINT('',({F(p.X)},{F(p.Y)},0.0))")).ToArray();
        var tP = polyXy.Select(p => Add($"CARTESIAN_POINT('',({F(p.X)},{F(p.Y)},{F(extrudeZMm)}))")).ToArray();
        var bV = bP.Select(p => Add($"VERTEX_POINT('',#{p})")).ToArray();
        var tV = tP.Select(p => Add($"VERTEX_POINT('',#{p})")).ToArray();
        int dirZ = Add("DIRECTION('',(0.,0.,1.))");
        int dirNz = Add("DIRECTION('',(0.,0.,-1.))");
        int dirX = Add("DIRECTION('',(1.,0.,0.))");
        int Edge(int v1, int v2) => Add($"EDGE_CURVE('',#{v1},#{v2},#{dirX},.T.)");
        var bE = Enumerable.Range(0, n).Select(i => Edge(bV[i], bV[(i + 1) % n])).ToArray();
        var tE = Enumerable.Range(0, n).Select(i => Edge(tV[i], tV[(i + 1) % n])).ToArray();
        var vE = Enumerable.Range(0, n).Select(i => Edge(bV[i], tV[i])).ToArray();

        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            double dx = polyXy[j].X - polyXy[i].X, dy = polyXy[j].Y - polyXy[i].Y;
            double len = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy));
            int o1 = Add($"ORIENTED_EDGE('',*,*,#{bE[i]},.T.)");
            int o2 = Add($"ORIENTED_EDGE('',*,*,#{vE[j]},.T.)");
            int o3 = Add($"ORIENTED_EDGE('',*,*,#{tE[i]},.F.)");
            int o4 = Add($"ORIENTED_EDGE('',*,*,#{vE[i]},.F.)");
            int el = Add($"EDGE_LOOP('',(#{o1},#{o2},#{o3},#{o4}))");
            int fb = Add($"FACE_OUTER_BOUND('',#{el},.T.)");
            int dn = Add($"DIRECTION('',({F(dy / len)},{F(-dx / len)},0.0))");
            int pl = Add($"PLANE('',#{Add($"AXIS2_PLACEMENT_3D('',#{bP[i]},#{dn},#{dirZ})")})");
            Add($"ADVANCED_FACE('',(#{fb}),#{pl},.T.)");
        }
        string bL = string.Join(",", Enumerable.Range(0, n).Reverse()
            .Select(i => "#" + Add($"ORIENTED_EDGE('',*,*,#{bE[i]},.F.)")));
        int bFb = Add($"FACE_OUTER_BOUND('',#{Add($"EDGE_LOOP('',({bL}))")},.T.)");
        int bPl = Add($"PLANE('',#{Add($"AXIS2_PLACEMENT_3D('',#{bP[0]},#{dirNz},#{dirX})")})");
        Add($"ADVANCED_FACE('',(#{bFb}),#{bPl},.T.)");

        string tL = string.Join(",", Enumerable.Range(0, n)
            .Select(i => "#" + Add($"ORIENTED_EDGE('',*,*,#{tE[i]},.T.)")));
        int tFb = Add($"FACE_OUTER_BOUND('',#{Add($"EDGE_LOOP('',({tL}))")},.T.)");
        int tPl = Add($"PLANE('',#{Add($"AXIS2_PLACEMENT_3D('',#{tP[0]},#{dirZ},#{dirX})")})");
        Add($"ADVANCED_FACE('',(#{tFb}),#{tPl},.T.)");

        foreach (double r in radii)
            Add($"CYLINDRICAL_SURFACE('',#{Add($"AXIS2_PLACEMENT_3D('',#{bP[0]},#{dirZ},#{dirX})")},{F(r)})");
        sb.AppendLine("ENDSEC;\nEND-ISO-10303-21;");
        return sb.ToString();
    }
}
