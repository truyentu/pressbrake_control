using Avalonia.Controls;
using Avalonia.Input;
using Pressbrake.Hmi.Avalonia.Features.Numerical;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb01Preview2D3DView"/> type identity,
/// shared <see cref="NameScope"/> lookups, Escape handling, and <see cref="IDisposable"/> lifecycle.
/// </summary>
public sealed class Pb01Preview2D3DView : UserControl, IDisposable
{
    private readonly Pb01Preview2D3DSurfaceView _surface;

    public Pb01Preview2D3DView(Pb01Preview2D3DViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb01Preview2D3DRoot";
        Focusable = true;

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new Pb01Preview2D3DSurfaceView(vm, scope);
        Content = _surface;

        KeyDown += (_, e) =>
        {
            if (!e.Handled && e.Key == Key.Escape)
            {
                ViewModel.HandleEscape();
                e.Handled = true;
            }
        };
    }

    public Pb01Preview2D3DViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();

    public void Dispose() => _surface.Dispose();
}
