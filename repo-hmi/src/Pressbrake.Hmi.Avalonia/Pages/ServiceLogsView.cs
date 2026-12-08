using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Service;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="ServiceLogsView"/> type identity and
/// synchronized <see cref="NameScope"/> lookups via <see cref="ServiceLogsSurfaceView"/>.
/// </summary>
public sealed class ServiceLogsView : UserControl
{
    private readonly ServiceLogsSurfaceView _surface;

    public ServiceLogsView(ServiceLogsViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "ServiceLogsRoot";

        _surface = new ServiceLogsSurfaceView(vm, this);
        Content = _surface;
    }

    public ServiceLogsViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
