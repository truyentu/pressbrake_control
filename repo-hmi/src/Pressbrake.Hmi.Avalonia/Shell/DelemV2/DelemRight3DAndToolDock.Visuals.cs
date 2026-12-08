using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;
using LineShape = Avalonia.Controls.Shapes.Line;
using RectShape = Avalonia.Controls.Shapes.Rectangle;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

public sealed partial class DelemRight3DAndToolDock
{
    public static Control BuildVector3DStage(DelemBendRow b, bool ghost, bool focus)
    {
        var canvas = new Canvas { Width = 520, Height = 320, ClipToBounds = true };
        double sc = focus ? 1.20 : 1.0, ox = focus ? -55 : 0, oy = focus ? -32 : 0;
        Point P(double x, double y) => new(x * sc + ox, y * sc + oy);

        canvas.Children.Add(new PolyShape
        {
            Points = [P(65, 320), P(500, 146), P(520, 162), P(520, 320)],
            Fill = Pal.Brush(0x28, 0x4A, 0x76),
        });
        canvas.Children.Add(new PolyShape
        {
            Points = [P(148, 276), P(468, 145), P(486, 155), P(170, 290)],
            Fill = Pal.Brush(0x52, 0x65, 0x7A), Stroke = Pal.Brush(0x1E, 0x29, 0x3B), StrokeThickness = 1.2,
        });
        canvas.Children.Add(new PolyShape
        {
            Points = [P(278, 242), P(355, 296), P(385, 282), P(308, 228)],
            Fill = Pal.Brush(0xEA, 0x58, 0x0C),
        });
        canvas.Children.Add(new PolyShape
        {
            Points = [P(342, 214), P(420, 270), P(450, 256), P(370, 200)],
            Fill = Pal.Brush(0xC2, 0x41, 0x0C),
        });
        canvas.Children.Add(new PolyShape
        {
            Points = [P(78, 242), P(206, 188), P(268, 232), P(142, 288)],
            Fill = Pal.Brush(0xCF, 0xA4, 0x6E), Stroke = Pal.Brush(0x6D, 0x4C, 0x29), StrokeThickness = 1.2,
        });
        canvas.Children.Add(new PolyShape
        {
            Points = [P(206, 188), P(308, 145), P(362, 184), P(268, 232)],
            Fill = Pal.Brush(0xDF, 0xB7, 0x83), Stroke = Pal.Brush(0x6D, 0x4C, 0x29), StrokeThickness = 1.2,
        });
        canvas.Children.Add(new PolyShape
        {
            Points = [P(78, 242), P(72, 194), P(196, 144), P(206, 188)],
            Fill = Pal.Brush(0x9C, 0x72, 0x43), Stroke = Pal.Brush(0x5C, 0x3D, 0x1E), StrokeThickness = 1.2,
        });
        canvas.Children.Add(new LineShape { StartPoint = P(78, 242), EndPoint = P(206, 188), Stroke = Pal.CreaseDoneTeal, StrokeThickness = 3.2 });
        canvas.Children.Add(new LineShape { StartPoint = P(206, 188), EndPoint = P(268, 232), Stroke = Pal.CreaseActiveOrange, StrokeThickness = 4.2 });
        canvas.Children.Add(new PolyShape
        {
            Points = [P(198, 8), P(314, 2), P(306, 138), P(258, 196), P(206, 188), P(196, 118)],
            Fill = Pal.Brush(0x64, 0x74, 0x8B), Stroke = Pal.Brush(0x33, 0x41, 0x55),
            StrokeThickness = 1.2, Opacity = ghost ? 0.44 : 0.94,
        });
        if (b.HasCollision)
            canvas.Children.Add(new PolyShape
            {
                Points = [P(214, 92), P(278, 70), P(286, 126), P(224, 146)],
                Fill = Pal.Brush(0xEF, 0x44, 0x44), Stroke = Pal.StatusCollisionRed, StrokeThickness = 2.2, Opacity = 0.62,
            });
        return new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = canvas,
        };
    }

    private static Border BuildToolBed2DBox(DelemShellViewModel vm, DelemBendRow b, bool compact)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("22,*,20") };
        var ruler = new Border { Background = Pal.ToolRulerBg, Padding = new(10, 0) };
        var rGrid = new UniformGrid { Rows = 1, Columns = 5 };
        double bedLen = vm.ResolveActiveBedLengthMm();
        for (int k = 1; k <= 5; k++)
        {
            double mmTk = bedLen * k / 5.0;
            string tk = k == 5 ? $"{vm.FormatLen(mmTk, "F0")} {vm.UnitLen}" : vm.FormatLen(mmTk, "F0");
            rGrid.Children.Add(new TextBlock
            {
                Text = tk, FontSize = 10.5, FontWeight = FontWeight.SemiBold, Foreground = Pal.TextWhite,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            });
        }
        ruler.Child = rGrid;

        bool isMultiSetup = vm.ActiveMultiSetupPlan is { RequiresMultiSetup: true }
            || vm.PlannedStations.Select(s => s.SetupNumber).Distinct().Count() > 1;
        int targetSetup = vm.ActiveSetupFilter > 0
            ? vm.ActiveSetupFilter
            : (vm.PlannedStations.FirstOrDefault(s => s.StationNumber == b.Station)?.SetupNumber
                ?? vm.PlannedStations.FirstOrDefault()?.SetupNumber ?? 1);
        var visStations = vm.PlannedStations.Where(s => s.SetupNumber == targetSetup).ToArray();
        if (visStations.Length == 0 && vm.PlannedStations.Count > 0) visStations = [.. vm.PlannedStations];
        int stCount = visStations.Length > 0 ? visStations.Length : 3;
        var stCols = string.Join(",", Enumerable.Repeat("*", Math.Clamp(stCount, 1, 6)));
        var bed = new Grid { ColumnDefinitions = new ColumnDefinitions(stCols), Background = Pal.SettingBarBg, Margin = new(14, 6) };
        for (int idx = 0; idx < Math.Clamp(stCount, 1, 6); idx++)
        {
            int st = visStations.Length > 0 ? visStations[idx].StationNumber : (idx + 1);
            bool act = b.Station == st;
            var fill = act ? Pal.Brush(0x68, 0xB6, 0x84) : Pal.Brush(0x9A, 0xA5, 0xB1);
            var col = new Grid
            {
                RowDefinitions = new RowDefinitions("*,Auto,*"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Width = compact ? 64 : 78,
            };
            var pRect = new RectShape { Height = compact ? 28 : 38, Fill = fill, Stroke = Pal.Brush(0x47, 0x55, 0x69), StrokeThickness = 1 };
            var partRect = new Border
            {
                Height = 12, Width = 44, CornerRadius = new(2),
                Background = act ? Pal.Brush(0xF5, 0x9E, 0x0B) : Brushes.Transparent, Margin = new(0, 3),
            };
            var dRect = new RectShape { Height = compact ? 28 : 40, Fill = fill, Stroke = Pal.Brush(0x47, 0x55, 0x69), StrokeThickness = 1 };
            Grid.SetRow(pRect, 0); Grid.SetRow(partRect, 1); Grid.SetRow(dRect, 2);
            col.Children.Add(pRect); col.Children.Add(partRect); col.Children.Add(dRect);
            Grid.SetColumn(col, idx);
            bed.Children.Add(col);
        }

        var ftr = new Border { Background = Pal.ToolBedBg, Padding = new(8, 0) };
        var fGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var fl = new TextBlock
        {
            Foreground = Pal.Brush(0xDB, 0xEA, 0xFE), FontSize = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Text = vm.PlannedStations.Count > 0
                ? (isMultiSetup
                    ? $"Setup {targetSetup} ({visStations.Length}/{vm.PlannedStations.Count} St) · Active: S{b.Station}"
                    : $"{vm.PlannedStations.Count} Planned Station{(vm.PlannedStations.Count > 1 ? "s" : "")} · Active: S{b.Station}")
                : $"3 Segmented Stations · Active: S{b.Station}",
        };
        var fr = new TextBlock
        {
            Foreground = Pal.Brush(0xDB, 0xEA, 0xFE), FontSize = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Text = $"X1={vm.FormatLen(b.X1Mm)} · Z1={vm.FormatLen(b.Z1Mm, "F0")} · Z2={vm.FormatLen(b.Z2Mm, "F0")} {vm.UnitLen}",
        };
        Grid.SetColumn(fl, 0); Grid.SetColumn(fr, 1); fGrid.Children.Add(fl); fGrid.Children.Add(fr);
        ftr.Child = fGrid;

        Grid.SetRow(ruler, 0); Grid.SetRow(bed, 1); Grid.SetRow(ftr, 2);
        g.Children.Add(ruler); g.Children.Add(bed); g.Children.Add(ftr);
        return new Border
        {
            Background = Pal.SettingBarBg, BorderBrush = Pal.TextWhite,
            BorderThickness = new(compact ? 1 : 0, compact ? 0 : 2, 0, 0), Child = g,
        };
    }

    private static Button MakeChip(
        string name, string icon, string label, bool active, DelemViewportMetrics m, Action click)
    {
        var btn = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            MinHeight = Math.Max(34, m.MinTouchPx - 12), Padding = new(8, 3),
            Background = active ? Pal.ChipIdleBg.Active : Pal.ChipIdleBg.Idle,
            BorderBrush = Pal.Brush(0x94, 0xA3, 0xB8), BorderThickness = new(1), CornerRadius = new(3),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    DelemV2Icons.Create(icon, 13, Pal.TextWhite),
                    new TextBlock { Text = label, FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite },
                },
            },
        };
        btn.Click += (_, _) => click();
        return btn;
    }
}
