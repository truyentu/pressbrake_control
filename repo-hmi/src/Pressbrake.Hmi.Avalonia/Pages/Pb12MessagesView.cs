using Avalonia.Controls;
using Avalonia.Input;
using Pressbrake.Hmi.Avalonia.Features.Operations;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb12MessagesView"/> type identity, synchronized
/// dynamic <see cref="NameScope"/> lookups, and Enter/Escape modal key routing.
/// </summary>
public sealed class Pb12MessagesView : UserControl
{
    private readonly Pb12MessagesSurfaceView _surface;

    public Pb12MessagesView(Pb12MessagesViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb12MessagesRoot";
        Focusable = true;

        _surface = new Pb12MessagesSurfaceView(vm, this);
        Content = _surface;

        KeyDown += (_, e) =>
        {
            if (e.Handled) return;
            if (e.Key == Key.Enter && ViewModel.Store.ActivePopup is not null)
            {
                _ = ViewModel.ConfirmPopupAsync();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ViewModel.HandleEscape();
                e.Handled = true;
            }
        };
    }

    public Pb12MessagesViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
