using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using Card = Pressbrake.Hmi.Avalonia.DesignSystem.Controls.IndustrialModalCard;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Tooling;

/// <summary>Strangler screen module for approved <c>PB05-B04</c> (Punches).</summary>
public sealed class Pb05ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb05ScreenModule());
    public string ScreenId => "PB05";
    public Type ViewModelType => typeof(Pb05PunchesViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb05PunchesView((Pb05PunchesViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 PB05 Punches screen matching <c>entry-punch-vi.png</c>.</summary>
public sealed class Pb05PunchesSurfaceView : UserControl
{
    private readonly Pb05PunchesViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly List<(TextBlock Tb, string En, string Vi)> _i18n = [];
    private readonly TextBlock _pageTitle, _headerTitle, _indexChip, _geomText, _loadText, _statusText;
    private readonly TextBlock _angVal, _hVal, _rVal, _oriVal, _subCtx, _subErr, _dirtyErr;
    private readonly Button _useBtn, _useConfBtn, _replBtn, _dxfBtn, _fileBtn, _moreBtn;
    private readonly Button _subOkBtn, _subCanBtn, _dSaveBtn, _dDiscBtn, _dCanBtn;
    private readonly Border _subModalBar, _subErrBox, _dirtyErrBox;
    private readonly Card _subCard, _dirtyModal;
    private readonly Polygon _punchPoly;
    private bool _subscribed;

    public Pb05PunchesSurfaceView(Pb05PunchesViewModel vm, INameScope? sharedScope = null)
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

        _headerTitle = ToolingUi.RegTxt(s, "Pb05_HeaderTitleText", 28, Pal.BodyInkBrush, FontWeight.SemiBold);
        _pageTitle = ToolingUi.RegTxt(s, "Pb05_PageTitleText", 14, Pal.ContextInkBrush, FontWeight.SemiBold);
        _indexChip = ToolingUi.Txt(13, Pal.ContextInkBrush, FontWeight.SemiBold);
        _geomText = ToolingUi.RegTxt(s, "Pb05_GeomSummaryText", 12, Pal.ContextInkBrush, wrap: true);
        _loadText = ToolingUi.RegTxt(s, "Pb05_LoadText", 18, Pal.GaugeInkBrush, FontWeight.SemiBold);
        _statusText = ToolingUi.RegTxt(s, "Pb05_StatusText", 13, Pal.ErrorInkBrush, FontWeight.SemiBold, true);
        _angVal = ToolingUi.Txt(20, Pal.ModeInkBrush);
        _hVal = ToolingUi.Txt(20, Pal.ModeInkBrush);
        _rVal = ToolingUi.Txt(20, Pal.ModeInkBrush);
        _oriVal = ToolingUi.Txt(18, Pal.ModeInkBrush);

        _useBtn = ToolingUi.Btn(s, "Pb05_UseBtn", "USE", () => _vm.RequestUseForBend(), Pal.ConfirmButtonBackgroundBrush, Pal.ConfirmButtonInkBrush);
        _useConfBtn = ToolingUi.Btn(s, "Pb05_UseConfirmBtn", "CONFIRM-USE", () => _vm.ConfirmUseForBend(), Pal.ConfirmButtonBackgroundBrush, Pal.ConfirmButtonInkBrush);
        _replBtn = ToolingUi.Btn(s, "Pb05_ReplaceBtn", "REPLACE", () => _vm.OpenReplacePanel());
        _dxfBtn = ToolingUi.Btn(s, "Pb05_DxfImportBtn", "DXF", () => _vm.PreviewImportDxfDraft("DXF_PUNCH", true, true));
        _fileBtn = ToolingUi.Btn(s, "Pb05_FileMgrBtn", "FILE-MGR", () => _vm.OpenToolFileManagement());
        _moreBtn = ToolingUi.Btn(s, "Pb05_MoreBtn", "MORE", () => _vm.OpenMorePage());

        _punchPoly = new Polygon
        {
            Fill = Pal.ToolProfileOliveBrush,
            RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            Points = new AvaloniaList<Point>
            {
                new(184, 42), new(276, 42), new(276, 72), new(256, 72), new(256, 120),
                new(288, 166), new(224, 310), new(248, 170), new(204, 132), new(204, 72), new(184, 72),
            },
        };

        var diag = ToolingUi.DiagramCard(_punchPoly, 336, I18n(14, "Generic schematic · not to scale", "Sơ đồ chung · không theo tỷ lệ"));
        var body = ToolingUi.Rows("*,Auto", 14, ToolingUi.Cols("*,460", 24, BuildLeft(), diag), BuildStrip(s));
        body.Margin = new(24, 16, 24, 14);
        ToolingUi.HostBody(_chrome, body);

        (_subModalBar, _subCard, _subCtx, _subErr, _subErrBox, _subOkBtn, _subCanBtn) =
            ToolingUi.SubModal(s, () => _ = _vm.ConfirmActiveSubModalAsync(), _vm.CancelActiveSubModal);
        (_dirtyModal, _dirtyErr, _dirtyErrBox, _dSaveBtn, _dDiscBtn, _dCanBtn) =
            ToolingUi.DirtyModal(s, "Pb05", I18n(17, "Save or discard edits?", "Lưu hay bỏ thay đổi?", true),
                () => _ = _vm.DirtyGuardSaveAsync(), () => _vm.DirtyGuardDiscard(), _vm.DirtyGuardCancel);
        ToolingUi.AttachModals(_chrome, _subModalBar, _dirtyModal);
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_subscribed) { _vm.Shell.PropertyChanged += OnChanged; _subscribed = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_subscribed) { _vm.Shell.PropertyChanged -= OnChanged; _subscribed = false; } };
        Refresh();
    }

    public Pb05PunchesViewModel ViewModel => _vm;

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh();
        else Dispatcher.UIThread.Post(Refresh);
    }

    public void Refresh()
    {
        var loc = _vm.Shell.Localizer;
        bool en = loc.CurrentLanguage == "EN";
        _chrome.Refresh(_vm.Shell);
        foreach (var (tb, eTxt, vTxt) in _i18n) tb.Text = en ? eTxt : vTxt;

        _pageTitle.Text = loc["pb05.title"];
        _headerTitle.Text = _vm.HeaderTitleText;
        _headerTitle.Foreground = _vm.HeaderTitleText == "MISSING" ? Pal.ErrorInkBrush : Pal.BodyInkBrush;
        _geomText.Text = _vm.GeometrySummaryText;
        _loadText.Text = _vm.MaxLoadDisplayText;

        var list = _vm.Shell.Tools.GetPunches();
        int idx = _vm.CandidateId is null ? -1 : list.ToList().FindIndex(p => p.PunchId == _vm.CandidateId);
        _indexChip.Text = list.Count == 0 ? "0 / 0" : $"{(idx >= 0 ? idx + 1 : 0)} / {list.Count}";

        var c = _vm.Candidate;
        var b = _vm.Buffer;
        string orient = _vm.IsEditing ? b.Orientation : c?.Orientation ?? "—";
        _angVal.Text = ToolingUi.Fmt(_vm.IsEditing ? b.AngleDeg : c?.AngleDeg);
        _hVal.Text = ToolingUi.Fmt(_vm.IsEditing ? b.HeightMm : c?.HeightMm);
        _rVal.Text = ToolingUi.Fmt(_vm.IsEditing ? b.RadiusMm : c?.RadiusMm);
        _oriVal.Text = $"{orient} · {(_vm.IsEditing ? b.PunchType : c?.PunchType ?? "—")}";
        _punchPoly.RenderTransform = orient == "INVERTED" ? new ScaleTransform(-1, 1) : null;

        _useBtn.Content = loc["pb05.use_bend"];
        _replBtn.Content = loc["pb05.replace"];
        _dxfBtn.Content = loc["tool.dxf_import"];
        _fileBtn.Content = en ? "File Mgmt..." : "Quản lý file...";
        _moreBtn.Content = en ? "More" : "Chi tiết";

        bool canUse = _vm.Candidate is { GeometryUsable: true };
        _useBtn.IsEnabled = _useConfBtn.IsEnabled = canUse;
        _useConfBtn.IsVisible = _vm.IsUseConfirmOpen;

        _subCard.Title = ToolingUi.SubTitle(_vm, en, "Punch", "chày");
        _subCtx.Text = $"{_vm.HeaderTitleText} · {_vm.GeometrySummaryText}";
        _subOkBtn.Content = loc["kp.confirm"];
        _subCanBtn.Content = _dCanBtn.Content = loc["kp.cancel"];
        _subErr.Text = _dirtyErr.Text = _vm.LastErrorCode ?? string.Empty;
        _subErrBox.IsVisible = _dirtyErrBox.IsVisible = !string.IsNullOrEmpty(_vm.LastErrorCode);
        _subModalBar.IsVisible = _vm.HasActiveSubModal;

        _dirtyModal.Title = en ? "Unsaved punch edits" : "Thay đổi chày chưa lưu";
        _dSaveBtn.Content = loc["kp.save"];
        _dDiscBtn.Content = loc["pb01.discard"];
        _dirtyModal.IsVisible = _vm.IsDirtyGuardOpen;
        _statusText.Text = _vm.LastErrorCode ?? _vm.LastGateNoticeCode ?? string.Empty;
    }

    private StackPanel BuildLeft() => ToolingUi.VStack(6,
        ToolingUi.Cols("*,Auto,Auto", 12, _headerTitle, _pageTitle, _indexChip),
        _geomText, new Border { Height = 4 },
        ToolingUi.FormRow(I18n(18, "Angle α", "Góc α"), _angVal, "°", 9),
        ToolingUi.FormRow(I18n(18, "Height H", "Chiều cao H"), _hVal, "mm", 9),
        ToolingUi.FormRow(I18n(18, "Radius R", "Bán kính R"), _rVal, "mm", 9),
        ToolingUi.FormRow(I18n(18, "Max load", "Tải giới hạn nguồn"), _loadText, string.Empty, 9),
        ToolingUi.FormRow(I18n(18, "Orientation", "Hướng / Kiểu"), _oriVal, string.Empty, 9),
        _statusText);

    private Border BuildStrip(INameScope s) => ToolingUi.ActionStrip(
        ToolingUi.StripRow(
            ToolingUi.Btn(s, "Pb05_BackBtn", "←", () => _vm.NavigateBack(), Pal.SkyPrimaryBtnTealBrush, Pal.WhiteBrush),
            ToolingUi.Btn(s, "Pb05_PrevBtn", "◀", () => _vm.BrowsePrev(), Pal.BottomTileTealBrush, Pal.WhiteBrush),
            ToolingUi.Btn(s, "Pb05_NextBtn", "▶", () => _vm.BrowseNext(), Pal.BottomTileTealBrush, Pal.WhiteBrush),
            ToolingUi.Btn(s, "Pb05_FlipOrientBtn", "⇅", () => _vm.FlipOrientationInEditor()),
            _moreBtn, _useBtn, _useConfBtn, ToolingUi.Btn(s, "Pb05_LoadPickerBtn", "LOAD", () => _vm.OpenPicker())),
        ToolingUi.StripRow(
            ToolingUi.Btn(s, "Pb05_EditBtn", "EDIT", () => _vm.BeginEdit()),
            ToolingUi.Btn(s, "Pb05_SaveBtn", "SAVE", () => _ = _vm.SaveAsync(), Pal.SkyPrimaryBtnTealBrush, Pal.WhiteBrush),
            ToolingUi.Btn(s, "Pb05_DeleteBtn", "DEL", () => _vm.RequestDeleteCandidate(), Pal.CancelButtonBackgroundBrush, Pal.ErrorInkBrush),
            _replBtn, _fileBtn, _dxfBtn, ToolingUi.Btn(s, "Pb05_PkgTransferBtn", "PKG-XFER", () => _vm.OpenPackageTransfer()),
            ToolingUi.DisabledBtn(s, "Pb05_BottomingBtn", "BOTTOMING")));

    private TextBlock I18n(double sz, string en, string vi, bool wrap = false)
    {
        var t = ToolingUi.Txt(sz, Pal.BodyInkBrush, wrap: wrap);
        _i18n.Add((t, en, vi));
        return t;
    }
}

internal static partial class ToolingUi
{
    public static void HostBody(IndustrialShellChromeView chrome, Control child)
    {
        var box = new Border { Width = Pal.ContentWidth, Height = Pal.ContentHeight, Background = Pal.CanvasGrayBrush, Child = child };
        var host = new Canvas { Width = Pal.ViewportWidth, Height = Pal.ViewportHeight };
        Canvas.SetLeft(box, Pal.LeftRailWidth);
        Canvas.SetTop(box, Pal.TopBarHeight);
        host.Children.Add(box);
        chrome.BodyHost.Content = host;
    }

    public static void AttachModals(IndustrialShellChromeView chrome, Border subModalBar, Card dirtyModal)
    {
        Canvas.SetLeft(subModalBar, Pal.LeftRailWidth);
        Canvas.SetTop(subModalBar, Pal.TopBarHeight);
        chrome.OverlayHost.Children.Add(subModalBar);
        chrome.OverlayHost.Children.Add(dirtyModal);
    }

    public static Border DiagramCard(Polygon profile, double dashEndY, TextBlock caption)
    {
        var cv = new Canvas { Width = 460, Height = 356 };
        cv.Children.Add(profile);
        cv.Children.Add(new Line
        {
            StartPoint = new(230, 22), EndPoint = new(230, dashEndY),
            Stroke = Pal.RailIconInkBrush, StrokeThickness = 1.5, StrokeDashArray = new AvaloniaList<double> { 5, 4 },
        });
        var pill = new Border
        {
            Background = Pal.QuickTileBackgroundBrush, CornerRadius = new(2), Padding = new(14, 5),
            HorizontalAlignment = HorizontalAlignment.Center, Child = caption,
        };
        return new Border
        {
            Width = 460, Height = 400, Background = Pal.ToolDiagramTealBgBrush, CornerRadius = new(3),
            Padding = new(0, 0, 0, 12), VerticalAlignment = VerticalAlignment.Top, Child = Rows("*,Auto", 0, cv, pill),
        };
    }

    public static Border ActionStrip(Control row1, Control row2) => new()
    {
        Background = Pal.NoticeBackgroundBrush, BorderBrush = Pal.DialogBorderBrush, BorderThickness = new(1.5),
        CornerRadius = new(3), Padding = new(12, 10), Child = VStack(8, row1, row2),
    };

    public static (Border Bar, Card Card, TextBlock Ctx, TextBlock Err, Border ErrBox, Button Ok, Button Can)
        SubModal(INameScope s, Action onOk, Action onCancel)
    {
        var ctx = Txt(15, Pal.ContextInkBrush, wrap: true);
        var err = RegTxt(s, "SubModalErrorText", 15, Pal.ErrorInkBrush, FontWeight.SemiBold, true);
        var errBox = Card.CreateErrorBanner(err);
        var ok = Card.CreateActionButton("OK", ActionButtonKind.Confirm, "SubModalConfirmBtn", s, onOk);
        var can = Card.CreateActionButton("CANCEL", ActionButtonKind.Cancel, "SubModalCancelBtn", s, onCancel);
        var card = new Card(string.Empty, false, false, onClose: onCancel)
        {
            BodyContent = VStack(10, ctx, errBox, Card.CreateButtonRow(can, ok)),
        };
        var bar = DesignNameScope.Register(s, new Border { Name = "SubModalBar", Width = Pal.ContentWidth, Height = Pal.ContentHeight, Child = card });
        return (bar, card, ctx, err, errBox, ok, can);
    }

    public static (Card Modal, TextBlock Err, Border ErrBox, Button Save, Button Disc, Button Can)
        DirtyModal(INameScope s, string pfx, TextBlock notice, Action onSave, Action onDisc, Action onCan)
    {
        var err = RegTxt(s, $"{pfx}_DirtyErrorText", 15, Pal.ErrorInkBrush, FontWeight.SemiBold, true);
        var errBox = Card.CreateErrorBanner(err);
        var save = Card.CreateActionButton("SAVE", ActionButtonKind.Confirm, $"{pfx}_DirtySaveBtn", s, onSave);
        var disc = Card.CreateActionButton("DISCARD", ActionButtonKind.Primary, $"{pfx}_DirtyDiscardBtn", s, onDisc);
        var can = Card.CreateActionButton("CANCEL", ActionButtonKind.Cancel, $"{pfx}_DirtyCancelBtn", s, onCan);
        var modal = DesignNameScope.Register(s, new Card(string.Empty, false, true, onClose: onCan)
        {
            Name = $"{pfx}_DirtyGuardModal",
            BodyContent = VStack(10, Card.CreateNoticeBanner(notice), errBox, Card.CreateButtonRow(save, disc, can)),
        });
        return (modal, err, errBox, save, disc, can);
    }

    public static string SubTitle(ToolWorkflowBase vm, bool en, string enKind, string viKind) =>
        vm.IsPickerOpen ? (en ? $"Load {enKind}" : $"Chọn {viKind}") :
        vm.IsUseConfirmOpen ? (en ? $"Use {enKind} for Bend" : $"Dùng {viKind} cho bước") :
        vm.IsDeleteConfirmOpen ? (en ? $"Delete {enKind}" : $"Xóa {viKind}") :
        vm.IsOverwriteConfirmOpen ? (en ? $"Overwrite {enKind}" : $"Ghi đè {viKind}") :
        vm.IsSaveAsDialogOpen ? (en ? $"Save {enKind} As" : $"Lưu {viKind} thành...") :
        vm.IsReplacePanelOpen || vm.ActiveReplaceTicket is not null ? (en ? $"Replace {enKind}" : $"Thay thế {viKind}") :
        vm.IsToolFileManagementOpen ? (en ? $"{enKind} File Management" : $"Quản lý file {viKind}") :
        vm.ActiveDxfTicket is not null ? (en ? $"Import {enKind} DXF" : $"Nhập DXF {viKind}") :
        (en ? $"{enKind} Action" : $"Thao tác {viKind}");
}
