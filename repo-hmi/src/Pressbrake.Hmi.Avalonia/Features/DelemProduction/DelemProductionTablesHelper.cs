using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemProduction;

/// <summary>
/// Shared sub-navigation rail and proportional tabular workspaces (All bends, Corrections with CAS Hint <c>UP-06</c>,
/// and SMC606-IEC 16-Slot Diagnostics <c>UP-05</c>) for Production Modes (<c>DM05/DM06/DM07</c>).
/// </summary>
public static partial class DelemProductionTablesHelper
{
    private const string AllBendsCols = "0.5*,0.85*,1.05*,0.9*,1.25*,1.05*,0.95*,0.8*,0.85*,1.0*";
    private const string CorrCols = "0.6*,0.95*,1.1*,0.95*,0.95*,1.25*,1.1*";
    private const string DiagCols = "0.55*,0.95*,0.95*,0.95*,0.7*,1.7*,1.3*";

    public static Border BuildSubnavRail(
        DelemShellViewModel vm, string activeSub, (string Key, string LabelKey, string IconKey)[] items)
    {
        var m = vm.Metrics;
        var loc = vm.Localizer;
        var stack = new StackPanel();

        foreach (var (key, lblKey, iconKey) in items)
        {
            bool active = string.Equals(activeSub, key, StringComparison.Ordinal);
            var fg = active ? Pal.TextWhite : Pal.TextPrimary;
            Control inner = m.IsCompactStack
                ? new StackPanel
                {
                    Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        DelemV2Icons.Create(iconKey, 15, fg),
                        new TextBlock
                        {
                            Text = loc[lblKey], FontSize = 10.2, FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                            Foreground = fg, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                            MaxLines = 2,
                        },
                    },
                }
                : new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 7, HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = loc[lblKey], FontSize = m.SmallFontSize + 0.5,
                            FontWeight = active ? FontWeight.Bold : FontWeight.Medium, Foreground = fg,
                        },
                        DelemV2Icons.Create(iconKey, 16, fg),
                    },
                };

            var btn = new Button
            {
                Name = $"DelemV2_Subnav_{key}",
                Theme = IndustrialControlThemes.TileButton,
                MinHeight = m.MinTouchPx,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = m.IsCompactStack ? HorizontalAlignment.Center : HorizontalAlignment.Right,
                Background = active ? Pal.DelemBlue : Pal.SubnavItemBg,
                BorderBrush = Pal.Brush(0xCF, 0xCC, 0xC0),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = m.IsCompactStack ? new Thickness(3, 3) : new Thickness(10, 4),
                Content = inner,
            };
            string cap = key;
            btn.Click += (_, _) => vm.SetSubTab(cap);
            stack.Children.Add(btn);
        }

        return new Border
        {
            Width = m.SubnavWidth,
            Background = Pal.SubnavRailBg,
            BorderBrush = Pal.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = stack },
        };
    }

    public static Control BuildAllBendsTable(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        var loc = vm.Localizer;
        string[] hdrs = ["Bend", loc["auto.angle"], "St / *1*2", loc["auto.force"], "X1 / X2", "R", "Z1 / Z2", "X-Ret", "Corr.α1", "Status"];
        var rows = new StackPanel();
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(AllBendsCols, hdrs, m));

        for (int i = 0; i < vm.Bends.Count; i++)
        {
            int idx = i;
            var r = vm.Bends[i];
            bool active = idx == vm.SelectedBendIndex;
            var bg = active ? Pal.DelemBlue : (r.HasCollision ? Pal.CollisionRowBg : Pal.WorkspaceBg);
            var fg = active ? Pal.TextWhite : (r.HasCollision ? Pal.TextCollisionDark : Pal.TextPrimary);
            string xPair = Math.Abs(r.X1Mm - r.X2Mm) > 0.1
                ? $"{vm.FormatLen(r.X1Mm, "F1")}/{vm.FormatLen(r.X2Mm, "F1")}"
                : vm.FormatLen(r.X1Mm, "F2");
            string retTxt = r.RetractEnabled || r.RetractMm > 0.1 ? $"ON {vm.FormatLen(r.RetractMm, "F0")}" : "OFF";
            string[] cells =
            [
                $"{r.Step} (B{r.OrigCrease})", $"{r.AngleDeg:F1}°", $"S{r.Station} {r.HorizontalMirrorTag}",
                $"{vm.FormatForce(r.ForceKn)} {vm.UnitForce}", xPair, vm.FormatLen(r.R1Mm, "F1"),
                $"{vm.FormatLen(r.Z1Mm, "F0")}/{vm.FormatLen(r.Z2Mm, "F0")}", retTxt, $"{r.CorrA1Deg:F2}°",
                r.HasCollision ? "COLLISION !" : "OK ✓"
            ];
            var btn = MakeTableRowBtn($"DelemV2_AllBendsRow_{i + 1}", AllBendsCols, cells, bg, fg, active || r.HasCollision, m, () => vm.SelectBend(idx));
            rows.Children.Add(btn);
        }
        return WrapTable(rows);
    }

    public static Control BuildCorrectionsTable(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        var loc = vm.Localizer;
        var outer = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        var casBar = BuildCasHintBanner(vm, m, loc);
        casBar.Margin = new Thickness(0, 0, 0, 6);

        string[] hdrs = ["Bend", loc["auto.angle"], "Gen. corr. α", "Corr. α1", "Corr. α2", "Stored CAS", "Corr. X1"];
        var rows = new StackPanel();
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(CorrCols, hdrs, m));
        for (int i = 0; i < vm.Bends.Count; i++)
        {
            int idx = i;
            var r = vm.Bends[i];
            bool active = idx == vm.SelectedBendIndex;
            var bg = active ? Pal.DelemBlue : Pal.WorkspaceBg;
            var fg = active ? Pal.TextWhite : Pal.TextPrimary;
            string storedTag = vm.LatestTrialCorrection is { } tc && idx == vm.SelectedBendIndex
                ? $"Δd={tc.DeltaDepthYMm:+0.000;-0.000}mm"
                : (vm.ActivePartPhysics is { LearnedLotSpringbackDeltaDeg: var l } && Math.Abs(l) > 1e-4
                    ? $"Lot {l:+0.00;-0.00}°"
                    : "Jacobian Ready");
            string[] cells =
            [
                r.Step.ToString(), $"{r.AngleDeg:F2}°", "0.00°", $"{r.CorrA1Deg:F2}°",
                $"{r.CorrA2Deg:F2}°", storedTag, $"{vm.FormatLen(r.CorrXMm, "F2")} {vm.UnitLen}"
            ];
            rows.Children.Add(MakeTableRowBtn($"DelemV2_CorrRow_{i + 1}", CorrCols, cells, bg, fg, active, m, () => vm.SelectBend(idx)));
        }
        var tbl = WrapTable(rows);
        Grid.SetRow(casBar, 0); Grid.SetRow(tbl, 1);
        outer.Children.Add(casBar); outer.Children.Add(tbl);
        return outer;
    }

    public static Control BuildDiagnostics16SlotTable(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        var outer = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        var info = new Border
        {
            Background = Pal.InfoBannerBg, BorderBrush = Pal.BorderInfo, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3), Padding = new Thickness(8, 5), Margin = new Thickness(0, 0, 0, 6),
            Child = new TextBlock
            {
                Text = "SMC606-IEC 16-Slot Bus (UP-05): Loopback Virtual-PLC 60 Hz · BlackboxFlightRecorder=ACTIVE · hardware_authorized=false",
                FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue,
                TextWrapping = TextWrapping.Wrap,
            },
        };

        string[] hdrs = ["Slot", "Axis", $"Actual ({vm.UnitLen})", "Setpoint", "Speed", "PLC State", "Channel"];
        var rows = new StackPanel();
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(DiagCols, hdrs, m));
        foreach (var s in vm.SmcSlots)
        {
            string actTxt = double.TryParse(s.ActualMm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double av)
                ? vm.FormatLen(av, "F2") : s.ActualMm;
            string spTxt = double.TryParse(s.SetpointMm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sv)
                ? vm.FormatLen(sv, "F2") : s.SetpointMm;
            rows.Children.Add(MakeStaticRow(DiagCols, [s.Slot, s.AxisName, actTxt, spTxt, s.SpeedText, s.PlcState, s.BusChannel], m));
        }

        var tbl = WrapTable(rows);
        Grid.SetRow(info, 0); Grid.SetRow(tbl, 1);
        outer.Children.Add(info); outer.Children.Add(tbl);
        return outer;
    }
}
