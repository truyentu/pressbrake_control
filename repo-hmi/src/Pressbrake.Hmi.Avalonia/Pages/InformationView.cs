using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Service;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="InformationView"/> type identity and
/// synchronized <see cref="NameScope"/> lookups via <see cref="InformationSurfaceView"/>.
/// </summary>
public sealed class InformationView : UserControl
{
    private readonly InformationSurfaceView _surface;

    public InformationView(InformationViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "InformationRoot";

        _surface = new InformationSurfaceView(vm, this);
        Content = _surface;
    }

    public InformationViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
