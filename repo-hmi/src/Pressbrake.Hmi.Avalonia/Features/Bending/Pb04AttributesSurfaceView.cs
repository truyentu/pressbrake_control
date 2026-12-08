using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using FW = Avalonia.Media.FontWeight;
using HA = Avalonia.Layout.HorizontalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Themes = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialControlThemes;
using Tnp = Pressbrake.Hmi.Avalonia.Keypad.TickNumberParser;
using VA = Avalonia.Layout.VerticalAlignment;

namespace Pressbrake.Hmi.Avalonia.Features.Bending;

public sealed class Pb04ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb04ScreenModule());

    public string ScreenId => "PB04";
    public Type ViewModelType => typeof(Pb04AttributesViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb04AttributesView((Pb04AttributesViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 PB04-B02 Bending Attributes 4x4 cell grid surface.</summary>
public sealed class Pb04AttributesSurfaceView : UserControl
{
    private static readonly IBrush CellBorder = new ImmutableSolidColorBrush(Color.FromRgb(0xC6, 0xD2, 0xD4));
    private static readonly IBrush StartBrush = new ImmutableSolidColorBrush(Color.FromRgb(0x8E, 0xD0, 0x70));

    private readonly Pb04AttributesViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _part, _step, _tool, _title, _status, _force, _crown, _counter;
    private readonly TextBlock _ctxAngle, _ctxId, _bgSum, _calcSum, _note, _stepBarTxt;
    private readonly Button _matBtn, _thickBtn, _sigmaBtn, _lenTog, _lenBtn, _offBtn;
    private readonly Button _retTog, _retBtn, _speedBtn, _slowBtn, _openTog, _openBtn;
    private readonly Button _dwellTog, _dwellBtn, _forceOvw, _autoForce;
    private readonly Button _step99, _stepConfirm, _stepCancel, _stepCollapse, _collapseDiscard;
    private readonly Border _stepBar;
    private bool _sub;

    public Pb04AttributesSurfaceView(Pb04AttributesViewModel vm, INameScope? sharedScope = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm;
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;
        var s = sharedScope ?? new NameScope();
        NameScope.SetNameScope(this, s);

        _chrome = new IndustrialShellChromeView(_vm.Shell, s)
        {
            OnPbClick = () => _vm.ReturnToCaller(),
            OnStatusClick = () => _vm.Shell.NavigateTo("PB10"),
            OnMenuClick = () => _vm.Shell.NavigateTo("NAV-MENU"),
        };
        _chrome.NextButton.IsVisible = false;
        _chrome.PrevButton.IsVisible = false;

        _part = Txt(null, 21, Pal.BodyInkBrush, FW.SemiBold, maxW: 360); _step = Txt(null, 24, Pal.BodyInkBrush, FW.SemiBold);
        _tool = Txt(null, 14, Pal.BodyInkBrush, FW.SemiBold, HA.Right);
        _title = Reg(s, Txt("Pb04_TitleText", 15, Pal.ContextInkBrush, FW.SemiBold, HA.Right));
        _status = Reg(s, Txt("Pb04_StatusText", 13, Pal.ErrorInkBrush, FW.SemiBold, HA.Right, 320));
        _force = Reg(s, Txt("Pb04_ForceText", 15, Pal.ReceiptInkBrush, FW.SemiBold, HA.Right, wrap: true));
        _crown = Reg(s, Txt("Pb04_CrowningText", 17, Pal.ContextInkBrush, FW.SemiBold, HA.Right));
        _counter = Reg(s, Txt("Pb04_CounterText", 16, Pal.BodyInkBrush, FW.SemiBold, HA.Right));
        _ctxAngle = Txt(null, 24, Pal.BodyInkBrush, FW.SemiBold); _ctxId = Txt(null, 13, Pal.ContextInkBrush, align: HA.Right);
        _bgSum = Txt(null, 16, Pal.BodyInkBrush, align: HA.Right); _calcSum = Txt(null, 14, Pal.ContextInkBrush, align: HA.Right, wrap: true);
        _note = Txt(null, 13, Pal.ContextInkBrush); _stepBarTxt = Txt(null, 13, Pal.BodyInkBrush, FW.SemiBold);

        _matBtn = Val(s, "Pb04_CycleMaterialBtn", 21, () => _vm.CycleMaterial());
        _thickBtn = Val(s, "Pb04_EditThicknessBtn", 22, () => _vm.EditThicknessKeypad());
        _sigmaBtn = Val(s, "Pb04_EditSigmaBtn", 21, () => _vm.EditSigmaKeypad());
        _lenTog = Pill(s, "Pb04_ToggleBendLengthBtn", "LEN:ON", () => _vm.SetBendLengthEnabled(!(_vm.ActiveBend?.BendLengthEnabled ?? true)));
        _lenBtn = Val(s, "Pb04_EditBendLengthBtn", 20, () => _vm.EditBendLengthKeypad());
        _offBtn = Val(s, "Pb04_EditOffsetBtn", 15, () => _vm.EditOffsetKeypad());
        _retTog = Pill(s, "Pb04_ToggleRearRetractBtn", "DX:ON", () => _vm.SetRearRetractEnabled(!(_vm.ActiveBend?.RearRetractEnabled ?? true)));
        _retBtn = Val(s, "Pb04_EditRearRetractBtn", 22, () => _vm.EditRearRetractKeypad());
        _speedBtn = Val(s, "Pb04_EditSpeedBtn", 15, () => _vm.EditSpeedKeypad());
        _slowBtn = Val(s, "Pb04_EditChangeSpeedDistBtn", 20, () => _vm.EditChangeSpeedDistKeypad());
        _openTog = Pill(s, "Pb04_ToggleOpeningBtn", "OPN:ON", () => _vm.SetOpeningEnabled(!(_vm.ActiveBend?.OpeningEnabled ?? true)));
        _openBtn = Val(s, "Pb04_EditOpeningBtn", 22, () => _vm.EditOpeningKeypad());
        _dwellTog = Pill(s, "Pb04_ToggleDwellBtn", "DWL:ON", () => _vm.SetDwellEnabled(!(_vm.ActiveBend?.DwellEnabled ?? true)));
        _dwellBtn = Val(s, "Pb04_EditDwellBtn", 22, () => _vm.EditDwellKeypad());
        _forceOvw = Pill(s, "Pb04_ForceOverrideBtn", "F-OVW", () => _vm.EditForceOverrideKeypad());
        _autoForce = Pill(s, "Pb04_ReturnAutoForceBtn", "AUTO", () => _vm.ReturnToAutoForce());
        _step99 = Pill(s, "Pb04_PreviewStep99Btn", "STEP", () => _vm.PreviewStepExpand(25.0, 10.0, 99));
        _stepCollapse = Pill(s, "Pb04_CollapseStepBtn", "COLLAPSE", () => _vm.CollapseStepGroup());
        var resetCnt = Pill(s, "Pb04_ResetCounterBtn", "RST", () => _vm.ResetCounter());

        _stepConfirm = Act(s, "Pb04_ConfirmStepBtn", "Confirm", Pal.ConfirmButtonBackgroundBrush, Pal.ConfirmButtonInkBrush, () => _vm.ConfirmStepExpand());
        _stepCancel = Act(s, "Pb04_CancelStepBtn", "Cancel", Pal.CancelButtonBackgroundBrush, Pal.CancelButtonInkBrush, _vm.CancelStepPreview);
        _collapseDiscard = Act(s, "Pb04_ConfirmCollapseDiscardBtn", "Discard", Pal.MessagesStopBrickBrush, Pal.WhiteBrush, () => _vm.CollapseStepGroup(confirmDiscardModified: true));
        _stepBar = new Border
        {
            Background = Pal.ServiceWarnBannerBgBrush, BorderBrush = Pal.ServiceWarnBannerBorderBrush,
            BorderThickness = new(1), CornerRadius = new(3), Padding = new(10, 6), Margin = new(0, 6, 0, 0), IsVisible = false,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VA.Center,
                Children = { _stepBarTxt, _stepConfirm, _stepCancel, _collapseDiscard },
            },
        };

        var backBtn = Reg(s, new Button
        {
            Name = "Pb04_BackToCallerBtn", Theme = Themes.TileButton,
            Width = 96, Height = 66, Background = Pal.BottomTileTealBrush, Foreground = Pal.WhiteBrush,
            FontSize = 30, Content = "↶",
        });
        backBtn.Click += (_, _) => _vm.ReturnToCaller();

        var box = new Border { Width = Pal.ContentWidth, Height = Pal.ContentHeight, Background = Pal.CanvasGrayBrush, Child = BuildBody(resetCnt, backBtn) };
        var canvas = new Canvas { Width = Pal.ViewportWidth, Height = Pal.ViewportHeight };
        Canvas.SetLeft(box, Pal.LeftRailWidth);
        Canvas.SetTop(box, Pal.TopBarHeight);
        canvas.Children.Add(box);
        _chrome.BodyHost.Content = canvas;
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnChanged; _sub = false; } };
        Refresh();
    }

    public Pb04AttributesViewModel ViewModel => _vm;

    private Grid BuildBody(Button resetCnt, Button backBtn)
    {
        var hdr = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new(0, 0, 0, 6) };
        PutC(hdr, new StackPanel { Spacing = 2, Children = { _part, _step } }, 0);
        PutC(hdr, new StackPanel { Spacing = 2, HorizontalAlignment = HA.Right, Children = { _title, _tool, _status } }, 1);

        var g = new Grid { ColumnDefinitions = new("*,*,*,*"), RowDefinitions = new("*,*,*,*") };
        Cell(g, 0, 0, "Material / Vật liệu", new IndustrialSvgIcon(IndustrialSvgIcons.Material, Pal.BodyInkBrush, 28, 20), _matBtn);
        Cell(g, 0, 1, "Step bending", _step99, _stepCollapse);
        Cell(g, 0, 2, "Thickness / Chiều dày", null, _thickBtn);
        Cell(g, 0, 3, "Sigma UTS (N/mm²)", new IndustrialSvgIcon(IndustrialSvgIcons.Material, Pal.ContextInkBrush, 24, 17), _sigmaBtn);

        Cell(g, 1, 0, "Rear Retract / Lùi cữ (DX)", _retTog, _retBtn);
        Cell(g, 1, 1, "Speed / Đổi tốc PP→BDC", _speedBtn, _slowBtn);
        Cell(g, 1, 2, "Bend Length & Offset", _lenTog, new StackPanel { HorizontalAlignment = HA.Right, Children = { _lenBtn, _offBtn } });
        Cell(g, 1, 3, "Force / Lực (kN)", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _forceOvw, _autoForce } }, _force);

        Cell(g, 2, 0, "Dwell · BDC", _dwellTog, _dwellBtn);
        Cell(g, 2, 1, "Opening · TDC", _openTog, _openBtn);
        Cell(g, 2, 2, "Crowning", null, _crown);
        Cell(g, 2, 3, "Part Counter / Số SP", resetCnt, _counter);

        Cell(g, 3, 0, "Step Context / Ngữ cảnh bước", _ctxAngle, _ctxId);
        Cell(g, 3, 1, "Backgauge X / R", null, _bgSum);
        Cell(g, 3, 2, "Hemming / Pre-bend", null, Txt(null, 16, Pal.OptionLockedInkBrush, align: HA.Right, text: "—"));
        Cell(g, 3, 3, "Calculation / Trạng thái", null, _calcSum);

        var startTile = new Border { Width = 96, Height = 66, Background = StartBrush, CornerRadius = new(3), Child = Txt(null, 22, Pal.WhiteBrush, align: HA.Center, text: "START") };
        var bottom = new Grid { ColumnDefinitions = new("*,Auto,Auto"), ColumnSpacing = 10, Margin = new(0, 8, 0, 0) };
        PutC(bottom, _note, 0); PutC(bottom, backBtn, 1); PutC(bottom, startTile, 2);

        var body = new Grid { RowDefinitions = new("Auto,*,Auto,76"), Margin = new(16, 8) };
        PutR(body, hdr, 0);
        PutR(body, new Border { BorderBrush = CellBorder, BorderThickness = new(1, 1, 0, 0), Child = g }, 1);
        PutR(body, _stepBar, 2);
        PutR(body, bottom, 3);
        return body;
    }

    private void Cell(Grid p, int r, int c, string title, Control? bl, Control br)
    {
        var inner = new Grid { RowDefinitions = new("Auto,*"), ColumnDefinitions = new("Auto,*") };
        var lbl = Txt(null, 12, Pal.ContextInkBrush, FW.SemiBold, text: title);
        Grid.SetRow(lbl, 0); Grid.SetColumnSpan(lbl, 2);
        inner.Children.Add(lbl);
        if (bl is not null)
        {
            bl.VerticalAlignment = VA.Bottom; bl.HorizontalAlignment = HA.Left;
            Grid.SetRow(bl, 1); Grid.SetColumn(bl, 0);
            inner.Children.Add(bl);
        }
        br.VerticalAlignment = VA.Bottom; br.HorizontalAlignment = HA.Right;
        Grid.SetRow(br, 1); Grid.SetColumn(br, 1);
        inner.Children.Add(br);

        var b = new Border { BorderBrush = CellBorder, BorderThickness = new(0, 0, 1, 1), Padding = new(10, 8), Child = inner };
        Grid.SetRow(b, r); Grid.SetColumn(b, c);
        p.Children.Add(b);
    }

    private void OnChanged(object? s, PropertyChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh);
    }

    public void Refresh()
    {
        _chrome.Refresh(_vm.Shell);
        var loc = _vm.Shell.Localizer;
        bool en = loc.CurrentLanguage == "EN";
        var wp = _vm.Shell.WorkingPart;
        var ab = _vm.ActiveBend;

        int n = wp?.Bends.Count ?? 0;
        int idx = wp is not null && ab is not null ? wp.Bends.FindIndex(b => b.BendId == ab.BendId) + 1 : 0;
        _part.Text = string.IsNullOrWhiteSpace(wp?.Name) ? loc["pb01.unnamed"] : wp.Name;
        _step.Text = n > 0 ? $"{idx}/{n}" : "0/0";
        _title.Text = loc["pb04.title"];
        _tool.Text = $"{ab?.PunchId ?? wp?.PunchId ?? "—"} / {ab?.DieId ?? wp?.DieId ?? "—"}";
        _status.Text = _vm.LastErrorCode ?? _vm.LastGateNoticeCode ?? string.Empty;

        _autoForce.Content = loc["pb04.auto_force"];
        _autoForce.IsEnabled = _vm.IsForceOverridden;
        _forceOvw.IsEnabled = ab?.BendLengthEnabled == true;
        _step99.Content = loc["pb04.step_expand"];
        _stepConfirm.Content = loc["kp.confirm"];
        _stepCancel.Content = loc["kp.cancel"];

        bool hasStep = _vm.ActiveStepTicket is { Consumed: false };
        bool hasCol = _vm.PendingCollapseGroupId is not null;
        _stepConfirm.IsVisible = hasStep;
        _stepCancel.IsVisible = hasStep;
        _stepCollapse.IsEnabled = ab?.StepGroupId is not null;
        _collapseDiscard.IsVisible = hasCol;
        _stepBar.IsVisible = hasStep || hasCol;
        _stepBarTxt.Text = hasStep && _vm.ActiveStepTicket is { } st
            ? FormattableString.Invariant($"Step: {st.ResolvedStepCount}× {st.SubAngleDeg:0.0}° (pitch {st.PitchMm:0.00} mm)")
            : hasCol ? (en ? "Modified step group — discard & collapse?" : "Nhóm tách đã sửa — xác nhận hủy & gộp?") : string.Empty;

        _matBtn.Content = string.IsNullOrWhiteSpace(wp?.MaterialId) ? "—" : _vm.Shell.Materials.GetMaterial(wp.MaterialId)?.Name ?? wp.MaterialId;
        _thickBtn.Content = wp is null ? "—" : $"{Fmt(wp.ThicknessTicks)} mm";
        _sigmaBtn.Content = wp is null ? "—" : $"{Fmt(wp.SigmaTicks, 1)} N/mm²";
        _lenTog.Content = ab?.BendLengthEnabled == true ? "LEN:ON" : "LEN:OFF";
        _lenBtn.Content = ab is { BendLengthEnabled: true } ? $"{Fmt(ab.BendLengthTicks)} mm" : "—";
        _offBtn.Content = ab is null ? "—" : $"{Fmt(ab.OffsetTicks)} mm";
        _retTog.Content = ab?.RearRetractEnabled == true ? "DX:ON" : "DX:OFF";
        _retBtn.Content = ab is { RearRetractEnabled: true } ? $"{Fmt(ab.RearRetractTicks)} mm" : "—";
        _speedBtn.Content = ab is null ? "—" : $"{Fmt(ab.SpeedTicks)} mm/s";
        _slowBtn.Content = ab is null ? "—" : $"{Fmt(ab.ChangeSpeedDistTicks)} mm";
        _openTog.Content = ab?.OpeningEnabled == true ? "OPN:ON" : "OPN:OFF";
        _openBtn.Content = ab is { OpeningEnabled: true } ? $"{Fmt(ab.OpeningTicks)} mm" : "—";
        _dwellTog.Content = ab?.DwellEnabled == true ? "DWL:ON" : "DWL:OFF";
        _dwellBtn.Content = ab is { DwellEnabled: true } ? $"{ab.DwellMs} ms" : "—";
        _force.Text = _vm.ForceAdvisoryBadge == "—" ? "—" : $"{_vm.ForceDisplayText} [{_vm.ForceAdvisoryBadge}]";
        _crown.Text = _vm.CrowningStatusCode;
        _counter.Text = wp is null ? "CNT:OFF" : $"CNT:{wp.CounterMode} {wp.CounterCurrent}/{wp.CounterTarget}";

        _ctxAngle.Text = ab is null ? "—" : $"{Fmt(ab.AngleTicks, 1)}°";
        _ctxId.Text = ab?.StepGroupId is { } sg ? $"{ab.BendId} ({sg})" : ab?.BendId ?? "—";
        _bgSum.Text = ab is null ? "—" : $"X {Fmt(ab.XTicks)} · R {Fmt(ab.RTicks)}";
        _calcSum.Text = ab is null ? "—" : $"{ab.CalculationStatus} · {_vm.Shell.CurrentProfileCode}";
        _note.Text = en ? "Simulation data · Force/crowning unverified on hardware" : "Dữ liệu mô phỏng · Force/crowning chưa xác minh máy";
    }

    private static string Fmt(long ticks, int dec = 2) => Tnp.FormatTicks(ticks, dec);

    private static T Reg<T>(INameScope s, T c) where T : Control => DesignNameScope.Register(s, c);
    private static void PutC(Grid g, Control c, int col) { Grid.SetColumn(c, col); g.Children.Add(c); }
    private static void PutR(Grid g, Control c, int row) { Grid.SetRow(c, row); g.Children.Add(c); }
    private static Button Val(INameScope s, string name, double fs, Action click) =>
        Wire(s, new Button { Name = name, Theme = Themes.FlatButton, Foreground = Pal.BodyInkBrush, FontSize = fs, FontWeight = FW.SemiBold, Padding = new(4, 2) }, click);

    private static Button Pill(INameScope s, string name, string text, Action click) =>
        Wire(s, new Button
        {
            Name = name, Theme = Themes.TileButton, Background = Pal.BottomTileTealBrush,
            Foreground = Pal.WhiteBrush, FontSize = 11, FontWeight = FW.SemiBold, Height = 26, Padding = new(8, 0), Content = text,
        }, click);

    private static Button Act(INameScope s, string name, string text, IBrush bg, IBrush fg, Action click) =>
        Wire(s, new Button { Name = name, Theme = Themes.TileButton, Background = bg, Foreground = fg, FontSize = 13, FontWeight = FW.SemiBold, Height = 30, Padding = new(12, 0), Content = text }, click);

    private static Button Wire(INameScope s, Button b, Action click) { b.Click += (_, _) => click(); return Reg(s, b); }

    private TextBlock Txt(string? name, double fs, IBrush fg, FW w = FW.Normal, HA align = HA.Left, double? maxW = null, bool wrap = false, string text = "")
    {
        var tb = new TextBlock { Name = name, Text = text, FontSize = fs, FontWeight = w, Foreground = fg, FontFamily = _font, HorizontalAlignment = align, VerticalAlignment = VA.Center };
        if (maxW.HasValue) { tb.MaxWidth = maxW.Value; tb.TextTrimming = TextTrimming.CharacterEllipsis; }
        if (wrap) tb.TextWrapping = TextWrapping.Wrap;
        return tb;
    }
}
