using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Tooling;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb05PunchesView"/> type identity and shared
/// <see cref="NameScope"/> lookups while delegating rendering to <see cref="Pb05PunchesSurfaceView"/>.
/// </summary>
public sealed class Pb05PunchesView : UserControl
{
    private readonly Pb05PunchesSurfaceView _surface;

    public Pb05PunchesView(Pb05PunchesViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb05PunchesRoot";

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new Pb05PunchesSurfaceView(vm, scope);
        Content = _surface;
    }

    public Pb05PunchesViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
