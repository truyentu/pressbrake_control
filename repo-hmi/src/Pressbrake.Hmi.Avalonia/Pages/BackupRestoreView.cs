using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.Service;

namespace Pressbrake.Hmi.Avalonia.Pages;

/// <summary>
/// Thin Strangler facade preserving <see cref="BackupRestoreView"/> type identity and
/// synchronized <see cref="NameScope"/> lookups via <see cref="BackupRestoreSurfaceView"/>.
/// </summary>
public sealed class BackupRestoreView : UserControl
{
    private readonly BackupRestoreSurfaceView _surface;

    public BackupRestoreView(BackupRestoreViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        ViewModel = vm;
        DataContext = vm;
        Name = "BackupRestoreRoot";

        _surface = new BackupRestoreSurfaceView(vm, this);
        Content = _surface;
    }

    public BackupRestoreViewModel ViewModel { get; }

    public void Refresh() => _surface.Refresh();
}
