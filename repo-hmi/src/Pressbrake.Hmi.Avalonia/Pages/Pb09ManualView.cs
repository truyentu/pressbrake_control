using Avalonia.Controls;
using Avalonia.Input;
using Pressbrake.Hmi.Avalonia.Features.Operations;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb09ManualView"/> type identity, focusable key routing,
/// visibility-loss hold termination, and shared <see cref="NameScope"/> lookups.
/// </summary>
public sealed class Pb09ManualView : UserControl
{
    private readonly Pb09ManualSurfaceView _surface;

    public Pb09ManualView(Pb09ManualViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb09ManualRoot";
        Focusable = true;

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _surface = new Pb09ManualSurfaceView(vm, scope);
        Content = _surface;

        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty) ViewModel.SetViewVisible(IsVisible);
        };
        KeyDown += (_, e) =>
        {
            if (!e.Handled && e.Key == Key.Escape && ViewModel.IsManualMenuOpen)
            {
                ViewModel.CloseManualMenu();
                e.Handled = true;
            }
        };
    }

    public Pb09ManualViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
