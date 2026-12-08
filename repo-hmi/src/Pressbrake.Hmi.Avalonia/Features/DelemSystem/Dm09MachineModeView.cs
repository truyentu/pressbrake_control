using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PathShape = Avalonia.Controls.Shapes.Path;

namespace Pressbrake.Hmi.Avalonia.Features.DelemSystem;

/// <summary>
/// <c>DM09-MACHINE</c> (<c>B01 + TOOLING-U7</c>): 3D Machine C-Frame Envelope &amp; 3D Backgauge Fingers,
/// live SQLite 28+ Punches/Dies/Holders/Die Risers CAD Library with true 2D <c>ProfileContour2D</c>,
/// DXF/STL Import &amp; Binary <c>.STL</c> Export, Wear Regrind Height, SMC606 Diagnostics, and Safe Quit.
/// </summary>
public sealed partial class Dm09MachineModeView : UserControl
{
    private readonly DelemShellViewModel _vm;

    public Dm09MachineModeView(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_Dm09MachineView";
        Refresh();
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        Control main = _vm.MachineTab switch
        {
            "punches" => BuildPunchesTab(m, loc),
            "dies" => BuildDiesTab(m, loc),
            "backgauge_3d" => BuildBackgauge3DTab(m, loc),
            "smc606" => BuildSmc606Tab(m, loc),
            "maintenance" => BuildMaintenanceQuitTab(m, loc),
            _ => BuildCFrame3DTab(m, loc),
        };
        if (_vm.ActiveModal == "tool_import")
            Content = new Grid { Children = { main, Dm03ToolImportModalView.Build(_vm) } };
        else
            Content = main;
    }

    private Control BuildCFrame3DTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"*,{m.SidePreviewWidth},{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };
        var left = new StackPanel
        {
            Spacing = 6, Margin = new(14, 10),
            Children =
            {
                DelemV2Widgets.MakeGroupTitle(
                    isVi ? "Hình học Thân Máy 3D & Họng Chữ C (Ch.10.4 Machine Frame + M4-U4 3D Twin)"
                         : "3D Machine Parts & C-Frame Dimensions (Ch.10.4 + M4-U4 3D Twin)", m),
                DelemV2Widgets.MakeSettingBar("DelemV2_MacUpperRow", "Machine upper side (Pressing beam)", "= Delem 01 H1030 (3D Mesh Synced)", true, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_MacLowerRow", "Machine lower side (Table bed)",
                    $"= Delem 01 H950 (Length = {_vm.FormatLen(3100.0)} {_vm.UnitLen})", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_MacFingerRow", "Backgauge 3D Finger Set (Ch.10.6.1)", "= Demo Fingers A (2-Step Flip Stop)", false, m,
                    () => _vm.SetSubTab("backgauge_3d")),
                DelemV2Widgets.MakeGroupTitle($"C-Frame Collision Dimensions ({_vm.UnitLen})", m),
                DelemV2Widgets.MakeSettingBar("DelemV2_MacFhFwRow", "Frame height (FH) / Frame width (FW)",
                    $"= {_vm.FormatLen(2000.0)} {_vm.UnitLen} / {_vm.FormatLen(1500.0)} {_vm.UnitLen}", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_MacPlateRow", "Frame side plate thickness",
                    $"= {_vm.FormatLen(50.0)} {_vm.UnitLen}", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_MacThTwRow", "Throat height (TH) / Throat width (TW)",
                    $"= {_vm.FormatLen(500.0)} {_vm.UnitLen} / {_vm.FormatLen(300.0)} {_vm.UnitLen}", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_MacTpTrRow", "Throat position (TP) / Throat radius (TR)",
                    $"= {_vm.FormatLen(800.0)} {_vm.UnitLen} / {_vm.FormatLen(75.0)} {_vm.UnitLen}", false, m, () => { }),
            },
        };

        var cframe = new Canvas { Width = 240, Height = 250, Background = Pal.WorkspaceBg };
        cframe.Children.Add(new PathShape
        {
            Data = DelemV2Icons.ParseCached("M55 24 H175 V228 H55 V160 H112 V88 H55 Z"),
            Fill = Pal.InfoBannerBg, Stroke = Pal.DelemDarkBlue, StrokeThickness = 2.2,
        });
        var fwTb = new TextBlock { Text = "FW=1500", FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary };
        Canvas.SetLeft(fwTb, 88); Canvas.SetTop(fwTb, 6); cframe.Children.Add(fwTb);
        var thTb = new TextBlock { Text = "TH=500", FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Pal.StatusCollisionRed };
        Canvas.SetLeft(thTb, 120); Canvas.SetTop(thTb, 116); cframe.Children.Add(thTb);
        var fhTb = new TextBlock { Text = "FH=2000", FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue };
        Canvas.SetLeft(fhTb, 182); Canvas.SetTop(fhTb, 120); cframe.Children.Add(fhTb);

        var side = new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(10),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    DelemV2Widgets.MakeGroupTitle("C-Frame Technical Blueprint & 3D Envelope", m),
                    new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Background = Pal.WorkspaceBg, Child = cframe },
                },
            },
        };

        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_MacImpDxfBtn", isVi ? "Nhập DXF/STL" : "import DXF/STL", SoftkeyTone.Upgrade, () => _vm.OpenModal("tool_import")),
            ("DelemV2_MacGoPunchesBtn", isVi ? $"Chày ({_vm.CatalogPunches.Count})" : $"punches ({_vm.CatalogPunches.Count})", SoftkeyTone.Primary, () => _vm.SetSubTab("punches")),
            ("DelemV2_MacGoDiesBtn", isVi ? $"Cối ({_vm.CatalogDies.Count})" : $"dies ({_vm.CatalogDies.Count})", SoftkeyTone.Secondary, () => _vm.SetSubTab("dies")),
            ("DelemV2_MacGoSmcBtn", "SMC606 16-Slot", SoftkeyTone.Secondary, () => _vm.SetSubTab("smc606")));

        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(side, 1); Grid.SetColumn(sk, 2);
        root.Children.Add(sc); root.Children.Add(side); root.Children.Add(sk);
        return root;
    }

    private Control BuildPunchesTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var punches = _vm.CatalogPunches;
        int selIdx = Math.Clamp(_vm.SelectedPunchIndex, 0, Math.Max(0, punches.Count - 1));
        var selP = punches.Count > 0 ? punches[selIdx] : null;
        var root = new Grid
        {
            Name = "DelemV2_MacPunchesPanel",
            ColumnDefinitions = new ColumnDefinitions($"*,{m.SidePreviewWidth + 24},{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };

        var left = new StackPanel { Spacing = 6, Margin = new(12, 8) };
        left.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? $"Thư viện Chày Công nghiệp ({punches.Count} chày SQLite · Amada/Wila + Bầu kẹp {_vm.ToolHolders.Count})"
                 : $"Industrial Upper Punches ({punches.Count} SQLite · Amada/Wila + {_vm.ToolHolders.Count} Holders)", m));
        AppendToolingStatusAndConfirmBanners(left, m, isVi);

        const string punchCols = "2.2*,1.0*,0.65*,0.85*,0.7*,0.95*,0.8*";
        var rows = new StackPanel();
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(
            punchCols, ["Tool ID", "Shape", "Angle", "H_nom/meas", "TipX", "Max Load", "Horn"], m));

        for (int i = 0; i < punches.Count; i++)
        {
            int cap = i;
            var p = punches[i];
            bool sel = i == selIdx;
            var fg = sel ? Pal.TextWhite : Pal.TextPrimary;
            var ext = p.Extended ?? ToolCatalogExtendedMetadataDto.CreateDefault(p.WorkingHeightMm);
            string hCol = Math.Abs(ext.NominalHeightMm - ext.MeasuredHeightMm) > 0.005
                ? $"{_vm.FormatLen(ext.MeasuredHeightMm, "F2")}*"
                : _vm.FormatLen(p.WorkingHeightMm, "F0");
            string[] cols = [p.ToolId, p.Shape, $"{p.TipAngleDeg:F0}°", hCol, $"{ext.TipOffsetXMm:+0;-0;0}", $"{p.MaxLoadKnPerM:F0}kN", p.HasHornEndSegments ? "Horn" : "Std"];
            var rowGrid = DelemV2Widgets.MakeProportionalCells(punchCols, cols, fg, sel, m);
            var btn = new Button
            {
                Name = $"DelemV2_PunchRow_{i}", Theme = IndustrialControlThemes.TileButton, MinHeight = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = sel ? Pal.DelemBlue : Pal.WorkspaceBg, BorderBrush = Pal.BorderRow,
                BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = rowGrid,
            };
            btn.Click += (_, _) => { _vm.SelectedPunchIndex = cap; _vm.RaiseChanged(); };
            rows.Children.Add(btn);
        }
        left.Children.Add(new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = rows });

        if (_vm.ToolHolders.Count > 0)
        {
            left.Children.Add(DelemV2Widgets.MakeGroupTitle(isVi ? "Bầu Kẹp Trung Gian (HOLDER · Chống va chạm ±26 mm)" : "Intermediate Tool Holders (HOLDER Collision)", m));
            left.Children.Add(Dm09ToolContourHelper.BuildHoldersTable(_vm.ToolHolders, _vm.SelectedHolderId, m, id => { _vm.SelectedHolderId = id; _vm.RaiseChanged(); }));
        }

        var activeHolder = _vm.FindCatalogHolder(_vm.SelectedHolderId);
        var sideContent = new StackPanel { Spacing = 6 };
        sideContent.Children.Add(DelemV2Widgets.MakeGroupTitle(selP is not null ? $"2D CAD: {selP.ToolId}" : "2D CAD", m));
        sideContent.Children.Add(new Border
        {
            BorderBrush = Pal.BorderSubtle, BorderThickness = new(1),
            Child = Dm09ToolContourHelper.BuildContourCanvas(selP, 224, 195, false, activeHolder, null),
        });
        if (selP is not null) sideContent.Children.Add(Dm09ToolContourHelper.BuildToolMetadataCard(selP, m, isVi));
        var side = new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(10),
            Child = new ScrollViewer { Content = sideContent },
        };

        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_PunchNewBtn", isVi ? "Tạo dao mới +" : "new punch +", SoftkeyTone.Primary, () => _ = _vm.CreateNewToolViaCoreAsync("PUNCH")),
            ("DelemV2_PunchImpDxfBtn", isVi ? "Nhập DXF/STL" : "import DXF/STL", SoftkeyTone.Upgrade, () => _vm.OpenModal("tool_import")),
            ("DelemV2_PunchExpStlBtn", isVi ? "Xuất .STL 3D" : "export .STL", SoftkeyTone.Primary, () => { if (selP is not null) _ = _vm.ExportToolStlViaCoreAsync(selP.ToolId, 100.0, selP.HasHornEndSegments ? "LEFT" : "NONE"); }),
            ("DelemV2_PunchWearBtn", isVi ? "Sửa H đo (Mài)" : "edit H_meas", SoftkeyTone.Secondary, () =>
            {
                if (selP is null) return;
                double hm = selP.Extended?.MeasuredHeightMm ?? selP.WorkingHeightMm;
                _vm.OpenLengthKeypad("punch_wear", $"H_meas {selP.ToolId}", hm, v => _ = _vm.UpdateToolMeasuredHeightViaCoreAsync(selP.ToolId, v));
            }),
            ("DelemV2_PunchDelBtn", isVi ? "Xóa dao" : "delete", SoftkeyTone.Danger, () => { if (selP is not null) _vm.RequestDeleteTool(selP.ToolId); }),
            ("DelemV2_PunchGoDiesBtn", isVi ? $"Cối ({_vm.CatalogDies.Count})" : $"dies ({_vm.CatalogDies.Count})", SoftkeyTone.Secondary, () => _vm.SetSubTab("dies")));

        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(side, 1); Grid.SetColumn(sk, 2);
        root.Children.Add(sc); root.Children.Add(side); root.Children.Add(sk);
        return root;
    }

    private void AppendToolingStatusAndConfirmBanners(StackPanel left, DelemViewportMetrics m, bool isVi)
    {
        if (!string.IsNullOrWhiteSpace(_vm.ToolingBannerMessage))
        {
            left.Children.Add(new Border
            {
                Name = "DelemV2_ToolingStatusBanner",
                Background = _vm.ToolingBannerIsError ? Pal.CollisionRowBg : Pal.OkBannerBg,
                BorderBrush = _vm.ToolingBannerIsError ? Pal.StatusCollisionRed : Pal.StatusValidGreen,
                BorderThickness = new(1), CornerRadius = new(3), Padding = new(8, 4),
                Child = new TextBlock { Text = _vm.ToolingBannerMessage, FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = _vm.ToolingBannerIsError ? Pal.TextCollisionDark : Pal.TextOkDark, TextWrapping = TextWrapping.Wrap },
            });
        }
        if (!string.IsNullOrWhiteSpace(_vm.PendingDeleteToolId))
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            bar.Children.Add(new TextBlock { Text = isVi ? $"Xác nhận xóa '{_vm.PendingDeleteToolId}'?" : $"Confirm delete '{_vm.PendingDeleteToolId}'?", FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextCollisionDark, VerticalAlignment = VerticalAlignment.Center });
            var yesB = DelemV2Widgets.MakeSoftkey("DelemV2_ToolDeleteConfirmBtn", isVi ? "Xóa ngay" : "Delete", m, () => _ = _vm.ConfirmDeleteToolViaCoreAsync(), SoftkeyTone.Danger);
            var noB = DelemV2Widgets.MakeSoftkey("DelemV2_ToolDeleteCancelBtn", isVi ? "Hủy" : "Cancel", m, _vm.CancelDeleteTool, SoftkeyTone.Secondary);
            yesB.MinWidth = 96; noB.MinWidth = 84;
            bar.Children.Add(yesB); bar.Children.Add(noB);
            left.Children.Add(new Border { Name = "DelemV2_ToolDeleteConfirmBar", Background = Pal.CollisionRowBg, BorderBrush = Pal.StatusCollisionRed, BorderThickness = new(1), CornerRadius = new(3), Padding = new(8, 4), Child = bar });
        }
    }
}
