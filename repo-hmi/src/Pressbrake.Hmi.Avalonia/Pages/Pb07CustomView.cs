using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Materials;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb07CustomView"/> type identity and shared
/// <see cref="NameScope"/> lookups while delegating rendering to <see cref="Pb07CustomSurfaceView"/>.
/// </summary>
public sealed class Pb07CustomView : UserControl
{
    private readonly Pb07CustomSurfaceView _surface;

    public Pb07CustomView(Pb07CustomViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb07CustomRoot";

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new Pb07CustomSurfaceView(vm, scope);
        Content = _surface;
    }

    public Pb07CustomViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
