using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Shell.Chrome;

/// <summary>
/// Full-width 1280x800 Explorer frame with 28px top/bottom teal bars, no left rail,
/// 1280x744 light body host, and full-viewport modal overlay host (PB02, TRANSFER, BACKUP-RESTORE).
/// </summary>
public sealed class ExplorerTopBottomFrameView : UserControl
{
    public const double BarHeight = 28;
    public const double BodyHeight = Pal.ViewportHeight - (BarHeight * 2);

    public ExplorerTopBottomFrameView(INameScope? scope = null, string? topLeftName = null, string? topRightName = null)
    {
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;
        var font = new FontFamily(Pal.DefaultFontFamily);
        var root = new Canvas
        {
            Width = Pal.ViewportWidth, Height = Pal.ViewportHeight,
            Background = Pal.ExplorerCanvasBrush, ClipToBounds = true,
        };

        TopLeftText = DesignNameScope.Register(scope, WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Left, topLeftName));
        TopRightText = DesignNameScope.Register(scope, WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Right, topRightName));
        var topGrid = new Grid { ColumnDefinitions = new("*,Auto") };
        Grid.SetColumn(TopLeftText, 0);
        Grid.SetColumn(TopRightText, 1);
        topGrid.Children.Add(TopLeftText);
        topGrid.Children.Add(TopRightText);

        WorkspaceFrameHelpers.Place(root, new Border
        {
            Width = Pal.ViewportWidth, Height = BarHeight, Background = Pal.RailTealBrush,
            Padding = new Thickness(12, 0), Child = topGrid,
        }, 0, 0);

        BodyHost = new ContentControl
        {
            Width = Pal.ViewportWidth, Height = BodyHeight, Background = Pal.ExplorerCanvasBrush,
        };
        WorkspaceFrameHelpers.Place(root, BodyHost, 0, BarHeight);

        FooterLeftText = WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Left);
        FooterCenterText = WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Center);
        FooterRightText = WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Right);
        WorkspaceFrameHelpers.Place(
            root,
            WorkspaceFrameHelpers.CreateFooterBar(FooterLeftText, FooterCenterText, FooterRightText, BarHeight),
            0, Pal.ViewportHeight - BarHeight);

        OverlayHost = new Canvas { Width = Pal.ViewportWidth, Height = Pal.ViewportHeight };
        root.Children.Add(OverlayHost);
        Content = root;
    }

    public ContentControl BodyHost { get; }
    public Canvas OverlayHost { get; }
    public TextBlock TopLeftText { get; }
    public TextBlock TopRightText { get; }
    public TextBlock FooterLeftText { get; }
    public TextBlock FooterCenterText { get; }
    public TextBlock FooterRightText { get; }

    public void RefreshStatusFooter(KioskShellViewModel shell) =>
        WorkspaceFrameHelpers.ApplyStatusFooter(shell, FooterLeftText, FooterCenterText, FooterRightText);
}

/// <summary>
/// 1280x800 Service frame with 64px teal left rail, 44x44 bordered back button at (10, 716),
/// 28px top breadcrumb bar, 1216x744 ice-slate body host, 28px footer, and overlay host.
/// </summary>
public sealed class ServiceSlimChromeView : UserControl
{
    public const double BarHeight = 28;
    public const double BodyWidth = Pal.ViewportWidth - Pal.ServiceSlimRailWidth;
    public const double BodyHeight = Pal.ViewportHeight - (BarHeight * 2);

    private static readonly IBrush BackBorderBrush = new ImmutableSolidColorBrush(Color.FromRgb(0xB8, 0xDC, 0xE2));

    public ServiceSlimChromeView(INameScope? scope = null, string? backButtonName = null, string? breadcrumbName = null)
    {
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;
        var font = new FontFamily(Pal.DefaultFontFamily);
        var root = new Canvas
        {
            Width = Pal.ViewportWidth, Height = Pal.ViewportHeight,
            Background = Pal.ServiceCanvasBrush, ClipToBounds = true,
        };

        WorkspaceFrameHelpers.Place(root, new Border
        {
            Width = Pal.ServiceSlimRailWidth, Height = Pal.ViewportHeight, Background = Pal.RailTealBrush,
        }, 0, 0);

        BodyHost = new ContentControl
        {
            Width = BodyWidth, Height = BodyHeight, Background = Pal.ServiceCanvasBrush,
        };
        WorkspaceFrameHelpers.Place(root, BodyHost, Pal.ServiceSlimRailWidth, BarHeight);

        BreadcrumbText = DesignNameScope.Register(
            scope, WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Left, breadcrumbName));
        WorkspaceFrameHelpers.Place(root, new Border
        {
            Width = Pal.ViewportWidth, Height = BarHeight, Background = Pal.RailTealBrush,
            Padding = new Thickness(12, 0), Child = BreadcrumbText,
        }, 0, 0);

        FooterLeftText = WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Left);
        FooterCenterText = WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Center);
        FooterRightText = WorkspaceFrameHelpers.CreateBarText(font, HorizontalAlignment.Right);
        WorkspaceFrameHelpers.Place(
            root,
            WorkspaceFrameHelpers.CreateFooterBar(FooterLeftText, FooterCenterText, FooterRightText, BarHeight),
            0, Pal.ViewportHeight - BarHeight);

        BackButton = DesignNameScope.Register(scope, new Button
        {
            Name = backButtonName, Theme = IndustrialControlThemes.FlatButton,
            Width = 44, Height = 44, Background = Pal.RailTealBrush,
            BorderBrush = BackBorderBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3), Foreground = Pal.WhiteBrush, FontSize = 22, Content = "↶",
        });
        BackButton.Click += (_, _) => OnBackClick?.Invoke();
        WorkspaceFrameHelpers.Place(root, BackButton, 10, 716);

        OverlayHost = new Canvas { Width = Pal.ViewportWidth, Height = Pal.ViewportHeight };
        root.Children.Add(OverlayHost);
        Content = root;
    }

    public ContentControl BodyHost { get; }
    public Canvas OverlayHost { get; }
    public Button BackButton { get; }
    public TextBlock BreadcrumbText { get; }
    public TextBlock FooterLeftText { get; }
    public TextBlock FooterCenterText { get; }
    public TextBlock FooterRightText { get; }

    public Action? OnBackClick { get; set; }

    public void RefreshStatusFooter(KioskShellViewModel shell) =>
        WorkspaceFrameHelpers.ApplyStatusFooter(shell, FooterLeftText, FooterCenterText, FooterRightText);
}

/// <summary>
/// Manages dynamic <see cref="NameScope"/> rebuilds across a migrated feature surface and its
/// Strangler <c>Pages/*View</c> facade so both stay synchronized after regenerating row controls.
/// </summary>
public sealed class DynamicScopeBinder
{
    private readonly Control _surfaceOwner;
    private readonly Control? _facadeOwner;
    private readonly List<Control> _statics = [];
    private NameScope _currentScope;

    public DynamicScopeBinder(Control surfaceOwner, Control? facadeOwner = null)
    {
        _surfaceOwner = surfaceOwner ?? throw new ArgumentNullException(nameof(surfaceOwner));
        _facadeOwner = facadeOwner;
        _currentScope = new NameScope();
        Attach(_currentScope);
    }

    public NameScope CurrentScope => _currentScope;

    public T RegisterStatic<T>(T control) where T : Control
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!_statics.Contains(control)) _statics.Add(control);
        return DesignNameScope.Register(_currentScope, control);
    }

    public NameScope RebuildScope()
    {
        var next = new NameScope();
        foreach (var control in _statics) DesignNameScope.Register(next, control);
        _currentScope = next;
        Attach(next);
        return next;
    }

    public static T RegisterDynamic<T>(INameScope scope, T control) where T : Control
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(control);
        return DesignNameScope.Register(scope, control);
    }

    private void Attach(NameScope scope)
    {
        NameScope.SetNameScope(_surfaceOwner, scope);
        if (_facadeOwner is not null) NameScope.SetNameScope(_facadeOwner, scope);
    }
}

internal static class WorkspaceFrameHelpers
{
    public static TextBlock CreateBarText(FontFamily font, HorizontalAlignment align, string? name = null) => new()
    {
        Name = name, Foreground = Pal.BarInkBrush, FontSize = 13, FontFamily = font,
        HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    public static Border CreateFooterBar(TextBlock left, TextBlock center, TextBlock right, double height)
    {
        var grid = new Grid { ColumnDefinitions = new("*,Auto,*") };
        Grid.SetColumn(left, 0);
        Grid.SetColumn(center, 1);
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(center);
        grid.Children.Add(right);

        return new Border
        {
            Width = Pal.ViewportWidth, Height = height, Background = Pal.RailTealBrush,
            Padding = new Thickness(12, 0), Child = grid,
        };
    }

    public static void ApplyStatusFooter(KioskShellViewModel shell, TextBlock left, TextBlock center, TextBlock right)
    {
        bool isEn = shell.Localizer.CurrentLanguage == "EN";
        bool ready = shell.WorkingPart?.MachineReady ?? false;
        left.Text = isEn
            ? (ready ? "Simulation model ready" : "Position unavailable · Not ready")
            : (ready ? "Mô phỏng sẵn sàng" : "Vị trí chưa có mẫu · Chưa sẵn sàng");
        center.Text = shell.CurrentRole == Pressbrake.Contracts.Dto.UserRole.Service
            ? (isEn ? "SERVICE UNLOCKED" : "ĐÃ MỞ KHÓA DỊCH VỤ")
            : (isEn ? "Operator mode" : "Chế độ vận hành");
        string profile = shell.CurrentProfileCode == "Y" ? "Y" : "Y1–Y2";
        right.Text = $"{profile} · {shell.OperatingMode}";
    }

    public static void Place(Canvas host, Control control, double left, double top)
    {
        Canvas.SetLeft(control, left);
        Canvas.SetTop(control, top);
        host.Children.Add(control);
    }
}
