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
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using HA = Avalonia.Layout.HorizontalAlignment;
using VA = Avalonia.Layout.VerticalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Preferences;

/// <summary>
/// Vertical Strangler screen module for approved PB11-P1..P4 and PB11-CLOCK baselines.
/// </summary>
public sealed class Pb11PreferencesScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb11PreferencesScreenModule());

    public string ScreenId => "PB11";
    public IReadOnlyList<string> AdditionalScreenIds => ["PB11-P1", "PB11-P2", "PB11-P3", "PB11-P4", "PB11-CLOCK"];
    public Type ViewModelType => typeof(Pb11PreferencesViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb11PreferencesView((Pb11PreferencesViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 CybTouch Sky-Blue surface for PB11-P1..P4 and PB11-CLOCK.
/// </summary>
public sealed class Pb11PreferencesSurfaceView : UserControl
{
    private static readonly string[] MonthsEn =
        ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    private readonly Pb11PreferencesViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly Pb11PagesRefs _pages;
    private readonly TextBlock _title, _prov, _notice, _clockFooter, _dirtyPrompt;
    private readonly Button _cleanBtn, _saveBtn, _cancelBtn, _dirtySaveBtn, _dirtyRevertBtn, _dirtyStayBtn;
    private readonly IndustrialModalCard _dirtyCard;
    private readonly Border _dirtyModal;
    private bool _subscribed, _syncing;

    public Pb11PreferencesSurfaceView(Pb11PreferencesViewModel vm, INameScope? sharedScope = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        var scope = sharedScope ?? new NameScope();
        NameScope.SetNameScope(this, scope);

        _chrome = Pb11SkyUi.CreateChrome(_vm.Shell, scope, "Pb11",
            () => _vm.NextPage(), () => _vm.PreviousPage(), () => _vm.TapStatusZone(),
            () => _vm.HoldStatusZone(), () => _vm.ExitToMenu());

        var font = new FontFamily(Pal.DefaultFontFamily);
        _title = Pb11SkyUi.Text(scope, "Pb11_TitleText", font, 28, Pal.BodyInkBrush);
        _prov = Pb11SkyUi.Text(scope, "Pb11_ProvenanceText", font, 13, Pal.ContextInkBrush, HA.Right, new(0, 0, 48, 0));
        var header = Pb11SkyUi.RowGrid("*,Auto", 12, new(0, 0, 0, 10), _title, _prov);

        _pages = Pb11PreferencesPagesBuilder.Build(_vm, scope, () => _syncing);
        var pageHost = new Grid { Children = { _pages.P1, _pages.P2, _pages.P3, _pages.P4, _pages.Clock } };

        _saveBtn = Pb11SkyUi.ActionBtn(scope, "Pb11_SaveBtn", "SAVE", true, () => _vm.SavePage());
        _cancelBtn = Pb11SkyUi.ActionBtn(scope, "Pb11_CancelBtn", "CANCEL", false, _vm.CancelPageEdits);
        _notice = Pb11SkyUi.Text(scope, "Pb11_NoticeText", font, 14, Pal.ErrorInkBrush);
        _notice.FontWeight = FontWeight.SemiBold;
        _clockFooter = Pb11SkyUi.Text(scope, "Pb11_ClockFooterText", font, 14, Pal.ClockInkBrush, HA.Right);
        var bottomBar = Pb11SkyUi.RowGrid("Auto,Auto,*,Auto", 12, new(0, 8, 0, 0), _saveBtn, _cancelBtn, _notice, _clockFooter);

        var workLayout = Pb11SkyUi.FrameGrid(header, pageHost, bottomBar);
        (var bodyCanvas, _cleanBtn) = Pb11SkyUi.BuildSkyWorkspace(workLayout, new(44, 18, 40, 14), "Pb11_CleanScreenBtn", scope, () => _vm.StartScreenCleaning());
        _chrome.BodyHost.Content = bodyCanvas;

        _dirtySaveBtn = IndustrialModalCard.CreateActionButton("Save", ActionButtonKind.Confirm, "Pb11_DirtySaveBtn", scope, () => _vm.DirtyGuardSaveAndProceed());
        _dirtyRevertBtn = IndustrialModalCard.CreateActionButton("Cancel", ActionButtonKind.Cancel, "Pb11_DirtyRevertBtn", scope, () => _vm.DirtyGuardCancelAndProceed());
        _dirtyStayBtn = IndustrialModalCard.CreateActionButton("Stay", ActionButtonKind.Primary, "Pb11_DirtyStayBtn", scope, _vm.DismissDirtyGuard);
        _dirtyModal = Pb11SkyUi.Modal(scope, "Pb11_DirtyGuardModal", "Unsaved preferences", _vm.DismissDirtyGuard, out _dirtyCard, out _dirtyPrompt, _dirtySaveBtn, _dirtyRevertBtn, _dirtyStayBtn);
        _chrome.OverlayHost.Children.Add(_dirtyModal);
        Content = _chrome;

        KeyDown += OnSurfaceKeyDown;
        AttachedToVisualTree += (_, _) => { if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; } };
        Refresh();
    }

    public Pb11PreferencesViewModel ViewModel => _vm;
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        _syncing = true;
        try
        {
            var loc = _vm.Shell.Localizer; bool isEn = loc.CurrentLanguage == "EN"; string p = _vm.PageId;
            _chrome.Refresh(_vm.Shell);
            Pb11SkyUi.SyncChromeNames(_chrome, _cleanBtn, loc);

            _title.Text = loc[p switch { "PB11-P2" => "pb11.p2", "PB11-P3" => "pb11.p3", "PB11-P4" => "pb11.p4", "PB11-CLOCK" => "pb11.clock", _ => "pb11.p1" }];
            _prov.Text = _vm.ProvenanceBannerText; _clockFooter.Text = _vm.ClockDisplayText;
            _pages.FirstBootText.Text = $"FirstBoot:{_vm.Shell.FirstBootPinRequired} · {_vm.Shell.CurrentRole}";
            _saveBtn.Content = loc["kp.save"]; _cancelBtn.Content = loc["kp.cancel"];
            _chrome.PrevButton.IsVisible = _vm.IsPreviousVisible; _chrome.NextButton.IsVisible = _vm.IsNextVisible;
            _chrome.MenuButton.IsVisible = p != "PB11-CLOCK";

            _pages.P1.IsVisible = p == "PB11-P1"; _pages.P2.IsVisible = p == "PB11-P2";
            _pages.P3.IsVisible = p == "PB11-P3"; _pages.P4.IsVisible = p == "PB11-P4";
            _pages.Clock.IsVisible = p == "PB11-CLOCK";
            foreach (var (lbl, vi, en) in _pages.Labels) lbl.Text = isEn ? en : vi;
            foreach (var (btn, vi, en) in _pages.ButtonLabels) btn.Content = isEn ? en : vi;

            _pages.LangBtn.Content = loc.CurrentLanguage;
            _pages.ForceBtn.Content = _vm.BufferForceUnitPair == "SI_KN" ? "kN + kN/m" : "— / —";
            Pb11SkyUi.ApplyPillState(_pages.ForceBtn, _vm.BufferForceUnitPair == "SI_KN");
            _pages.ProfileBtn.Content = $"Profile:{_vm.Shell.CurrentProfileCode}";

            SyncBox(_pages.SetupPin, _vm.SetupPinInput); SyncBox(_pages.ServicePin, _vm.ServicePinInput);
            SyncBox(_pages.ServiceKey, _vm.ServiceKeyInput); SyncBox(_pages.NewPin, _vm.NewPinInput);
            SyncBox(_pages.RearRetract, _vm.BufferRearRetractRaw);

            Pb11SkyUi.ApplyPillState(_pages.UpHold, _vm.BufferUpMode == "UPWARD_HOLD");
            _pages.CntDirBtn.Content = _vm.BufferCounterDirection; _pages.CntResBtn.Content = _vm.BufferCounterRestart;
            Pb11SkyUi.ApplyPillState(_pages.PartsMain, _vm.BufferPartsDirAlias == "PARTS_MAIN");
            Pb11SkyUi.ApplyPillState(_pages.PartsTrain, _vm.BufferPartsDirAlias == "PARTS_TRAINING");
            Pb11SkyUi.ApplyPillState(_pages.ToolsMain, _vm.BufferToolsDirAlias == "TOOLS_MAIN");
            Pb11SkyUi.ApplyPillState(_pages.ToolsTrain, _vm.BufferToolsDirAlias == "TOOLS_TRAINING");

            RefreshClockFields(isEn);
            _notice.Text = _vm.LastErrorCode ?? _vm.LastGateNoticeCode ?? string.Empty;
            _notice.Foreground = _vm.LastErrorCode is not null ? Pal.ErrorInkBrush : Pal.ClockInkBrush;

            _dirtyCard.Title = isEn ? "Unsaved preferences" : "Thay đổi chưa lưu";
            _dirtyPrompt.Text = isEn ? "Save or discard edits on this preferences page before leaving?" : "Lưu hoặc hủy các thay đổi trên trang tùy chọn này trước khi rời đi?";
            _dirtySaveBtn.Content = loc["kp.save"]; _dirtyRevertBtn.Content = loc["kp.cancel"];
            _dirtyStayBtn.Content = isEn ? "Stay" : "Ở lại"; _dirtyModal.IsVisible = _vm.IsDirtyGuardOpen;
        }
        finally { _syncing = false; }
    }

    private void RefreshClockFields(bool isEn)
    {
        _pages.TzBtn.Content = _vm.BufferTimezone;
        _pages.ClockDisplayText.Text = FormattableString.Invariant(
            $"{_vm.ClockYear:D4}-{_vm.ClockMonth:D2}-{_vm.ClockDay:D2} {_vm.ClockHour:D2}:{_vm.ClockMinute:D2}:{_vm.ClockSecond:D2} [{_vm.SelectedClockField}]");

        int mIdx = Math.Clamp(_vm.ClockMonth, 1, 12) - 1;
        (string Id, string Text)[] vals =
        [
            ("Hour", $"{_vm.ClockHour:D2}"), ("Minute", $"{_vm.ClockMinute:D2}"), ("Second", $"{_vm.ClockSecond:D2}"),
            ("Day", $"{_vm.ClockDay:D2}"), ("Month", isEn ? MonthsEn[mIdx] : $"Tháng {_vm.ClockMonth}"), ("Year", $"{_vm.ClockYear:D4}"),
        ];
        foreach (var (fid, text) in vals)
        {
            var btn = _pages.ClockFields[fid];
            bool sel = string.Equals(_vm.SelectedClockField, fid, StringComparison.Ordinal);
            btn.Content = text;
            btn.Background = sel ? Pb11SkyUi.ClockSelectedFill : Brushes.Transparent;
            btn.BorderBrush = sel ? Pal.SkyPrimaryBtnTealBrush : Brushes.Transparent;
        }
    }

    private static void SyncBox(TextBox box, string value) { if (box.Text != value) box.Text = value; }

    private void OnSurfaceKeyDown(object? sender, KeyEventArgs e)
    { if (!e.Handled && e.Key == Key.Escape && _vm.IsDirtyGuardOpen) { _vm.DismissDirtyGuard(); e.Handled = true; } }
}

internal static class Pb11SkyUi
{
    internal static readonly IBrush SkyCardFill = new ImmutableSolidColorBrush(Color.FromRgb(0x9A, 0xB9, 0xD5));
    internal static readonly IBrush SkyPillFill = new ImmutableSolidColorBrush(Color.FromRgb(0x92, 0xB3, 0xCF));
    internal static readonly IBrush ClockSelectedFill = new ImmutableSolidColorBrush(Color.FromRgb(0xC5, 0xDF, 0xEB));

    private static readonly SvgIconSpec CleanCornerIcon = new("clean-corner", 36, 36,
    [
        new SvgPathLayer("M2 2 L34 2 L34 34 Z", FixedFillHex: "#CBDCE9", FixedStrokeHex: "#6F8EA7", StrokeThickness: 1.5),
        new SvgPathLayer("M11 6 L30 6 L30 25", FixedStrokeHex: "#8AA6BD", StrokeThickness: 1.5),
    ]);

    internal static IndustrialShellChromeView CreateChrome(
        KioskShellViewModel shell, INameScope scope, string pfx,
        Action onNext, Action onPrev, Action onStatus, Action onHold, Action onMenu)
    {
        var names = new IndustrialShellChromeNames(NextName: $"{pfx}_NextBtn", PrevName: $"{pfx}_PrevBtn", StatusName: $"{pfx}_StatusZoneBtn", MenuName: $"{pfx}_MenuBtn");
        var chrome = new IndustrialShellChromeView(shell, scope, names) { OnNextClick = onNext, OnPrevClick = onPrev, OnStatusClick = onStatus, OnStatusHold2s = onHold, OnMenuClick = onMenu };
        chrome.PbEmblemButton.IsVisible = false;
        return chrome;
    }

    internal static void SyncChromeNames(IndustrialShellChromeView c, Button clean, HmiLocalizer loc)
    {
        AutomationProperties.SetName(c.MenuButton, loc["pb09.menu"]); AutomationProperties.SetName(clean, loc["pb11.clean"]);
        AutomationProperties.SetName(c.PrevButton, loc["pb11.prev"]); AutomationProperties.SetName(c.NextButton, loc["pb11.next"]);
    }

    internal static (Canvas Body, Button CleanBtn) BuildSkyWorkspace(Control content, Thickness pad, string cleanName, INameScope? scope, Action onClean)
    {
        var sky = new Border { Width = Pal.ContentWidth, Height = Pal.ContentHeight, Background = Pal.SkyCanvasBrush, Padding = pad, Child = content };
        var body = new Canvas { Width = Pal.ViewportWidth, Height = Pal.ViewportHeight, Background = Pal.SkyCanvasBrush };
        Canvas.SetLeft(sky, Pal.LeftRailWidth); Canvas.SetTop(sky, Pal.TopBarHeight); body.Children.Add(sky);
        var clean = DesignNameScope.Register(scope, new Button
        {
            Name = cleanName, Theme = IndustrialControlThemes.FlatButton, Width = 36, Height = 36,
            Content = new IndustrialSvgIcon(CleanCornerIcon, width: 32, height: 32),
        });
        clean.Click += (_, _) => onClean();
        Canvas.SetLeft(clean, 1236); Canvas.SetTop(clean, 36); body.Children.Add(clean);
        return (body, clean);
    }

    internal static Button ActionBtn(INameScope? scope, string name, string text, bool primary, Action tap) =>
        TileBtn(scope, name, text, 18, new(22, 11), tap, bg: primary ? Pal.SkyPrimaryBtnTealBrush : Pal.SkySecondaryBtnBrush);

    internal static Button TileBtn(INameScope? scope, string name, string text, double fs, Thickness pad, Action tap, double w = double.NaN, double h = double.NaN, IBrush? bg = null)
    {
        var b = DesignNameScope.Register(scope, new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton, Width = w, Height = h, Padding = pad,
            Background = bg ?? Pal.SkySecondaryBtnBrush, Foreground = Pal.WhiteBrush, FontSize = fs, CornerRadius = new(2), Content = text,
        });
        b.Click += (_, _) => tap();
        return b;
    }

    internal static TextBox TextBox(INameScope? scope, string name, double w, Func<bool> isSyncing, Action<string> onEdit, string? wm = null)
    {
        var tb = DesignNameScope.Register(scope, new TextBox
        {
            Name = name, Width = w, MinHeight = 30, Background = Pal.WhiteBrush, Foreground = Pal.InputInkBrush,
            BorderBrush = Pal.SkyPanelBorderBrush, BorderThickness = new(1), CornerRadius = new(2), Padding = new(8, 4), FontSize = 14, Watermark = wm,
        });
        tb.TextChanged += (_, _) => { if (!isSyncing()) onEdit(tb.Text ?? string.Empty); };
        return tb;
    }

    internal static TextBlock Text(
        INameScope? scope, string name, FontFamily font, double size, IBrush fg, HA hAlign = HA.Left, Thickness margin = default) =>
        DesignNameScope.Register(scope, new TextBlock
        { Name = name, FontFamily = font, FontSize = size, Foreground = fg, Margin = margin, HorizontalAlignment = hAlign, VerticalAlignment = VA.Center, TextTrimming = TextTrimming.CharacterEllipsis });

    internal static Border Modal(
        INameScope? scope, string name, string title, Action onClose,
        out IndustrialModalCard card, out TextBlock prompt, params Control[] buttons)
    {
        prompt = IndustrialModalCard.CreateContextLine();
        card = new IndustrialModalCard(title, offsetForShellChrome: true, scope: scope, onClose: onClose)
        { BodyContent = VStack(0, prompt, IndustrialModalCard.CreateButtonRow(buttons)) };
        return DesignNameScope.Register(scope, new Border
        { Name = name, Width = Pal.ViewportWidth, Height = Pal.ViewportHeight, IsVisible = false, Child = card });
    }

    internal static Grid FrameGrid(Control header, Control body, Control footer)
    {
        var g = new Grid { RowDefinitions = new("Auto,*,Auto") };
        Grid.SetRow(header, 0); Grid.SetRow(body, 1); Grid.SetRow(footer, 2);
        g.Children.Add(header); g.Children.Add(body); g.Children.Add(footer);
        return g;
    }

    internal static void ApplyPillState(Button b, bool active)
    { b.Background = active ? Pal.SkyHeaderTealBrush : SkyPillFill; b.Foreground = active ? Pal.WhiteBrush : Pal.BodyInkBrush; b.FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal; }

    internal static Grid RowGrid(string cols, double sp, Thickness margin, params Control[] items)
    {
        var g = new Grid { ColumnDefinitions = new(cols), ColumnSpacing = sp, Margin = margin };
        for (int i = 0; i < items.Length; i++) { Grid.SetColumn(items[i], i); g.Children.Add(items[i]); }
        return g;
    }

    internal static StackPanel HStack(double sp, params Control[] items)
    { var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = sp }; foreach (var c in items) s.Children.Add(c); return s; }

    internal static StackPanel VStack(double sp, params Control[] items)
    { var s = new StackPanel { Spacing = sp }; foreach (var c in items) s.Children.Add(c); return s; }
}
