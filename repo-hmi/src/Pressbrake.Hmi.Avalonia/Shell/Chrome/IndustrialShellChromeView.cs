using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;

namespace Pressbrake.Hmi.Avalonia.Shell.Chrome;

public sealed record IndustrialShellChromeNames(
    string? PbName = null,
    string? NextName = null,
    string? PrevName = null,
    string? StatusName = null,
    string? MenuName = null,
    string? CaptureZoneName = null,
    string? ClockName = null,
    string? TopBannerName = null);

/// <summary>
/// Reusable 1280x800 industrial outer chrome (left teal rail, top message bar,
/// bottom status footer, body host, and overlay host) matching PB01-B03 panel.css.
/// </summary>
public sealed class IndustrialShellChromeView : UserControl
{
    private const long HoldThresholdMs = 2_000;
    private readonly KioskShellViewModel _shell;
    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    public IndustrialShellChromeView(
        KioskShellViewModel shell,
        INameScope? scope = null,
        IndustrialShellChromeNames? names = null)
    {
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        Width = IndustrialPalette.ViewportWidth;
        Height = IndustrialPalette.ViewportHeight;

        var font = new FontFamily(IndustrialPalette.DefaultFontFamily);
        var root = new Canvas
        {
            Width = IndustrialPalette.ViewportWidth,
            Height = IndustrialPalette.ViewportHeight,
            Background = IndustrialPalette.CanvasGrayBrush,
            ClipToBounds = true,
        };

        BodyHost = new ContentControl { Width = Width, Height = Height };
        root.Children.Add(BodyHost);

        Place(root, new Border
        {
            Width = IndustrialPalette.LeftRailWidth,
            Height = IndustrialPalette.ViewportHeight,
            Background = IndustrialPalette.RailTealBrush,
        }, 0, 0);

        PbEmblemButton = CreateRailButton(names?.PbName, 72, 72, "PB", scope,
            foreground: IndustrialPalette.WhiteBrush, borderBrush: IndustrialPalette.WhiteBrush,
            borderThickness: new(5), cornerRadius: new(36), fontSize: 30, fontWeight: FontWeight.SemiBold);
        PbEmblemButton.Click += (_, _) => OnPbClick?.Invoke();
        Place(root, PbEmblemButton, 14, 22);

        NextButton = CreateRailButton(names?.NextName, 86, 100,
            new IndustrialSvgIcon(IndustrialSvgIcons.RailNext, IndustrialPalette.RailIconInkBrush, 56, 56), scope);
        NextButton.Click += (_, _) => OnNextClick?.Invoke();
        Place(root, NextButton, 7, 125);

        PrevButton = CreateRailButton(names?.PrevName, 86, 70,
            new IndustrialSvgIcon(IndustrialSvgIcons.RailPrev, IndustrialPalette.RailIconInkBrush, 36, 36), scope);
        PrevButton.Click += (_, _) => OnPrevClick?.Invoke();
        Place(root, PrevButton, 7, 254);

        StatusButton = CreateRailButton(names?.StatusName, 86, 100,
            new IndustrialSvgIcon(IndustrialSvgIcons.RailStatus, IndustrialPalette.RailIconInkBrush, 52, 52), scope);
        WireHoldOrClick(StatusButton, () => _shell.NowMonoMs, () => OnStatusClick?.Invoke(), () => OnStatusHold2s?.Invoke());
        Place(root, StatusButton, 7, 330);

        MenuButton = CreateRailButton(names?.MenuName, 86, 100,
            new IndustrialSvgIcon(IndustrialSvgIcons.RailMenu, IndustrialPalette.RailIconInkBrush, 52, 52), scope);
        MenuButton.Click += (_, _) => OnMenuClick?.Invoke();
        Place(root, MenuButton, 7, 657);

        CaptureZoneButton = CreateRailButton(names?.CaptureZoneName, IndustrialPalette.LeftRailWidth, 10, null, scope,
            background: IndustrialPalette.RailTealBrush);
        WireHoldOrClick(CaptureZoneButton, () => _shell.NowMonoMs, () => OnCaptureClick?.Invoke(), () => OnCaptureHold2s?.Invoke());
        Place(root, CaptureZoneButton, 0, 758);

        ClockButton = CreateRailButton(names?.ClockName, IndustrialPalette.LeftRailWidth, 32, string.Empty, scope,
            foreground: IndustrialPalette.ClockInkBrush, fontSize: 14);
        ClockButton.Click += (_, _) => OnClockClick?.Invoke();
        Place(root, ClockButton, 0, 768);

        TopBannerText = new TextBlock
        {
            Foreground = IndustrialPalette.BarInkBrush,
            FontSize = 14,
            FontFamily = font,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        TopBannerButton = DesignNameScope.Register(scope, new Button
        {
            Name = names?.TopBannerName,
            Theme = IndustrialControlThemes.FlatButton,
            Width = IndustrialPalette.ContentWidth,
            Height = IndustrialPalette.TopBarHeight,
            Background = IndustrialPalette.RailTealBrush,
            Foreground = IndustrialPalette.BarInkBrush,
            Padding = new Thickness(10, 4),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = TopBannerText,
        });
        TopBannerButton.Click += (_, _) =>
        {
            if (OnTopBannerClick is not null) OnTopBannerClick();
            else _shell.OpenMessagesFromBanner();
        };
        Place(root, TopBannerButton, IndustrialPalette.LeftRailWidth, 0);

        FooterLeftText = CreateFooterText(font, HorizontalAlignment.Left);
        FooterCenterText = CreateFooterText(font, HorizontalAlignment.Center);
        FooterRightText = CreateFooterText(font, HorizontalAlignment.Right);

        var footerGrid = new Grid { ColumnDefinitions = new("*,Auto,*") };
        Grid.SetColumn(FooterLeftText, 0);
        Grid.SetColumn(FooterCenterText, 1);
        Grid.SetColumn(FooterRightText, 2);
        footerGrid.Children.Add(FooterLeftText);
        footerGrid.Children.Add(FooterCenterText);
        footerGrid.Children.Add(FooterRightText);

        Place(root, new Border
        {
            Width = IndustrialPalette.ContentWidth,
            Height = IndustrialPalette.BottomBarHeight,
            Background = IndustrialPalette.RailTealBrush,
            Padding = new Thickness(12, 0),
            Child = footerGrid,
        }, IndustrialPalette.LeftRailWidth, IndustrialPalette.ViewportHeight - IndustrialPalette.BottomBarHeight);

        OverlayHost = new Canvas { Width = Width, Height = Height };
        root.Children.Add(OverlayHost);
        Content = root;

        _clockTimer.Tick += (_, _) => RefreshClock();
        AttachedToVisualTree += (_, _) => { Refresh(_shell); _clockTimer.Start(); };
        DetachedFromVisualTree += (_, _) => _clockTimer.Stop();
        Refresh(_shell);
    }

    public ContentControl BodyHost { get; }
    public Canvas OverlayHost { get; }
    public Button PbEmblemButton { get; }
    public Button NextButton { get; }
    public Button PrevButton { get; }
    public Button StatusButton { get; }
    public Button MenuButton { get; }
    public Button CaptureZoneButton { get; }
    public Button ClockButton { get; }
    public Button TopBannerButton { get; }
    public TextBlock TopBannerText { get; }
    public TextBlock FooterLeftText { get; }
    public TextBlock FooterCenterText { get; }
    public TextBlock FooterRightText { get; }

    public Action? OnPbClick { get; set; }
    public Action? OnNextClick { get; set; }
    public Action? OnPrevClick { get; set; }
    public Action? OnStatusClick { get; set; }
    public Action? OnStatusHold2s { get; set; }
    public Action? OnMenuClick { get; set; }
    public Action? OnCaptureClick { get; set; }
    public Action? OnCaptureHold2s { get; set; }
    public Action? OnClockClick { get; set; }
    public Action? OnTopBannerClick { get; set; }

    public void Refresh(KioskShellViewModel shell)
    {
        var loc = shell.Localizer;
        bool isEn = loc.CurrentLanguage == "EN";

        string? activeMsg = shell.Messages.GetBannerText(loc.CurrentLanguage)
            ?? (shell.TopActiveMessage is { } msg ? (isEn ? msg.TitleEn : msg.TitleVi) : null);
        TopBannerText.Text = activeMsg ?? (isEn
            ? "SIMULATION · Calculation and position datum unavailable"
            : "MÔ PHỎNG · Chưa có mô hình tính và mốc vị trí");

        bool ready = shell.WorkingPart?.MachineReady ?? false;
        FooterLeftText.Text = isEn
            ? (ready ? "Simulation model ready" : "Position unavailable · Not ready")
            : (ready ? "Mô phỏng sẵn sàng" : "Vị trí chưa có mẫu · Chưa sẵn sàng");
        FooterCenterText.Text = isEn ? "Correction ≠ nominal" : "Hiệu chỉnh ≠ danh nghĩa";

        string profileLabel = shell.CurrentProfileCode == "Y" ? "Y" : "Y1–Y2";
        FooterRightText.Text = $"{profileLabel} · {shell.OperatingMode}";
        RefreshClock();
    }

    public void RefreshClock() =>
        ClockButton.Content = _shell.Preferences.GetDisplayWallTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    private static Button CreateRailButton(
        string? name, double width, double height, object? content, INameScope? scope,
        IBrush? background = null, IBrush? foreground = null, IBrush? borderBrush = null,
        Thickness? borderThickness = null, CornerRadius? cornerRadius = null,
        double? fontSize = null, FontWeight? fontWeight = null)
    {
        var btn = new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.FlatButton,
            Width = width,
            Height = height,
            Content = content,
        };
        if (background is not null) btn.Background = background;
        if (foreground is not null) btn.Foreground = foreground;
        if (borderBrush is not null) btn.BorderBrush = borderBrush;
        if (borderThickness.HasValue) btn.BorderThickness = borderThickness.Value;
        if (cornerRadius.HasValue) btn.CornerRadius = cornerRadius.Value;
        if (fontSize.HasValue) btn.FontSize = fontSize.Value;
        if (fontWeight.HasValue) btn.FontWeight = fontWeight.Value;
        return DesignNameScope.Register(scope, btn);
    }

    private static TextBlock CreateFooterText(FontFamily font, HorizontalAlignment align) => new()
    {
        Foreground = IndustrialPalette.BarInkBrush,
        FontSize = 13,
        FontFamily = font,
        HorizontalAlignment = align,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static void Place(Canvas host, Control control, double left, double top)
    {
        Canvas.SetLeft(control, left);
        Canvas.SetTop(control, top);
        host.Children.Add(control);
    }

    private static void WireHoldOrClick(Button button, Func<long> clockMs, Action onShortClick, Action onHold2s)
    {
        bool holding = false;
        long holdStartMs = 0;
        bool suppressNextClick = false;

        button.AddHandler(InputElement.PointerPressedEvent, (_, _) =>
        {
            holding = true;
            holdStartMs = clockMs();
        }, RoutingStrategies.Tunnel);

        button.AddHandler(InputElement.PointerReleasedEvent, (_, _) =>
        {
            if (holding && clockMs() - holdStartMs >= HoldThresholdMs)
            {
                holding = false;
                suppressNextClick = true;
                onHold2s();
            }
            else holding = false;
        }, RoutingStrategies.Tunnel);

        button.PointerCaptureLost += (_, _) => holding = false;
        button.Click += (_, _) =>
        {
            if (suppressNextClick) { suppressNextClick = false; return; }
            onShortClick();
        };
    }
}
