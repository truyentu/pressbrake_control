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
/// <c>DM-SHELL</c> Non-Occluding Delem Dark-Navy (<c>#0E436B</c>) Desktop Calculator &amp; Numeric Keypad
/// (<c>SH-F04</c>) anchored bottom-left so the right 3D Simulation Dock remains 100% visible,
/// plus Dirty-Navigation confirmation modal (<c>SH-N01</c>).
/// </summary>
public sealed class DelemFloatingKeypadDrawer : Grid
{
    private static readonly string[] KeyRows =
    [
        "M+", "M-", "Mr", "Mc", "7", "8", "9",
        "%", "√", "x²", "÷", "4", "5", "6",
        "(", ")", "−", "×", "1", "2", "3",
        "C", "BS", "+", "±", "0", ".", "CANCEL",
    ];

    private readonly DelemShellViewModel _vm;

    public DelemFloatingKeypadDrawer(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_KeypadHost";
        IsHitTestVisible = false;
        Refresh();
    }

    public void Refresh()
    {
        Children.Clear();
        bool showDirty = _vm.PendingTargetMode is not null;
        bool showKp = _vm.IsKeypadOpen;
        IsVisible = showDirty || showKp;
        IsHitTestVisible = showDirty || showKp;
        if (!IsVisible) return;

        var m = _vm.Metrics;
        var loc = _vm.Localizer;

        if (showKp)
        {
            double leftOffset = _vm.ActiveMode is "DM05-PROGRAM" or "DM06-AUTO" or "DM07-MANUAL" ? m.SubnavWidth + 12 : 24;
            double drawerW = m.IsCompactStack ? 456 : 500;
            var card = new Border
            {
                Name = "DelemV2_KeypadDrawer",
                Width = drawerW,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(leftOffset, 0, 0, m.BottomBarHeight + 8),
                Background = Pal.KeypadBg,
                BorderBrush = Pal.Brush(0x08, 0x2B, 0x47),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12, 10),
            };

            var root = new StackPanel { Spacing = 6 };
            var hdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var ttl = new TextBlock
            {
                Text = $"{loc["kp.title"]} — {_vm.KeypadLabel}",
                FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = Pal.Brush(0xBA, 0xE6, 0xFD),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var esc = new TextBlock { Text = "Esc = " + loc["kp.cancel"], FontSize = 11, Foreground = Pal.Brush(0xBA, 0xE6, 0xFD) };
            Grid.SetColumn(ttl, 0); Grid.SetColumn(esc, 1);
            hdr.Children.Add(ttl); hdr.Children.Add(esc);
            root.Children.Add(hdr);

            root.Children.Add(new Border
            {
                Height = 36, Background = Pal.TextWhite, CornerRadius = new CornerRadius(2), Padding = new Thickness(10, 0),
                Child = new TextBlock
                {
                    Name = "DelemV2_KeypadDisplay",
                    Text = _vm.KeypadBuffer, FontSize = 19, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary,
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                },
            });

            var grid = new UniformGrid { Rows = 4, Columns = 7 };
            foreach (string key in KeyRows)
            {
                bool isCancel = key == "CANCEL";
                string label = isCancel ? loc["kp.cancel"] : (key == "BS" ? "⌫" : key);
                var btn = new Button
                {
                    Name = $"DelemV2_KpBtn_{key}",
                    Theme = IndustrialControlThemes.TileButton,
                    MinHeight = Math.Max(38, m.MinTouchPx - 6),
                    Margin = new Thickness(2),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = isCancel ? Pal.DelemRed : Pal.KeypadBtnBg,
                    Foreground = isCancel ? Pal.TextWhite : Pal.TextPrimary,
                    CornerRadius = new CornerRadius(2),
                    Content = new TextBlock
                    {
                        Text = label, FontSize = 13, FontWeight = FontWeight.Bold,
                        Foreground = isCancel ? Pal.TextWhite : Pal.TextPrimary,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    },
                };
                string tok = key;
                btn.Click += (_, _) => { if (isCancel) _vm.CancelKeypad(); else _vm.InputKeypadToken(tok); };
                grid.Children.Add(btn);
            }
            root.Children.Add(grid);

            var enterBtn = new Button
            {
                Name = "DelemV2_KeypadEnterBtn",
                Theme = IndustrialControlThemes.TileButton,
                MinWidth = 148, MinHeight = Math.Max(40, m.MinTouchPx - 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Pal.StatusValidGreen, CornerRadius = new CornerRadius(2), Padding = new Thickness(16, 0),
                Content = new TextBlock
                {
                    Text = loc["kp.confirm"], FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
            enterBtn.Click += (_, _) => _vm.CommitKeypad();
            root.Children.Add(enterBtn);

            card.Child = root;
            Children.Add(card);
        }

        if (showDirty)
        {
            var backdrop = new Border
            {
                Name = "DelemV2_DirtyNavModal",
                Background = Pal.ModalBackdropBg,
                Child = new Border
                {
                    Width = 440, Padding = new Thickness(18), CornerRadius = new CornerRadius(4),
                    Background = Pal.ModalSurfaceBg, BorderBrush = Pal.DelemDarkBlue, BorderThickness = new Thickness(2),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Child = new StackPanel
                    {
                        Spacing = 14,
                        Children =
                        {
                            new TextBlock { Text = loc["dirty.title"], FontSize = 16, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary },
                            new StackPanel
                            {
                                Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right,
                                Children =
                                {
                                    DelemV2Widgets.MakeSoftkey("DelemV2_DirtyStayBtn", loc["dirty.stay"], m, _vm.StayOnCurrentMode, SoftkeyTone.Secondary),
                                    DelemV2Widgets.MakeSoftkey("DelemV2_DirtyDiscardBtn", loc["dirty.discard"], m, _vm.ConfirmDiscardAndNavigate, SoftkeyTone.Danger),
                                },
                            },
                        },
                    },
                },
            };
            Children.Add(backdrop);
        }
    }
}
