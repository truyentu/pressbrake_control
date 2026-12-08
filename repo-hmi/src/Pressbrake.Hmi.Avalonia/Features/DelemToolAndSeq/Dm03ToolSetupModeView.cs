using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;

/// <summary>
/// <c>DM03-TOOL-SETUP</c> (<c>B01 + CAM-U5 + TOOLING-U7</c>): Multi-Station Graphical Bed (<c>0..L_bed</c>) with
/// live Add/Remove/Swap Station, Holder &amp; Die Riser selectors, Multi-Setup (<c>Setup 1 / Setup 2</c>) switcher,
/// segmented <c>Left/Right Horn</c> pieces, real 2D <c>ProfileContour2D</c> cross-section, and DXF/STL/JSON import.
/// </summary>
public sealed class Dm03ToolSetupModeView : UserControl
{
    private readonly DelemShellViewModel _vm;

    public Dm03ToolSetupModeView(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_Dm03ToolSetupView";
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

        var rail = BuildLeftRail(m, loc);
        var stage = BuildStage(m, loc);
        var softkeys = BuildSoftkeys(m, loc);
        Grid.SetColumn(rail, 0); Grid.SetColumn(stage, 1); Grid.SetColumn(softkeys, 2);
        root.Children.Add(rail); root.Children.Add(stage); root.Children.Add(softkeys);

        var host = new Grid { Children = { root } };
        if (_vm.ActiveModal == "tool_import") host.Children.Add(Dm03ToolImportModalView.Build(_vm));
        else if (_vm.ActiveModal == "tool_picker") host.Children.Add(DmToolPickerModalView.Build(_vm));
        Content = host;
    }

    private Border BuildLeftRail(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        var b1 = DelemV2Widgets.MakeRailToolBtn("DelemV2_ToolMachineTabBtn", "tool_setup", loc["tool.vMachine"], !_vm.ToolSegmentsView, m,
            () => { _vm.ToolSegmentsView = false; _vm.RaiseChanged(); });
        var b2 = DelemV2Widgets.MakeRailToolBtn("DelemV2_ToolSegmentsTabBtn", "seg_view", loc["tool.vSeg"], _vm.ToolSegmentsView, m,
            () => { _vm.ToolSegmentsView = true; _vm.RaiseChanged(); });
        var b3 = DelemV2Widgets.MakeRailToolBtn("DelemV2_ToolFitBtn", "zoom_fit", "Fit", false, m, () => { _vm.ActiveSetupFilter = 0; _vm.SyncFoilFrameToCurrentBend(); _vm.RaiseChanged(); });
        b1.Margin = b2.Margin = b3.Margin = new(0, 2);
        Grid.SetRow(b1, 0); Grid.SetRow(b2, 1); Grid.SetRow(b3, 3);
        g.Children.Add(b1); g.Children.Add(b2); g.Children.Add(b3);
        return new Border { Background = Pal.IconRailBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 1, 0), Padding = new(3, 4), Child = g };
    }

    private Grid BuildStage(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var stage = new Grid { RowDefinitions = new RowDefinitions($"{m.ToolSetupUpperHeight},*") };
        double sideW = m.IsCompactStack ? 176 : 226;
        var upper = new Grid { ColumnDefinitions = new ColumnDefinitions($"*,{sideW}") };

        var bedBox = new Grid { RowDefinitions = new RowDefinitions("24,*"), Background = Pal.SettingBarBg };
        var ruler = Dm03ToolSetupVisualsHelper.BuildAlignedRuler(_vm);
        var bedVisual = Dm03ToolSetupVisualsHelper.BuildMachineBedVisual(_vm, _vm.ToolSegmentsView);
        Grid.SetRow(ruler, 0); Grid.SetRow(bedVisual, 1);
        bedBox.Children.Add(ruler); bedBox.Children.Add(bedVisual);

        var sideProfile = Dm03ToolSetupVisualsHelper.BuildSideProfile(_vm, m);
        Grid.SetColumn(bedBox, 0); Grid.SetColumn(sideProfile, 1);
        upper.Children.Add(bedBox); upper.Children.Add(sideProfile);

        var lower = BuildLowerTable(m, loc);
        Grid.SetRow(upper, 0); Grid.SetRow(lower, 1);
        stage.Children.Add(upper); stage.Children.Add(lower);
        return stage;
    }

    private Grid BuildLowerTable(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        const string toolCols = "1.15*,2.35*,0.85*,0.9*,1.05*,0.85*,0.75*,0.8*,0.8*";
        var outer = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        var stSel = Dm03ToolSetupVisualsHelper.ResolveSelectedPlannedStation(_vm);
        var phys = _vm.ActivePartPhysics;

        // Holder + Die Riser + Multi-Setup interactive control strip
        var ctrlStrip = BuildHolderRiserAndSetupStrip(m, loc.IsVi, stSel);
        Grid.SetRow(ctrlStrip, 0); outer.Children.Add(ctrlStrip);

        if (_vm.ToolSegmentsView || _vm.PlannedStations.Count > 0 || phys is not null || !string.IsNullOrWhiteSpace(_vm.ToolingBannerMessage))
        {
            string hornTag = stSel is null ? "none" : (stSel.HasLeftHorn, stSel.HasRightHorn) switch
            {
                (true, true) => "L+R", (true, false) => "L", (false, true) => "R", _ => "none"
            };
            bool hasLock = phys is { AnyDieBottomingInterlock: true } or { AnyTonnageOverload: true };
            string peakTag = phys is not null ? $" · F_peak={_vm.FormatForce(phys.MaxPeakForceKn)} {_vm.UnitForce} ({phys.MaxLoadKnPerM:F0} kN/m)" : "";
            string lockTag = phys is { AnyDieBottomingInterlock: true } ? " ⚠ DIE_BOTTOMING_INTERLOCK!" : (phys is { AnyTonnageOverload: true } ? " ⚠ TONNAGE_OVERLOAD_LOCK!" : "");
            string bannerTxt = !string.IsNullOrWhiteSpace(_vm.ToolingBannerMessage)
                ? $"{_vm.ToolingBannerMessage}{peakTag}{lockTag}"
                : (_vm.ToolSegmentsView
                    ? (stSel is not null ? $"DP Segmentation (S{stSel.StationNumber}): {_vm.Segments.Count} pcs (St={_vm.FormatLen(stSel.LengthMm)} {_vm.UnitLen}) · Horn={hornTag} · Shut-H={stSel.ShutHeightMm:F0} mm{peakTag}{lockTag}" : $"{loc["tool.segFound"]}{peakTag}{lockTag}")
                    : (stSel is not null ? $"CAM Tooling (S{stSel.StationNumber}/{_vm.PlannedStations.Count}): Load={stSel.RequiredLoadKnPerM:F0}/{stSel.MaxLoadKnPerM:F0} kN/m · Shut-H={stSel.ShutHeightMm:F0} mm · Horn={hornTag}{peakTag}{lockTag}" : $"CNC-U6 Tool Load:{peakTag}{lockTag}"));
            var segBanner = new Border
            {
                Name = "DelemV2_ToolSegBanner",
                Background = hasLock ? Pal.CollisionRowBg : Pal.OkBannerBg,
                BorderBrush = hasLock ? Pal.BorderCollision : Pal.Brush(0x86, 0xEF, 0xAC),
                BorderThickness = new(0, 1, 0, 1), Padding = new(12, 4),
                Child = new TextBlock { Text = bannerTxt, FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = hasLock ? Pal.TextCollisionDark : Pal.TextOkDark, TextTrimming = TextTrimming.CharacterEllipsis },
            };
            Grid.SetRow(segBanner, 1); outer.Children.Add(segBanner);
        }

        var rows = new StackPanel();
        string[] hdrs = [_vm.ToolSegmentsView ? "Segment" : "St / Type", "ID", "Length", "Position", "Orientation", "Horn/Riser", "Height", "Angle", "Radius"];
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(toolCols, hdrs, m));

        bool multi = _vm.ActiveMultiSetupPlan is { RequiresMultiSetup: true };
        int count = _vm.ToolSegmentsView ? _vm.Segments.Count : _vm.Stations.Count;
        for (int i = 0; i < count; i++)
        {
            int cap = i;
            bool sel = i == _vm.SelectedToolRow;
            var fg = sel ? Pal.TextWhite : Pal.TextPrimary;
            string stPrefix = _vm.ToolSegmentsView ? "" : (multi && _vm.PlannedStations.FirstOrDefault(s => s.StationNumber == _vm.Stations[i].Station) is { } pst
                ? $"S{_vm.Stations[i].Station}·Set{pst.SetupNumber} {_vm.Stations[i].Role}" : $"S{_vm.Stations[i].Station} {_vm.Stations[i].Role}");
            string[] cells = _vm.ToolSegmentsView
                ? [_vm.Segments[i].SegNo, _vm.Segments[i].ToolId, _vm.FormatLen(_vm.Segments[i].LenMm), _vm.FormatLen(_vm.Segments[i].PosMm), _vm.Segments[i].Orient, _vm.Segments[i].Heel, _vm.FormatLen(_vm.Segments[i].HeightMm), $"{_vm.Segments[i].AngleDeg:F1}°", _vm.FormatLen(_vm.Segments[i].RadiusMm, "F2")]
                : [stPrefix, _vm.Stations[i].ToolId, _vm.FormatLen(_vm.Stations[i].LenMm), _vm.FormatLen(_vm.Stations[i].PosMm), _vm.Stations[i].Orient, _vm.Stations[i].Heel, _vm.FormatLen(_vm.Stations[i].HeightMm), $"{_vm.Stations[i].AngleDeg:F1}°", _vm.FormatLen(_vm.Stations[i].RadiusMm, "F2")];

            var rowGrid = DelemV2Widgets.MakeProportionalCells(toolCols, cells, fg, sel, m);
            var btn = new Button
            {
                Name = $"DelemV2_ToolRow_{i}", Theme = IndustrialControlThemes.TileButton, MinHeight = m.MinTouchPx - 12,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = sel ? Pal.DelemBlue : Pal.WorkspaceBg, BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = rowGrid,
            };
            btn.Click += (_, _) => { _vm.SelectedToolRow = cap; _vm.RaiseChanged(); };
            rows.Children.Add(btn);
        }

        var sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = rows };
        Grid.SetRow(sc, 2); outer.Children.Add(sc);
        return outer;
    }

    private Border BuildHolderRiserAndSetupStrip(DelemViewportMetrics m, bool isVi, Pressbrake.Contracts.Dto.PlannedStationDto? stSel)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        string curHolder = stSel is not null ? (stSel.HolderId ?? "NONE") : (string.IsNullOrWhiteSpace(_vm.SelectedHolderId) ? "NONE" : _vm.SelectedHolderId);
        string curRiser = stSel is not null ? (stSel.RiserId ?? "NONE") : (_vm.SelectedRiserId ?? "NONE");
        bar.Children.Add(MakeChipBtn("DelemV2_ToolHolderBtn", $"Holder: {curHolder}", curHolder != "NONE", m, () => _ = _vm.CycleSelectedStationHolderAsync()));
        bar.Children.Add(MakeChipBtn("DelemV2_ToolRiserBtn", $"Die Riser: {curRiser}", curRiser != "NONE", m, () => _ = _vm.CycleSelectedStationRiserAsync()));

        if (_vm.ActiveMultiSetupPlan is { RequiresMultiSetup: true } mp)
        {
            bar.Children.Add(new TextBlock { Text = $" · {mp.TotalSetups} Setups:", FontSize = m.SmallFontSize - 0.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextCollisionDark, VerticalAlignment = VerticalAlignment.Center });
            bar.Children.Add(MakeChipBtn("DelemV2_ToolSetupAllBtn", isVi ? "Tất cả" : "All", _vm.ActiveSetupFilter == 0, m, () => { _vm.ActiveSetupFilter = 0; _vm.SyncFoilFrameToCurrentBend(); _vm.RaiseChanged(); }));
            foreach (var grp in mp.Setups)
            {
                int capNum = grp.SetupNumber;
                bar.Children.Add(MakeChipBtn($"DelemV2_ToolSetup_{capNum}Btn", $"Setup {capNum} ({grp.SpanMm:F0}mm)", _vm.ActiveSetupFilter == capNum, m, () => { _vm.ActiveSetupFilter = capNum; _vm.SyncFoilFrameToCurrentBend(); _vm.RaiseChanged(); }));
            }
        }
        return new Border
        {
            Name = "DelemV2_ToolMultiSetupBar", Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle,
            BorderThickness = new(0, 1, 0, 0), Padding = new(10, 4), Child = bar,
        };
    }

    private static Button MakeChipBtn(string name, string text, bool active, DelemViewportMetrics m, Action onClick)
    {
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton, MinHeight = 28, Padding = new(10, 3),
            Background = active ? Pal.DelemBlue : Pal.WorkspaceBg, BorderBrush = Pal.DelemDarkBlue, BorderThickness = new(1), CornerRadius = new(3),
            Content = new TextBlock { Text = text, FontSize = m.SmallFontSize - 0.5, FontWeight = FontWeight.Bold, Foreground = active ? Pal.TextWhite : Pal.DelemDarkBlue },
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    private Border BuildSoftkeys(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,Auto,*,Auto") };
        bool isVi = loc.IsVi;
        var selRow = !_vm.ToolSegmentsView && _vm.Stations.Count > 0 ? _vm.Stations[Math.Clamp(_vm.SelectedToolRow, 0, _vm.Stations.Count - 1)] : null;
        string pickKind = selRow?.Role == "Die" ? "DIE" : "PUNCH";
        Control[] btns =
        [
            DelemV2Widgets.MakeSoftkey("DelemV2_ToolAutoSelBtn", loc["tool.autoSel"], m, _vm.TriggerComputeCamSequence),
            DelemV2Widgets.MakeSoftkey("DelemV2_ToolPickBtn", isVi ? "Đổi dao trạm" : "pick tool", m, () => _ = _vm.OpenToolPickerAsync(pickKind, selRow?.Station), SoftkeyTone.Primary),
            DelemV2Widgets.MakeSoftkey("DelemV2_ToolCompSegBtn", _vm.ToolSegmentsView ? loc["tool.mergeSeg"] : loc["tool.compSeg"], m, () => { _vm.ToolSegmentsView = !_vm.ToolSegmentsView; _vm.RaiseChanged(); }, SoftkeyTone.Upgrade),
            DelemV2Widgets.MakeSoftkey("DelemV2_ToolImportProfileBtn", loc["tool.importProfile"], m, () => _vm.OpenModal("tool_import"), SoftkeyTone.Primary),
            DelemV2Widgets.MakeSoftkey("DelemV2_ToolFlipBtn", loc["tool.flipTool"], m, _vm.FlipSelectedTool, SoftkeyTone.Secondary),
            DelemV2Widgets.MakeSoftkey("DelemV2_ToolAddBtn", loc["tool.addTool"], m, () => _ = _vm.AddToolStationViaCoreAsync(), SoftkeyTone.Secondary),
            DelemV2Widgets.MakeSoftkey("DelemV2_ToolDelBtn", loc["tool.delTool"], m, () => _ = _vm.RemoveSelectedToolStationViaCoreAsync(), SoftkeyTone.Danger),
            new Border(),
            DelemV2Widgets.MakeSoftkey("DelemV2_ToolAssignBtn", loc["tool.assignm"], m, () => _vm.RequestNavigateMode("DM04-BEND-SEQ"), SoftkeyTone.Secondary),
        ];
        for (int i = 0; i < btns.Length; i++) { btns[i].Margin = new(0, 0, 0, 4); Grid.SetRow(btns[i], i); g.Children.Add(btns[i]); }
        return new Border { Background = Pal.SoftkeyColBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(8), Child = g };
    }
}
