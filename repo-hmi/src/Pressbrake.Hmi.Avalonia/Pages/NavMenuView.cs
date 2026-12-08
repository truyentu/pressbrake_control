using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Navigation;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="NavMenuView"/> type identity and shared
/// <see cref="NameScope"/> lookups while delegating rendering to <see cref="NavMenuSurfaceView"/>.
/// </summary>
public sealed class NavMenuView : UserControl
{
    private readonly NavMenuSurfaceView _surface;

    public NavMenuView(NavMenuViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "NavMenuRoot";

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new NavMenuSurfaceView(vm, scope);
        Content = _surface;
    }

    public NavMenuViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
