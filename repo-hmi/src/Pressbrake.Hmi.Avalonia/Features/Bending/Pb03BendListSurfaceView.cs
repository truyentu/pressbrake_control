using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using FW = Avalonia.Media.FontWeight;
using HA = Avalonia.Layout.HorizontalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using VA = Avalonia.Layout.VerticalAlignment;

namespace Pressbrake.Hmi.Avalonia.Features.Bending;

public sealed class Pb03ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb03ScreenModule());

    public string ScreenId => "PB03";
    public Type ViewModelType => typeof(Pb03BendListViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb03BendListView((Pb03BendListViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 PB03-B03 Bend List surface inside industrial shell chrome.</summary>
public sealed class Pb03BendListSurfaceView : UserControl
{
    private readonly Pb03BendListViewModel _vm;
    private readonly DynamicScopeBinder _binder;
    private readonly IndustrialShellChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _part, _mat, _thick, _title, _ctx, _status;
    private readonly TextBlock _comp, _modalMsg, _modalErr, _listLbl, _numLbl, _undoLbl, _corrLbl, _attrLbl;
    private readonly Button _undoBtn, _confirmBtn, _cancelBtn;
    private readonly ScrollViewer _scrollViewer;
    private readonly StackPanel _viewsPanel, _rowsPanel, _shortcutPanel;
    private readonly Grid _headerGrid = new();
    private readonly Border _mutationModal;
    private readonly IndustrialModalCard _modalCard;
    private bool _sub;

    public Pb03BendListSurfaceView(Pb03BendListViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _binder = new DynamicScopeBinder(this, facadeOwner);

        _chrome = new IndustrialShellChromeView(_vm.Shell)
        {
            OnPbClick = () => _vm.ToggleToNumerical(), OnNextClick = () => _vm.NextOrPreviewInsert(),
            OnPrevClick = () => _vm.PreviousBend(), OnStatusClick = () => _vm.Shell.NavigateTo("PB10"),
            OnMenuClick = () => _vm.Shell.NavigateTo("NAV-MENU"),
        };
        _chrome.PrevButton.IsVisible = true;

        _part = Txt(null, 24, Pal.BodyInkBrush, FW.SemiBold, maxW: 280);
        _mat = Txt(null, 20, Pal.BodyInkBrush, maxW: 200);
        _thick = Txt(null, 20, Pal.BodyInkBrush);
        _title = Reg(Txt("Pb03_TitleText", 15, Pal.BodyInkBrush, FW.SemiBold));
        _ctx = Txt(null, 14, Pal.ContextInkBrush);
        _status = Reg(Txt("Pb03_StatusText", 13, Pal.ErrorInkBrush, FW.SemiBold, maxW: 240));
        _comp = Reg(Txt("Pb03_CompDetailText", 14, Pal.BodyInkBrush, wrap: true));
        _modalErr = Reg(Txt("Pb03_ModalErrorText", 14, Pal.ErrorInkBrush, FW.SemiBold, wrap: true));

        _viewsPanel = Reg(new StackPanel { Name = "Pb03_ViewButtonsPanel", Spacing = 6 });
        _rowsPanel = Reg(new StackPanel { Name = "Pb03_RowsPanel", Spacing = 2 });
        _scrollViewer = Reg(new ScrollViewer { Name = "Pb03_ScrollViewer", HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _rowsPanel });
        _shortcutPanel = Reg(new StackPanel { Name = "Pb03_ShortcutPanel", Orientation = Orientation.Horizontal, Spacing = 8 });

        _listLbl = Txt(null, 13, Pal.AttributesInkBrush, FW.SemiBold, HA.Center);
        _numLbl = Txt(null, 13, Pal.BottomTileInkBrush, FW.SemiBold, HA.Center);
        _undoLbl = Txt(null, 13, Pal.UpTileInkBrush, FW.SemiBold, HA.Center);
        _corrLbl = Txt(null, 13, Pal.BottomTileInkBrush, FW.SemiBold, HA.Center);
        _attrLbl = Txt(null, 13, Pal.AttributesInkBrush, FW.SemiBold, HA.Center);

        var backBtn = Reg(CmdTile("Pb03_BackToCallerBtn", Pal.BottomTileTealBrush, new IndustrialSvgIcon(IndustrialSvgIcons.Angle, Pal.BottomTileInkBrush, 42, 36), _numLbl, () => _vm.ReturnToCaller()));
        _undoBtn = Reg(CmdTile("Pb03_UndoBtn", Pal.UpTileGrayBrush, Txt(null, 28, Pal.UpTileInkBrush, align: HA.Center, text: "↶"), _undoLbl, () => _vm.UndoLastListMutation()));
        var attrBtn = Reg(CmdTile("Pb03_OpenAttributesBtn", Pal.AttributesLimeBrush, new IndustrialSvgIcon(IndustrialSvgIcons.Attributes, Pal.AttributesInkBrush, 42, 42), _attrLbl, () => _vm.OpenBendingAttributes()));

        _modalMsg = IndustrialModalCard.CreateContextLine();
        _confirmBtn = Reg(IndustrialModalCard.CreateActionButton("Confirm", ActionButtonKind.Confirm, "Pb03_MutationConfirmBtn", null, ConfirmMutation));
        _cancelBtn = Reg(IndustrialModalCard.CreateActionButton("Cancel", ActionButtonKind.Cancel, "Pb03_MutationCancelBtn", null, _vm.CancelMutationPreview));
        _modalCard = new IndustrialModalCard(offsetForShellChrome: true, onClose: _vm.CancelMutationPreview)
        {
            BodyContent = new StackPanel { Spacing = 8, Children = { _modalMsg, _modalErr, IndustrialModalCard.CreateButtonRow(_confirmBtn, _cancelBtn) } },
        };
        _mutationModal = Reg(new Border { Name = "Pb03_MutationModal", IsVisible = false, Child = _modalCard });
        _chrome.OverlayHost.Children.Add(_mutationModal);

        var box = new Border { Width = Pal.ContentWidth, Height = Pal.ContentHeight, Background = Pal.CanvasGrayBrush, Child = BuildBody(backBtn, attrBtn) };
        var canvas = new Canvas { Width = Pal.ViewportWidth, Height = Pal.ViewportHeight };
        Canvas.SetLeft(box, Pal.LeftRailWidth); Canvas.SetTop(box, Pal.TopBarHeight);
        canvas.Children.Add(box);
        _chrome.BodyHost.Content = canvas;
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnChanged; _sub = false; } };
        Refresh();
    }

    public Pb03BendListViewModel ViewModel => _vm;

    private Grid BuildBody(Button backBtn, Button attrBtn)
    {
        var div = Pal.TableDividerBorderBrush;
        var topRow = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new(0, 0, 0, 10) };
        PutC(topRow, HRow(14, _part, new IndustrialSvgIcon(IndustrialSvgIcons.Material, Pal.BodyInkBrush, 24, 17), _mat, _thick), 0);
        PutC(topRow, HRow(8, _title, _ctx, _status), 1);

        var leftTools = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                _viewsPanel,
                new Border { Height = 1, Background = div, Margin = new(0, 4) },
                HRow(4, Reg(SmallBtn("Pb03_PreviewInsertBtn", "+", () => _vm.PreviewInsertAfterSelected())), Reg(SmallBtn("Pb03_PreviewDeleteBtn", "−", () => _vm.PreviewDeleteSelected()))),
                HRow(4, Reg(SmallBtn("Pb03_MoveUpBtn", "↑", () => _vm.MoveSelectedUp())), Reg(SmallBtn("Pb03_MoveDownBtn", "↓", () => _vm.MoveSelectedDown()))),
                HRow(4, Reg(SmallBtn("Pb03_PrevBtn", "◀", () => _vm.PreviousBend())), Reg(SmallBtn("Pb03_NextAddBtn", "▶", () => _vm.NextOrPreviewInsert()))),
            },
        };

        var tblCol = new Grid { RowDefinitions = new("38,*") };
        PutR(tblCol, new Border { Height = 38, BorderBrush = div, BorderThickness = new(0, 0, 0, 1), Child = _headerGrid }, 0);
        PutR(tblCol, _scrollViewer, 1);

        var center = new Grid { ColumnDefinitions = new("82,*"), ColumnSpacing = 12 };
        PutC(center, leftTools, 0); PutC(center, tblCol, 1);

        var compStrip = new Border { BorderBrush = div, BorderThickness = new(0, 1, 0, 0), Padding = new(0, 8, 0, 6), Margin = new(0, 6, 0, 6), Child = new StackPanel { Spacing = 4, Children = { _comp, _shortcutPanel } } };
        var listBadge = new Border
        {
            Width = 96, Height = 82, Background = Pal.AttributesLimeBrush, CornerRadius = new(3),
            Child = new StackPanel { HorizontalAlignment = HA.Center, VerticalAlignment = VA.Center, Spacing = 4, Children = { new IndustrialSvgIcon(IndustrialSvgIcons.List, Pal.AttributesInkBrush, 40, 40), _listLbl } },
        };
        var corrBtn = CmdTile(null, Pal.BottomTileTealBrush, new IndustrialSvgIcon(IndustrialSvgIcons.Corrections, Pal.BottomTileInkBrush, 42, 36), _corrLbl, () => _vm.Shell.NavigateTo("PB08"));
        var startBadge = new Border { Width = 118, Height = 82, Background = Pal.OptionLockedBackgroundBrush, CornerRadius = new(3), Child = Txt(null, 22, Pal.OptionLockedInkBrush, align: HA.Center, text: "START") };

        var cmdRow = new Grid { ColumnDefinitions = new("Auto,*,Auto") };
        PutC(cmdRow, HRow(10, listBadge, backBtn, _undoBtn), 0);
        PutC(cmdRow, HRow(10, corrBtn, attrBtn, startBadge), 2);

        var root = new Grid { RowDefinitions = new("Auto,*,Auto,88"), Margin = new(16, 10) };
        PutR(root, topRow, 0); PutR(root, center, 1); PutR(root, compStrip, 2); PutR(root, cmdRow, 3);
        return root;
    }

    private void ConfirmMutation()
    {
        if (_vm.ActiveMutationTicket?.Kind == "DELETE") _vm.ConfirmDelete();
        else if (_vm.ActiveMutationTicket?.Kind == "REORDER") _vm.ConfirmReorder();
        else _vm.ConfirmInsert();
    }

    private void OnChanged(object? s, PropertyChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh);
    }

    public void Refresh()
    {
        var scope = _binder.RebuildScope();
        _chrome.Refresh(_vm.Shell);
        var loc = _vm.Shell.Localizer;
        bool en = loc.CurrentLanguage == "EN";
        var wp = _vm.Shell.WorkingPart;

        _part.Text = string.IsNullOrWhiteSpace(wp?.Name) ? loc["pb01.unnamed"] : wp.Name;
        _mat.Text = string.IsNullOrWhiteSpace(wp?.MaterialId) ? "—" : _vm.Shell.Materials.GetMaterial(wp.MaterialId)?.Name ?? wp.MaterialId;
        _thick.Text = wp is null ? "—" : $"{TickNumberParser.FormatTicks(wp.ThicknessTicks, 2)} mm";
        _title.Text = loc["pb03.title"];
        _ctx.Text = $"· {(_vm.IsDualYProfile ? "Y1–Y2" : "Y")} · {_vm.SelectedBend?.BendId ?? "—"}";
        _status.Text = _vm.LastErrorCode ?? string.Empty;

        _listLbl.Text = en ? "List" : "Danh sách"; _numLbl.Text = en ? "Numerical" : "Dạng số";
        _undoLbl.Text = loc["pb03.undo"]; _corrLbl.Text = en ? "Corrections" : "Hiệu chỉnh"; _attrLbl.Text = en ? "Attributes" : "Thuộc tính";
        _undoBtn.IsEnabled = _vm.CanUndo; _undoBtn.Opacity = _vm.CanUndo ? 1.0 : 0.45;

        _confirmBtn.Content = loc["kp.confirm"]; _cancelBtn.Content = loc["kp.cancel"];
        _modalCard.Title = _vm.ActiveMutationTicket is { } tk ? $"{loc["pb03.title"]} · {tk.Kind}" : loc["pb03.title"];
        _modalMsg.Text = _vm.ActiveMutationTicket is { } t ? $"{t.Kind} · {t.SourceBendId} -> #{t.TargetIndex + 1}" : string.Empty;
        _modalErr.Text = _vm.LastErrorCode ?? string.Empty;
        _mutationModal.IsVisible = _vm.ActiveMutationTicket is not null;

        _scrollViewer.Offset = new Vector(_vm.ScrollLeft, _vm.ScrollTop);
        _comp.Text = $"{loc["pb03.comp_strip"]}: α={_vm.CompDetailNominalAngleText} | m={_vm.CompDetailMeasuredAngleText}"
            + $" | Δ={_vm.CompDetailAngleDerivedCorrMmText} | X/CX={_vm.CompDetailNominalAndCorrXText} | {_vm.CompDetailDepthCalcActualText}";

        _viewsPanel.Children.Clear();
        foreach (var v in _vm.AvailableColumnViews)
        {
            bool on = v.ViewId == _vm.ActiveColumnView.ViewId;
            var b = new Button
            {
                Name = $"ViewBtn_{v.ViewId}", Theme = IndustrialControlThemes.TileButton, Height = 36,
                HorizontalAlignment = HA.Stretch, FontSize = 12, FontWeight = on ? FW.Bold : FW.Normal,
                Background = on ? Pal.MenuRowTealBrush : Pal.OptionLockedBackgroundBrush,
                Foreground = on ? Pal.WhiteBrush : Pal.BodyInkBrush, Content = v.Name,
            };
            string vid = v.ViewId;
            b.Click += (_, _) => _vm.SwitchColumnView(vid);
            _viewsPanel.Children.Add(DynamicScopeBinder.RegisterDynamic(scope, b));
        }

        var cols = _vm.ActiveColumnView.Columns;
        RebuildHeader(cols);
        _rowsPanel.Children.Clear();
        foreach (var r in _vm.Rows)
        {
            string summary = string.Join(" | ", cols.Select(c => $"{c}:{r.Cells[c]}"));
            var rb = new Button
            {
                Name = $"BendRowBtn_{r.BendId}", Theme = IndustrialControlThemes.FlatButton,
                HorizontalAlignment = HA.Stretch, HorizontalContentAlignment = HA.Stretch, Height = 46,
                Background = r.IsSelected ? Pal.MenuRowTealBrush : Brushes.Transparent,
                BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1),
                Content = BuildRowGrid(cols, r, summary),
            };
            string bid = r.BendId;
            rb.Click += (_, _) => _vm.TapCell(bid, "Index");
            _rowsPanel.Children.Add(DynamicScopeBinder.RegisterDynamic(scope, rb));
        }

        _shortcutPanel.Children.Clear();
        foreach (string a in ListAndShortcutConfigStore.ImmutableAnchors)
            _shortcutPanel.Children.Add(Txt(null, 12, Pal.ContextInkBrush, FW.SemiBold, text: $"[{a}]"));
        foreach (string sc in _vm.ActiveShortcutSet.OptionalShortcuts)
            _shortcutPanel.Children.Add(Txt(null, 12, Pal.SkyPrimaryBtnTealBrush, FW.SemiBold, text: sc));
    }

    private void RebuildHeader(IReadOnlyList<string> cols)
    {
        _headerGrid.Children.Clear(); _headerGrid.ColumnDefinitions.Clear();
        for (int i = 0; i < cols.Count; i++)
        {
            _headerGrid.ColumnDefinitions.Add(i == 0 ? new ColumnDefinition(52, GridUnitType.Pixel) : new ColumnDefinition(1, GridUnitType.Star));
            PutC(_headerGrid, Txt(null, 13, Pal.ContextInkBrush, FW.SemiBold, HA.Center, text: cols[i] == "Index" ? "N" : cols[i]), i);
        }
    }

    private RowGrid BuildRowGrid(IReadOnlyList<string> cols, BendListRowVm r, string summary)
    {
        var grid = new RowGrid(summary);
        IBrush ink = r.IsSelected ? Pal.WhiteBrush : r.IsSkipped ? Pal.OptionLockedInkBrush : Pal.BodyInkBrush;
        for (int i = 0; i < cols.Count; i++)
        {
            grid.ColumnDefinitions.Add(i == 0 ? new ColumnDefinition(52, GridUnitType.Pixel) : new ColumnDefinition(1, GridUnitType.Star));
            PutC(grid, Txt(null, 16, ink, r.IsSelected ? FW.SemiBold : FW.Normal, HA.Center, text: r.Cells[cols[i]]), i);
        }
        return grid;
    }

    private T Reg<T>(T c) where T : Control => _binder.RegisterStatic(c);
    private static void PutC(Grid g, Control c, int col) { Grid.SetColumn(c, col); g.Children.Add(c); }
    private static void PutR(Grid g, Control c, int row) { Grid.SetRow(c, row); g.Children.Add(c); }
    private static StackPanel HRow(double sp, params Control[] items) { var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = sp, VerticalAlignment = VA.Center }; foreach (var i in items) p.Children.Add(i); return p; }
    private static Button SmallBtn(string name, string text, Action click)
    {
        var b = new Button { Name = name, Theme = IndustrialControlThemes.TileButton, Width = 39, Height = 32, Background = Pal.BottomTileTealBrush, Foreground = Pal.WhiteBrush, FontSize = 15, FontWeight = FW.Bold, Content = text };
        b.Click += (_, _) => click();
        return b;
    }

    private static Button CmdTile(string? name, IBrush bg, Control icon, TextBlock lbl, Action click)
    {
        var content = new StackPanel { HorizontalAlignment = HA.Center, VerticalAlignment = VA.Center, Spacing = 4, Children = { icon, lbl } };
        var b = new Button { Name = name, Theme = IndustrialControlThemes.TileButton, Width = 96, Height = 82, Background = bg, Content = content };
        b.Click += (_, _) => click();
        return b;
    }

    private TextBlock Txt(string? name, double fs, IBrush fg, FW w = FW.Normal, HA align = HA.Left, double? maxW = null, bool wrap = false, string text = "")
    {
        var tb = new TextBlock { Name = name, Text = text, FontSize = fs, FontWeight = w, Foreground = fg, FontFamily = _font, HorizontalAlignment = align, VerticalAlignment = VA.Center };
        if (maxW.HasValue) { tb.MaxWidth = maxW.Value; tb.TextTrimming = TextTrimming.CharacterEllipsis; }
        if (wrap) tb.TextWrapping = TextWrapping.Wrap;
        return tb;
    }

    private sealed class RowGrid(string summary) : Grid { public override string ToString() => summary; }
}
