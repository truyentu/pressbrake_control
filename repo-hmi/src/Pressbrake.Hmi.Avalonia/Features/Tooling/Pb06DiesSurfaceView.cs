using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using Card = Pressbrake.Hmi.Avalonia.DesignSystem.Controls.IndustrialModalCard;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Themes = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialControlThemes;

namespace Pressbrake.Hmi.Avalonia.Features.Tooling;

/// <summary>Strangler screen module for approved <c>PB06-B03</c> (Dies).</summary>
public sealed class Pb06ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb06ScreenModule());
    public string ScreenId => "PB06";
    public Type ViewModelType => typeof(Pb06DiesViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb06DiesView((Pb06DiesViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 PB06 Dies screen matching <c>entry-die-vi.png</c>.</summary>
public sealed class Pb06DiesSurfaceView : UserControl
{
    private readonly Pb06DiesViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly List<(TextBlock Tb, string En, string Vi)> _i18n = [];
    private readonly TextBlock _pageTitle, _headerTitle, _indexChip, _geomText, _loadText, _statusText;
    private readonly TextBlock _hemOpen, _hemRef, _vVal, _angVal, _hVal, _rVal, _subCtx, _subErr, _dirtyErr;
    private readonly Button _prevBtn, _nextBtn, _flipBtn, _moreBtn, _replBtn, _dxfBtn, _fileBtn;
    private readonly Button _useOkBtn, _useCanBtn, _useDiscBtn, _subOkBtn, _subCanBtn, _dSaveBtn, _dDiscBtn, _dCanBtn;
    private readonly Border _subModalBar, _subErrBox, _dirtyErrBox;
    private readonly Card _subCard, _dirtyModal;
    private bool _subscribed;

    public Pb06DiesSurfaceView(Pb06DiesViewModel vm, INameScope? sharedScope = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm;
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;
        var s = sharedScope ?? new NameScope();
        NameScope.SetNameScope(this, s);

        _chrome = new IndustrialShellChromeView(_vm.Shell)
        {
            OnPbClick = () => _vm.NavigateBack(), OnMenuClick = () => _vm.NavigateBack(),
            OnNextClick = () => _vm.BrowseNext(), OnPrevClick = () => _vm.BrowsePrev(),
        };

        _headerTitle = ToolingUi.RegTxt(s, "Pb06_HeaderTitleText", 28, Pal.BodyInkBrush, FontWeight.SemiBold);
        _pageTitle = ToolingUi.RegTxt(s, "Pb06_PageTitleText", 14, Pal.ContextInkBrush, FontWeight.SemiBold);
        _indexChip = ToolingUi.Txt(13, Pal.ContextInkBrush, FontWeight.SemiBold);
        _geomText = ToolingUi.RegTxt(s, "Pb06_GeomSummaryText", 12, Pal.ContextInkBrush, wrap: true);
        _loadText = ToolingUi.RegTxt(s, "Pb06_LoadText", 16, Pal.GaugeInkBrush, FontWeight.SemiBold);
        _statusText = ToolingUi.RegTxt(s, "Pb06_StatusText", 13, Pal.ErrorInkBrush, FontWeight.SemiBold, true);
        _hemOpen = ToolingUi.RegTxt(s, "Pb06_HemmingOpeningText", 14, Pal.BodyInkBrush);
        _hemRef = ToolingUi.RegTxt(s, "Pb06_HemmingRefText", 14, Pal.BodyInkBrush);
        _vVal = ToolingUi.Txt(19, Pal.ModeInkBrush);
        _angVal = ToolingUi.Txt(19, Pal.ModeInkBrush);
        _hVal = ToolingUi.Txt(19, Pal.ModeInkBrush);
        _rVal = ToolingUi.Txt(19, Pal.ModeInkBrush);

        _prevBtn = ToolingUi.Btn(s, "Pb06_PrevBtn", "◀", () => _vm.BrowsePrev(), Pal.BottomTileTealBrush, Pal.WhiteBrush);
        _nextBtn = ToolingUi.Btn(s, "Pb06_NextBtn", "▶", () => _vm.BrowseNext(), Pal.BottomTileTealBrush, Pal.WhiteBrush);
        _flipBtn = ToolingUi.Btn(s, "Pb06_FlipOrientBtn", "⇅", () => _vm.FlipOrientationInEditor());
        _moreBtn = ToolingUi.Btn(s, "Pb06_MoreBtn", "MORE", () => _vm.OpenMorePage());
        _replBtn = ToolingUi.Btn(s, "Pb06_ReplaceBtn", "REPLACE", () => _vm.OpenReplacePanel());
        _dxfBtn = ToolingUi.Btn(s, "Pb06_DxfImportBtn", "DXF", () => _vm.PreviewImportDxfDraft("DXF_DIE", true, true));
        _fileBtn = ToolingUi.Btn(s, "Pb06_FileMgrBtn", "FILE-MGR", () => _vm.OpenToolFileManagement());
        _useOkBtn = ToolingUi.Btn(s, "Pb06_UseConfirmBtn", "USE", () => _vm.ConfirmUseAndReturn(), Pal.ConfirmButtonBackgroundBrush, Pal.ConfirmButtonInkBrush);
        _useCanBtn = ToolingUi.Btn(s, "Pb06_UseCancelBtn", "CANCEL", _vm.CancelUseConfirm, Pal.CancelButtonBackgroundBrush, Pal.CancelButtonInkBrush);
        _useDiscBtn = ToolingUi.Btn(s, "Pb06_UseDiscardBtn", "DISCARD", () => _vm.DiscardCandidateAndReturn(), Pal.OptionTealBrush, Pal.WhiteBrush);

        var diePoly = new Polygon
        {
            Fill = Pal.ToolProfileOliveBrush,
            Points = new AvaloniaList<Point>
            {
                new(122, 62), new(190, 62), new(230, 144), new(270, 62), new(338, 62),
                new(338, 290), new(260, 290), new(260, 330), new(200, 330), new(200, 290), new(122, 290),
            },
        };
        var diag = ToolingUi.DiagramCard(diePoly, 144, I18n(14, "Generic symbol · contour unverified", "Ký hiệu chung · contour chưa xác minh"));
        var body = ToolingUi.Rows("*,Auto", 12, ToolingUi.Cols("*,460", 24, BuildLeft(), diag), BuildStrip(s));
        body.Margin = new(24, 14, 24, 12);
        ToolingUi.HostBody(_chrome, body);

        (_subModalBar, _subCard, _subCtx, _subErr, _subErrBox, _subOkBtn, _subCanBtn) =
            ToolingUi.SubModal(s, () => _ = _vm.ConfirmActiveSubModalAsync(), _vm.CancelActiveSubModal);
        (_dirtyModal, _dirtyErr, _dirtyErrBox, _dSaveBtn, _dDiscBtn, _dCanBtn) =
            ToolingUi.DirtyModal(s, "Pb06", I18n(17, "Save or discard edits?", "Lưu hay bỏ thay đổi?", wrap: true),
                () => _ = _vm.DirtyGuardSaveAsync(), () => _vm.DirtyGuardDiscard(), _vm.DirtyGuardCancel);
        ToolingUi.AttachModals(_chrome, _subModalBar, _dirtyModal);
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_subscribed) { _vm.Shell.PropertyChanged += OnChanged; _subscribed = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_subscribed) { _vm.Shell.PropertyChanged -= OnChanged; _subscribed = false; } };
        Refresh();
    }

    public Pb06DiesViewModel ViewModel => _vm;

    private void OnChanged(object? s, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        var loc = _vm.Shell.Localizer;
        bool en = loc.CurrentLanguage == "EN";
        _chrome.Refresh(_vm.Shell);
        foreach (var (tb, eTxt, vTxt) in _i18n) tb.Text = en ? eTxt : vTxt;

        _pageTitle.Text = loc["pb06.title"];
        _moreBtn.Content = loc["pb06.more"];
        _replBtn.Content = loc["pb05.replace"];
        _dxfBtn.Content = loc["tool.dxf_import"];
        _fileBtn.Content = en ? "File Mgmt..." : "Quản lý file...";
        _headerTitle.Text = _vm.HeaderTitleText;
        _headerTitle.Foreground = _vm.HeaderTitleText == "MISSING-DIE" ? Pal.ErrorInkBrush : Pal.BodyInkBrush;
        _geomText.Text = _vm.GeometrySummaryText;
        _loadText.Text = _vm.MaxLoadDisplayText;
        _hemOpen.Text = _vm.HemmingOpeningText;
        _hemRef.Text = _vm.HemmingReferenceText;

        var dies = _vm.Shell.Tools.GetDies();
        int idx = _vm.CandidateId is null ? -1 : dies.ToList().FindIndex(d => d.DieId == _vm.CandidateId);
        _indexChip.Text = dies.Count == 0 ? "0 / 0" : $"{(idx >= 0 ? idx + 1 : 0)} / {dies.Count}";

        var c = _vm.Candidate;
        var b = _vm.Buffer;
        _vVal.Text = ToolingUi.Fmt(_vm.IsEditing ? b.VOpeningMm : c?.VOpeningMm);
        _angVal.Text = ToolingUi.Fmt(_vm.IsEditing ? b.AngleDeg : c?.AngleDeg);
        _hVal.Text = ToolingUi.Fmt(_vm.IsEditing ? b.HeightMm : c?.HeightMm);
        _rVal.Text = ToolingUi.Fmt(_vm.IsEditing ? b.RadiusMm : c?.RadiusMm);

        bool basic = !_vm.IsMorePage;
        _prevBtn.IsVisible = _nextBtn.IsVisible = _flipBtn.IsVisible = _moreBtn.IsVisible = basic;
        _chrome.PrevButton.IsVisible = _chrome.NextButton.IsVisible = basic;

        bool uc = _vm.IsUseConfirmOpen;
        _useOkBtn.IsEnabled = _vm.Candidate is { GeometryUsable: true };
        _useOkBtn.IsVisible = _useCanBtn.IsVisible = _useDiscBtn.IsVisible = uc;

        _subCard.Title = ToolingUi.SubTitle(_vm, en, "Die", "cối");
        _subCtx.Text = $"{_vm.HeaderTitleText} · {_vm.GeometrySummaryText}";
        _subOkBtn.Content = loc["kp.confirm"];
        _subCanBtn.Content = _dCanBtn.Content = loc["kp.cancel"];
        _subErr.Text = _dirtyErr.Text = _vm.LastErrorCode ?? string.Empty;
        _subErrBox.IsVisible = _dirtyErrBox.IsVisible = !string.IsNullOrEmpty(_vm.LastErrorCode);
        _subModalBar.IsVisible = _vm.HasActiveSubModal;

        _dirtyModal.Title = en ? "Unsaved die edits" : "Thay đổi cối chưa lưu";
        _dSaveBtn.Content = loc["kp.save"];
        _dDiscBtn.Content = loc["pb01.discard"];
        _dirtyModal.IsVisible = _vm.IsDirtyGuardOpen;
        _statusText.Text = _vm.LastErrorCode ?? _vm.LastGateNoticeCode ?? string.Empty;
    }

    private StackPanel BuildLeft()
    {
        var pills = new StackPanel { Spacing = 5 };
        for (int i = 0; i < 4; i++)
        {
            var pt = ToolingUi.Txt(13, Pal.WhiteBrush, text: $"Out M Die {i + 1} · {_vm.OutMDie1To4ReadOnly[i]}");
            pt.HorizontalAlignment = HorizontalAlignment.Center;
            pills.Children.Add(new Border { Background = Pal.SkySecondaryBtnBrush, CornerRadius = new(3), Padding = new(10, 4), Child = pt });
        }
        var hem = ToolingUi.VStack(6,
            I18n(14, "Hemming · info", "Hemming · thông tin", w: FontWeight.SemiBold),
            ToolingUi.HStack(6, ToolingUi.Txt(14, Pal.ContextInkBrush, text: "Opening"), _hemOpen),
            ToolingUi.HStack(6, ToolingUi.Txt(14, Pal.ContextInkBrush, text: "Reference"), _hemRef));
        hem.VerticalAlignment = VerticalAlignment.Center;
        var lower = ToolingUi.Cols("190,*", 20, pills, hem);
        lower.Margin = new(0, 8, 0, 0);

        return ToolingUi.VStack(4,
            ToolingUi.Cols("*,Auto,Auto", 12, _headerTitle, _pageTitle, _indexChip), _geomText,
            ToolingUi.FormRow(ToolingUi.Txt(17, Pal.BodyInkBrush, text: "V / Ve*"), _vVal, "mm", 7),
            ToolingUi.FormRow(I18n(17, "Angle α", "Góc α"), _angVal, "°", 7),
            ToolingUi.FormRow(I18n(17, "Height H", "Chiều cao"), _hVal, "mm", 7),
            ToolingUi.FormRow(I18n(17, "Radius R", "Bán kính"), _rVal, "mm", 7),
            ToolingUi.FormRow(ToolingUi.Txt(17, Pal.BodyInkBrush, text: "Max ton/m"), _loadText, string.Empty, 7),
            lower, _statusText);
    }

    private Border BuildStrip(INameScope s) => ToolingUi.ActionStrip(
        ToolingUi.StripRow(
            ToolingUi.Btn(s, "Pb06_BackBtn", "←", () => _vm.NavigateBack(), Pal.SkyPrimaryBtnTealBrush, Pal.WhiteBrush),
            _prevBtn, _nextBtn, _flipBtn, _moreBtn, _useOkBtn, _useCanBtn, _useDiscBtn,
            ToolingUi.Btn(s, "Pb06_LoadPickerBtn", "LOAD", () => _vm.OpenPicker())),
        ToolingUi.StripRow(
            ToolingUi.Btn(s, "Pb06_EditBtn", "EDIT", () => _vm.BeginEdit()),
            ToolingUi.Btn(s, "Pb06_SaveBtn", "SAVE", () => _ = _vm.SaveAsync(), Pal.SkyPrimaryBtnTealBrush, Pal.WhiteBrush),
            ToolingUi.Btn(s, "Pb06_DeleteBtn", "DEL", () => _vm.RequestDeleteCandidate(), Pal.CancelButtonBackgroundBrush, Pal.ErrorInkBrush),
            _replBtn, _fileBtn, _dxfBtn, ToolingUi.Btn(s, "Pb06_PkgTransferBtn", "PKG-XFER", () => _vm.OpenPackageTransfer()),
            ToolingUi.DisabledBtn(s, "Pb06_BottomingBtn", "BOTTOMING")));

    private TextBlock I18n(double sz, string en, string vi, bool wrap = false, FontWeight w = FontWeight.Normal)
    {
        var t = ToolingUi.Txt(sz, Pal.BodyInkBrush, w, wrap);
        _i18n.Add((t, en, vi));
        return t;
    }
}

internal static partial class ToolingUi
{
    public static readonly FontFamily Font = new(Pal.DefaultFontFamily);

    public static Border FormRow(TextBlock lbl, TextBlock val, string unit, double padY)
    {
        var u = Txt(14, Pal.UnitInkBrush, text: unit);
        u.HorizontalAlignment = HorizontalAlignment.Right;
        return new Border
        {
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1),
            Padding = new(0, padY), Child = Cols("200,*,52", 8, lbl, val, u),
        };
    }

    public static Button Btn(INameScope? s, string name, string text, Action click, IBrush? bg = null, IBrush? fg = null, double fontSz = 14)
    {
        var b = DesignNameScope.Register(s, new Button
        {
            Name = name, Theme = Themes.TileButton, Content = text,
            Background = bg ?? Pal.QuickTileBackgroundBrush, Foreground = fg ?? Pal.BodyInkBrush,
            BorderBrush = Pal.InputBorderBrush, BorderThickness = new(1), FontSize = fontSz,
            FontWeight = FontWeight.SemiBold, Padding = new(12, 7), CornerRadius = new(3),
        });
        b.Click += (_, _) => click();
        return b;
    }

    public static Button DisabledBtn(INameScope? s, string name, string text) => DesignNameScope.Register(s, new Button
    {
        Name = name, Theme = Themes.TileButton, Content = text, Background = Pal.OptionLockedBackgroundBrush,
        Foreground = Pal.OptionLockedInkBrush, FontSize = 13, Padding = new(12, 8), IsEnabled = false, Opacity = 0.45,
    });

    public static TextBlock RegTxt(INameScope? s, string n, double sz, IBrush fg, FontWeight w = FontWeight.Normal, bool wrap = false)
    { var t = Txt(sz, fg, w, wrap); t.Name = n; return DesignNameScope.Register(s, t); }

    public static TextBlock Txt(double sz, IBrush? fg = null, FontWeight w = FontWeight.Normal, bool wrap = false, string text = "") => new()
    { Text = text, FontSize = sz, Foreground = fg ?? Pal.BodyInkBrush, FontFamily = Font, FontWeight = w, VerticalAlignment = VerticalAlignment.Center, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };

    public static Grid Cols(string defs, double gap, params Control[] items)
    { var g = new Grid { ColumnDefinitions = new(defs), ColumnSpacing = gap }; for (int i = 0; i < items.Length; i++) { Grid.SetColumn(items[i], i); g.Children.Add(items[i]); } return g; }

    public static Grid Rows(string defs, double gap, params Control[] items)
    { var g = new Grid { RowDefinitions = new(defs), RowSpacing = gap }; for (int i = 0; i < items.Length; i++) { Grid.SetRow(items[i], i); g.Children.Add(items[i]); } return g; }

    public static StackPanel VStack(double gap, params Control[] items)
    { var sp = new StackPanel { Spacing = gap }; foreach (var c in items) sp.Children.Add(c); return sp; }

    public static StackPanel HStack(double gap, params Control[] items)
    { var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = gap, VerticalAlignment = VerticalAlignment.Center }; foreach (var c in items) sp.Children.Add(c); return sp; }

    public static WrapPanel StripRow(params Control[] items)
    { var wp = new WrapPanel { Orientation = Orientation.Horizontal }; foreach (var c in items) { c.Margin = new(0, 0, 8, 0); wp.Children.Add(c); } return wp; }

    public static Border Box(IBrush bg, Control ch) => new()
    { Background = bg, BorderBrush = Pal.InputBorderBrush, BorderThickness = new(1), CornerRadius = new(4), Padding = new(12, 10), Child = ch };

    public static void StyleToggle(Button b, bool on)
    { b.Background = on ? Pal.SkyPrimaryBtnTealBrush : Pal.QuickTileBackgroundBrush; b.Foreground = on ? Pal.WhiteBrush : Pal.BodyInkBrush; }

    public static string Fmt(double? v) => v.HasValue ? v.Value.ToString("0.00", CultureInfo.InvariantCulture) : "—";
    public static string FmtT(long ticks) => (ticks / 100.0).ToString("0.00", CultureInfo.InvariantCulture);
    public static string FmtS(double v) => v.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
}
