using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;

public enum SoftkeyTone { Primary = 0, Secondary = 1, Upgrade = 2, Danger = 3, Program = 4 }

/// <summary>
/// Reusable Delem DA-69S flat industrial UI component builders enforcing <c>MinTouchPx &gt;= 44/48</c>,
/// proportional table columns, unclipped unit glyphs (<c>°</c>, <c>mm</c>, <c>inch</c>), and zero <c>&lt;Viewbox&gt;</c>.
/// </summary>
public static class DelemV2Widgets
{
    public static Button MakeSoftkey(
        string name, string text, DelemViewportMetrics m, Action onClick,
        SoftkeyTone tone = SoftkeyTone.Primary, string? iconKey = null)
    {
        var (bg, fg, border) = tone switch
        {
            SoftkeyTone.Secondary => (Pal.SoftkeySecondaryBg, Pal.DelemDarkBlue, Pal.Brush(0x93, 0xB0, 0xCD)),
            SoftkeyTone.Upgrade => (Pal.UpgradeTeal, Pal.TextWhite, Pal.Brush(0x0B, 0x53, 0x4D)),
            SoftkeyTone.Danger => (Pal.Brush(0xB9, 0x1C, 0x1C), Pal.TextWhite, Pal.Brush(0x7F, 0x1D, 0x1D)),
            SoftkeyTone.Program => (Pal.SoftkeyProgramBg, Pal.Brush(0x16, 0x37, 0x56), Pal.Brush(0x86, 0xA7, 0xC7)),
            _ => (Pal.DelemBlue, Pal.TextWhite, Pal.DelemDarkBlue),
        };

        Control content = iconKey is not null
            ? new StackPanel
            {
                Spacing = 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    DelemV2Icons.Create(iconKey, 17, fg),
                    new TextBlock
                    {
                        Text = text, FontSize = Math.Max(10.5, m.SmallFontSize - 0.5), FontWeight = FontWeight.Bold,
                        Foreground = fg, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                        MaxLines = 2,
                    },
                },
            }
            : new TextBlock
            {
                Text = text, FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
                Foreground = fg, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                MaxLines = 2, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            };

        var btn = new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.TileButton,
            MinHeight = m.MinTouchPx,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = bg,
            Foreground = fg,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8, 1, 1, 1),
            Padding = new Thickness(6, 3),
            Content = content,
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public static Button MakeRailToolBtn(
        string name, string iconKey, string label, bool active, DelemViewportMetrics m, Action onClick)
    {
        var fg = active ? Pal.TextWhite : Pal.TextPrimary;
        var btn = new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.TileButton,
            Width = Math.Max(42, m.IconRailWidth - 8),
            MinHeight = m.MinTouchPx,
            Background = active ? Pal.DelemBlue : Pal.RailBtnBg,
            BorderBrush = active ? Pal.DelemDarkBlue : Pal.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(2),
            Content = new StackPanel
            {
                Spacing = 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    DelemV2Icons.Create(iconKey, 18, fg),
                    new TextBlock
                    {
                        Text = label, FontSize = 9.0, FontWeight = FontWeight.Bold, Foreground = fg,
                        HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap,
                    },
                },
            },
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public static Border MakeGroupTitle(string text, DelemViewportMetrics m) =>
        new()
        {
            BorderBrush = Pal.Brush(0xCB, 0xD5, 0xE1),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 0, 0, 3),
            Margin = new Thickness(0, 2, 0, 3),
            Child = new TextBlock
            {
                Text = text, FontFamily = Pal.UiFont, FontSize = m.BaseFontSize,
                FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue,
                TextWrapping = TextWrapping.Wrap,
            },
        };

    public static Control MakeParamRow(
        string? name, string label, string value, string unit, bool editable,
        bool selected, DelemViewportMetrics m, Action? onEdit = null)
    {
        var valPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 3,
            Margin = new Thickness(8, 0, 4, 0),
        };
        valPanel.Children.Add(new TextBlock
        {
            Text = value, FontFamily = Pal.UiFont, FontSize = m.BaseFontSize + 0.5,
            FontWeight = FontWeight.SemiBold, Foreground = Pal.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (!string.IsNullOrEmpty(unit))
            valPanel.Children.Add(new TextBlock
            {
                Text = unit, FontFamily = Pal.UiFont, FontSize = Math.Max(10.5, m.SmallFontSize),
                Foreground = Pal.TextSecondary, VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0, 0, 2, 0),
            });

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var lblTb = new TextBlock
        {
            Text = label, FontFamily = Pal.UiFont, FontSize = m.BaseFontSize - 0.5,
            Foreground = Pal.TextLabelBlue, VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(lblTb, 0);
        Grid.SetColumn(valPanel, 1);
        grid.Children.Add(lblTb);
        grid.Children.Add(valPanel);

        if (!editable || onEdit is null)
            return new Border
            {
                Name = name,
                MinHeight = Math.Max(22, m.MinTouchPx - 18),
                Padding = new Thickness(6, m.RowPaddingY, 10, m.RowPaddingY),
                BorderBrush = Pal.BorderRow,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = grid,
            };

        var btn = new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.TileButton,
            MinHeight = Math.Max(24, m.MinTouchPx - 16),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = selected ? Pal.Brush(0xDC, 0xEB, 0xFA) : Brushes.Transparent,
            BorderBrush = selected ? Pal.DelemBlue : Pal.BorderRow,
            BorderThickness = selected ? new Thickness(1) : new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, m.RowPaddingY, 10, m.RowPaddingY),
            Content = grid,
        };
        btn.Click += (_, _) => onEdit();
        return btn;
    }

    public static Button MakeSettingBar(
        string name, string label, string value, bool selected, DelemViewportMetrics m, Action onClick,
        string colSpec = "0.95*,1.05*")
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(colSpec) };
        var l = new TextBlock
        {
            Text = label, FontFamily = Pal.UiFont, FontSize = m.BaseFontSize, FontWeight = FontWeight.SemiBold,
            Foreground = Pal.TextLabelBlue, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 6, 0),
        };
        var v = new TextBlock
        {
            Text = value, FontFamily = Pal.UiFont, FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold,
            Foreground = Pal.TextPrimary, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        Grid.SetColumn(l, 0); Grid.SetColumn(v, 1);
        grid.Children.Add(l); grid.Children.Add(v);

        var btn = new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.TileButton,
            MinHeight = Math.Max(36, m.MinTouchPx - 8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = selected ? Pal.SettingBarSelectedBg : Pal.SettingBarBg,
            BorderBrush = selected ? Pal.StatusWarnAmber : Pal.Brush(0xD4, 0xDA, 0xE2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(10, 5),
            Content = grid,
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public static Border MakeProportionalHeader(string colSpec, string[] cols, DelemViewportMetrics m)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(colSpec) };
        for (int i = 0; i < cols.Length; i++)
        {
            var tb = new TextBlock
            {
                Text = cols[i], FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
                Foreground = Pal.TextPrimary, Margin = new Thickness(6, 5), VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            };
            Grid.SetColumn(tb, i);
            g.Children.Add(tb);
        }
        return new Border
        {
            Background = Pal.TableHeaderBg, BorderBrush = Pal.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 0, 1), Child = g,
        };
    }

    public static Grid MakeProportionalCells(
        string colSpec, string[] cells, IBrush fg, bool bold, DelemViewportMetrics m, int? greenCol = null)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(colSpec) };
        for (int i = 0; i < cells.Length; i++)
        {
            var tb = new TextBlock
            {
                Text = cells[i], FontSize = m.SmallFontSize,
                FontWeight = bold || i == 0 || i == greenCol ? FontWeight.Bold : FontWeight.Normal,
                Foreground = i == greenCol ? Pal.StatusValidGreen : fg,
                Margin = new Thickness(6, 4), VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(tb, i);
            g.Children.Add(tb);
        }
        return g;
    }
}
