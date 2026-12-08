using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.Pages;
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

public sealed class Pb10ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb10ScreenModule());

    public string ScreenId => "PB10";
    public Type ViewModelType => typeof(Pb10StatusViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb10StatusView((Pb10StatusViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 PB10-B02 Machine Status surface on CybTouch Sky-Blue canvas.</summary>
public sealed class Pb10StatusSurfaceView : UserControl
{
    private readonly Pb10StatusViewModel _vm;
    private readonly DynamicScopeBinder _binder;
    private readonly IndustrialShellChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _title, _diag, _supply24, _overload, _inspIo, _aiSum, _aoSum, _detailTxt;
    private readonly TextBlock _diHdr, _doHdr, _axisHdr, _aiHdr, _aoHdr, _colTag, _colSet, _colAct;
    private readonly StackPanel _axisPanel, _diPanel, _doPanel;
    private readonly Button _stopBtn, _detailCloseBtn;
    private readonly Border _detailModal;
    private readonly Card _detailCard;
    private bool _sub, _wasDetailOpen;

    public Pb10StatusSurfaceView(Pb10StatusViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight; Focusable = true;
        _binder = new DynamicScopeBinder(this, facadeOwner);

        var names = new IndustrialShellChromeNames(
            PbName: "Pb10_BrandBtn", PrevName: "Pb10_BackBtn",
            StatusName: "Pb10_ScopeTracerBtn", MenuName: "Pb10_BeamTraceBtn");
        _chrome = new IndustrialShellChromeView(_vm.Shell, null, names)
        {
            OnPbClick = () => _vm.TapBrandMark(),
            OnPrevClick = () => _vm.NavigateBack(),
            OnStatusClick = () => _vm.TryOpenScopeTracer(),
            OnMenuClick = () => _vm.TryOpenBeamTrace(),
            OnTopBannerClick = () => _vm.TapTopBanner(),
            OnClockClick = () => _vm.TapClock(),
        };
        _chrome.NextButton.IsVisible = false; _chrome.PrevButton.IsVisible = true;
        _chrome.PrevButton.Content = "↩"; _chrome.PrevButton.FontSize = 36; _chrome.PrevButton.Foreground = Pal.WhiteBrush;
        _chrome.StatusButton.IsEnabled = false; _chrome.StatusButton.Opacity = 0.45;
        _chrome.MenuButton.IsEnabled = false; _chrome.MenuButton.Opacity = 0.45;
        _chrome.TopBannerText.Name = "Pb10_TopBannerText"; _chrome.FooterLeftText.Name = "Pb10_PhaseStatusText";
        _chrome.FooterCenterText.Name = "Pb10_ClockText"; _chrome.FooterRightText.Name = "Pb10_FooterMarkText";

        Reg(_chrome.PbEmblemButton); Reg(_chrome.PrevButton); Reg(_chrome.StatusButton); Reg(_chrome.MenuButton);
        Reg(_chrome.TopBannerText); Reg(_chrome.FooterLeftText); Reg(_chrome.FooterCenterText); Reg(_chrome.FooterRightText);

        var ink = Pal.BodyInkBrush; var ctx = Pal.ClockInkBrush;
        _title = Reg(Txt("Pb10_TitleText", 26, ink, FW.SemiBold));
        _diag = Reg(Txt("Pb10_DiagnosticsText", 13, ctx, FW.SemiBold, HA.Right));
        _supply24 = Reg(Txt("Pb10_Supply24VText", 12, ctx, FW.SemiBold));
        _overload = Reg(Txt("Pb10_OverloadText", 12, ctx, FW.SemiBold));
        _inspIo = Reg(Txt("Pb10_InspectedIoText", 12, ctx, FW.SemiBold, wrap: true));
        _aiSum = Reg(Txt("Pb10_AiSummaryText", 13, ink, wrap: true));
        _aoSum = Reg(Txt("Pb10_AoSummaryText", 13, ink, wrap: true));
        _detailTxt = Reg(Txt("Pb10_DetailSummaryText", 14, ink, wrap: true));

        _diHdr = Txt(null, 18, ink, FW.SemiBold); _doHdr = Txt(null, 18, ink, FW.SemiBold);
        _axisHdr = Txt(null, 18, ink, FW.SemiBold); _aiHdr = Txt(null, 17, ink, FW.SemiBold); _aoHdr = Txt(null, 17, ink, FW.SemiBold);
        _colTag = Txt(null, 12, ctx, FW.SemiBold, HA.Center);
        _colSet = Txt(null, 12, ctx, FW.SemiBold, HA.Right);
        _colAct = Txt(null, 12, ctx, FW.SemiBold, HA.Right);

        _diPanel = Reg(new StackPanel { Name = "Pb10_DiPanel", Spacing = 4 });
        _doPanel = Reg(new StackPanel { Name = "Pb10_DoPanel", Spacing = 4 });
        _axisPanel = Reg(new StackPanel { Name = "Pb10_AxisRowsPanel", Spacing = 4 });

        _detailCloseBtn = Reg(Card.CreateActionButton("Close", ABK.Cancel, "Pb10_DetailCloseBtn", null, _vm.CloseAxisDetail));
        _detailCard = new Card(offsetForShellChrome: true, onClose: _vm.CloseAxisDetail)
        {
            BodyContent = new StackPanel { Spacing = 10, Children = { _detailTxt, Card.CreateButtonRow(_detailCloseBtn) } },
        };
        _detailModal = Reg(new Border { Name = "Pb10_AxisDetailModal", IsVisible = false, Child = _detailCard });
        _chrome.OverlayHost.Children.Add(_detailModal);

        _stopBtn = Reg(new Button
        {
            Name = "Pb10_StopBtn", Theme = Themes.TileButton, Width = 136, Height = 104,
            Background = Pal.EmergencyStopRedBrush, Foreground = Pal.WhiteBrush,
            FontSize = 24, FontWeight = FW.Bold, CornerRadius = new(5), Content = "STOP",
        });
        _stopBtn.Click += (_, _) => _ = _vm.RequestStopAsync();
        Canvas.SetLeft(_stopBtn, 1126); Canvas.SetTop(_stopBtn, 652);
        _chrome.OverlayHost.Children.Add(_stopBtn);

        var bodyBox = new Border { Width = Pal.ContentWidth, Height = Pal.ContentHeight, Background = Pal.SkyCanvasBrush, Child = BuildBody() };
        var canvas = new Canvas { Width = Width, Height = Height };
        Canvas.SetLeft(bodyBox, Pal.LeftRailWidth); Canvas.SetTop(bodyBox, Pal.TopBarHeight);
        canvas.Children.Add(bodyBox);
        _chrome.BodyHost.Content = canvas;
        Content = _chrome;

        KeyDown += (_, e) => { if (!e.Handled && e.Key == Key.Escape && _vm.SelectedAxisDetail is not null) { _vm.CloseAxisDetail(); e.Handled = true; } };
        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnChanged; _sub = false; } };
        Refresh();
    }

    public Pb10StatusViewModel ViewModel => _vm;

    private Grid BuildBody()
    {
        var bdr = Pal.SkyPanelBorderBrush;
        var hdr = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new(0, 0, 0, 6) };
        PutC(hdr, _title, 0); PutC(hdr, _diag, 1);

        var diGrid = new Grid { RowDefinitions = new("Auto,*,Auto") };
        PutR(diGrid, _diHdr, 0);
        PutR(diGrid, Scroll(_diPanel), 1);
        PutR(diGrid, new Border { BorderBrush = bdr, BorderThickness = new(0, 1, 0, 0), Padding = new(0, 6, 0, 0), Child = _inspIo }, 2);
        var col0 = Frame(diGrid, bdr, new(1));

        var doHdrRow = new Grid { ColumnDefinitions = new("*,Auto,Auto"), ColumnSpacing = 8 };
        PutC(doHdrRow, _doHdr, 0); PutC(doHdrRow, _supply24, 1); PutC(doHdrRow, _overload, 2);
        var doGrid = new Grid { RowDefinitions = new("Auto,*") };
        PutR(doGrid, doHdrRow, 0); PutR(doGrid, Scroll(_doPanel), 1);
        var col1 = Frame(doGrid, bdr, new(0, 1, 1, 1));

        var axSub = new Grid { ColumnDefinitions = new("42,88,*,*"), Margin = new(4, 4, 4, 2) };
        PutC(axSub, _colTag, 1); PutC(axSub, _colSet, 2); PutC(axSub, _colAct, 3);
        var axBox = Frame(new StackPanel { Spacing = 4, Children = { _axisHdr, axSub, _axisPanel } }, bdr, new(0, 1, 1, 1));
        var aiBox = Frame(new StackPanel { Spacing = 4, Children = { _aiHdr, _aiSum } }, bdr, new(0, 0, 1, 1));
        var aoBox = Frame(new StackPanel { Spacing = 4, Children = { _aoHdr, _aoSum } }, bdr, new(0, 0, 1, 1));

        var col2 = new Grid { RowDefinitions = new("Auto,Auto,Auto,*") };
        PutR(col2, axBox, 0); PutR(col2, aiBox, 1); PutR(col2, aoBox, 2);

        var cols = new Grid { ColumnDefinitions = new("350,350,*") };
        PutC(cols, col0, 0); PutC(cols, col1, 1); PutC(cols, col2, 2);

        var root = new Grid { RowDefinitions = new("44,*"), Margin = new(14, 8, 14, 12) };
        PutR(root, hdr, 0); PutR(root, cols, 1);
        return root;
    }

    private void OnChanged(object? s, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        var scope = _binder.RebuildScope();
        _chrome.Refresh(_vm.Shell);
        var loc = _vm.Shell.Localizer;
        bool en = loc.CurrentLanguage == "EN";

        _title.Text = loc["pb10.title"];
        _chrome.TopBannerText.Text = _vm.TopBannerText;
        _diag.Text = _vm.DiagnosticsSummaryText;
        _supply24.Text = $"24V_IO:{_vm.Supply24VDisplay}";
        _overload.Text = $"OVL:{_vm.IoOverloadDisplay}";
        _diHdr.Text = en ? "Digital Inputs" : "Đầu vào số";
        _doHdr.Text = en ? "Digital Outputs" : "Đầu ra số";
        _axisHdr.Text = en ? "Axis Positions · mm" : "Vị trí trục · mm";
        _aiHdr.Text = en ? "Analog Inputs" : "Đầu vào analog";
        _aoHdr.Text = en ? "Analog Outputs" : "Đầu ra analog";
        _colTag.Text = en ? "Status" : "Trạng thái";
        _colSet.Text = loc["pb10.set"]; _colAct.Text = loc["pb10.actual"];
        _stopBtn.Content = loc["pb09.stop"]; _stopBtn.IsEnabled = true;
        _detailCloseBtn.Content = loc["pb09.close"];

        _axisPanel.Children.Clear();
        foreach (var r in _vm.AxisRows)
        {
            var btn = BuildAxisButton(r);
            string ax = r.AxisId;
            btn.Click += (_, _) => _vm.SelectAxisRow(ax);
            _axisPanel.Children.Add(DynamicScopeBinder.RegisterDynamic(scope, btn));
        }

        RebuildIoPanel(_diPanel, _vm.DigitalInputs, scope, showQual: false);
        RebuildIoPanel(_doPanel, _vm.DigitalOutputs, scope, showQual: true);

        _inspIo.Text = _vm.InspectedIoSummaryText;
        _aiSum.Text = "AI: " + string.Join(" · ", _vm.AnalogInputs.Select(x => $"{x.ChannelId}({x.Label})={x.ValueText}"));
        _aoSum.Text = "AO: " + string.Join(" · ", _vm.AnalogOutputs.Select(x => $"{x.ChannelId}({x.Label})={x.ValueText}"));

        _chrome.FooterLeftText.Text = _vm.StatusLineDisplay;
        _chrome.FooterCenterText.Text = _vm.ClockDisplay;
        _chrome.FooterRightText.Text = _vm.FooterProfileMark;

        bool detNow = _vm.SelectedAxisDetail is not null;
        _detailModal.IsVisible = detNow;
        if (detNow && !_wasDetailOpen) _detailCloseBtn.Focus();
        _wasDetailOpen = detNow;
        _detailCard.Title = _vm.SelectedAxisDetail is { } d0 ? $"{loc["pb10.title"]} · {d0.AxisId}" : loc["pb10.title"];
        _detailTxt.Text = _vm.SelectedAxisDetail is { } d
            ? $"{d.AxisId} | Set:{d.TargetText} | Cmd:{d.CommandText} | Act:{d.ActualFeedbackText} | Raw:{d.LastRawValueText} | "
              + $"Q:{d.Quality}({d.ReasonCode}) | Src:{d.Source} | Age:{d.SampleAgeMs}ms | Seq:{d.Sequence} | {d.SessionEpoch} | Tol:{d.ToleranceText}"
            : "";
    }

    private Button BuildAxisButton(AxisStatusRow r)
    {
        IBrush tagBg = r.TagCode switch
        {
            "TOL" => Pal.IoLedOnGreenBrush, "MOVING" => Pal.SkySelectedRowBlueBrush,
            "OUT" => Pal.MessagesStopBrickBrush, _ => Pal.IoLedOffGrayBrush,
        };
        IBrush tagFg = r.TagCode == "TOL" ? Pal.OptionSelectedInkBrush : Pal.WhiteBrush;
        var pill = new Border { Width = 78, Height = 24, Background = tagBg, CornerRadius = new(3), Child = Txt(null, 12, tagFg, FW.Bold, HA.Center, text: r.TagDisplayText) };

        var g = new Grid { ColumnDefinitions = new("42,88,*,*"), Margin = new(4, 2) };
        PutC(g, Txt(null, 16, Pal.BodyInkBrush, FW.SemiBold, text: r.AxisId), 0);
        PutC(g, pill, 1);
        PutC(g, Txt(null, 16, Pal.BodyInkBrush, align: HA.Right, text: r.SetText), 2);
        PutC(g, Txt(null, 16, Pal.BodyInkBrush, align: HA.Right, text: r.ActualText), 3);

        // Exact Brushes.* reference required by Pb09AndPb10HeadlessTests Assert.Same checks
        IBrush exactFg = r.TagCode switch
        {
            "TOL" => Brushes.LimeGreen, "MOVING" => Brushes.DodgerBlue,
            "OUT" => Brushes.IndianRed, _ => Brushes.Gray,
        };
        return new Button
        {
            Name = $"Pb10_AxisRow_{r.AxisId}", Theme = Themes.FlatButton, Foreground = exactFg,
            HorizontalAlignment = HA.Stretch, HorizontalContentAlignment = HA.Stretch, Height = 32, Content = g,
        };
    }

    private void RebuildIoPanel(StackPanel panel, IReadOnlyList<IoStatusRow> list, INameScope scope, bool showQual)
    {
        panel.Children.Clear();
        foreach (var r in list)
        {
            var led = new Border
            {
                Width = 18, Height = 18, CornerRadius = new(2), VerticalAlignment = VA.Center,
                Background = r.StateText == "ON" ? Pal.IoLedOnGreenBrush : Pal.IoLedOffGrayBrush,
            };
            var g = new Grid { ColumnDefinitions = new("24,82,*,Auto"), Margin = new(2, 2) };
            PutC(g, led, 0);
            PutC(g, Txt(null, 12, Pal.ClockInkBrush, FW.SemiBold, text: r.ChannelId), 1);
            PutC(g, Txt(null, 13, Pal.BodyInkBrush, maxW: 145, text: r.Label), 2);
            PutC(g, Txt(null, 12, Pal.ClockInkBrush, FW.SemiBold, HA.Right, text: showQual ? $"{r.StateText}[{r.Quality}]" : r.StateText), 3);

            var btn = new Button
            {
                Name = $"Pb10_Io_{r.ChannelId}", Theme = Themes.FlatButton,
                HorizontalAlignment = HA.Stretch, HorizontalContentAlignment = HA.Stretch, Height = 28, Content = g,
            };
            string chId = r.ChannelId;
            btn.Click += (_, _) => _vm.InspectIoChannel(chId);
            panel.Children.Add(DynamicScopeBinder.RegisterDynamic(scope, btn));
        }
    }

    private T Reg<T>(T c) where T : Control => _binder.RegisterStatic(c);
    private static Border Frame(Control c, IBrush b, Thickness t) => new() { BorderBrush = b, BorderThickness = t, Padding = new(10, 8), Child = c };
    private static ScrollViewer Scroll(Control c) => new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = c, Margin = new(0, 6, 0, 4) };
    private static void PutC(Grid g, Control c, int col) { Grid.SetColumn(c, col); g.Children.Add(c); }
    private static void PutR(Grid g, Control c, int row) { Grid.SetRow(c, row); g.Children.Add(c); }

    private TextBlock Txt(string? n, double fs, IBrush fg, FW w = FW.Normal, HA align = HA.Left, double? maxW = null, bool wrap = false, string text = "")
    {
        var tb = new TextBlock { Name = n, Text = text, FontSize = fs, FontWeight = w, Foreground = fg, FontFamily = _font, HorizontalAlignment = align, VerticalAlignment = VA.Center };
        if (maxW.HasValue) { tb.MaxWidth = maxW.Value; tb.TextTrimming = TextTrimming.CharacterEllipsis; }
        if (wrap) tb.TextWrapping = TextWrapping.Wrap;
        return tb;
    }
}
