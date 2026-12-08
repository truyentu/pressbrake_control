using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;
using LineShape = Avalonia.Controls.Shapes.Line;
using EllipseShape = Avalonia.Controls.Shapes.Ellipse;

namespace Pressbrake.Hmi.Avalonia.Features.DelemCad;

/// <summary>
/// Renders real unfolded 2D flat patterns (outer polygon, inner cutouts/holes, countersinks,
/// UP/DOWN bend lines, self-overlap warnings) and 3D Foil Hinge Tree previews with crisp CAD
/// black outline edges for <c>DM01</c>, <c>DM02</c>, <c>DM04</c>, and <c>DM06</c>.
/// </summary>
public static partial class Dm02FlatAnd3DCanvasRenderer
{
    public static Canvas RenderRealFlatPattern2D(
        FlatPattern2DDto flat, DelemShellViewModel vm, double width = 860, double height = 480)
    {
        var c = new Canvas { Name = "DelemV2_RealFlatPatternCanvas", Width = width, Height = height, ClipToBounds = true };
        if (flat.OuterContour2D.Count < 3) return c;

        double minX = flat.OuterContour2D.Min(p => p.XMm), maxX = flat.OuterContour2D.Max(p => p.XMm);
        double minY = flat.OuterContour2D.Min(p => p.YMm), maxY = flat.OuterContour2D.Max(p => p.YMm);
        double spanX = Math.Max(1.0, maxX - minX), spanY = Math.Max(1.0, maxY - minY);
        double padX = 78.0, padTop = 58.0, padBot = 58.0;
        double sc = Math.Min((width - 2.0 * padX) / spanX, (height - padTop - padBot) / spanY);
        double offX = (width - spanX * sc) * 0.5, offY = padTop + ((height - padTop - padBot) - spanY * sc) * 0.5;
        Point Map(double x, double y) => new(offX + (x - minX) * sc, offY + (maxY - y) * sc);

        // 1. Outer sheet polygon
        c.Children.Add(new PolyShape
        {
            Name = "DelemV2_FlatOuterPoly",
            Points = [.. flat.OuterContour2D.Select(p => Map(p.XMm, p.YMm))],
            Fill = flat.HasSelfOverlap ? Pal.Brush(0xFE, 0xCA, 0xCA) : Pal.Brush(0x60, 0x9B, 0xEC),
            Stroke = flat.HasSelfOverlap ? Pal.StatusCollisionRed : Pal.DelemDarkBlue,
            StrokeThickness = 2.0,
        });

        // 2. Inner cutouts / holes
        for (int i = 0; i < flat.InnerHoleLoops2D.Count; i++)
        {
            var loop = flat.InnerHoleLoops2D[i];
            if (loop.Count < 3) continue;
            c.Children.Add(new PolyShape
            {
                Name = $"DelemV2_FlatHolePoly_{i}",
                Points = [.. loop.Select(p => Map(p.XMm, p.YMm))],
                Fill = Pal.WorkspaceBg,
                Stroke = Pal.DelemDarkBlue,
                StrokeThickness = 1.6,
            });
        }

        // 3. Countersink markers (dashed outer bevel + solid through-hole)
        for (int i = 0; i < flat.Countersinks.Count; i++)
        {
            var cs = flat.Countersinks[i];
            var ctr = Map(cs.Center.XMm, cs.Center.YMm);
            double rOut = Math.Max(4.0, 0.5 * cs.OuterDiameterMm * sc);
            double rIn = Math.Max(2.5, 0.5 * cs.ThroughDiameterMm * sc);
            var outerRing = new EllipseShape
            {
                Name = $"DelemV2_FlatCountersink_{i}", Width = rOut * 2, Height = rOut * 2,
                Stroke = Pal.Brush(0x7C, 0x3A, 0xED), StrokeThickness = 1.6, StrokeDashArray = [3, 2],
            };
            Canvas.SetLeft(outerRing, ctr.X - rOut); Canvas.SetTop(outerRing, ctr.Y - rOut);
            c.Children.Add(outerRing);
            var inHole = new EllipseShape
            {
                Width = rIn * 2, Height = rIn * 2, Fill = Pal.WorkspaceBg, Stroke = Pal.DelemDarkBlue, StrokeThickness = 1.3,
            };
            Canvas.SetLeft(inHole, ctr.X - rIn); Canvas.SetTop(inHole, ctr.Y - rIn);
            c.Children.Add(inHole);
        }

        // 4. Bend lines (UP = solid orange, DOWN = dashed teal)
        foreach (var b in flat.BendLines2D)
        {
            var p1 = Map(b.Start.XMm, b.Start.YMm);
            var p2 = Map(b.End.XMm, b.End.YMm);
            bool isDown = string.Equals(b.Direction, "DOWN", StringComparison.OrdinalIgnoreCase);
            var line = new LineShape
            {
                Name = $"DelemV2_FlatBendLine_{b.BendId}",
                StartPoint = p1, EndPoint = p2,
                Stroke = isDown ? Pal.CreaseDoneTeal : Pal.CreaseActiveOrange,
                StrokeThickness = 2.8,
            };
            if (isDown) line.StrokeDashArray = [7, 4];
            c.Children.Add(line);

            string tag = $"{b.BendId} {b.Direction} {b.IncludedAngleBetaDeg:F0}°" + (b.IsVirtualBend ? " [R=0]" : "");
            PlaceText(c, (p1.X + p2.X) * 0.5 - 38, (p1.Y + p2.Y) * 0.5 - 10, tag,
                isDown ? Pal.TextOkDark : Pal.Brush(0x9A, 0x34, 0x12), 11.0);
        }

        // 5. Real dimensions & overlap status header
        string hdr = $"Flat Blank: {vm.FormatLen(flat.WidthMm, "F2")} × {vm.FormatLen(flat.HeightMm, "F2")} {vm.UnitLen}" +
                     $" · Bends: {flat.BendLines2D.Count} · Holes: {flat.InnerHoleLoops2D.Count}" +
                     (flat.Countersinks.Count > 0 ? $" · CSK: {flat.Countersinks.Count}" : "");
        PlaceText(c, 20, 12, hdr, Pal.TextPrimary, 13.5);

        string legTxt = $"Legend:  ━━ UP Bend (Orange)   ┄┄ DOWN Bend (Teal)   Area: {flat.FlatAreaMm2:F0} mm²";
        PlaceText(c, 20, height - 28, legTxt, Pal.TextSecondary, 11.5);

        if (flat.HasSelfOverlap)
            PlaceText(c, 20, 32, $"⚠ 2D SELF-OVERLAP DETECTED: {string.Join(", ", flat.OverlapPairs)}", Pal.StatusCollisionRed, 12.5);

        return c;
    }

    public static Canvas RenderFoil3DPreview(
        FoilHingeTreeDto foil,
        IReadOnlyDictionary<string, double> anglesThetaDeg,
        string? activeBendId = null,
        int? collidingFlangeId = null,
        double yawDeg = -34.0,
        double pitchDeg = 24.0,
        double width = 860,
        double height = 480)
    {
        var c = new Canvas { Name = "DelemV2_Foil3DPreviewCanvas", Width = width, Height = height, ClipToBounds = true };
        var mats = FoilHingeKinematicsClient.EvaluateFoldedMatrices(foil, anglesThetaDeg);
        float yaw = (float)(yawDeg * Math.PI / 180.0), pitch = (float)(pitchDeg * Math.PI / 180.0);
        var rot = Matrix4x4.CreateRotationZ(yaw) * Matrix4x4.CreateRotationX(pitch);

        var allPts = new List<Vector3>(128);
        var flangeTris = new List<(Vector3 A, Vector3 B, Vector3 C, float Depth, Color Fill)>();
        var edgeSegs = new List<(Vector3 P0, Vector3 P1, bool IsCol)>();
        Vector3 lightDir = Vector3.Normalize(new(0.35f, -0.55f, 0.75f));

        foreach (var fl in foil.Flanges)
        {
            var wm = mats.TryGetValue(fl.FlangeId, out var m) ? m : Matrix4x4.Identity;
            var xf = wm * rot;
            bool isCol = collidingFlangeId is int cid && cid == fl.FlangeId;
            Vector3 nW = Vector3.TransformNormal(FoilHingeKinematicsClient.ToV3(fl.FlatNormal), xf);
            float nl = nW.LengthSquared() > 1e-6f ? MathF.Abs(Vector3.Dot(Vector3.Normalize(nW), lightDir)) : 0.7f;
            float shade = 0.56f + 0.44f * nl;
            Color fill = isCol
                ? Color.FromRgb((byte)(235 * shade), (byte)(42 * shade), (byte)(42 * shade))
                : Color.FromRgb((byte)(216 * shade), (byte)(172 * shade), (byte)(114 * shade));

            var projV = new Vector3[fl.FlatVertices.Count];
            for (int i = 0; i < fl.FlatVertices.Count; i++)
            {
                projV[i] = Vector3.Transform(FoilHingeKinematicsClient.ToV3(fl.FlatVertices[i]), xf);
                allPts.Add(projV[i]);
            }
            for (int i = 0; i + 2 < fl.TriangleIndices.Count; i += 3)
            {
                int i0 = fl.TriangleIndices[i], i1 = fl.TriangleIndices[i + 1], i2 = fl.TriangleIndices[i + 2];
                if (i0 < projV.Length && i1 < projV.Length && i2 < projV.Length)
                {
                    float zAvg = (projV[i0].Z + projV[i1].Z + projV[i2].Z) / 3f;
                    flangeTris.Add((projV[i0], projV[i1], projV[i2], zAvg, fill));
                }
            }
            for (int i = 0; i + 1 < fl.CadEdgeSegments.Count; i += 2)
            {
                var p0 = Vector3.Transform(FoilHingeKinematicsClient.ToV3(fl.CadEdgeSegments[i]), xf);
                var p1 = Vector3.Transform(FoilHingeKinematicsClient.ToV3(fl.CadEdgeSegments[i + 1]), xf);
                edgeSegs.Add((p0, p1, isCol));
                allPts.Add(p0); allPts.Add(p1);
            }
        }
        if (allPts.Count == 0) return c;

        float mnX = allPts.Min(p => p.X), mxX = allPts.Max(p => p.X);
        float mnY = allPts.Min(p => p.Y), mxY = allPts.Max(p => p.Y);
        double padW = Math.Min(80.0, width * 0.14), padH = Math.Min(76.0, height * 0.16);
        double sc = Math.Min((width - padW) / Math.Max(1f, mxX - mnX), (height - padH) / Math.Max(1f, mxY - mnY));
        double ox = (width - (mxX - mnX) * sc) * 0.5, oy = (height - (mxY - mnY) * sc) * 0.5;
        Point To2D(Vector3 v) => new(ox + (v.X - mnX) * sc, oy + (mxY - v.Y) * sc);

        // Painter's sort back-to-front
        flangeTris.Sort((x, y) => x.Depth.CompareTo(y.Depth));
        foreach (var (a, b, d, _, fill) in flangeTris)
            c.Children.Add(new PolyShape { Points = [To2D(a), To2D(b), To2D(d)], Fill = new SolidColorBrush(fill) });

        // Crisp black CAD outline edges
        var cadBlack = Pal.Brush(0x0F, 0x17, 0x2A);
        foreach (var (p0, p1, isCol) in edgeSegs)
            c.Children.Add(new LineShape
            {
                StartPoint = To2D(p0), EndPoint = To2D(p1),
                Stroke = isCol ? Pal.StatusCollisionRed : cadBlack,
                StrokeThickness = isCol ? 2.0 : 1.35,
            });

        // Hinge crease lines
        foreach (var h in foil.Hinges)
        {
            var wm = mats.TryGetValue(h.ParentFlangeId, out var m) ? m : Matrix4x4.Identity;
            var xf = wm * rot;
            var o = FoilHingeKinematicsClient.ToV3(h.HingeOriginFlat);
            var ax = FoilHingeKinematicsClient.ToV3(h.HingeAxisFlat);
            if (ax.LengthSquared() < 1e-6f) ax = Vector3.UnitY; else ax = Vector3.Normalize(ax);
            float hl = (float)(0.5 * Math.Max(10.0, h.BendLengthMm));
            var s0 = Vector3.Transform(o - ax * hl, xf);
            var s1 = Vector3.Transform(o + ax * hl, xf);
            bool act = string.Equals(h.BendId, activeBendId, StringComparison.Ordinal);
            c.Children.Add(new LineShape
            {
                StartPoint = To2D(s0), EndPoint = To2D(s1),
                Stroke = act ? Pal.CreaseActiveOrange : Pal.CreaseDoneTeal,
                StrokeThickness = act ? 3.4 : 2.2,
            });
        }
        return c;
    }

    private static void PlaceText(Canvas c, double x, double y, string text, IBrush fg, double size)
    {
        var tb = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeight.Bold, Foreground = fg };
        Canvas.SetLeft(tb, Math.Max(4, x)); Canvas.SetTop(tb, Math.Max(2, y));
        c.Children.Add(tb);
    }
}
