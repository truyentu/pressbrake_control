using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;

namespace Pressbrake.Hmi.Avalonia.Features.DelemSystem;

public sealed partial class Dm09MachineModeView
{
    private Control BuildDiesTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var dies = _vm.CatalogDies;
        int selIdx = Math.Clamp(_vm.SelectedDieIndex, 0, Math.Max(0, dies.Count - 1));
        var selD = dies.Count > 0 ? dies[selIdx] : null;
        var root = new Grid
        {
            Name = "DelemV2_MacDiesPanel",
            ColumnDefinitions = new ColumnDefinitions($"*,{m.SidePreviewWidth + 24},{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };

        var left = new StackPanel { Spacing = 6, Margin = new(12, 8) };
        left.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? $"Thư viện Cối Dưới ({dies.Count} cối SQLite · V6..V35 / Multi-V / Hem / Rolla-V + {_vm.DieRisers.Count} Đế nâng)"
                 : $"Bottom V-Dies / Multi-V / Rolla-V ({dies.Count} SQLite + {_vm.DieRisers.Count} Die Risers)", m));
        AppendToolingStatusAndConfirmBanners(left, m, isVi);

        const string dieCols = "2.15*,1.0*,0.65*,0.85*,0.65*,0.95*,0.75*";
        var rows = new StackPanel();
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(
            dieCols, ["Die ID", "Shape", "V-Open", "H_nom/meas", "Angle", "Max Load", "Mult"], m));

        for (int i = 0; i < dies.Count; i++)
        {
            int cap = i;
            var d = dies[i];
            bool sel = i == selIdx;
            var fg = sel ? Pal.TextWhite : Pal.TextPrimary;
            var ext = d.Extended ?? ToolCatalogExtendedMetadataDto.CreateDefault(d.WorkingHeightMm);
            string hCol = Math.Abs(ext.NominalHeightMm - ext.MeasuredHeightMm) > 0.005
                ? $"{_vm.FormatLen(ext.MeasuredHeightMm, "F2")}*"
                : _vm.FormatLen(d.WorkingHeightMm, "F0");
            string[] cols = [d.ToolId, d.Shape, $"V{d.DieOpeningVMm ?? 16:F0}", hCol, $"{d.TipAngleDeg:F0}°", $"{d.MaxLoadKnPerM:F0}kN", $"{ext.TonnageMultiplier:F1}x"];
            var rowGrid = DelemV2Widgets.MakeProportionalCells(dieCols, cols, fg, sel, m);
            var btn = new Button
            {
                Name = $"DelemV2_DieRow_{i}", Theme = IndustrialControlThemes.TileButton, MinHeight = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = sel ? Pal.DelemBlue : Pal.WorkspaceBg, BorderBrush = Pal.BorderRow,
                BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = rowGrid,
            };
            btn.Click += (_, _) => { _vm.SelectedDieIndex = cap; _vm.RaiseChanged(); };
            rows.Children.Add(btn);
        }
        left.Children.Add(new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = rows });

        if (_vm.DieRisers.Count > 0)
        {
            left.Children.Add(DelemV2Widgets.MakeGroupTitle(isVi ? "Đế Nâng Cối (Die Riser +20/+30/+45/+50 mm · Khớp Shut-Height)" : "Die Riser Adapters (+20..+50 mm Common Shut-Height)", m));
            left.Children.Add(Dm09ToolContourHelper.BuildRisersTable(_vm.DieRisers, _vm.SelectedRiserId, m, id => { _vm.SelectedRiserId = id; _vm.RaiseChanged(); }));
        }

        var activeRiser = _vm.FindCatalogDieRiser(_vm.SelectedRiserId);
        var sideContent = new StackPanel { Spacing = 6 };
        sideContent.Children.Add(DelemV2Widgets.MakeGroupTitle(selD is not null ? $"2D CAD: {selD.ToolId}" : "2D CAD", m));
        sideContent.Children.Add(new Border
        {
            BorderBrush = Pal.BorderSubtle, BorderThickness = new(1),
            Child = Dm09ToolContourHelper.BuildContourCanvas(selD, 224, 195, false, null, activeRiser),
        });
        if (selD is not null) sideContent.Children.Add(Dm09ToolContourHelper.BuildToolMetadataCard(selD, m, isVi));
        var side = new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(10),
            Child = new ScrollViewer { Content = sideContent },
        };

        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_DieNewBtn", isVi ? "Tạo cối mới +" : "new die +", SoftkeyTone.Primary, () => _ = _vm.CreateNewToolViaCoreAsync("DIE")),
            ("DelemV2_DieImpDxfBtn", isVi ? "Nhập DXF/STL" : "import DXF/STL", SoftkeyTone.Upgrade, () => _vm.OpenModal("tool_import")),
            ("DelemV2_DieExpStlBtn", isVi ? "Xuất .STL 3D" : "export .STL", SoftkeyTone.Primary, () => { if (selD is not null) _ = _vm.ExportToolStlViaCoreAsync(selD.ToolId, 100.0, "NONE"); }),
            ("DelemV2_DieWearBtn", isVi ? "Sửa H đo (Mài)" : "edit H_meas", SoftkeyTone.Secondary, () =>
            {
                if (selD is null) return;
                double hm = selD.Extended?.MeasuredHeightMm ?? selD.WorkingHeightMm;
                _vm.OpenLengthKeypad("die_wear", $"H_meas {selD.ToolId}", hm, v => _ = _vm.UpdateToolMeasuredHeightViaCoreAsync(selD.ToolId, v));
            }),
            ("DelemV2_DieDelBtn", isVi ? "Xóa cối" : "delete", SoftkeyTone.Danger, () => { if (selD is not null) _vm.RequestDeleteTool(selD.ToolId); }),
            ("DelemV2_DieGoPunchesBtn", isVi ? $"Chày ({_vm.CatalogPunches.Count})" : $"punches ({_vm.CatalogPunches.Count})", SoftkeyTone.Secondary, () => _vm.SetSubTab("punches")));

        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(side, 1); Grid.SetColumn(sk, 2);
        root.Children.Add(sc); root.Children.Add(side); root.Children.Add(sk);
        return root;
    }

    private Control BuildBackgauge3DTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            Name = "DelemV2_MacBackgaugePanel",
            ColumnDefinitions = new ColumnDefinitions($"*,{m.SidePreviewWidth},{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };
        var left = new StackPanel
        {
            Spacing = 6, Margin = new(14, 10),
            Children =
            {
                DelemV2Widgets.MakeGroupTitle(
                    isVi ? "Cấu hình Cữ Sau 4-Trục (X1/X2, R1/R2, Z1/Z2) & Mỏ Cữ 3D (Ch.10.6)"
                         : "4-Axis Backgauge & 3D Finger Geometry (Ch.10.6)", m),
                DelemV2Widgets.MakeSettingBar("DelemV2_BgFingerSetRow", "Active 3D finger assembly", "= Demo Fingers A (2-Step Flip Stop · E20/E21)", true, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_BgXLimRow", "X1 / X2 travel envelope", "= 5.0 .. 850.0 mm (Hold-to-Run SoftLimit)", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_BgRLimRow", "R1 / R2 vertical envelope", "= 0.0 .. 220.0 mm (Die Shoulder Auto-Lift)", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_BgZGapRow", "Z1 / Z2 lateral span & min gap", "= 50.0 .. 2450.0 mm · Min Gap >= 85.0 mm", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_BgLayonRow", "Sheet lay-on support height", "= +14.0 mm above V-Die shoulder", false, m, () => { }),
            },
        };

        var finger = new Canvas { Width = 220, Height = 190, Background = Pal.WorkspaceBg };
        finger.Children.Add(new PolyShape
        {
            Points = [new(28, 92), new(74, 92), new(74, 72), new(102, 72), new(118, 82), new(192, 82), new(192, 128), new(28, 128)],
            Fill = Pal.Brush(0xD9, 0xA4, 0x41), Stroke = Pal.TextPrimary, StrokeThickness = 1.8,
        });
        var side = new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(10),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    DelemV2Widgets.MakeGroupTitle("3D Finger Stop Profile (E20 / E21)", m),
                    new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = finger },
                },
            },
        };

        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_BgGoFrameBtn", isVi ? "Thân máy 3D" : "3D C-Frame", SoftkeyTone.Primary, () => _vm.SetSubTab("frame_3d")),
            ("DelemV2_BgGoSmcBtn", "SMC606 16-Slot", SoftkeyTone.Secondary, () => _vm.SetSubTab("smc606")));

        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(side, 1); Grid.SetColumn(sk, 2);
        root.Children.Add(sc); root.Children.Add(side); root.Children.Add(sk);
        return root;
    }
}
