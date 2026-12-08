using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Bending;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="Pb08CorrectionsView"/> type identity and synchronized
/// dynamic <see cref="NameScope"/> lookups while delegating rendering to <see cref="Pb08CorrectionsSurfaceView"/>.
/// </summary>
public sealed class Pb08CorrectionsView : UserControl
{
    private readonly Pb08CorrectionsSurfaceView _surface;

    public Pb08CorrectionsView(Pb08CorrectionsViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "Pb08CorrectionsRoot";

        _surface = new Pb08CorrectionsSurfaceView(vm, this);
        Content = _surface;
    }

    public Pb08CorrectionsViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
