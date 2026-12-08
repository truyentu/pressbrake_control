using Avalonia;

namespace Pressbrake.Hmi.Avalonia.Shell;

public static class HmiAppBuilder
{
    public const long MaxGpuCacheBytes = 128L * 1024 * 1024;
    public static SkiaOptions CreateSkiaOptions() => new() { MaxGpuResourceSizeBytes = MaxGpuCacheBytes };

    public static AppBuilder BuildAvaloniaApp() => AppBuilder
        .Configure<HmiApp>()
        .UsePlatformDetect()
        .With(new Win32PlatformOptions
        {
            CompositionMode =
            [
                Win32CompositionMode.LowLatencyDxgiSwapChain,
                Win32CompositionMode.WinUIComposition,
                Win32CompositionMode.DirectComposition,
                Win32CompositionMode.RedirectionSurface,
            ],
        })
        .WithInterFont()
        .With(CreateSkiaOptions());
}