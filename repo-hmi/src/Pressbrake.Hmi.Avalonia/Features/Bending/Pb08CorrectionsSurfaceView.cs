using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using Card = Pressbrake.Hmi.Avalonia.DesignSystem.Controls.IndustrialModalCard;
using FW = Avalonia.Media.FontWeight;
using HA = Avalonia.Layout.HorizontalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using static Pressbrake.Hmi.Avalonia.Features.Tooling.ToolingUi;

namespace Pressbrake.Hmi.Avalonia.Features.Bending;

/// <summary>PB08-B01 Strangler module.</summary>
public sealed class Pb08ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb08ScreenModule());
    public string ScreenId => "PB08";
    public Type ViewModelType => typeof(Pb08CorrectionsViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object vm) => new Pb08CorrectionsView((Pb08CorrectionsViewModel)vm);
}

/// <summary>1280x800 PB08 Corrections surface matching <c>overview-vi.png</c>.</summary>
public sealed class Pb08CorrectionsSurfaceView : UserControl
{
    private static readonly IBrush Teal = Pal.SkyPrimaryBtnTealBrush, Muted = Pal.ContextInkBrush, Chip = Pal.FilterChipBackgroundBrush;
    private static readonly IBrush Div = Pal.TableDividerBorderBrush, Ink = Pal.BodyInkBrush, Err = Pal.ErrorInkBrush, W = Pal.WhiteBrush, Bdr = Pal.InputBorderBrush;
    private static readonly (string N, string K, string M)[] Modes =
    [
        ("Pb08_ModeCommonBtn", "pb08.common_y", "COMMON_Y"),
        ("Pb08_ModeIndepBtn", "pb08.indep_y1y2", "INDEP_Y1_Y2"),
        ("Pb08_ModeCrowningBtn", "pb08.crowning", "INDEP_Y1_Y2_CROWNING"),
    ];
    private static readonly (string N, string L, string F)[] Trims =
        [("Pb08_EditTrimYBtn", "TrimY", "TrimY"), ("Pb08_EditTrimY1Btn", "Y1", "TrimY1"), ("Pb08_EditTrimY2Btn", "Y2", "TrimY2")];
    private static readonly (string A, string B, string F)[] Axes =
        [("X", "Pb08_EditCxBtn", "CX"), ("Z1", "Pb08_EditCz1Btn", "CZ1"), ("R", "Pb08_EditCrBtn", "CR"), ("Z2", "Pb08_EditCz2Btn", "CZ2")];
    private static readonly (string N, string L, string F)[] Flts =
        [("Pb08_FilterAngleBtn", "F:α", "ANGLE"), ("Pb08_FilterPunchBtn", "F:P", "PUNCH"), ("Pb08_FilterDieBtn", "F:D", "DIE"), ("Pb08_FilterLenBtn", "F:L", "LENGTH")];

    private readonly Pb08CorrectionsViewModel _vm;
    private readonly IndustrialShellChromeView _chrome;
    private readonly DynamicScopeBinder _scope;
    private readonly List<(TextBlock Tb, string En, string Vi)> _i18n = [];
    private readonly TextBlock _step = Txt(28, w: FW.Bold), _part = Txt(14, w: FW.SemiBold), _nom = Txt(28, w: FW.SemiBold);
    private readonly TextBlock _meas = Txt(26, Muted, FW.SemiBold), _ppTxt = Txt(13, Muted), _guide = Txt(13, Muted);
    private readonly TextBlock _len = Txt(19, w: FW.SemiBold), _tool = Txt(17, w: FW.SemiBold), _thk = Txt(19, w: FW.SemiBold);
    private readonly TextBlock _title, _dirty, _status, _angSum, _tech, _subTxt, _subErr;
    private readonly TextBlock[] _axNom = new TextBlock[4];
    private readonly StackPanel _bends;
    private readonly TextBox _box;
    private readonly Button[] _modes = new Button[3], _trims = new Button[3], _axBtn = new Button[4], _flt = new Button[4];
    private readonly Button _measBtn, _rstBtn, _cpyBtn, _crnBtn, _ppBtn, _backBtn, _subOk, _subCan;
    private readonly Border _subBar, _subTxtBox, _subErrBox;
    private readonly Card _subCard;
    private bool _sub, _sync;

    public Pb08CorrectionsSurfaceView(Pb08CorrectionsViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm;
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;
        _scope = new DynamicScopeBinder(this, facadeOwner);

        _chrome = new IndustrialShellChromeView(vm.Shell)
        {
            OnPbClick = () => vm.NavigateBack(), OnMenuClick = () => vm.NavigateBack(),
            OnNextClick = () => StepBend(1), OnPrevClick = () => StepBend(-1),
        };
        _chrome.StatusButton.IsVisible = false;

        _title = STxt("Pb08_PageTitleText", 23, Ink, FW.SemiBold);
        _dirty = STxt("Pb08_DirtyMarkerText", 23, Err, FW.Bold);
        _status = STxt("Pb08_StatusText", 12, Err, FW.SemiBold);
        _angSum = STxt("Pb08_AngleSummaryText", 13, Ink, FW.SemiBold);
        _tech = STxt("Pb08_TechSummaryText", 11, Muted, wrap: true);
        _bends = _scope.RegisterStatic(new StackPanel { Name = "Pb08_BendSelectorPanel", Orientation = Orientation.Horizontal, Spacing = 5 });

        for (int i = 0; i < 3; i++)
        {
            string m = Modes[i].M, tf = Trims[i].F;
            _modes[i] = SBtn(Modes[i].N, m, () => vm.SetBeamCorrectionMode(m));
            _trims[i] = SBtn(Trims[i].N, Trims[i].L, () => vm.BeginFieldEdit(tf));
        }
        for (int i = 0; i < 4; i++)
        {
            string af = Axes[i].F, fl = Flts[i].F;
            _axNom[i] = Txt(22, w: FW.SemiBold);
            _axBtn[i] = SBtn(Axes[i].B, af, () => vm.BeginFieldEdit(af), fg: Teal);
            _flt[i] = SBtn(Flts[i].N, Flts[i].L, () => vm.ToggleCopyFilter(fl));
        }
        _rstBtn = SBtn("Pb08_ResetBtn", "RESET", () => vm.OpenResetConfirm(), Pal.CancelButtonBackgroundBrush, Pal.CancelButtonInkBrush);
        _cpyBtn = SBtn("Pb08_CopyBtn", "COPY", () => vm.OpenCopyDialog());
        _measBtn = SBtn("Pb08_EditMeasuredBtn", "α", () => vm.BeginFieldEdit("MeasuredAngle"), fg: Teal);
        _crnBtn = SBtn("Pb08_EditCrowningBtn", "Crown", () => vm.BeginFieldEdit("TrimCrowning"));
        _ppBtn = SBtn("Pb08_EditPinchBtn", "PP", () => vm.BeginFieldEdit("TrimPinchPoint"));
        _backBtn = SBtn("Pb08_BackBtn", "↶ Numerical", () => vm.NavigateBack(), Teal, W);
        _backBtn.FontSize = 16;
        _backBtn.Padding = new(22, 10);

        var rHdr = VStack(2, _part, _status); rHdr.HorizontalAlignment = HA.Right;
        var hdr = new Border { BorderBrush = Div, BorderThickness = new(0, 0, 0, 1), Padding = new(0, 0, 0, 10), Child = Cols("Auto,*,Auto", 14, HStack(8, _step, _title, _dirty), _bends, rHdr) };
        var sTxt = Txt(16, Pal.OptionLockedInkBrush, FW.SemiBold, text: "START"); sTxt.HorizontalAlignment = HA.Center;
        var foot = HStack(10, _backBtn, new Border { Width = 104, Height = 44, Background = Pal.KeyDisabledBackgroundBrush, CornerRadius = new(4), Child = sTxt }); foot.HorizontalAlignment = HA.Right;
        var body = Rows("Auto,*,Auto", 12, hdr, Cols("*,270", 18, BuildLeft(), BuildRight()), foot); body.Margin = new(24, 12, 24, 12);
        HostBody(_chrome, body);

        _box = _scope.RegisterStatic(new TextBox { Name = "Pb08_FieldInputBox", Width = 280, FontSize = 22, FontFamily = Font, Background = W, Foreground = Pal.InputInkBrush, BorderBrush = Bdr, BorderThickness = new(2) });
        _box.TextChanged += (_, _) => { if (!_sync && vm.ActiveFieldId is not null) vm.SetFieldBuffer(_box.Text ?? "", vm.IsImeComposing); };
        _subTxt = STxt("Pb08_SubModalDetailText", 15, Ink, wrap: true); _subTxtBox = Card.CreateNoticeBanner(_subTxt);
        _subErr = STxt("SubModalErrorText", 15, Err, FW.SemiBold, true); _subErrBox = Card.CreateErrorBanner(_subErr);
        _subOk = _scope.RegisterStatic(Card.CreateActionButton("OK", ActionButtonKind.Confirm, "SubModalConfirmBtn", null, OnSubOk));
        _subCan = _scope.RegisterStatic(Card.CreateActionButton("CANCEL", ActionButtonKind.Cancel, "SubModalCancelBtn", null, vm.CancelActiveSubModal));
        _subCard = new Card("", false, false, onClose: vm.CancelActiveSubModal) { BodyContent = VStack(10, _box, HStack(8, _flt), _subTxtBox, _subErrBox, Card.CreateButtonRow(_subCan, _subOk)) };
        _subBar = _scope.RegisterStatic(new Border { Name = "SubModalBar", Width = Pal.ContentWidth, Height = Pal.ContentHeight, Child = _subCard });
        Canvas.SetLeft(_subBar, Pal.LeftRailWidth); Canvas.SetTop(_subBar, Pal.TopBarHeight);
        _chrome.OverlayHost.Children.Add(_subBar);
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_sub) { vm.Shell.PropertyChanged += Sync; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { vm.Shell.PropertyChanged -= Sync; _sub = false; } };
        Refresh();
    }

    public Pb08CorrectionsViewModel ViewModel => _vm;
    private void Sync(object? s, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        var v = _vm; var loc = v.Shell.Localizer; bool en = loc.CurrentLanguage == "EN";
        var wp = v.Shell.WorkingPart; var ab = v.ActiveBend;
        _chrome.Refresh(v.Shell);
        foreach (var (tb, eTxt, vTxt) in _i18n) tb.Text = en ? eTxt : vTxt;

        int cnt = wp?.Bends.Count ?? 0, idx = wp is null || ab is null ? 0 : Math.Max(0, wp.Bends.FindIndex(b => b.BendId == ab.BendId));
        _step.Text = $"{(cnt > 0 ? idx + 1 : 0)} / {cnt}";
        _chrome.PrevButton.IsVisible = idx > 0; _chrome.NextButton.IsVisible = cnt > 1;

        bool baseEn = v.Shell.CurrentRole is UserRole.Setup or UserRole.Service && v.IsBendLengthValid && !v.HasModalDialog;
        bool commonY = v.EffectiveBeamMode == "COMMON_Y";
        _title.Text = loc["pb08.title"]; _dirty.Text = v.HasSessionChanges ? "*" : "";
        _part.Text = $"{wp?.Name ?? "—"} · {ab?.BendId ?? "—"}";

        for (int i = 0; i < 3; i++)
        {
            _modes[i].Content = loc[Modes[i].K]; StyleToggle(_modes[i], v.EffectiveBeamMode == Modes[i].M);
            if (i > 0) _modes[i].IsVisible = v.IsDualYProfile;
        }
        _modes[2].IsEnabled = baseEn && v.HasCrowningCapability;
        _measBtn.Content = loc["pb08.preview"]; _measBtn.IsEnabled = baseEn;
        _rstBtn.Content = loc["pb08.reset"]; _cpyBtn.Content = loc["pb08.copy"]; _cpyBtn.IsVisible = v.IsCopyVisible;
        _rstBtn.IsEnabled = _cpyBtn.IsEnabled = baseEn && ab?.HasAngleCorrectionApplied == true && !v.IsBufferDirty;

        _nom.Text = v.NominalAngleDisplay; _meas.Text = v.MeasuredAngleDisplay;
        double?[] tv = [ab?.ManualYTrimMm, ab?.ManualY1TrimMm, ab?.ManualY2TrimMm];
        for (int i = 0; i < 3; i++)
        {
            _trims[i].IsVisible = i == 0 ? commonY : !commonY; _trims[i].IsEnabled = baseEn;
            _trims[i].Content = tv[i] is double d ? $"{Trims[i].L}:{FmtS(d)}" : $"{Trims[i].L}:—";
        }
        _crnBtn.IsEnabled = baseEn && v.HasCrowningCapability && v.EffectiveBeamMode == "INDEP_Y1_Y2_CROWNING";
        _crnBtn.Content = v.CrowningTrimDisplay;
        _ppBtn.IsEnabled = baseEn && v.IsPinchPointAvailable;
        _ppBtn.Content = $"{(en ? "Pinch trim" : "Bù điểm kẹp")} {v.PinchPointTrimDisplay}";
        _ppTxt.Text = $"{(en ? "Calc pinch" : "Điểm kẹp tính")} {v.PinchPointBaseDisplay} mm";

        for (int i = 0; i < 4; i++)
        {
            var (ax, _, fld) = Axes[i];
            _axBtn[i].IsEnabled = (i % 2 == 1) ? baseEn && v.IsZMappingAvailable : baseEn;
            _axNom[i].Text = ab is null ? "—" : FmtT(ab.GetTicks(ax));
            _axBtn[i].Content = ab is null ? $"{ax}/{fld}" : $"{ax}:{FmtT(ab.GetTicks(ax))} {fld}:{FmtS(ab.GetTicks(fld) / 100.0)}";
        }

        RebuildBends(wp, ab);
        string src = ab?.CopiedFromBendId is { } cf ? $" (from {cf})" : "";
        _angSum.Text = $"Nom:{v.NominalAngleDisplay} Meas:{v.MeasuredAngleDisplay} "
            + $"L:{v.LeftAngleCorrDisplay} R:{v.RightAngleCorrDisplay}{src} TargetY:{v.MachineTargetYDisplay}";
        _tech.Text = $"Len:{v.BendLengthDisplay} t:{v.NominalThicknessDisplay} P:{ab?.PunchId ?? "—"} D:{ab?.DieId ?? "—"} "
            + $"Guide:{v.ToolGuidanceDegPerMmDisplay} PP:{v.PinchPointBaseDisplay}/{v.PinchPointTrimDisplay} Crown:{v.CrowningTrimDisplay}";
        _len.Text = v.BendLengthDisplay; _tool.Text = $"{ab?.PunchId ?? "—"} / {ab?.DieId ?? "—"}";
        _thk.Text = v.NominalThicknessDisplay; _guide.Text = $"{(en ? "Tool guidance" : "Chỉ dẫn dao")} {v.ToolGuidanceDegPerMmDisplay} °/mm";

        _sync = true; if (_box.Text != v.FieldBufferText) _box.Text = v.FieldBufferText; _sync = false;
        _box.IsVisible = v.ActiveFieldId is not null;
        bool[] fOn = [v.CopyFilterAngle, v.CopyFilterPunch, v.CopyFilterDie, v.CopyFilterLength];
        for (int i = 0; i < 4; i++) { _flt[i].IsVisible = v.ActiveCopyTicket is not null; StyleToggle(_flt[i], fOn[i]); }

        _subCard.Title = SubTitle(en);
        _subTxt.Text = v.SubModalDetailText; _subTxtBox.IsVisible = !string.IsNullOrEmpty(v.SubModalDetailText);
        _subOk.Content = v.ActivePreview is not null ? loc["pb08.apply"] : loc["kp.confirm"];
        _subCan.Content = loc["kp.cancel"];
        _subOk.IsEnabled = v.ActiveCopyTicket is not { } ct || ct.Candidates.Any(c => c.Included);
        string err = v.LastErrorCode ?? v.LastGateNoticeCode ?? "";
        _subErr.Text = err; _subErrBox.IsVisible = !string.IsNullOrEmpty(err);
        _subBar.IsVisible = v.ActiveFieldId is not null || v.HasModalDialog;
        _status.Text = v.LastErrorCode ?? v.PreconditionHintCode ?? v.LastGateNoticeCode ?? "";
    }

    private void RebuildBends(WorkingPartState? wp, WorkingBendState? ab)
    {
        var dyn = _scope.RebuildScope();
        _bends.Children.Clear();
        if (wp is null) return;
        for (int i = 0; i < wp.Bends.Count; i++)
        {
            string bid = wp.Bends[i].BendId;
            bool sel = bid == ab?.BendId;
            var btn = Btn(null, $"Bend_{bid}", $"{(sel ? "▶" : "")}B{i + 1}", () => _vm.SelectBend(bid), sel ? Teal : null, sel ? W : null, 13);
            btn.Padding = new(10, 5);
            _bends.Children.Add(DynamicScopeBinder.RegisterDynamic(dyn, btn));
        }
    }

    private void StepBend(int d)
    {
        var b = _vm.Shell.WorkingPart?.Bends;
        if (b is not { Count: > 1 }) return;
        int cur = Math.Max(0, b.FindIndex(x => x.BendId == _vm.ActiveBend?.BendId)), next = Math.Clamp(cur + d, 0, b.Count - 1);
        if (next != cur) _vm.SelectBend(b[next].BendId);
    }

    private StackPanel BuildLeft()
    {
        var aIn = VStack(6, HStack(6, new IndustrialSvgIcon(IndustrialSvgIcons.Angle, Ink, 20, 18), L(13, "Target angle", "Góc đặt", muted: true)), _nom, _measBtn);
        aIn.Margin = new(12, 10);
        var c1 = new Border { Background = W, BorderBrush = Bdr, BorderThickness = new(1), CornerRadius = new(4), ClipToBounds = true, Child = Cols("4,*", 0, new Border { Background = Teal }, aIn) };
        var c2 = Box(W, VStack(6, Txt(13, Muted, text: "Y / Y1-Y2"), _trims[0], HStack(6, _trims[1], _trims[2]), Txt(11, Muted, text: "mm")));
        var c3 = Box(Chip, VStack(6, L(13, "Crowning", "Độ vồng", muted: true), _crnBtn, Txt(11, Muted, text: "mm")));
        var c4 = Box(Chip, VStack(6, L(13, "Measured", "Góc đã đo", muted: true), _meas, Txt(11, Muted, text: "°")));
        var bg = new Grid { ColumnDefinitions = new("*,*"), RowDefinitions = new("Auto,Auto"), ColumnSpacing = 12, RowSpacing = 10 };
        for (int i = 0; i < 4; i++) { var c = Box(W, Cols("40,*,Auto", 10, Txt(19, w: FW.Bold, text: Axes[i].A), _axNom[i], _axBtn[i])); Grid.SetRow(c, i / 2); Grid.SetColumn(c, i % 2); bg.Children.Add(c); }
        return VStack(10,
            Cols("*,Auto", 8, L(15, "Angle & Beam", "Góc và dầm", FW.SemiBold), HStack(6, _modes[0], _modes[1], _modes[2], _rstBtn, _cpyBtn)),
            Cols("*,*,*,*", 10, c1, c2, c3, c4), _angSum, HStack(14, _ppBtn, _ppTxt),
            new Border { Height = 1, Background = Div, Margin = new(0, 4) }, L(15, "Backgauge", "Cữ sau", FW.SemiBold), bg);
    }

    private Border BuildRight() => new()
    {
        BorderBrush = Div, BorderThickness = new(1, 0, 0, 0), Padding = new(18, 0, 0, 0),
        Child = VStack(10, L(16, "Step data", "Dữ liệu bước", FW.Bold),
            VStack(2, L(12, "Length", "Chiều dài chấn", muted: true), _len),
            VStack(2, L(12, "Punch / die", "Dao / cối", muted: true), _tool),
            VStack(2, L(12, "Thickness", "Chiều dày", muted: true), _thk),
            Box(Chip, VStack(6, L(13, "Thickness Δt", "Bù chiều dày", muted: true), _scope.RegisterStatic(DisabledBtn(null, "Pb08_ThicknessCompLockedBtn", "Δt:—")))),
            _guide, _tech),
    };

    private void OnSubOk()
    {
        if (_vm.ActiveCopyTicket is not null) _ = _vm.ConfirmCopyAsync();
        else if (_vm.IsResetConfirmOpen) _ = _vm.ConfirmResetAsync();
        else if (_vm.ActivePreview is not null) _ = _vm.ApplyPreviewAsync();
        else _ = _vm.TryConfirmFieldAsync();
    }

    private string SubTitle(bool en) =>
        _vm.ActiveCopyTicket is not null ? (en ? "Copy" : "Sao chép") :
        _vm.IsResetConfirmOpen ? (en ? "Reset" : "Đặt lại") :
        _vm.ActivePreview is not null ? (en ? "Preview" : "Xem trước") :
        $"{(en ? "Edit" : "Nhập")} {_vm.ActiveFieldId ?? ""}";

    private Button SBtn(string n, string t, Action c, IBrush? bg = null, IBrush? fg = null) => _scope.RegisterStatic(Btn(null, n, t, c, bg, fg, 13));
    private TextBlock L(double sz, string en, string vi, FW w = FW.Normal, bool muted = false) { var t = Txt(sz, muted ? Muted : Ink, w); _i18n.Add((t, en, vi)); return t; }
    private TextBlock STxt(string n, double sz, IBrush fg, FW w = FW.Normal, bool wrap = false) { var t = Txt(sz, fg, w, wrap); t.Name = n; return _scope.RegisterStatic(t); }
}
