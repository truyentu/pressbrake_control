using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// <c>DM-SHELL</c> 10-Mode Bottom Global Navigation Bar (<c>SH-F01</c>) with distinct SVG icons,
/// active <c>#2B689C</c> underline, and Cycle <c>STOP</c> / safety-interlocked <c>START</c> controls.
/// </summary>
public sealed class DelemBottomModeBar : Border
{
    private static readonly (string ModeId, string ShortKey, string IconKey)[] Modes =
    [
        ("DM01-PRODUCTS", "mode.DM01", "products"),
        ("DM02-DRAWING", "mode.DM02", "drawing"),
        ("DM03-TOOL-SETUP", "mode.DM03", "tool_setup"),
        ("DM04-BEND-SEQ", "mode.DM04", "bend_seq"),
        ("DM05-PROGRAM", "mode.DM05", "program"),
        ("DM06-AUTO", "mode.DM06", "auto"),
        ("DM07-MANUAL", "mode.DM07", "manual"),
        ("DM08-SETTINGS", "mode.DM08", "settings"),
        ("DM09-MACHINE", "mode.DM09", "machine"),
        ("DM10-HELP", "mode.DM10", "help"),
    ];

    private readonly DelemShellViewModel _vm;

    public DelemBottomModeBar(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_BottomModeBar";
        Background = Pal.BottomBarBg;
        BorderBrush = Pal.BorderSubtle;
        BorderThickness = new Thickness(0, 1, 0, 0);
        Padding = new Thickness(6, 0);
        Refresh();
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        Height = m.BottomBarHeight;

        bool showHwSim = _vm.ActiveMode is "DM05-PROGRAM" or "DM06-AUTO" or "DM07-MANUAL";
        var outer = new Grid
        {
            ColumnDefinitions = showHwSim ? new ColumnDefinitions("*,Auto") : new ColumnDefinitions("*"),
        };

        var tabGrid = new UniformGrid { Rows = 1, Columns = 10 };
        foreach (var (modeId, labelKey, iconKey) in Modes)
        {
            bool active = string.Equals(_vm.ActiveMode, modeId, StringComparison.Ordinal);
            var fg = active ? Pal.DelemDarkBlue : Pal.Brush(0x4F, 0x52, 0x4C);
            var cell = new Grid();
            var stack = new StackPanel
            {
                Spacing = 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    DelemV2Icons.Create(iconKey, m.IsCompactStack ? 20 : 23, fg, active ? 2.0 : 1.7),
                    new TextBlock
                    {
                        Text = loc[labelKey],
                        FontFamily = Pal.UiFont,
                        FontSize = Math.Max(10.0, m.SmallFontSize - 0.5),
                        FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                        Foreground = fg,
                        TextAlignment = TextAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    },
                },
            };
            cell.Children.Add(stack);
            if (active)
            {
                cell.Children.Add(new Border
                {
                    Height = 3,
                    Background = Pal.DelemBlue,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(12, 0),
                });
            }

            var btn = new Button
            {
                Name = $"DelemV2_ModeTab_{modeId.Replace('-', '_')}",
                Theme = IndustrialControlThemes.TileButton,
                MinHeight = m.MinTouchPx,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Background = active ? Pal.ActiveModeTintBg : Brushes.Transparent,
                Padding = new Thickness(2),
                Content = cell,
            };
            string target = modeId;
            btn.Click += (_, _) => _vm.RequestNavigateMode(target);
            tabGrid.Children.Add(btn);
        }

        Grid.SetColumn(tabGrid, 0);
        outer.Children.Add(tabGrid);

        if (showHwSim)
        {
            var hwBox = new Border
            {
                BorderBrush = Pal.BorderSubtle,
                BorderThickness = new Thickness(1, 0, 0, 0),
                Padding = new Thickness(8, 0, 2, 0),
                Margin = new Thickness(4, 0, 0, 0),
            };
            var hwRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var stopBtn = MakeCycleBtn("DelemV2_StopBtn", "STOP", Pal.DelemRed, true, m, _vm.TriggerStop);
            var startBtn = MakeCycleBtn("DelemV2_StartBtn", "START", Pal.StatusValidGreen, _vm.IsStartPermitted, m, _vm.TriggerStartCycle);
            hwRow.Children.Add(stopBtn);
            hwRow.Children.Add(startBtn);
            hwBox.Child = hwRow;
            Grid.SetColumn(hwBox, 1);
            outer.Children.Add(hwBox);
        }

        Child = outer;
    }

    private static Button MakeCycleBtn(string name, string label, IBrush bg, bool enabled, DelemViewportMetrics m, Action onClick)
    {
        var btn = new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.TileButton,
            MinWidth = m.MinTouchPx + 8,
            MinHeight = Math.Max(44, m.BottomBarHeight - 18),
            Padding = new Thickness(12, 0),
            CornerRadius = new CornerRadius(4),
            Background = bg,
            Foreground = Pal.TextWhite,
            Opacity = enabled ? 1.0 : 0.42,
            IsEnabled = enabled,
            Content = new TextBlock
            {
                Text = label,
                FontFamily = Pal.UiFont,
                FontSize = 12,
                FontWeight = FontWeight.ExtraBold,
                Foreground = Pal.TextWhite,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            },
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }
}
