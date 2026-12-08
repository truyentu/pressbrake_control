using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Numerical;

/// <summary>
/// Renders PB01-B03 2x2 backgauge axis cells (X, R, Z1, Z2 + finger + unit + No-Axis triangle),
/// right edge tabs (Quick Access / User Buttons), and bottom industrial command bar.
/// </summary>
public sealed class Pb01BackgaugeAndBottomBarView : Canvas
{
    private readonly Pb01NumericalViewModel _vm;
    private readonly IndustrialSvgIcon _fingerIcon;
    private readonly TextBlock _fingerLabel, _noAxisTri, _runSubText;
    private readonly Button[] _nomBtns = new Button[4];
    private readonly Button[] _corrBtns = new Button[4];
    private readonly TextBlock[] _actualTexts = new TextBlock[4];

    public Pb01BackgaugeAndBottomBarView(
        Pb01NumericalViewModel vm,
        INameScope scope,
        Action<string> openLocalDialog)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;
        var font = new FontFamily(Pal.DefaultFontFamily);

        _fingerIcon = new IndustrialSvgIcon(IndustrialSvgIcons.Stop, Pal.BodyInkBrush, 62, 32);
        _fingerLabel = new TextBlock
        {
            Text = "—", FontSize = 14, Foreground = Pal.BodyInkBrush, FontFamily = font,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var fingerBtn = DesignNameScope.Register(scope, new Button
        {
            Name = "Pb01_FingerBtn", Theme = IndustrialControlThemes.FlatButton, Width = 64,
            Content = new StackPanel { Spacing = 4, Children = { _fingerIcon, _fingerLabel } },
        });
        fingerBtn.Click += (_, _) => openLocalDialog("finger");
        Place(this, fingerBtn, 140, 286);

        BuildAxisCell(scope, font, 0, "X", null, KeypadFieldSpecs.X, KeypadFieldSpecs.CX, 214, 280);
        BuildAxisCell(scope, font, 1, "R", IndustrialSvgIcons.R, KeypadFieldSpecs.R, KeypadFieldSpecs.CR, 139, 371);
        BuildAxisCell(scope, font, 2, "Z1", IndustrialSvgIcons.Z1, KeypadFieldSpecs.Z1, KeypadFieldSpecs.CZ1, 559, 280);
        BuildAxisCell(scope, font, 3, "Z2", IndustrialSvgIcons.Z2, KeypadFieldSpecs.Z2, KeypadFieldSpecs.CZ2, 559, 371);

        _noAxisTri = DesignNameScope.Register(scope, new TextBlock
        {
            Name = "Pb01_NoAxisTriangleMark", Text = "▲", Foreground = Brushes.Orange,
            FontWeight = FontWeight.Bold, FontSize = 22,
        });
        Place(this, _noAxisTri, 1008, 294);
        Place(this, new TextBlock { Text = "mm", FontSize = 14, Foreground = Pal.UnitInkBrush, FontFamily = font }, 1040, 300);

        Place(this, CreateEdgeTab(scope, "Pb01_QuickAccessTabBtn", font, () => openLocalDialog("quick")), 1250, 363);
        Place(this, CreateEdgeTab(scope, "Pb01_UserButtonsTabBtn", font, () =>
        {
            _vm.TriggerGatedControl("A32_USER_BTN");
            openLocalDialog("f1");
        }), 1250, 516);

        Place(this, CreateBottomTile(scope, "Pb01_UpTileBtn", 132, Pal.UpTileGrayBrush,
            new IndustrialSvgIcon(IndustrialSvgIcons.Up, Pal.UpTileInkBrush, 70, 80),
            () => { _vm.TriggerGatedControl("A33_UP"); openLocalDialog("up"); }), 130, 644);

        Place(this, CreateBottomTile(scope, "ListPb03Button", 132, Pal.BottomTileTealBrush,
            new IndustrialSvgIcon(IndustrialSvgIcons.List, Pal.BottomTileInkBrush, 70, 80),
            () => _vm.OpenBendList()), 264, 644);

        Place(this, CreateBottomTile(scope, "Pb01_GaugeTileBtn", 132, Pal.BottomTileTealBrush,
            new IndustrialSvgIcon(IndustrialSvgIcons.Gauge, Pal.GaugeInkBrush, 70, 80),
            () => { _vm.TriggerGatedControl("A35_BG_SETTING"); openLocalDialog("gauge"); }), 398, 644);

        AddFKey(scope, "Pb01_F1Btn", "F1", "A36_F1", 800, 644, openLocalDialog);
        AddFKey(scope, "Pb01_F2Btn", "F2", "A37_F2", 867, 644, openLocalDialog);
        AddFKey(scope, "Pb01_F3Btn", "F3", "A38_F3", 800, 702, openLocalDialog);
        AddFKey(scope, "Pb01_F4Btn", "F4", "A39_F4", 867, 702, openLocalDialog);

        Place(this, CreateBottomTile(scope, "AttributesPb04Button", 132, Pal.AttributesLimeBrush,
            new IndustrialSvgIcon(IndustrialSvgIcons.Attributes, Pal.AttributesInkBrush, 70, 80),
            () => _vm.OpenBendingAttributes()), 934, 644);

        Place(this, CreatePageMoreBtn(scope, "Pb01_PageMoreRightBtn", "▶", () =>
        {
            _vm.TriggerGatedControl("A41_PAGE_RIGHT");
            openLocalDialog("more");
        }), 1070, 646);

        Place(this, CreatePageMoreBtn(scope, "Pb01_PageMoreLeftBtn", "◀", () =>
        {
            _vm.TriggerGatedControl("A42_PAGE_LEFT");
            openLocalDialog("more");
        }), 1070, 702);

        _runSubText = new TextBlock
        {
            Foreground = Pal.WhiteBrush, FontSize = 12, FontFamily = font,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var runStack = new StackPanel
        {
            Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = "INDEX", Foreground = Pal.WhiteBrush, FontSize = 31,
                    FontWeight = FontWeight.SemiBold, FontFamily = font, HorizontalAlignment = HorizontalAlignment.Center,
                },
                _runSubText,
            },
        };
        Place(this, CreateBottomTile(scope, "RunStopButton", 138, Pal.RunGreenBrush, runStack, () => _ = _vm.RequestStopAsync()), 1138, 644);

        // Hidden compatibility route button preserved for Pb09AndPb10HeadlessTests
        var manualCompat = DesignNameScope.Register(scope, new Button
        {
            Name = "ManualPb09Button", IsVisible = false, Width = 0, Height = 0,
        });
        manualCompat.Click += (_, _) => _vm.NavigateManualMovement();
        Children.Add(manualCompat);
    }

    public void Refresh()
    {
        var shell = _vm.Shell;
        bool isEn = shell.Localizer.CurrentLanguage == "EN";
        var ab = _vm.ActiveBend;

        string fingerKind = ab?.FingerStopKind ?? "UNKNOWN";
        _fingerIcon.IconSpec = fingerKind == "SUPPORT" ? IndustrialSvgIcons.Support : IndustrialSvgIcons.Stop;
        _fingerLabel.Text = fingerKind switch
        {
            "STOP" => isEn ? "Stop" : "Chặn",
            "SUPPORT" => isEn ? "Support" : "Đỡ",
            _ => "—",
        };

        double axisOpacity = shell.Messages.IsNoAxisBackgaugeDimmed ? 0.45 : 1.0;
        KeypadFieldSpec[] nomSpecs = [KeypadFieldSpecs.X, KeypadFieldSpecs.R, KeypadFieldSpecs.Z1, KeypadFieldSpecs.Z2];
        KeypadFieldSpec[] corrSpecs = [KeypadFieldSpecs.CX, KeypadFieldSpecs.CR, KeypadFieldSpecs.CZ1, KeypadFieldSpecs.CZ2];

        for (int i = 0; i < 4; i++)
        {
            _nomBtns[i].Opacity = axisOpacity;
            _nomBtns[i].Content = ab is null ? "—" : TickNumberParser.FormatTicks(ab.GetTicks(nomSpecs[i].FieldId), nomSpecs[i].Decimals);
            _corrBtns[i].Content = ab is null ? "0.00" : TickNumberParser.FormatTicks(ab.GetTicks(corrSpecs[i].FieldId), corrSpecs[i].Decimals);
            _actualTexts[i].Text = "—";
        }

        _noAxisTri.IsVisible = shell.Messages.ShowNoAxisRightTriangle;
        _runSubText.Text = isEn ? "SIMULATION" : "MÔ PHỎNG";
    }

    private void BuildAxisCell(
        INameScope scope, FontFamily font, int idx, string label, SvgIconSpec? icon,
        KeypadFieldSpec nomSpec, KeypadFieldSpec corrSpec, double x, double y)
    {
        var grid = new Grid
        {
            Width = icon is null ? 294 : 350,
            Height = 84,
            ColumnDefinitions = new(icon is null ? "24,170,100" : "80,170,100"),
        };

        Control sym;
        if (icon is null)
        {
            sym = new TextBlock
            {
                Text = label, FontSize = 17, Foreground = Pal.BodyInkBrush, FontFamily = font,
                Margin = new(0, 45, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
            };
        }
        else
        {
            sym = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
                Children =
                {
                    new IndustrialSvgIcon(icon, Pal.BodyInkBrush, 52, 36),
                    new TextBlock { Text = label, FontSize = 18, Foreground = Pal.BodyInkBrush, FontFamily = font, HorizontalAlignment = HorizontalAlignment.Center },
                },
            };
        }

        var nomBtn = DesignNameScope.Register(scope, new Button
        {
            Name = $"Bg_{nomSpec.FieldId}", Theme = IndustrialControlThemes.FlatButton,
            Foreground = Pal.BodyInkBrush, FontSize = 44, HorizontalAlignment = HorizontalAlignment.Center,
            Content = "0.00",
        });
        nomBtn.Click += (_, _) => _vm.EditBendField(nomSpec);

        var actualText = new TextBlock
        {
            Text = "—", FontSize = 25, Foreground = Pal.AxisActualInkBrush, FontFamily = font,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, -4, 0, 0),
        };
        var valStack = new StackPanel { Children = { nomBtn, actualText } };

        var corrBtn = DesignNameScope.Register(scope, new Button
        {
            Name = $"Bg_{corrSpec.FieldId}", Theme = IndustrialControlThemes.FlatButton,
            Foreground = Pal.AxisCorrectionInkBrush, FontSize = 19, Margin = new(0, 20, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Content = "0.00",
        });
        corrBtn.Click += (_, _) => _vm.EditBendField(corrSpec);

        Grid.SetColumn(sym, 0); Grid.SetColumn(valStack, 1); Grid.SetColumn(corrBtn, 2);
        grid.Children.Add(sym); grid.Children.Add(valStack); grid.Children.Add(corrBtn);

        _nomBtns[idx] = nomBtn;
        _corrBtns[idx] = corrBtn;
        _actualTexts[idx] = actualText;
        Place(this, grid, x, y);
    }

    private void AddFKey(INameScope scope, string name, string label, string gateId, double x, double y, Action<string> openLocalDialog)
    {
        var btn = DesignNameScope.Register(scope, new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            Width = 64, Height = 55, Background = Pal.BottomTileTealBrush, Foreground = Pal.FKeyInkBrush,
            FontSize = 18, CornerRadius = new(Pal.TileCornerRadius), Content = label,
        });
        btn.Click += (_, _) => { _vm.TriggerGatedControl(gateId); openLocalDialog("f1"); };
        Place(this, btn, x, y);
    }

    private static Button CreateBottomTile(INameScope scope, string name, double width, IBrush bg, object content, Action onClick)
    {
        var btn = DesignNameScope.Register(scope, new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            Width = width, Height = 114, Background = bg, CornerRadius = new(Pal.TileCornerRadius), Content = content,
        });
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Button CreateEdgeTab(INameScope scope, string name, FontFamily font, Action onClick)
    {
        var btn = DesignNameScope.Register(scope, new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            Width = 30, Height = 84, Background = Pal.EdgeTabGrayBrush, Foreground = Pal.EdgeInkBrush,
            CornerRadius = new(13, 0, 0, 13), FontSize = 23, FontFamily = font, Content = "‹",
        });
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Button CreatePageMoreBtn(INameScope scope, string name, string glyph, Action onClick)
    {
        var btn = DesignNameScope.Register(scope, new Button
        {
            Name = name, Theme = IndustrialControlThemes.FlatButton,
            Width = 55, Height = 56, Foreground = Pal.RailTealBrush, FontSize = 30, Content = glyph,
        });
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static void Place(Canvas host, Control c, double x, double y) { SetLeft(c, x); SetTop(c, y); host.Children.Add(c); }
}
