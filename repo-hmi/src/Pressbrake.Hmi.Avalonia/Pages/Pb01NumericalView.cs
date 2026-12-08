using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Numerical;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb01NumericalView"/> type identity and shared
/// <see cref="NameScope"/> lookups while delegating rendering to <see cref="Pb01SurfaceView"/>.
/// </summary>
public sealed class Pb01NumericalView : UserControl
{
    private readonly Pb01SurfaceView _surface;

    public Pb01NumericalView(Pb01NumericalViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb01NumericalRoot";

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new Pb01SurfaceView(vm, scope);
        Content = _surface;
    }

    public Pb01NumericalViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
