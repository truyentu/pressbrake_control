using Avalonia.Controls;
using Avalonia.Input;
using Pressbrake.Hmi.Avalonia.Features.Operations;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb10StatusView"/> type identity, synchronized
/// dynamic <see cref="NameScope"/> lookups, and Escape key handling for axis detail dismissal.
/// </summary>
public sealed class Pb10StatusView : UserControl
{
    private readonly Pb10StatusSurfaceView _surface;

    public Pb10StatusView(Pb10StatusViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb10StatusRoot";
        Focusable = true;

        _surface = new Pb10StatusSurfaceView(vm, this);
        Content = _surface;

        KeyDown += (_, e) =>
        {
            if (!e.Handled && e.Key == Key.Escape && ViewModel.SelectedAxisDetail is not null)
            {
                ViewModel.CloseAxisDetail();
                e.Handled = true;
            }
        };
    }

    public Pb10StatusViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
