using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.Features.Simulation;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Themes = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialControlThemes;

namespace Pressbrake.Hmi.Avalonia.Features.Operations;

/// <summary>Vertical Strangler screen module for approved PB09-B04 (Manual Movement).</summary>
public sealed class Pb09ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb09ScreenModule());
    public string ScreenId => "PB09";
    public Type ViewModelType => typeof(Pb09ManualViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb09ManualView((Pb09ManualViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 Manual Movement surface (PB09-B04) enforcing tunnel holds and MG12 Stop-above-overlay.</summary>
public sealed partial class Pb09ManualSurfaceView : UserControl
{
    private static readonly string[] AxisIds = ["X", "R", "Z1", "Z2"];
    private static readonly IBrush ActivePillBg = new ImmutableSolidColorBrush(Color.FromRgb(0xEB, 0xFC, 0xFC));
    private static readonly IBrush ActivePillBorder = new ImmutableSolidColorBrush(Color.FromRgb(0x9A, 0xC6, 0xCA));
    private static readonly IBrush InactivePillBg = new ImmutableSolidColorBrush(Color.FromRgb(0xDF, 0xE6, 0xE6));
    private static readonly IBrush DividerBrush = new ImmutableSolidColorBrush(Color.FromRgb(0x8D, 0x99, 0x9C));

    private readonly Pb09ManualViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _title, _beamY, _beamY1, _beamY2, _forceLbl, _forceText, _axisActual, _statusLine;
    private readonly TextBlock _menuHeaderText, _menuSubText;
    private readonly Button _scopeLinkBtn, _scopeY1Btn, _scopeY2Btn, _beamUpBtn, _minusBtn, _plusBtn;
    private readonly Button _menuRetBtn, _menuStatBtn, _menuCloseBtn, _stopBtn;
    private readonly Button[] _axisBtns = new Button[4];
    private readonly Border _menuModal;
    private readonly ExternalSimStudioLaunchBar _twinBar;
    private Border _live3dPanel = null!;
    private OpenGlScene3DControl _live3dViewport = null!;
    private TextBlock _live3dHudText = null!;
    private Button _live3dToggleBtn = null!;
    private NativePressbrakeSceneStore? _live3dStore;
    private NativeSimStreamClient? _live3dClient;
    private bool _ownsLive3dClient, _subscribed, _wasMenuOpen, _isLive3dOpen;
    private WindowBase? _win;

    public Pb09ManualSurfaceView(
        Pb09ManualViewModel vm, INameScope? sharedScope = null,
        ExternalSimStudioConfig? externalSimConfig = null,
        ISimStudioHealthProbe? healthProbe = null, IExternalSimViewportHost? externalSimHost = null,
        NativePressbrakeSceneStore? nativeStore = null, NativeSimStreamClient? streamClient = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        var s = sharedScope ?? new NameScope(); NameScope.SetNameScope(this, s);
        var names = new IndustrialShellChromeNames(PbName: "Pb09_BrandBtn", StatusName: "Pb09_StatusZoneBtn", MenuName: "Pb09_MenuBtn");
        _chrome = new IndustrialShellChromeView(_vm.Shell, s, names);
        _chrome.NextButton.IsVisible = _chrome.PrevButton.IsVisible = false;
        _chrome.StatusButton.Content = Txt(null, 44, Pal.RailIconInkBrush, text: "✋", align: HorizontalAlignment.Center);
        _chrome.OnPbClick = () => _vm.TapBrandMark(); _chrome.OnStatusClick = () => _vm.TapStatusZone();
        _chrome.OnStatusHold2s = () => _vm.HoldStatusZone(); _chrome.OnMenuClick = _vm.OpenManualMenu;

        _title = Reg(s, Txt("Pb09_TitleText", 14, Pal.ContextInkBrush));
        _beamY = Reg(s, Txt("Pb09_BeamActualText", 30, Pal.BodyInkBrush, align: HorizontalAlignment.Center));
        _beamY1 = Reg(s, Txt("Pb09_BeamY1Text", 30, Pal.BodyInkBrush));
        _beamY2 = Reg(s, Txt("Pb09_BeamY2Text", 30, Pal.BodyInkBrush));
        _forceLbl = Txt(null, 26, Pal.BodyInkBrush);
        _forceText = Reg(s, Txt("Pb09_ManualForceText", 26, Pal.BodyInkBrush));
        _axisActual = Reg(s, Txt("Pb09_SelectedAxisActualText", 42, Pal.BodyInkBrush, align: HorizontalAlignment.Center));
        _statusLine = Reg(s, Txt("Pb09_StatusLineText", 13, Pal.ContextInkBrush));

        _beamUpBtn = HoldBtn(s, "Pb09_BeamUpHoldBtn", new IndustrialSvgIcon(IndustrialSvgIcons.Up, Pal.UpTileInkBrush, 72, 82), () => ("BEAM", "UP"));
        _beamUpBtn.Width = 132; _beamUpBtn.Height = 114; _beamUpBtn.Background = Pal.UpTileGrayBrush;

        _scopeLinkBtn = Reg(s, new Button
        {
            Name = "Pb09_BeamScopeLinkedBtn", Theme = Themes.FlatButton, Width = 230, Height = 54,
            Background = ActivePillBg, Foreground = Pal.BodyInkBrush, FontSize = 26, CornerRadius = new(3)
        });
        _scopeLinkBtn.Click += (_, _) => _vm.SelectBeamScope(_vm.IsDualYProfile ? "Y1_Y2_LINKED" : "Y");
        _scopeY1Btn = Gated(s, "Pb09_BeamScopeY1OnlyBtn", "Y1 🔓 Y2", 230, 48, 24, () => _vm.SelectBeamScope("Y1_ONLY"));
        _scopeY2Btn = Gated(s, "Pb09_BeamScopeY2OnlyBtn", "Y1 🔓 Y2", 230, 48, 24, () => _vm.SelectBeamScope("Y2_ONLY"));

        var forceBtn = Gated(s, "Pb09_ManualForceBtn", "Force:—", 86, 34, 14, () => _vm.TryEditManualForce());
        var upClamp = Gated(s, "Pb09_UpperClampBtn", new IndustrialSvgIcon(IndustrialSvgIcons.Punch, Pal.EdgeInkBrush, 42, 54), 60, 64, 16, () => _vm.TryOperateUpperClamp());
        var loClamp = Gated(s, "Pb09_LowerClampBtn", new IndustrialSvgIcon(IndustrialSvgIcons.Die, Pal.EdgeInkBrush, 42, 54), 60, 64, 16, () => _vm.TryOperateLowerClamp());
        var crownBtn = Gated(s, "Pb09_CrowningBtn", "⌒", 74, 48, 32, () => _vm.TryOperateCrowning());
        var rightTab = Gated(s, "Pb09_RightTabBtn", "‹", 32, 84, 24, () => _vm.TryTapRightTab());
        rightTab.Background = Pal.EdgeTabGrayBrush; rightTab.CornerRadius = new(13, 0, 0, 13);

        for (int i = 0; i < 4; i++)
        {
            string id = AxisIds[i];
            var btn = Reg(s, new Button
            {
                Name = $"Pb09_Axis_{id}", Theme = Themes.FlatButton, Width = 88, Height = 50,
                FontSize = 22, Foreground = Pal.BodyInkBrush, CornerRadius = new(3), BorderThickness = new(1), Content = id
            });
            btn.Click += (_, _) => _vm.SelectBackgaugeAxis(id);
            _axisBtns[i] = btn;
        }

        _minusBtn = HoldBtn(s, "Pb09_AxisMinusHoldBtn", "−", () => (_vm.SelectedBackgaugeAxis, "MINUS"));
        StyleJogBtn(_minusBtn, new(3, 0, 0, 3));
        _plusBtn = HoldBtn(s, "Pb09_AxisPlusHoldBtn", "+", () => (_vm.SelectedBackgaugeAxis, "PLUS"));
        StyleJogBtn(_plusBtn, new(0, 3, 3, 0));

        _menuHeaderText = Txt(null, 22, Pal.BodyInkBrush, FontWeight.Bold);
        _menuSubText = Txt(null, 13, Pal.ContextInkBrush, wrap: true);
        _menuRetBtn = MenuBtn(s, "Pb09_MenuReturnBtn", "RETURN", () => _vm.ReturnFromManual());
        _menuStatBtn = MenuBtn(s, "Pb09_MenuStatusBtn", "STATUS", () => _vm.OpenMachineStatusFromMenu());
        _menuCloseBtn = MenuBtn(s, "Pb09_MenuCloseBtn", "CLOSE", _vm.CloseManualMenu);
        _menuModal = BuildMenuModal(s);

        _stopBtn = Reg(s, new Button
        {
            Name = "Pb09_StopBtn", Theme = Themes.TileButton, Width = 140, Height = 114,
            Background = Pal.EmergencyStopRedBrush, Foreground = Pal.WhiteBrush,
            FontSize = 30, FontWeight = FontWeight.Bold, CornerRadius = new(4),
        });
        _stopBtn.Click += (_, _) => _ = _vm.RequestStopAsync();
        _twinBar = new ExternalSimStudioLaunchBar(
            s, buttonName: "Pb09_ExternalTwinBtn", statusName: "Pb09_ExternalTwinStatusText",
            config: externalSimConfig, probe: healthProbe, host: externalSimHost, showStatusText: false);
        InitLive3D(s, nativeStore, streamClient);

        _chrome.BodyHost.Content = BuildCanvas(forceBtn, upClamp, loClamp, crownBtn, rightTab);
        Place(_chrome.OverlayHost, _menuModal, Pal.LeftRailWidth, Pal.TopBarHeight);
        Place(_chrome.OverlayHost, _stopBtn, 1134, 642);
        Content = _chrome;

        PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) _vm.SetViewVisible(IsVisible); };
        KeyDown += (_, e) => { if (!e.Handled && e.Key == Key.Escape && _vm.IsManualMenuOpen) { _vm.CloseManualMenu(); e.Handled = true; } };
        AttachedToVisualTree += OnAttached;
        DetachedFromVisualTree += OnDetached;
        Refresh();
    }

    public Pb09ManualViewModel ViewModel => _vm;
    public ExternalSimStudioLaunchBar ExternalTwinBar => _twinBar;
    public bool IsLive3DOpen => _isLive3dOpen;
    public Button Live3DToggleButton => _live3dToggleBtn;
    public OpenGlScene3DControl Live3DViewport => _live3dViewport;

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _vm.AttachView(IsVisible);
        if (TopLevel.GetTopLevel(this) is WindowBase w && !ReferenceEquals(_win, w))
        { if (_win is not null) _win.Deactivated -= OnWinBlur; _win = w; _win.Deactivated += OnWinBlur; }
        if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; }
        Refresh();
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_win is not null) { _win.Deactivated -= OnWinBlur; _win = null; }
        if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; }
        if (_isLive3dOpen) ToggleLive3D(false);
        _live3dViewport.ReleaseReservation();
        _twinBar.DeactivateExternalTwin();
        _vm.DetachView();
    }

    private void OnWinBlur(object? sender, EventArgs e) => _vm.TerminateHold("WINDOW_BLUR");
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        _chrome.Refresh(_vm.Shell);
        var loc = _vm.Shell.Localizer;
        bool isEn = loc.CurrentLanguage == "EN", dual = _vm.IsDualYProfile, menuNow = _vm.IsManualMenuOpen;

        _title.Text = loc["pb09.title"];
        AutomationProperties.SetName(_chrome.MenuButton, loc["pb09.menu"]);
        AutomationProperties.SetName(_beamUpBtn, loc["pb09.up"]);
        _stopBtn.Content = loc["pb09.stop"]; _stopBtn.IsEnabled = true;

        _menuHeaderText.Text = isEn ? "Manual Menu" : "Menu Manual";
        _menuSubText.Text = isEn ? "Target proposal · no OEM popup screenshot" : "Đề xuất đích · chưa có ảnh popup OEM tương ứng";
        _menuRetBtn.Content = loc["pb09.return"]; _menuStatBtn.Content = loc["pb09.status"]; _menuCloseBtn.Content = loc["pb09.close"];

        _beamY.IsVisible = !dual; _beamY.Text = $"Y  {_vm.BeamYDisplay}";
        _beamY1.IsVisible = _beamY2.IsVisible = dual;
        _beamY1.Text = $"Y1  {_vm.BeamY1Display}"; _beamY2.Text = $"Y2  {_vm.BeamY2Display}";
        _scopeLinkBtn.Content = dual ? "Y1 🔒 Y2" : "Y";
        _scopeY1Btn.IsVisible = _scopeY2Btn.IsVisible = dual;
        _forceLbl.Text = isEn ? "Force" : "Lực"; _forceText.Text = _vm.ManualForceDisplay;

        for (int i = 0; i < 4; i++)
        {
            bool sel = _vm.SelectedBackgaugeAxis == AxisIds[i];
            _axisBtns[i].Content = sel ? $"▶{AxisIds[i]}" : AxisIds[i];
            _axisBtns[i].Background = sel ? ActivePillBg : InactivePillBg;
            _axisBtns[i].BorderBrush = sel ? ActivePillBorder : Brushes.Transparent;
        }
        _axisActual.Text = $"{_vm.SelectedAxisActualDisplay} mm";
        _statusLine.Text = _vm.StatusLineDisplay;
        _menuModal.IsVisible = menuNow;
        if (menuNow && !_wasMenuOpen) _menuRetBtn.Focus();
        _wasMenuOpen = menuNow;

        _live3dToggleBtn.Background = _isLive3dOpen ? Pal.ConfirmButtonBackgroundBrush : Pal.BottomTileTealBrush;
        _live3dToggleBtn.Foreground = _isLive3dOpen ? Pal.ConfirmButtonInkBrush : Pal.WhiteBrush;
        if (_isLive3dOpen)
        {
            string beam = dual ? $"Y1:{_vm.BeamY1Display} Y2:{_vm.BeamY2Display}" : $"Y:{_vm.BeamYDisplay}";
            _live3dHudText.Text = $"3D LIVE | {beam} | {_vm.SelectedBackgaugeAxis}:{_vm.SelectedAxisActualDisplay}";
            _live3dViewport.SyncScene(_vm.Shell.LatestSnapshot?.CurrentScene, SceneCameraState.Default, _vm.ActiveHold is not null, _vm.Shell.NowMonoMs);
        }
    }
}
