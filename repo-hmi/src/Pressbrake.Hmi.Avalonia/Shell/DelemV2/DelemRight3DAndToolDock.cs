using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.Features.DelemCad;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Right Live 3D Simulation + 2D Multi-Station Tool Bed Split Dock (<c>AU-F01</c>/<c>AU-F03</c>/<c>AU-A02</c>).
/// Keeps <c>OpenGlScene3DControl</c> persistently mounted with live orbit/zoom &amp; preset sync.
/// </summary>
public sealed partial class DelemRight3DAndToolDock : Border
{
    private readonly DelemShellViewModel _vm;
    private readonly OpenGlScene3DControl _gl3d;
    private readonly Grid _splitGrid = new();
    private readonly Grid _box3dHost = new() { ClipToBounds = true, Background = Pal.Canvas3dBg };
    private readonly ContentControl _vectorFallbackHost = new();
    private readonly ContentControl _topToolsHost = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
    };
    private readonly ContentControl _box2dHost = new();
    private readonly TextBlock _hudLeft, _hudRight;
    private long _lastTelemetryUiTickMs;
    private bool _softwareSnapshotActive, _lastFocusState;
    private Point? _dragPt;
    private double _orbitYawDelta, _orbitPitchDelta, _zoomFactor = 1.0;

    public DelemRight3DAndToolDock(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_Right3DDock";
        Background = Pal.Canvas3dBg;
        _gl3d = new OpenGlScene3DControl(_vm.GpuBudget) { Opacity = 1.0 };
        _gl3d.AttachNativeStore(_vm.SceneStore);

        _hudLeft = new TextBlock
        {
            Name = "DelemV2_HudPhaseText", FontFamily = Pal.MonoFont, FontSize = 10.5,
            FontWeight = FontWeight.SemiBold, Foreground = Pal.TextPrimary,
        };
        _hudRight = new TextBlock
        {
            Name = "DelemV2_HudVramText", FontFamily = Pal.MonoFont, FontSize = 10.5,
            FontWeight = FontWeight.SemiBold, Foreground = Pal.TextPrimary, Margin = new Thickness(8, 0, 0, 0),
        };
        var hudGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Grid.SetColumn(_hudLeft, 0); Grid.SetColumn(_hudRight, 1);
        hudGrid.Children.Add(_hudLeft); hudGrid.Children.Add(_hudRight);
        var hudBorder = new Border
        {
            Background = Pal.HudBarBg, CornerRadius = new CornerRadius(2), Padding = new Thickness(6, 2),
            Margin = new Thickness(6, 0, 6, 5), VerticalAlignment = VerticalAlignment.Bottom, Child = hudGrid,
        };

        _box3dHost.Children.Add(_vectorFallbackHost);
        _box3dHost.Children.Add(_gl3d);
        _box3dHost.Children.Add(_topToolsHost);
        _box3dHost.Children.Add(hudBorder);
        WireInteractive3DCamera();

        _splitGrid.Children.Add(_box3dHost);
        _splitGrid.Children.Add(_box2dHost);
        Child = _splitGrid;

        _gl3d.GpuFrameRendered += OnTelemetryUpdated;
        _vm.TelemetryUpdated += OnTelemetryUpdated;
        Refresh();
    }

    public OpenGlScene3DControl Viewport3D => _gl3d;

    public void SetSoftwareSnapshotMode(bool active)
    {
        _softwareSnapshotActive = active;
        UpdateHudOnly();
    }

    private void WireInteractive3DCamera()
    {
        _box3dHost.PointerWheelChanged += (_, e) =>
        {
            if (e.Delta.Y == 0) return;
            _zoomFactor = Math.Clamp(_zoomFactor * (e.Delta.Y > 0 ? 1.14 : 1.0 / 1.14), 0.45, 3.5);
            SyncGlCameraFromState();
            e.Handled = true;
        };
        _box3dHost.PointerPressed += (_, e) => _dragPt = e.GetPosition(_box3dHost);
        _box3dHost.PointerMoved += (_, e) =>
        {
            if (_dragPt is not { } p0) return;
            var p1 = e.GetPosition(_box3dHost); _dragPt = p1;
            _orbitYawDelta = Math.Clamp(_orbitYawDelta + (p1.X - p0.X) * 0.42, -165.0, 165.0);
            _orbitPitchDelta = Math.Clamp(_orbitPitchDelta - (p1.Y - p0.Y) * 0.35, -55.0, 55.0);
            SyncGlCameraFromState();
        };
        _box3dHost.PointerReleased += (_, _) => _dragPt = null;
        _box3dHost.PointerCaptureLost += (_, _) => _dragPt = null;
    }

    private void SyncGlCameraFromState()
    {
        var preset = NativePressbrakeSceneStore.GetCameraForPreset(
            _vm.ToolingFocus ? "TOOLING_FOCUS" : "ISO_FRONT_RIGHT");
        _gl3d.SetCamera(new SceneCameraState(
            preset.YawDeg + _orbitYawDelta,
            Math.Clamp(preset.PitchDeg + _orbitPitchDelta, -80.0, 80.0),
            Math.Clamp(preset.Zoom * _zoomFactor, 0.35, 6.0),
            preset.PanX,
            preset.PanY));
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        var b = _vm.CurrentBend;
        bool compact = m.IsCompactStack;
        if (_lastFocusState != _vm.ToolingFocus)
        {
            _lastFocusState = _vm.ToolingFocus;
            _orbitYawDelta = _orbitPitchDelta = 0.0;
            _zoomFactor = 1.0;
        }
        SyncGlCameraFromState();

        BorderThickness = compact ? new Thickness(0, 0, 0, 1) : new Thickness(1, 0, 0, 0);
        BorderBrush = Pal.BorderSubtle;
        if (!compact)
        {
            Width = _vm.ActiveMode == "DM05-PROGRAM" ? m.RightDockWidth - 48 : m.RightDockWidth;
            Height = double.NaN;
        }
        else { Width = double.NaN; Height = m.CompactTopDockHeight; }

        _splitGrid.ColumnDefinitions = compact ? new ColumnDefinitions("1.15*,0.85*") : new ColumnDefinitions("*");
        _splitGrid.RowDefinitions = compact ? new RowDefinitions("*") : new RowDefinitions("1.25*,0.75*");
        Grid.SetColumn(_box3dHost, 0); Grid.SetRow(_box3dHost, 0);
        Grid.SetColumn(_box2dHost, compact ? 1 : 0); Grid.SetRow(_box2dHost, compact ? 0 : 1);

        if (_softwareSnapshotActive || !_gl3d.IsGlInitialized)
        {
            _vectorFallbackHost.Content = _vm.FoilSim.HasImportedRealStep && _vm.FoilSim.LatestFrame is { } ff
                ? Dm02FlatAnd3DCanvasRenderer.RenderFoilFrame2DProjection(ff, _vm.GhostUpperTool, _vm.ToolingFocus, 520, 320)
                : BuildVector3DStage(b, _vm.GhostUpperTool, _vm.ToolingFocus);
        }
        else
            _vectorFallbackHost.Content = null;
        _topToolsHost.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 5, Margin = new Thickness(6),
            Children =
            {
                MakeChip("DelemV2_GhostToolBtn", "ghost_tool", loc["auto.ghostBtn"], _vm.GhostUpperTool, m, _vm.ToggleGhostTool),
                MakeChip("DelemV2_ToolFocusBtn", "camera_focus", loc["auto.focusBtn"], _vm.ToolingFocus, m, _vm.ToggleToolingFocus),
            },
        };
        _box2dHost.Content = BuildToolBed2DBox(_vm, b, compact);
        UpdateHudOnly();
    }

    private void OnTelemetryUpdated()
    {
        long now = Environment.TickCount64;
        if (now - Interlocked.Read(ref _lastTelemetryUiTickMs) < 45) return;
        Interlocked.Exchange(ref _lastTelemetryUiTickMs, now);
        if (Dispatcher.UIThread.CheckAccess()) UpdateHudOnly();
        else Dispatcher.UIThread.Post(UpdateHudOnly);
    }

    public void UpdateHudOnly()
    {
        bool has3d = _vm.SceneStore.HasRenderableLinks || _vm.SceneStore.HasActiveFoilFrame;
        _gl3d.IsVisible = !_softwareSnapshotActive && has3d;
        _vectorFallbackHost.IsVisible = _softwareSnapshotActive || !(has3d && _gl3d.IsGlInitialized);

        var snap = _vm.SceneStore.GetSnapshot();
        var b = _vm.CurrentBend;
        var six = _vm.SixPhase.Latest;
        bool sixActive = six.Phase != BendCyclePhase.Idle;
        bool isIdle = snap.State.SubPhase.Equals("IDLE", StringComparison.OrdinalIgnoreCase);
        string phase = sixActive
            ? $"{six.Code} ({six.FoldAngleThetaDeg:F0}°)"
            : (isIdle
                ? (_vm.CycleStatusText == "COMPLETED" ? "Completed" : (_vm.SceneStore.HasRenderableLinks ? "Idle" : "Virtual-PLC"))
                : snap.State.SubPhase);
        string hs = snap.State.AutomationHandshake == "H0" && _vm.CycleStatusText == "COMPLETED"
            ? "H3"
            : snap.State.AutomationHandshake;
        int done = Math.Max(_vm.CycleDoneCount, snap.State.CommittedBends);
        double vramMb = Math.Max(3_250_000L, _gl3d.EstimateHudGpuBytes()) / (1024.0 * 1024.0);
        double hudFont = !_vm.Metrics.IsCompactStack && Width < 360 ? 8.8 : 10.5;
        _hudLeft.FontSize = _hudRight.FontSize = hudFont;
        _hudLeft.Text = $"{phase} | {hs} | Bend {b.Step}/{_vm.Bends.Count} ({done} done)";
        string fpsSuffix = _gl3d.MeasuredFps >= 1.0 ? $" · {_gl3d.MeasuredFps:F0} fps" : "";
        _hudRight.Text = string.Format(CultureInfo.InvariantCulture, "VRAM {0:F1}/128 MB{1}", vramMb, fpsSuffix);
    }
}
