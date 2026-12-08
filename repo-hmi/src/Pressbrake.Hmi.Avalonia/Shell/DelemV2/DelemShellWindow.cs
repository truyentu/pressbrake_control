using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Top-level window for Delem DA-69S UI-V2 (<c>1920x1080</c> primary + 5-tier responsive engine).
/// Strictly <c>0</c> <c>&lt;Viewbox&gt;</c> wrappers; routes all <c>10</c> modes via <see cref="DelemModeRegistry"/>.
/// </summary>
public sealed class DelemShellWindow : Window
{
    private readonly DelemShellViewModel _vm;
    private readonly DelemTopAndChevronChrome _topChrome;
    private readonly ContentControl _modeHost;
    private readonly DelemBottomModeBar _bottomBar;
    private readonly DelemFloatingKeypadDrawer _keypadOverlay;
    private readonly DelemRight3DAndToolDock _shared3DDock;
    private readonly DelemModeRegistry _registry;
    private readonly bool _qaWindowMode;
    private readonly bool _autoFitHostScreen;

    public DelemShellWindow(
        DelemShellViewModel vm,
        bool qaWindowMode = false,
        int initialWidth = 1920,
        int initialHeight = 1080,
        bool autoFitHostScreen = false)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _qaWindowMode = qaWindowMode;
        _autoFitHostScreen = autoFitHostScreen;
        DataContext = _vm;
        Title = $"Pressbrake HMI UI-V2 DA-69S ({initialWidth}x{initialHeight})";
        FontFamily = Pal.UiFont;
        Background = Pal.WorkspaceBg;

        if (qaWindowMode)
        {
            SystemDecorations = SystemDecorations.None;
            WindowState = WindowState.Normal;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(0, 0);
            CanResize = false;
            SetViewportSize(initialWidth, initialHeight);
        }
        else
        {
            _vm.UpdateViewportSize(initialWidth, initialHeight);
            Width = initialWidth;
            Height = initialHeight;
            MinWidth = 1024;
            MinHeight = 680;
            SystemDecorations = SystemDecorations.Full;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            CanResize = true;
        }

        _topChrome = new DelemTopAndChevronChrome(_vm);
        _modeHost = new ContentControl { Name = "DelemV2_MainModeHost" };
        _bottomBar = new DelemBottomModeBar(_vm);
        _keypadOverlay = new DelemFloatingKeypadDrawer(_vm);
        _shared3DDock = new DelemRight3DAndToolDock(_vm);
        _registry = new DelemModeRegistry(_vm, _shared3DDock);

        var shellGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        Grid.SetRow(_topChrome, 0);
        Grid.SetRow(_modeHost, 1);
        Grid.SetRow(_bottomBar, 2);
        shellGrid.Children.Add(_topChrome);
        shellGrid.Children.Add(_modeHost);
        shellGrid.Children.Add(_bottomBar);

        Content = new Grid
        {
            Name = "DelemV2_ViewportRoot",
            Children = { shellGrid, _keypadOverlay },
        };

        _vm.Changed += OnVmChanged;
        _vm.SafeQuitRequested += () => Dispatcher.UIThread.Post(Close);
        KeyDown += OnWindowKeyDown;
        Opened += (_, _) =>
        {
            FitToHostScreenIfNeeded();
            if (!_qaWindowMode) _vm.AttachAnimationFrameScheduler(_shared3DDock.Viewport3D.ScheduleAnimationFrame);
            _vm.StreamClient?.StartStreaming();
        };
        Closed += (_, _) => { _vm.AttachAnimationFrameScheduler(null); _vm.Dispose(); };

        RefreshAll();
    }

    public DelemShellViewModel ViewModel => _vm;
    public DelemRight3DAndToolDock Shared3DDock => _shared3DDock;
    public DelemModeRegistry ModeRegistry => _registry;

    public void SetViewportSize(int width, int height)
    {
        if (_qaWindowMode)
        {
            MinWidth = MaxWidth = width;
            MinHeight = MaxHeight = height;
            ClientSize = new Size(width, height);
        }
        Width = width;
        Height = height;
        Title = $"Pressbrake HMI UI-V2 DA-69S ({width}x{height})";
        _vm.UpdateViewportSize(width, height);
    }

    public void RenderExactViewportPng(string outputPath)
    {
        int w = Math.Max(800, (int)Math.Round(Width));
        int h = Math.Max(600, (int)Math.Round(Height));
        _shared3DDock.SetSoftwareSnapshotMode(true);
        var dm04 = _registry.Resolve("DM04-BEND-SEQ").View as Features.DelemToolAndSeq.Dm04BendSeqModeView;
        dm04?.SetSoftwareSnapshotMode(true);
        try
        {
            if (Content is Control root)
            {
                Dispatcher.UIThread.RunJobs();
                root.Measure(new Size(w, h));
                root.Arrange(new Rect(0, 0, w, h));
                Dispatcher.UIThread.RunJobs();
                root.Measure(new Size(w, h));
                root.Arrange(new Rect(0, 0, w, h));
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)) ?? ".");
                using var rtb = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
                rtb.Render(root);
                rtb.Save(outputPath);
            }
        }
        finally
        {
            dm04?.SetSoftwareSnapshotMode(false);
            _shared3DDock.SetSoftwareSnapshotMode(false);
        }
    }

    public void Dump5ResAuditMatrix(string outDir)
    {
        Directory.CreateDirectory(outDir);
        foreach (string lang in new[] { "VI", "EN" })
        {
            _vm.SetLanguage(lang);
            foreach (var (w, h, _) in ResponsiveViewportService.TargetResolutions)
            {
                SetViewportSize(w, h);
                string tag = $"{w}x{h}-{lang.ToLowerInvariant()}";
                foreach (string mode in DelemShellViewModel.AllModeIds)
                {
                    _vm.RequestNavigateMode(mode);
                    RenderExactViewportPng(Path.Combine(outDir, $"{mode.ToLowerInvariant()}-{tag}.png"));
                }
                _vm.RequestNavigateMode("DM06-AUTO");
                _vm.OpenKeypad("calc", "Calculator", 0, _ => { });
                RenderExactViewportPng(Path.Combine(outDir, $"dm-shell-keypad-{tag}.png"));
                _vm.CancelKeypad();
                _vm.RequestNavigateMode("DM01-PRODUCTS");
                _vm.OpenModal("step");
                RenderExactViewportPng(Path.Combine(outDir, $"dm01-step-modal-{tag}.png"));
                _vm.OpenModal(null);
                _vm.RequestNavigateMode("DM04-BEND-SEQ");
                _vm.OpenModal("mosaic");
                RenderExactViewportPng(Path.Combine(outDir, $"dm04-mosaic-modal-{tag}.png"));
                _vm.OpenModal(null);
            }
        }
        _vm.SetLanguage("VI");
        SetViewportSize(1600, 900);
        _vm.RequestNavigateMode("DM06-AUTO");
    }

    private void FitToHostScreenIfNeeded()
    {
        if (_qaWindowMode || !_autoFitHostScreen || Screens?.Primary is not { } scr) return;
        double scale = scr.Scaling > 0 ? scr.Scaling : 1.0;
        var wa = scr.WorkingArea;
        double workW = wa.Width / scale, workH = wa.Height / scale;
        if (Width >= workW - 8 || Height >= workH - 24)
        {
            Width = Math.Max(MinWidth, Math.Floor(workW * 0.90));
            Height = Math.Max(MinHeight, Math.Floor(workH * 0.88));
            Position = new PixelPoint(
                wa.X + Math.Max(0, (int)((wa.Width - Width * scale) / 2)),
                wa.Y + Math.Max(0, (int)((wa.Height - Height * scale) / 2)));
            WindowState = WindowState.Maximized;
        }
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (!_qaWindowMode && e.NewSize.Width >= 800 && e.NewSize.Height >= 600)
        {
            _vm.UpdateViewportSize(e.NewSize.Width, e.NewSize.Height);
            Title = $"Pressbrake HMI UI-V2 DA-69S ({(int)Math.Round(e.NewSize.Width)}x{(int)Math.Round(e.NewSize.Height)} · {_vm.Metrics.TierCode})";
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        if (_vm.PendingTargetMode is not null) { _vm.StayOnCurrentMode(); e.Handled = true; }
        else if (_vm.IsKeypadOpen) { _vm.CancelKeypad(); e.Handled = true; }
        else if (_vm.ActiveModal is not null) { _vm.OpenModal(null); e.Handled = true; }
    }

    private void OnVmChanged()
    {
        if (Dispatcher.UIThread.CheckAccess()) RefreshAll();
        else Dispatcher.UIThread.Post(RefreshAll);
    }

    public void RefreshAll()
    {
        _topChrome.Refresh();
        _bottomBar.Refresh();
        _keypadOverlay.Refresh();
        _shared3DDock.Refresh();
        var mod = _registry.Resolve(_vm.ActiveMode);
        mod.Refresh();
        if (!ReferenceEquals(_modeHost.Content, mod.View))
            _modeHost.Content = mod.View;
    }
}
