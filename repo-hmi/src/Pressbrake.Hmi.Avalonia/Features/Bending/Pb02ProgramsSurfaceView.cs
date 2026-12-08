using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using ABK = Pressbrake.Hmi.Avalonia.DesignSystem.Controls.ActionButtonKind;
using Card = Pressbrake.Hmi.Avalonia.DesignSystem.Controls.IndustrialModalCard;
using Dsb = Pressbrake.Hmi.Avalonia.Shell.Chrome.DynamicScopeBinder;
using FW = Avalonia.Media.FontWeight;
using HA = Avalonia.Layout.HorizontalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Themes = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialControlThemes;
using VA = Avalonia.Layout.VerticalAlignment;

namespace Pressbrake.Hmi.Avalonia.Features.Bending;

public sealed class Pb02ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb02ScreenModule());

    public string ScreenId => "PB02";
    public Type ViewModelType => typeof(Pb02ProgramsViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb02ProgramsView((Pb02ProgramsViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 PB02-B02 Programs &amp; File Management explorer.</summary>
public sealed class Pb02ProgramsSurfaceView : UserControl
{
    private static readonly IFormatProvider Inv = CultureInfo.InvariantCulture;
    private readonly Pb02ProgramsViewModel _vm;
    private readonly Dsb _binder;
    private readonly ExplorerTopBottomFrameView _frame = new();
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _title, _status, _destPane, _folder, _count, _inspHdr, _inspName, _inspProf, _inspSteps, _inspMat, _inspState, _summary, _dirtyMsg;
    private readonly Button _volNc, _volUsb, _volNet, _sortAz, _sortZa, _selAll, _oemTrash, _delEmpty, _loadBtn, _newBtn, _dSave, _dDisc, _dCan;
    private readonly StackPanel _entries, _fileMgr;
    private readonly Border _dirtyModal;
    private readonly Card _dirtyCard;
    private bool _sub;

    public Pb02ProgramsSurfaceView(Pb02ProgramsViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _binder = new Dsb(this, facadeOwner);

        var ink = Pal.BodyInkBrush; var ctx = Pal.ContextInkBrush; var wh = Pal.WhiteBrush;
        _title = Reg(Txt("Pb02TitleText", 26, ink, FW.SemiBold, HA.Center));
        _status = Reg(Txt("Pb02StatusText", 13, Pal.ErrorInkBrush, FW.SemiBold, HA.Right, 260));
        _destPane = Reg(Txt("FileMgrDestPaneText", 12, Pal.SkyPrimaryBtnTealBrush, FW.SemiBold, wrap: true));
        _folder = Txt(null, 15, wh, FW.SemiBold, maxW: 164);
        _count = Txt(null, 13, ctx, a: HA.Right);
        _inspHdr = Txt(null, 12, ctx, FW.SemiBold);
        _inspName = Txt(null, 19, ink, FW.Bold, wrap: true);
        _inspProf = Txt(null, 14, ink); _inspSteps = Txt(null, 14, ink);
        _inspMat = Txt(null, 14, ink, wrap: true); _inspState = Txt(null, 13, ctx, wrap: true);
        _summary = Txt(null, 13, ctx, maxW: 680);

        var lkBg = Pal.OptionLockedBackgroundBrush; var cnBg = Pal.CancelButtonBackgroundBrush; var cnFg = Pal.CancelButtonInkBrush; var tlBg = Pal.BottomTileTealBrush;
        _volNc = RBtn("VolNcBtn", "NC", Pal.RailTealBrush, wh, 56, 32, () => _vm.SelectVolume("NC"), 13);
        _volUsb = RBtn("VolUsbBtn", "USB", lkBg, ink, 56, 32, () => _vm.SelectVolume("USB"), 13);
        _volNet = RBtn("VolNetBtn", "NET", lkBg, ink, 56, 32, () => _vm.SelectVolume("NETWORK"), 13);
        _oemTrash = RBtn("OemTrashM30Button", "🗑", lkBg, Pal.OptionLockedInkBrush, 38, 34, _vm.TapOemTreeTrashM30, 16);
        _oemTrash.IsEnabled = false; _oemTrash.Opacity = 0.4;
        _delEmpty = RBtn("DeleteEmptyFolderButton", "Del", tlBg, wh, null, 34, () => _vm.DeleteEmptyFolder(_vm.CurrentFolderId), 12);
        _sortAz = RBtn("SortAzButton", "A→Z", tlBg, wh, null, 30, () => _vm.SetSortOrder(true), 12);
        _sortZa = RBtn("SortZaButton", "Z→A", tlBg, wh, null, 30, () => _vm.SetSortOrder(false), 12);
        _selAll = RBtn("SelectAllVisibleButton", "ALL", cnBg, cnFg, null, 30, _vm.SelectAllVisible, 12);

        _entries = Reg(new StackPanel { Name = "CatalogEntriesPanel", Spacing = 2 });
        _fileMgr = Reg(new StackPanel
        {
            Name = "FileManagementPanel", Spacing = 8, Margin = new(0, 12, 0, 0),
            Children =
            {
                new Border { Height = 1, Background = Pal.TableDividerBorderBrush },
                _destPane,
                HRow(6,
                    RBtn("PreviewTransferBtn", "PREVIEW", Pal.OptionTealBrush, wh, null, 32, () => _vm.PreviewTransfer(), 12),
                    RBtn("CommitTransferBtn", "COMMIT", Pal.ConfirmButtonBackgroundBrush, Pal.ConfirmButtonInkBrush, null, 32, () => _vm.CommitTransfer(), 12),
                    RBtn("CancelTransferBtn", "CANCEL", cnBg, cnFg, null, 32, _vm.CancelTransferPreview, 12)),
            },
        });

        _newBtn = Btn(null, "New", cnBg, cnFg, null, 42, () => _vm.NewNumericalPart(), 15);
        _loadBtn = RBtn("LoadSelectedPartButton", "Load", Pal.SkyPrimaryBtnTealBrush, wh, null, 42, () => _vm.LoadSelectedPart(), 15);

        _dirtyMsg = Card.CreateContextLine();
        _dSave = Reg(Card.CreateActionButton("Save", ABK.Confirm, "Pb02DirtySaveBtn", null, () => _ = _vm.DirtyGuardSaveAndLoadAsync()));
        _dDisc = Reg(Card.CreateActionButton("Discard", ABK.Primary, "Pb02DirtyDiscardBtn", null, () => _vm.DirtyGuardDiscardAndLoad()));
        _dCan = Reg(Card.CreateActionButton("Cancel", ABK.Cancel, "Pb02DirtyCancelBtn", null, _vm.DirtyGuardCancel));
        _dirtyCard = new Card(offsetForShellChrome: false, onClose: _vm.DirtyGuardCancel)
        {
            Width = Width, Height = Height,
            BodyContent = new StackPanel { Children = { _dirtyMsg, Card.CreateButtonRow(_dSave, _dDisc, _dCan) } },
        };
        _dirtyCard.Veil.Width = Width; _dirtyCard.Veil.Height = Height;
        _dirtyModal = Reg(new Border { Name = "Pb02DirtyGuardModal", IsVisible = false, Child = _dirtyCard });
        _frame.OverlayHost.Children.Add(_dirtyModal);

        _frame.BodyHost.Content = BuildBody(tlBg, cnBg, cnFg);
        Content = _frame;
        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnChanged; _sub = false; } };
        Refresh();
    }

    public Pb02ProgramsViewModel ViewModel => _vm;

    private Grid BuildBody(IBrush tlBg, IBrush cnBg, IBrush cnFg)
    {
        var cancel = RBtn("Pb02_CancelBack", "×", cnBg, cnFg, 40, 38, () => _vm.CancelAndReturn(), 22);
        var hdr = new Grid { ColumnDefinitions = new("Auto,*,Auto"), Height = 48, Margin = new(0, 0, 0, 6) };
        PutC(hdr, HRow(8,
            Btn(null, "↗", tlBg, Pal.WhiteBrush, 42, 38, () => _vm.OpenFileManagement("EXPORT", "NC", _vm.CurrentFolderId, "USB", "USB_PARTS"), 18),
            Btn(null, "↘", tlBg, Pal.WhiteBrush, 42, 38, () => _vm.OpenFileManagement("IMPORT", "USB", "USB_PARTS", "NC", "PARTS_MAIN"), 18),
            Btn(null, "↔", tlBg, Pal.WhiteBrush, 42, 38, OpenMoveMode, 18)), 0);
        PutC(hdr, _title, 1); PutC(hdr, HRow(10, _status, cancel), 2);

        var bRow = new Grid { ColumnDefinitions = new("*,Auto,Auto"), ColumnSpacing = 10 };
        PutC(bRow, _summary, 0); PutC(bRow, _newBtn, 1); PutC(bRow, _loadBtn, 2);
        var bCard = Pane(bRow); bCard.CornerRadius = new(3); bCard.Padding = new(14, 10); bCard.Margin = new(0, 8, 0, 0);

        var layout = new Grid { RowDefinitions = new("Auto,*,Auto"), Margin = new(12, 8) };
        PutR(layout, hdr, 0); PutR(layout, Pane(BuildExplorer()), 1); PutR(layout, bCard, 2);
        return layout;
    }

    private Grid BuildExplorer()
    {
        var div = Pal.TableDividerBorderBrush; var cv = Pal.ExplorerCanvasBrush; var ctx = Pal.ContextInkBrush;
        var left = new Grid { RowDefinitions = new("Auto,Auto,*,Auto"), Margin = new(10) };
        PutR(left, Txt(null, 12, ctx, FW.SemiBold, text: "NC · USB · NET"), 0);
        var vols = HRow(6, _volNc, _volUsb, _volNet); vols.Margin = new(0, 6, 0, 10);
        PutR(left, vols, 1);
        PutR(left, new Border
        {
            Background = Pal.MenuRowTealBrush, CornerRadius = new(3), Padding = new(10, 8), VerticalAlignment = VA.Top,
            Child = HRow(8, new IndustrialSvgIcon(IndustrialSvgIcons.Material, Pal.WhiteBrush, 18, 13), _folder),
        }, 2);
        var star = new Border { Width = 38, Height = 34, Background = Pal.OptionLockedBackgroundBrush, CornerRadius = new(3), Child = Txt(null, 15, Pal.OptionLockedInkBrush, a: HA.Center, text: "★") };
        PutR(left, new StackPanel { Spacing = 6, Children = { _delEmpty, HRow(6, _oemTrash, star) } }, 3);

        var tblHdr = new Grid { ColumnDefinitions = new("*,96,60,84"), Margin = new(12, 0) };
        string[] hdrs = ["Program / Chương trình", "Profile", "Steps", "Rev"];
        for (int i = 0; i < hdrs.Length; i++) PutC(tblHdr, Txt(null, 13, ctx, FW.SemiBold, text: hdrs[i]), i);

        var foot = new Grid { ColumnDefinitions = new("Auto,Auto,Auto,*,Auto"), ColumnSpacing = 6, Margin = new(8, 0) };
        PutC(foot, _sortAz, 0); PutC(foot, _sortZa, 1); PutC(foot, _selAll, 2); PutC(foot, _count, 4);

        var center = new Grid { RowDefinitions = new("36,*,44") };
        PutR(center, Bar(36, cv, div, new(0, 0, 0, 1), tblHdr), 0);
        PutR(center, Scroll(_entries, 4), 1);
        PutR(center, Bar(44, cv, div, new(0, 1, 0, 0), foot), 2);

        var insp = new StackPanel { Spacing = 6, Children = { _inspHdr, _inspName, _inspProf, _inspSteps, _inspMat, _inspState, _fileMgr } };
        var right = new Border { BorderBrush = div, BorderThickness = new(1, 0, 0, 0), Padding = new(14, 12), Child = Scroll(insp, 0) };

        var cols = new Grid { ColumnDefinitions = new("210,*,290") };
        PutC(cols, new Border { BorderBrush = div, BorderThickness = new(0, 0, 1, 0), Child = left }, 0);
        PutC(cols, center, 1); PutC(cols, right, 2);
        return cols;
    }

    private void OpenMoveMode()
    {
        var other = _vm.Shell.Catalog.GetFolders("NC").FirstOrDefault(f => f.FolderId != _vm.CurrentFolderId);
        _vm.OpenFileManagement("MOVE", "NC", _vm.CurrentFolderId, "NC", other?.FolderId ?? "PARTS_MAIN");
    }

    private void OnChanged(object? s, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        var scope = _binder.RebuildScope();
        var loc = _vm.Shell.Localizer;
        bool en = loc.CurrentLanguage == "EN";

        var vol = _vm.CurrentVolumeId; var fld = _vm.CurrentFolderId;
        _frame.TopLeftText.Text = en ? "SIMULATION · PROGRAM CATALOG" : "MÔ PHỎNG · THƯ VIỆN CHƯƠNG TRÌNH";
        _frame.TopRightText.Text = $"{vol} / {fld}";
        _frame.RefreshStatusFooter(_vm.Shell);

        _title.Text = $"{loc["pb02.title"]} [{vol}/{fld}]";
        _folder.Text = fld; _inspHdr.Text = en ? "SELECTED PROGRAM" : "CHƯƠNG TRÌNH ĐANG CHỌN";
        _sortAz.Content = loc["pb02.sort_az"]; _sortZa.Content = loc["pb02.sort_za"];
        _selAll.Content = en ? "Select All" : "Chọn tất cả"; _delEmpty.Content = loc["pb02.del_empty"];
        _loadBtn.Content = loc["pm.load"]; _newBtn.Content = loc["pm.new"];
        _status.Text = _vm.LastErrorCode ?? _vm.LastTransferStatus ?? "";

        StyleVol(_volNc, vol == "NC"); StyleVol(_volUsb, vol == "USB"); StyleVol(_volNet, vol == "NETWORK");

        _fileMgr.IsVisible = _vm.IsFileManagementOpen;
        _destPane.Text = _vm.IsFileManagementOpen
            ? $"{_vm.TransferMode}: {vol}/{fld} -> {_vm.DestVolumeId}/{_vm.DestFolderId} ({_vm.ActiveTransferTicket?.Rows.Count ?? 0})"
            : "";

        _dirtyCard.Title = en ? "Unsaved part" : "Chương trình chưa lưu";
        _dirtyMsg.Text = en ? "Save or discard changes?" : "Lưu hoặc bỏ thay đổi?";
        _dSave.Content = loc["kp.save"]; _dDisc.Content = loc["pb01.discard"]; _dCan.Content = loc["kp.cancel"];
        _dirtyModal.IsVisible = _vm.IsDirtyGuardOpen;

        var selIds = _vm.SelectedEntryIds;
        var entries = _vm.VisibleEntries; _entries.Children.Clear();
        ProgramCatalogEntry? sel0 = null;
        foreach (var e in entries)
        {
            string id = e.EntryId; bool sel = selIds.Contains(id);
            if (sel && sel0 is null) sel0 = e;
            var btn = BuildRow(e, sel, en); btn.Click += (_, _) => _vm.SelectEntry(id);
            _entries.Children.Add(Dsb.RegisterDynamic(scope, btn));
        }

        _count.Text = $"{selIds.Count}/{entries.Count}";
        _summary.Text = $"PB02 · {vol}/{fld} · {selIds.Count} {(en ? "selected" : "đang chọn")}";
        RefreshInspector(sel0, en);
    }

    private Button BuildRow(ProgramCatalogEntry e, bool sel, bool en)
    {
        IBrush ink = sel ? Pal.WhiteBrush : e.IsDxfDraft ? Pal.OptionLockedInkBrush : Pal.BodyInkBrush;
        var row = new Grid { ColumnDefinitions = new("*,96,60,84"), Margin = new(8, 0) };
        string sub = _vm.Shell.WorkingPart?.PartId == e.PartId ? (en ? "Working" : "Đang làm việc") : e.IsDxfDraft ? "DXF" : e.Provenance;
        var col0 = new StackPanel { VerticalAlignment = VA.Center, Children = { Txt(null, 15, ink, FW.SemiBold, maxW: 420, text: e.Name), Txt(null, 11, sel ? Pal.BarInkBrush : Pal.ContextInkBrush, maxW: 420, text: sub) } };
        PutC(row, col0, 0);
        PutC(row, Txt(null, 13, ink, text: e.ProfileCode == "Y" ? "Y" : "Y1–Y2"), 1);
        PutC(row, Txt(null, 13, ink, text: e.IsDxfDraft ? "—" : e.StepCount.ToString(Inv)), 2);
        PutC(row, Txt(null, 13, ink, text: $"r{e.Revision}"), 3);

        return new Button
        {
            Name = $"EntryBtn_{e.EntryId}", Theme = Themes.FlatButton, HorizontalAlignment = HA.Stretch, HorizontalContentAlignment = HA.Stretch,
            Height = 46, Background = sel ? Pal.MenuRowTealBrush : Pal.ExplorerPaneBgBrush, BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1), Content = row,
        };
    }

    private void RefreshInspector(ProgramCatalogEntry? e, bool en)
    {
        if (e is null) { _inspName.Text = en ? "No selection" : "Chưa chọn"; _inspProf.Text = _inspSteps.Text = _inspMat.Text = _inspState.Text = ""; return; }
        _inspName.Text = e.Name;
        _inspProf.Text = $"{(en ? "Profile" : "Cấu hình")}: {(e.ProfileCode == "Y" ? "Y" : "Y1–Y2")}";
        _inspSteps.Text = $"{(en ? "Bends" : "Bước")}: {(e.IsDxfDraft ? "—" : e.StepCount.ToString(Inv))}";
        var s = e.Snapshot;
        string mat = s is not null ? $"{_vm.Shell.Materials.GetMaterial(s.MaterialId)?.Name ?? s.MaterialId} · {s.ThicknessMm.ToString("0.00", Inv)} mm" : "—";
        _inspMat.Text = $"{(en ? "Material" : "Vật liệu")}: {mat}";
        _inspState.Text = $"{e.Provenance} · r{e.Revision}";
    }

    private T Reg<T>(T c) where T : Control => _binder.RegisterStatic(c);
    private Button RBtn(string n, string t, IBrush bg, IBrush fg, double? w, double h, Action click, double fs) => Reg(Btn(n, t, bg, fg, w, h, click, fs));
    private static ScrollViewer Scroll(Control c, double pad) => new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = c, Padding = new(pad) };
    private static Border Bar(double h, IBrush bg, IBrush div, Thickness bt, Control c) => new() { Height = h, Background = bg, BorderBrush = div, BorderThickness = bt, Child = c };
    private static Border Pane(Control c) => new() { Background = Pal.ExplorerPaneBgBrush, BorderBrush = Pal.InputBorderBrush, BorderThickness = new(1), Child = c };
    private static void StyleVol(Button b, bool on) { b.Background = on ? Pal.MenuRowTealBrush : Pal.OptionLockedBackgroundBrush; b.Foreground = on ? Pal.WhiteBrush : Pal.BodyInkBrush; }
    private static void PutC(Grid g, Control c, int col) { Grid.SetColumn(c, col); g.Children.Add(c); }
    private static void PutR(Grid g, Control c, int row) { Grid.SetRow(c, row); g.Children.Add(c); }
    private static StackPanel HRow(double sp, params Control[] items) { var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = sp, VerticalAlignment = VA.Center }; foreach (var i in items) p.Children.Add(i); return p; }

    private TextBlock Txt(string? n, double fs, IBrush fg, FW w = FW.Normal, HA a = HA.Left, double? maxW = null, bool wrap = false, string text = "")
    {
        var tb = new TextBlock { Name = n, Text = text, FontSize = fs, FontWeight = w, Foreground = fg, FontFamily = _font, HorizontalAlignment = a, VerticalAlignment = VA.Center };
        if (maxW.HasValue) { tb.MaxWidth = maxW.Value; tb.TextTrimming = TextTrimming.CharacterEllipsis; }
        if (wrap) tb.TextWrapping = TextWrapping.Wrap;
        return tb;
    }

    private static Button Btn(string? n, string t, IBrush bg, IBrush fg, double? w, double h, Action click, double fs)
    {
        var b = new Button { Name = n, Theme = Themes.TileButton, Background = bg, Foreground = fg, Height = h, FontSize = fs, FontWeight = FW.SemiBold, Padding = new(10, 0), Content = t };
        if (w.HasValue) { b.Width = w.Value; b.Padding = new(0); }
        b.Click += (_, _) => click();
        return b;
    }
}
