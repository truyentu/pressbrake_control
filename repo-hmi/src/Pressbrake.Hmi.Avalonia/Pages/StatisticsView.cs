using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Service;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="StatisticsView"/> type identity and
/// synchronized <see cref="NameScope"/> lookups via <see cref="StatisticsSurfaceView"/>.
/// </summary>
public sealed class StatisticsView : UserControl
{
    private readonly StatisticsSurfaceView _surface;

    public StatisticsView(StatisticsViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "StatisticsRoot";

        _surface = new StatisticsSurfaceView(vm, this);
        Content = _surface;
    }

    public StatisticsViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
