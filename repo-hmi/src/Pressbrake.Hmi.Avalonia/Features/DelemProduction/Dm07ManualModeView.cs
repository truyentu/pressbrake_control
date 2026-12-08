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

/// <summary>
/// <c>DM07-MANUAL</c> (<c>B01</c>): Independent Single-Bend Setup, Reference-Locked Y/X Readouts,
/// Giant-Readout Axis Positioning (<c>-1.0/-0.1/+0.1/+1.0 mm</c>), and SMC606 Safety Gate
/// (<c>hardware_authorized=false</c>).
/// </summary>
public sealed class Dm07ManualModeView : UserControl
{
    private static readonly (string Key, string LabelKey, string IconKey)[] SubTabs =
    [
        ("main", "sub.main", "tab_main"),
        ("manual_pos", "sub.manual_pos", "tab_manual_pos"),
        ("corrections", "sub.corrections", "tab_corrections"),
        ("diagnostics", "sub.diagnostics", "tab_diagnostics"),
    ];

    private readonly DelemShellViewModel _vm;
    private readonly DelemRight3DAndToolDock _dock;

    public Dm07ManualModeView(DelemShellViewModel vm, DelemRight3DAndToolDock dock)
    {
        _vm = vm;
        _dock = dock;
        Name = "DelemV2_Dm07ManualView";
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;

        var subnav = DelemProductionTablesHelper.BuildSubnavRail(_vm, _vm.ManualSubTab, SubTabs);
        Control inner = _vm.ManualSubTab switch
        {
            "manual_pos" => BuildJogWorkspace(_vm),
            "corrections" => DelemProductionTablesHelper.BuildCorrectionsTable(_vm),
            "diagnostics" => DelemProductionTablesHelper.BuildDiagnostics16SlotTable(_vm),
            _ => BuildManualMain(m, loc),
        };

        var center = new Border
        {
            Padding = m.IsCompactStack ? new Thickness(10, 4) : new Thickness(14, 8),
            Child = inner,
        };
        Content = DelemProductionTablesHelper.WrapMainWithDock(m, subnav, center, _dock);
    }

    private Control BuildManualMain(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var b = _vm.CurrentBend;
        var stack = new StackPanel { Spacing = m.IsCompactStack ? 4 : 8 };
        if (Dm05PhysicsPanelHelper.BuildInterlockBanner(_vm, m, loc) is { } physBanner)
            stack.Children.Add(physBanner);

        var readout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*") };
        var yItem = Dm06AutoModeView.MakeReadoutItem("Y =", _vm.FormatLen(_vm.ManualY, "F2"), refLocked: true, m);
        var tgtTb = new TextBlock
        {
            Text = $"→ {_vm.FormatLen(_vm.ManualTargetY, "F2")} {_vm.UnitLen}   MANUAL",
            FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 20, 0),
        };
        var xItem = Dm06AutoModeView.MakeReadoutItem("X =", _vm.FormatLen(_vm.ManualX1, "F2"), refLocked: true, m);
        Grid.SetColumn(yItem, 0); Grid.SetColumn(tgtTb, 1); Grid.SetColumn(xItem, 2);
        readout.Children.Add(yItem); readout.Children.Add(tgtTb); readout.Children.Add(xItem);
        stack.Children.Add(new Border { BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(4, 2, 4, 6), Child = readout });
        stack.Children.Add(Dm05PhysicsPanelHelper.BuildSixPhaseStrip(_vm, m, loc));

        var cols = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,*") };
        var colL = new StackPanel();
        colL.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.bendHdr"], m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.method"], loc["auto.airBend"], "", false, false, m));
        double manLenMm = _vm.CurrentStepPhysics is not null ? b.LenMm : 1500.0;
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ManRowLen", loc["auto.bendLen"], _vm.FormatLen(manLenMm), _vm.UnitLen, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ManRowAngle", loc["auto.angle"], $"{b.AngleDeg:F2}", "°", true,
            false, m, () => _vm.OpenKeypad("angle", loc["auto.angle"], b.AngleDeg, v => _vm.UpdateStepGeometry(newAngleDeg: v))));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, "Corr. α1", $"{b.CorrA1Deg:F2}", "°", false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, "Y-axis Target", _vm.FormatLen(_vm.ManualTargetY, "F2"), _vm.UnitLen, false, false, m));
        string manForce = _vm.CurrentStepPhysics is { } csp
            ? $"{_vm.FormatForce(csp.ForceBdcKn)} / {_vm.FormatForce(csp.ForcePeakStrokeKn)}"
            : _vm.FormatForce(b.ForceKn);
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ManRowForce", loc["auto.force"], manForce, _vm.UnitForce, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.opening"], _vm.FormatLen(b.OpeningMm), _vm.UnitLen, false, false, m));

        var colR = new StackPanel();
        colR.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.toolsHdr"], m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.punch"], string.IsNullOrWhiteSpace(b.PunchLabel) ? "Delem 05 H170-A28-R10" : b.PunchLabel!, "", false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.die"], string.IsNullOrWhiteSpace(b.DieLabel) ? "Delem 04 H120-A30-V124" : b.DieLabel!, "", false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.crown"], _vm.FormatLen(_vm.CrowningMm, "F3"), _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemProductionTablesHelper.BuildCasHintBanner(_vm, m, loc));
        colR.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.auxHdr"], m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, "X1-axis", _vm.FormatLen(_vm.ManualX1, "F2"), _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.retract"], _vm.FormatLen(b.RetractMm, "F2"), _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.speed"], "100", "%", false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, "X2-axis", _vm.FormatLen(_vm.ManualX2, "F2"), _vm.UnitLen, false, false, m));

        Grid.SetColumn(colL, 0); Grid.SetColumn(colR, 2);
        cols.Children.Add(colL); cols.Children.Add(colR);
        stack.Children.Add(cols);
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Padding = new(0, 0, 6, 0), Content = stack };
    }

    public static Control BuildJogWorkspace(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        var loc = vm.Localizer;
        var stack = new StackPanel { Spacing = 6 };

        stack.Children.Add(new Border
        {
            Name = "DelemV2_ManualSafetyBanner",
            Background = Pal.WarnBannerBg, BorderBrush = Pal.BorderWarn, BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(8, 5),
            Child = new TextBlock
            {
                Text = loc["man.safety"], FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
                Foreground = Pal.TextWarnDark, TextTrimming = TextTrimming.CharacterEllipsis,
            },
        });

        (string Axis, double Cur, double Tgt)[] axes =
        [
            ("Y-axis", vm.ManualY, vm.ManualTargetY),
            ("X1-axis", vm.ManualX1, 250.00),
            ("X2-axis", vm.ManualX2, 250.00),
            ("R1-axis", vm.ManualR1, 12.00),
            ("R2-axis", vm.ManualR2, 12.00),
        ];

        foreach (var (ax, cur, tgt) in axes)
        {
            bool active = vm.ActiveJogAxis == ax;
            var fg = active ? Pal.TextWhite : Pal.TextPrimary;
            var numFg = active ? Pal.TextWhite : Pal.DelemDarkBlue;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("96,*,Auto,*,Auto") };

            var selectBtn = new Button
            {
                Name = $"DelemV2_JogSelect_{ax.Replace('-', '_')}",
                Theme = IndustrialControlThemes.TileButton,
                MinHeight = m.MinTouchPx - 6, Background = Brushes.Transparent, Padding = new(4, 0),
                Content = new TextBlock { Text = ax, FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center },
            };
            string capAx = ax;
            selectBtn.Click += (_, _) => { vm.ActiveJogAxis = capAx; vm.RaiseChanged(); };

            var curTb = new TextBlock { Text = vm.FormatLen(cur, "F2"), FontSize = m.ReadoutFontSize * 0.78, FontWeight = FontWeight.Bold, Foreground = numFg,
                VerticalAlignment = VerticalAlignment.Center };
            var arrTb = new TextBlock { Text = "→", FontSize = m.BaseFontSize, Foreground = fg, VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0) };
            var tgtTb = new TextBlock { Text = vm.FormatLen(tgt, "F2"), FontSize = m.ReadoutFontSize * 0.78, FontWeight = FontWeight.Bold, Foreground = numFg,
                VerticalAlignment = VerticalAlignment.Center };

            var stepPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            double unitFactor = vm.UnitLen == "inch" ? 2.54 : 1.0; // +/-0.10 or +/-0.01 in when inch, +/-1.0 or +/-0.1 mm when mm
            foreach (double d in new[] { -1.0, -0.1, 0.1, 1.0 })
            {
                double deltaMm = d * unitFactor;
                string stepTxt = vm.UnitLen == "inch"
                    ? (d > 0 ? $"+{d * 0.1:0.00}" : $"{d * 0.1:0.00}")
                    : (d > 0 ? $"+{d:0.0}" : $"{d:0.0}");
                var jb = new Button
                {
                    Name = $"DelemV2_JogBtn_{ax.Replace('-', '_')}_{(d > 0 ? "P" : "M")}{Math.Abs(d):0_0}",
                    Theme = IndustrialControlThemes.TileButton,
                    MinWidth = m.MinTouchPx, MinHeight = Math.Max(38, m.MinTouchPx - 8),
                    Background = Pal.DelemBlue, CornerRadius = new(2), Padding = new(6, 0),
                    Content = new TextBlock { Text = stepTxt, FontSize = 11.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                };
                jb.Click += (_, _) => { vm.ActiveJogAxis = capAx; vm.JogSelectedAxis(deltaMm); };
                stepPanel.Children.Add(jb);
            }

            Grid.SetColumn(selectBtn, 0); Grid.SetColumn(curTb, 1); Grid.SetColumn(arrTb, 2); Grid.SetColumn(tgtTb, 3); Grid.SetColumn(stepPanel, 4);
            row.Children.Add(selectBtn); row.Children.Add(curTb); row.Children.Add(arrTb); row.Children.Add(tgtTb); row.Children.Add(stepPanel);

            stack.Children.Add(new Border
            {
                Background = active ? Pal.JogActiveSlate : Pal.SettingBarBg,
                BorderBrush = active ? Pal.DelemBlue : Pal.Brush(0xCF, 0xD6, 0xDE),
                BorderThickness = new(1), CornerRadius = new(3), Padding = new(10, 4), Child = row,
            });
        }
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = stack };
    }
}
