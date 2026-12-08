using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Builds pure .NET <see cref="FlatPattern2DDto"/> and <see cref="FoilHingeTreeDto"/> from unfolded
/// bend chains (offline B-Rep fallback and default catalog product visualization).
/// </summary>
public static partial class DelemStepBrepClientEngine
{
    public static (FlatPattern2DDto Flat, FoilHingeTreeDto Foil) BuildFlatAndFoilFromLegs(
        string partName,
        double thicknessMm,
        double flatWidthMm,
        double kFactor,
        IReadOnlyList<double> legsMm,
        IReadOnlyList<StepBendFeatureDto> bends)
    {
        double w = Math.Max(20.0, flatWidthMm);
        double t = Math.Max(0.5, thicknessMm);
        var flanges = new List<FoilFlangeNodeDto>(Math.Max(1, legsMm.Count));
        var hinges = new List<FoilHingeJointDto>(bends.Count);
        var bendLines = new List<FlatBendLine2DDto>(bends.Count);

        double curX = 0.0;
        int nFlanges = Math.Max(1, legsMm.Count);
        for (int i = 0; i < nFlanges; i++)
        {
            double leg = i < legsMm.Count ? Math.Max(8.0, legsMm[i]) : 40.0;
            double x0 = curX;
            double x1 = curX + leg;
            if (i > 0 && i - 1 < bends.Count) x0 -= 0.5 * bends[i - 1].BendAllowanceMm;
            if (i < bends.Count) x1 += 0.5 * bends[i].BendAllowanceMm;

            var verts = new Vec3Dto[]
            {
                new(Math.Round(x0, 4), 0, 0), new(Math.Round(x1, 4), 0, 0),
                new(Math.Round(x1, 4), Math.Round(w, 4), 0), new(Math.Round(x0, 4), Math.Round(w, 4), 0),
            };
            var edges = new Vec3Dto[]
            {
                verts[0], verts[1], verts[1], verts[2], verts[2], verts[3], verts[3], verts[0],
            };
            flanges.Add(new FoilFlangeNodeDto(
                i, i == 0 ? null : i - 1, i == 0 ? null : $"B{i}", i == 0,
                verts, [0, 1, 2, 0, 2, 3], edges, new Vec3Dto(0, 0, 1)));

            curX += leg;
            if (i < bends.Count)
            {
                var b = bends[i];
                double midX = Math.Round(curX + 0.5 * b.BendAllowanceMm, 4);
                double theta = Math.Round(Math.Clamp(180.0 - b.BendAngleDeg, 0.0, 180.0), 3);
                int dirSign = string.Equals(b.Direction, "DOWN", StringComparison.OrdinalIgnoreCase) ? -1 : 1;
                string kind = theta >= 175.0 ? "HEM" : "STANDARD";
                bendLines.Add(new FlatBendLine2DDto(
                    $"B{i + 1}", b.BendOrder, new Point2DDto(midX, 0), new Point2DDto(midX, Math.Round(w, 4)),
                    b.BendAngleDeg, theta, dirSign >= 0 ? "UP" : "DOWN", kind,
                    b.InnerRadiusMm, b.BendAllowanceMm, b.BendDeductionMm, kFactor,
                    Math.Round(w, 3), b.InnerRadiusMm <= 0.02));
                hinges.Add(new FoilHingeJointDto(
                    $"B{i + 1}", b.BendOrder, i, i + 1,
                    new Vec3Dto(midX, Math.Round(w * 0.5, 4), 0),
                    new Vec3Dto(0, 1, 0), new Vec3Dto(1, 0, 0),
                    b.BendAngleDeg, theta, dirSign, b.InnerRadiusMm, b.BendAllowanceMm,
                    Math.Round(w, 3), kind, b.InnerRadiusMm <= 0.02));
                curX += b.BendAllowanceMm;
            }
        }

        double flatLen = Math.Round(Math.Max(20.0, curX), 4);
        var outer = new Point2DDto[] { new(0, 0), new(flatLen, 0), new(flatLen, Math.Round(w, 4)), new(0, Math.Round(w, 4)) };
        var flat = new FlatPattern2DDto(
            outer, [], bendLines, [], flatLen, Math.Round(w, 4), Math.Round(flatLen * w, 3), false, []);
        var foil = new FoilHingeTreeDto(partName, Math.Round(t, 4), 0, true, flanges, hinges);
        return (flat, foil);
    }

    public static (FlatPattern2DDto Flat, FoilHingeTreeDto Foil) BuildFoilFromCatalogBends(
        string partName, double thicknessMm, IReadOnlyList<DelemBendRow> bends)
    {
        if (bends.Count == 0)
            return BuildFlatAndFoilFromLegs(partName, thicknessMm, 200.0, 0.44, [120.0], []);

        double widthMm = Math.Clamp(bends.Max(b => b.LenMm), 80.0, 1200.0);
        var legs = new List<double>(bends.Count + 1);
        var feats = new List<StepBendFeatureDto>(bends.Count);
        double t = Math.Max(0.8, thicknessMm);
        for (int i = 0; i < bends.Count; i++)
        {
            var b = bends[i];
            double leg = Math.Clamp(b.X1Mm * 0.65, 24.0, 140.0);
            legs.Add(Math.Round(leg, 2));
            double thetaRad = Math.Clamp(180.0 - b.AngleDeg, 5.0, 179.0) * (Math.PI / 180.0);
            double ba = Math.Round(thetaRad * (t + 0.44 * t), 4);
            double ossb = Math.Tan(0.5 * thetaRad) * (2.0 * t);
            feats.Add(new StepBendFeatureDto(
                b.OrigCrease, b.AngleDeg, t, Math.Round(b.LenMm, 2),
                Math.Round(b.PosMm, 2), ba, Math.Round(2.0 * ossb - ba, 4),
                b.FlipPart ? "DOWN" : "UP"));
        }
        legs.Add(55.0);
        return BuildFlatAndFoilFromLegs(partName, t, widthMm, 0.44, legs, feats);
    }
}
