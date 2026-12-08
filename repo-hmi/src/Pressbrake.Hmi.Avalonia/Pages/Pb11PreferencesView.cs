using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Preferences;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb11PreferencesView"/> type identity and shared
/// <see cref="NameScope"/> lookups while delegating rendering to <see cref="Pb11PreferencesSurfaceView"/>.
/// </summary>
public sealed class Pb11PreferencesView : UserControl
{
    private readonly Pb11PreferencesSurfaceView _surface;

    public Pb11PreferencesView(Pb11PreferencesViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb11Root";

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new Pb11PreferencesSurfaceView(vm, scope);
        Content = _surface;
    }

    public Pb11PreferencesViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
