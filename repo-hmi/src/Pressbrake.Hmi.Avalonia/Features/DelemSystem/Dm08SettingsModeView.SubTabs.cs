using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemSystem;

public sealed partial class Dm08SettingsModeView
{
    private Control BuildBackupTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"*,{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };
        var left = new StackPanel
        {
            Spacing = 6, Margin = new(14, 10),
            Children =
            {
                DelemV2Widgets.MakeGroupTitle(
                    isVi ? "Sao lưu & Khôi phục Chương trình / Chày Cối qua USB & Mạng (Ch.9.4 + TRANSFER)"
                         : "Product & Tool Library Backup / Restore (Ch.9.4 + TRANSFER)", m),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_BakDirRow", "Backup medium / Directory", "= \\USB_DRIVE_A\\DelemBackup_2026_12", true, m, () => { }),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_BakProdRow", "Products archive package", "= products_all_v2.dlm (8 items · SHA-256 verified)", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_BakToolRow", "Tools & Adapters archive package", "= tools_punches_dies_v2.dlm (18 tools)", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_BakDryRow", "Dry-run integrity check before restore", "= enabled (atomic rollback on mismatch)", false, m, () => { }),
            },
        };
        var sk = BuildSoftkeyCol(m,
            ("DelemV2_BakProdSaveBtn", isVi ? "Sao lưu SP" : "product backup", SoftkeyTone.Primary, () => { }),
            ("DelemV2_BakProdRestBtn", isVi ? "Khôi phục SP" : "product restore", SoftkeyTone.Secondary, () => { }),
            ("DelemV2_BakToolSaveBtn", isVi ? "Sao lưu Dao" : "tool backup", SoftkeyTone.Primary, () => { }));
        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(sk, 1);
        root.Children.Add(sc); root.Children.Add(sk);
        return root;
    }

    private Control BuildProgramComputationTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"*,{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };
        var left = new StackPanel
        {
            Name = "DelemV2_SetComputationPanel",
            Spacing = 6, Margin = new(14, 10),
            Children =
            {
                DelemV2Widgets.MakeGroupTitle(
                    isVi ? "Tham số Tính toán Trải phẳng & Nội suy Chu trình Chấn (Ch.9.5–9.7 Computation)"
                         : "Sheet Unfolding & Bend Computation Parameters (Ch.9.5–9.7)", m),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_CompBaRow", "Bend allowance formula (DIN 6935 / Delem)", "= BA = θ · (Ri + K · t)", true, m, () => { }),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_CompKFactorRow", "Default neutral-axis K-Factor (.STEP UP-01)", "= 0.440 (Air Bend V=8·t)", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_CompCasModeRow", "SQLite CAS Flywheel springback policy (UP-06)", "= Hint Only — Operator Explicit Accept", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_CompMuteRow", "Default Y-axis mute transition offset", $"= {_vm.FormatLen(6.0)} {_vm.UnitLen}", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_CompDecompRow", "Decompression stroke & Pressing speed",
                    $"= {_vm.FormatLen(1.20, "F2")} {_vm.UnitLen} @ 10.0 mm/s", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar(
                    "DelemV2_CompZGapRow", "Minimum Z1/Z2 finger collision clearance", $"= {_vm.FormatLen(85.0)} {_vm.UnitLen}", false, m, () => { }),
            },
        };
        var sk = BuildSoftkeyCol(m,
            ("DelemV2_CompGoGenBtn", isVi ? "Cài đặt chung" : "general", SoftkeyTone.Primary, () => _vm.SetSubTab("general")),
            ("DelemV2_CompGoMatBtn", isVi ? "Vật liệu" : "materials", SoftkeyTone.Secondary, () => _vm.SetSubTab("materials")));
        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(sk, 1);
        root.Children.Add(sc); root.Children.Add(sk);
        return root;
    }

    internal static Border BuildSoftkeyCol(
        DelemViewportMetrics m, params (string Name, string Label, SoftkeyTone Tone, Action Click)[] items)
    {
        var g = new Grid();
        for (int i = 0; i < items.Length - 1; i++) g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        g.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (int i = 0; i < items.Length; i++)
        {
            var b = DelemV2Widgets.MakeSoftkey(items[i].Name, items[i].Label, m, items[i].Click, items[i].Tone);
            b.Margin = new(0, 0, 0, 5);
            Grid.SetRow(b, i == items.Length - 1 ? items.Length : i);
            g.Children.Add(b);
        }
        return new Border
        {
            Background = Pal.SoftkeyColBg, BorderBrush = Pal.BorderSubtle,
            BorderThickness = new(1, 0, 0, 0), Padding = new(8), Child = g,
        };
    }
}
