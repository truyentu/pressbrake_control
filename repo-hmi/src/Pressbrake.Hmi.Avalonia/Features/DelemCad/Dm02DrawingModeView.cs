using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;
using LineShape = Avalonia.Controls.Shapes.Line;
using PolylineShape = Avalonia.Controls.Shapes.Polyline;
using RectShape = Avalonia.Controls.Shapes.Rectangle;
using EllipseShape = Avalonia.Controls.Shapes.Ellipse;

namespace Pressbrake.Hmi.Avalonia.Features.DelemCad;

/// <summary>
/// <c>DM02-DRAWING</c> (<c>B01</c>): Interactive 2D Profile ↔ 3D Sheet-Metal Cage ↔ 3D Unfolded Blank
/// switcher (<c>DR-F01</c>), inline Length/Angle keypad editing, Foil side indicator, and +90° Flange addition (<c>DR-F02</c>).
/// </summary>
public sealed class Dm02DrawingModeView : UserControl
{
    private readonly DelemShellViewModel _vm;

    public Dm02DrawingModeView(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_Dm02DrawingView";
        Refresh();
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"{m.IconRailWidth},*,{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };

        var rail = BuildLeftRail(m);
        var stage = BuildCadStage(m, loc);
        var softkeys = BuildSoftkeys(m, loc);

        Grid.SetColumn(rail, 0);
        Grid.SetColumn(stage, 1);
        Grid.SetColumn(softkeys, 2);
        root.Children.Add(rail);
        root.Children.Add(stage);
        root.Children.Add(softkeys);
        Content = root;
    }

    private Border BuildLeftRail(DelemViewportMetrics m)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,Auto,*,Auto") };
        Control[] items =
        [
            DelemV2Widgets.MakeRailToolBtn("DelemV2_DrawFitBtn", "zoom_fit", "Fit", false, m, () => { }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_Draw2DBtn", "view_2d", "2D", _vm.DrawingViewMode == "2d", m, () => { _vm.DrawingViewMode = "2d"; _vm.RaiseChanged(); }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_Draw3DBtn", "view_3d", "3D", _vm.DrawingViewMode == "3d", m, () => { _vm.DrawingViewMode = "3d"; _vm.RaiseChanged(); }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_DrawFlatBtn", "view_unfold", "Flat", _vm.DrawingViewMode == "unfolded", m, () => { _vm.DrawingViewMode = "unfolded";
                _vm.RaiseChanged(); }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_DrawSelBtn", "select_cursor", "Sel", true, m, () => { }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_DrawAddSurfBtn", "add_surface", "+Surf", _vm.ExtraFlangeAdded, m, () => { _vm.ExtraFlangeAdded = !_vm.ExtraFlangeAdded;
                _vm.RaiseChanged(); }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_DrawProjBtn", "measure_proj", "Proj", false, m, () => { }),
            new Border(),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_DrawOrbitBtn", "orbit_3d", "Orbit", false, m, () => { }),
        ];
        for (int i = 0; i < items.Length; i++) { items[i].Margin = new(0, 2); Grid.SetRow(items[i], i); g.Children.Add(items[i]); }
        return new Border { Background = Pal.IconRailBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 1, 0), Padding = new(3, 4), Child = g };
    }

    private Grid BuildCadStage(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("*,46"), Background = Pal.WorkspaceBg };
        var canvasHost = new Border { ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = RenderDrawingCanvas() };

        var stripGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var leftProps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        leftProps.Children.Add(new TextBlock { Name = "DelemV2_DrawActiveSegText", Text = $"{loc["draw.activeSeg"]}: {_vm.ActiveDrawingElementLabel}", FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
            Foreground = Pal.TextPrimary, VerticalAlignment = VerticalAlignment.Center });
        string lenLbl = $"{loc["auto.bendLen"]}: {_vm.FormatLen(_vm.DrawingFlangeLenMm, "F2")} {_vm.UnitLen}";
        leftProps.Children.Add(Dm01ProductsModeView.MakePill("DelemV2_DrawInlineLenBtn", lenLbl, false, m,
            () => _vm.OpenLengthKeypad("drawLen", loc["auto.bendLen"], _vm.DrawingFlangeLenMm, v => _vm.DrawingFlangeLenMm = Math.Clamp(Math.Round(v, 2), 10, 3000))));
        leftProps.Children.Add(Dm01ProductsModeView.MakePill("DelemV2_DrawInlineAngBtn", $"{loc["auto.angle"]}: {_vm.DrawingBendAngleDeg:F1}°", false, m,
            () => _vm.OpenKeypad("drawAng", loc["auto.angle"], _vm.DrawingBendAngleDeg, v => _vm.DrawingBendAngleDeg = Math.Clamp(v, 25, 179))));
        leftProps.Children.Add(new TextBlock
        {
            Text = $"R_in: {_vm.FormatLen(_vm.ActiveDrawingInnerRadiusMm, "F2")} {_vm.UnitLen}",
            FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue,
            VerticalAlignment = VerticalAlignment.Center,
        });

        var rightProps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        rightProps.Children.Add(Dm01ProductsModeView.MakePill("DelemV2_DrawAddFlangeBtn", loc["draw.addFlange"], _vm.ExtraFlangeAdded, m,
            () => { _vm.ExtraFlangeAdded = !_vm.ExtraFlangeAdded; _vm.RaiseChanged(); }));
        rightProps.Children.Add(new TextBlock { Text = $"Foil: {(_vm.FoilEnabled ? "Top Side" : "Off")}", FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
            Foreground = Pal.TextPrimary, VerticalAlignment = VerticalAlignment.Center });

        Grid.SetColumn(leftProps, 0); Grid.SetColumn(rightProps, 1);
        stripGrid.Children.Add(leftProps); stripGrid.Children.Add(rightProps);
        var bottomBar = new Border { Background = Pal.ModalSurfaceBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 1, 0, 0), Padding = new(12, 0),
            Child = stripGrid };

        Grid.SetRow(canvasHost, 0); Grid.SetRow(bottomBar, 1);
        g.Children.Add(canvasHost); g.Children.Add(bottomBar);
        return g;
    }

    private Canvas RenderDrawingCanvas()
    {
        var c = new Canvas { Width = 860, Height = 480 };
        if (_vm.DrawingViewMode == "2d")
        {
            c.Children.Add(new PolylineShape { Points = [new(150, 130), new(150, 350), new(590, 350), new(690, 250)], Stroke = Pal.DelemBlue, StrokeThickness = 5 });
            if (_vm.ExtraFlangeAdded) c.Children.Add(new LineShape { StartPoint = new(690, 250), EndPoint = new(690, 150), Stroke = Pal.UpgradeTeal, StrokeThickness = 5 });
            if (_vm.FoilEnabled) c.Children.Add(new PolylineShape { Points = [new(156, 130), new(156, 344), new(586, 344), new(684, 246)], Stroke = Pal.StatusWarnAmber,
                StrokeThickness = 2, StrokeDashArray = [5, 4] });
            PlaceLabel(c, 340, 362, $"{_vm.FormatLen(248.59, "F2")} {_vm.UnitLen} ({_vm.DrawingBendAngleDeg:F1}°)", Pal.StatusCollisionRed);
            PlaceLabel(c, 84, 235, $"{_vm.FormatLen(83.50, "F2")} {_vm.UnitLen}", Pal.DelemDarkBlue);
            return c;
        }
        if (_vm.DrawingViewMode == "unfolded")
        {
            if (_vm.FoilSim.ActiveFlatPattern is { OuterContour2D.Count: >= 3 } realFlat)
                return Dm02FlatAnd3DCanvasRenderer.RenderRealFlatPattern2D(realFlat, _vm, 860, 480);

            double flatH = _vm.ExtraFlangeAdded ? 380 : 340;
            var blank = new RectShape { Width = 440, Height = flatH, Fill = Pal.Brush(0x4F, 0x86, 0xDF), Stroke = Pal.DelemDarkBlue, StrokeThickness = 2 };
            Canvas.SetLeft(blank, 210); Canvas.SetTop(blank, 60); c.Children.Add(blank);
            var hole = new RectShape { Width = 90, Height = 60, Fill = Pal.WorkspaceBg, Stroke = Pal.DelemDarkBlue, StrokeThickness = 1.5 };
            Canvas.SetLeft(hole, 385); Canvas.SetTop(hole, 195); c.Children.Add(hole);
            c.Children.Add(new LineShape { StartPoint = new(210, 130), EndPoint = new(650, 130), Stroke = Pal.StatusCollisionRed, StrokeThickness = 3 });
            c.Children.Add(new LineShape { StartPoint = new(210, 310), EndPoint = new(650, 310), Stroke = Pal.TextWhite, StrokeThickness = 2, StrokeDashArray = [6, 4] });
            double flatW = 542.36 + (_vm.ExtraFlangeAdded ? 40.0 : 0.0);
            PlaceLabel(c, 290, 32, $"Total Flat Blank: {_vm.FormatLen(_vm.DrawingFlangeLenMm, "F2")} × {_vm.FormatLen(flatW, "F2")} {_vm.UnitLen}", Pal.TextPrimary);
            return c;
        }

        if (_vm.FoilSim.HasImportedRealStep && _vm.FoilSim.ActiveFoilTree is { Flanges.Count: > 0 } realFoil)
        {
            var fullAngles = realFoil.Hinges.ToDictionary(h => h.BendId, h => h.TargetDeflectionThetaDeg, StringComparer.Ordinal);
            return Dm02FlatAnd3DCanvasRenderer.RenderFoil3DPreview(
                realFoil, fullAngles, _vm.FoilSim.ActiveBendId,
                _vm.FoilSim.ActiveDiagnostic is { HasCollision: true } cd ? cd.CollidingFlangeId : null,
                -36.0, 26.0, 860, 480);
        }

        c.Children.Add(new PolyShape { Points = [new(180, 335), new(445, 235), new(665, 335), new(405, 435)], Fill = Pal.Brush(0xBC, 0x92, 0x5E), Stroke = Pal.Brush(0x6B,
            0x4C, 0x28), StrokeThickness = 1.6 });
        c.Children.Add(new PolyShape { Points = [new(445, 235), new(445, 85), new(630, 150), new(630, 310)], Fill = Pal.Brush(0x9F, 0x77, 0x46), Stroke = Pal.Brush(0x6B,
            0x4C, 0x28), StrokeThickness = 1.6 });
        var cutout = new RectShape { Width = 86, Height = 112, Fill = Pal.WorkspaceBg, Stroke = Pal.Brush(0x6B, 0x4C, 0x28), StrokeThickness = 1.5 };
        Canvas.SetLeft(cutout, 492); Canvas.SetTop(cutout, 148); c.Children.Add(cutout);
        c.Children.Add(new PolyShape { Points = [new(410, 98), new(595, 55), new(595, 118), new(410, 158)], Fill = Pal.Brush(0x8B, 0x65, 0x39), Stroke = Pal.Brush(0x57, 0x3C,
            0x1E), StrokeThickness = 1.5 });
        c.Children.Add(new PolyShape { Points = [new(180, 335), new(168, 245), new(420, 155), new(445, 235)], Fill = Pal.Brush(0x2B, 0x68, 0xEB), Stroke = Pal.DelemDarkBlue,
            StrokeThickness = 2 });
        c.Children.Add(new LineShape { StartPoint = new(180, 335), EndPoint = new(445, 235), Stroke = Pal.StatusCollisionRed, StrokeThickness = 4.2 });
        if (_vm.ExtraFlangeAdded)
            c.Children.Add(new PolyShape { Points = [new(168, 245), new(204, 205), new(448, 120), new(420, 155)], Fill = Pal.UpgradeTeal, Stroke = Pal.TextOkDark,
                StrokeThickness = 1.6 });
        PlaceLabel(c, 128, 295, _vm.FormatLen(40.0, "F2"), Pal.Brush(0x7C, 0x58, 0x32));
        PlaceLabel(c, 250, 405, _vm.FormatLen(_vm.DrawingFlangeLenMm, "F2"), Pal.Brush(0x7C, 0x58, 0x32));
        PlaceLabel(c, 645, 310, _vm.FormatLen(124.0, "F2"), Pal.Brush(0x7C, 0x58, 0x32));
        PlaceCallout(c, 300, 305, "j"); PlaceCallout(c, 535, 195, "e"); PlaceCallout(c, 465, 345, "f");
        return c;
    }

    private Border BuildSoftkeys(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,*,Auto") };
        Control[] btns =
        [
            DelemV2Widgets.MakeSoftkey("DelemV2_DrawDelSurfBtn", loc["draw.delSurf"], m, () => { _vm.ExtraFlangeAdded = false; _vm.RaiseChanged(); }, SoftkeyTone.Secondary),
            DelemV2Widgets.MakeSoftkey("DelemV2_DrawChgLenBtn", loc["draw.chgLen"], m, () => _vm.OpenLengthKeypad("drawLen", loc["auto.bendLen"], _vm.DrawingFlangeLenMm,
                v => _vm.DrawingFlangeLenMm = Math.Clamp(Math.Round(v, 2), 10, 3000))),
            DelemV2Widgets.MakeSoftkey("DelemV2_DrawMarkerBtn", loc["draw.marker"], m, () => { }),
            DelemV2Widgets.MakeSoftkey("DelemV2_DrawFoilBtn", loc["draw.foil"], m, () => { _vm.FoilEnabled = !_vm.FoilEnabled; _vm.RaiseChanged(); },
                _vm.FoilEnabled ? SoftkeyTone.Upgrade : SoftkeyTone.Secondary),
            DelemV2Widgets.MakeSoftkey("DelemV2_DrawPropsBtn", loc["draw.props"], m, () => { }, SoftkeyTone.Secondary),
            new Border(),
            DelemV2Widgets.MakeSoftkey("DelemV2_DrawProdPropsBtn", loc["draw.prodProps"], m, () => _vm.RequestNavigateMode("DM03-TOOL-SETUP")),
        ];
        for (int i = 0; i < btns.Length; i++) { btns[i].Margin = new(0, 0, 0, 5); Grid.SetRow(btns[i], i); g.Children.Add(btns[i]); }
        return new Border { Background = Pal.SoftkeyColBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(8), Child = g };
    }

    private static void PlaceLabel(Canvas c, double x, double y, string txt, IBrush fg)
    {
        var tb = new TextBlock { Text = txt, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = fg };
        Canvas.SetLeft(tb, x); Canvas.SetTop(tb, y); c.Children.Add(tb);
    }

    private static void PlaceCallout(Canvas c, double x, double y, string ch)
    {
        var b = new Border
        {
            Width = 24, Height = 24, CornerRadius = new(12), Background = Pal.WorkspaceBg, BorderBrush = Pal.CreaseActiveOrange, BorderThickness = new(2),
            Child = new TextBlock { Text = ch, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center },
        };
        Canvas.SetLeft(b, x - 12); Canvas.SetTop(b, y - 12); c.Children.Add(b);
    }
}
