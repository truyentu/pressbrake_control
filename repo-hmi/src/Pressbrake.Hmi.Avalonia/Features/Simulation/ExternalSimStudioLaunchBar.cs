using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Simulation;

public enum SimRenderTier
{
    InternalSkia2D = 0,
    InternalOpenGl3D = 1,
    ExternalTwin = 2,
}

/// <summary>
/// Compact UI bar encapsulating the 3D TWIN launch button, health probe status,
/// and deterministic 3-tier fallback: External Twin (HMI VRAM=0) -> Internal
/// OpenGL 3D (&lt;=128 MB) -> Internal Skia 2D. Hidden when unconfigured.
/// </summary>
public sealed class ExternalSimStudioLaunchBar : StackPanel, IDisposable
{
    private readonly ISimStudioHealthProbe _probe;
    private readonly IExternalSimViewportHost _host;
    private readonly bool _ownsProbe;
    private readonly bool _ownsHost;
    private readonly Action? _onExternalTwinActivated;
    private readonly Action<string>? _onFallbackToInternal3D;
    private readonly Func<string>? _effectiveInternalModeProvider;
    private readonly bool _showStatusText;
    private int _busy;
    private int _disposed;

    public ExternalSimStudioLaunchBar(
        INameScope scope,
        string buttonName = "Pb01Preview_ExternalTwinBtn",
        string statusName = "Pb01Preview_ExternalTwinStatusText",
        ExternalSimStudioConfig? config = null,
        ISimStudioHealthProbe? probe = null,
        IExternalSimViewportHost? host = null,
        Action? onExternalTwinActivated = null,
        Action<string>? onFallbackToInternal3D = null,
        Func<string>? effectiveInternalModeProvider = null,
        bool showStatusText = true)
    {
        ArgumentNullException.ThrowIfNull(scope);
        Config = config ?? ExternalSimStudioConfig.Current;
        _ownsProbe = probe is null;
        _ownsHost = host is null;
        _probe = probe ?? new SimStudioHealthProbe();
        _host = host ?? new CompanionBrowserSimHost();
        _onExternalTwinActivated = onExternalTwinActivated;
        _onFallbackToInternal3D = onFallbackToInternal3D;
        _effectiveInternalModeProvider = effectiveInternalModeProvider;
        _showStatusText = showStatusText;

        Orientation = Orientation.Horizontal;
        Spacing = 6;
        VerticalAlignment = VerticalAlignment.Center;
        IsVisible = Config.Enabled;

        LaunchButton = DesignNameScope.Register(scope, new Button
        {
            Name = buttonName,
            Theme = IndustrialControlThemes.TileButton,
            Background = Pal.SkyPrimaryBtnTealBrush,
            Foreground = Pal.WhiteBrush,
            Height = 34,
            FontSize = 13,
            FontWeight = FontWeight.Bold,
            Padding = new Thickness(10, 0),
            Content = "3D TWIN",
            IsVisible = Config.Enabled,
        });
        LaunchButton.Click += (_, _) => _ = ActivateExternalTwinAsync(TopLevel.GetTopLevel(this));
        Children.Add(LaunchButton);

        StatusText = DesignNameScope.Register(scope, new TextBlock
        {
            Name = statusName,
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Pal.ContextInkBrush,
            FontFamily = new FontFamily(Pal.DefaultFontFamily),
            VerticalAlignment = VerticalAlignment.Center,
            Text = string.Empty,
            IsVisible = Config.Enabled && _showStatusText,
        });
        if (_showStatusText) Children.Add(StatusText);
    }

    public ExternalSimStudioConfig Config { get; }
    public Button LaunchButton { get; }
    public TextBlock StatusText { get; }
    public SimRenderTier ActiveTier { get; private set; } = SimRenderTier.InternalSkia2D;
    public bool IsExternalTwinActive => ActiveTier == SimRenderTier.ExternalTwin && _host.IsOpen;
    public string? LastFallbackCode { get; private set; }

    public async Task<SimRenderTier> ActivateExternalTwinAsync(
        TopLevel? topLevel = null, CancellationToken ct = default)
    {
        if (Volatile.Read(ref _disposed) != 0) return ActiveTier;
        if (Interlocked.Exchange(ref _busy, 1) != 0) return ActiveTier;
        try
        {
            if (!Config.Enabled)
                return ApplyInternalFallback("SIM_STUDIO_DISABLED");

            SimStudioProbeResult probeRes = await _probe.ProbeAsync(Config, ct);
            if (!probeRes.IsReachable)
                return ApplyInternalFallback(probeRes.StatusCode);

            Uri embedUri = Config.BuildEmbedUri();
            ExternalSimLaunchResult launchRes = await _host.LaunchAsync(embedUri, topLevel, ct);
            if (!launchRes.Launched)
                return ApplyInternalFallback(launchRes.ErrorCode ?? "COMPANION_BROWSER_UNAVAILABLE");

            ActiveTier = SimRenderTier.ExternalTwin;
            LastFallbackCode = null;
            InvokeUi(() =>
            {
                _onExternalTwinActivated?.Invoke();
                UpdateVisuals("3D TWIN ON");
            });
            return SimRenderTier.ExternalTwin;
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    public void DeactivateExternalTwin()
    {
        _host.Close();
        if (ActiveTier == SimRenderTier.ExternalTwin)
            ActiveTier = ResolveInternalTier();
        InvokeUi(() => UpdateVisuals(string.Empty));
    }

    public void SyncInternalMode(string effectiveMode)
    {
        if (IsExternalTwinActive) return;
        ActiveTier = string.Equals(effectiveMode, "3D", StringComparison.Ordinal)
            ? SimRenderTier.InternalOpenGl3D
            : SimRenderTier.InternalSkia2D;
        UpdateVisuals(LastFallbackCode ?? string.Empty);
    }

    private SimRenderTier ApplyInternalFallback(string reasonCode)
    {
        _host.Close();
        LastFallbackCode = reasonCode;
        InvokeUi(() => _onFallbackToInternal3D?.Invoke(reasonCode));
        ActiveTier = ResolveInternalTier();
        InvokeUi(() => UpdateVisuals(reasonCode));
        return ActiveTier;
    }

    private SimRenderTier ResolveInternalTier()
    {
        string mode = _effectiveInternalModeProvider?.Invoke() ?? "2D";
        return string.Equals(mode, "3D", StringComparison.Ordinal)
            ? SimRenderTier.InternalOpenGl3D
            : SimRenderTier.InternalSkia2D;
    }

    private void UpdateVisuals(string status)
    {
        bool twinOn = IsExternalTwinActive;
        LaunchButton.Background = twinOn ? Pal.ConfirmButtonBackgroundBrush : Pal.SkyPrimaryBtnTealBrush;
        LaunchButton.Foreground = twinOn ? Pal.ConfirmButtonInkBrush : Pal.WhiteBrush;
        StatusText.Text = status;
    }

    private static void InvokeUi(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _host.Close();
        if (_ownsHost) _host.Dispose();
        if (_ownsProbe && _probe is IDisposable dispProbe) dispProbe.Dispose();
    }
}
