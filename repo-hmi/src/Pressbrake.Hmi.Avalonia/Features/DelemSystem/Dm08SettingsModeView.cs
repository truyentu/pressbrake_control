using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PathShape = Avalonia.Controls.Shapes.Path;
using LineShape = Avalonia.Controls.Shapes.Line;

namespace Pressbrake.Hmi.Avalonia.Features.DelemSystem;

/// <summary>
/// <c>DM08-SETTINGS</c> (<c>B01</c>): Delem Ch.9 Horizontal Subject Tabs (<c>General</c>,
/// <c>Materials 99 Slots</c>, <c>Backup/restore</c>, <c>Computation</c>), interactive unit/language
/// toggles (<c>ST-A01</c>), and Stress-Strain Springback Curve preview (<c>ST-F02</c>).
/// </summary>
public sealed partial class Dm08SettingsModeView : UserControl
{
    private readonly DelemShellViewModel _vm;

    public Dm08SettingsModeView(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_Dm08SettingsView";
        Refresh();
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        Content = _vm.SettingsTab switch
        {
            "materials" => BuildMaterialsTab(m, loc),
            "shop_bdt" => BuildShopBdtTab(m, loc),
            "backup" => BuildBackupTab(m, loc),
            "program_cfg" => BuildProgramComputationTab(m, loc),
            _ => BuildGeneralTab(m, loc),
        };
    }

    private Control BuildGeneralTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"*,{m.SidePreviewWidth},{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };

        var main = new StackPanel { Spacing = 6, Margin = new(14, 10) };
        main.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? "Cài đặt Chung & Đơn vị Đo lường (Ch.9.2 General — PB11-P1..P4)"
                 : "General Units & Dialogue Settings (Ch.9.2 General)", m));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetUnitLenRow", "Inch / mm-select", $"= {_vm.UnitLen}", true, m, _vm.ToggleUnitLen));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetUnitForceRow", "Ton / kN-select", $"= {_vm.UnitForce}", false, m, _vm.ToggleUnitForce));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetResPerMRow", "Resistance per m/mm selection", $"= {_vm.UnitForce}/m", false, m, () => { }));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetLangRow", "Dialogue language",
            isVi ? "= Tiếng Việt (Vietnamese)" : "= English", false, m,
            () => _vm.SetLanguage(isVi ? "EN" : "VI")));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetKbRow", "Keyboard layout", "= Qwerty Industrial Touch", false, m, () => { }));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetSoundRow", "Key sound feedback", $"= {_vm.KeySound}", false, m, _vm.ToggleKeySound));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetSideRow", "Command panel side", $"= {_vm.CommandPanelSide}", false, m, _vm.ToggleCmdSide));

        main.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? "Tính toán Chấn & Bù Góc CAS (Ch.9.5–9.7 Computation)"
                 : "Programming & Computation Settings (Ch.9.5–9.7)", m));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetCasRow", "Angle correction database (SQLite CAS)",
            "= enabled (1-Trial Jacobian → SQLite)", false, m, () => _vm.SetSubTab("shop_bdt")));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetShopBdtRow", "Shop BDT & Lot Calibration (SQLite)",
            $"= {_vm.ShopBdtEntries.Count} BDT · {_vm.LotCalibrations.Count} Lot Cal", false, m, () => _vm.SetSubTab("shop_bdt")));
        main.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_SetOpenDefRow", "Y-axis opening default",
            $"= {_vm.FormatLen(95.0)} {_vm.UnitLen} (Mute = {_vm.FormatLen(6.0)} {_vm.UnitLen})",
            false, m, () => _vm.SetSubTab("program_cfg")));

        var side = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*,Auto") };
        var sideTop = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                DelemV2Widgets.MakeGroupTitle(
                    isVi ? "Đồng hồ & Khung Đa Độ Phân Giải (UP-04)" : "System Clock & 5-Tier Responsive Status", m),
                DelemV2Widgets.MakeSettingBar("DelemV2_SetClockRow", "Date / Time", _vm.ClockFullText, false, m, () => { }, "0.72*,1.28*"),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_SetTierRow", "Resolution Tier", $"{m.TierCode} ({m.TargetWidth}×{m.TargetHeight})", false, m, () => { }, "0.72*,1.28*"),
                DelemV2Widgets.MakeSettingBar("DelemV2_SetGlScaleRow", "3D GL Scaling", "1:1 Native DPI", false, m, () => { }, "0.72*,1.28*"),
            },
        };
        var sideNote = new Border
        {
            Background = Pal.InfoBannerBg, BorderBrush = Pal.BorderInfo,
            BorderThickness = new(1), CornerRadius = new(3), Padding = new(10),
            Child = new TextBlock
            {
                Text = isVi
                    ? "Delem DA-69S Flat Theme Active:\nChạm trực tiếp vào dòng bên trái để đổi nhanh đơn vị mm/inch, kN/Ton hoặc ngôn ngữ VI/EN."
                    : "Delem DA-69S Flat Theme Active:\nTap any setting row on the left to toggle mm/inch, kN/Ton, or VI/EN dialogue language.",
                FontSize = m.SmallFontSize, Foreground = Pal.DelemDarkBlue, TextWrapping = TextWrapping.Wrap,
            },
        };
        Grid.SetRow(sideTop, 0); Grid.SetRow(sideNote, 5);
        side.Children.Add(sideTop); side.Children.Add(sideNote);
        var sideBox = new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle,
            BorderThickness = new(1, 0, 0, 0), Padding = new(10), Child = side,
        };

        var sk = BuildSoftkeyCol(m,
            ("DelemV2_SetGoMatBtn", isVi ? "Vật liệu" : "materials", SoftkeyTone.Primary, () => _vm.SetSubTab("materials")),
            ("DelemV2_SetGoBdtBtn", "Shop BDT", SoftkeyTone.Upgrade, () => _vm.SetSubTab("shop_bdt")),
            ("DelemV2_SetGoBakBtn", isVi ? "Sao lưu USB" : "backup", SoftkeyTone.Secondary, () => _vm.SetSubTab("backup")));

        var mainScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = main };
        Grid.SetColumn(mainScroll, 0); Grid.SetColumn(sideBox, 1); Grid.SetColumn(sk, 2);
        root.Children.Add(mainScroll); root.Children.Add(sideBox); root.Children.Add(sk);
        return root;
    }

    private Control BuildMaterialsTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"*,{m.SidePreviewWidth},{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };
        var mat = _vm.Materials[Math.Clamp(_vm.SelectedMaterialIndex, 0, _vm.Materials.Count - 1)];

        var left = new StackPanel { Spacing = 6, Margin = new(14, 10) };
        left.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? "Bảng Vật liệu Lập trình được (99 Ô nhớ — Kế thừa PB07 & PB07-CUSTOM)"
                 : "Programmable Materials Library (99 Slots — PB07 & PB07-CUSTOM)", m));

        const string matCols = "0.45*,2.45*,0.85*,0.95*,0.75*,0.85*,0.85*";
        var tblRows = new StackPanel();
        tblRows.Children.Add(DelemV2Widgets.MakeProportionalHeader(
            matCols, ["ID", "Material Name", "σ (MPa)", "E (MPa)", "Exp n", "K-Factor", "CAS Hits"], m));

        for (int i = 0; i < _vm.Materials.Count; i++)
        {
            int cap = i;
            var r = _vm.Materials[i];
            bool sel = i == _vm.SelectedMaterialIndex;
            var fg = sel ? Pal.TextWhite : Pal.TextPrimary;
            string[] cols =
            [
                r.SlotId.ToString(), r.Name, r.SigmaMpa.ToString(), r.EModMpa.ToString(),
                $"{r.NExp:F2}", $"{r.KFactor:F2}", r.CasHits.ToString()
            ];
            var rowGrid = DelemV2Widgets.MakeProportionalCells(matCols, cols, fg, sel, m);
            var btn = new Button
            {
                Name = $"DelemV2_MatRow_{i + 1}", Theme = IndustrialControlThemes.TileButton, MinHeight = m.MinTouchPx - 8,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = sel ? Pal.DelemBlue : Pal.WorkspaceBg, BorderBrush = Pal.BorderRow,
                BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = rowGrid,
            };
            btn.Click += (_, _) => _vm.SelectMaterial(cap);
            tblRows.Children.Add(btn);
        }
        left.Children.Add(new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = tblRows });

        var curveCanvas = new Canvas { Width = 280, Height = 155, Background = Pal.WorkspaceBg };
        curveCanvas.Children.Add(new LineShape { StartPoint = new(28, 138), EndPoint = new(265, 138), Stroke = Pal.TextSecondary, StrokeThickness = 1 });
        curveCanvas.Children.Add(new LineShape { StartPoint = new(28, 16), EndPoint = new(28, 138), Stroke = Pal.TextSecondary, StrokeThickness = 1 });
        curveCanvas.Children.Add(new PathShape { Data = DelemV2Icons.ParseCached("M28 138 L98 48 Q135 30 250 26"), Stroke = Pal.DelemBlue, StrokeThickness = 3 });
        curveCanvas.Children.Add(new LineShape
        {
            StartPoint = new(98, 48), EndPoint = new(118, 138),
            Stroke = Pal.StatusCollisionRed, StrokeThickness = 2, StrokeDashArray = [4, 3],
        });

        var sideBox = new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(10),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    DelemV2Widgets.MakeGroupTitle(mat.Name, m),
                    new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = curveCanvas },
                    new TextBlock
                    {
                        Foreground = Pal.TextPrimary, FontSize = m.SmallFontSize, LineHeight = 18,
                        Text = $"• σ = {mat.SigmaMpa} MPa · E = {mat.EModMpa} MPa\n" +
                               $"• K-Factor = {mat.KFactor:F2} · n = {mat.NExp:F2}\n" +
                               $"• Springback Δα ≈ {mat.SigmaMpa / 240.0:F2}° ({mat.CasHits} CAS hits)",
                    },
                },
            },
        };

        var sk = BuildSoftkeyCol(m,
            ("DelemV2_MatCalcNBtn", isVi ? "Tính hệ số n" : "calculate n", SoftkeyTone.Primary, () => { }),
            ("DelemV2_MatAddBtn", isVi ? "Thêm vật liệu +" : "add material +", SoftkeyTone.Upgrade, () => { }),
            ("DelemV2_MatDelBtn", isVi ? "Xóa vật liệu" : "delete material", SoftkeyTone.Danger, () => { }));

        var sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(sideBox, 1); Grid.SetColumn(sk, 2);
        root.Children.Add(sc); root.Children.Add(sideBox); root.Children.Add(sk);
        return root;
    }
}
