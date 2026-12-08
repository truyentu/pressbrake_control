using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.Overlays;

namespace Pressbrake.Hmi.Avalonia.Keypad;

/// <summary>
/// Thin Strangler facade preserving <see cref="TouchKeypadOverlayView"/> type identity
/// and shared <see cref="NameScope"/> registrations while delegating to
/// <see cref="IndustrialKeypadDialogView"/>.
/// </summary>
public sealed class TouchKeypadOverlayView : UserControl
{
    private readonly KioskShellViewModel _shell;
    private readonly IndustrialKeypadDialogView _dialog;

    public TouchKeypadOverlayView(KioskShellViewModel shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;
        Name = "TouchKeypadOverlay";

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        _dialog = new IndustrialKeypadDialogView(shell, scope);
        Content = _dialog;
        Refresh();
    }

    public void Refresh()
    {
        IsVisible = _shell.Keypad.IsOpen;
        _dialog.Refresh();
    }
}
