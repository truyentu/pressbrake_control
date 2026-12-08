using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;

namespace Pressbrake.Hmi.Avalonia.DesignSystem.Controls;

public enum OptionRowState { Normal, Selected, Locked }
public enum ActionButtonKind { Primary, Confirm, Cancel }
public enum MenuRowKind { Standard, Return, Close, Deferred }

/// <summary>
/// Reusable industrial modal veil and framed dialog card matching PB01-B03 panel.css,
/// with factory helpers for option rows, notice/error banners, and contextual menu rows.
/// </summary>
public sealed class IndustrialModalCard : UserControl
{
    private readonly Border _bodyPaddingBorder;

    public IndustrialModalCard(
        string title = "",
        bool wide = false,
        bool offsetForShellChrome = true,
        string? closeButtonName = null,
        INameScope? scope = null,
        Action? onClose = null)
    {
        TitleText = new TextBlock
        {
            Text = title,
            Foreground = IndustrialPalette.WhiteBrush,
            FontSize = 25,
            FontFamily = new FontFamily(IndustrialPalette.DefaultFontFamily),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        CloseButton = WireButton(new Button
        {
            Name = closeButtonName,
            Theme = IndustrialControlThemes.FlatButton,
            Content = "×",
            Foreground = IndustrialPalette.WhiteBrush,
            FontSize = 31,
            Padding = new Thickness(6, 0),
            VerticalAlignment = VerticalAlignment.Center,
        }, scope, onClose);

        var headerGrid = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(TitleText, 0);
        Grid.SetColumn(CloseButton, 1);
        headerGrid.Children.Add(TitleText);
        headerGrid.Children.Add(CloseButton);

        var headerBorder = new Border { Background = IndustrialPalette.RailTealBrush, Padding = new(20, 14), Child = headerGrid };
        BodyHost = new ContentControl();
        _bodyPaddingBorder = new Border { Padding = new(26, 20), Child = BodyHost };
        BodyScrollViewer = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _bodyPaddingBorder,
        };

        var cardLayout = new Grid { RowDefinitions = new("Auto,*") };
        Grid.SetRow(headerBorder, 0);
        Grid.SetRow(BodyScrollViewer, 1);
        cardLayout.Children.Add(headerBorder);
        cardLayout.Children.Add(BodyScrollViewer);

        var innerRadius = IndustrialPalette.DialogCornerRadius - IndustrialPalette.DialogBorderThickness;
        var innerClip = new Border { CornerRadius = new(innerRadius), ClipToBounds = true, Child = cardLayout };

        DialogCard = new Border
        {
            Background = IndustrialPalette.DialogBackgroundBrush,
            BorderBrush = IndustrialPalette.DialogBorderBrush,
            BorderThickness = new(IndustrialPalette.DialogBorderThickness),
            CornerRadius = new(IndustrialPalette.DialogCornerRadius),
            Width = wide ? IndustrialPalette.WideDialogWidth : IndustrialPalette.DialogWidth,
            MaxHeight = IndustrialPalette.DialogMaxHeight,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            BoxShadow = new(new BoxShadow { OffsetY = 12, Blur = 40, Color = IndustrialPalette.DialogShadowColor }),
            Child = innerClip,
        };

        Veil = new Border
        {
            Width = IndustrialPalette.ContentWidth,
            Height = IndustrialPalette.ContentHeight,
            Background = IndustrialPalette.ModalVeilBrush,
            Child = DialogCard,
        };

        if (offsetForShellChrome)
        {
            Width = IndustrialPalette.ViewportWidth;
            Height = IndustrialPalette.ViewportHeight;
            Canvas.SetLeft(Veil, IndustrialPalette.LeftRailWidth);
            Canvas.SetTop(Veil, IndustrialPalette.TopBarHeight);
            Content = new Canvas { Width = Width, Height = Height, Children = { Veil } };
        }
        else
        {
            Width = IndustrialPalette.ContentWidth;
            Height = IndustrialPalette.ContentHeight;
            Content = Veil;
        }
    }

    public Border Veil { get; }
    public Border DialogCard { get; }
    public TextBlock TitleText { get; }
    public Button CloseButton { get; }
    public ScrollViewer BodyScrollViewer { get; }
    public ContentControl BodyHost { get; }

    public string Title { get => TitleText.Text ?? string.Empty; set => TitleText.Text = value; }

    public bool IsWide
    {
        get => DialogCard.Width >= IndustrialPalette.WideDialogWidth;
        set => DialogCard.Width = value ? IndustrialPalette.WideDialogWidth : IndustrialPalette.DialogWidth;
    }

    public Thickness BodyPadding { get => _bodyPaddingBorder.Padding; set => _bodyPaddingBorder.Padding = value; }
    public object? BodyContent { get => BodyHost.Content; set => BodyHost.Content = value; }

    public static TextBlock CreateContextLine(string text = "", string? name = null, INameScope? scope = null) =>
        DesignNameScope.Register(scope, new TextBlock
        {
            Name = name,
            Text = text,
            FontSize = 15,
            FontFamily = new FontFamily(IndustrialPalette.DefaultFontFamily),
            Foreground = IndustrialPalette.ContextInkBrush,
            Margin = new Thickness(0, 0, 0, 17),
            TextWrapping = TextWrapping.Wrap,
        });

    public static Button CreateOptionRow(
        string title,
        string? subtitle = null,
        OptionRowState state = OptionRowState.Normal,
        string? name = null,
        INameScope? scope = null,
        Action? onClick = null)
    {
        var rowGrid = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12 };
        var titleBlock = new TextBlock { Text = title, FontSize = 22, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(titleBlock, 0);
        rowGrid.Children.Add(titleBlock);

        if (!string.IsNullOrEmpty(subtitle))
        {
            var sub = new TextBlock { Text = subtitle, FontSize = 15, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(sub, 1);
            rowGrid.Children.Add(sub);
        }

        var button = new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.TileButton,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new(24, 14),
            CornerRadius = new(IndustrialPalette.TileCornerRadius),
            Content = rowGrid,
        };
        ApplyOptionRowState(button, state);
        return WireButton(button, scope, onClick);
    }

    public static void ApplyOptionRowState(Button button, OptionRowState state)
    {
        ArgumentNullException.ThrowIfNull(button);
        (button.Background, button.Foreground) = state switch
        {
            OptionRowState.Selected => (IndustrialPalette.OptionSelectedBackgroundBrush, IndustrialPalette.OptionSelectedInkBrush),
            OptionRowState.Locked => (IndustrialPalette.OptionLockedBackgroundBrush, IndustrialPalette.OptionLockedInkBrush),
            _ => (IndustrialPalette.OptionTealBrush, IndustrialPalette.WhiteBrush),
        };
    }

    public static Button CreateActionButton(
        string label,
        ActionButtonKind kind = ActionButtonKind.Primary,
        string? name = null,
        INameScope? scope = null,
        Action? onClick = null)
    {
        var (bg, fg) = kind switch
        {
            ActionButtonKind.Confirm => (IndustrialPalette.ConfirmButtonBackgroundBrush, IndustrialPalette.ConfirmButtonInkBrush),
            ActionButtonKind.Cancel => (IndustrialPalette.CancelButtonBackgroundBrush, IndustrialPalette.CancelButtonInkBrush),
            _ => (IndustrialPalette.OptionTealBrush, IndustrialPalette.WhiteBrush),
        };

        return WireButton(new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.TileButton,
            Content = label,
            Background = bg,
            Foreground = fg,
            FontSize = 18,
            Padding = new Thickness(24, 14),
            CornerRadius = new CornerRadius(IndustrialPalette.TileCornerRadius),
        }, scope, onClick);
    }

    public static StackPanel CreateButtonRow(params Control[] buttons)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new(0, 20, 0, 0) };
        foreach (var control in buttons) panel.Children.Add(control);
        return panel;
    }

    public static Border CreateNoticeBanner(string text, string? name = null, INameScope? scope = null) =>
        CreateNoticeBanner(CreateBannerText(text, IndustrialPalette.BodyInkBrush), name, scope);

    public static Border CreateNoticeBanner(TextBlock textBlock, string? name = null, INameScope? scope = null) =>
        DesignNameScope.Register(scope, new Border
        {
            Name = name,
            Background = IndustrialPalette.NoticeBackgroundBrush,
            BorderBrush = IndustrialPalette.NoticeBorderBrush,
            BorderThickness = new Thickness(4, 0, 0, 0),
            Padding = new Thickness(14),
            Child = textBlock ?? throw new ArgumentNullException(nameof(textBlock)),
        });

    public static Border CreateErrorBanner(string text, string? name = null, INameScope? scope = null) =>
        CreateErrorBanner(CreateBannerText(text, IndustrialPalette.ErrorInkBrush), name, scope);

    public static Border CreateErrorBanner(TextBlock textBlock, string? name = null, INameScope? scope = null) =>
        DesignNameScope.Register(scope, new Border
        {
            Name = name,
            Background = IndustrialPalette.ErrorBackgroundBrush,
            BorderBrush = IndustrialPalette.ErrorBorderBrush,
            BorderThickness = new Thickness(5, 0, 0, 0),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 12, 0, 0),
            Child = textBlock ?? throw new ArgumentNullException(nameof(textBlock)),
        });

    public static Button CreateMenuRow(
        string label,
        MenuRowKind kind = MenuRowKind.Standard,
        double? width = null,
        string? name = null,
        INameScope? scope = null,
        Action? onClick = null)
    {
        var button = new Button { Name = name, Theme = IndustrialControlThemes.ContextualMenuRowButton, Content = label };
        if (width.HasValue) button.Width = width.Value;
        if (kind == MenuRowKind.Return) button.Padding = new Thickness(88, 0, 15, 0);
        else if (kind == MenuRowKind.Close)
        {
            button.Foreground = IndustrialPalette.PartMenuCloseRedBrush;
            button.FontSize = 65;
            button.FontWeight = FontWeight.Bold;
            button.Padding = new Thickness(129, 0, 0, 1);
        }
        else if (kind == MenuRowKind.Deferred)
        {
            button.IsEnabled = false;
            button.Padding = new Thickness(36, 0, 15, 1);
        }

        return WireButton(button, scope, onClick);
    }

    private static TextBlock CreateBannerText(string text, IBrush foreground) => new()
    {
        Text = text,
        FontSize = 18,
        FontFamily = new FontFamily(IndustrialPalette.DefaultFontFamily),
        Foreground = foreground,
        TextWrapping = TextWrapping.Wrap,
    };

    private static Button WireButton(Button button, INameScope? scope, Action? onClick)
    {
        DesignNameScope.Register(scope, button);
        if (onClick is not null) button.Click += (_, _) => onClick();
        return button;
    }
}
