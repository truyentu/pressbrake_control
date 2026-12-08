using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using static Pressbrake.Hmi.Avalonia.DesignSystem.Controls.IndustrialModalCard;
using HAlign = Avalonia.Layout.HorizontalAlignment;
using VAlign = Avalonia.Layout.VerticalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Themes = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialControlThemes;

namespace Pressbrake.Hmi.Avalonia.Features.Materials;

/// <summary>Vertical Strangler screen module for approved PB07-B02 (Materials).</summary>
public sealed class Pb07ScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new Pb07ScreenModule());
    public string ScreenId => "PB07";
    public Type ViewModelType => typeof(Pb07MaterialsViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new Pb07MaterialsView((Pb07MaterialsViewModel)viewModel);
}

/// <summary>Full-bleed 1280x800 CybTouch Sky-Blue Materials library surface (PB07-B02).</summary>
public sealed class Pb07MaterialsSurfaceView : UserControl
{
    private const string ColSpec = "48,255,130,145,130,96,96,*";
    private readonly Pb07MaterialsViewModel _vm;
    private readonly DynamicScopeBinder _scope;
    private readonly IndustrialShellChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _pageTitle, _subtitle, _rowSummary, _noteText, _statusText;
    private readonly TextBlock _colMat, _colDef, _subTitle, _subContext, _subErr;
    private readonly StackPanel _rowsPanel;
    private readonly TextBox _cellInputBox;
    private readonly Button _addBtn, _cloneBtn, _delBtn, _customBtn, _subConfirmBtn, _subCancelBtn;
    private readonly Button[] _fieldBtns;
    private readonly Border _subModalBar, _subErrBanner;
    private bool _subscribed, _syncingBox;

    public Pb07MaterialsSurfaceView(Pb07MaterialsViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _scope = new DynamicScopeBinder(this, facadeOwner);

        _chrome = new IndustrialShellChromeView(_vm.Shell, _scope.CurrentScope, new(MenuName: "Pb07_BackBtn"));
        _scope.RegisterStatic(_chrome.MenuButton);
        _chrome.PbEmblemButton.IsVisible = _chrome.NextButton.IsVisible = false;
        _chrome.PrevButton.IsVisible = _chrome.StatusButton.IsVisible = false;
        _chrome.OnMenuClick = () => _vm.NavigateBack();

        _pageTitle = Reg(Txt("Pb07_PageTitleText", 34, Pal.BodyInkBrush));
        _subtitle = Txt(null, 15, Pal.ContextInkBrush);
        _statusText = Reg(Txt("Pb07_StatusText", 15, Pal.ErrorInkBrush, FontWeight.SemiBold));
        _rowSummary = Reg(Txt("Pb07_RowSummaryText", 15, Pal.BodyInkBrush, wrap: true));
        _noteText = Txt(null, 14, Pal.ContextInkBrush, wrap: true);
        _colMat = Txt(null, 17, Pal.BodyInkBrush);
        _colDef = Txt(null, 17, Pal.BodyInkBrush);
        _rowsPanel = Reg(new StackPanel { Name = "Pb07_RowsPanel", Spacing = 2 });

        _addBtn = SquareTile("Pb07_AddBtn", "+", 46, () => _vm.OpenAddDialog());
        _delBtn = SquareTile("Pb07_DeleteBtn", "🗑", 34, () => _vm.PreviewDeleteSelected());
        _cloneBtn = Pill("Pb07_CloneBtn", "CLONE", Pal.SkyPrimaryBtnTealBrush, () =>
            _ = _vm.CloneToCustomAsync($"{_vm.SelectedMaterial?.Name ?? "Material"} {Guid.NewGuid().ToString("N")[..4]}"));
        _customBtn = Pill("Pb07_CustomBtn", "...", Pal.SkyHeaderTealBrush, () => _vm.OpenCustomEditor());
        _fieldBtns =
        [
            FieldPill("Pb07_EditNameBtn", "Name", "Name"),
            FieldPill("Pb07_EditKFactorBtn", "K", "KFactor"),
            FieldPill("Pb07_EditSigmaBtn", "σ", "NominalUtsMpa"),
            FieldPill("Pb07_EditDefThickBtn", "tDef", "DefaultThicknessMm"),
            FieldPill("Pb07_EditMinThickBtn", "tMin", "MinThicknessMm"),
            FieldPill("Pb07_EditMaxThickBtn", "tMax", "MaxThicknessMm"),
        ];

        _subTitle = Txt(null, 24, Pal.WhiteBrush, FontWeight.SemiBold);
        _subContext = Txt(null, 15, Pal.ContextInkBrush, wrap: true);
        _subErr = Reg(Txt("SubModalErrorText", 16, Pal.ErrorInkBrush, wrap: true));
        _subErrBanner = CreateErrorBanner(_subErr);
        _cellInputBox = Reg(new TextBox
        {
            Name = "Pb07_CellInputBox", Width = 440, FontSize = 22, FontFamily = _font,
            Foreground = Pal.InputInkBrush, Background = Pal.WhiteBrush,
            BorderBrush = Pal.InputBorderBrush, BorderThickness = new(2), Padding = new(12, 8),
        });
        _cellInputBox.TextChanged += (_, _) => { if (!_syncingBox) _vm.SetCellBuffer(_cellInputBox.Text ?? "", _vm.IsImeComposing); };
        _cellInputBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { _ = _vm.TryConfirmOnEnterAsync(); e.Handled = true; }
            else if (e.Key == Key.Escape) { _vm.CancelActiveSubModal(); e.Handled = true; }
        };

        _subConfirmBtn = Reg(CreateActionButton("OK", ActionButtonKind.Confirm, "SubModalConfirmBtn", null, OnSubConfirm));
        _subCancelBtn = Reg(CreateActionButton("CANCEL", ActionButtonKind.Cancel, "SubModalCancelBtn", null, _vm.CancelActiveSubModal));
        _subModalBar = BuildSubModal();

        _chrome.BodyHost.Content = BuildBody();
        Canvas.SetLeft(_subModalBar, Pal.LeftRailWidth);
        Canvas.SetTop(_subModalBar, Pal.TopBarHeight);
        _chrome.OverlayHost.Children.Add(_subModalBar);
        Content = _chrome;

        KeyDown += (_, e) => { if (!e.Handled && e.Key == Key.Escape && _vm.HasActiveSubModal) { _vm.CancelActiveSubModal(); e.Handled = true; } };
        AttachedToVisualTree += (_, _) => { if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; } };
        Refresh();
    }

    public Pb07MaterialsViewModel ViewModel => _vm;

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh);
    }

    private void OnSubConfirm() { if (_vm.ActiveDeleteTicket is not null) _vm.ConfirmDeleteSelected(); else _ = _vm.TryConfirmOnEnterAsync(); }

    public void Refresh()
    {
        _chrome.Refresh(_vm.Shell);
        var loc = _vm.Shell.Localizer;
        bool isEn = loc.CurrentLanguage == "EN";
        bool canWrite = _vm.Shell.CurrentRole is UserRole.Setup or UserRole.Service;
        bool canEditRow = canWrite && _vm.SelectedMaterial is { IsSystemDefault: false };

        _pageTitle.Text = loc["pb07.title"];
        _subtitle.Text = isEn ? "Tap a cell to edit · Select row before deleting" : "Chạm ô để sửa · Chọn hàng trước khi xóa";
        _colMat.Text = isEn ? "Material" : "Vật liệu";
        _colDef.Text = isEn ? "Thick · mm" : "Dày · mm";
        _cloneBtn.Content = loc["pb07.clone"];
        _customBtn.Content = $"{loc["pb07.custom"]} ...";
        _rowSummary.Text = _vm.IsEmptyState ? "EMPTY" : _vm.SelectedRowSummaryText;
        _noteText.Text = isEn ? "Library edits do not auto-update open programs." : "Thay đổi thư viện không tự cập nhật chương trình đang mở.";
        _statusText.Text = _vm.LastErrorCode ?? "";

        var dynScope = _scope.RebuildScope();
        _rowsPanel.Children.Clear();
        foreach (var mat in _vm.Rows) _rowsPanel.Children.Add(BuildRowButton(mat, dynScope));

        SetBtnState(_addBtn, canWrite); SetBtnState(_cloneBtn, canWrite && !_vm.IsEmptyState);
        SetBtnState(_delBtn, canEditRow); SetBtnState(_customBtn, !_vm.IsEmptyState);
        foreach (var fb in _fieldBtns) SetBtnState(fb, canEditRow);

        _syncingBox = true;
        if (_cellInputBox.Text != _vm.CellBufferText) _cellInputBox.Text = _vm.CellBufferText;
        _syncingBox = false;
        _cellInputBox.IsVisible = _vm.IsAddDialogOpen || _vm.ActiveCellTicket is not null;

        _subTitle.Text = _vm.ActiveDeleteTicket is not null ? (isEn ? "Delete Material" : "Xóa vật liệu")
            : _vm.IsAddDialogOpen ? loc["pb07.add"] : $"{(isEn ? "Edit" : "Sửa")}: {_vm.ActiveCellTicket?.FieldId ?? ""}";
        _subContext.Text = _vm.ActiveDeleteTicket is not null
            ? $"{(isEn ? "Delete" : "Xóa")} '{_vm.SelectedMaterial?.Name}'? {_vm.BlockedReferenceSummary ?? ""}"
            : (_vm.SelectedMaterial?.Name ?? "");
        _subConfirmBtn.Content = loc["kp.confirm"]; _subCancelBtn.Content = loc["kp.cancel"];
        _subErr.Text = _vm.LastErrorCode ?? "";
        _subErrBanner.IsVisible = !string.IsNullOrEmpty(_vm.LastErrorCode);
        _subModalBar.IsVisible = _vm.HasActiveSubModal;
    }

    private Border BuildBody()
    {
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 16,
            Children = { _pageTitle, new IndustrialSvgIcon(IndustrialSvgIcons.Material, Pal.BodyInkBrush, 42, 30) },
        };
        var subRow = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new(0, 2, 0, 14) };
        AddCell(subRow, 0, _subtitle); AddCell(subRow, 1, _statusText);

        var header = new Grid { ColumnDefinitions = new(ColSpec), Margin = new(0, 0, 0, 10) };
        AddCell(header, 1, _colMat); AddCell(header, 2, Txt(null, 17, Pal.BodyInkBrush, text: "K DIN6935"));
        AddCell(header, 3, Txt(null, 17, Pal.BodyInkBrush, text: "σ N/mm²")); AddCell(header, 4, _colDef);
        AddCell(header, 5, Txt(null, 17, Pal.BodyInkBrush, text: "Min")); AddCell(header, 6, Txt(null, 17, Pal.BodyInkBrush, text: "Max"));

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = _rowsPanel };
        var editStrip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new(0, 8, 0, 0) };
        editStrip.Children.Add(_cloneBtn); editStrip.Children.Add(_customBtn);
        foreach (var fb in _fieldBtns) editStrip.Children.Add(fb);

        var bottomGrid = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 18, Margin = new(0, 12, 0, 0) };
        AddCell(bottomGrid, 0, new StackPanel { VerticalAlignment = VAlign.Bottom, Spacing = 4, Children = { _rowSummary, _noteText, editStrip } });
        AddCell(bottomGrid, 1, new StackPanel { VerticalAlignment = VAlign.Bottom, Spacing = 10, Children = { _delBtn, _addBtn } });

        var layout = new Grid
        {
            RowDefinitions = new("Auto,Auto,Auto,*,Auto"),
            Margin = new(Pal.LeftRailWidth + 44, Pal.TopBarHeight + 24, 24, Pal.BottomBarHeight + 14),
        };
        AddRow(layout, 0, titleRow); AddRow(layout, 1, subRow);
        AddRow(layout, 2, header); AddRow(layout, 3, scroll); AddRow(layout, 4, bottomGrid);
        return new Border { Width = Width, Height = Height, Background = Pal.SkyCanvasBrush, Child = layout };
    }

    private Border BuildSubModal()
    {
        var body = new StackPanel
        {
            Spacing = 12, Margin = new(24, 18),
            Children = { _subContext, _cellInputBox, _subErrBanner, CreateButtonRow(_subConfirmBtn, _subCancelBtn) },
        };
        var card = new Border
        {
            Width = 620, Background = Pal.DialogBackgroundBrush, BorderBrush = Pal.DialogBorderBrush,
            BorderThickness = new(Pal.DialogBorderThickness), CornerRadius = new(Pal.DialogCornerRadius),
            HorizontalAlignment = HAlign.Center, VerticalAlignment = VAlign.Center,
            Child = new StackPanel { Children = { new Border { Background = Pal.RailTealBrush, Padding = new(20, 12), Child = _subTitle }, body } },
        };
        return Reg(new Border { Name = "SubModalBar", Width = Pal.ContentWidth, Height = Pal.ContentHeight, Background = Pal.ModalVeilBrush, Child = card });
    }

    private Button BuildRowButton(MaterialRecord mat, INameScope dynScope)
    {
        string mid = mat.MaterialId;
        bool sel = mid == _vm.SelectedMaterialId;
        IBrush fg = sel ? Pal.WhiteBrush : Pal.BodyInkBrush;
        var row = new Grid { ColumnDefinitions = new(ColSpec) };
        AddCell(row, 0, Txt(null, 20, fg, text: "✓", align: HAlign.Center));
        AddCell(row, 1, Txt(null, 20, fg, text: mat.Name));
        AddCell(row, 2, Txt(null, 19, fg, text: Fmt(mat.KFactor, "0.#####")));
        AddCell(row, 3, Txt(null, 19, fg, text: Fmt(mat.NominalUtsMpa, "0.##")));
        AddCell(row, 4, Txt(null, 19, fg, text: Fmt(mat.DefaultThicknessMm, "0.00##")));
        AddCell(row, 5, Txt(null, 19, fg, text: Fmt(mat.MinThicknessMm, "0.00##")));
        AddCell(row, 6, Txt(null, 19, fg, text: Fmt(mat.MaxThicknessMm, "0.00##")));
        AddCell(row, 7, Txt(null, 22, fg, text: "...", align: HAlign.Center));

        var btn = DynamicScopeBinder.RegisterDynamic(dynScope, new Button
        {
            Name = $"Row_{mid}", Theme = Themes.FlatButton, Height = 52,
            HorizontalAlignment = HAlign.Stretch, HorizontalContentAlignment = HAlign.Stretch,
            Background = sel ? Pal.SkySelectedRowBlueBrush : Brushes.Transparent, Foreground = fg, Content = row,
        });
        btn.Click += (_, _) => _vm.SelectMaterial(mid);
        return btn;
    }

    private Button SquareTile(string name, string glyph, double fs, Action click)
    {
        var b = Reg(new Button { Name = name, Theme = Themes.TileButton, Width = 96, Height = 82, Background = Pal.SkySecondaryBtnBrush, Foreground = Pal.WhiteBrush, FontSize = fs, Content = glyph });
        b.Click += (_, _) => click();
        return b;
    }

    private Button Pill(string name, string text, IBrush bg, Action click)
    {
        var b = Reg(new Button { Name = name, Theme = Themes.TileButton, Height = 38, Padding = new(12, 0), Background = bg, Foreground = Pal.WhiteBrush, FontSize = 14, Content = text });
        b.Click += (_, _) => click();
        return b;
    }

    private Button FieldPill(string name, string text, string fieldId) =>
        Pill(name, text, Pal.SkySecondaryBtnBrush, () => _vm.BeginCellEdit(_vm.SelectedMaterialId ?? "", fieldId));

    private TextBlock Txt(string? name, double size, IBrush fg, FontWeight w = FontWeight.Normal,
        string text = "", bool wrap = false, HAlign align = HAlign.Left) => new()
    {
        Name = name, Text = text, FontSize = size, FontWeight = w, Foreground = fg, FontFamily = _font,
        HorizontalAlignment = align, VerticalAlignment = VAlign.Center,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
    };

    private T Reg<T>(T ctrl) where T : Control => _scope.RegisterStatic(ctrl);
    private static void SetBtnState(Button b, bool en) { b.IsEnabled = en; b.Opacity = en ? 1.0 : 0.45; }
    private static void AddCell(Grid g, int col, Control c) { Grid.SetColumn(c, col); g.Children.Add(c); }
    private static void AddRow(Grid g, int row, Control c) { Grid.SetRow(c, row); g.Children.Add(c); }
    private static string Fmt(double? v, string f) => v.HasValue ? v.Value.ToString(f, CultureInfo.InvariantCulture) : "—";
}
