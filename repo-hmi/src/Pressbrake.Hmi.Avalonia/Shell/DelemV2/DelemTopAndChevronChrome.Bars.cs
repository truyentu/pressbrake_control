using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PathShape = Avalonia.Controls.Shapes.Path;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

public sealed partial class DelemTopAndChevronChrome
{
    private const string ChevFirstSvg = "M0,0 L92,0 L100,20 L92,40 L0,40 Z";
    private const string ChevMidSvg = "M0,0 L92,0 L100,20 L92,40 L0,40 L8,20 Z";

    private Grid BuildChevronTrack(DelemViewportMetrics m)
    {
        var outer = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var modeBtn = new Button
        {
            Name = "DelemV2_ChevronAllBendsBtn",
            Theme = IndustrialControlThemes.TileButton,
            MinWidth = m.MinTouchPx,
            Height = m.ChevronBarHeight - 8,
            Margin = new(0, 0, 6, 0),
            Background = Pal.DelemBlue,
            CornerRadius = new(2),
            Content = DelemV2Icons.Create("chevron_mode", 18, Pal.TextWhite),
        };
        modeBtn.Click += (_, _) =>
        {
            if (_vm.ActiveMode == "DM05-PROGRAM")
                _vm.SetSubTab(_vm.ProgramSubTab == "all_bends" ? "bend_params" : "all_bends");
            else if (_vm.ActiveMode == "DM04-BEND-SEQ")
                _vm.OpenModal(_vm.ActiveModal == "mosaic" ? null : "mosaic");
            else
                _vm.SetSubTab(_vm.AutoSubTab == "all_bends" ? "main" : "all_bends");
        };

        var track = new UniformGrid { Rows = 1, Columns = _vm.Bends.Count };
        for (int i = 0; i < _vm.Bends.Count; i++)
        {
            int idx = i;
            var b = _vm.Bends[i];
            bool active = idx == _vm.SelectedBendIndex;
            var badge = new Border
            {
                Width = 22, Height = 9, CornerRadius = new(1),
                Background = b.HasCollision ? Pal.StatusCollisionRed : Pal.StatusValidGreen,
                Child = new TextBlock
                {
                    Text = b.HasCollision ? "!" : "✓",
                    FontSize = 7.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
            var num = new TextBlock
            {
                Text = b.Step.ToString(),
                FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
                Foreground = active ? Pal.TextWhite : Pal.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var chevCell = new Grid
            {
                Children =
                {
                    new PathShape
                    {
                        Data = DelemV2Icons.ParseCached(i == 0 ? ChevFirstSvg : ChevMidSvg),
                        Stretch = Stretch.Fill,
                        Fill = active ? Pal.DelemBlue : Pal.ChevronItemBg,
                        Stroke = active ? Pal.DelemDarkBlue : Pal.BorderSubtle,
                        StrokeThickness = 1,
                    },
                    new StackPanel
                    {
                        Spacing = 1, Margin = new(4, 0, 2, 0),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children = { badge, num },
                    },
                },
            };
            var btn = new Button
            {
                Name = $"DelemV2_ChevronStep_{i + 1}",
                Theme = IndustrialControlThemes.TileButton,
                Height = m.ChevronBarHeight - 8,
                Margin = new(1, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                Padding = new(0),
                Content = chevCell,
            };
            btn.Click += (_, _) => _vm.SelectBend(idx);
            track.Children.Add(btn);
        }
        Grid.SetColumn(modeBtn, 0); Grid.SetColumn(track, 1);
        outer.Children.Add(modeBtn); outer.Children.Add(track);
        return outer;
    }

    private StackPanel BuildSubjectTabs(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        (string Key, string Label)[] tabs = _vm.ActiveMode switch
        {
            "DM08-SETTINGS" =>
            [
                ("general", loc["set.general"]), ("materials", loc["set.materials"]),
                ("shop_bdt", loc["set.shop_bdt"]), ("backup", loc["set.backup"]),
                ("program_cfg", loc["set.program_cfg"])
            ],
            "DM09-MACHINE" =>
            [
                ("punches", loc["mac.punches"]), ("dies", loc["mac.dies"]),
                ("frame_3d", loc["mac.frame_3d"]), ("backgauge_3d", loc["mac.backgauge_3d"]),
                ("smc606", loc["mac.smc606"]), ("maintenance", loc["mac.maintenance"])
            ],
            _ =>
            [
                ("alarms", loc["hlp.alarms"]), ("manual", loc["hlp.manual"]), ("sysinfo", loc["hlp.sysinfo"])
            ],
        };
        string cur = _vm.ActiveMode == "DM08-SETTINGS"
            ? _vm.SettingsTab
            : (_vm.ActiveMode == "DM09-MACHINE" ? _vm.MachineTab : _vm.HelpTab);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var (k, lbl) in tabs)
        {
            bool active = k == cur;
            var btn = new Button
            {
                Name = $"DelemV2_SubjTab_{k}",
                Theme = IndustrialControlThemes.TileButton,
                MinHeight = m.ChevronBarHeight - 8,
                Padding = new(m.IsCompactStack ? 9 : 14, 0),
                Background = active ? Pal.DelemBlue : Pal.SubjectTabIdleBg,
                BorderBrush = active ? Pal.DelemDarkBlue : Pal.BorderSubtle,
                BorderThickness = new(1, 1, 1, 0),
                CornerRadius = new(4, 4, 0, 0),
                Content = new TextBlock
                {
                    Text = lbl, FontSize = m.SmallFontSize,
                    FontWeight = active ? FontWeight.Bold : FontWeight.SemiBold,
                    Foreground = active ? Pal.TextWhite : Pal.TextPrimary,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            string captured = k;
            btn.Click += (_, _) => _vm.SetSubTab(captured);
            row.Children.Add(btn);
        }
        return row;
    }

    private static Button MakeHdrBtn(
        string name, string icon, string txt, DelemViewportMetrics m, bool warn, Action click)
    {
        var fg = warn ? Pal.Brush(0xC2, 0x41, 0x0C) : Pal.Brush(0x49, 0x50, 0x57);
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            MinWidth = m.MinTouchPx, Height = m.HeaderHeight - 4, Padding = new(8, 0),
            Background = warn ? Pal.WarnBannerBg : Brushes.Transparent,
            BorderBrush = warn ? Pal.BorderWarn : Brushes.Transparent,
            BorderThickness = new(1), CornerRadius = new(3),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    DelemV2Icons.Create(icon, 16, fg),
                    new TextBlock
                    {
                        Text = txt, FontSize = 11.5,
                        FontWeight = warn ? FontWeight.ExtraBold : FontWeight.SemiBold, Foreground = fg,
                    },
                },
            },
        };
        b.Click += (_, _) => click();
        return b;
    }
}
