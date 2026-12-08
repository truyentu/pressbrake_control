using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Materials;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb07MaterialsView"/> type identity and synchronized
/// <see cref="NameScope"/> lookups while delegating rendering to <see cref="Pb07MaterialsSurfaceView"/>.
/// </summary>
public sealed class Pb07MaterialsView : UserControl
{
    private readonly Pb07MaterialsSurfaceView _surface;

    public Pb07MaterialsView(Pb07MaterialsViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb07MaterialsRoot";

        _surface = new Pb07MaterialsSurfaceView(vm, this);
        Content = _surface;
    }

    public Pb07MaterialsViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
