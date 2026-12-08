using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Features.Simulation;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Numerical;

public sealed class Pb01Preview2D3DScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb01Preview2D3DScreenModule());
    public string ScreenId => "PB01-PREVIEW";
    public IReadOnlyList<string> AdditionalScreenIds => ["PB01-PREVIEW-2D3D"];
    public Type ViewModelType => typeof(Pb01Preview2D3DViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb01Preview2D3DView((Pb01Preview2D3DViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 industrial surface for PB01 2D/3D Simulation Preview hosting
/// Skia 2D, embedded Native OpenGL 3D (E01..E28 + E22), optional sidecar toolbar, and MG12 STOP.
/// </summary>
public sealed class Pb01Preview2D3DSurfaceView : UserControl, IDisposable
{
    private readonly Pb01Preview2D3DViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly SkiaScene2DControl _view2d;
    private readonly OpenGlScene3DControl _view3d;
    private readonly ExternalSimStudioLaunchBar _twinBar;
    private readonly NativeSimViewportToolbar _nativeBar;
    private readonly NativePressbrakeSceneStore? _nativeStore;
    private readonly NativeSimStreamClient? _streamClient;
    private readonly bool _ownsStreamClient;
    private readonly TextBlock _titleText, _badgeText, _summaryText, _fallbackText, _errorText;
    private readonly Border _fallbackBanner;
    private readonly Button _toggleBtn, _mode2dBtn, _mode3dBtn, _resetCamBtn, _stopBtn;
    private SceneCameraState? _nativeCamOverride;
    private Point? _dragPt;
    private bool _subscribed, _dragPan;
    private int _disposed;

    public Pb01Preview2D3DSurfaceView(
        Pb01Preview2D3DViewModel vm, INameScope? sharedScope = null,
        ExternalSimStudioConfig? externalSimConfig = null,
        ISimStudioHealthProbe? healthProbe = null, IExternalSimViewportHost? externalSimHost = null,
        NativePressbrakeSceneStore? nativeStore = null, NativeSimStreamClient? streamClient = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight; Focusable = true;

        var scope = sharedScope ?? new NameScope();
        NameScope.SetNameScope(this, scope);
        var font = new FontFamily(Pal.DefaultFontFamily);

        _chrome = new IndustrialShellChromeView(_vm.Shell, scope)
        { OnPbClick = () => _vm.CloseOverlay(), OnMenuClick = () => _vm.CloseOverlay(), OnPrevClick = () => _vm.CloseOverlay() };
        _chrome.PrevButton.IsVisible = true; _chrome.NextButton.IsVisible = _chrome.StatusButton.IsVisible = false;

        _view2d = DesignNameScope.Register(scope, new SkiaScene2DControl(_vm.Budget));
        _view3d = DesignNameScope.Register(scope, new OpenGlScene3DControl(_vm.Budget) { IsVisible = false });
        _view3d.FallbackTriggered += code => _vm.ActivateFallback2D(code);
        _twinBar = new ExternalSimStudioLaunchBar(
            scope, config: externalSimConfig, probe: healthProbe, host: externalSimHost,
            onExternalTwinActivated: ReleaseInternalGpuForExternalTwin,
            onFallbackToInternal3D: _ => _vm.SelectMode("3D"),
            effectiveInternalModeProvider: () => _vm.EffectiveMode);

        bool simEnabled = _twinBar.Config.Enabled || nativeStore is not null;
        _nativeBar = new NativeSimViewportToolbar(scope, enabled: false);
        if (simEnabled)
        {
            _nativeStore = nativeStore ?? new NativePressbrakeSceneStore();
            _view3d.AttachNativeStore(_nativeStore);
            _nativeStore.SceneChanged += OnNativeStoreChanged;
            if (streamClient is not null) { _streamClient = streamClient; _ownsStreamClient = false; }
            else if (_twinBar.Config.Enabled) { _streamClient = new NativeSimStreamClient(_twinBar.Config, _nativeStore); _ownsStreamClient = true; }
            WireNativeToolbar();
        }
        _vm.Disposed += Dispose;

        _titleText = RegText(scope, "Pb01Preview_TitleText", 18, Pal.BodyInkBrush, font, FontWeight.SemiBold);
        _badgeText = RegText(scope, "Pb01Preview_CollisionBadgeText", 12, Pal.SkyPrimaryBtnTealBrush, font, FontWeight.SemiBold);
        _summaryText = RegText(scope, "Pb01Preview_CollisionSummaryText", 12, Pal.ContextInkBrush, font);
        _errorText = RegText(scope, "Pb01Preview_ErrorText", 12, Pal.ErrorInkBrush, font, FontWeight.SemiBold);
        _fallbackText = RegText(scope, "Pb01Preview_FallbackBannerText", 13, Pal.BodyInkBrush, font, FontWeight.SemiBold);
        _fallbackText.TextWrapping = TextWrapping.Wrap;

        var closeBtn = MakeBtn(scope, "Pb01Preview_CloseBtn", "←", Pal.RailTealBrush, Pal.WhiteBrush, 42, () => _vm.CloseOverlay());
        _toggleBtn = MakeBtn(scope, "Pb01Preview_ToggleModeBtn", "2D ↔ 3D", Pal.SkyPrimaryBtnTealBrush, Pal.WhiteBrush, null, OnToggleMode);
        _mode2dBtn = MakeBtn(scope, "Pb01Preview_Mode2DBtn", "2D", Pal.BottomTileTealBrush, Pal.WhiteBrush, 46, () => SelectInternal("2D"));
        _mode3dBtn = MakeBtn(scope, "Pb01Preview_Mode3DBtn", "3D", Pal.BottomTileTealBrush, Pal.WhiteBrush, 46, () => SelectInternal("3D"));
        var orbitL = MakeBtn(scope, "Pb01Preview_OrbitLeftBtn", "⟲", Pal.BottomTileTealBrush, Pal.WhiteBrush, 38, () => CamAct(() => _vm.Orbit(-15.0, 0.0)));
        var orbitR = MakeBtn(scope, "Pb01Preview_OrbitRightBtn", "⟳", Pal.BottomTileTealBrush, Pal.WhiteBrush, 38, () => CamAct(() => _vm.Orbit(15.0, 0.0)));
        var zoomIn = MakeBtn(scope, "Pb01Preview_ZoomInBtn", "+", Pal.BottomTileTealBrush, Pal.WhiteBrush, 36, () => CamAct(() => _vm.ZoomBy(1.25)));
        var zoomOut = MakeBtn(scope, "Pb01Preview_ZoomOutBtn", "−", Pal.BottomTileTealBrush, Pal.WhiteBrush, 36, () => CamAct(() => _vm.ZoomBy(0.8)));
        _resetCamBtn = MakeBtn(scope, "Pb01Preview_ResetCamBtn", "RESET", Pal.CancelButtonBackgroundBrush, Pal.CancelButtonInkBrush, null, () => CamAct(_vm.ResetCamera));

        _stopBtn = DesignNameScope.Register(scope, new Button
        {
            Name = "Pb01Preview_StopBtn", Theme = IndustrialControlThemes.TileButton,
            Background = Pal.EmergencyStopRedBrush, Foreground = Pal.WhiteBrush, FontSize = 18, FontWeight = FontWeight.Bold,
            MinWidth = 112, Height = 46, Padding = new(18, 0), CornerRadius = new(4),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(16), Content = "STOP",
        });
        _stopBtn.Click += (_, _) => _ = _vm.RequestStopAsync();
        _fallbackBanner = new Border
        {
            Background = Pal.ServiceWarnBannerBgBrush, BorderBrush = Pal.ServiceWarnBannerBorderBrush,
            BorderThickness = new(1), CornerRadius = new(3), Padding = new(10, 6), Margin = new(0, 0, 0, 8), IsVisible = false, Child = _fallbackText,
        };
        var headerCard = BuildHeaderCard(closeBtn, orbitL, orbitR, zoomIn, zoomOut);
        var viewportFrame = new Border
        { BorderBrush = Pal.DialogBorderBrush, BorderThickness = new(2), CornerRadius = new(4), ClipToBounds = true, Child = BuildInteractiveViewport() };
        var bodyGrid = new Grid { RowDefinitions = new("Auto,Auto,*"), Margin = new(12, 10) };
        var viewportHost = new Grid { Children = { viewportFrame } };
        if (simEnabled) viewportHost.Children.Add(_nativeBar);
        viewportHost.Children.Add(_stopBtn);
        Grid.SetRow(headerCard, 0); Grid.SetRow(_fallbackBanner, 1); Grid.SetRow(viewportHost, 2);
        bodyGrid.Children.Add(headerCard); bodyGrid.Children.Add(_fallbackBanner); bodyGrid.Children.Add(viewportHost);
        var bodyContainer = new Border { Width = Pal.ContentWidth, Height = Pal.ContentHeight, Background = Pal.CanvasGrayBrush, Child = bodyGrid };
        var canvas = new Canvas { Width = Pal.ViewportWidth, Height = Pal.ViewportHeight };
        Canvas.SetLeft(bodyContainer, Pal.LeftRailWidth); Canvas.SetTop(bodyContainer, Pal.TopBarHeight);
        canvas.Children.Add(bodyContainer); _chrome.BodyHost.Content = canvas; Content = _chrome;
        KeyDown += (_, e) => { if (!e.Handled && e.Key == Key.Escape) { _vm.HandleEscape(); e.Handled = true; } };
        AttachedToVisualTree += OnAttached; DetachedFromVisualTree += OnDetached; Refresh();
    }

    public Pb01Preview2D3DViewModel ViewModel => _vm;
    public ExternalSimStudioLaunchBar ExternalTwinBar => _twinBar;
    public OpenGlScene3DControl Viewport3D => _view3d;
    public NativeSimViewportToolbar NativeToolbar => _nativeBar;
    public NativePressbrakeSceneStore? NativeStore => _nativeStore;

    private void WireNativeToolbar()
    {
        _view3d.GpuFrameRendered += () =>
        {
            if (_nativeStore is not null && Volatile.Read(ref _disposed) == 0)
                _nativeBar.SyncFromSnapshot(_nativeStore.GetSnapshot(), _view3d.EstimateHudGpuBytes());
        };
        _nativeBar.PresetRequested += p => { if (_nativeStore is not null) { _nativeCamOverride = _nativeStore.SetCameraPreset(p); Refresh(); } };
        _nativeBar.XrayToggleRequested += () =>
        {
            if (_nativeStore is null) return;
            bool vis = _nativeStore.ToggleXray();
            var visMap = new Dictionary<string, object?> { ["E24_top_hood"] = vis, ["E25_side_guards"] = vis };
            _ = _streamClient?.SendCommandAsync("set_visibility_state", visMap);
            Refresh();
        };
        _nativeBar.CommandRequested += cmd => _ = _streamClient?.SendCommandAsync(cmd);
    }
    private void CamAct(Action act) { _nativeCamOverride = null; act(); }
    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; }
        if (_twinBar.Config.Enabled && _streamClient is not null) _streamClient.StartStreaming();
        Refresh();
    }
    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; }
        if (_ownsStreamClient && _streamClient is not null) _ = _streamClient.StopStreamingAsync();
    }
    private void OnNativeStoreChanged() { if (Volatile.Read(ref _disposed) == 0) OnShellChanged(null, new("")); }
    private void OnToggleMode() { _twinBar.DeactivateExternalTwin(); _vm.Toggle2D3D(); }
    private void SelectInternal(string m) { _twinBar.DeactivateExternalTwin(); _vm.SelectMode(m); }
    private void ReleaseInternalGpuForExternalTwin()
    { _view3d.ReleaseReservation(); _view2d.ReleaseReservation(); _view3d.IsVisible = _view2d.IsVisible = _nativeBar.IsVisible = false; }

    private Border BuildHeaderCard(Button closeBtn, Button orbitL, Button orbitR, Button zoomIn, Button zoomOut)
    {
        var topRow = new Grid { ColumnDefinitions = new("Auto,*,Auto") };
        var leftBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { closeBtn, _titleText } };
        var rightBar = new StackPanel
        { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _twinBar, _toggleBtn, _mode2dBtn, _mode3dBtn, orbitL, orbitR, zoomIn, zoomOut, _resetCamBtn } };
        Grid.SetColumn(leftBar, 0); Grid.SetColumn(rightBar, 2);
        topRow.Children.Add(leftBar); topRow.Children.Add(rightBar);
        var statusRow = new StackPanel
        { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new(0, 6, 0, 0), Children = { _badgeText, _summaryText, _errorText } };
        return new Border
        {
            Background = Pal.DialogBackgroundBrush, BorderBrush = Pal.InputBorderBrush, BorderThickness = new(1),
            CornerRadius = new(4), Padding = new(10, 8), Margin = new(0, 0, 0, 8), Child = new StackPanel { Children = { topRow, statusRow } },
        };
    }

    private Grid BuildInteractiveViewport()
    {
        var viewport = new Grid { Background = Brushes.Transparent, Children = { _view2d, _view3d } };
        viewport.PointerWheelChanged += (_, e) =>
        { if (e.Delta.Y != 0) { CamAct(() => _vm.ZoomBy(e.Delta.Y > 0 ? 1.15 : 1.0 / 1.15)); e.Handled = true; } };
        viewport.PointerPressed += (_, e) =>
        {
            _dragPt = e.GetPosition(viewport);
            _dragPan = _vm.EffectiveMode == "2D" || e.GetCurrentPoint(viewport).Properties.IsRightButtonPressed;
        };
        viewport.PointerMoved += (_, e) =>
        {
            if (_dragPt is not { } p0) return;
            var p1 = e.GetPosition(viewport); _dragPt = p1; _nativeCamOverride = null;
            double dx = p1.X - p0.X, dy = p1.Y - p0.Y;
            if (_dragPan) _vm.Pan(dx * 0.5, -dy * 0.5); else _vm.Orbit(dx * 0.4, -dy * 0.4);
        };
        viewport.PointerReleased += (_, _) => _dragPt = null;
        viewport.PointerCaptureLost += (_, _) => _dragPt = null;
        return viewport;
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        if (Volatile.Read(ref _disposed) != 0) return;
        _chrome.Refresh(_vm.Shell);
        var loc = _vm.Shell.Localizer;
        bool show3d = _vm.EffectiveMode == "3D";
        _titleText.Text = $"{loc["pb01p.title"]} [{_vm.EffectiveMode}]";
        _toggleBtn.Content = loc["pb01p.toggle"]; _resetCamBtn.Content = loc["pb01p.reset_cam"]; _stopBtn.Content = loc["pb09.stop"];
        _badgeText.Text = _vm.CollisionBadgeText; _summaryText.Text = _vm.CollisionSummaryText; _errorText.Text = _vm.LastErrorCode ?? "";

        _mode2dBtn.Background = !show3d ? Pal.ConfirmButtonBackgroundBrush : Pal.BottomTileTealBrush;
        _mode2dBtn.Foreground = !show3d ? Pal.ConfirmButtonInkBrush : Pal.WhiteBrush;
        _mode3dBtn.Background = show3d ? Pal.ConfirmButtonBackgroundBrush : Pal.BottomTileTealBrush;
        _mode3dBtn.Foreground = show3d ? Pal.ConfirmButtonInkBrush : Pal.WhiteBrush;
        _fallbackBanner.IsVisible = _fallbackText.IsVisible = _vm.IsFallback2DActive;
        _fallbackText.Text = !_vm.IsFallback2DActive
            ? ""
            : (_vm.FallbackReasonCode == "GPU_MEMORY_BUDGET_EXCEEDED" ? loc["pb01p.fallback_gpu"] : loc["pb01p.fallback_gl"]);
        if (_twinBar.IsExternalTwinActive) { ReleaseInternalGpuForExternalTwin(); return; }
        _twinBar.SyncInternalMode(_vm.EffectiveMode);
        _view2d.IsVisible = !show3d; _view3d.IsVisible = show3d;
        _nativeBar.IsVisible = _nativeStore is not null && show3d;
        var activeCam = _nativeCamOverride ?? _vm.Camera;
        if (show3d)
        { _view2d.ReleaseReservation(); _view3d.SyncScene(_vm.Scene, activeCam, _vm.AnyAxisMoving, _vm.Shell.NowMonoMs); }
        else
        { _view3d.ReleaseReservation(); _view2d.RefreshScene(_vm.Scene, _vm.Camera, _vm.AnyAxisMoving, _vm.Shell.NowMonoMs, 640, 400); }
        if (_nativeStore is not null)
        {
            long hudBytes = show3d ? _view3d.EstimateHudGpuBytes() : _vm.Budget.AllocatedGpuBytes;
            _nativeBar.SyncFromSnapshot(_nativeStore.GetSnapshot(), hudBytes);
        }
    }
    private static TextBlock RegText(INameScope s, string name, double sz, IBrush fg, FontFamily f, FontWeight w = FontWeight.Normal) =>
        DesignNameScope.Register(s, new TextBlock
        { Name = name, FontSize = sz, FontWeight = w, Foreground = fg, FontFamily = f, VerticalAlignment = VerticalAlignment.Center });
    private static Button MakeBtn(INameScope s, string name, string txt, IBrush bg, IBrush fg, double? w, Action click)
    {
        var btn = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton, Background = bg, Foreground = fg,
            Height = 34, FontSize = 14, FontWeight = FontWeight.SemiBold, Padding = new Thickness(10, 0), Content = txt,
        };
        if (w.HasValue) { btn.Width = w.Value; btn.Padding = new(0); }
        btn.Click += (_, _) => click();
        return DesignNameScope.Register(s, btn);
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; }
        if (_nativeStore is not null) _nativeStore.SceneChanged -= OnNativeStoreChanged;
        _vm.Disposed -= Dispose; if (_ownsStreamClient) _streamClient?.Dispose();
        _twinBar.Dispose(); _view2d.Dispose(); _view3d.Dispose();
    }
}
