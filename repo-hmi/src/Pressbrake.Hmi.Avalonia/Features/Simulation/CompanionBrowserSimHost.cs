using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace Pressbrake.Hmi.Avalonia.Features.Simulation;

/// <summary>
/// Launches MachineSim Studio (?embed=true) in an isolated companion browser
/// window (Edge/Chrome on Windows x64; Chromium/Firefox with memory flags on
/// Ubuntu 24.04 Kiosk), falling back to TopLevel.Launcher.LaunchUriAsync.
/// Cleans up child browser processes deterministically on Close() / Dispose().
/// </summary>
public sealed class CompanionBrowserSimHost : IExternalSimViewportHost
{
    private readonly object _gate = new();
    private readonly Func<string?> _browserResolver;
    private readonly Func<string, string, Process?>? _processStarter;
    private Process? _childProcess;
    private Uri? _activeUri;
    private bool _isOpen;
    private bool _disposed;

    public CompanionBrowserSimHost(
        Func<string?>? browserResolver = null,
        Func<string, string, Process?>? processStarter = null)
    {
        _browserResolver = browserResolver ?? ResolveInstalledBrowserPath;
        _processStarter = processStarter;
    }

    public bool IsOpen
    {
        get
        {
            lock (_gate)
            {
                if (_childProcess is not null && HasProcessExited(_childProcess))
                {
                    DisposeProcessNoLock();
                    _isOpen = false;
                }
                return _isOpen;
            }
        }
    }

    public Uri? ActiveEmbedUri { get { lock (_gate) return _activeUri; } }

    public async Task<ExternalSimLaunchResult> LaunchAsync(
        Uri embedUri, TopLevel? topLevel = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(embedUri);
        if (_disposed) return new(false, "DISPOSED", "SIM_HOST_DISPOSED");
        if (!embedUri.IsAbsoluteUri || (embedUri.Scheme != Uri.UriSchemeHttp && embedUri.Scheme != Uri.UriSchemeHttps))
            return new(false, "REJECTED", "INVALID_EMBED_URI");
        if (!ExternalSimStudioConfig.IsLoopbackHost(embedUri.Host))
            return new(false, "REJECTED", "HARDWARE_TRANSPORT_FORBIDDEN");

        Close();
        string? browserPath = _browserResolver();
        if (!string.IsNullOrWhiteSpace(browserPath))
        {
            string args = BuildBrowserArguments(browserPath, embedUri);
            try
            {
                Process? proc = _processStarter is not null
                    ? _processStarter(browserPath, args)
                    : StartDetachedAppProcess(browserPath, args);
                if (proc is not null)
                {
                    lock (_gate)
                    {
                        _childProcess = proc;
                        _activeUri = embedUri;
                        _isOpen = true;
                    }
                    return new(true, "COMPANION_APP_WINDOW");
                }
            }
            catch
            {
            }
        }

        if (topLevel?.Launcher is { } launcher)
        {
            try
            {
                bool launched = await launcher.LaunchUriAsync(embedUri).ConfigureAwait(false);
                if (launched)
                {
                    lock (_gate) { _activeUri = embedUri; _isOpen = true; }
                    return new(true, "TOPLEVEL_LAUNCHER");
                }
            }
            catch
            {
            }
        }

        return new(false, "UNAVAILABLE", "COMPANION_BROWSER_UNAVAILABLE");
    }

    public void Close()
    {
        lock (_gate)
        {
            if (_childProcess is not null)
            {
                try
                {
                    if (!HasProcessExited(_childProcess))
                    {
                        _childProcess.CloseMainWindow();
                        if (!_childProcess.WaitForExit(150))
                            _childProcess.Kill(entireProcessTree: true);
                    }
                }
                catch { }
                DisposeProcessNoLock();
            }
            _isOpen = false;
            _activeUri = null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Close();
    }

    public static string BuildBrowserArguments(string browserPath, Uri embedUri)
    {
        string name = Path.GetFileName(browserPath).ToLowerInvariant();
        if (name.Contains("firefox", StringComparison.Ordinal))
            return $"--new-window \"{embedUri}\"";
        return $"--app=\"{embedUri}\" --window-size=1024,640 --new-window " +
               "--js-flags=--max-old-space-size=256 --disable-gpu-shader-disk-cache";
    }

    public static string? ResolveInstalledBrowserPath()
    {
        string[] candidates = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? GetWindowsBrowserCandidates()
            : GetLinuxBrowserCandidates();
        foreach (string path in candidates)
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;
        return null;
    }

    private static string[] GetWindowsBrowserCandidates()
    {
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return
        [
            Path.Combine(pf86, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pf, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pf, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(pf86, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(local, "Google", "Chrome", "Application", "chrome.exe"),
        ];
    }

    private static string[] GetLinuxBrowserCandidates() =>
    [
        "/usr/bin/chromium",
        "/usr/bin/chromium-browser",
        "/snap/bin/chromium",
        "/usr/bin/google-chrome",
        "/usr/bin/firefox",
    ];

    private static Process? StartDetachedAppProcess(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = false,
        };
        return Process.Start(psi);
    }

    private static bool HasProcessExited(Process proc)
    {
        try { return proc.HasExited; }
        catch { return true; }
    }

    private void DisposeProcessNoLock()
    {
        try { _childProcess?.Dispose(); } catch { }
        _childProcess = null;
    }
}
