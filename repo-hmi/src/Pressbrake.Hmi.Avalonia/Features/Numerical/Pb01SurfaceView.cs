using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;

namespace Pressbrake.Hmi.Avalonia.Features.Numerical;

/// <summary>
/// Vertical Strangler screen module for approved <c>PB01-B03</c>.
/// Auto-registers on assembly load via <see cref="ModuleInitializerAttribute"/>.
/// </summary>
public sealed class Pb01ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb01ScreenModule());

    public string ScreenId => "PB01";
    public Type ViewModelType => typeof(Pb01NumericalViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb01NumericalView((Pb01NumericalViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 PB01 Numerical mainpage composing outer industrial chrome,
/// upper canvas, backgauge &amp; bottom command bar, PB02 Part Menu, and PB01 modal overlays.
/// </summary>
public sealed class Pb01SurfaceView : UserControl
{
    private readonly Pb01NumericalViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly Pb01UpperCanvasView _upperCanvas;
    private readonly Pb01BackgaugeAndBottomBarView _lowerCanvas;
    private readonly Pb02PartMenuOverlayView _partMenuOverlay;
    private readonly Pb01ModalsOverlayView _modalsOverlay;
    private bool _subscribed;

    public Pb01SurfaceView(Pb01NumericalViewModel vm, INameScope? sharedScope = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm;
        Width = IndustrialPalette.ViewportWidth;
        Height = IndustrialPalette.ViewportHeight;

        var scope = sharedScope ?? new NameScope();
        NameScope.SetNameScope(this, scope);

        var chromeNames = new IndustrialShellChromeNames(
            PbName: "Pb01_BrandBtn",
            NextName: "NextOrAddBendButton",
            PrevName: "PreviousBendButton",
            StatusName: "StatusZoneButton",
            MenuName: "Pb01_SystemMenuBtn",
            CaptureZoneName: "Pb01_CaptureZoneBtn",
            ClockName: "Pb01_ClockBtn");

        _chrome = new IndustrialShellChromeView(_vm.Shell, scope, chromeNames);
        _modalsOverlay = new Pb01ModalsOverlayView(_vm, scope);
        _upperCanvas = new Pb01UpperCanvasView(_vm, scope, id => _modalsOverlay.OpenLocalDialog(id));
        _lowerCanvas = new Pb01BackgaugeAndBottomBarView(_vm, scope, id => _modalsOverlay.OpenLocalDialog(id));
        _partMenuOverlay = new Pb02PartMenuOverlayView(_vm, scope);

        _chrome.OnPbClick = () => _modalsOverlay.OpenLocalDialog("logo");
        _chrome.OnNextClick = () => _vm.NextOrAddBend();
        _chrome.OnPrevClick = () => _vm.PreviousBend();
        _chrome.OnStatusClick = () => _vm.TapStatusZone();
        _chrome.OnStatusHold2s = () =>
        {
            _vm.HoldStatusZone();
            _modalsOverlay.OpenLocalDialog("semi-source");
        };
        _chrome.OnMenuClick = () => _vm.NavigateSystemMenu();
        _chrome.OnCaptureClick = () =>
        {
            _vm.TriggerGatedControl("A48_CAPTURE_TAP");
            _modalsOverlay.OpenLocalDialog("capture");
        };
        _chrome.OnCaptureHold2s = () =>
        {
            _vm.TriggerGatedControl("A48_CAPTURE_HOLD");
            _modalsOverlay.OpenLocalDialog("capture");
        };
        _chrome.OnClockClick = () => _modalsOverlay.OpenLocalDialog("clock");

        _chrome.BodyHost.Content = new Grid { Children = { _upperCanvas, _lowerCanvas } };
        _chrome.OverlayHost.Children.Add(_partMenuOverlay);
        _chrome.OverlayHost.Children.Add(_modalsOverlay);
        Content = _chrome;

        KeyDown += OnSurfaceKeyDown;
        AttachedToVisualTree += (_, _) =>
        {
            if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; }
            Refresh();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; }
        };
        Refresh();
    }

    public Pb01NumericalViewModel ViewModel => _vm;

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh();
        else Dispatcher.UIThread.Post(Refresh);
    }

    public void Refresh()
    {
        _chrome.Refresh(_vm.Shell);
        _chrome.PrevButton.IsVisible = _vm.IsPreviousVisible;
        _upperCanvas.Refresh();
        _lowerCanvas.Refresh();
        _partMenuOverlay.Refresh();
        _modalsOverlay.Refresh();
    }

    private void OnSurfaceKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Escape) return;

        if (_modalsOverlay.HasLocalDialogOpen)
        {
            _modalsOverlay.CloseLocalDialog();
            e.Handled = true;
        }
        else if (_vm.IsStepPopupOpen)
        {
            _vm.CloseStepActionPopup();
            e.Handled = true;
        }
        else if (_vm.IsPartMenuOpen)
        {
            _vm.ClosePartMenu();
            e.Handled = true;
        }
    }
}
