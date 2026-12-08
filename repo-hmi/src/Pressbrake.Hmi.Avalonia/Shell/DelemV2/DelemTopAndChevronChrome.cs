using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// <c>DM-SHELL</c> Top Header (<c>DA ● 60S</c>, clock, resolution/PLC badge, <c>⚠ Msg</c>, <c>Calc</c>,
/// <c>Unlocked/Locked</c>), Context Strip, and Horizontal Chevron Bend Bar / Subject Tab Strip.
/// </summary>
public sealed partial class DelemTopAndChevronChrome : StackPanel
{
    private readonly DelemShellViewModel _vm;
    private readonly Border _topHdr, _ctxStrip, _row3Host;

    public DelemTopAndChevronChrome(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_TopChrome";
        _topHdr = new Border { Background = Pal.ChromeTopBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 0, 1) };
        _ctxStrip = new Border { Background = Pal.ContextStripBg };
        _row3Host = new Border();
        Children.Add(_topHdr);
        Children.Add(_ctxStrip);
        Children.Add(_row3Host);
        Refresh();
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;

        _topHdr.Height = m.HeaderHeight;
        _topHdr.Padding = new Thickness(14, 0);
        _topHdr.Child = BuildHeaderGrid(m, loc);

        _ctxStrip.Height = m.ContextStripHeight;
        _ctxStrip.Padding = new Thickness(14, 0);
        _ctxStrip.Child = BuildContextGrid(m, loc);

        if (_vm.ActiveMode is "DM01-PRODUCTS" or "DM02-DRAWING" or "DM03-TOOL-SETUP")
        {
            _row3Host.IsVisible = false;
            _row3Host.Height = 0;
        }
        else if (_vm.ActiveMode is "DM08-SETTINGS" or "DM09-MACHINE" or "DM10-HELP")
        {
            _row3Host.IsVisible = true;
            _row3Host.Height = m.ChevronBarHeight - 2;
            _row3Host.Background = Pal.SubjectTabBarBg;
            _row3Host.BorderBrush = Pal.DelemBlue;
            _row3Host.BorderThickness = new Thickness(0, 0, 0, 2);
            _row3Host.Padding = new Thickness(12, 4, 12, 0);
            _row3Host.Child = BuildSubjectTabs(m, loc);
        }
        else
        {
            _row3Host.IsVisible = true;
            _row3Host.Height = m.ChevronBarHeight;
            _row3Host.Background = Pal.ChevronBarBg;
            _row3Host.BorderBrush = Pal.BorderSubtle;
            _row3Host.BorderThickness = new Thickness(0, 0, 0, 1);
            _row3Host.Padding = new Thickness(10, 0);
            _row3Host.Child = BuildChevronTrack(m);
        }
    }

    private Grid BuildHeaderGrid(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center };

        var wordmark = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        wordmark.Children.Add(new TextBlock { Text = "DA", FontSize = 19, FontWeight = FontWeight.ExtraBold, Foreground = Pal.Brush(0x4A, 0x4D, 0x50) });
        wordmark.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new(4), Background = Pal.DelemRed, VerticalAlignment = VerticalAlignment.Center,
            Margin = new(2, 0) });
        wordmark.Children.Add(new TextBlock { Text = "60S", FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = Pal.DelemRed });
        brand.Children.Add(wordmark);

        brand.Children.Add(new TextBlock
        {
            Text = _vm.ClockHeaderText, FontSize = 10.5, LineHeight = 12, Foreground = Pal.TextSecondary,
            TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        });

        brand.Children.Add(new Border
        {
            Background = Pal.SimPillBg, BorderBrush = Pal.Brush(0xAC, 0xC8, 0xE2), BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(8, 2), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Name = "DelemV2_TierBadgeText",
                Text = $"SMC606 VIRTUAL-PLC · {m.TargetWidth}×{m.TargetHeight}",
                FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue,
            },
        });

        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        int unacked = _vm.UnackedAlarmCount;
        if (unacked > 0 || _vm.ActiveMode is "DM08-SETTINGS" or "DM09-MACHINE" or "DM10-HELP")
        {
            var msgBtn = MakeHdrBtn("DelemV2_HdrAlarmBtn", "alarm_tri", $"{unacked} Msg", m, unacked > 0, () =>
            {
                _vm.SetSubTab("alarms");
                _vm.RequestNavigateMode("DM10-HELP");
            });
            tools.Children.Add(msgBtn);
        }
        tools.Children.Add(MakeHdrBtn("DelemV2_HdrCalcBtn", "calculator", "Calc", m, false,
            () => _vm.OpenKeypad("calc", "Calculator", 0.0, _ => { })));
        tools.Children.Add(MakeHdrBtn("DelemV2_HdrLockBtn", _vm.Keylocked ? "keylocked" : "keylock",
            _vm.Keylocked ? loc["hdr.locked"] : loc["hdr.unlocked"], m, false, _vm.ToggleKeylock));
        tools.Children.Add(MakeHdrBtn("DelemV2_HdrLangBtn", "notes", loc.Language, m, false,
            () => _vm.SetLanguage(loc.IsVi ? "EN" : "VI")));

        Grid.SetColumn(brand, 0); Grid.SetColumn(tools, 2);
        grid.Children.Add(brand); grid.Children.Add(tools);
        return grid;
    }

    private Grid BuildContextGrid(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var prod = _vm.CurrentProduct;
        double.TryParse(prod.ThickMm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double pThick);
        string thickTxt = pThick > 0 ? $"{_vm.FormatLen(pThick, "F2")} {_vm.UnitLen}" : $"{prod.ThickMm} mm";
        if (_vm.ActiveMode is "DM08-SETTINGS" or "DM09-MACHINE" or "DM10-HELP")
        {
            var leftSys = new TextBlock
            {
                Text = $"Machine: Pressbrake-SMC606-3100T · Active Product: {prod.Id} ({thickTxt})",
                FontSize = m.BaseFontSize - 0.5, FontWeight = FontWeight.SemiBold, Foreground = Pal.TextWhite,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var safePill = new Border
            {
                Background = Pal.SafeLockPillBg, CornerRadius = new(3), Padding = new(8, 2), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Name = "DelemV2_SafeLockBadge", Text = loc["ctx.safeLock"], FontSize = 11, FontWeight = FontWeight.Bold,
                    Foreground = Pal.TextSafeLockLight },
            };
            Grid.SetColumn(leftSys, 0); Grid.SetColumn(safePill, 1);
            grid.Children.Add(leftSys); grid.Children.Add(safePill);
            return grid;
        }

        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock
        {
            Text = $"{loc["ctx.product"]}: {prod.Id} — {prod.Desc} — {thickTxt}",
            FontSize = m.BaseFontSize - 0.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        });
        left.Children.Add(new TextBlock
        {
            Text = $"{loc["ctx.prefR"]}: {_vm.FormatLen(0.10, "F2")} {_vm.UnitLen}",
            FontSize = m.SmallFontSize, Foreground = Pal.TextWhite, VerticalAlignment = VerticalAlignment.Center,
        });
        left.Children.Add(new Border
        {
            Background = _vm.CollisionResolved ? Pal.StatusValidGreen : Pal.Brush(0x99, 0x1B, 0x1B),
            CornerRadius = new(3), Padding = new(7, 1), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = _vm.CollisionResolved
                    ? (loc.IsVi ? $"Chuỗi chấn: {_vm.Bends.Count}/{_vm.Bends.Count} hợp lệ ✓" : $"Sequence: {_vm.Bends.Count}/{_vm.Bends.Count} Collision-Free ✓")
                    : (_vm.FoilSim.HasImportedRealStep
                        ? (loc.IsVi
                            ? $"⚠ Va chạm bước {_vm.Bends.FirstOrDefault(b => b.HasCollision)?.Step ?? 1} · R_in: {_vm.FormatLen(_vm.ActiveDrawingInnerRadiusMm, "F2")} {_vm.UnitLen}"
                            : $"⚠ Collision Step {_vm.Bends.FirstOrDefault(b => b.HasCollision)?.Step ?? 1} · R_in: {_vm.FormatLen(_vm.ActiveDrawingInnerRadiusMm, "F2")} {_vm.UnitLen}")
                        : $"{loc["ctx.compR"]}: {_vm.FormatLen(2.76, "F2")} {_vm.UnitLen}"),
                FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite,
            },
        });
        var right = new TextBlock
        {
            Text = $"{loc["ctx.cycle"]}: {_vm.EffectiveCycleTimeSec:F1} sec", FontSize = m.SmallFontSize, Foreground = Pal.TextWhite, VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(left, 0); Grid.SetColumn(right, 1);
        grid.Children.Add(left); grid.Children.Add(right);
        return grid;
    }
}
