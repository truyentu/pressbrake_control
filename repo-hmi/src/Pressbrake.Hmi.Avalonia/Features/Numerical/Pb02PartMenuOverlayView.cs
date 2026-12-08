using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Numerical;

/// <summary>
/// Contextual Part Menu overlay implementing approved PB02-PART-MENU-B01
/// (layout-vi.png / layout-en.png): 8 rows at x=100, y=244, width=507 over dimmed canvas.
/// </summary>
public sealed class Pb02PartMenuOverlayView : Canvas
{
    private readonly Pb01NumericalViewModel _vm;
    private readonly Button[] _rowButtons;

    public Pb02PartMenuOverlayView(Pb01NumericalViewModel vm, INameScope scope)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        Name = "PartMenuOverlay";
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;
        DesignNameScope.Register(scope, this);

        var dimBtn = new Button
        {
            Theme = IndustrialControlThemes.FlatButton,
            Width = Pal.ContentWidth,
            Height = Pal.ContentHeight,
            Background = Pal.MenuDimVeilBrush,
        };
        dimBtn.Click += (_, _) => _vm.ClosePartMenu();
        SetLeft(dimBtn, Pal.LeftRailWidth);
        SetTop(dimBtn, Pal.TopBarHeight);
        Children.Add(dimBtn);

        var menuStack = new StackPanel
        {
            Width = Pal.PartMenuWidth,
            Orientation = Orientation.Vertical,
            Spacing = 0,
        };

        var items = _vm.PartMenuItems;
        _rowButtons = new Button[items.Count];

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            string capturedId = item.Id;
            MenuRowKind kind = capturedId == "PM06"
                ? MenuRowKind.Close
                : !item.IsEnabled
                    ? MenuRowKind.Deferred
                    : MenuRowKind.Standard;

            var btn = IndustrialModalCard.CreateMenuRow(
                string.Empty,
                kind,
                Pal.PartMenuWidth,
                $"PartMenu_{capturedId}",
                scope,
                () => HandleMenuAction(capturedId));

            if (kind == MenuRowKind.Standard)
            {
                btn.Padding = new Thickness(36, 0, 15, 1);
            }
            else if (kind == MenuRowKind.Close)
            {
                btn.FontSize = 52;
                btn.Padding = new Thickness(129, 0, 0, 6);
            }

            _rowButtons[i] = btn;
            menuStack.Children.Add(btn);
        }

        SetLeft(menuStack, Pal.LeftRailWidth);
        SetTop(menuStack, 244);
        Children.Add(menuStack);
        Refresh();
    }

    public void Refresh()
    {
        IsVisible = _vm.IsPartMenuOpen;
        var loc = _vm.Shell.Localizer;
        var items = _vm.PartMenuItems;

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var btn = _rowButtons[i];
            if (item.Id == "PM06")
            {
                btn.Content = "×";
                continue;
            }

            string label = loc[item.LabelKey];
            btn.Content = label;
            btn.FontSize = label.Length > 23 ? 34d : label.Length > 19 ? 36d : 40d;
        }
    }

    private void HandleMenuAction(string itemId)
    {
        switch (itemId)
        {
            case "PM01": _ = _vm.SavePartAsync(); break;
            case "PM02": _vm.OpenSavePartAs(); break;
            case "PM03": _vm.RequestNewPart(); break;
            case "PM04": _vm.RequestLoadPart(); break;
            case "PM05": _vm.RequestDeletePart(); break;
            case "PM06": _vm.ClosePartMenu(); break;
        }
    }
}
