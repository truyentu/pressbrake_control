using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using HA = Avalonia.Layout.HorizontalAlignment;
using VA = Avalonia.Layout.VerticalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Sky = Pressbrake.Hmi.Avalonia.Features.Preferences.Pb11SkyUi;
using Bld = Pressbrake.Hmi.Avalonia.Features.Preferences.Pb11PreferencesPagesBuilder;

namespace Pressbrake.Hmi.Avalonia.Features.Preferences;

/// <summary>
/// Vertical Strangler screen module for approved PB11-P5 and PB11-P6 customization baselines.
/// </summary>
public sealed class Pb11CustomizationScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb11CustomizationScreenModule());

    public string ScreenId => "PB11-P5";
    public IReadOnlyList<string> AdditionalScreenIds => ["PB11-P6"];
    public Type ViewModelType => typeof(Pb11CustomizationViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb11CustomizationView((Pb11CustomizationViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 CybTouch Sky-Blue surface for PB11-P5 (Bend List columns)
/// and PB11-P6 (Numerical button sets) with shared dirty buffer and confirmation modals.
/// </summary>
public sealed class Pb11CustomizationSurfaceView : UserControl
{
    private readonly Pb11CustomizationViewModel _vm;
    private readonly DynamicScopeBinder _scopeBinder;
    private readonly IndustrialShellChromeView _chrome;
    private readonly TextBlock _title, _prov, _anchors, _receipt, _clockFooter, _notice;
    private readonly TextBlock _p5SelHdr, _p5AvailHdr, _p6SelHdr, _p6AvailHdr, _confirmPrompt, _dirtyPrompt;
    private readonly TextBox _p5NameBox, _p6NameBox;
    private readonly ListBox _p5SelList, _p5AvailList, _p6SelList, _p6AvailList;
    private readonly StackPanel _viewsPanel, _setsPanel, _p5Panel, _p6Panel;
    private readonly WrapPanel _previewStrip;
    private readonly Button _cleanBtn, _applyBtn, _cancelBtn, _factoryBtn;
    private readonly Button _ticketConfirmBtn, _ticketCancelBtn, _dirtyApplyBtn, _dirtyRevertBtn, _dirtyStayBtn;
    private readonly IndustrialModalCard _confirmCard, _dirtyCard;
    private readonly Border _confirmModal, _dirtyModal;
    private bool _subscribed, _syncing;

    public Pb11CustomizationSurfaceView(Pb11CustomizationViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _scopeBinder = new DynamicScopeBinder(this, facadeOwner);

        _chrome = Sky.CreateChrome(_vm.Shell, _scopeBinder.CurrentScope, "Pb11Cust",
            () => _vm.NextPage(), () => _vm.PreviousPage(), () => _vm.TapStatusZone(),
            () => _vm.HoldStatusZone(), () => _vm.ExitToMenu());
        foreach (var b in new[] { _chrome.NextButton, _chrome.PrevButton, _chrome.StatusButton, _chrome.MenuButton }) Reg(b);

        var font = new FontFamily(Pal.DefaultFontFamily);
        _title = Reg(Sky.Text(null, "Pb11Cust_TitleText", font, 26, Pal.BodyInkBrush));
        _prov = Reg(Sky.Text(null, "Pb11Cust_ProvenanceText", font, 13, Pal.ContextInkBrush, HA.Right, new(0, 0, 48, 0)));
        var header = Sky.RowGrid("*,Auto", 12, new(0, 0, 0, 8), _title, _prov);

        _viewsPanel = Reg(new StackPanel { Name = "Pb11Cust_P5ViewsPanel", Spacing = 2 });
        _setsPanel = Reg(new StackPanel { Name = "Pb11Cust_P6SetsPanel", Spacing = 2 });
        _previewStrip = Reg(new WrapPanel { Name = "Pb11Cust_PreviewStripPanel" });
        _anchors = Reg(Sky.Text(null, "Pb11Cust_AnchorsText", font, 13, Pal.ClockInkBrush));
        _receipt = Reg(Sky.Text(null, "Pb11Cust_PreviewReceiptText", font, 13, Pal.SkyPrimaryBtnTealBrush));

        _p5NameBox = Reg(Sky.TextBox(null, "Pb11Cust_P5NameBox", 170, () => _syncing, v => _vm.NameInput = v, "Name..."));
        _p6NameBox = Reg(Sky.TextBox(null, "Pb11Cust_P6NameBox", 150, () => _syncing, v => _vm.NameInput = v, "Name..."));
        _p5SelList = MakeList("Pb11Cust_P5SelectedList", 350, 320, v => _vm.SelectSelectedColumn(v));
        _p5AvailList = MakeList("Pb11Cust_P5AvailableList", 350, 320, v => _vm.SelectAvailableColumn(v));
        _p6SelList = MakeList("Pb11Cust_P6SelectedList", 350, 198, v => _vm.SelectSelectedShortcut(v));
        _p6AvailList = MakeList("Pb11Cust_P6AvailableList", 350, 198, v => _vm.SelectAvailableShortcut(v));

        (_p5SelHdr, var p5SelFrame) = Bld.FramedList(font, _p5SelList);
        (_p5AvailHdr, var p5AvailFrame) = Bld.FramedList(font, _p5AvailList);
        (_p6SelHdr, var p6SelFrame) = Bld.FramedList(font, _p6SelList);
        (_p6AvailHdr, var p6AvailFrame) = Bld.FramedList(font, _p6AvailList);

        _p5Panel = BuildP5Panel(p5SelFrame, p5AvailFrame);
        _p6Panel = BuildP6Panel(p6SelFrame, p6AvailFrame);

        _cancelBtn = Reg(Sky.ActionBtn(null, "Pb11Cust_CancelBtn", "CANCEL", false, _vm.CancelChanges));
        _applyBtn = Reg(Sky.ActionBtn(null, "Pb11Cust_ApplyBtn", "APPLY", true, () => _vm.ApplyChanges()));
        _factoryBtn = Reg(Sky.ActionBtn(null, "Pb11_FactoryRestoreBtn", "Factory", false, () => _vm.RequestFactoryRestore()));
        _notice = Reg(Sky.Text(null, "Pb11Cust_NoticeText", font, 13, Pal.ErrorInkBrush));
        _notice.FontWeight = FontWeight.SemiBold;
        _clockFooter = Reg(Sky.Text(null, "Pb11Cust_ClockFooterText", font, 13, Pal.ClockInkBrush, HA.Right));
        var bottomBar = Sky.RowGrid("Auto,Auto,Auto,*,Auto", 10, new(0, 8, 0, 0),
            _cancelBtn, _applyBtn, _factoryBtn, _notice, _clockFooter);

        var workLayout = Sky.FrameGrid(header, new Grid { Children = { _p5Panel, _p6Panel } }, bottomBar);
        (var bodyCanvas, var cleanBtn) = Sky.BuildSkyWorkspace(
            workLayout, new(34, 14, 34, 12), "Pb11Cust_CleanScreenBtn", null, () => _vm.StartScreenCleaning());
        _cleanBtn = Reg(cleanBtn);
        _chrome.BodyHost.Content = bodyCanvas;

        _ticketConfirmBtn = ModalBtn("Pb11Cust_TicketConfirmBtn", "Confirm", ActionButtonKind.Confirm, () => _vm.ConfirmTicket());
        _ticketCancelBtn = ModalBtn("Pb11Cust_TicketCancelBtn", "Cancel", ActionButtonKind.Cancel, _vm.CancelTicket);
        _confirmModal = Reg(Sky.Modal(null, "Pb11Cust_ConfirmModal", "Confirm", _vm.CancelTicket, out _confirmCard, out _confirmPrompt, _ticketConfirmBtn, _ticketCancelBtn));

        _dirtyApplyBtn = ModalBtn("Pb11Cust_DirtyApplyBtn", "Apply", ActionButtonKind.Confirm, () => _vm.DirtyGuardApplyAndProceed());
        _dirtyRevertBtn = ModalBtn("Pb11Cust_DirtyRevertBtn", "Cancel", ActionButtonKind.Cancel, () => _vm.DirtyGuardCancelAndProceed());
        _dirtyStayBtn = ModalBtn("Pb11Cust_DirtyStayBtn", "Stay", ActionButtonKind.Primary, _vm.DismissDirtyGuard);
        _dirtyModal = Reg(Sky.Modal(null, "Pb11Cust_DirtyGuardModal", "Uncommitted", _vm.DismissDirtyGuard, out _dirtyCard, out _dirtyPrompt, _dirtyApplyBtn, _dirtyRevertBtn, _dirtyStayBtn));

        _chrome.OverlayHost.Children.Add(_confirmModal); _chrome.OverlayHost.Children.Add(_dirtyModal);
        Content = _chrome;

        KeyDown += OnSurfaceKeyDown;
        AttachedToVisualTree += (_, _) => { if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; } };
        Refresh();
    }

    public Pb11CustomizationViewModel ViewModel => _vm;
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        _syncing = true;
        try
        {
            var loc = _vm.Shell.Localizer; bool isEn = loc.CurrentLanguage == "EN", isP5 = _vm.PageId == "PB11-P5";
            _chrome.Refresh(_vm.Shell);
            Sky.SyncChromeNames(_chrome, _cleanBtn, loc);
            var dynScope = _scopeBinder.RebuildScope();

            _title.Text = loc[isP5 ? "pb11.p5" : "pb11.p6"]; _prov.Text = _vm.ProvenanceBannerText;
            _clockFooter.Text = _vm.ClockDisplayText; _applyBtn.Content = loc["pb08.apply"];
            _cancelBtn.Content = loc["kp.cancel"]; _factoryBtn.Content = isEn ? "Factory" : "Khôi phục mặc định";
            _chrome.PrevButton.IsVisible = _vm.IsPreviousVisible; _chrome.NextButton.IsVisible = _vm.IsNextVisible;
            _p5Panel.IsVisible = isP5; _p6Panel.IsVisible = !isP5;
            if (_p5NameBox.Text != _vm.NameInput) _p5NameBox.Text = _vm.NameInput;
            if (_p6NameBox.Text != _vm.NameInput) _p6NameBox.Text = _vm.NameInput;

            _p5SelHdr.Text = isEn ? $"Selected columns · {_vm.SelectedColumns.Count}/12" : $"Các cột đã chọn · {_vm.SelectedColumns.Count}/12";
            _p5AvailHdr.Text = isEn ? "Available columns" : "Các cột có thể thêm";
            _p6SelHdr.Text = isEn ? $"Selected buttons · {_vm.SelectedShortcuts.Count}/6" : $"Các nút đã chọn · {_vm.SelectedShortcuts.Count}/6";
            _p6AvailHdr.Text = isEn ? "Available items" : "Các mục có thể thêm";

            _viewsPanel.Children.Clear();
            foreach (var v in _vm.BufferViews)
            {
                string vid = v.ViewId;
                Bld.AddSelectorItem(dynScope, _viewsPanel, $"Pb11Cust_ViewBtn_{vid}", v.IsDefault ? $"★ {v.Name}" : v.Name, vid == _vm.SelectedViewId, () => _vm.SelectColumnView(vid));
            }
            SyncList(_p5SelList, _vm.SelectedColumns, _vm.SelectedColumnItem);
            SyncList(_p5AvailList, _vm.AvailableColumns, _vm.AvailableColumnItem);

            _setsPanel.Children.Clear();
            foreach (var st in _vm.BufferShortcutSets)
            {
                string sid = st.SetId;
                Bld.AddSelectorItem(dynScope, _setsPanel, $"Pb11Cust_SetBtn_{sid}", st.IsDefault ? $"★ {st.Name}" : st.Name, sid == _vm.SelectedSetId, () => _vm.SelectShortcutSet(sid));
            }
            _anchors.Text = $"Anchors: {string.Join(" | ", _vm.ImmutableAnchors)}";
            SyncList(_p6SelList, _vm.SelectedShortcuts, _vm.SelectedShortcutItem);
            SyncList(_p6AvailList, _vm.AvailableShortcuts, _vm.AvailableShortcutItem);

            _previewStrip.Children.Clear();
            foreach (string item in _vm.PreviewStripItems)
            {
                string it = item; bool anchor = _vm.ImmutableAnchors.Contains(it, StringComparer.Ordinal);
                var b = Sky.TileBtn(dynScope, $"Pb11Cust_PreviewBtn_{it}", anchor ? $"[{it}]" : it, 13, new(12, 8),
                    () => _vm.TapPreviewStripItem(it), bg: anchor ? Pal.SkyHeaderTealBrush : Pal.SkySecondaryBtnBrush);
                b.Margin = new(0, 0, 6, 4); _previewStrip.Children.Add(b);
            }

            _receipt.Text = _vm.LastPreviewReceipt ?? string.Empty;
            _notice.Text = _vm.LastErrorCode ?? _vm.LastGateNoticeCode ?? string.Empty;
            _notice.Foreground = _vm.LastErrorCode is not null ? Pal.ErrorInkBrush : Pal.ClockInkBrush;

            _confirmCard.Title = isEn ? "Confirm action" : "Xác nhận thao tác";
            _confirmPrompt.Text = _vm.ActiveTicket is { } tk ? $"{tk.Kind} · {tk.TargetId}" : string.Empty;
            _ticketConfirmBtn.Content = loc["kp.confirm"]; _ticketCancelBtn.Content = loc["kp.cancel"];
            _confirmModal.IsVisible = _vm.ActiveTicket is not null;

            _dirtyCard.Title = isEn ? "Uncommitted customization" : "Cấu hình chưa áp dụng";
            _dirtyPrompt.Text = isEn ? "Apply or discard buffered P5/P6 changes before leaving?" : "Áp dụng hoặc hủy thay đổi bản nháp P5/P6 trước khi rời đi?";
            _dirtyApplyBtn.Content = loc["pb08.apply"]; _dirtyRevertBtn.Content = loc["kp.cancel"];
            _dirtyStayBtn.Content = isEn ? "Stay" : "Ở lại"; _dirtyModal.IsVisible = _vm.IsDirtyGuardOpen;
        }
        finally { _syncing = false; }
    }

    private StackPanel BuildP5Panel(Border selFrame, Border availFrame)
    {
        var p = Sky.VStack(12,
            BuildSelectorRow(_viewsPanel, 220, 96, _p5NameBox, "Pb11Cust_P5", "Pb11_OverwriteViewBtn",
                () => _vm.AddColumnView(), () => _vm.RequestRemoveColumnView(), () => _vm.RenameColumnView(),
                () => _vm.OverwriteColumnView(), () => _vm.SetDefaultColumnView()),
            BuildDualRow(selFrame, availFrame, "Pb11Cust_P5", () => _vm.RequestResetColumnView(),
                () => _vm.MoveColumnUp(), () => _vm.MoveColumnDown(),
                () => _vm.AddColumnToSelected(), () => _vm.RemoveColumnFromSelected()));
        p.Name = "Pb11Cust_P5Panel";
        return Reg(p);
    }

    private StackPanel BuildP6Panel(Border selFrame, Border availFrame)
    {
        var ctxRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (string g in Pb11CustomizationViewModel.ContextGroups)
        {
            string cg = g; bool ed = cg == "NUMERICAL";
            var b = Reg(new Button
            {
                Name = $"Pb11Cust_Ctx_{cg}", Theme = IndustrialControlThemes.FlatButton,
                Background = ed ? Pal.SkyHeaderTealBrush : Sky.SkyCardFill, Foreground = ed ? Pal.WhiteBrush : Pal.BodyInkBrush,
                BorderBrush = Pal.SkyPanelBorderBrush, BorderThickness = new(1), CornerRadius = new(2),
                Padding = new(12, 5), FontSize = 13, Opacity = ed ? 1.0 : 0.55,
                Content = ed ? "NUMERICAL" : $"{cg} (DEFERRED)",
            });
            b.Click += (_, _) => _vm.SelectContextGroup(cg);
            ctxRow.Children.Add(b);
        }

        var p = Sky.VStack(6, ctxRow,
            BuildSelectorRow(_setsPanel, 210, 84, _p6NameBox, "Pb11Cust_P6", "Pb11_OverwriteSetBtn",
                () => _vm.AddShortcutSet(), () => _vm.RequestRemoveShortcutSet(), () => _vm.RenameShortcutSet(),
                () => _vm.OverwriteShortcutSet(), () => _vm.SetDefaultShortcutSet()),
            BuildDualRow(selFrame, availFrame, "Pb11Cust_P6", () => _vm.RequestResetShortcutSet(),
                () => _vm.MoveShortcutUp(), () => _vm.MoveShortcutDown(),
                () => _vm.AddShortcutToSelected(), () => _vm.RemoveShortcutFromSelected()),
            Sky.RowGrid("Auto,*", 14, default, _anchors, _receipt), _previewStrip);
        p.Name = "Pb11Cust_P6Panel";
        return Reg(p);
    }

    private StackPanel BuildSelectorRow(
        Control listPanel, double w, double h, TextBox nameBox, string pfx, string ovName,
        Action onAdd, Action onRem, Action onRen, Action onOv, Action onDef)
    {
        var row = Sky.HStack(10,
            Sky.VStack(4, Sym($"{pfx}AddBtn", "+", onAdd), Sym($"{pfx}RemoveBtn", "−", onRem)),
            Bld.SelectorFrame(listPanel, w, h),
            Sky.HStack(8, nameBox, Chip($"{pfx}RenameBtn", "Rename", onRen),
                Chip(ovName, "Overwrite", onOv), Chip($"{pfx}SetDefaultBtn", "Default", onDef)));
        row.VerticalAlignment = VA.Center;
        return row;
    }

    private StackPanel BuildDualRow(
        Border selFrame, Border availFrame, string pfx,
        Action onRst, Action onUp, Action onDn, Action onLt, Action onRt)
    {
        var left = Sky.VStack(8, Chip($"{pfx}ResetBtn", "↶ Reset", onRst),
            Sym($"{pfx}MoveUpBtn", "▲", onUp), Sym($"{pfx}MoveDownBtn", "▼", onDn));
        var mid = Sky.VStack(14, Sym($"{pfx}MoveLeftBtn", "◀", onLt), Sym($"{pfx}MoveRightBtn", "▶", onRt));
        mid.VerticalAlignment = VA.Center;
        return Sky.HStack(12, left, selFrame, mid, availFrame);
    }

    private ListBox MakeList(string name, double w, double h, Action<string?> onSel)
    {
        var lb = Reg(new ListBox
        { Name = name, Width = w, Height = h, Background = Brushes.Transparent, Foreground = Pal.BodyInkBrush, BorderThickness = new(0), FontSize = 14 });
        lb.SelectionChanged += (_, _) => { if (!_syncing) onSel(lb.SelectedItem as string); };
        return lb;
    }

    private static void SyncList(ListBox lb, IReadOnlyList<string> items, string? sel)
    { lb.ItemsSource = items.ToArray(); lb.SelectedItem = sel; }

    private Button ModalBtn(string name, string text, ActionButtonKind kind, Action tap) =>
        Reg(IndustrialModalCard.CreateActionButton(text, kind, name, null, tap));

    private Button Chip(string name, string text, Action tap) => Reg(Sky.TileBtn(null, name, text, 13, new(12, 7), tap));
    private Button Sym(string name, string glyph, Action tap) => Reg(Sky.TileBtn(null, name, glyph, 17, default, tap, 42, 36));
    private T Reg<T>(T control) where T : Control => _scopeBinder.RegisterStatic(control);

    private void OnSurfaceKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Escape) return;
        if (_vm.ActiveTicket is not null) { _vm.CancelTicket(); e.Handled = true; }
        else if (_vm.IsDirtyGuardOpen) { _vm.DismissDirtyGuard(); e.Handled = true; }
    }
}
