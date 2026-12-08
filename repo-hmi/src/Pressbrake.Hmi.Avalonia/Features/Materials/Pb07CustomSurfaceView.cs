using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using static Avalonia.Layout.Orientation;
using static Pressbrake.Hmi.Avalonia.DesignSystem.Controls.ActionButtonKind;
using static Pressbrake.Hmi.Avalonia.DesignSystem.Controls.IndustrialModalCard;
using static Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialControlThemes;
using static Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using GridUnit = Avalonia.Controls.GridUnitType;
using HAlign = Avalonia.Layout.HorizontalAlignment;
using Orient = Avalonia.Layout.Orientation;
using VAlign = Avalonia.Layout.VerticalAlignment;
using ScrollVis = Avalonia.Controls.Primitives.ScrollBarVisibility;

namespace Pressbrake.Hmi.Avalonia.Features.Materials;

public sealed class Pb07CustomScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb07CustomScreenModule());
    public string ScreenId => "PB07-CUSTOM";
    public Type ViewModelType => typeof(Pb07CustomViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object vm) => new Pb07CustomView((Pb07CustomViewModel)vm);
}

public sealed class Pb07CustomSurfaceView : UserControl
{
    private sealed record Sec(TextBlock Lbl, Button Tog, Button Add, Button Del, ContentControl Host, Control View);
    private sealed record ModalRef(IndustrialModalCard Card, TextBlock Err, Border ErrBox);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly IBrush SecBg = SkySecondaryBtnBrush, SelBg = SkySelectedRowBlueBrush, PriBg = SkyPrimaryBtnTealBrush;

    private readonly Pb07CustomViewModel _vm;
    private readonly INameScope _s;
    private readonly IndustrialShellChromeView _chrome;
    private readonly TextBlock _title, _mat, _sum, _tplCap, _tfSub, _warn, _stat;
    private readonly Sec _secP, _secS, _secF;
    private readonly StackPanel _items;
    private readonly TextBox _box1, _box2;
    private readonly Button _tplB, _saveB, _okB, _canB, _dSave, _dDisc, _dCan;
    private readonly ModalRef _subM, _dirM;
    private bool _sub, _syncPop;

    public Pb07CustomSurfaceView(Pb07CustomViewModel vm, INameScope? scope = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = ViewportWidth; Height = ViewportHeight;
        FontFamily = new(DefaultFontFamily);
        _s = scope ?? new NameScope();
        NameScope.SetNameScope(this, _s);

        _chrome = new IndustrialShellChromeView(_vm.Shell);
        _chrome.PbEmblemButton.IsVisible = _chrome.NextButton.IsVisible = _chrome.PrevButton.IsVisible = false;
        _chrome.StatusButton.IsVisible = _chrome.MenuButton.IsVisible = false;

        _title = Reg(Txt("Pb07c_PageTitleText", 30, BodyInkBrush));
        _mat = Txt(null, 24, BodyInkBrush, FontWeight.SemiBold);
        _sum = Reg(Txt("Pb07c_SummaryText", 13, ContextInkBrush));
        _tplCap = Txt(null, 13, ContextInkBrush, al: HAlign.Right);
        _tfSub = Txt(null, 13, ContextInkBrush);
        _warn = Txt(null, 15, ErrorInkBrush);
        _stat = Reg(Txt("Pb07c_StatusText", 14, ErrorInkBrush, FontWeight.SemiBold));
        _items = Reg(new StackPanel { Name = "Pb07c_ItemsPanel", Orientation = Horizontal, Spacing = 6 });

        _tplB = Pill("Pb07c_DefaultTplBtn", SkyHeaderTealBrush, 165, 36, () => _vm.SetUseDefaultTemplate(!_vm.UseDefaultTemplate));
        _secP = MakeSec("Pb07c_PresetsToggleBtn", "Pb07c_AddPresetBtn", "Pb07c_DelPresetBtn",
            () => _vm.SetPresetsEnabled(!_vm.PresetsEnabled), () => _vm.OpenPresetPopup(), OnDelPreset);
        _secS = MakeSec("Pb07c_SpringbackToggleBtn", "Pb07c_AddSbBtn", "Pb07c_DelSbBtn",
            () => _vm.SetSpringbackEnabled(!_vm.SpringbackEnabled), () => _vm.OpenPointPopup(true), () => OnDelPt(true));
        _secF = MakeSec("Pb07c_FactorToggleBtn", "Pb07c_AddTfBtn", "Pb07c_DelTfBtn",
            () => _vm.SetThicknessFactorEnabled(!_vm.ThicknessFactorEnabled), () => _vm.OpenPointPopup(false), () => OnDelPt(false), _tfSub);
        _saveB = Pill("Pb07c_SaveBtn", PriBg, 114, 58, () => _vm.Save());
        var backB = Pill("Pb07c_BackBtn", SecBg, 114, 58, () => _vm.NavigateBack(), 30, "↩");

        _box1 = MakeBox(); _box2 = MakeBox();
        _okB = Act("SubModalConfirmBtn", Confirm, OnSubOk);
        _canB = Act("SubModalCancelBtn", Cancel, OnSubCan);
        _subM = AddModal("SubModalBar", "SubModalErrorText", OnSubCan, CreateButtonRow(_okB, _canB), _box1, _box2);

        _dSave = Act("Pb07c_DirtySaveBtn", Confirm, () => _vm.DirtyGuardSave());
        _dDisc = Act("Pb07c_DirtyDiscardBtn", Primary, () => _vm.DirtyGuardDiscard());
        _dCan = Act("Pb07c_DirtyCancelBtn", Cancel, _vm.DirtyGuardCancel);
        _dirM = AddModal("Pb07c_DirtyGuardModal", "Pb07c_DirtyErrorText", _vm.DirtyGuardCancel, CreateButtonRow(_dSave, _dDisc, _dCan));

        var root = Box(Vertical, 10, _title,
            Row2("*,Auto", Box(Vertical, 0, _mat, _sum), Box(Vertical, 2, [_tplB, _tplCap], HAlign.Right), new(0, 4, 0, 6)),
            _secP.View, _secS.View, _secF.View, HScroll(_items, 36),
            Row2("*,Auto", Box(Vertical, 2, [_warn, _stat], va: VAlign.Center), Box(Horizontal, 10, _saveB, backB), new(0, 4, 0, 0)));
        root.Margin = new(LeftRailWidth + 36, TopBarHeight + 16, 24, BottomBarHeight + 10);
        _chrome.BodyHost.Content = new Border { Background = SkyCanvasBrush, Child = root };
        Content = _chrome;

        KeyDown += (_, e) =>
        {
            if (e.Handled || e.Key != Key.Escape) return;
            if (_vm.IsPointPopupOpen || _vm.IsDeletePointConfirmOpen) { OnSubCan(); e.Handled = true; }
            else if (_vm.IsDirtyGuardOpen) { _vm.DirtyGuardCancel(); e.Handled = true; }
        };
        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnShell; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnShell; _sub = false; } };
        Refresh();
    }

    public Pb07CustomViewModel ViewModel => _vm;

    private void OnShell(object? s, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }
    private void OnSubOk() { if (_vm.IsPointPopupOpen) _vm.ConfirmPopup(); else _vm.ConfirmDeletePoint(); }
    private void OnSubCan() { if (_vm.IsPointPopupOpen) _vm.CancelPopup(); else _vm.CancelDeletePoint(); }

    private void OnDelPreset()
    {
        var p = _vm.EffectivePresetsMm; if (p.Count == 0) return;
        _vm.DeletePreset(_vm.SelectedCustomKind == "PRESET" && int.TryParse(_vm.SelectedCustomKey, NumberStyles.Integer, Inv, out int k) ? k : p.Count - 1);
    }

    private void OnDelPt(bool sb)
    {
        var last = sb ? _vm.EffectiveSpringbackPoints.LastOrDefault()?.Id : _vm.EffectiveThicknessFactorPoints.LastOrDefault()?.Id;
        if (last is not null) _vm.RequestDeletePoint(sb, _vm.SelectedCustomKind == (sb ? "SB" : "TF") && _vm.SelectedCustomKey is { } k ? k : last);
    }

    public void Refresh()
    {
        _chrome.Refresh(_vm.Shell);
        var loc = _vm.Shell.Localizer; bool en = loc.CurrentLanguage == "EN", def = _vm.UseDefaultTemplate, pop = _vm.IsPointPopupOpen;
        string T(string vi, string e) => en ? e : vi;
        bool write = _vm.Shell.CurrentRole is UserRole.Setup or UserRole.Service, own = write && !def;
        string err = _vm.LastErrorCode ?? "";
        var pre = _vm.EffectivePresetsMm; var sb = _vm.EffectiveSpringbackPoints; var tf = _vm.EffectiveThicknessFactorPoints;

        _title.Text = loc["pb07c.title"];
        _mat.Text = _vm.Shell.Materials.GetMaterial(_vm.MaterialId)?.Name ?? _vm.MaterialId;
        _sum.Text = _vm.SummaryText;
        _tplB.Content = $"Default {(def ? "☑" : "☐")}";
        _tplCap.Text = def ? T("Mẫu mặc định", "Default (read-only)") : T("Cấu hình riêng", "Own config");
        _tfSub.Text = T("Đơn vị chưa xác minh · Chỉ lưu dữ liệu", "Unverified unit · Data only");
        _saveB.Content = loc["kp.save"]; _stat.Text = err;
        _warn.Text = T("Bảng bù chưa đủ điều kiện áp dụng, không sinh số bù.", "Compensation tables are not calculation-ready; no offset is generated.");

        int pCols = Math.Max(7, (pre.Count + 1) / 2);
        SyncSec(_secP, loc["pb07c.presets"], own, _vm.PresetsEnabled, pre.Count > 0, en,
            MakeMatrix(pCols, 106, null, (r, c) =>
            {
                int i = r * pCols + c; bool has = i < pre.Count; string k = i.ToString(Inv);
                return (has ? Fmt(pre[i], "0.###") : "—", has && IsSel("PRESET", k), has ? () => _vm.SelectCustomItem("PRESET", k) : null);
            }));
        SyncSec(_secS, loc["pb07c.springback"], own, _vm.SpringbackEnabled, sb.Count > 0, en,
            AngleMatrix("SB", "°", sb.Count, i => (sb[i].Id, sb[i].AngleDeg, sb[i].CompDeg), "0.###"));
        SyncSec(_secF, loc["pb07c.factor"], own, _vm.ThicknessFactorEnabled, tf.Count > 0, en,
            AngleMatrix("TF", "?", tf.Count, i => (tf[i].Id, tf[i].AngleDeg, tf[i].RawFactor), "0.####"));
        SetBtn(_tplB, write); SetBtn(_saveB, write);

        _items.Children.Clear();
        for (int i = 0; i < pre.Count; i++) Chip($"t[{i}]: {Fmt(pre[i], "0.###")} mm", "PRESET", i.ToString(Inv));
        foreach (var p in sb) Chip($"SB {Fmt(p.AngleDeg, "0.##")}° → {Fmt(p.CompDeg, "0.###")}°", "SB", p.Id);
        foreach (var p in tf) Chip($"TF {Fmt(p.AngleDeg, "0.##")}° → {Fmt(p.RawFactor, "0.####")} [UNCONFIRMED_UNIT]", "TF", p.Id);

        _syncPop = true;
        if (_box1.Text != _vm.PopupAngleOrPresetText) _box1.Text = _vm.PopupAngleOrPresetText;
        if (_box2.Text != _vm.PopupValueText) _box2.Text = _vm.PopupValueText;
        _syncPop = false;
        _box1.IsVisible = pop; _box2.IsVisible = pop && _vm.PopupKind != "PRESET";
        _okB.Content = loc["kp.confirm"]; _canB.Content = loc["kp.cancel"];
        SyncModal(_subM, pop ? $"{T("Nhập", "Edit")} {_vm.PopupKind}" : T("Xác nhận xóa điểm", "Confirm Delete"), err, pop || _vm.IsDeletePointConfirmOpen);

        _dSave.Content = loc["kp.save"]; SetBtn(_dSave, write);
        _dDisc.Content = loc["pb01.discard"]; _dCan.Content = loc["kp.cancel"];
        SyncModal(_dirM, T("Thay đổi cấu hình chưa lưu", "Unsaved Custom Changes"), err, _vm.IsDirtyGuardOpen);
    }

    private Sec MakeSec(string togN, string addN, string delN, Action onTog, Action onAdd, Action onDel, TextBlock? sub = null)
    {
        var lbl = Txt(null, 20, BodyInkBrush);
        var tog = Pill(togN, SkyHeaderTealBrush, 120, 36, onTog);
        var add = Pill(addN, SecBg, 56, 56, onAdd, 34, "+");
        var del = Pill(delN, SecBg, 56, 56, onDel, 26, "🗑");
        var host = new ContentControl();
        var left = sub is null ? Box(Vertical, 0, lbl) : Box(Vertical, 0, lbl, sub);
        var body = Row2("*,Auto", HScroll(host), Box(Horizontal, 8, [add, del], va: VAlign.Center), new(0, 6, 0, 0), 14);
        return new(lbl, tog, add, del, host, Box(Vertical, 0, Row2("450,Auto", left, tog), body));
    }

    private Grid AngleMatrix(string k, string u2, int n, Func<int, (string Id, double A, double? V)> at, string vf) =>
        MakeMatrix(Math.Max(11, n), 68, u2, (r, c) =>
        {
            bool has = c < n; var it = has ? at(c) : default;
            string txt = r == 0 ? (has ? Fmt(it.A, "0.##") : (n == 0 && c < 11 ? (30 + c * 15).ToString(Inv) : "—")) : (has ? Fmt(it.V, vf) : "—");
            return (txt, has && IsSel(k, it.Id), has ? () => _vm.SelectCustomItem(k, it.Id) : null);
        });

    private Grid MakeMatrix(int cols, double w, string? u2, Func<int, int, (string Txt, bool Sel, Action? Tap)> cell)
    {
        var g = new Grid { RowDefinitions = new("34,34") }; int off = u2 is not null ? 1 : 0;
        if (off == 1) g.ColumnDefinitions.Add(new(126, GridUnit.Pixel)); else g.Margin = new(126, 0, 0, 0);
        for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new(w, GridUnit.Pixel));
        if (u2 is not null)
        {
            Put(g, 0, 0, Txt(null, 18, BodyInkBrush, text: "°", al: HAlign.Right, m: new(0, 0, 14, 0)));
            Put(g, 1, 0, Txt(null, 18, BodyInkBrush, text: u2, al: HAlign.Right, m: new(0, 0, 14, 0)));
        }
        for (int r = 0; r < 2; r++)
            for (int c = 0; c < cols; c++)
            {
                var (txt, sel, tap) = cell(r, c);
                var b = new Button
                {
                    Theme = FlatButton, HorizontalAlignment = HAlign.Stretch, VerticalAlignment = VAlign.Stretch,
                    Background = sel ? SelBg : Brushes.Transparent, Foreground = sel ? WhiteBrush : BodyInkBrush, FontSize = 15, Content = txt,
                };
                if (tap is not null) b.Click += (_, _) => tap();
                Put(g, r, c + off, new Border { BorderBrush = SkyPanelBorderBrush, BorderThickness = new(0.75), Child = b });
            }
        return g;
    }

    private void Chip(string txt, string k, string key)
    {
        var b = new Button { Theme = TileButton, Height = 30, Padding = new(10, 0), FontSize = 13, Content = txt, Background = IsSel(k, key) ? SelBg : SecBg, Foreground = WhiteBrush };
        b.Click += (_, _) => _vm.SelectCustomItem(k, key); _items.Children.Add(b);
    }

    private ModalRef AddModal(string name, string errN, Action onClose, Control row, params Control[] ins)
    {
        var err = Reg(Txt(errN, 15, ErrorInkBrush, wrap: true)); var errB = CreateErrorBanner(err);
        var body = Box(Vertical, 10, ins); body.Children.Add(errB); body.Children.Add(row);
        var card = Reg(new IndustrialModalCard("", false, false, null, null, onClose) { Name = name, BodyContent = body });
        Canvas.SetLeft(card, LeftRailWidth); Canvas.SetTop(card, TopBarHeight); _chrome.OverlayHost.Children.Add(card);
        return new(card, err, errB);
    }

    private TextBox MakeBox()
    {
        var tb = new TextBox { Width = 320, FontSize = 20, Background = WhiteBrush, Foreground = InputInkBrush, BorderBrush = InputBorderBrush, BorderThickness = new(2), Padding = new(10, 6) };
        tb.TextChanged += (_, _) => { if (!_syncPop) _vm.SetPopupInput(_box1?.Text ?? "", _box2?.Text ?? "", _vm.IsPopupImeComposing); };
        tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { _vm.ConfirmPopup(); e.Handled = true; } else if (e.Key == Key.Escape) { OnSubCan(); e.Handled = true; } };
        return tb;
    }

    private Button Act(string n, ActionButtonKind k, Action fn) => Reg(CreateActionButton("", k, n, null, fn));
    private Button Pill(string n, IBrush bg, double w, double h, Action fn, double fs = 16, string txt = "")
    {
        var b = Reg(new Button { Name = n, Theme = TileButton, Width = w, Height = h, Background = bg, Foreground = WhiteBrush, FontSize = fs, Content = txt });
        b.Click += (_, _) => fn(); return b;
    }
    private static TextBlock Txt(string? n, double sz, IBrush fg, FontWeight w = FontWeight.Normal, string text = "", bool wrap = false, HAlign al = HAlign.Left, Thickness m = default) => new()
    {
        Name = n, Text = text, FontSize = sz, FontWeight = w, Foreground = fg, Margin = m,
        HorizontalAlignment = al, VerticalAlignment = VAlign.Center, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
    };
    private bool IsSel(string k, string key) => _vm.SelectedCustomKind == k && _vm.SelectedCustomKey == key;
    private T Reg<T>(T c) where T : Control => DesignNameScope.Register(_s, c);
    private static StackPanel Box(Orient o, double sp, params Control[] kids) => Box(o, sp, kids, HAlign.Stretch, VAlign.Stretch);
    private static StackPanel Box(Orient o, double sp, Control[] kids, HAlign ha = HAlign.Stretch, VAlign va = VAlign.Stretch)
    {
        var p = new StackPanel { Orientation = o, Spacing = sp, HorizontalAlignment = ha, VerticalAlignment = va };
        foreach (var k in kids) p.Children.Add(k); return p;
    }
    private static Grid Row2(string cols, Control a, Control b, Thickness m = default, double sp = 0) { var g = new Grid { ColumnDefinitions = new(cols), Margin = m, ColumnSpacing = sp }; Put(g, 0, 0, a); Put(g, 0, 1, b); return g; }
    private static ScrollViewer HScroll(Control c, double h = double.NaN) => new() { Height = h, HorizontalScrollBarVisibility = ScrollVis.Auto, VerticalScrollBarVisibility = ScrollVis.Disabled, Content = c };
    private static void Put(Grid g, int r, int c, Control ctrl) { Grid.SetRow(ctrl, r); Grid.SetColumn(ctrl, c); g.Children.Add(ctrl); }
    private static void SyncModal(ModalRef m, string t, string err, bool vis) { m.Card.Title = t; m.Err.Text = err; m.ErrBox.IsVisible = err.Length > 0; m.Card.IsVisible = vis; }
    private static void SyncSec(Sec s, string lbl, bool own, bool on, bool any, bool en, Control grid)
    {
        s.Lbl.Text = lbl; s.Tog.Content = on ? (en ? "Yes" : "Có") : (en ? "No" : "Không");
        s.Tog.IsEnabled = own; s.Tog.Opacity = own ? 1.0 : 0.55; s.Tog.Background = on ? PriBg : SecBg;
        SetBtn(s.Add, own); SetBtn(s.Del, own && any); s.Host.Content = grid;
    }
    private static void SetBtn(Button b, bool en) { b.IsEnabled = en; b.Opacity = en ? 1.0 : 0.45; }
    private static string Fmt(double? v, string f) => v is double x ? x.ToString(f, Inv) : "—";
}
