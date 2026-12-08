using Avalonia;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Pressbrake.Hmi.Avalonia.Shell.Registry;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed class HmiApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
        ScreenModuleRegistry.RegisterTemplates(DataTemplates);
    }
}
