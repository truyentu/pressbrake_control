using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;

public static partial class Dm03ToolSetupVisualsHelper
{
    private static Control BuildDataDrivenBedCanvas(DelemShellViewModel vm, bool showSegments)
    {
        double bedW = Math.Max(400.0, vm.ResolveActiveBedLengthMm());
        var selSt = ResolveSelectedPlannedStation(vm);
        var visible = vm.PlannedStations
            .Where(s => vm.ActiveSetupFilter <= 0 || s.SetupNumber == vm.ActiveSetupFilter)
            .ToArray();
        var setupGroups = visible.GroupBy(s => s.SetupNumber).OrderBy(g => g.Key).ToArray();

        if (setupGroups.Length <= 1)
            return BuildSingleSetupCanvas(setupGroups.Length == 1 ? [.. setupGroups[0].OrderBy(s => s.ZStartMm)] : [], bedW, selSt, showSegments);

        // Multi-Setup "All" view: render each Setup in its own non-overlapping horizontal lane aligned with 0..L_bed ruler
        var stack = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var grp in setupGroups)
            stack.Children.Add(BuildCompactSetupLane(grp.Key, [.. grp.OrderBy(s => s.ZStartMm)], bedW, selSt, showSegments));

        return new ScrollViewer
        {
            Name = "DelemV2_ToolMultiSetupLanesScroll",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = stack,
        };
    }

    private static Canvas BuildSingleSetupCanvas(
        PlannedStationDto[] sorted, double bedW, PlannedStationDto? selSt, bool showSegments)
    {
        const double canvasW = BedCanvasWidthPx;
        const double canvasH = 128.0;
        var c = new Canvas { Name = "DelemV2_ToolMultiStationBedCanvas", Width = canvasW, Height = canvasH, HorizontalAlignment = HorizontalAlignment.Center };
        double[] trackEndX = [-1000.0, -1000.0];

        foreach (var st in sorted)
        {
            double sx = Math.Clamp(st.ZStartMm / bedW * canvasW, 2, canvasW - 24);
            double sw = Math.Max(26, Math.Min(canvasW - sx - 2, st.LengthMm / bedW * canvasW));
            bool isGoose = st.CFeatures.Count > 0;
            bool isSel = selSt?.StationNumber == st.StationNumber;
            var punchFill = isGoose ? Pal.Brush(0x38, 0xBD, 0xF8) : Pal.Brush(0x4A, 0xDE, 0x80);
            var stroke = isSel ? Pal.DelemDarkBlue : Pal.Brush(0x1E, 0x3A, 0x5F);

            DrawPunchOnCanvas(c, st, sx, sw, topY: 2, punchH: 40, hornH: 42, showSegments, isGoose, isSel, punchFill, stroke);

            string lblTxt = $"S{st.StationNumber} z={st.ZCenterMm:F0} · {st.LengthMm:F0}mm · {st.RequiredLoadKnPerM:F0}kN/m";
            double estW = lblTxt.Length * 5.6 + 10.0;
            double lblX = Math.Clamp(sx + 0.5 * sw - 0.5 * estW, 2, canvasW - estW - 2);
            int track = lblX >= trackEndX[0] + 6.0 ? 0 : (lblX >= trackEndX[1] + 6.0 ? 1 : (trackEndX[0] <= trackEndX[1] ? 0 : 1));
            if (lblX < trackEndX[track] + 6.0) lblX = Math.Min(canvasW - estW - 2, trackEndX[track] + 6.0);
            trackEndX[track] = lblX + estW;
            var midLbl = new TextBlock
            {
                Name = $"DelemV2_ToolStationLbl_{st.StationNumber}", Text = lblTxt,
                FontSize = 9.0, FontWeight = FontWeight.Bold, Foreground = isSel ? Pal.DelemDarkBlue : Pal.TextPrimary,
            };
            Canvas.SetLeft(midLbl, lblX); Canvas.SetTop(midLbl, track == 0 ? 45 : 59); c.Children.Add(midLbl);

            DrawDieOnCanvas(c, st, sx, sw, topY: 76, dieH: 32, fontSize: 9.0, stroke);
        }
        return c;
    }

    private static Border BuildCompactSetupLane(
        int setupNum, PlannedStationDto[] sorted, double bedW, PlannedStationDto? selSt, bool showSegments)
    {
        const double canvasW = BedCanvasWidthPx;
        const double laneH = 64.0;
        var c = new Canvas { Width = canvasW, Height = laneH };
        string stList = string.Join(", ", sorted.Select(s => $"S{s.StationNumber}"));
        var hdr = new TextBlock
        {
            Text = $"Setup {setupNum} ({stList})", FontSize = 9.0, FontWeight = FontWeight.Bold,
            Foreground = setupNum == 1 ? Pal.DelemDarkBlue : Pal.Brush(0x0F, 0x76, 0x6E),
        };
        Canvas.SetLeft(hdr, 4); Canvas.SetTop(hdr, 1); c.Children.Add(hdr);

        double prevLblEnd = -1000.0;
        foreach (var st in sorted)
        {
            double sx = Math.Clamp(st.ZStartMm / bedW * canvasW, 2, canvasW - 24);
            double sw = Math.Max(26, Math.Min(canvasW - sx - 2, st.LengthMm / bedW * canvasW));
            bool isGoose = st.CFeatures.Count > 0;
            bool isSel = selSt?.StationNumber == st.StationNumber;
            var punchFill = setupNum == 1
                ? (isGoose ? Pal.Brush(0x38, 0xBD, 0xF8) : Pal.Brush(0x4A, 0xDE, 0x80))
                : Pal.Brush(0x5E, 0xEA, 0xD4);
            var stroke = isSel ? Pal.DelemDarkBlue : Pal.Brush(0x1E, 0x3A, 0x5F);

            DrawPunchOnCanvas(c, st, sx, sw, topY: 15, punchH: 18, hornH: 19, showSegments, isGoose, isSel, punchFill, stroke, compact: true);

            string lblTxt = sorted.Length > 5 || sw < 68
                ? $"S{st.StationNumber}"
                : (sw < 112 ? $"S{st.StationNumber} {st.LengthMm:F0}mm" : $"S{st.StationNumber} z={st.ZCenterMm:F0} · {st.LengthMm:F0}mm");
            double estW = lblTxt.Length * 5.2 + 8.0;
            double maxLblX = Math.Max(2.0, canvasW - estW - 2.0);
            double minLblX = Math.Min(maxLblX, Math.Max(2.0, prevLblEnd + 4.0));
            double lblX = Math.Clamp(sx + 0.5 * sw - 0.5 * estW, minLblX, maxLblX);
            prevLblEnd = lblX + estW;
            var midLbl = new TextBlock
            {
                Name = $"DelemV2_ToolStationLbl_{st.StationNumber}", Text = lblTxt,
                FontSize = 8.5, FontWeight = FontWeight.Bold, Foreground = isSel ? Pal.DelemDarkBlue : Pal.TextPrimary,
            };
            Canvas.SetLeft(midLbl, lblX); Canvas.SetTop(midLbl, 34); c.Children.Add(midLbl);

            DrawDieOnCanvas(c, st, sx, sw, topY: 46, dieH: 15, fontSize: 8.2, stroke);
        }

        return new Border
        {
            Name = $"DelemV2_ToolSetupLane_{setupNum}",
            Width = canvasW, Height = laneH,
            Background = setupNum == 1 ? Pal.Brush(0xF8, 0xFA, 0xFC) : Pal.Brush(0xEF, 0xF6, 0xFF),
            BorderBrush = setupNum == 1 ? Pal.BorderSubtle : Pal.Brush(0x93, 0xC5, 0xFD),
            BorderThickness = new(1), CornerRadius = new(2), Child = c,
        };
    }

    private static void DrawPunchOnCanvas(
        Canvas c, PlannedStationDto st, double sx, double sw, double topY, double punchH, double hornH,
        bool showSegments, bool isGoose, bool isSel, IBrush punchFill, IBrush stroke, bool compact = false)
    {
        if (showSegments && st.Segments.Count > 0)
        {
            double curX = sx;
            foreach (var seg in st.Segments)
            {
                double segW = Math.Max(11.0, sw * (seg.LengthMm / Math.Max(1.0, st.LengthMm)));
                bool isHorn = seg.Kind is "LEFT_HORN" or "RIGHT_HORN";
                var segB = new Border
                {
                    Width = Math.Max(9, segW - 1), Height = isHorn ? hornH : (compact ? punchH : 36),
                    Background = isHorn ? Pal.Brush(0x0D, 0x94, 0x88) : punchFill,
                    BorderBrush = stroke, BorderThickness = new(isSel ? 1.5 : 1),
                    Child = new TextBlock
                    {
                        Text = segW < 22 ? $"{seg.LengthMm:F0}" : (isHorn ? $"{seg.LengthMm:F0}H" : $"{seg.LengthMm:F0}"),
                        FontSize = compact ? 7.8 : (segW < 22 ? 8.0 : 9.2), FontWeight = FontWeight.Bold,
                        Foreground = isHorn ? Pal.TextWhite : Pal.TextPrimary,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    },
                };
                Canvas.SetLeft(segB, curX); Canvas.SetTop(segB, topY); c.Children.Add(segB);
                curX += segW;
            }
            return;
        }
        string pTxt = sw < 56 ? $"S{st.StationNumber}" : (sw < 115 ? $"S{st.StationNumber} {st.LengthMm:F0}" : $"S{st.StationNumber} {(isGoose ? "C-Goose" : "Std")} {st.LengthMm:F0}mm");
        var pBox = new Border
        {
            Width = sw, Height = punchH, Background = punchFill, BorderBrush = stroke, BorderThickness = new(isSel ? 2.0 : 1.3),
            Child = new TextBlock
            {
                Text = pTxt, FontSize = compact ? 8.5 : 9.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            },
        };
        Canvas.SetLeft(pBox, sx); Canvas.SetTop(pBox, topY); c.Children.Add(pBox);
    }

    private static void DrawDieOnCanvas(
        Canvas c, PlannedStationDto st, double sx, double sw, double topY, double dieH, double fontSize, IBrush stroke)
    {
        var dBox = new Border
        {
            Width = sw, Height = dieH, Background = Pal.Brush(0x64, 0x74, 0x8B), BorderBrush = stroke, BorderThickness = new(1.3),
            Child = new TextBlock
            {
                Text = sw < 56 ? $"D{st.StationNumber}" : st.DieId, FontSize = fontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            },
        };
        Canvas.SetLeft(dBox, sx); Canvas.SetTop(dBox, topY); c.Children.Add(dBox);
    }

    private static Control BuildFallbackDemoBedGrid(bool showSegments)
    {
        var stationsGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,1.15*,*") };
        for (int s = 1; s <= 3; s++)
        {
            bool isS2 = s == 2;
            var fill = isS2 ? Pal.Brush(0x4A, 0xDE, 0x80) : Pal.Brush(0x94, 0xA3, 0xB8);
            var stroke = isS2 ? Pal.StatusValidGreen : Pal.Brush(0x33, 0x41, 0x55);
            Control topPunch;
            if (isS2 && showSegments)
            {
                var segRow = new Grid { ColumnDefinitions = new ColumnDefinitions("1*,2*,1.5*,0.5*,1*"), Height = 48, VerticalAlignment = VerticalAlignment.Top };
                string[] lbls = ["100H", "200", "150", "50", "100H"];
                for (int k = 0; k < 5; k++)
                {
                    bool horn = k is 0 or 4;
                    var segB = new Border
                    {
                        Background = horn ? Pal.Brush(0x0D, 0x94, 0x88) : (k % 2 == 0 ? Pal.Brush(0x22, 0xC5, 0x5E) : fill),
                        BorderBrush = stroke, BorderThickness = new(1), Margin = new(0.5, 0),
                        Child = new TextBlock
                        {
                            Text = lbls[k], FontSize = 9.5, FontWeight = FontWeight.Bold,
                            Foreground = horn ? Pal.TextWhite : Pal.TextPrimary,
                            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                        },
                    };
                    Grid.SetColumn(segB, k); segRow.Children.Add(segB);
                }
                topPunch = segRow;
            }
            else
            {
                topPunch = new Border { Height = 48, VerticalAlignment = VerticalAlignment.Top, Background = fill, BorderBrush = stroke, BorderThickness = new(isS2 ? 2 : 1) };
            }

            var botDie = new Border { Height = 40, VerticalAlignment = VerticalAlignment.Bottom, Background = fill, BorderBrush = stroke, BorderThickness = new(isS2 ? 2 : 1) };
            var cell = new Grid { Margin = new(24, 0), Children = { topPunch, botDie } };
            Grid.SetColumn(cell, s - 1);
            stationsGrid.Children.Add(cell);
        }
        return stationsGrid;
    }
}
