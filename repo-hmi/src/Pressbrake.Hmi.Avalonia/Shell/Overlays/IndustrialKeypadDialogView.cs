using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Shell.Overlays;

/// <summary>
/// Shared industrial numeric/text/copy keypad overlay matching PB01-B03
/// (keypad-x-vi.png, copy-filters-vi.png, copy-preview-vi.png).
/// </summary>
public sealed class IndustrialKeypadDialogView : UserControl
{
    private static readonly (int R, int C, string Name, string Label, string Token, string? Cls)[] NumKeys =
    [
        (0, 3, "Key_3", "⌫", "⌫", null),
        (1, 0, "Key_8", "1", "1", null), (1, 1, "Key_9", "2", "2", null), (1, 2, "Key_10", "3", "3", null),
        (2, 0, "Key_4", "4", "4", null), (2, 1, "Key_5", "5", "5", null), (2, 2, "Key_6", "6", "6", null),
        (3, 0, "Key_0", "7", "7", null), (3, 1, "Key_1", "8", "8", null), (3, 2, "Key_2", "9", "9", null),
        (3, 3, "Key_7", "C", "C", "smallkey"),
        (4, 0, "Key_11", "+/−", "±", null), (4, 1, "Key_12", "0", "0", null), (4, 2, "Key_13", ".", ".", null),
    ];

    private readonly KioskShellViewModel _shell;
    private readonly IndustrialModalCard _modal;
    private readonly Grid _entryGrid;
    private readonly StackPanel _copyPanel, _copyRowsPanel;
    private readonly TextBlock _entryContextText, _fieldSymbolText, _fieldMetaText, _noticeText;
    private readonly TextBlock _bufferText, _errorBadge, _copyContextText, _copySummaryText, _copyErrorText;
    private readonly TextBlock _colTargetText, _colBeforeText, _colAfterText;
    private readonly Border _errorBanner, _copyErrorBanner;
    private readonly WrapPanel _alphaPanel;
    private readonly Button _resetBtn, _copyBtn, _cancelBtn, _confirmBtn;
    private readonly Button _fAngleBtn, _fPunchBtn, _fDieBtn, _fLengthBtn, _fResetBtn;
    private readonly Button _copyCancelBtn, _copyConfirmBtn;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);

    public IndustrialKeypadDialogView(KioskShellViewModel shell, INameScope? sharedScope = null)
    {
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        var scope = sharedScope ?? new NameScope();
        NameScope.SetNameScope(this, scope);

        _modal = new IndustrialModalCard(string.Empty, wide: false, offsetForShellChrome: true, onClose: () => _shell.Keypad.Cancel());
        _modal.TitleText.Name = "KeypadFieldLabel";
        DesignNameScope.Register(scope, _modal.TitleText);

        _entryContextText = IndustrialModalCard.CreateContextLine();
        _entryContextText.Margin = new(0, 0, 0, 4);
        _fieldSymbolText = MakeText(28, Pal.BodyInkBrush, FontWeight.Bold);
        _fieldMetaText = MakeText(18, Pal.BodyInkBrush, wrap: true);
        _noticeText = MakeText(16, Pal.BodyInkBrush, wrap: true);
        var noticeBanner = IndustrialModalCard.CreateNoticeBanner(_noticeText);

        _errorBadge = DesignNameScope.Register(scope, MakeText(16, Pal.ErrorInkBrush, wrap: true, name: "KeypadErrorBadge"));
        _errorBanner = IndustrialModalCard.CreateErrorBanner(_errorBadge);

        _alphaPanel = DesignNameScope.Register(scope, new WrapPanel { Name = "KeypadAlphaPanel", Margin = new(0, 6, 0, 0) });
        foreach (char ch in "ABCDEFGHIJKLMNOPQRSTUVWXYZ-_ ")
        {
            string token = ch.ToString();
            string tag = ch == ' ' ? "Space" : ch == '-' ? "Dash" : ch == '_' ? "Underscore" : token;
            var ab = DesignNameScope.Register(scope, new Button
            {
                Name = $"AlphaKey_{tag}", Theme = IndustrialControlThemes.KeypadButton,
                Content = ch == ' ' ? "SPACE" : token, Foreground = Pal.WhiteBrush,
                FontSize = 13, MinWidth = 28, Height = 28, Padding = new(5, 2), Margin = new(2),
            });
            ab.Click += (_, _) => _shell.Keypad.PressKey(token);
            _alphaPanel.Children.Add(ab);
        }

        var leftHint = new StackPanel
        {
            Spacing = 10, Margin = new(6, 4),
            Children = { _entryContextText, _fieldSymbolText, _fieldMetaText, noticeBanner, _errorBanner, _alphaPanel },
        };

        var keypadGrid = new Grid
        {
            ColumnDefinitions = new("70,70,70,70"), RowDefinitions = new("68,68,68,68,68"),
            ColumnSpacing = 6, RowSpacing = 6, VerticalAlignment = VerticalAlignment.Top,
        };

        _cancelBtn = AddKey(keypadGrid, 0, 0, "KeypadCancelButton", "×", scope, () => _shell.Keypad.Cancel(), "cancelkey");
        _bufferText = DesignNameScope.Register(scope, new TextBlock
        {
            Name = "KeypadRawBuffer", FontSize = 34, Foreground = Pal.InputInkBrush, FontFamily = _font,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var inputBox = new Border { Background = Pal.WhiteBrush, BorderBrush = Pal.InputBorderBrush, BorderThickness = new(2), Padding = new(6, 2), Child = _bufferText };
        Grid.SetRow(inputBox, 0); Grid.SetColumn(inputBox, 1); Grid.SetColumnSpan(inputBox, 2);
        keypadGrid.Children.Add(inputBox);

        foreach (var (r, c, name, label, token, cls) in NumKeys)
        {
            string tok = token;
            AddKey(keypadGrid, r, c, name, label, scope, () => { if (tok == "⌫") _shell.Keypad.Backspace(); else if (tok == "C") _shell.Keypad.Clear(); else _shell.Keypad.PressKey(tok); }, cls);
        }

        _resetBtn = AddKey(keypadGrid, 1, 3, "KeypadResetButton", string.Empty, scope, () => _shell.Keypad.Reset(), "smallkey");
        _copyBtn = AddKey(keypadGrid, 2, 3, "KeypadCopyButton", string.Empty, scope, () => _shell.Keypad.OpenCopyPreview(), "smallkey");
        _confirmBtn = AddKey(keypadGrid, 4, 3, "KeypadConfirmButton", "✓", scope, () => _shell.Keypad.Confirm(), "confirmkey");
        AddHiddenKey(keypadGrid, "Key_14", scope, () => _shell.Keypad.PressKey(","));
        AddHiddenKey(keypadGrid, "Key_15", scope, () => _shell.Keypad.Reset());

        _entryGrid = new Grid { ColumnDefinitions = new("*,304"), ColumnSpacing = 22 };
        Grid.SetColumn(leftHint, 0); Grid.SetColumn(keypadGrid, 1);
        _entryGrid.Children.Add(leftHint); _entryGrid.Children.Add(keypadGrid);

        _copyContextText = IndustrialModalCard.CreateContextLine();
        _copySummaryText = MakeText(18, Pal.BodyInkBrush, wrap: true);
        _fAngleBtn = MakeFilterBtn("FilterAngleButton", scope, () => ToggleFilter(0));
        _fPunchBtn = MakeFilterBtn("FilterPunchButton", scope, () => ToggleFilter(1));
        _fDieBtn = MakeFilterBtn("FilterDieButton", scope, () => ToggleFilter(2));
        _fLengthBtn = MakeFilterBtn("FilterLengthButton", scope, () => ToggleFilter(3));
        _fResetBtn = IndustrialModalCard.CreateActionButton(string.Empty, ActionButtonKind.Cancel, "FilterResetButton", scope, () => _shell.Keypad.ResetFilters());
        _fResetBtn.Padding = new(14, 10);

        var filterRow = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var fb in new[] { _fAngleBtn, _fPunchBtn, _fDieBtn, _fLengthBtn, _fResetBtn })
        {
            fb.Margin = new(0, 0, 8, 6);
            filterRow.Children.Add(fb);
        }

        _colTargetText = MakeText(17, Pal.BodyInkBrush, FontWeight.SemiBold);
        _colBeforeText = MakeText(17, Pal.BodyInkBrush, FontWeight.SemiBold);
        _colAfterText = MakeText(17, Pal.BodyInkBrush, FontWeight.SemiBold);
        var headerBorder = new Border { BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 2), Padding = new(10, 8), Child = BuildRowGrid(_colTargetText, _colBeforeText, _colAfterText) };

        _copyRowsPanel = DesignNameScope.Register(scope, new StackPanel { Name = "KeypadCopyRowsPanel", Spacing = 2 });
        _copyErrorText = MakeText(16, Pal.ErrorInkBrush, wrap: true);
        _copyErrorBanner = IndustrialModalCard.CreateErrorBanner(_copyErrorText);
        _copyCancelBtn = IndustrialModalCard.CreateActionButton(string.Empty, ActionButtonKind.Cancel, "KeypadCancelCopyButton", scope, () => _shell.Keypad.CancelCopyPreview());
        _copyConfirmBtn = IndustrialModalCard.CreateActionButton(string.Empty, ActionButtonKind.Confirm, "KeypadConfirmCopyButton", scope, () => _shell.Keypad.ConfirmCopy());
        _copyPanel = DesignNameScope.Register(scope, new StackPanel
        {
            Name = "KeypadCopyPanel", Spacing = 10,
            Children = { _copyContextText, _copySummaryText, filterRow, headerBorder, _copyRowsPanel, _copyErrorBanner, IndustrialModalCard.CreateButtonRow(_copyCancelBtn, _copyConfirmBtn) },
        });

        _modal.BodyContent = new Grid { Children = { _entryGrid, _copyPanel } };
        Content = new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Light, Child = _modal };
        Refresh();
    }

    public void Refresh()
    {
        var kp = _shell.Keypad;
        var loc = _shell.Localizer;
        bool isEn = loc.CurrentLanguage == "EN";
        IsVisible = kp.IsOpen;
        if (!kp.IsOpen) return;

        _modal.IsWide = kp.IsCopyMode;
        _modal.BodyPadding = kp.IsCopyMode ? new Thickness(26, 20) : new Thickness(20);
        _modal.TitleText.Text = kp.ActiveLabelKey is { } lk ? loc[lk] : string.Empty;

        var wp = _shell.WorkingPart;
        string prof = _shell.CurrentProfileCode == "Y" ? "Y" : "Y1–Y2";
        string ctx = $"{wp?.Name ?? "DEMO-3MM"} · {_shell.ActiveBendId ?? "B-1"} · {prof} · {(isEn ? "Rev" : "Bản nhập")} {wp?.InputRevision ?? 0}";

        _entryGrid.IsVisible = !kp.IsCopyMode;
        _copyPanel.IsVisible = kp.IsCopyMode;
        _alphaPanel.IsVisible = kp.IsTextMode;
        _bufferText.Text = kp.RawBuffer;

        bool hasErr = !string.IsNullOrEmpty(kp.ValidationErrorCode);
        _errorBadge.Text = kp.ValidationErrorCode ?? string.Empty;
        _errorBadge.IsVisible = hasErr;
        _errorBanner.IsVisible = hasErr && !kp.IsCopyMode;
        _copyErrorText.Text = kp.ValidationErrorCode ?? string.Empty;
        _copyErrorBanner.IsVisible = hasErr && kp.IsCopyMode;

        _entryContextText.Text = ctx;
        _fieldSymbolText.Text = kp.ActiveSpec?.FieldId ?? (kp.IsTextMode ? (isEn ? "TEXT" : "VĂN BẢN") : string.Empty);
        _fieldMetaText.Text = kp.ActiveSpec is { } sp
            ? $"{(sp.AllowSigned ? (isEn ? "Correction · signed" : "Hiệu chỉnh · cho phép âm") : (isEn ? "Nominal · non-negative" : "Danh nghĩa · không âm"))}\n"
              + (isEn ? $"{sp.Decimals} decimal places" : $"{sp.Decimals} chữ số thập phân")
            : (isEn ? "Portable text input" : "Nhập văn bản hợp lệ");
        _noticeText.Text = isEn
            ? "Written only after Confirm. Cancel keeps the previous value."
            : "Chỉ ghi sau Xác nhận. Hủy giữ nguyên giá trị trước.";

        _resetBtn.Content = BuildSmallKey($"↶\n{loc["kp.reset"]}");
        _copyBtn.Content = BuildSmallKey($"▱\n{loc["kp.copy"]}");
        _copyBtn.IsEnabled = kp.CanCopy && !kp.IsCopyMode;
        _confirmBtn.IsEnabled = !kp.IsCopyMode;
        _cancelBtn.IsEnabled = true;

        if (!kp.IsCopyMode) return;

        _copyContextText.Text = ctx;
        _copySummaryText.Text = isEn
            ? $"{kp.ActiveSpec?.FieldId} → {kp.RawBuffer} · select target bends"
            : $"{kp.ActiveSpec?.FieldId} → {kp.RawBuffer} · chọn bước đích nhận giá trị";

        StyleFilter(_fAngleBtn, loc["kp.filter.angle"], kp.FilterAngle);
        StyleFilter(_fPunchBtn, loc["kp.filter.punch"], kp.FilterPunch);
        StyleFilter(_fDieBtn, loc["kp.filter.die"], kp.FilterDie);
        StyleFilter(_fLengthBtn, loc["kp.filter.length"], kp.FilterLength);
        _fResetBtn.Content = loc["kp.filter.reset"];
        _colTargetText.Text = isEn ? "Target bend" : "Bước đích";
        _colBeforeText.Text = isEn ? "Before" : "Trước";
        _colAfterText.Text = isEn ? "After" : "Sau";
        _copyCancelBtn.Content = loc["kp.copy.back"];
        _copyConfirmBtn.Content = $"{loc["kp.copy.confirm"]} ({kp.SelectedTargetBendIds.Count})";

        _copyRowsPanel.Children.Clear();
        foreach (var row in kp.CopyCandidateRows)
        {
            string id = row.BendId;
            bool sel = kp.SelectedTargetBendIds.Contains(id);
            var btn = new Button
            {
                Theme = IndustrialControlThemes.FlatButton, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new(10, 9),
                BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1),
                Background = sel ? Pal.NoticeBackgroundBrush : Brushes.Transparent,
                Content = BuildRowGrid(MakeText(18, Pal.BodyInkBrush, text: $"{(sel ? "☑" : "☐")}  {id}"),
                    MakeText(18, Pal.BodyInkBrush, text: row.BeforeFormatted), MakeText(18, Pal.BodyInkBrush, text: row.AfterFormatted)),
            };
            btn.Click += (_, _) => kp.ToggleCopyTarget(id);
            _copyRowsPanel.Children.Add(btn);
        }

        foreach (var ex in kp.CopyExcludedRows)
        {
            _copyRowsPanel.Children.Add(new Border
            {
                BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1), Padding = new(10, 9),
                Child = BuildRowGrid(MakeText(18, Pal.CopyExcludedInkBrush, text: $"☐  {ex.BendId} ({ex.ReasonCode})"),
                    MakeText(18, Pal.CopyExcludedInkBrush, text: "—"), MakeText(18, Pal.CopyExcludedInkBrush, text: "—")),
            });
        }
    }

    private void ToggleFilter(int idx)
    {
        var kp = _shell.Keypad;
        kp.SetCopyFilters(idx == 0 ? !kp.FilterAngle : kp.FilterAngle, idx == 1 ? !kp.FilterPunch : kp.FilterPunch,
            idx == 2 ? !kp.FilterDie : kp.FilterDie, idx == 3 ? !kp.FilterLength : kp.FilterLength);
    }

    private static Button AddKey(Grid grid, int r, int c, string name, string label, INameScope scope, Action onClick, string? cls = null)
    {
        var btn = DesignNameScope.Register(scope, new Button { Name = name, Theme = IndustrialControlThemes.KeypadButton, Width = 70, Height = 68, Content = label });
        if (cls is not null) btn.Classes.Add(cls);
        btn.Click += (_, _) => onClick();
        Grid.SetRow(btn, r); Grid.SetColumn(btn, c);
        grid.Children.Add(btn);
        return btn;
    }

    private static void AddHiddenKey(Grid grid, string name, INameScope scope, Action onClick)
    {
        var btn = DesignNameScope.Register(scope, new Button { Name = name, IsVisible = false, Width = 0, Height = 0 });
        btn.Click += (_, _) => onClick();
        grid.Children.Add(btn);
    }

    private static Button MakeFilterBtn(string name, INameScope scope, Action onClick)
    {
        var btn = DesignNameScope.Register(scope, new Button { Name = name, Theme = IndustrialControlThemes.TileButton, FontSize = 17, Padding = new(14, 10), CornerRadius = new(3) });
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static void StyleFilter(Button btn, string label, bool active)
    {
        btn.Content = $"{(active ? "☑" : "☐")} {label}";
        btn.Background = active ? Pal.OptionSelectedBackgroundBrush : Pal.FilterChipBackgroundBrush;
        btn.Foreground = active ? Pal.OptionSelectedInkBrush : Pal.BodyInkBrush;
    }

    private TextBlock BuildSmallKey(string text) => new() { Text = text, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, FontFamily = _font };

    private TextBlock MakeText(double size, IBrush fg, FontWeight weight = FontWeight.Normal, bool wrap = false, string text = "", string? name = null) => new()
    {
        Name = name, Text = text, FontSize = size, FontWeight = weight, Foreground = fg, FontFamily = _font,
        VerticalAlignment = VerticalAlignment.Center, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
    };

    private static Grid BuildRowGrid(Control c0, Control c1, Control c2)
    {
        var g = new Grid { ColumnDefinitions = new("2*,1*,1*"), ColumnSpacing = 12 };
        Grid.SetColumn(c0, 0); Grid.SetColumn(c1, 1); Grid.SetColumn(c2, 2);
        g.Children.Add(c0); g.Children.Add(c1); g.Children.Add(c2);
        return g;
    }
}
