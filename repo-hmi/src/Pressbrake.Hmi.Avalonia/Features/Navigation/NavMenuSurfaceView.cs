using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;

namespace Pressbrake.Hmi.Avalonia.Features.Navigation;

public sealed class NavMenuScreenModule : IScreenModule
{
    public string ScreenId => "NAV-MENU";
    public Type ViewModelType => typeof(NavMenuViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new NavMenuView((NavMenuViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 contextual navigation overlay matching NAV-MENU-B01
/// (comparison-root/more/service.png) over a dimmed read-only Numerical caller backdrop.
/// </summary>
public sealed class NavMenuSurfaceView : UserControl
{
    private static readonly (string Id, string Key)[] AllItems =
    [
        ("NM01", "nav.manual"), ("NM02", "nav.more"), ("NM03", "nav.quit"),
        ("NM04", "nav.prefs"), ("NM05", "nav.service"), ("NM06", "nav.transfer"),
        ("NM07", "nav.params"), ("NM08", "nav.info"), ("NM09", "nav.stats"),
        ("NM10", "nav.logs"), ("NM11", "nav.backup"),
    ];

    private readonly NavMenuViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly Dictionary<string, Button> _itemButtons = new(StringComparer.Ordinal);
    private readonly StackPanel _itemsPanel;
    private readonly Button _backCloseBtn;
    private readonly TextBlock _tierTitleText;
    private readonly TextBlock _gateNoticeText;
    private readonly Border _gateNoticeBanner;
    private readonly TextBlock _partNameText, _materialText, _thicknessText, _stepIndexText, _stepTotalText;
    private readonly TextBlock _modeText, _punchText, _dieText, _angleText, _y1RowText, _y2RowText;
    private readonly TextBlock _xNomText, _rNomText, _z1NomText, _z2NomText, _runSubText;
    private bool _subscribed;

    public NavMenuSurfaceView(NavMenuViewModel vm, INameScope? sharedScope = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm;
        Width = IndustrialPalette.ViewportWidth;
        Height = IndustrialPalette.ViewportHeight;

        var scope = sharedScope ?? new NameScope();
        NameScope.SetNameScope(this, scope);

        _chrome = new IndustrialShellChromeView(_vm.Shell) { OnMenuClick = () => _vm.BackOrClose() };
        var font = new FontFamily(IndustrialPalette.DefaultFontFamily);
        var bg = new Canvas { Width = Width, Height = Height, IsHitTestVisible = false };

        _partNameText = AddText(bg, 114, 37, 25, IndustrialPalette.BodyInkBrush, font, maxWidth: 372);
        AddIcon(bg, IndustrialSvgIcons.Material, IndustrialPalette.BodyInkBrush, 26, 18, 500, 41);
        _materialText = AddText(bg, 534, 36, 23, IndustrialPalette.BodyInkBrush, font, maxWidth: 162);
        _thicknessText = AddText(bg, 708, 39, 25, IndustrialPalette.BodyInkBrush, font);

        _stepIndexText = AddText(bg, 140, 84, 64, IndustrialPalette.BodyInkBrush, font);
        _stepTotalText = AddText(bg, 184, 118, 27, IndustrialPalette.BodyInkBrush, font);
        AddText(bg, 304, 84, 34, IndustrialPalette.ModeInkBrush, font, "⟳");
        _modeText = AddText(bg, 294, 126, 12, IndustrialPalette.ModeInkBrush, font);
        AddText(bg, 428, 94, 15, IndustrialPalette.XModeInkBrush, font, "REL\nABS");
        AddText(bg, 566, 86, 37, IndustrialPalette.StationInkBrush, font, "▦");
        AddIcon(bg, IndustrialSvgIcons.Punch, IndustrialPalette.BodyInkBrush, 34, 49, 812, 84);
        _punchText = AddText(bg, 858, 96, 22, IndustrialPalette.BodyInkBrush, font, maxWidth: 166);
        AddIcon(bg, IndustrialSvgIcons.Die, IndustrialPalette.BodyInkBrush, 34, 49, 1034, 84);
        _dieText = AddText(bg, 1080, 96, 22, IndustrialPalette.BodyInkBrush, font, maxWidth: 186);

        AddIcon(bg, IndustrialSvgIcons.Angle, IndustrialPalette.BodyInkBrush, 86, 75, 171, 179);
        _angleText = AddText(bg, 372, 180, 64, IndustrialPalette.BodyInkBrush, font);
        _y1RowText = AddText(bg, 636, 194, 20, IndustrialPalette.YReadInkBrush, font);
        _y2RowText = AddText(bg, 636, 228, 20, IndustrialPalette.YReadInkBrush, font);
        AddIcon(bg, IndustrialSvgIcons.Corrections, IndustrialPalette.CorrectionsInkBrush, 76, 66, 860, 191);

        AddIcon(bg, IndustrialSvgIcons.Stop, IndustrialPalette.BodyInkBrush, 62, 32, 140, 286);
        _xNomText = AddAxisBackdrop(bg, 214, 280, "X", null, font);
        _rNomText = AddAxisBackdrop(bg, 139, 371, "R", IndustrialSvgIcons.R, font);
        _z1NomText = AddAxisBackdrop(bg, 559, 280, "Z1", IndustrialSvgIcons.Z1, font);
        _z2NomText = AddAxisBackdrop(bg, 559, 371, "Z2", IndustrialSvgIcons.Z2, font);
        AddText(bg, 1040, 300, 14, IndustrialPalette.UnitInkBrush, font, "mm");

        AddEdgeTab(bg, 363, font);
        AddEdgeTab(bg, 516, font);
        AddTile(bg, 130, 132, IndustrialPalette.UpTileGrayBrush, IndustrialSvgIcons.Up, IndustrialPalette.UpTileInkBrush);
        AddTile(bg, 264, 132, IndustrialPalette.BottomTileTealBrush, IndustrialSvgIcons.List, IndustrialPalette.BottomTileInkBrush);
        AddTile(bg, 398, 132, IndustrialPalette.BottomTileTealBrush, IndustrialSvgIcons.Gauge, IndustrialPalette.GaugeInkBrush);
        AddFKey(bg, 800, 644, "F1", font);
        AddFKey(bg, 867, 644, "F2", font);
        AddFKey(bg, 800, 702, "F3", font);
        AddFKey(bg, 867, 702, "F4", font);
        AddTile(bg, 934, 132, IndustrialPalette.AttributesLimeBrush, IndustrialSvgIcons.Attributes, IndustrialPalette.AttributesInkBrush);
        AddText(bg, 1084, 650, 30, IndustrialPalette.RailTealBrush, font, "▶\n◀");

        _runSubText = new TextBlock { Foreground = IndustrialPalette.WhiteBrush, FontSize = 12, FontFamily = font, HorizontalAlignment = HorizontalAlignment.Center };
        var runLabel = new TextBlock { Text = "INDEX", Foreground = IndustrialPalette.WhiteBrush, FontSize = 31, FontWeight = FontWeight.SemiBold, FontFamily = font, HorizontalAlignment = HorizontalAlignment.Center };
        var runStack = new StackPanel
        {
            Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = { runLabel, _runSubText },
        };
        AddControl(bg, new Border { Width = 138, Height = 114, Background = IndustrialPalette.RunGreenBrush, CornerRadius = new(3), Child = runStack }, 1138, 644);
        _chrome.BodyHost.Content = bg;

        var dimBtn = new Button
        {
            Theme = IndustrialControlThemes.FlatButton, Width = IndustrialPalette.ContentWidth,
            Height = IndustrialPalette.ContentHeight, Background = IndustrialPalette.MenuDimVeilBrush,
        };
        dimBtn.Click += (_, _) => _vm.BackOrClose();
        AddControl(_chrome.OverlayHost, dimBtn, IndustrialPalette.LeftRailWidth, IndustrialPalette.TopBarHeight);

        _tierTitleText = DesignNameScope.Register(scope, new TextBlock { Name = "NavMenu_TierTitleText", IsVisible = false, FontFamily = font });
        AddControl(_chrome.OverlayHost, _tierTitleText, IndustrialPalette.LeftRailWidth, IndustrialPalette.TopBarHeight);

        _gateNoticeText = DesignNameScope.Register(scope, new TextBlock
        {
            Name = "NavMenu_GateNoticeText", Foreground = IndustrialPalette.ErrorInkBrush, FontSize = 16, FontFamily = font, TextWrapping = TextWrapping.Wrap,
        });
        _gateNoticeBanner = IndustrialModalCard.CreateErrorBanner(_gateNoticeText);
        _gateNoticeBanner.Width = IndustrialPalette.NavMenuWidth;
        _gateNoticeBanner.Margin = default;
        AddControl(_chrome.OverlayHost, _gateNoticeBanner, IndustrialPalette.LeftRailWidth, 40);

        _itemsPanel = DesignNameScope.Register(scope, new StackPanel { Name = "NavMenu_ItemsPanel", Width = IndustrialPalette.NavMenuWidth, Orientation = Orientation.Vertical });
        foreach (var (id, _) in AllItems)
        {
            string captured = id;
            var row = IndustrialModalCard.CreateMenuRow(
                string.Empty, MenuRowKind.Standard, IndustrialPalette.NavMenuWidth,
                $"NavMenu_Item_{captured}", scope, () => _vm.SelectItem(captured));
            _itemButtons[captured] = row;
            _itemsPanel.Children.Add(row);
        }
        AddControl(_chrome.OverlayHost, _itemsPanel, IndustrialPalette.LeftRailWidth, 572);

        _backCloseBtn = DesignNameScope.Register(scope, new Button { Name = "NavMenu_BackCloseBtn", Theme = IndustrialControlThemes.ContextualMenuRowButton });
        _backCloseBtn.Click += (_, _) => _vm.BackOrClose();
        _chrome.OverlayHost.Children.Add(_backCloseBtn);
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; } };
        Refresh();
    }

    public NavMenuViewModel ViewModel => _vm;

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh();
        else Dispatcher.UIThread.Post(Refresh);
    }

    public void Refresh()
    {
        var shell = _vm.Shell;
        var loc = shell.Localizer;
        bool isEn = loc.CurrentLanguage == "EN";
        _chrome.Refresh(shell);

        var wp = shell.WorkingPart;
        int bendIdx = wp is null ? 0 : Math.Max(0, wp.Bends.FindIndex(b => b.BendId == shell.ActiveBendId));
        var ab = wp is not null && wp.Bends.Count > 0 ? wp.Bends[Math.Min(bendIdx, wp.Bends.Count - 1)] : null;
        _chrome.PrevButton.IsVisible = bendIdx > 0;

        _partNameText.Text = wp is null ? "DEMO-3MM" : wp.Name + (shell.IsPartDirty ? " *" : string.Empty);
        _materialText.Text = wp is null
            ? (isEn ? "Steel" : "Thép")
            : shell.Materials.GetMaterial(wp.MaterialId)?.Name ?? wp.MaterialId;
        _thicknessText.Text = wp is null ? "3.00 mm" : $"{TickNumberParser.FormatTicks(wp.ThicknessTicks, 2)} mm";
        _stepIndexText.Text = (bendIdx + 1).ToString();
        _stepTotalText.Text = $"/{Math.Max(1, wp?.Bends.Count ?? 1)}";
        _modeText.Text = shell.OperatingMode;
        _punchText.Text = ab?.PunchId ?? wp?.PunchId ?? "BIU-013";
        _dieText.Text = ab?.DieId ?? wp?.DieId ?? "OZU-013";
        _angleText.Text = ab is null ? "90.0°" : $"{TickNumberParser.FormatTicks(ab.AngleTicks, 1)}°";
        bool dual = shell.CurrentProfileCode != "Y";
        _y1RowText.Text = dual ? "Y1      —      0.00" : "Y       —      0.00";
        _y2RowText.Text = "Y2      —      0.00";
        _y2RowText.IsVisible = dual;
        _xNomText.Text = ab is null ? "100.00" : TickNumberParser.FormatTicks(ab.XTicks, 2);
        _rNomText.Text = ab is null ? "20.00" : TickNumberParser.FormatTicks(ab.RTicks, 2);
        _z1NomText.Text = ab is null ? "40.00" : TickNumberParser.FormatTicks(ab.Z1Ticks, 2);
        _z2NomText.Text = ab is null ? "160.00" : TickNumberParser.FormatTicks(ab.Z2Ticks, 2);
        _runSubText.Text = isEn ? "SIMULATION" : "MÔ PHỎNG";

        _tierTitleText.Text = loc[_vm.TierTitleKey];
        var visibleIds = _vm.VisibleItems.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var (id, key) in AllItems)
        {
            var btn = _itemButtons[id];
            bool visible = visibleIds.Contains(id);
            btn.IsVisible = visible;
            if (!visible) continue;
            string label = loc[key];
            btn.Content = label;
            btn.FontSize = label.Length > 20 ? 30d : label.Length > 16 ? 33d : 37d;
        }

        double menuTop = _vm.CurrentTier == "SERVICE" ? 444 : 572;
        Canvas.SetTop(_itemsPanel, menuTop);

        if (_vm.CurrentTier == "ROOT")
        {
            Canvas.SetLeft(_backCloseBtn, 7);
            Canvas.SetTop(_backCloseBtn, 657);
            _backCloseBtn.Width = 86;
            _backCloseBtn.Height = 100;
            _backCloseBtn.Theme = IndustrialControlThemes.FlatButton;
            _backCloseBtn.Background = Brushes.Transparent;
            _backCloseBtn.BorderThickness = default;
            _backCloseBtn.Padding = default;
            _backCloseBtn.Content = string.Empty;
        }
        else
        {
            Canvas.SetLeft(_backCloseBtn, IndustrialPalette.LeftRailWidth);
            Canvas.SetTop(_backCloseBtn, menuTop - IndustrialPalette.MenuRowHeight);
            _backCloseBtn.Width = IndustrialPalette.NavMenuWidth;
            _backCloseBtn.Height = IndustrialPalette.MenuRowHeight;
            _backCloseBtn.Theme = IndustrialControlThemes.ContextualMenuRowButton;
            _backCloseBtn.ClearValue(TemplatedControl.BackgroundProperty);
            _backCloseBtn.ClearValue(TemplatedControl.BorderThicknessProperty);
            _backCloseBtn.Padding = new Thickness(88, 0, 15, 0);
            _backCloseBtn.Content = "↩";
        }
        _backCloseBtn.IsVisible = true;
        _backCloseBtn.IsEnabled = true;

        _gateNoticeText.Text = _vm.LastGateCode ?? string.Empty;
        _gateNoticeBanner.IsVisible = !string.IsNullOrEmpty(_vm.LastGateCode);
    }

    private static TextBlock AddText(
        Canvas host, double x, double y, double size, IBrush fg, FontFamily font,
        string text = "", double? maxWidth = null)
    {
        var tb = new TextBlock { Text = text, FontSize = size, Foreground = fg, FontFamily = font };
        if (maxWidth.HasValue) { tb.MaxWidth = maxWidth.Value; tb.TextTrimming = TextTrimming.CharacterEllipsis; }
        AddControl(host, tb, x, y);
        return tb;
    }

    private static void AddIcon(Canvas host, SvgIconSpec spec, IBrush fg, double w, double h, double x, double y) =>
        AddControl(host, new IndustrialSvgIcon(spec, fg, w, h), x, y);

    private static TextBlock AddAxisBackdrop(Canvas host, double x, double y, string label, SvgIconSpec? icon, FontFamily font)
    {
        if (icon is not null) AddIcon(host, icon, IndustrialPalette.BodyInkBrush, 52, 36, x + 14, y);
        AddText(host, icon is null ? x : x + 32, y + 40, 17, IndustrialPalette.BodyInkBrush, font, label);
        double valX = icon is null ? x + 28 : x + 84;
        var nom = AddText(host, valX, y, 44, IndustrialPalette.BodyInkBrush, font, "0.00");
        AddText(host, valX + 52, y + 52, 22, IndustrialPalette.AxisActualInkBrush, font, "—");
        AddText(host, valX + 180, y + 20, 19, IndustrialPalette.AxisCorrectionInkBrush, font, "0.00");
        return nom;
    }

    private static void AddTile(Canvas host, double x, double width, IBrush bg, SvgIconSpec spec, IBrush fg) =>
        AddControl(host, new Border { Width = width, Height = 114, Background = bg, CornerRadius = new(3), Child = new IndustrialSvgIcon(spec, fg, 70, 80) }, x, 644);

    private static void AddFKey(Canvas host, double x, double y, string label, FontFamily font) =>
        AddControl(host, new Border { Width = 64, Height = 55, Background = IndustrialPalette.BottomTileTealBrush, CornerRadius = new(3), Child = CenteredText(label, 18, IndustrialPalette.FKeyInkBrush, font) }, x, y);

    private static void AddEdgeTab(Canvas host, double top, FontFamily font) =>
        AddControl(host, new Border { Width = 30, Height = 84, Background = IndustrialPalette.EdgeTabGrayBrush, CornerRadius = new(13, 0, 0, 13), Child = CenteredText("‹", 23, IndustrialPalette.EdgeInkBrush, font) }, 1250, top);

    private static TextBlock CenteredText(string text, double size, IBrush fg, FontFamily font) => new()
    {
        Text = text, FontSize = size, Foreground = fg, FontFamily = font,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };

    private static void AddControl(Canvas host, Control control, double left, double top)
    {
        Canvas.SetLeft(control, left);
        Canvas.SetTop(control, top);
        host.Children.Add(control);
    }
}
