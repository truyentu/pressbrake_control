using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Bending;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb04AttributesView"/> type identity and shared
/// <see cref="NameScope"/> lookups while delegating rendering to <see cref="Pb04AttributesSurfaceView"/>.
/// </summary>
public sealed class Pb04AttributesView : UserControl
{
    private readonly Pb04AttributesSurfaceView _surface;

    public Pb04AttributesView(Pb04AttributesViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb04AttributesRoot";

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new Pb04AttributesSurfaceView(vm, scope);
        Content = _surface;
    }

    public Pb04AttributesViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
