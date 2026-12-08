using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using HA = Avalonia.Layout.HorizontalAlignment;
using VA = Avalonia.Layout.VerticalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Service;

/// <summary>
/// Vertical Strangler screen module for approved INFORMATION-B01 baseline.
/// </summary>
public sealed class InformationScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new InformationScreenModule());

    public string ScreenId => "INFORMATION";
    public Type ViewModelType => typeof(InformationViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new InformationView((InformationViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 Service Ice-Slate read-only system information screen (INFORMATION-B01).
/// </summary>
public sealed class InformationSurfaceView : UserControl
{
    private static readonly IBrush QualOkBg = new ImmutableSolidColorBrush(Color.FromRgb(0xD8, 0xEC, 0xD2));
    private static readonly IBrush QualWarnBg = new ImmutableSolidColorBrush(Color.FromRgb(0xF6, 0xE6, 0xB8));
    private static readonly IBrush QualMuteBg = new ImmutableSolidColorBrush(Color.FromRgb(0xDF, 0xE6, 0xE8));

    private readonly InformationViewModel _vm;
    private readonly DynamicScopeBinder _scopeBinder;
    private readonly ServiceSlimChromeView _chrome;
    private readonly TextBlock _title, _prov, _status, _warnText, _aliasVal, _detailBody, _footNote;
    private readonly TextBlock _hdrField, _hdrVal, _hdrQual, _hdrSrc;
    private readonly StackPanel _fieldsPanel;
    private readonly Button _refreshBtn, _menuBtn, _detailCloseBtn, _aliasDetailBtn;
    private readonly Border _aliasRow, _detailModal;
    private readonly IndustrialModalCard _detailCard;
    private bool _subscribed;

    public InformationSurfaceView(InformationViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _scopeBinder = new DynamicScopeBinder(this, facadeOwner);

        _chrome = new ServiceSlimChromeView(_scopeBinder.CurrentScope, backButtonName: "Info_BackBtn")
        { OnBackClick = () => _vm.NavigateBack() };
        _chrome.BreadcrumbText.Text = "Menu → … → Service → Information";
        _scopeBinder.RegisterStatic(_chrome.BackButton);

        var font = new FontFamily(Pal.DefaultFontFamily);
        _title = Reg(ServiceUiKit.Text("Info_PageTitleText", font, 28, Pal.BodyInkBrush, bold: true));
        _prov = Reg(ServiceUiKit.Text("Info_ProvenanceText", font, 13, Pal.ContextInkBrush));
        _status = Reg(ServiceUiKit.Text("Info_StatusText", font, 13, Pal.ErrorInkBrush, bold: true));
        var provBadge = new Border
        {
            Background = Pal.ServiceCardBrush, BorderBrush = Pal.TableDividerBorderBrush,
            BorderThickness = new(1), CornerRadius = new(3), Padding = new(12, 6), Child = _prov,
        };
        var header = ServiceUiKit.RowGrid("*,Auto,Auto", 12, new(0, 0, 0, 10), _title, _status, provBadge);

        _warnText = ServiceUiKit.Text(null, font, 14, Pal.BodyInkBrush);
        var warnBanner = ServiceUiKit.WarnBanner(_warnText, new(0, 0, 0, 10));

        _hdrField = ServiceUiKit.Text(null, font, 13, Pal.BodyInkBrush, bold: true);
        _hdrVal = ServiceUiKit.Text(null, font, 13, Pal.BodyInkBrush, bold: true);
        _hdrQual = ServiceUiKit.Text(null, font, 13, Pal.BodyInkBrush, bold: true);
        _hdrSrc = ServiceUiKit.Text(null, font, 13, Pal.BodyInkBrush, bold: true, hAlign: HA.Center);
        var tblHeader = new Border
        {
            Background = Pal.ServiceTableHeaderBrush, BorderBrush = Pal.TableDividerBorderBrush,
            BorderThickness = new(1, 1, 1, 0), Padding = new(14, 9),
            Child = ServiceUiKit.RowGrid("260,*,270,96", 12, default, _hdrField, _hdrVal, _hdrQual, _hdrSrc),
        };

        _fieldsPanel = Reg(new StackPanel { Name = "Information_FieldsPanel", Spacing = 0 });
        var tableFrame = new Border
        {
            Background = Pal.ServiceCardBrush, BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(1),
            Child = new ScrollViewer { Content = _fieldsPanel },
        };

        _aliasVal = Reg(ServiceUiKit.Text("Info_DataAliasValueText", font, 14, Pal.ClockInkBrush, bold: true));
        _aliasDetailBtn = Reg(ServiceUiKit.OutlineBtn("Info_DataAliasDetailBtn", "Nguồn", () => _vm.SelectField("dataAlias")));
        _aliasRow = Reg(new Border
        {
            Name = "Info_DataAliasRow", Background = Pal.ServiceWarnBannerBgBrush,
            BorderBrush = Pal.ServiceWarnBannerBorderBrush, BorderThickness = new(4, 1, 1, 1),
            Padding = new(12, 7), Margin = new(0, 8, 0, 0),
            Child = ServiceUiKit.RowGrid("*,Auto", 12, default, _aliasVal, _aliasDetailBtn),
        });

        _footNote = ServiceUiKit.Text(null, font, 13, Pal.ContextInkBrush);
        _refreshBtn = Reg(ServiceUiKit.OutlineBtn("Info_RefreshBtn", "Refresh", () => _ = _vm.RefreshAsync()));
        _menuBtn = Reg(ServiceUiKit.OutlineBtn("Info_MenuBtn", "Back", () => _vm.NavigateBack()));
        var footer = new Border
        {
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 1, 0, 0),
            Padding = new(0, 10, 0, 0), Margin = new(0, 10, 0, 0),
            Child = ServiceUiKit.RowGrid("*,Auto,Auto", 10, default, _footNote, _refreshBtn, _menuBtn),
        };

        var bodyGrid = new Grid { RowDefinitions = new("Auto,Auto,Auto,*,Auto,Auto") };
        Control[] rows = [header, warnBanner, tblHeader, tableFrame, _aliasRow, footer];
        for (int i = 0; i < rows.Length; i++) { Grid.SetRow(rows[i], i); bodyGrid.Children.Add(rows[i]); }
        _chrome.BodyHost.Content = new Border { Background = Pal.ServiceCanvasBrush, Padding = new(24, 14, 24, 12), Child = bodyGrid };

        _detailBody = Reg(new TextBlock { Name = "Info_DetailBodyText", FontFamily = font, FontSize = 15, Foreground = Pal.BodyInkBrush, TextWrapping = TextWrapping.Wrap });
        _detailCloseBtn = Reg(IndustrialModalCard.CreateActionButton("Close", ActionButtonKind.Cancel, "Info_DetailCloseBtn", null, _vm.CloseDetail));
        _detailCard = ServiceUiKit.CreateFittedModal("Detail", false, _vm.CloseDetail, ServiceSlimChromeView.BodyWidth, ServiceSlimChromeView.BodyHeight,
            ServiceUiKit.VStack(12, _detailBody, IndustrialModalCard.CreateButtonRow(_detailCloseBtn)));
        _detailModal = Reg(new Border { Name = "Info_DetailModal", Width = ServiceSlimChromeView.BodyWidth, Height = ServiceSlimChromeView.BodyHeight, IsVisible = false, Child = _detailCard });
        Canvas.SetLeft(_detailModal, Pal.ServiceSlimRailWidth); Canvas.SetTop(_detailModal, ServiceSlimChromeView.BarHeight);
        _chrome.OverlayHost.Children.Add(_detailModal);
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; } };
        Refresh();
    }

    public InformationViewModel ViewModel => _vm;
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        var loc = _vm.Shell.Localizer; bool isEn = loc.CurrentLanguage == "EN";
        _chrome.RefreshStatusFooter(_vm.Shell);
        _chrome.BreadcrumbText.Text = isEn ? "Menu → … → Service → Information" : "Trình đơn → … → Dịch vụ → Thông tin";
        _title.Text = loc["info.title"];
        _prov.Text = $"DEMO · gen:{_vm.ReadGeneration} · auth:{_vm.AuthEpoch}";
        _warnText.Text = isEn
            ? "Demo sample data. Does not certify real machine configuration or state."
            : "Dữ liệu mẫu. Không xác nhận cấu hình hoặc trạng thái máy thật.";
        _hdrField.Text = isEn ? "Component / Field" : "Thành phần / Trường";
        _hdrVal.Text = isEn ? "Value" : "Giá trị";
        _hdrQual.Text = isEn ? "Source / Quality" : "Nguồn / Chất lượng";
        _hdrSrc.Text = isEn ? "Source" : "Nguồn";
        _footNote.Text = isEn
            ? "Read-only information · does not change config or authorize machine run."
            : "Thông tin chỉ đọc · không thay cấu hình, không cấp quyền chạy máy.";
        _refreshBtn.Content = loc["info.refresh"];
        _menuBtn.Content = isEn ? "Back" : "Trở về";
        _detailCloseBtn.Content = loc["pb09.close"];
        _aliasDetailBtn.Content = isEn ? "Source" : "Nguồn";

        var dynScope = _scopeBinder.RebuildScope();
        var font = new FontFamily(Pal.DefaultFontFamily);
        _fieldsPanel.Children.Clear();
        foreach (var f in _vm.VisibleFields.Where(x => x.Key != "dataAlias"))
        {
            string k = f.Key;
            string bName = k == "application" ? "Info_AppDetailBtn" : k == "controllerMode" ? "Info_CtrlDetailBtn" : $"Info_DetailBtn_{k}";
            var valTb = DynamicScopeBinder.RegisterDynamic(dynScope, ServiceUiKit.Text($"Info_Val_{k}", font, 14, Pal.BodyInkBrush));
            valTb.Text = f.Value;
            var qualTb = DynamicScopeBinder.RegisterDynamic(dynScope, ServiceUiKit.Text($"Info_Qual_{k}", font, 12, Pal.ClockInkBrush));
            qualTb.Text = $"{f.Quality} ({f.Reason})";
            var qualPill = new Border
            {
                Background = f.Quality == "CURRENT" ? QualOkBg : f.Quality == "STALE" ? QualWarnBg : QualMuteBg,
                CornerRadius = new(3), Padding = new(8, 3), HorizontalAlignment = HA.Left, Child = qualTb,
            };
            var db = DynamicScopeBinder.RegisterDynamic(dynScope,
                ServiceUiKit.OutlineBtn(bName, isEn ? "Source" : "Nguồn", () => _vm.SelectField(k), pad: new(12, 4)));
            var lbl = ServiceUiKit.Text(null, font, 14, Pal.BodyInkBrush, bold: true);
            lbl.Text = loc[f.LabelKey];
            _fieldsPanel.Children.Add(new Border
            {
                BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1), Padding = new(14, 7),
                Child = ServiceUiKit.RowGrid("260,*,270,96", 12, default, lbl, valTb, qualPill, db),
            });
        }

        var al = _vm.GetField("dataAlias");
        _aliasRow.IsVisible = al is not null;
        _aliasVal.Text = al is null ? string.Empty : $"{loc[al.LabelKey]}: {al.Value} [{al.Quality}]";

        var dt = _vm.SelectedDetail;
        _detailCard.Title = dt is null ? string.Empty : $"{loc[dt.LabelKey]} ({dt.Owner})";
        _detailModal.IsVisible = _vm.IsDetailOpen && dt is not null;
        _detailBody.Text = dt is null ? string.Empty
            : $"{dt.Key}={dt.Value} | {dt.Owner} | {dt.Origin} | {dt.Quality} ({dt.Reason}) | at:{dt.ObservedMonoMs?.ToString() ?? "—"} age:{dt.AgeMs?.ToString() ?? "—"}ms | {dt.Binding}";
        _status.Text = _vm.LastErrorCode ?? string.Empty;
    }

    private T Reg<T>(T control) where T : Control => _scopeBinder.RegisterStatic(control);
}

internal static class ServiceUiKit
{
    internal static readonly IBrush GreenDryRunBrush = new ImmutableSolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
    internal static readonly IBrush SoftBtnBg = new ImmutableSolidColorBrush(Color.FromRgb(0xEA, 0xF0, 0xEE));
    internal static readonly IBrush BorderMuted = new ImmutableSolidColorBrush(Color.FromRgb(0xB4, 0xC6, 0xC4));

    internal static string SafeId(string s) => string.Concat(s.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_'));
    internal static void SyncBox(TextBox box, string val) { if (box.Text != val) box.Text = val; }

    internal static TextBox Box(string name, double width, Func<bool> isSyncing, Action<string> onEdit, string? wm = null)
    {
        var tb = new TextBox
        {
            Name = name, Width = width, MinHeight = 32, Background = Pal.WhiteBrush, Foreground = Pal.InputInkBrush,
            BorderBrush = BorderMuted, BorderThickness = new(1), CornerRadius = new(3), Padding = new(8, 5), FontSize = 13, Watermark = wm,
        };
        tb.PropertyChanged += (_, e) => { if (!isSyncing() && e.Property == TextBox.TextProperty) onEdit(tb.Text ?? string.Empty); };
        return tb;
    }

    internal static Button OutlineBtn(string name, string text, Action tap, Thickness? pad = null, double fs = 14)
    {
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.FlatButton, Background = SoftBtnBg, Foreground = Pal.BodyInkBrush,
            BorderBrush = BorderMuted, BorderThickness = new(1), CornerRadius = new(3),
            Padding = pad ?? new(14, 7), FontSize = fs, Content = text,
        };
        b.Click += (_, _) => tap();
        return b;
    }

    internal static Button SolidBtn(string name, string text, IBrush bg, IBrush fg, Action tap, Thickness? pad = null, double fs = 14)
    {
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton, Background = bg, Foreground = fg,
            CornerRadius = new(3), Padding = pad ?? new(16, 8), FontSize = fs, FontWeight = FontWeight.SemiBold, Content = text,
        };
        b.Click += (_, _) => tap();
        return b;
    }

    internal static TextBlock Text(string? name, FontFamily font, double size, IBrush fg, bool bold = false, HA hAlign = HA.Left) => new()
    {
        Name = name, FontFamily = font, FontSize = size, Foreground = fg,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        HorizontalAlignment = hAlign, VerticalAlignment = VA.Center, TextTrimming = TextTrimming.CharacterEllipsis,
    };

    internal static Border WarnBanner(TextBlock content, Thickness margin) => new()
    {
        Background = Pal.ServiceWarnBannerBgBrush, BorderBrush = Pal.ServiceWarnBannerBorderBrush,
        BorderThickness = new(4, 1, 1, 1), Padding = new(12, 8), Margin = margin, Child = content,
    };

    internal static IndustrialModalCard CreateFittedModal(
        string title, bool wide, Action onClose, double width, double height, Control body)
    {
        var card = new IndustrialModalCard(title, wide: wide, offsetForShellChrome: false, onClose: onClose)
        { Width = width, Height = height, BodyContent = body };
        card.Veil.Width = width; card.Veil.Height = height;
        return card;
    }

    internal static Border Card(Control child, Thickness pad, IBrush? bg = null) => new()
    { Background = bg ?? Pal.ExplorerPaneBgBrush, BorderBrush = BorderMuted, BorderThickness = new(1), Padding = pad, Child = child };

    internal static Grid FrameGrid(Control top, Control mid, Control bot)
    {
        var g = new Grid { RowDefinitions = new("Auto,*,Auto") };
        Grid.SetRow(top, 0); Grid.SetRow(mid, 1); Grid.SetRow(bot, 2);
        g.Children.Add(top); g.Children.Add(mid); g.Children.Add(bot);
        return g;
    }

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
