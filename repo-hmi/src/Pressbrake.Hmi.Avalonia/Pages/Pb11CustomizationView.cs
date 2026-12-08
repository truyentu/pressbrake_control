using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Preferences;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb11CustomizationView"/> type identity and
/// synchronized <see cref="NameScope"/> lookups via <see cref="Pb11CustomizationSurfaceView"/>.
/// </summary>
public sealed class Pb11CustomizationView : UserControl
{
    private readonly Pb11CustomizationSurfaceView _surface;

    public Pb11CustomizationView(Pb11CustomizationViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb11CustomizationRoot";

        _surface = new Pb11CustomizationSurfaceView(vm, this);
        Content = _surface;
    }

    public Pb11CustomizationViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
