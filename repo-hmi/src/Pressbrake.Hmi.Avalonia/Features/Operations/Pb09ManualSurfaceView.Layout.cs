using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Themes = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialControlThemes;

namespace Pressbrake.Hmi.Avalonia.Features.Operations;

public sealed partial class Pb09ManualSurfaceView
{
    private static readonly IBrush Live3DHdrBg = new ImmutableSolidColorBrush(Color.FromRgb(0x16, 0x22, 0x2D));

    private void InitLive3D(INameScope s, NativePressbrakeSceneStore? nativeStore, NativeSimStreamClient? streamClient)
    {
        _live3dViewport = Reg(s, new OpenGlScene3DControl(_vm.Shell.GpuBudget) { Name = "Pb09_Live3DViewport", IsVisible = false });
        _live3dHudText = Reg(s, Txt("Pb09_Live3DHudText", 11, Pal.WhiteBrush, FontWeight.SemiBold));
        if (_twinBar.Config.Enabled || nativeStore is not null)
        {
            _live3dStore = nativeStore ?? new NativePressbrakeSceneStore();
            _live3dViewport.AttachNativeStore(_live3dStore);
            if (streamClient is not null) { _live3dClient = streamClient; _ownsLive3dClient = false; }
            else if (_twinBar.Config.Enabled) { _live3dClient = new NativeSimStreamClient(_twinBar.Config, _live3dStore); _ownsLive3dClient = true; }
        }
        _live3dToggleBtn = BuildLive3DToggleBtn(s);
        _live3dPanel = BuildLive3DPanel(s);
    }

    public void ToggleLive3D(bool? open = null)
    {
        if (!_twinBar.Config.Enabled && _live3dStore is null) return;
        _isLive3dOpen = open ?? !_isLive3dOpen;
        _live3dPanel.IsVisible = _isLive3dOpen;
        _live3dViewport.IsVisible = _isLive3dOpen;
        if (_isLive3dOpen) _live3dClient?.StartStreaming();
        else { _live3dViewport.ReleaseReservation(); if (_ownsLive3dClient && _live3dClient is not null) _ = _live3dClient.StopStreamingAsync(); }
        Refresh();
    }

    private Canvas BuildCanvas(Button forceBtn, Button upClamp, Button loClamp, Button crown, Button rightTab)
    {
        var c = new Canvas { Width = Width, Height = Height, Background = Pal.CanvasGrayBrush };
        Place(c, _title, 114, 36);
        Place(c, _beamUpBtn, 114, 66);

        var beamRead = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 36,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { _beamY, _beamY1, _beamY2 }
        };
        Place(c, new Border { Width = 500, Child = beamRead }, 363, 74);
        Place(c, _scopeLinkBtn, 498, 128);
        Place(c, _scopeY1Btn, 498, 198);
        Place(c, _scopeY2Btn, 498, 260);

        var forceRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { _forceLbl, _forceText, forceBtn }
        };
        Place(c, new Border { Width = 340, Child = forceRow }, 443, 344);
        Place(c, new Border { Width = 1164, Height = 1.5, Background = DividerBrush }, 108, 396);
        Place(c, upClamp, 256, 434);
        Place(c, loClamp, 256, 548);

        var axisStrip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var ab in _axisBtns) axisStrip.Children.Add(ab);
        Place(c, axisStrip, 425, 446);
        Place(c, crown, 996, 452);
        Place(c, rightTab, 1248, 516);
        _axisActual.Width = 380;
        Place(c, _axisActual, 423, 544);
        Place(c, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { _minusBtn, _plusBtn } }, 442, 636);
        Place(c, _statusLine, 116, 744);
        if (_twinBar.Config.Enabled || _live3dStore is not null)
        {
            Place(c, _live3dToggleBtn, 1020, 34);
            Place(c, _live3dPanel, 876, 82);
        }
        if (_twinBar.Config.Enabled) Place(c, _twinBar, 1124, 34);
        return c;
    }

    private Button BuildLive3DToggleBtn(INameScope s)
    {
        var b = Reg(s, new Button
        {
            Name = "Pb09_Live3DToggleBtn",
            Theme = Themes.TileButton,
            Width = 96,
            Height = 34,
            Background = Pal.BottomTileTealBrush,
            Foreground = Pal.WhiteBrush,
            FontSize = 13,
            FontWeight = FontWeight.Bold,
            Content = "3D LIVE",
            IsVisible = _twinBar.Config.Enabled || _live3dStore is not null,
        });
        b.Click += (_, _) => ToggleLive3D();
        return b;
    }

    private Border BuildLive3DPanel(INameScope s)
    {
        var hdr = new Border
        {
            Background = Live3DHdrBg,
            Padding = new Thickness(8, 4),
            Child = _live3dHudText,
        };
        var body = new Grid { RowDefinitions = new("Auto,*") };
        Grid.SetRow(hdr, 0);
        Grid.SetRow(_live3dViewport, 1);
        body.Children.Add(hdr);
        body.Children.Add(_live3dViewport);
        return Reg(s, new Border
        {
            Name = "Pb09_Live3DPanel",
            Width = 382,
            Height = 296,
            BorderBrush = Pal.DialogBorderBrush,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            IsVisible = false,
            Child = body,
        });
    }

    private Border BuildMenuModal(INameScope s)
    {
        var panel = Reg(s, new StackPanel
        {
            Name = "Pb09_ManualMenuButtonsPanel",
            Spacing = 10,
            Margin = new(0, 12, 0, 0),
            Children = { _menuRetBtn, _menuStatBtn, _menuCloseBtn }
        });
        var card = new Border
        {
            Width = 388,
            Background = Pal.DialogBackgroundBrush,
            BorderBrush = Pal.DialogBorderBrush,
            BorderThickness = new(2),
            CornerRadius = new(3),
            Padding = new(18),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new(8, 0, 0, 74),
            Child = new StackPanel { Spacing = 4, Children = { _menuHeaderText, _menuSubText, panel } },
        };
        return Reg(s, new Border
        {
            Name = "Pb09_ManualMenuModal",
            Width = Pal.ContentWidth,
            Height = Pal.ContentHeight,
            Background = Pal.ModalVeilBrush,
            Child = card
        });
    }

    private Button HoldBtn(INameScope s, string name, object content, Func<(string Target, string Dir)> spec)
    {
        var b = Reg(s, new Button { Name = name, Theme = Themes.TileButton, Content = content });
        b.AddHandler(PointerPressedEvent, (_, e) => { var (t, d) = spec(); _vm.BeginHold(e.Pointer.Id, t, d); }, RoutingStrategies.Tunnel, true);
        b.AddHandler(PointerReleasedEvent, (_, e) => _vm.ReleaseHold(e.Pointer.Id, "POINTER_UP"), RoutingStrategies.Tunnel, true);
        b.AddHandler(PointerCaptureLostEvent, (_, e) => _vm.ReleaseHold(e.Pointer.Id, "CAPTURE_LOST"), RoutingStrategies.Tunnel, true);
        b.AddHandler(PointerExitedEvent, (_, e) => _vm.ReleaseHold(e.Pointer.Id, "POINTER_EXITED"), RoutingStrategies.Tunnel, true);
        b.LostFocus += (_, _) => _vm.TerminateHold("FOCUS_LOST");
        return b;
    }

    private Button MenuBtn(INameScope s, string name, string text, Action click)
    {
        var b = Reg(s, new Button
        {
            Name = name,
            Theme = Themes.TileButton,
            Height = 54,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new(18, 0),
            Background = Pal.OptionTealBrush,
            Foreground = Pal.WhiteBrush,
            FontSize = 21,
            Content = text,
        });
        b.Click += (_, _) => click();
        return b;
    }

    private static void StyleJogBtn(Button b, CornerRadius r)
    {
        b.Width = 170; b.Height = 104; b.FontSize = 64;
        b.FontWeight = FontWeight.Bold; b.Foreground = Pal.WhiteBrush; b.CornerRadius = r;
    }

    private static Button Gated(INameScope s, string name, object content, double w, double h, double fs, Action tap)
    {
        var b = Reg(s, new Button
        {
            Name = name, Theme = Themes.FlatButton, Width = w, Height = h, FontSize = fs,
            Foreground = Pal.EdgeInkBrush, Content = content, IsEnabled = false, Opacity = 0.45
        });
        b.Click += (_, _) => tap();
        return b;
    }

    private TextBlock Txt(
        string? name, double size, IBrush fg, FontWeight w = FontWeight.Normal,
        string text = "", bool wrap = false, HorizontalAlignment align = HorizontalAlignment.Left) => new()
    {
        Name = name, Text = text, FontSize = size, FontWeight = w, Foreground = fg, FontFamily = _font,
        HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
    };

    private static void Place(Canvas host, Control ctrl, double left, double top)
    { Canvas.SetLeft(ctrl, left); Canvas.SetTop(ctrl, top); host.Children.Add(ctrl); }

    private static T Reg<T>(INameScope s, T ctrl) where T : Control => DesignNameScope.Register(s, ctrl);
}
