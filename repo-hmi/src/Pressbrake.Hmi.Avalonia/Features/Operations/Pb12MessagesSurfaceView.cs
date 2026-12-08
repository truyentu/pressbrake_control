using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using ABK = Pressbrake.Hmi.Avalonia.DesignSystem.Controls.ActionButtonKind;
using Card = Pressbrake.Hmi.Avalonia.DesignSystem.Controls.IndustrialModalCard;
using FW = Avalonia.Media.FontWeight;
using HA = Avalonia.Layout.HorizontalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Themes = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialControlThemes;
using VA = Avalonia.Layout.VerticalAlignment;

namespace Pressbrake.Hmi.Avalonia.Features.Operations;

public sealed class Pb12ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb12ScreenModule());

    public string ScreenId => "PB12";
    public Type ViewModelType => typeof(Pb12MessagesViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb12MessagesView((Pb12MessagesViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 PB12-B02 Messages &amp; History surface inside industrial chrome.</summary>
public sealed class Pb12MessagesSurfaceView : UserControl
{
    private static readonly IBrush Ink = Pal.BodyInkBrush, Ctx = Pal.ContextInkBrush, Err = Pal.ErrorInkBrush, Bdr = Pal.InputBorderBrush, Wht = Pal.WhiteBrush;
    private readonly Pb12MessagesViewModel _vm;
    private readonly DynamicScopeBinder _binder;
    private readonly IndustrialShellChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _title, _ctx, _storage, _noAxis, _noAxisTri, _detHdr;
    private readonly TextBlock _det, _err, _polErr, _popup, _wiz, _del, _exp;
    private readonly TextBox _daysBox, _maxBox;
    private readonly StackPanel _rows;
    private readonly Button _back, _tAct, _tHist, _ack, _rst, _wizB, _polB, _delB, _expB, _stop;
    private readonly Border _popM, _wizM, _polM, _delM, _expM;
    private bool _sub, _sync;

    public Pb12MessagesSurfaceView(Pb12MessagesViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight; Focusable = true;
        _binder = new DynamicScopeBinder(this, facadeOwner);

        _chrome = new IndustrialShellChromeView(_vm.Shell)
        {
            OnPbClick = () => _vm.NavigateBack(), OnMenuClick = () => _vm.Shell.NavigateTo("NAV-MENU"),
        };
        _chrome.NextButton.IsVisible = _chrome.PrevButton.IsVisible = _chrome.StatusButton.IsVisible = false;

        _title = RT("Pb12_TitleText", 26, Ink, FW.Bold);
        _ctx = T(null, 15, Ink, FW.SemiBold);
        _storage = RT("Pb12_StorageBadgeText", 12, Pal.SkyPrimaryBtnTealBrush, FW.SemiBold);
        _noAxis = RT("Pb12_NoAxisBannerText", 12, Err, FW.SemiBold);
        _noAxisTri = RT("Pb12_NoAxisTriangleMark", 14, Err, FW.Bold, false, "▲");
        _detHdr = T(null, 18, Ink, FW.Bold, true);
        _det = RT("Pb12_DetailText", 13, Ink, FW.Normal, true);
        _err = RT("Pb12_StatusErrorText", 13, Err, FW.SemiBold, true);
        _polErr = RT("Pb12_PolicyErrorText", 13, Err, FW.SemiBold, true);
        _popup = RT("Pb12_PopupSummaryText", 16, Ink, FW.SemiBold, true);
        _wiz = RT("Pb12_WizardStepText", 16, Ink, FW.SemiBold, true);
        _del = RT("Pb12_DeletePreviewText", 16, Ink, FW.SemiBold, true);
        _exp = RT("Pb12_ExportJsonText", 12, Ink, FW.Normal, true);

        _daysBox = Reg(new TextBox { Name = "Pb12_PolicyDaysBox", Width = 100 });
        _maxBox = Reg(new TextBox { Name = "Pb12_PolicyMaxBox", Width = 120 });
        _daysBox.TextChanged += (_, _) => { if (!_sync) _vm.SetPolicyBuffers(_daysBox.Text ?? "", _vm.PolicyMaxBuffer); };
        _maxBox.TextChanged += (_, _) => { if (!_sync) _vm.SetPolicyBuffers(_vm.PolicyDaysBuffer, _maxBox.Text ?? ""); };
        _rows = Reg(new StackPanel { Name = "Pb12_EventRowsPanel", Spacing = 1 });

        _tAct = Btn("Pb12_TabActiveBtn", "ACTIVE", () => _vm.SelectTab("ACTIVE"));
        _tHist = Btn("Pb12_TabHistoryBtn", "HISTORY", () => _vm.SelectTab("HISTORY"));
        _polB = Btn("Pb12_PolicyBtn", "POLICY", () => _vm.OpenPolicyModal());
        _expB = Btn("Pb12_ExportBtn", "EXPORT", () => _vm.OpenExportPreview());
        _back = Btn("Pb12_BackBtn", "↶ Numerical", () => _vm.NavigateBack());
        _ack = Btn("Pb12_AckBtn", "ACK", () => _ = _vm.AcknowledgeAsync());
        _wizB = Btn("Pb12_WizardBtn", "WIZARD", () => _vm.OpenIndexationWizard());
        _rst = Btn("Pb12_ReqResetBtn", "RESET", () => _vm.RequestReset());
        _delB = Btn("Pb12_DeleteHistBtn", "DEL", () => _vm.PreviewDeleteHistory());

        _popM = BuildPopupOverlay();
        _wizM = Mdl("Pb12_WizardModal", "Indexation Wizard", _vm.CancelWizard, [_wiz],
            [MB("Cancel", ABK.Cancel, "Pb12_WizardCancelBtn", _vm.CancelWizard)]);
        _polM = Mdl("Pb12_PolicyModal", "Retention Policy", _vm.CancelPolicyModal,
            [Row(10, T(null, 14, Ctx, tx: "Days:"), _daysBox, T(null, 14, Ctx, tx: "Max:"), _maxBox), _polErr],
            [MB("Save", ABK.Confirm, "Pb12_PolicySaveBtn", () => _vm.SavePolicy()),
             MB("Cancel", ABK.Cancel, "Pb12_PolicyCancelBtn", _vm.CancelPolicyModal)]);
        _delM = Mdl("Pb12_DeletePreviewModal", "Delete History", _vm.CancelDeletePreview, [_del],
            [MB("Confirm", ABK.Confirm, "Pb12_DeleteConfirmBtn", () => _vm.ConfirmDeleteHistory()),
             MB("Cancel", ABK.Cancel, "Pb12_DeleteCancelBtn", _vm.CancelDeletePreview)]);
        _expM = Mdl("Pb12_ExportModal", "JSON Snapshot Export", _vm.CloseExportPreview,
            [new ScrollViewer { MaxHeight = 440, Content = _exp }],
            [MB("Close", ABK.Cancel, "Pb12_ExportCloseBtn", _vm.CloseExportPreview)], wide: true);

        foreach (var m in new[] { _popM, _wizM, _polM, _delM, _expM }) _chrome.OverlayHost.Children.Add(m);

        _stop = Reg(new Button
        {
            Name = "Pb12_StopBtn", Theme = Themes.TileButton, Width = 138, Height = 64,
            Background = Pal.MessagesStopBrickBrush, Foreground = Wht,
            FontSize = 22, FontWeight = FW.Bold, CornerRadius = new(4), Content = "STOP",
        });
        _stop.Click += (_, _) => _ = _vm.RequestStopAsync();
        Canvas.SetLeft(_stop, 1126); Canvas.SetTop(_stop, 694);
        _chrome.OverlayHost.Children.Add(_stop);

        var body = new Border { Width = Pal.ContentWidth, Height = Pal.ContentHeight, Background = Pal.CanvasGrayBrush, Child = BuildBody() };
        Canvas.SetLeft(body, Pal.LeftRailWidth); Canvas.SetTop(body, Pal.TopBarHeight);
        _chrome.BodyHost.Content = new Canvas { Width = Width, Height = Height, Children = { body } };
        Content = _chrome;

        KeyDown += (_, e) =>
        {
            if (e.Handled) return;
            if (e.Key == Key.Enter && _vm.Store.ActivePopup is not null) { _ = _vm.ConfirmPopupAsync(); e.Handled = true; }
            else if (e.Key == Key.Escape) { _vm.HandleEscape(); e.Handled = true; }
        };
        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnChanged; _sub = false; } };
        Refresh();
    }

    public Pb12MessagesViewModel ViewModel => _vm;

    private Grid BuildBody()
    {
        var hdr = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new(0, 0, 0, 8) };
        C(hdr, _title, 0); C(hdr, Row(10, _ctx, _storage, _noAxis, _noAxisTri), 1);

        var tabs = Row(8, _tAct, _tHist, _polB, _expB); tabs.Margin = new(0, 0, 0, 10);
        var th = new Grid { ColumnDefinitions = new("96,170,*,120,100"), Margin = new(10, 0) };
        string[] hs = ["UTC", "Code / Source", "Message", "Condition", "Read"];
        for (int i = 0; i < hs.Length; i++) C(th, T(null, 13, Ink, FW.SemiBold, tx: hs[i]), i);

        var tbl = new Grid { RowDefinitions = new("34,*") };
        R(tbl, new Border { Background = Pal.ServiceTableHeaderBrush, BorderBrush = Bdr, BorderThickness = new(0, 0, 0, 1), Child = th }, 0);
        R(tbl, Scr(_rows), 1);

        var det = Box(Scr(new StackPanel { Spacing = 6, Children = { _detHdr, _det, _err } }), 12);
        det.Margin = new(0, 10);

        var root = new Grid { RowDefinitions = new("Auto,Auto,236,*,70"), Margin = new(16, 10) };
        R(root, hdr, 0); R(root, tabs, 1); R(root, Box(tbl, 0), 2); R(root, det, 3);
        R(root, Row(8, _back, _ack, _wizB, _rst, _delB), 4);
        return root;
    }

    private Border BuildPopupOverlay()
    {
        var bar = new Border
        {
            Background = Pal.ActiveAlarmBannerYellowBrush, BorderBrush = Pal.ServiceWarnBannerBorderBrush,
            BorderThickness = new(2), CornerRadius = new(5), Padding = new(18, 12), MaxWidth = 900,
            HorizontalAlignment = HA.Center, VerticalAlignment = VA.Top, Margin = new(0, 44, 0, 0),
            Child = Row(12, _popup,
                MB("✓", ABK.Confirm, "Pb12_PopupConfirmBtn", () => _ = _vm.ConfirmPopupAsync()),
                MB("×", ABK.Cancel, "Pb12_PopupDismissBtn", () => _vm.DismissPopupEscape())),
        };
        return Reg(new Border { Name = "Pb12_PopupOverlay", Width = Width, Height = Height, Background = Pal.ModalVeilBrush, IsVisible = false, Child = bar });
    }

    private Border Mdl(string n, string t, Action cls, Control[] b, Control[] k, bool wide = false)
    {
        var st = new StackPanel { Spacing = 10 };
        foreach (var c in b) st.Children.Add(c);
        st.Children.Add(Card.CreateButtonRow(k));
        return Reg(new Border { Name = n, IsVisible = false, Child = new Card(t, wide, true, null, null, cls) { BodyContent = st } });
    }

    private void OnChanged(object? s, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        var scope = _binder.RebuildScope();
        var sh = _vm.Shell; var loc = sh.Localizer; var st = _vm.Store;
        _chrome.Refresh(sh);
        bool en = loc.CurrentLanguage == "EN", vwr = st.IsViewerReadOnly;
        bool svc = !vwr && sh.CurrentRole == UserRole.Service, hasAct = st.ActiveEvents.Count > 0;

        _chrome.TopBannerButton.Background = hasAct ? Pal.ActiveAlarmBannerYellowBrush : Pal.RailTealBrush;
        _chrome.TopBannerText.Foreground = hasAct ? Ink : Pal.BarInkBrush;

        _title.Text = loc["pb12.title"];
        _ctx.Text = $"{sh.WorkingPart?.Name ?? "—"} · {sh.ActiveBendId ?? "—"} · {sh.CurrentProfileCode}";
        _tAct.Content = $"{loc["pb12.active"]} · {st.ActiveEvents.Count}";
        _tHist.Content = $"{loc["pb12.history"]} · {st.AllEvents.Count}";
        Tab(_tAct, _vm.ActiveTab == "ACTIVE"); Tab(_tHist, _vm.ActiveTab == "HISTORY");
        _ack.Content = loc["pb12.ack"]; _rst.Content = loc["pb12.reset"]; _wizB.Content = loc["pb12.wizard"];
        _polB.Content = loc["pb12.policy"]; _delB.Content = loc["pb12.delete"]; _expB.Content = loc["pb12.export"];
        _stop.Content = loc["pb09.stop"]; _stop.IsEnabled = true;

        _ack.IsEnabled = _rst.IsEnabled = _expB.IsEnabled = !vwr;
        _polB.IsEnabled = _delB.IsEnabled = svc;
        _storage.Text = $"{st.StorageStatus}{(st.IsCapacityOverflow ? " | OVERFLOW" : "")}";
        _noAxis.Text = st.IsNoAxisBackgaugeDimmed ? "NO_AXIS (X/R/Z1/Z2 DIMMED)" : st.IsBackgaugePositioningLocked ? "BG_LOCKED" : "BG_NORMAL";
        _noAxisTri.IsVisible = st.ShowNoAxisRightTriangle;

        _rows.Children.Clear();
        foreach (var r in _vm.DisplayedRows)
        {
            var btn = BuildRow(r, r.EventId == _vm.SelectedEvent?.EventId, en);
            string id = r.EventId; btn.Click += (_, _) => _vm.SelectEvent(id);
            _rows.Children.Add(DynamicScopeBinder.RegisterDynamic(scope, btn));
        }

        var se = _vm.SelectedEvent;
        _detHdr.Text = se is not null ? $"{se.Code} · {(en ? se.TitleEn : se.TitleVi)}" : (en ? "No message" : "Chưa có thông báo");
        _det.Text = se is not null ? FormatDetail(se, en) : "—";
        _err.Text = _vm.LastErrorCode ?? "";
        _polErr.Text = _vm.IsPolicyModalOpen ? (_vm.LastErrorCode ?? "") : "";
        _popM.IsVisible = st.ActivePopup is not null; _popup.Text = st.FormatPopupDisplayText(loc.CurrentLanguage);
        _wizM.IsVisible = _vm.ActiveWizard is not null; _wiz.Text = _vm.ActiveWizard is { } w ? $"WIZ:{w.EventId} -> {w.Phase}" : "";
        _polM.IsVisible = _vm.IsPolicyModalOpen;
        _sync = true;
        if (_daysBox.Text != _vm.PolicyDaysBuffer) _daysBox.Text = _vm.PolicyDaysBuffer;
        if (_maxBox.Text != _vm.PolicyMaxBuffer) _maxBox.Text = _vm.PolicyMaxBuffer;
        _sync = false;
        _delM.IsVisible = _vm.ActiveDeletePreview is not null; _del.Text = _vm.ActiveDeletePreview is { } dp ? $"DEL:{dp.EligibleEventIds.Count}" : "";
        _expM.IsVisible = _vm.ExportPreviewJson is not null; _exp.Text = _vm.ExportPreviewJson ?? "";
    }

    private static string Inv(FormattableString f) => FormattableString.Invariant(f);

    private static string FormatDetail(MessageEventRecord se, bool en) => string.Join(" | ",
        Inv($"{se.EventId} [{se.Severity}] {se.Family}/{se.Code} v{se.CatalogueVersion}"),
        en ? se.DetailEn : se.DetailVi, $"Axis:{se.AxisScope ?? "ANY"}", $"Own:{se.Owner}", $"Eff:{se.CycleEffect}",
        $"Recov:{se.RecoveryRequirement}", $"Ref:{se.OemReference}", $"Map:{se.HardwareMapping}",
        Inv($"Src:{se.SourceId}/{se.SourceSession}#{se.SourceSequence}@{se.SourceTimeIso ?? "null"}"),
        $"Recv:{se.ReceiveUtcIso}", $"Ctx:{se.CallerScreenId}/{se.PartId ?? "—"}/{se.BendId ?? "—"}/{se.ProfileCode}",
        Inv($"Act:{se.IsActiveCondition} Latch:{se.IsLatched} Read:{se.IsRead}({se.ReadByRole ?? "—"}@{se.ReadUtcIso ?? "—"})"),
        Inv($"Store:{se.StorageStatus}/Dur:{se.IsDurable}"));

    private Button BuildRow(MessageEventRecord r, bool sel, bool en)
    {
        var g = new Grid { ColumnDefinitions = new("96,170,*,120,100"), Margin = new(10, 0) };
        string utc = r.ReceiveUtcIso.Length >= 19 ? r.ReceiveUtcIso.Substring(11, 8) : r.ReceiveUtcIso;
        var chip = new Border { BorderBrush = Bdr, BorderThickness = new(1), CornerRadius = new(3), Padding = new(6, 2), HorizontalAlignment = HA.Left, Child = T(null, 12, Ink, FW.SemiBold, tx: r.Code) };
        C(g, T(null, 13, Ink, tx: utc), 0); C(g, chip, 1);
        C(g, T(null, 13, Ink, mw: 520, tx: $"● {(en ? r.TitleEn : r.TitleVi)}"), 2);
        C(g, T(null, 12, Ctx, tx: r.IsActiveCondition ? (en ? "Active" : "Còn hiệu lực") : (en ? "Cleared" : "Đã hết")), 3);
        C(g, T(null, 12, Ctx, tx: r.IsRead ? (en ? "Read" : "Đã đọc") : (en ? "Unread" : "Chưa đọc")), 4);
        return new Button
        {
            Name = $"Pb12_Row_{r.EventId}", Theme = Themes.FlatButton, HorizontalAlignment = HA.Stretch, HorizontalContentAlignment = HA.Stretch,
            Height = 42, Background = sel ? Pal.NoticeBackgroundBrush : Wht,
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1), Content = g,
        };
    }

    private TC Reg<TC>(TC c) where TC : Control => _binder.RegisterStatic(c);
    private TextBlock RT(string n, double fs, IBrush fg, FW w = FW.Normal, bool wr = false, string tx = "") => Reg(T(n, fs, fg, w, wr, tx));
    private Button MB(string lbl, ABK kind, string name, Action click) => Reg(Card.CreateActionButton(lbl, kind, name, null, click));
    private static ScrollViewer Scr(Control c) => new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = c };
    private static Border Box(Control c, double pad) => new() { Background = Wht, BorderBrush = Bdr, BorderThickness = new(1), Padding = new(pad), Child = c };
    private static void Tab(Button b, bool on) { b.Background = on ? Pal.MenuRowTealBrush : Wht; b.Foreground = on ? Wht : Ink; }
    private static void C(Grid g, Control c, int col) { Grid.SetColumn(c, col); g.Children.Add(c); }
    private static void R(Grid g, Control c, int row) { Grid.SetRow(c, row); g.Children.Add(c); }
    private static StackPanel Row(double sp, params Control[] items) { var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = sp, VerticalAlignment = VA.Center }; foreach (var i in items) p.Children.Add(i); return p; }

    private Button Btn(string n, string tx, Action click)
    {
        var b = new Button
        {
            Name = n, Theme = Themes.TileButton, Height = 38, Padding = new(14, 0), FontSize = 14, FontWeight = FW.SemiBold,
            Background = Wht, Foreground = Ink, BorderBrush = Bdr, BorderThickness = new(1), Content = tx,
        };
        b.Click += (_, _) => click();
        return Reg(b);
    }

    private TextBlock T(string? n, double fs, IBrush fg, FW w = FW.Normal, bool wr = false, string tx = "", double? mw = null)
    {
        var tb = new TextBlock { Name = n, Text = tx, FontSize = fs, FontWeight = w, Foreground = fg, FontFamily = _font, VerticalAlignment = VA.Center };
        if (mw.HasValue) { tb.MaxWidth = mw.Value; tb.TextTrimming = TextTrimming.CharacterEllipsis; }
        if (wr) tb.TextWrapping = TextWrapping.Wrap;
        return tb;
    }
}
