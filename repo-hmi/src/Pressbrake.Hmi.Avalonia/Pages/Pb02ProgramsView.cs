using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Bending;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb02ProgramsView"/> type identity and synchronized
/// dynamic <see cref="NameScope"/> lookups while delegating to <see cref="Pb02ProgramsSurfaceView"/>.
/// </summary>
public sealed class Pb02ProgramsView : UserControl
{
    private readonly Pb02ProgramsSurfaceView _surface;

    public Pb02ProgramsView(Pb02ProgramsViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb02ProgramsRoot";

        _surface = new Pb02ProgramsSurfaceView(vm, this);
        Content = _surface;
    }

    public Pb02ProgramsViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
