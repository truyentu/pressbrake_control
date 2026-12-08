using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Registry;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed class KioskShellWindow : Window
{
    private readonly SolidColorBrush _legacyDarkBg = new(Color.FromRgb(16, 20, 26));
    private readonly SolidColorBrush _legacyHeaderBg = new(Color.FromRgb(28, 36, 48));
    private readonly SolidColorBrush _popupYellowBg = new(Color.FromRgb(245, 234, 88));
    private readonly TextBlock _headerStatus = new() { Name = "HeaderStatusText", Foreground = Brushes.White };
    private readonly TextBlock _pb12MessageText = new() { Name = "Pb12MessageBarText", Foreground = Brushes.Gold };
    private readonly TextBlock _shellPopupText = new() { Name = "ShellPopupText", Foreground = Brushes.Black, FontWeight = FontWeight.SemiBold };
    private readonly TextBlock _disconnectedText = new() { Foreground = Brushes.White, FontWeight = FontWeight.Bold };
    private readonly TextBlock _unknownText = new() { Foreground = Brushes.Black, FontWeight = FontWeight.Bold };
    private readonly Border _legacyHeaderBar, _disconnectedBanner, _unknownBanner, _shellPopupBanner, _cleaningOverlay;
    private readonly StackPanel _alertOverlayStack;
    private readonly ContentControl _pageHost = new() { Name = "MainPageHost" };
    private readonly Grid _body = new() { Name = "ShellBodyGrid", RowDefinitions = new("Auto,*") };
    private readonly TouchKeypadOverlayView _keypadOverlay;
    private readonly TextBlock _cleaningText, _cleaningCountdownText, _cleaningHintText;
    private readonly Button _cleaningStopBtn;
    private readonly DispatcherTimer _cleanTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private bool _subscribed, _closed;

    public KioskShellWindow(KioskShellViewModel viewModel, bool qaWindowMode = false)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ViewModel = viewModel;
        DataContext = viewModel;

        var scope = new NameScope();
        NameScope.SetNameScope(this, scope);

        Width = IndustrialPalette.ViewportWidth;
        Height = IndustrialPalette.ViewportHeight;
        MinWidth = Width;
        MaxWidth = Width;
        MinHeight = Height;
        MaxHeight = Height;
        ClientSize = new Size(Width, Height);
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = _legacyDarkBg;

        if (qaWindowMode)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(40, 20);
        }

        _disconnectedBanner = DesignNameScope.Register(scope, new Border
        {
            Name = "CoreDisconnectedBanner", Background = Brushes.Firebrick, Padding = new(12, 6), Child = _disconnectedText,
        });
        _unknownBanner = DesignNameScope.Register(scope, new Border
        {
            Name = "PendingUnknownBanner", Background = Brushes.Goldenrod, Padding = new(12, 6), Child = _unknownText,
        });

        var popConfirmBtn = DesignNameScope.Register(scope, new Button { Name = "ShellPopupConfirmBtn", Content = "✓", Foreground = Brushes.Black });
        popConfirmBtn.Click += (_, _) => _ = ViewModel.Messages.ConfirmPopupHeadAsync();

        _shellPopupBanner = DesignNameScope.Register(scope, new Border
        {
            Name = "ShellPopupBanner",
            Background = _popupYellowBg,
            Padding = new(12, 6),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                Children = { DesignNameScope.Register(scope, _shellPopupText), popConfirmBtn },
            },
        });

        _keypadOverlay = DesignNameScope.Register(scope, new TouchKeypadOverlayView(viewModel));

        var font = new FontFamily(IndustrialPalette.DefaultFontFamily);
        _cleaningText = DesignNameScope.Register(scope, new TextBlock
        {
            Name = "ScreenCleaningText", Foreground = IndustrialPalette.WhiteBrush, FontSize = 34, FontFamily = font, HorizontalAlignment = HorizontalAlignment.Center,
        });
        _cleaningCountdownText = new TextBlock
        {
            Foreground = IndustrialPalette.WhiteBrush, FontSize = 100, FontWeight = FontWeight.Bold, FontFamily = font, HorizontalAlignment = HorizontalAlignment.Center,
        };
        _cleaningHintText = new TextBlock
        {
            Foreground = IndustrialPalette.WhiteBrush, FontSize = 26, FontFamily = font, HorizontalAlignment = HorizontalAlignment.Center,
        };
        _cleaningStopBtn = DesignNameScope.Register(scope, new Button
        {
            Name = "CleaningEmergencyStopBtn",
            Theme = IndustrialControlThemes.TileButton,
            Background = Brushes.Firebrick,
            Foreground = IndustrialPalette.WhiteBrush,
            FontSize = 20,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new(24),
            Padding = new(24, 14),
        });
        _cleaningStopBtn.Click += (_, _) => _ = ViewModel.RequestCorrelatedStopAsync();

        var cleaningCenter = new StackPanel
        {
            Spacing = 24,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _cleaningText, _cleaningCountdownText, _cleaningHintText },
        };
        _cleaningOverlay = DesignNameScope.Register(scope, new Border
        {
            Name = "ScreenCleaningOverlay",
            Background = IndustrialPalette.CleaningBackgroundBrush,
            IsHitTestVisible = true,
            Child = new Grid { Children = { cleaningCenter, _cleaningStopBtn } },
        });

        DesignNameScope.Register(scope, _headerStatus);
        DesignNameScope.Register(scope, _pb12MessageText);
        DesignNameScope.Register(scope, _pageHost);
        DesignNameScope.Register(scope, _body);

        var bannerBtn = DesignNameScope.Register(scope, new Button
        {
            Name = "Pb12BannerButton", Padding = new(4, 0), Background = Brushes.Transparent, Content = _pb12MessageText,
        });
        bannerBtn.Click += (_, _) => ViewModel.OpenMessagesFromBanner();

        _legacyHeaderBar = new Border
        {
            Background = _legacyHeaderBg,
            Padding = new(12, 8),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Children = { _headerStatus, bannerBtn } },
        };

        _alertOverlayStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Top,
            ZIndex = 10,
            Children = { _disconnectedBanner, _unknownBanner, _shellPopupBanner },
        };

        var pageLayer = new Grid { Children = { _pageHost, _alertOverlayStack } };
        Grid.SetRow(_legacyHeaderBar, 0);
        Grid.SetRow(pageLayer, 1);
        _body.Children.Add(_legacyHeaderBar);
        _body.Children.Add(pageLayer);

        Content = new Grid { Width = Width, Height = Height, Children = { _body, _keypadOverlay, _cleaningOverlay } };

        KeyDown += (_, e) => HandleShellKeyDown(e);
        _cleanTimer.Tick += (_, _) => ViewModel.ScreenCleaning.Tick();
        Opened += (_, _) => AttachShell();
        AttachedToVisualTree += (_, _) => AttachShell();
        DetachedFromVisualTree += (_, _) => DetachShell();
        Closed += (_, _) => { _closed = true; DetachShell(); };
        RefreshShell();
    }

    public KioskShellViewModel ViewModel { get; }

    private void AttachShell()
    {
        if (_closed || _subscribed) return;
        ViewModel.PropertyChanged += OnShellPropertyChanged;
        _subscribed = true;
        RefreshShell();
    }

    private void DetachShell()
    {
        if (_subscribed) { ViewModel.PropertyChanged -= OnShellPropertyChanged; _subscribed = false; }
        _cleanTimer.Stop();
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) RefreshShell();
        else Dispatcher.UIThread.Post(RefreshShell);
    }

    private void RefreshShell()
    {
        var loc = ViewModel.Localizer;
        bool isEn = loc.CurrentLanguage == "EN";
        bool cleaning = ViewModel.ScreenCleaning.IsActive;
        bool showPop = ViewModel.Messages.ActivePopup is not null && ViewModel.CurrentScreenId != "PB12";
        bool isFullBleed = ScreenModuleRegistry.IsFullBleedScreen(ViewModel.CurrentScreenId, ViewModel.CurrentPageViewModel);

        RequestedThemeVariant = isFullBleed ? ThemeVariant.Light : ThemeVariant.Dark;
        Background = isFullBleed ? IndustrialPalette.CanvasGrayBrush : _legacyDarkBg;
        _legacyHeaderBar.IsVisible = !isFullBleed;

        _alertOverlayStack.HorizontalAlignment = isFullBleed ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        _alertOverlayStack.Width = isFullBleed ? IndustrialPalette.ContentWidth : double.NaN;
        _alertOverlayStack.Margin = isFullBleed
            ? new Thickness(IndustrialPalette.LeftRailWidth, IndustrialPalette.TopBarHeight, 0, 0)
            : default;

        _headerStatus.Text =
            $"{ViewModel.CurrentScreenId} | {ViewModel.CurrentProfileCode} | "
            + $"{ViewModel.OperatingMode} | {ViewModel.CurrentRole} | {loc.CurrentLanguage}";
        _pb12MessageText.Text = ViewModel.Messages.GetBannerText(loc.CurrentLanguage)
            ?? (ViewModel.TopActiveMessage is { } m ? (isEn ? m.TitleEn : m.TitleVi) : loc["banner.ready"]);

        _disconnectedText.Text = loc["banner.disconnected"];
        _disconnectedBanner.IsVisible = ViewModel.IsCoreDisconnected;
        _unknownText.Text = loc["banner.unknown"];
        _unknownBanner.IsVisible = ViewModel.HasPendingUnknown;
        _shellPopupBanner.IsVisible = showPop;
        _shellPopupText.Text = showPop ? ViewModel.Messages.FormatPopupDisplayText(loc.CurrentLanguage) : string.Empty;

        _body.IsEnabled = !cleaning;
        _keypadOverlay.IsEnabled = !cleaning;
        _pageHost.Content = ViewModel.CurrentPageViewModel;
        _keypadOverlay.Refresh();

        _cleaningText.Text = loc["clean.title"];
        _cleaningCountdownText.Text = ViewModel.ScreenCleaning.RemainingSeconds.ToString(CultureInfo.InvariantCulture);
        _cleaningHintText.Text = isEn
            ? "Touch temporarily locked · Exits after 10 seconds"
            : "Tạm khóa chạm · Tự thoát sau 10 giây";
        _cleaningStopBtn.Content = loc["pb09.stop"];
        _cleaningStopBtn.IsEnabled = true;
        _cleaningOverlay.IsVisible = cleaning;

        if (!_closed && cleaning && !_cleanTimer.IsEnabled) _cleanTimer.Start();
        else if (!cleaning && _cleanTimer.IsEnabled) _cleanTimer.Stop();
    }

    private void HandleShellKeyDown(KeyEventArgs e)
    {
        if (e.Handled || ViewModel.Keypad.IsOpen || ViewModel.ScreenCleaning.IsActive) return;

        if (ViewModel.CurrentPageViewModel is Pb12MessagesViewModel p12)
        {
            if (e.Key == Key.Enter && ViewModel.Messages.ActivePopup is not null) { _ = p12.ConfirmPopupAsync(); e.Handled = true; }
            else if (e.Key == Key.Escape) { p12.HandleEscape(); e.Handled = true; }
            return;
        }

        if (ViewModel.Messages.ActivePopup is not null)
        {
            if (e.Key == Key.Enter) { _ = ViewModel.Messages.ConfirmPopupHeadAsync(); e.Handled = true; }
            else if (e.Key == Key.Escape) { ViewModel.Messages.DismissPopupHeadEscape(); e.Handled = true; }
            return;
        }

        if (e.Key != Key.Escape) return;

        switch (ViewModel.CurrentPageViewModel)
        {
            case Pb01Preview2D3DViewModel pv: pv.CloseOverlay(); e.Handled = true; break;
            case TransferViewModel tr:
                if (tr.Phase == "STAGING") tr.CancelStaging(); else if (!tr.IsStagingOrCommitting) tr.NavigateBack();
                e.Handled = true; break;
            case BackupRestoreViewModel br:
                if (br.HasActiveStaging) br.CancelPreview(); else if (!br.IsCommitting) br.NavigateBack();
                e.Handled = true; break;
            case InformationViewModel inf:
                if (inf.IsDetailOpen) inf.CloseDetail(); else inf.NavigateBack();
                e.Handled = true; break;
            case StatisticsViewModel st: st.HandleEscape(); e.Handled = true; break;
            case ServiceLogsViewModel sl: sl.HandleEscape(); e.Handled = true; break;
            case ParametersQuitViewModel pq: _ = pq.HandleEscapeAsync(); e.Handled = true; break;
        }
    }
}
