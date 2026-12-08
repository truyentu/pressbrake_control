using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Bending;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb03BendListView"/> type identity and synchronized
/// dynamic <see cref="NameScope"/> lookups while delegating to <see cref="Pb03BendListSurfaceView"/>.
/// </summary>
public sealed class Pb03BendListView : UserControl
{
    private readonly Pb03BendListSurfaceView _surface;

    public Pb03BendListView(Pb03BendListViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb03BendListRoot";

        _surface = new Pb03BendListSurfaceView(vm, this);
        Content = _surface;
    }

    public Pb03BendListViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
