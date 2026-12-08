using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;
using LineShape = Avalonia.Controls.Shapes.Line;

namespace Pressbrake.Hmi.Avalonia.Features.DelemCad;

/// <summary>
/// Software-snapshot 2D projection of live <see cref="FoilHingeKinematicsClient.FoilRenderFrame"/>
/// with machine V-die / Ghost Punch context, crisp black CAD outline edges, and red collision highlights.
/// </summary>
public static partial class Dm02FlatAnd3DCanvasRenderer
{
    public static Canvas RenderFoilFrame2DProjection(
        FoilHingeKinematicsClient.FoilRenderFrame frame, bool ghostTool, bool focus, double width = 880, double height = 470)
    {
        var c = new Canvas { Name = "DelemV2_FoilStageSnapshotCanvas", Width = width, Height = height, ClipToBounds = true };
        var rot = Matrix4x4.CreateRotationY(-0.58f) * Matrix4x4.CreateRotationX(0.28f);
        var center = new Vector3(0f, (float)(frame.DieApexYMm + 24.0), (float)frame.StationCenterZMm);
        var ext = frame.BoundsMax - frame.BoundsMin;
        double span = Math.Max(160.0, Math.Max(ext.X, Math.Max(ext.Y, ext.Z)));
        double sc = Math.Min(width, height) * (focus ? 0.92 : 0.68) / span;
        Point Proj(Vector3 world)
        {
            var v = Vector3.Transform(world - center, rot);
            return new(width * 0.5 + v.X * sc, height * 0.56 - v.Y * sc);
        }

        float zc = (float)frame.StationCenterZMm, hz = (float)Math.Max(90.0, ext.Z * 0.55);
        DrawIsoQuad(c, Proj, new(-34, -4, zc - hz), new(34, -4, zc - hz), new(34, -4, zc + hz), new(-34, -4, zc + hz),
            Pal.Brush(0x47, 0x55, 0x69), Pal.TextPrimary, 1.0);

        var cadBlack = Pal.Brush(0x0F, 0x17, 0x2A);
        foreach (var fl in frame.Flanges)
        {
            var brush = fl.IsColliding ? Pal.Brush(0xEF, 0x44, 0x44) : Pal.Brush(0xCF, 0xA4, 0x6E);
            for (int i = 0; i + 2 < fl.Indices.Length; i += 3)
            {
                int a = (int)fl.Indices[i] * 6, b = (int)fl.Indices[i + 1] * 6, d = (int)fl.Indices[i + 2] * 6;
                if (a + 2 >= fl.InterleavedPosNorm.Length || b + 2 >= fl.InterleavedPosNorm.Length || d + 2 >= fl.InterleavedPosNorm.Length) continue;
                var pa = new Vector3(fl.InterleavedPosNorm[a], fl.InterleavedPosNorm[a + 1], fl.InterleavedPosNorm[a + 2]);
                var pb = new Vector3(fl.InterleavedPosNorm[b], fl.InterleavedPosNorm[b + 1], fl.InterleavedPosNorm[b + 2]);
                var pd = new Vector3(fl.InterleavedPosNorm[d], fl.InterleavedPosNorm[d + 1], fl.InterleavedPosNorm[d + 2]);
                c.Children.Add(new PolyShape { Points = [Proj(pa), Proj(pb), Proj(pd)], Fill = brush });
            }
            for (int i = 0; i + 5 < fl.CadEdgeLinesPos.Length; i += 6)
            {
                var p0 = new Vector3(fl.CadEdgeLinesPos[i], fl.CadEdgeLinesPos[i + 1], fl.CadEdgeLinesPos[i + 2]);
                var p1 = new Vector3(fl.CadEdgeLinesPos[i + 3], fl.CadEdgeLinesPos[i + 4], fl.CadEdgeLinesPos[i + 5]);
                c.Children.Add(new LineShape
                {
                    StartPoint = Proj(p0), EndPoint = Proj(p1),
                    Stroke = fl.IsColliding ? Pal.StatusCollisionRed : cadBlack, StrokeThickness = 1.4,
                });
            }
        }
        foreach (var cr in frame.Creases)
            c.Children.Add(new LineShape
            {
                StartPoint = Proj(cr.P0), EndPoint = Proj(cr.P1),
                Stroke = cr.IsActive ? (frame.HasCollision ? Pal.StatusCollisionRed : Pal.CreaseActiveOrange) : Pal.CreaseDoneTeal,
                StrokeThickness = cr.IsActive ? 3.8 : 2.2,
            });

        float pTip = (float)frame.PunchTipYMm, pTop = pTip + (float)frame.PunchHeightMm;
        var pFill = frame.HasCollision && frame.CollidingGroup is "PUNCH" or "EXTRACTION" ? Pal.StatusCollisionRed : Pal.Brush(0x64, 0x74, 0x8B);
        var pStroke = Pal.Brush(0x33, 0x41, 0x55);
        double pOp = ghostTool ? 0.34 : 0.86;
        // Draw vertical extruded punch side face (front X=-12, Z in [zc-hz..zc+hz], Y in [pTip..pTop]) & V-nose cap
        DrawIsoQuad(c, Proj, new(-12, pTop, zc - hz), new(-12, pTop, zc + hz), new(-12, pTip + 14, zc + hz), new(-12, pTip + 14, zc - hz), pFill, pStroke, pOp);
        DrawIsoQuad(c, Proj, new(-12, pTip + 14, zc - hz), new(-12, pTip + 14, zc + hz), new(0, pTip, zc + hz), new(0, pTip, zc - hz), pFill, pStroke, pOp);
        DrawIsoQuad(c, Proj, new(-12, pTop, zc + hz), new(12, pTop, zc + hz), new(12, pTip + 14, zc + hz), new(-12, pTip + 14, zc + hz), pFill, pStroke, pOp);
        return c;
    }

    private static void DrawIsoQuad(
        Canvas c, Func<Vector3, Point> proj, Vector3 a, Vector3 b, Vector3 d, Vector3 e, IBrush fill, IBrush stroke, double opacity) =>
        c.Children.Add(new PolyShape { Points = [proj(a), proj(b), proj(d), proj(e)], Fill = fill, Stroke = stroke, StrokeThickness = 1.2, Opacity = opacity });
}
