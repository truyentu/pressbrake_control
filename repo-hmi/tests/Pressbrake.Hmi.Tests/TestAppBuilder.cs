using Avalonia;
using Avalonia.Headless;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Tests;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Pressbrake.Hmi.Tests;

public sealed class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HmiApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont()
            .With(HmiAppBuilder.CreateSkiaOptions());
}
