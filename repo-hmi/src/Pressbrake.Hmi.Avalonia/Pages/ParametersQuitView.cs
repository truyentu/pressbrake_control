using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Service;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="ParametersQuitView"/> type identity and
/// synchronized <see cref="NameScope"/> lookups via <see cref="ParametersQuitSurfaceView"/>.
/// </summary>
public sealed class ParametersQuitView : UserControl
{
    private readonly ParametersQuitSurfaceView _surface;

    public ParametersQuitView(ParametersQuitViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "ParametersQuitRoot";

        _surface = new ParametersQuitSurfaceView(vm, this);
        Content = _surface;
    }

    public ParametersQuitViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
