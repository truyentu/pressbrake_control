using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Service;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="TransferView"/> type identity and
/// synchronized <see cref="NameScope"/> lookups via <see cref="TransferSurfaceView"/>.
/// </summary>
public sealed class TransferView : UserControl
{
    private readonly TransferSurfaceView _surface;

    public TransferView(TransferViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "TransferRoot";

        _surface = new TransferSurfaceView(vm, this);
        Content = _surface;
    }

    public TransferViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
