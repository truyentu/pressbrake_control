using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemProduction;

public static partial class DelemProductionTablesHelper
{
    public static Border BuildCasHintBanner(
        DelemShellViewModel vm, DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var tc = vm.LatestTrialCorrection;
        string mLblVi = tc?.MethodUsed == "SECANT_2TRIAL" ? "Secant 2 nhát" : "Jacobian 1 nhát";
        string mLblEn = tc?.MethodUsed == "SECANT_2TRIAL" ? "2-Trial Secant" : "1-Trial Jacobian";
        string infoTxt = tc is not null
            ? (isVi
                ? $"{mLblVi}: Δd_Y={tc.DeltaDepthYMm:+0.000;-0.000} mm · ΔY1={tc.DeltaY1Mm:+0.000;-0.000} mm · SQLite={(tc.PersistedToSqlite ? "SAVED ✓" : "PREVIEW")}"
                : $"{mLblEn}: Δd_Y={tc.DeltaDepthYMm:+0.000;-0.000} mm · ΔY1={tc.DeltaY1Mm:+0.000;-0.000} mm · SQLite={(tc.PersistedToSqlite ? "SAVED ✓" : "PREVIEW")}")
            : (isVi
                ? $"Hiệu chỉnh 1 nhát thử Jacobian (Mục tiêu {vm.CurrentBend.AngleDeg:F1}° · Lô {vm.SelectedLotCode})"
                : $"1-Trial Analytical Jacobian (Target {vm.CurrentBend.AngleDeg:F1}° · Lot {vm.SelectedLotCode})");

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        var txt = new TextBlock
        {
            Name = "DelemV2_TrialJacobianInfoText",
            Text = infoTxt,
            FontSize = m.SmallFontSize - 0.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = Pal.TextOkDark,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Margin = new(0, 0, 6, 0),
        };
        var measBtn = new Button
        {
            Name = "DelemV2_TrialMeasAngleBtn",
            Theme = IndustrialControlThemes.TileButton,
            MinHeight = Math.Max(30, m.MinTouchPx - 14),
            Padding = new(8, 2),
            Margin = new(0, 0, 4, 0),
            Background = Pal.WorkspaceBg,
            BorderBrush = Pal.DelemBlue,
            BorderThickness = new(1),
            CornerRadius = new(2),
            Content = new TextBlock
            {
                Text = (isVi ? "Đo: " : "Meas: ") + $"{vm.EffectiveTrialMeasuredAngleDeg:F2}°",
                FontSize = 11,
                FontWeight = FontWeight.Bold,
                Foreground = Pal.DelemDarkBlue,
            },
        };
        measBtn.Click += (_, _) => vm.OpenKeypad(
            "trial_meas",
            isVi ? "Góc đo thực tế β_meas (°)" : "Measured Angle β_meas (°)",
            vm.EffectiveTrialMeasuredAngleDeg,
            v => { vm.CustomTrialMeasuredAngleDeg = Math.Clamp(Math.Round(v, 2), 10.0, 178.0); });

        var btn = new Button
        {
            Name = "DelemV2_CasApplyBtn",
            Theme = IndustrialControlThemes.TileButton,
            MinHeight = Math.Max(30, m.MinTouchPx - 14),
            Padding = new(10, 2),
            Background = vm.CasHintApplied ? Pal.StatusValidGreen : Pal.UpgradeTeal,
            CornerRadius = new(2),
            Content = new TextBlock
            {
                Text = vm.CasHintApplied
                    ? (isVi ? "✓ Đã áp Jacobian" : "✓ Jacobian Applied")
                    : (isVi ? "Áp dụng Jacobian" : "Apply Jacobian"),
                FontSize = 11,
                FontWeight = FontWeight.Bold,
                Foreground = Pal.TextWhite,
            },
        };
        btn.Click += (_, _) => vm.ApplyOneTrialJacobianCorrection();

        Grid.SetColumn(txt, 0);
        Grid.SetColumn(measBtn, 1);
        Grid.SetColumn(btn, 2);
        grid.Children.Add(txt);
        grid.Children.Add(measBtn);
        grid.Children.Add(btn);
        return new Border
        {
            Name = "DelemV2_TrialJacobianPanel",
            Background = Pal.CasHintBg,
            BorderBrush = Pal.BorderCasHint,
            BorderThickness = new(1),
            CornerRadius = new(3),
            Padding = new(7, 4),
            Margin = new(0, 3, 0, 0),
            Child = grid,
        };
    }

    public static Border WrapMainWithDock(
        DelemViewportMetrics m,
        Control subnav,
        Control center,
        DelemRight3DAndToolDock dock,
        Control? softkeyCol = null)
    {
        if (dock.Parent is Panel oldP) oldP.Children.Remove(dock);
        else if (dock.Parent is Decorator oldD) oldD.Child = null;
        Grid.SetRow(dock, 0);
        Grid.SetColumn(dock, 0);
        Grid.SetColumnSpan(dock, 1);
        dock.Refresh();

        if (m.IsCompactStack)
        {
            var g = new Grid
            {
                RowDefinitions = new RowDefinitions($"{m.CompactTopDockHeight},*"),
                ColumnDefinitions = softkeyCol is null
                    ? new ColumnDefinitions($"{m.SubnavWidth},*")
                    : new ColumnDefinitions($"{m.SubnavWidth},*,{m.ProgramSoftkeyWidth}"),
            };
            Grid.SetRow(dock, 0);
            Grid.SetColumn(dock, 0);
            Grid.SetColumnSpan(dock, softkeyCol is null ? 2 : 3);
            Grid.SetRow(subnav, 1);
            Grid.SetColumn(subnav, 0);
            Grid.SetRow(center, 1);
            Grid.SetColumn(center, 1);
            g.Children.Add(dock);
            g.Children.Add(subnav);
            g.Children.Add(center);
            if (softkeyCol is not null)
            {
                Grid.SetRow(softkeyCol, 1);
                Grid.SetColumn(softkeyCol, 2);
                g.Children.Add(softkeyCol);
            }
            return new Border { Background = Pal.WorkspaceBg, Child = g };
        }

        double dockW = softkeyCol is null ? m.RightDockWidth : m.RightDockWidth - 48;
        var wide = new Grid
        {
            ColumnDefinitions = softkeyCol is null
                ? new ColumnDefinitions($"{m.SubnavWidth},*,{dockW}")
                : new ColumnDefinitions($"{m.SubnavWidth},*,{m.ProgramSoftkeyWidth},{dockW}"),
        };
        Grid.SetColumn(subnav, 0);
        Grid.SetColumn(center, 1);
        wide.Children.Add(subnav);
        wide.Children.Add(center);
        if (softkeyCol is not null)
        {
            Grid.SetColumn(softkeyCol, 2);
            Grid.SetColumn(dock, 3);
            wide.Children.Add(softkeyCol);
            wide.Children.Add(dock);
        }
        else
        {
            Grid.SetColumn(dock, 2);
            wide.Children.Add(dock);
        }
        return new Border { Background = Pal.WorkspaceBg, Child = wide };
    }

    private static Border WrapTable(Control rows) =>
        new()
        {
            BorderBrush = Pal.BorderSubtle,
            BorderThickness = new(1),
            Background = Pal.WorkspaceBg,
            Child = new ScrollViewer { Content = rows },
        };

    private static Button MakeTableRowBtn(
        string name, string colSpec, string[] cells, IBrush bg, IBrush fg, bool bold, DelemViewportMetrics m, Action onClick)
    {
        var g = DelemV2Widgets.MakeProportionalCells(colSpec, cells, fg, bold, m);
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton, MinHeight = Math.Max(30, m.MinTouchPx - 14),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = bg, BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = g,
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    private static Border MakeStaticRow(string colSpec, string[] cells, DelemViewportMetrics m) =>
        new()
        {
            BorderBrush = Pal.BorderRow,
            BorderThickness = new(0, 0, 0, 1),
            Child = DelemV2Widgets.MakeProportionalCells(colSpec, cells, Pal.TextPrimary, false, m),
        };
}
