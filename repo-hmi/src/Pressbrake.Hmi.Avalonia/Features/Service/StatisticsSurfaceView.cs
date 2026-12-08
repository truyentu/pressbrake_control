using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using HA = Avalonia.Layout.HorizontalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.Service;

/// <summary>
/// Vertical Strangler screen module for approved STATISTICS-B01 baseline.
/// </summary>
public sealed class StatisticsScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new StatisticsScreenModule());

    public string ScreenId => "STATISTICS";
    public Type ViewModelType => typeof(StatisticsViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new StatisticsView((StatisticsViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 Service Ice-Slate machine statistics surface (STATISTICS-B01).
/// </summary>
public sealed class StatisticsSurfaceView : UserControl
{
    private static readonly IBrush QualOkBg = new ImmutableSolidColorBrush(Color.FromRgb(0xD8, 0xEC, 0xD2));
    private static readonly IBrush QualWarnBg = new ImmutableSolidColorBrush(Color.FromRgb(0xF6, 0xE6, 0xB8));
    private static readonly IBrush QualMuteBg = new ImmutableSolidColorBrush(Color.FromRgb(0xDF, 0xE6, 0xE8));

    private readonly StatisticsViewModel _vm;
    private readonly DynamicScopeBinder _scope;
    private readonly ServiceSlimChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _title, _provText, _qualBadge, _warnText, _previewBody, _detailBody, _status, _footNote;
    private readonly TextBlock _hMetric, _hLife, _hPeriod, _hSess, _hQual, _hSrc;
    private readonly TextBox _confirmBox;
    private readonly StackPanel _metricsPanel;
    private readonly Border _provBanner, _warnBanner, _resetModal, _detailModal;
    private readonly Button _menuBtn, _openResetBtn, _confirmResetBtn, _cancelResetBtn, _closeDetailBtn;
    private readonly IndustrialModalCard _resetCard, _detailCard;
    private bool _sub, _syncing;

    public StatisticsSurfaceView(StatisticsViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _scope = new DynamicScopeBinder(this, facadeOwner);

        _chrome = new ServiceSlimChromeView(_scope.CurrentScope, backButtonName: "Stats_BackBtn")
        { OnBackClick = () => _vm.NavigateBack() };
        _chrome.BreadcrumbText.Text = "Menu → … → Service → Statistics";
        _scope.RegisterStatic(_chrome.BackButton);

        _title = Reg(Kit.Text("Stats_PageTitleText", _font, 28, Pal.BodyInkBrush, true));
        _status = Reg(Kit.Text("Stats_StatusText", _font, 13, Pal.ErrorInkBrush, true));
        _qualBadge = Reg(Kit.Text("Stats_QualityBadge", _font, 13, Pal.ClockInkBrush, true));
        var qualPill = new Border
        {
            Background = Pal.ServiceCardBrush, BorderBrush = Pal.TableDividerBorderBrush,
            BorderThickness = new(1), CornerRadius = new(3), Padding = new(12, 6), Child = _qualBadge,
        };
        var header = Kit.RowGrid("*,Auto,Auto", 12, new(0, 0, 0, 10), _title, _status, qualPill);

        _provText = Kit.Text(null, _font, 13, Pal.BodyInkBrush);
        _provBanner = Kit.WarnBanner(_provText, new(0, 0, 0, 8));
        _provBanner.Name = "Stats_ProvenanceBanner";
        Reg(_provBanner);

        _warnText = Reg(new TextBlock
        { Name = "Stats_IncompleteWarningText", FontFamily = _font, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Pal.ErrorInkBrush, TextWrapping = TextWrapping.Wrap });
        _warnBanner = new Border
        {
            Background = Pal.ErrorBackgroundBrush, BorderBrush = Pal.ErrorBorderBrush,
            BorderThickness = new(4, 1, 1, 1), Padding = new(12, 6), Margin = new(0, 0, 0, 8), Child = _warnText,
        };

        _hMetric = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true);
        _hLife = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true);
        _hPeriod = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true);
        _hSess = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true);
        _hQual = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true);
        _hSrc = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true, HA.Center);
        var tblHeader = new Border
        {
            Background = Pal.ServiceTableHeaderBrush, BorderBrush = Pal.TableDividerBorderBrush,
            BorderThickness = new(1, 1, 1, 0), Padding = new(14, 9),
            Child = Kit.RowGrid("*,122,122,106,136,96", 10, default, _hMetric, _hLife, _hPeriod, _hSess, _hQual, _hSrc),
        };

        _metricsPanel = Reg(new StackPanel { Name = "Stats_MetricsPanel", Spacing = 0 });
        var tableFrame = new Border
        {
            Background = Pal.ServiceCardBrush, BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(1),
            Child = new ScrollViewer { Content = _metricsPanel },
        };

        _footNote = Kit.Text(null, _font, 13, Pal.ContextInkBrush);
        _openResetBtn = Out("Stats_OpenResetPreviewBtn", "Reset Period", () => _vm.BeginResetPreview(), new(14, 8), 14);
        _menuBtn = Out("Stats_MenuBtn", "Back", () => _vm.NavigateBack(), new(16, 8), 14);
        var footer = new Border
        {
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 1, 0, 0),
            Padding = new(0, 10, 0, 0), Margin = new(0, 10, 0, 0),
            Child = Kit.RowGrid("*,Auto,Auto", 10, default, _footNote, _openResetBtn, _menuBtn),
        };

        var bodyGrid = new Grid { RowDefinitions = new("Auto,Auto,Auto,Auto,*,Auto") };
        Control[] rows = [header, _provBanner, _warnBanner, tblHeader, tableFrame, footer];
        for (int i = 0; i < rows.Length; i++) { Grid.SetRow(rows[i], i); bodyGrid.Children.Add(rows[i]); }
        _chrome.BodyHost.Content = new Border { Background = Pal.ServiceCanvasBrush, Padding = new(24, 14, 24, 12), Child = bodyGrid };

        _previewBody = Reg(new TextBlock { Name = "Stats_ResetPreviewBodyText", FontFamily = _font, FontSize = 14, Foreground = Pal.BodyInkBrush, TextWrapping = TextWrapping.Wrap });
        _confirmBox = Reg(Kit.Box("Stats_ConfirmInputBox", 200, () => _syncing, v => _vm.ConfirmationInput = v, "RESET"));
        _confirmResetBtn = Reg(IndustrialModalCard.CreateActionButton("Confirm", ActionButtonKind.Confirm, "Stats_ConfirmResetBtn", null, () => { _ = _vm.ConfirmResetPeriodAsync(); }));
        _cancelResetBtn = Reg(IndustrialModalCard.CreateActionButton("Cancel", ActionButtonKind.Cancel, "Stats_CancelResetBtn", null, _vm.CancelResetPreview));
        _resetCard = Kit.CreateFittedModal("Reset Period", false, _vm.CancelResetPreview,
            ServiceSlimChromeView.BodyWidth, ServiceSlimChromeView.BodyHeight,
            Kit.VStack(12, _previewBody, Kit.HStack(10, _confirmBox, _confirmResetBtn, _cancelResetBtn)));
        _resetModal = PlaceModal("Stats_ResetPreviewModal", _resetCard);

        _detailBody = Reg(new TextBlock { Name = "Stats_DetailBodyText", FontFamily = _font, FontSize = 15, Foreground = Pal.BodyInkBrush, TextWrapping = TextWrapping.Wrap });
        _closeDetailBtn = Reg(IndustrialModalCard.CreateActionButton("Close", ActionButtonKind.Cancel, "Stats_CloseDetailBtn", null, _vm.CloseDetail));
        _detailCard = Kit.CreateFittedModal("Metric Detail", false, _vm.CloseDetail,
            ServiceSlimChromeView.BodyWidth, ServiceSlimChromeView.BodyHeight,
            Kit.VStack(12, _detailBody, IndustrialModalCard.CreateButtonRow(_closeDetailBtn)));
        _detailModal = PlaceModal("Stats_DetailModal", _detailCard);
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnShellChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnShellChanged; _sub = false; } };
        Refresh();
    }

    public StatisticsViewModel ViewModel => _vm;
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        _syncing = true;
        try
        {
            var loc = _vm.Shell.Localizer; bool isEn = loc.CurrentLanguage == "EN";
            _chrome.RefreshStatusFooter(_vm.Shell);
            _chrome.BreadcrumbText.Text = isEn ? "Menu → … → Service → Statistics" : "Trình đơn → … → Dịch vụ → Thống kê";
            _title.Text = loc["stat.title"]; _menuBtn.Content = isEn ? "Back" : "Trở về";
            _openResetBtn.Content = loc["stat.reset_period"];
            _confirmResetBtn.Content = loc["kp.confirm"]; _cancelResetBtn.Content = loc["kp.cancel"];
            _closeDetailBtn.Content = loc["pb09.close"];
            _provText.Text = $"{loc["stat.prov"]} · {_vm.BindingSummary}";
            _qualBadge.Text = $"[{_vm.OverallQuality}]";

            _hMetric.Text = isEn ? "Metric" : "Chỉ số"; _hLife.Text = isEn ? "Lifetime" : "Suốt đời";
            _hPeriod.Text = isEn ? "Period" : "Từ lần reset"; _hSess.Text = isEn ? "Session" : "Phiên";
            _hQual.Text = isEn ? "Quality" : "Chất lượng"; _hSrc.Text = isEn ? "Source" : "Nguồn";
            _footNote.Text = isEn
                ? "Machine counters only · isolated from PB04 part/bend counters and PB12 messages."
                : "Đây là thống kê máy, tách biệt bộ đếm part/bend (PB04) và thông báo (PB12).";

            _warnBanner.IsVisible = _vm.HasIncompleteWarning;
            _warnText.IsVisible = _vm.HasIncompleteWarning;
            _warnText.Text = _vm.HasIncompleteWarning ? loc["stat.incomplete_warn"] : string.Empty;

            _openResetBtn.IsEnabled = _vm.CanResetPeriod;
            _openResetBtn.Opacity = _openResetBtn.IsEnabled ? 1.0 : 0.45;
            _confirmResetBtn.IsEnabled = _vm.IsResetPreviewOpen && !_vm.IsCommittingReset;
            _cancelResetBtn.IsEnabled = !_vm.IsCommittingReset;
            Kit.SyncBox(_confirmBox, _vm.ConfirmationInput);

            var ns = _scope.RebuildScope();
            _metricsPanel.Children.Clear();
            foreach (var m in _vm.Metrics)
            {
                string k = m.Key;
                var lifeTb = Dyn(ns, Kit.Text($"Stats_Life_{k}", _font, 14, Pal.BodyInkBrush).WithText(m.LifetimeText));
                var perTb = Dyn(ns, Kit.Text($"Stats_Period_{k}", _font, 14, Pal.SkyPrimaryBtnTealBrush, true).WithText(m.PeriodText));
                var sessTb = Dyn(ns, Kit.Text($"Stats_Sess_{k}", _font, 14, Pal.ReceiptInkBrush).WithText(m.SessionText));
                var qualTb = Dyn(ns, Kit.Text($"Stats_Qual_{k}", _font, 12, Pal.ClockInkBrush).WithText(m.Quality));
                var qualPill = new Border
                {
                    Background = m.Quality == "CURRENT_DEMO" ? QualOkBg : m.Quality is "STALE" or "PARTIAL" ? QualWarnBg : QualMuteBg,
                    CornerRadius = new(3), Padding = new(8, 3), HorizontalAlignment = HA.Left, Child = qualTb,
                };
                var db = Dyn(ns, Kit.OutlineBtn($"Stats_DetailBtn_{k}", isEn ? "Source" : "Nguồn", () => _vm.SelectMetric(k), new Thickness(12, 4), 13));
                var row = Dyn(ns, new Border
                {
                    Name = $"Stats_Row_{k}", BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1), Padding = new(14, 9),
                    Child = Kit.RowGrid("*,122,122,106,136,96", 10, default,
                        Kit.Text(null, _font, 14, Pal.BodyInkBrush, true).WithText(loc[m.LabelKey]),
                        lifeTb, perTb, sessTb, qualPill, db),
                });
                row.PointerPressed += (_, _) => _vm.SelectMetric(k);
                _metricsPanel.Children.Add(row);
            }

            _resetCard.Title = loc["stat.reset_period"];
            _resetModal.IsVisible = _vm.IsResetPreviewOpen;
            _previewBody.Text = _vm.PreviewSummaryText;
            var dt = _vm.SelectedMetric;
            _detailCard.Title = dt is null ? string.Empty : loc[dt.LabelKey];
            _detailModal.IsVisible = _vm.IsDetailOpen && dt is not null;
            _detailBody.Text = dt is null ? string.Empty : $"{loc[dt.LabelKey]} ({dt.Key}) | {dt.RawDetail} | Quality:{dt.Quality} | {_vm.BindingSummary}";
            _status.Text = _vm.LastErrorCode ?? string.Empty;
        }
        finally { _syncing = false; }
    }

    private Border PlaceModal(string name, IndustrialModalCard card)
    {
        var b = Reg(new Border { Name = name, Width = ServiceSlimChromeView.BodyWidth, Height = ServiceSlimChromeView.BodyHeight, IsVisible = false, Child = card });
        Canvas.SetLeft(b, Pal.ServiceSlimRailWidth); Canvas.SetTop(b, ServiceSlimChromeView.BarHeight);
        _chrome.OverlayHost.Children.Add(b);
        return b;
    }

    private Button Out(string name, string text, Action tap, Thickness pad, double fs) => Reg(Kit.OutlineBtn(name, text, tap, pad, fs));
    private static T Dyn<T>(INameScope ns, T c) where T : Control => DynamicScopeBinder.RegisterDynamic(ns, c);
    private T Reg<T>(T control) where T : Control => _scope.RegisterStatic(control);
}
