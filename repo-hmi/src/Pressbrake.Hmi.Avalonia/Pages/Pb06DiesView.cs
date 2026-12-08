using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Tooling;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb06DiesView"/> type identity and shared
/// <see cref="NameScope"/> lookups while delegating rendering to <see cref="Pb06DiesSurfaceView"/>.
/// </summary>
public sealed class Pb06DiesView : UserControl
{
    private readonly Pb06DiesSurfaceView _surface;

    public Pb06DiesView(Pb06DiesViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb06DiesRoot";

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new Pb06DiesSurfaceView(vm, scope);
        Content = _surface;
    }

    public Pb06DiesViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
