using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;

namespace Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;

/// <summary>
/// Graphical multi-station Z-bed diagram (<c>0..L_bed</c>) with proportional <c>z_i</c> positions,
/// segmented <c>Left/Right Horn</c> pieces, load <c>kN/m</c>, <c>Common Shut-Height</c>, and
/// hollow <c>C-Feature</c> Gooseneck side cross-section for <see cref="Dm03ToolSetupModeView"/>.
/// </summary>
public static partial class Dm03ToolSetupVisualsHelper
{
    public const double BedCanvasWidthPx = 780.0;

    public static Border BuildAlignedRuler(DelemShellViewModel vm)
    {
        double maxBed = vm.PlannedStations.Count > 0 ? vm.ResolveActiveBedLengthMm() : 3000.0;
        var c = new Canvas { Width = BedCanvasWidthPx, Height = 24, HorizontalAlignment = HorizontalAlignment.Center };
        for (int k = 0; k <= 5; k++)
        {
            double mmTk = maxBed * k / 5.0;
            double x = mmTk / maxBed * BedCanvasWidthPx;
            string tk = k == 5 ? $"{vm.FormatLen(mmTk, "F0")} {vm.UnitLen}" : vm.FormatLen(mmTk, "F0");
            var tb = new TextBlock { Text = tk, FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite };
            double left = k == 0 ? 2 : (k == 5 ? BedCanvasWidthPx - 62 : Math.Max(2, x - 18));
            Canvas.SetLeft(tb, left); Canvas.SetTop(tb, 4); c.Children.Add(tb);
        }
        return new Border { Background = Pal.ToolRulerBg, Padding = new(14, 0), Child = c };
    }

    public static PlannedStationDto? ResolveSelectedPlannedStation(DelemShellViewModel vm)
    {
        if (vm.PlannedStations.Count == 0) return null;
        if (!vm.ToolSegmentsView && vm.Stations.Count > 0)
        {
            int stNum = vm.Stations[Math.Clamp(vm.SelectedToolRow, 0, vm.Stations.Count - 1)].Station;
            return vm.PlannedStations.FirstOrDefault(s => s.StationNumber == stNum) ?? vm.PlannedStations[0];
        }
        if (vm.ToolSegmentsView && vm.Segments.Count > 0)
        {
            string segNo = vm.Segments[Math.Clamp(vm.SelectedToolRow, 0, vm.Segments.Count - 1)].SegNo;
            if (segNo.StartsWith('S') && int.TryParse(segNo[1..].Split('-')[0], out int stNum))
                return vm.PlannedStations.FirstOrDefault(s => s.StationNumber == stNum) ?? vm.PlannedStations[0];
        }
        return vm.PlannedStations[0];
    }

    public static Border BuildMachineBedVisual(DelemShellViewModel vm, bool showSegments)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("22,*,24,24") };
        var topBeam = new Border { Background = Pal.ToolRulerBg };
        var botBed = new Border { Background = Pal.ToolBedBg };

        Control stationsArea = vm.PlannedStations.Count > 0
            ? BuildDataDrivenBedCanvas(vm, showSegments)
            : BuildFallbackDemoBedGrid(showSegments);

        var plan = vm.ActiveCamPlan;
        bool shutErr = plan is { CommonShutHeightValid: false };
        string summaryTxt;
        if (plan is not null && vm.PlannedStations.Count > 0)
            summaryTxt = $"Shut-H={plan.CommonShutHeightMm:F0}mm {(plan.CommonShutHeightValid ? "✓" : "ERR!")} · D_walk={plan.TotalOperatorWalkMm:F0}mm · Y1-Y2 {(plan.EccentricLoadBalanced ? "Balanced ✓" : "Eccentric ⚠")} · {vm.PlannedStations.Count} St";
        else if (vm.PlannedStations.Count > 0)
        {
            var vis = vm.PlannedStations.Where(s => vm.ActiveSetupFilter <= 0 || s.SetupNumber == vm.ActiveSetupFilter).ToArray();
            double refShut = vis.Length > 0 ? vis[0].ShutHeightMm : vm.PlannedStations[0].ShutHeightMm;
            shutErr = vis.GroupBy(s => s.SetupNumber).Any(grp => grp.Any(s => Math.Abs(s.ShutHeightMm - grp.First().ShutHeightMm) > 0.15));
            string ms = vm.ActiveMultiSetupPlan is { RequiresMultiSetup: true } mp ? $" · {mp.TotalSetups} Setups ({mp.BedLengthMm:F0}mm bed)" : $" · Bed {vm.ResolveActiveBedLengthMm():F0}mm";
            summaryTxt = $"Shut-H={refShut:F0}mm {(shutErr ? "ERR!" : "✓")} · {vm.PlannedStations.Count} St{ms}";
        }
        else
            summaryTxt = $"Common Shut-H=290mm ✓ · 3 Stations · Segment Stock: 10/15/20/40/50/100/200/415 + L/R Horn";
        var summaryBar = new Border
        {
            Name = "DelemV2_ToolLayoutSummaryBar",
            Background = shutErr ? Pal.CollisionRowBg : Pal.InfoBannerBg,
            Padding = new(8, 0),
            Child = new TextBlock
            {
                Text = summaryTxt, FontSize = 11.0, FontWeight = FontWeight.Bold,
                Foreground = shutErr ? Pal.TextCollisionDark : Pal.DelemDarkBlue,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            },
        };

        Grid.SetRow(topBeam, 0); Grid.SetRow(stationsArea, 1); Grid.SetRow(botBed, 2); Grid.SetRow(summaryBar, 3);
        g.Children.Add(topBeam); g.Children.Add(stationsArea); g.Children.Add(botBed); g.Children.Add(summaryBar);
        return new Border { Background = Pal.SettingBarBg, Padding = new(14, 0), Child = g };
    }

    public static Border BuildSideProfile(DelemShellViewModel vm, DelemViewportMetrics m)
    {
        bool flip = vm.IsSelectedStationFlipped;
        var activeSt = ResolveSelectedPlannedStation(vm);
        bool showDie = !vm.ToolSegmentsView && vm.Stations.Count > 0
            && string.Equals(vm.Stations[Math.Clamp(vm.SelectedToolRow, 0, vm.Stations.Count - 1)].Role, "Die", StringComparison.OrdinalIgnoreCase);
        var holder = vm.FindCatalogHolder(activeSt is not null ? activeSt.HolderId : vm.SelectedHolderId);
        var riser = vm.FindCatalogDieRiser(activeSt is not null ? activeSt.RiserId : vm.SelectedRiserId);
        var tool = showDie
            ? (vm.FindCatalogTool(activeSt?.DieId) ?? vm.CatalogDies.FirstOrDefault())
            : (vm.FindCatalogTool(activeSt?.PunchId) ?? vm.CatalogPunches.FirstOrDefault());
        Control canvas = tool is { ProfileContour2D.Count: >= 3 }
            ? DelemSystem.Dm09ToolContourHelper.BuildContourCanvas(tool, 148, 174, !showDie && flip, showDie ? null : holder, showDie ? riser : null)
            : new Canvas { Width = 132, Height = 174, Children = { new PolyShape { Points = [new(50, 8), new(82, 8), new(82, 92), new(68, 114), new(64, 114), new(50, 92)], Fill = Pal.Brush(0x64, 0x74, 0x8B), Stroke = Pal.TextPrimary, StrokeThickness = 1.5 } } };
        string title = tool?.ToolId ?? "Tool Profile";
        string cInfo = showDie
            ? $"V={tool?.DieOpeningVMm ?? 0:F0}mm · {(riser is not null ? $"{riser.RiserId} (+{riser.HeightMm:F0}mm)" : "NoRiser")}"
            : (activeSt is { CFeatures.Count: > 0 }
                ? $"C:{(flip ? -activeSt.CFeatures[0].CSide : activeSt.CFeatures[0].CSide):+0;-0} D:{activeSt.CFeatures[0].CDepthMm:F1} · {(holder?.HolderId ?? "NoHolder")}"
                : $"{holder?.HolderId ?? "NoHolder"}{(riser is not null ? $" · +{riser.HeightMm:F0}mm" : "")}");

        return new Border
        {
            BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 1, 1), Background = Pal.WorkspaceBg, Padding = new(5),
            Child = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 2,
                Children =
                {
                    new TextBlock { Text = title, FontSize = m.SmallFontSize - 1.0, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = cInfo, FontSize = 9.5, FontFamily = Pal.MonoFont, Foreground = Pal.DelemDarkBlue, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
                    canvas,
                },
            },
        };
    }
}
