using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using HA = Avalonia.Layout.HorizontalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.Service;

/// <summary>
/// Vertical Strangler screen module for approved SERVICE-LOGS-B01 baseline.
/// </summary>
public sealed class ServiceLogsScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new ServiceLogsScreenModule());

    public string ScreenId => "SERVICE-LOGS";
    public Type ViewModelType => typeof(ServiceLogsViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new ServiceLogsView((ServiceLogsViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 Service Ice-Slate diagnostic logs surface matching list-vi.png.
/// </summary>
public sealed class ServiceLogsSurfaceView : UserControl
{
    private static readonly string[] Severities = [string.Empty, "INFO", "WARN", "ERROR", "FATAL", "UNKNOWN"];
    private static readonly IBrush SevInfoBg = new ImmutableSolidColorBrush(Color.FromRgb(0xE2, 0xEC, 0xEE));
    private static readonly IBrush SevWarnBg = new ImmutableSolidColorBrush(Color.FromRgb(0xF6, 0xE6, 0xB8));
    private static readonly IBrush SevErrBg = new ImmutableSolidColorBrush(Color.FromRgb(0xF5, 0xDC, 0xD4));

    private readonly ServiceLogsViewModel _vm;
    private readonly DynamicScopeBinder _scope;
    private readonly ServiceSlimChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _title, _restTb, _metaTb, _expTb, _delTb, _rotTb, _detTb, _pb12Tb, _status, _hT, _hS, _hSrc, _hInf, _hint;
    private readonly TextBox _srchBox, _srcBox, _fromBox, _toBox, _pb12Box, _delBox;
    private readonly ComboBox _sevCombo;
    private readonly StackPanel _rowsPanel;
    private readonly Border _restPanel, _wsPanel, _delModal, _rotModal, _detModal, _pb12Modal;
    private readonly Button _menuBtn, _refBtn, _prevBtn, _nextBtn, _detBtn, _pb12Btn, _delBtn, _rotBtn, _expBtn;
    private readonly Button _okDelBtn, _noDelBtn, _okRotBtn, _noRotBtn, _clDetBtn, _clPb12Btn;
    private string _rowsSig = "<init>";
    private bool _sub, _syncing;

    public ServiceLogsSurfaceView(ServiceLogsViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _scope = new DynamicScopeBinder(this, facadeOwner);

        _chrome = new ServiceSlimChromeView(_scope.CurrentScope, backButtonName: "ServiceLogs_BackBtn")
        { OnBackClick = () => _vm.NavigateBack() };
        _chrome.BreadcrumbText.Text = "Menu → … → Service → Logs";
        _scope.RegisterStatic(_chrome.BackButton);

        _title = Reg(Kit.Text("ServiceLogs_PageTitleText", _font, 26, Pal.BodyInkBrush, true));
        _status = Reg(Kit.Text("ServiceLogs_StatusText", _font, 13, Pal.ErrorInkBrush, true));
        var header = Kit.RowGrid("*,Auto", 12, new(0, 0, 0, 8), _title, _status);

        _restTb = WrapTb("ServiceLogs_RestrictedText", 16, Pal.ErrorInkBrush, true);
        _restPanel = Reg(new Border
        {
            Name = "ServiceLogs_RestrictedPanel", Background = Pal.ErrorBackgroundBrush,
            BorderBrush = Pal.ErrorBorderBrush, BorderThickness = new(4, 1, 1, 1), Padding = new(18), Child = _restTb,
        });

        _srchBox = Box("ServiceLogs_SearchBox", 170, v => _vm.SearchText = v, "Search...");
        _sevCombo = Reg(new ComboBox { Name = "ServiceLogs_SeverityCombo", Width = 115, MinHeight = 32, ItemsSource = Severities, FontSize = 13 });
        _sevCombo.SelectionChanged += (_, _) => { if (!_syncing) _vm.SeverityFilter = _sevCombo.SelectedItem as string ?? string.Empty; };
        _srcBox = Box("ServiceLogs_SourceBox", 125, v => _vm.SourceFilter = v, "Source...");
        _fromBox = Box("ServiceLogs_FromUtcBox", 185, v => _vm.FromUtcInput = v, "From UTC (Z)");
        _toBox = Box("ServiceLogs_ToUtcBox", 185, v => _vm.ToUtcInput = v, "To UTC (Z)");
        _refBtn = Out("ServiceLogs_RefreshBtn", "Refresh", () => { _ = _vm.RefreshAsync(); }, new(12, 6));
        var filterRow = Kit.HStack(8, _srchBox, _sevCombo, _srcBox, _fromBox, _toBox, _refBtn);

        _metaTb = Reg(Kit.Text("ServiceLogs_MetaText", _font, 12, Pal.BodyInkBrush));
        var metaBanner = Kit.WarnBanner(_metaTb, new(0, 6, 0, 6));

        _hT = Hdr(); _hS = Hdr(); _hSrc = Hdr(); _hInf = Hdr();
        var tblHdr = new Border
        {
            Background = Pal.ServiceTableHeaderBrush, BorderBrush = Kit.BorderMuted, BorderThickness = new(0, 0, 0, 1),
            Padding = new(10, 7), Child = Kit.RowGrid("148,78,108,*", 8, default, _hT, _hS, _hSrc, _hInf),
        };
        _rowsPanel = Reg(new StackPanel { Name = "ServiceLogs_RowsPanel", Spacing = 0 });
        var leftCard = Kit.Card(GridV("Auto,*", tblHdr, new ScrollViewer { Content = _rowsPanel }), default, Pal.ServiceCardBrush);

        _hint = Kit.Text(null, _font, 13, Pal.ContextInkBrush);
        _delTb = WrapTb("ServiceLogs_DeletePreviewText", 12, Pal.ErrorInkBrush);
        _delBox = Box("ServiceLogs_DeleteConfirmBox", 130, v => _vm.DeleteConfirmationInput = v, "DELETE");
        _okDelBtn = Solid("ServiceLogs_ConfirmDeleteBtn", "Confirm", Pal.ErrorBorderBrush, () => { _ = _vm.ConfirmDeleteSelectedAsync(); });
        _noDelBtn = Out("ServiceLogs_CancelDeleteBtn", "Cancel", _vm.CancelDeletePreview, new(10, 5), 12);
        _delModal = InlineCard("ServiceLogs_DeleteModal", Pal.ErrorBackgroundBrush, Pal.ErrorBorderBrush,
            Kit.VStack(6, _delTb, Kit.HStack(6, _delBox, _okDelBtn, _noDelBtn)));

        _rotTb = WrapTb("ServiceLogs_RotatePreviewText", 12, Pal.ClockInkBrush);
        _okRotBtn = Solid("ServiceLogs_ConfirmRotateBtn", "Confirm", Pal.SkyPrimaryBtnTealBrush, () => { _ = _vm.ConfirmRotateAsync(); });
        _noRotBtn = Out("ServiceLogs_CancelRotateBtn", "Cancel", _vm.CancelRotatePreview, new(10, 5), 12);
        _rotModal = InlineCard("ServiceLogs_RotateModal", Pal.NoticeBackgroundBrush, Pal.NoticeBorderBrush,
            Kit.VStack(6, _rotTb, Kit.HStack(6, _okRotBtn, _noRotBtn)));

        _expTb = WrapTb("ServiceLogs_ExportPreviewText", 11, Pal.ReceiptInkBrush);
        var rightCard = Kit.Card(new ScrollViewer { Content = Kit.VStack(8, _hint, _delModal, _rotModal, _expTb) }, new(10), Pal.ServiceCardBrush);
        var centerGrid = Kit.RowGrid("*,330", 12, default, leftCard, rightCard);

        _prevBtn = Out("ServiceLogs_PrevPageBtn", "‹ Prev", () => { _ = _vm.PrevPageAsync(); });
        _nextBtn = Out("ServiceLogs_NextPageBtn", "Next ›", () => { _ = _vm.NextPageAsync(); });
        _detBtn = Out("ServiceLogs_DetailBtn", "Detail", () => _vm.OpenDetail());
        _pb12Box = Box("ServiceLogs_Pb12RefBox", 112, v => _vm.Pb12RefInput = v, "MSG-0001");
        _pb12Btn = Out("ServiceLogs_Pb12ProxyBtn", "PB12", () => _vm.OpenPb12ContextProxy());
        _expBtn = Out("ServiceLogs_ExportBtn", "Export", () => { _ = _vm.ExportFilteredAsync(); });
        _delBtn = Out("ServiceLogs_DeletePreviewBtn", "Delete...", () => _vm.BeginDeleteSelected());
        _rotBtn = Out("ServiceLogs_RotatePreviewBtn", "Rotate...", () => _vm.BeginRotatePreview());
        _menuBtn = Out("ServiceLogs_MenuBtn", "Back", () => _vm.NavigateBack(), new(12, 6));
        var bottomBar = new Border
        {
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 1, 0, 0), Padding = new(0, 8, 0, 0), Margin = new(0, 8, 0, 0),
            Child = Kit.RowGrid("Auto,Auto,*,Auto,Auto,Auto,Auto,Auto,Auto,Auto", 6, default,
                _prevBtn, _nextBtn, new Border(), _detBtn, _pb12Box, _pb12Btn, _expBtn, _delBtn, _rotBtn, _menuBtn),
        };

        _wsPanel = Reg(new Border { Name = "ServiceLogs_WorkspacePanel", Child = GridV("Auto,Auto,*,Auto", filterRow, metaBanner, centerGrid, bottomBar) });
        var mainGrid = GridV("Auto,*", header, new Grid { Children = { _restPanel, _wsPanel } });
        _chrome.BodyHost.Content = new Border { Background = Pal.ServiceCanvasBrush, Padding = new(20, 12, 20, 10), Child = mainGrid };

        _detTb = WrapTb("ServiceLogs_DetailBodyText", 14, Pal.BodyInkBrush);
        _detModal = Modal("ServiceLogs_DetailModal", "Log Detail", "ServiceLogs_CloseDetailBtn", _vm.CloseDetail, _detTb, out _clDetBtn);
        _pb12Tb = WrapTb("ServiceLogs_Pb12BodyText", 14, Pal.BodyInkBrush);
        _pb12Modal = Modal("ServiceLogs_Pb12ProxyModal", "PB12 Context (Read-Only)", "ServiceLogs_ClosePb12ProxyBtn", _vm.ClosePb12ContextProxy, _pb12Tb, out _clPb12Btn);
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnShellChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnShellChanged; _sub = false; } };
        Refresh();
    }

    public ServiceLogsViewModel ViewModel => _vm;
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        _syncing = true;
        try
        {
            var l = _vm.Shell.Localizer; bool en = l.CurrentLanguage == "EN";
            _chrome.RefreshStatusFooter(_vm.Shell);
            _chrome.BreadcrumbText.Text = en ? "Menu → … → Service → Logs" : "Trình đơn → … → Dịch vụ → Nhật ký";
            _title.Text = l["sl.title"]; _menuBtn.Content = en ? "Back" : "Trở về"; _refBtn.Content = l["info.refresh"];
            _srchBox.Watermark = l["sl.search_hint"]; _srcBox.Watermark = l["sl.src_hint"];
            _restTb.Text = l["sl.restricted"]; _detBtn.Content = l["sl.detail"]; _pb12Btn.Content = l["sl.pb12_proxy"];
            _delBtn.Content = l["sl.del_sel"]; _rotBtn.Content = l["sl.rotate"]; _expBtn.Content = l["sl.export"];
            _okDelBtn.Content = _okRotBtn.Content = l["kp.confirm"];
            _noDelBtn.Content = _noRotBtn.Content = l["kp.cancel"];
            _clDetBtn.Content = _clPb12Btn.Content = l["pb09.close"];
            _hT.Text = en ? "UTC Time" : "Thời gian UTC"; _hS.Text = en ? "Severity" : "Mức độ";
            _hSrc.Text = en ? "Source" : "Nguồn"; _hInf.Text = en ? "Information" : "Thông tin";
            _hint.Text = _vm.SelectedRecord is { } sel ? $"{_vm.FormatRecordId(sel)}\n{sel.RedactedSummary}" : (en ? "Select a log record to inspect." : "Chọn bản ghi để xem nguồn và chi tiết.");

            _restPanel.IsVisible = _vm.IsRestricted; _wsPanel.IsVisible = !_vm.IsRestricted;
            Kit.SyncBox(_srchBox, _vm.SearchText); Kit.SyncBox(_srcBox, _vm.SourceFilter);
            Kit.SyncBox(_fromBox, _vm.FromUtcInput); Kit.SyncBox(_toBox, _vm.ToUtcInput);
            Kit.SyncBox(_pb12Box, _vm.Pb12RefInput); Kit.SyncBox(_delBox, _vm.DeleteConfirmationInput);
            if ((_sevCombo.SelectedItem as string ?? string.Empty) != _vm.SeverityFilter) _sevCombo.SelectedItem = _vm.SeverityFilter;

            _prevBtn.IsEnabled = _vm.CanPrevPage; _nextBtn.IsEnabled = _vm.CanNextPage;
            _okDelBtn.IsEnabled = _okRotBtn.IsEnabled = !_vm.IsCommitting;
            string unk = _vm.HasActiveUtcFilter ? $" | UnkExcluded:{_vm.ExcludedUnknownUtcCount}" : string.Empty;
            _metaTb.Text = $"Quality:{_vm.SnapshotQuality} | Page:{_vm.PageIndex + 1}/{_vm.TotalPages} | Matched:{_vm.TotalMatched}{unk}" +
                $" | Newer:{_vm.HasNewerCollectorActivity} | Full:{_vm.IsBufferFull} (Dropped:{_vm.DroppedCount})";

            _delModal.IsVisible = _vm.IsDeletePreviewOpen && !_vm.IsRestricted; _delTb.Text = _vm.DeletePreviewSummary;
            _rotModal.IsVisible = _vm.IsRotatePreviewOpen && !_vm.IsRestricted; _rotTb.Text = _vm.RotatePreviewSummary;
            _expTb.Text = _vm.ExportedJsonPreview is null ? string.Empty : $"{_vm.ExportAlias} => {_vm.ExportedJsonPreview}";

            var sr = _vm.SelectedRecord;
            _detModal.IsVisible = _vm.IsDetailOpen && sr is not null && !_vm.IsRestricted;
            _detTb.Text = sr is null ? string.Empty
                : $"{_vm.FormatRecordId(sr)} | UTC:{ServiceLogsViewModel.FormatRecordedUtc(sr)} [{ServiceLogsViewModel.GetClockQuality(sr)}]" +
                  $" | {sr.Severity} | {sr.Code} | {sr.Source} | {sr.RedactedSummary}";
            _pb12Modal.IsVisible = _vm.IsPb12ProxyOpen && !_vm.IsRestricted;
            string pm = _vm.Pb12ProxyRecord is { } m ? $"{m.MessageId} · {m.Code} · {m.Severity} · Ack:{m.Acknowledged}" : "—";
            _pb12Tb.Text = !_vm.IsPb12ProxyOpen ? string.Empty
                : $"READ-ONLY PB12 PROXY [{_vm.Pb12ProxyStatus}] Ref:{_vm.Pb12ProxyRefId ?? "—"} | {pm}";

            RebuildRows();
            _status.Text = _vm.LastErrorCode ?? string.Empty;
        }
        finally { _syncing = false; }
    }

    private void RebuildRows()
    {
        string sig = $"{_vm.IsRestricted}|{_vm.SelectedSequenceId}|{string.Join('|', _vm.VisibleItems.Select(r => $"{r.SequenceId}:{r.Code}:{r.Severity}"))}";
        if (sig == _rowsSig) return;
        _rowsSig = sig; _rowsPanel.Children.Clear();
        var ns = _scope.RebuildScope();
        if (_vm.IsRestricted) return;
        foreach (var r in _vm.VisibleItems)
        {
            long id = r.SequenceId; bool sel = _vm.SelectedSequenceId == id;
            IBrush fg = sel ? Pal.WhiteBrush : Pal.BodyInkBrush, subFg = sel ? Pal.BarInkBrush : Pal.ContextInkBrush;
            var sevBadge = new Border
            {
                Background = r.Severity is "ERROR" or "FATAL" ? SevErrBg : r.Severity is "WARN" or "UNKNOWN" ? SevWarnBg : SevInfoBg,
                CornerRadius = new(3), Padding = new(6, 2), HorizontalAlignment = HA.Left, Child = Txt(r.Severity, Pal.ClockInkBrush, 11, true),
            };
            var rowGrid = Kit.RowGrid("148,78,108,*", 8, default,
                Txt(ServiceLogsViewModel.FormatRecordedUtc(r), fg), sevBadge, Txt(r.Source, fg),
                Kit.VStack(1, Txt($"#{id} · {r.Code}", fg, 12, true), Txt(r.RedactedSummary, subFg, 11)));
            var btn = DynamicScopeBinder.RegisterDynamic(ns, new Button
            {
                Name = $"ServiceLogs_Row_{id}", Theme = IndustrialControlThemes.FlatButton,
                HorizontalAlignment = HA.Stretch, HorizontalContentAlignment = HA.Stretch,
                Background = sel ? Pal.MenuRowTealBrush : Pal.ServiceCardBrush,
                BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1), Padding = new(10, 7), Content = rowGrid,
            });
            btn.Click += (_, _) => _vm.SelectRecord(id);
            _rowsPanel.Children.Add(btn);
        }
    }

    private Border Modal(string name, string title, string closeName, Action onClose, TextBlock bodyTb, out Button closeBtn)
    {
        closeBtn = Reg(IndustrialModalCard.CreateActionButton("Close", ActionButtonKind.Cancel, closeName, null, onClose));
        var body = Kit.VStack(10, bodyTb, IndustrialModalCard.CreateButtonRow(closeBtn));
        var card = Kit.CreateFittedModal(title, false, onClose, ServiceSlimChromeView.BodyWidth, ServiceSlimChromeView.BodyHeight, body);
        var b = Reg(new Border { Name = name, Width = ServiceSlimChromeView.BodyWidth, Height = ServiceSlimChromeView.BodyHeight, IsVisible = false, Child = card });
        Canvas.SetLeft(b, Pal.ServiceSlimRailWidth); Canvas.SetTop(b, ServiceSlimChromeView.BarHeight);
        _chrome.OverlayHost.Children.Add(b); return b;
    }

    private static Grid GridV(string defs, params Control[] items)
    {
        var g = new Grid { RowDefinitions = new(defs) };
        for (int i = 0; i < items.Length; i++) { Grid.SetRow(items[i], i); g.Children.Add(items[i]); }
        return g;
    }

    private TextBlock Hdr() => Kit.Text(null, _font, 12, Pal.BodyInkBrush, true);
    private TextBlock Txt(string s, IBrush fg, double fs = 12, bool bold = false) => Kit.Text(null, _font, fs, fg, bold).WithText(s);
    private Border InlineCard(string name, IBrush bg, IBrush brd, Control child) => Reg(new Border
    { Name = name, Background = bg, BorderBrush = brd, BorderThickness = new(1), CornerRadius = new(3), Padding = new(8), Child = child });
    private TextBlock WrapTb(string name, double fs, IBrush fg, bool bold = false) => Reg(new TextBlock
    { Name = name, FontFamily = _font, FontSize = fs, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, Foreground = fg, TextWrapping = TextWrapping.Wrap });
    private TextBox Box(string name, double w, Action<string> set, string wm) => Reg(Kit.Box(name, w, () => _syncing, set, wm));
    private Button Out(string name, string text, Action tap) => Out(name, text, tap, new(10, 6));
    private Button Out(string name, string text, Action tap, Thickness pad, double fs = 13) => Reg(Kit.OutlineBtn(name, text, tap, pad, fs));
    private Button Solid(string name, string text, IBrush bg, Action tap) => Reg(Kit.SolidBtn(name, text, bg, Pal.WhiteBrush, tap, new Thickness(10, 5), 12));
    private T Reg<T>(T control) where T : Control => _scope.RegisterStatic(control);
}
