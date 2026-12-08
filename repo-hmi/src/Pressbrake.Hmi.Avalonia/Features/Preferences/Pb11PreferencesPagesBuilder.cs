using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using HA = Avalonia.Layout.HorizontalAlignment;
using VA = Avalonia.Layout.VerticalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Preferences;

internal sealed record Pb11PagesRefs(
    StackPanel P1, StackPanel P2, StackPanel P3, StackPanel P4, StackPanel Clock,
    TextBlock FirstBootText, TextBlock ClockDisplayText,
    TextBox SetupPin, TextBox ServicePin, TextBox ServiceKey, TextBox NewPin, TextBox RearRetract,
    Button LangBtn, Button ForceBtn, Button ProfileBtn, Button CntDirBtn, Button CntResBtn,
    Button TzBtn, Button PartsMain, Button PartsTrain, Button ToolsMain, Button ToolsTrain,
    Button UpHold, IReadOnlyDictionary<string, Button> ClockFields,
    IReadOnlyList<(TextBlock Target, string Vi, string En)> Labels,
    IReadOnlyList<(Button Target, string Vi, string En)> ButtonLabels);

/// <summary>
/// Builds CybTouch Sky-Blue preference page panels for PB11-P1..P4, PB11-CLOCK,
/// and dual-list selector frames reused by PB11-P5/P6.
/// </summary>
internal sealed class Pb11PreferencesPagesBuilder
{
    private readonly Pb11PreferencesViewModel _vm;
    private readonly INameScope _scope;
    private readonly Func<bool> _isSyncing;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly List<(TextBlock, string, string)> _labels = [];
    private readonly List<(Button, string, string)> _btns = [];

    private Pb11PreferencesPagesBuilder(Pb11PreferencesViewModel vm, INameScope scope, Func<bool> isSyncing)
    { _vm = vm; _scope = scope; _isSyncing = isSyncing; }

    public static Pb11PagesRefs Build(Pb11PreferencesViewModel vm, INameScope scope, Func<bool> isSyncing) =>
        new Pb11PreferencesPagesBuilder(vm, scope, isSyncing).BuildAll();

    internal static (TextBlock Header, Border Frame) FramedList(FontFamily font, ListBox list)
    {
        var hdr = new TextBlock { FontFamily = font, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Pal.WhiteBrush, VerticalAlignment = VA.Center };
        var top = new Border { Background = Pal.SkyHeaderTealBrush, Padding = new(10, 6), Child = hdr };
        return (hdr, new Border { BorderBrush = Pal.SkyPanelBorderBrush, BorderThickness = new(1), Background = Pal.SkyCanvasBrush, Child = Pb11SkyUi.VStack(0, top, list) });
    }

    internal static void AddSelectorItem(INameScope scope, Panel host, string name, string label, bool sel, Action tap)
    {
        var b = DynamicScopeBinder.RegisterDynamic(scope, new Button
        {
            Name = name, Theme = IndustrialControlThemes.FlatButton, HorizontalAlignment = HA.Stretch,
            HorizontalContentAlignment = HA.Left, Padding = new(8, 3), FontSize = 14,
            Background = sel ? Pal.SkyHeaderTealBrush : Brushes.Transparent,
            Foreground = sel ? Pal.WhiteBrush : Pal.BodyInkBrush,
            FontWeight = sel ? FontWeight.Bold : FontWeight.Normal, Content = label,
        });
        b.Click += (_, _) => tap();
        host.Children.Add(b);
    }

    internal static Border SelectorFrame(Control content, double w, double h) => new()
    {
        Width = w, Height = h, BorderBrush = Pal.SkyPanelBorderBrush, BorderThickness = new(1),
        Background = Pal.SkyCanvasBrush, Padding = new(4), Child = new ScrollViewer { Content = content },
    };

    private Pb11PagesRefs BuildAll()
    {
        var lang = Pill("Pb11_LangBtn", "VI", () => _ = _vm.ToggleLanguageAsync());
        var force = Pill("Pb11_ForcePairBtn", "kN + kN/m",
            () => _vm.SelectForceUnitPair(_vm.BufferForceUnitPair == "SI_KN" ? "UNSET" : "SI_KN"));
        var firstBoot = Pb11SkyUi.Text(_scope, "Pb11_FirstBootStatusText", _font, 13, Pal.ClockInkBrush);
        firstBoot.FontWeight = FontWeight.SemiBold;
        var setupPin = Pb11SkyUi.TextBox(_scope, "Pb11_SetupPinBox", 136, _isSyncing, v => _vm.SetupPinInput = v, "Setup PIN");
        var svcPin = Pb11SkyUi.TextBox(_scope, "Pb11_ServicePinBox", 136, _isSyncing, v => _vm.ServicePinInput = v, "Service PIN");
        var svcKey = Pb11SkyUi.TextBox(_scope, "Pb11_ServiceKeyBox", 156, _isSyncing, v => _vm.ServiceKeyInput = v, "Service Key");
        var newPin = Pb11SkyUi.TextBox(_scope, "Pb11_NewPinBox", 136, _isSyncing, v => _vm.NewPinInput = v, "New PIN");
        var profBtn = Sm("Pb11_SwitchProfileBtn", "Profile:Y1Y2",
            () => _ = _vm.SwitchProfileAsync(_vm.Shell.CurrentProfileCode == "Y" ? "Y1Y2" : "Y"));

        var authWrap = new WrapPanel();
        (string Name, string Text, Func<Task<bool>> Run)[] authActs =
        [
            ("Pb11_ProvisionBtn", "Provision PIN", () => _vm.ProvisionFirstBootAsync()),
            ("Pb11_UnlockSetupBtn", "Unlock Setup", () => _vm.UnlockSetupAsync()),
            ("Pb11_UnlockServiceBtn", "Unlock Service", () => _vm.UnlockServiceAsync()),
            ("Pb11_ChangeSetupPinBtn", "Chg Setup PIN", () => _vm.ChangePinAsync(UserRole.Setup)),
            ("Pb11_ChangeServicePinBtn", "Chg Svc PIN", () => _vm.ChangePinAsync(UserRole.Service)),
            ("Pb11_LockAuthBtn", "Lock Operator", () => _vm.LockAuthAsync()),
        ];
        foreach (var (n, t, run) in authActs) authWrap.Children.Add(Sm(n, t, () => _ = run()));
        authWrap.Children.Add(profBtn);

        var authCard = new Border
        {
            Background = Pb11SkyUi.SkyCardFill, BorderBrush = Pal.SkyPanelBorderBrush, BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(12, 7), Margin = new(0, 6, 0, 0),
            Child = Pb11SkyUi.VStack(5,
                Pb11SkyUi.HStack(14, Loc(14, FontWeight.SemiBold, Pal.ClockInkBrush,
                    "Phân quyền · PIN · Hồ sơ trục", "Auth · PIN · Machine Profile"), firstBoot),
                Pb11SkyUi.HStack(8, setupPin, svcPin, svcKey, newPin), authWrap),
        };

        var p1 = RegPanel("Pb11_P1Panel", 2,
            Row("Ngôn ngữ", "Language", lang),
            Row("Đơn vị chiều dài", "Length unit", Val("Pb11_LengthUnitBtn", "mm", () => _vm.TapLengthUnit())),
            Row("Đơn vị lực / chiều dài", "Force & force/length", force, true),
            Row("Đơn vị sigma", "Sigma unit", Val("Pb11_SigmaUnitBtn", "N/mm²", () => _vm.TapSigmaUnit())),
            Row("Hiển thị vị trí trục", "Show axis positions", Val("Pb11_AxisPosBtn", "yes2", () => _vm.TapAxisPositionMode())),
            Row("Hiển thị phôi sau chấn", "Bent part display", GatedLoc("Pb11_BentPart2DBtn", "Để sau", "Deferred (2D)", () => _vm.TapBentPartDisplay())),
            Row("Vật liệu", "Materials", MaterialsBtn()),
            Row("Bù BDC chung", "Global BDC correction", Val("Pb11_GlobalBdcBtn", "— mm", () => _vm.TapGlobalBdc())),
            Row("Căn menu theo chiều ngang", "Menu placement", LocB(Val("Pb11_MenuSideBtn", "Trái", () => _vm.TapMenuPlacement()), "Trái", "Left")),
            Row("Căn popup menu trên / dưới", "Popup placement", LocB(Val("Pb11_PopupSideBtn", "Dưới", () => _vm.TapPopupPlacement()), "Dưới", "Bottom")),
            authCard);

        var retract = Pb11SkyUi.TextBox(_scope, "Pb11_RearRetractBox", 120, _isSyncing, v => _vm.SetDefaultRearRetractBuffer(v), "—");
        var upHold = Pill("Pb11_UpModeHoldBtn", "UPWARD_HOLD", () => _vm.SetUpMode("UPWARD_HOLD"));
        var p2 = RegPanel("Pb11_P2Panel", 4,
            Row("Xóa trạng thái index", "Clear indexation", Arrow("Pb11_ClearIndexBtn", () => _vm.TapClearIndexation())),
            Row("Trình duyệt USB", "USB browser", Arrow("Pb11_UsbBtn", () => _vm.TapUsbBrowser())),
            Row("Ghi đồ thị dầm", "Trace", GatedLoc("Pb11_TraceBtn", "Để sau", "Deferred", () => _vm.TapTrace())),
            Row("Tự mở đồ thị dầm", "Auto trace", GatedLoc("Pb11_AutoTraceBtn", "Để sau", "Deferred", () => _vm.TapAutoTrace())),
            Row("Lùi cữ mặc định", "Default rear retract", Pb11SkyUi.HStack(8, retract, Plain(17, Pal.BodyInkBrush, "mm")), true),
            Row("Đặt ngày giờ", "Set date & time", Arrow("Pb11_SetClockBtn", () => _vm.OpenSetClock())),
            Row("Hiệu chuẩn cảm ứng", "Touch calibration", Arrow("Pb11_TouchCalBtn", () => _vm.TapTouchCalibration())),
            Row("Cho phép bù điểm kẹp", "Allow pinch point", GatedLoc("Pb11_PinchBtn", "OFF · khóa", "OFF · locked", () => _vm.TapPinchPoint())),
            Row("Hiện nút đi lên", "Show Up button", GatedLoc("Pb11_ShowUpBtn", "OFF · khóa", "OFF · locked", () => _vm.TapShowUp())),
            Row("Chức năng nút đi lên", "Up button mode", Pb11SkyUi.HStack(8, upHold,
                Dim("Pb11_UpModeMaxBtn", "TDC_MAX", () => _vm.SetUpMode("TDC_MAX")),
                Dim("Pb11_UpModeNextBtn", "NEXT_TDC", () => _vm.SetUpMode("NEXT_TDC")))));

        var cntDir = Pill("Pb11_CntDirBtn", "UP", () => _vm.SelectCounterDirection(_vm.BufferCounterDirection == "UP" ? "DOWN" : "UP"));
        var cntRes = Pill("Pb11_CntRestartBtn", "RESET", () => _vm.SelectCounterRestart(_vm.BufferCounterRestart == "RESET" ? "AUTORELOAD" : "RESET"));
        var p3 = RegPanel("Pb11_P3Panel", 6,
            Row("Mặc định bộ đếm sản phẩm", "Default part counter", Pb11SkyUi.HStack(8, cntDir, Plain(18, Pal.ContextInkBrush, "/"), cntRes), true),
            Row("Ưu tiên nhập chiều dài L", "Show L first", Gated("Pb11_ShowLFirstBtn", "never", () => _vm.TapShowLFirst())),
            Row("Hướng dẫn tìm index", "Indexation aids", GatedLoc("Pb11_IndexAidsBtn", "OFF · khóa", "OFF · locked", () => _vm.TapIndexationAids())),
            Row("Không tính lại khi nạp", "Skip recalculation", GatedLoc("Pb11_SkipRecalcBtn", "false · khóa", "false · locked", () => _vm.TapSkipRecalculation())),
            Row("Dừng dầm khi lùi cữ", "Stop beam during retract", GatedLoc("Pb11_BeamRetractBtn", "OFF · khóa", "OFF · locked", () => _vm.TapStopBeamDuringRetract())));

        var pMain = Pill("Pb11_PartsDirMainBtn", "PARTS_MAIN", () => _vm.SelectPartsDirectoryAlias("PARTS_MAIN"));
        var pTrain = Pill("Pb11_PartsDirTrainBtn", "PARTS_TRAINING", () => _vm.SelectPartsDirectoryAlias("PARTS_TRAINING"));
        var tMain = Pill("Pb11_ToolsDirMainBtn", "TOOLS_MAIN", () => _vm.SelectToolsDirectoryAlias("TOOLS_MAIN"));
        var tTrain = Pill("Pb11_ToolsDirTrainBtn", "TOOLS_TRAINING", () => _vm.SelectToolsDirectoryAlias("TOOLS_TRAINING"));
        var p4 = RegPanel("Pb11_P4Panel", 8,
            Loc(20, FontWeight.Normal, Pal.BodyInkBrush, "Thư mục làm việc:", "Working directories:"),
            Row("Thư mục chương trình", "Parts directory", Pb11SkyUi.HStack(8, pMain, pTrain), true),
            Row("Thư mục dao cối", "Tools directory", Pb11SkyUi.HStack(8, tMain, tTrain), true),
            new Border { Height = 72 },
            Row("Cho phép “New” …", "Allow “New” …", Gated("Pb11_AllowNewBtn", "—", () => _vm.TapAllowNewSlot())),
            Row("Cho phép “Default” …", "Allow “Default” …", Gated("Pb11_AllowDefaultBtn", "—", () => _vm.TapAllowDefaultSlot())));

        var (clk, clkDisp, clkFields, tzBtn) = BuildClock();
        return new Pb11PagesRefs(
            p1, p2, p3, p4, clk, firstBoot, clkDisp, setupPin, svcPin, svcKey, newPin, retract,
            lang, force, profBtn, cntDir, cntRes, tzBtn, pMain, pTrain, tMain, tTrain, upHold,
            clkFields, _labels, _btns);
    }

    private (StackPanel, TextBlock, Dictionary<string, Button>, Button) BuildClock()
    {
        var fields = new Dictionary<string, Button>(StringComparer.Ordinal);
        Button Box(string fid, double w, double fs)
        {
            var b = Wire(new Button
            {
                Name = $"Pb11_ClockField_{fid}", Theme = IndustrialControlThemes.FlatButton,
                Width = w, Height = 72, FontSize = fs, Foreground = Pal.ClockInkBrush,
                BorderThickness = new(2), CornerRadius = new(2), Content = fid,
            }, () => _vm.SelectClockField(fid));
            fields[fid] = b;
            return b;
        }

        var left = Pb11SkyUi.VStack(22,
            Pb11SkyUi.HStack(8, Box("Hour", 162, 36), Plain(34, Pal.ClockInkBrush, ":"),
                Box("Minute", 162, 36), Plain(34, Pal.ClockInkBrush, ":"), Box("Second", 162, 36)),
            Pb11SkyUi.HStack(18, Box("Day", 162, 36), Box("Month", 190, 26), Box("Year", 162, 36)));
        var steps = Pb11SkyUi.VStack(26,
            Pb11SkyUi.TileBtn(_scope, "Pb11_ClockUpBtn", "▲", 24, default, () => _vm.ClockUp(), 68, 56),
            Pb11SkyUi.TileBtn(_scope, "Pb11_ClockDownBtn", "▼", 24, default, () => _vm.ClockDown(), 68, 56));
        steps.VerticalAlignment = VA.Center;

        var tz = Pill("Pb11_ClockTzBtn", "UTC+07:00", () => _vm.SelectTimezone(_vm.BufferTimezone == "UTC" ? "UTC+07:00" : "UTC"));
        var back = LocB(Pb11SkyUi.ActionBtn(_scope, "Pb11_ClockBackBtn", "↶ Trang 2", false, () => _vm.ClockBack()), "↶ Trang 2", "↶ Page 2");
        var disp = Pb11SkyUi.Text(_scope, "Pb11_ClockDisplay", _font, 15, Pal.ClockInkBrush, margin: new(0, 8, 0, 0));
        var panel = RegPanel("Pb11_ClockPanel", 10,
            Pb11SkyUi.RowGrid("Auto,Auto", 36, new(0, 12, 0, 16), left, steps),
            new Border { Height = 1, Width = 640, Background = Pal.SkyPanelBorderBrush, HorizontalAlignment = HA.Left },
            Pb11SkyUi.HStack(16, Loc(19, FontWeight.Normal, Pal.ClockInkBrush, "Múi giờ:", "Timezone:"), tz, back),
            disp,
            Loc(14, FontWeight.Normal, Pal.ClockInkBrush,
                "Chọn trường → tăng/giảm. Lịch 2000–2099. Save chỉ ghi clock mẫu.",
                "Select field → step up/down. Calendar 2000–2099. Save commits clock only."));
        return (panel, disp, fields, tz);
    }

    private StackPanel RegPanel(string name, double sp, params Control[] items)
    { var s = Pb11SkyUi.VStack(sp, items); s.Name = name; return DesignNameScope.Register(_scope, s); }

    private Grid Row(string vi, string en, Control val, bool draftHint = false)
    {
        var g = new Grid { ColumnDefinitions = new("390,*,Auto"), MinHeight = 34 };
        var lbl = Loc(19, FontWeight.Normal, Pal.BodyInkBrush, vi, en);
        val.HorizontalAlignment = HA.Left; val.VerticalAlignment = VA.Center;
        Grid.SetColumn(lbl, 0); Grid.SetColumn(val, 1); g.Children.Add(lbl); g.Children.Add(val);
        if (draftHint)
        {
            var hint = Loc(13, FontWeight.Normal, Pal.ContextInkBrush, "Setup · nháp", "Setup · draft");
            Grid.SetColumn(hint, 2); g.Children.Add(hint);
        }
        return g;
    }

    private Button MaterialsBtn() => Wire(new Button
    {
        Name = "Pb11_MaterialsBtn", Theme = IndustrialControlThemes.FlatButton, Background = Pb11SkyUi.SkyPillFill,
        BorderBrush = Pal.SkyPanelBorderBrush, BorderThickness = new(1), CornerRadius = new(2), Padding = new(12, 4),
        Content = Pb11SkyUi.HStack(8, new IndustrialSvgIcon(IndustrialSvgIcons.Material, Pal.BodyInkBrush, 24, 18), Plain(18, Pal.BodyInkBrush, "↗")),
    }, () => _vm.OpenMaterials());

    private Button Pill(string name, string text, Action tap) => Wire(new Button
    {
        Name = name, Theme = IndustrialControlThemes.FlatButton, Background = Pb11SkyUi.SkyPillFill, Foreground = Pal.BodyInkBrush,
        BorderBrush = Pal.SkyPanelBorderBrush, BorderThickness = new(1), CornerRadius = new(2), FontSize = 16, Padding = new(12, 4), Content = text,
    }, tap);

    private Button Dim(string name, string text, Action tap) { var b = Pill(name, text, tap); b.Opacity = 0.55; return b; }
    private Button Arrow(string name, Action tap) { var b = Pill(name, "↗", tap); b.MinWidth = 48; return b; }

    private Button Val(string name, string text, Action tap) => Wire(new Button
    { Name = name, Theme = IndustrialControlThemes.FlatButton, Foreground = Pal.ContextInkBrush, FontSize = 18, Padding = new(4, 2), Content = text }, tap);

    private Button Gated(string name, string text, Action tap) { var b = Val(name, text, tap); b.IsEnabled = false; b.Opacity = 0.45; return b; }
    private Button GatedLoc(string name, string vi, string en, Action tap) => LocB(Gated(name, vi, tap), vi, en);

    private Button Sm(string name, string text, Action tap)
    { var b = Pb11SkyUi.TileBtn(_scope, name, text, 13, new(10, 6), tap); b.Margin = new(0, 0, 6, 4); return b; }

    private Button Wire(Button b, Action tap) { DesignNameScope.Register(_scope, b); b.Click += (_, _) => tap(); return b; }
    private Button LocB(Button b, string vi, string en) { _btns.Add((b, vi, en)); return b; }

    private TextBlock Loc(double size, FontWeight w, IBrush fg, string vi, string en)
    {
        var tb = new TextBlock { Text = vi, FontFamily = _font, FontSize = size, FontWeight = w, Foreground = fg, VerticalAlignment = VA.Center, TextWrapping = TextWrapping.Wrap };
        _labels.Add((tb, vi, en));
        return tb;
    }

    private TextBlock Plain(double size, IBrush fg, string text) =>
        new() { Text = text, FontFamily = _font, FontSize = size, Foreground = fg, VerticalAlignment = VA.Center };
}
