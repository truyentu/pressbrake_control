using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Pressbrake.Hmi.Avalonia.DesignSystem.Icons;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Numerical;

/// <summary>
/// Renders PB01-B03 upper canvas rows 1-3 (part/material/thickness, step/mode/x-mode/station/tools,
/// angle/Y-readout/corrections) plus D2/D4 top-right badges and 2D/3D Preview chip.
/// </summary>
public sealed class Pb01UpperCanvasView : Canvas
{
    private const long HoldThresholdMs = 2_000;
    private static readonly IBrush PreviewBorderBrush = new ImmutableSolidColorBrush(Color.FromRgb(0x88, 0xA6, 0xA9));

    private readonly Pb01NumericalViewModel _vm;
    private readonly TextBlock _partNameText, _materialText, _thicknessValText, _stepIdxText, _stepTotalText;
    private readonly TextBlock _modeSubText, _punchText, _dieText, _angleText;
    private readonly TextBlock _y1LabelText, _y1TargetText, _y1ActualText, _y2TargetText, _y2ActualText;
    private readonly TextBlock _forceBadge, _crowningBadge;
    private readonly Button _y2RowBtn, _preview3dBtn;

    public Pb01UpperCanvasView(
        Pb01NumericalViewModel vm,
        INameScope scope,
        Action<string> openLocalDialog)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;
        var font = new FontFamily(Pal.DefaultFontFamily);

        _partNameText = MakeText(25, Pal.BodyInkBrush, font, maxWidth: 370);
        var partBtn = RegBtn(scope, "PartNameButton", _partNameText, () => _vm.OpenPartMenu());
        Place(this, partBtn, 114, 37);

        _materialText = MakeText(23, Pal.BodyInkBrush, font, maxWidth: 168);
        var matStack = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center,
            Children = { new IndustrialSvgIcon(IndustrialSvgIcons.Material, Pal.BodyInkBrush, 26, 18), _materialText },
        };
        Place(this, RegBtn(scope, "MaterialCycleButton", matStack, () => _vm.CycleMaterialInPlace()), 500, 34);

        _thicknessValText = MakeText(25, Pal.BodyInkBrush, font);
        var mmUnit = MakeText(13, Pal.BodyInkBrush, font, "mm", margin: new(0, 0, 0, 4));
        mmUnit.VerticalAlignment = VerticalAlignment.Bottom;
        var thickStack = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Bottom,
            Children = { _thicknessValText, mmUnit },
        };
        Place(this, RegBtn(scope, "ThicknessEditButton", thickStack, () => _vm.EditThickness()), 714, 39);

        _forceBadge = DesignNameScope.Register(scope, MakeText(12, Pal.ReceiptInkBrush, font, name: "ForceAdvisoryBadgeText", maxWidth: 315));
        _crowningBadge = DesignNameScope.Register(scope, MakeText(11, Pal.YReadInkBrush, font, name: "CrowningStatusBadgeText", maxWidth: 315));
        _forceBadge.HorizontalAlignment = HorizontalAlignment.Right;
        _crowningBadge.HorizontalAlignment = HorizontalAlignment.Right;
        Place(this, new StackPanel { Width = 320, Spacing = 2, Children = { _forceBadge, _crowningBadge } }, 812, 36);

        _preview3dBtn = DesignNameScope.Register(scope, new Button
        {
            Name = "Pb01_Preview2D3DBtn", Theme = IndustrialControlThemes.TileButton,
            Width = 124, Height = 30, Background = Pal.QuickTileBackgroundBrush,
            BorderBrush = PreviewBorderBrush, BorderThickness = new(1),
            Foreground = Pal.BodyInkBrush, FontSize = 13, CornerRadius = new(3),
        });
        _preview3dBtn.Click += (_, _) => _vm.OpenSimulationPreview2D3D();
        Place(this, _preview3dBtn, 1142, 36);

        _stepIdxText = MakeText(64, Pal.BodyInkBrush, font);
        _stepTotalText = MakeText(27, Pal.BodyInkBrush, font, margin: new(2, 0, 0, 10));
        _stepTotalText.VerticalAlignment = VerticalAlignment.Bottom;
        var stepStack = new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom,
            Children = { _stepIdxText, _stepTotalText },
        };
        Place(this, RegBtn(scope, "StepIndicatorButton", stepStack, () => _vm.OpenStepActionPopup()), 140, 84);

        _modeSubText = MakeText(12, Pal.ModeInkBrush, font);
        _modeSubText.HorizontalAlignment = HorizontalAlignment.Center;
        var modeStack = new StackPanel
        {
            Width = 61, HorizontalAlignment = HorizontalAlignment.Center,
            Children = { MakeText(34, Pal.ModeInkBrush, font, "⟳", align: HorizontalAlignment.Center), _modeSubText },
        };
        Place(this, RegBtn(scope, "ModeLoopButton", modeStack, () => openLocalDialog("semi")), 290, 84);

        var xModeStack = new StackPanel
        {
            Width = 60, Spacing = 2,
            Children =
            {
                MakeText(15, Pal.XModeInkBrush, font, "REL", align: HorizontalAlignment.Center),
                MakeText(15, Pal.XModeInkBrush, font, "ABS", FontWeight.Bold, align: HorizontalAlignment.Center),
            },
        };
        Place(this, RegBtn(scope, "Pb01_XModeBtn", xModeStack, () => openLocalDialog("x-modes")), 418, 94);

        var stationBtn = RegBtn(scope, "Pb01_StationBtn", MakeText(37, Pal.StationInkBrush, font, "▦"), () =>
        {
            _vm.TriggerGatedControl("A12_STATION");
            openLocalDialog("station");
        });
        Place(this, stationBtn, 566, 86);

        _punchText = MakeText(23, Pal.BodyInkBrush, font, maxWidth: 165);
        _punchText.VerticalAlignment = VerticalAlignment.Center;
        var punchStack = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 14,
            Children = { new IndustrialSvgIcon(IndustrialSvgIcons.Punch, Pal.BodyInkBrush, 34, 49), _punchText },
        };
        var punchBtn = DesignNameScope.Register(scope, new Button { Name = "PunchPb05Button", Theme = IndustrialControlThemes.FlatButton, Content = punchStack });
        WireHoldOrClick(punchBtn, () => _vm.Shell.NowMonoMs, () => _vm.TapPunch(), () => _vm.HoldPunchOrientation());
        Place(this, punchBtn, 812, 84);

        _dieText = MakeText(23, Pal.BodyInkBrush, font, maxWidth: 180);
        _dieText.VerticalAlignment = VerticalAlignment.Center;
        var dieStack = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 14,
            Children = { new IndustrialSvgIcon(IndustrialSvgIcons.Die, Pal.BodyInkBrush, 34, 49), _dieText },
        };
        var dieBtn = DesignNameScope.Register(scope, new Button { Name = "DiePb06Button", Theme = IndustrialControlThemes.FlatButton, Content = dieStack });
        WireHoldOrClick(dieBtn, () => _vm.Shell.NowMonoMs, () => _vm.TapDie(), () => _vm.HoldDieOrientation());
        Place(this, dieBtn, 1034, 84);

        var beamBtn = RegBtn(scope, "Pb01_BeamModeBtn", new IndustrialSvgIcon(IndustrialSvgIcons.Angle, Pal.BodyInkBrush, 86, 75), () => openLocalDialog("y-modes"));
        beamBtn.Width = 86; beamBtn.Height = 75;
        Place(this, beamBtn, 171, 179);

        _angleText = MakeText(64, Pal.BodyInkBrush, font);
        Place(this, RegBtn(scope, "AngleEditButton", _angleText, () => _vm.EditBendField(KeypadFieldSpecs.Angle)), 372, 180);

        _y1LabelText = MakeText(17, Pal.YReadInkBrush, font);
        _y1TargetText = DesignNameScope.Register(scope, MakeText(26, Pal.YReadInkBrush, font, name: "DerivedY1Text", align: HorizontalAlignment.Center));
        _y1ActualText = MakeText(17, Pal.YReadInkBrush, font, align: HorizontalAlignment.Right);
        var y1RowBtn = BuildYRow(scope, "DerivedY1Row", _y1LabelText, _y1TargetText, _y1ActualText, openLocalDialog);

        _y2TargetText = DesignNameScope.Register(scope, MakeText(26, Pal.YReadInkBrush, font, name: "DerivedY2Text", align: HorizontalAlignment.Center));
        _y2ActualText = MakeText(17, Pal.YReadInkBrush, font, align: HorizontalAlignment.Right);
        _y2RowBtn = BuildYRow(scope, "DerivedY2Row", MakeText(17, Pal.YReadInkBrush, font, "Y2"), _y2TargetText, _y2ActualText, openLocalDialog);

        Place(this, new StackPanel { Width = 210, Spacing = 10, Children = { y1RowBtn, _y2RowBtn } }, 636, 194);

        var corrBtn = RegBtn(scope, "CorrectionsPb08Button", new IndustrialSvgIcon(IndustrialSvgIcons.Corrections, Pal.CorrectionsInkBrush, 76, 66), () => _vm.OpenBendCorrections());
        corrBtn.Width = 76; corrBtn.Height = 66;
        Place(this, corrBtn, 860, 191);
    }

    public void Refresh()
    {
        var shell = _vm.Shell;
        var loc = shell.Localizer;
        var wp = shell.WorkingPart;
        var ab = _vm.ActiveBend;

        _partNameText.Text = _vm.PartDisplayName + (shell.IsPartDirty ? " *" : string.Empty);
        _materialText.Text = ResolveMaterialDisplayName(shell, wp?.MaterialId);
        _thicknessValText.Text = wp is null ? "—" : TickNumberParser.FormatTicks(wp.ThicknessTicks, 2);

        _forceBadge.Text = _vm.ForceAdvisoryBadge == "—" ? string.Empty : $"{_vm.ForceAdvisoryTonText} [{_vm.ForceAdvisoryBadge}]";
        _crowningBadge.Text = _vm.CrowningStatusCode == "NOT_APPLICABLE" ? string.Empty : _vm.CrowningStatusCode;
        _preview3dBtn.Content = loc["pb01.preview3d"];

        int count = wp?.Bends.Count ?? 0;
        _stepIdxText.Text = count > 0 ? (_vm.ActiveBendIndex + 1).ToString() : "0";
        _stepTotalText.Text = $"/{count}";
        _modeSubText.Text = shell.OperatingMode;

        _punchText.Text = ab?.PunchId ?? wp?.PunchId ?? "—";
        _dieText.Text = ab?.DieId ?? wp?.DieId ?? "—";
        _angleText.Text = ab is null ? "—" : $"{TickNumberParser.FormatTicks(ab.AngleTicks, 1)}°";

        _y1LabelText.Text = _vm.IsDualYProfile ? "Y1" : "Y";
        _y1TargetText.Text = _vm.DerivedY1TargetText;
        _y1ActualText.Text = _vm.DerivedY1ActualText == "—" ? "0.00" : _vm.DerivedY1ActualText;
        _y2RowBtn.IsVisible = _vm.IsDualYProfile;
        _y2TargetText.Text = _vm.DerivedY2TargetText;
        _y2ActualText.Text = _vm.DerivedY2ActualText == "—" ? "0.00" : _vm.DerivedY2ActualText;
    }

    private Button BuildYRow(
        INameScope scope, string name, TextBlock lbl, TextBlock target, TextBlock actual, Action<string> openLocalDialog)
    {
        var grid = new Grid { ColumnDefinitions = new("65,80,65") };
        Grid.SetColumn(lbl, 0); Grid.SetColumn(target, 1); Grid.SetColumn(actual, 2);
        grid.Children.Add(lbl); grid.Children.Add(target); grid.Children.Add(actual);
        var btn = DesignNameScope.Register(scope, new Button
        {
            Name = name, Theme = IndustrialControlThemes.FlatButton, Width = 210,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = grid,
        });
        btn.Click += (_, _) => { _vm.TapDerivedDepthReadOnly(); openLocalDialog("readonly"); };
        return btn;
    }

    private static string ResolveMaterialDisplayName(Shell.KioskShellViewModel shell, string? matId) =>
        string.IsNullOrWhiteSpace(matId) ? "—" : shell.Materials.GetMaterial(matId)?.Name ?? matId;

    private static Button RegBtn(INameScope scope, string name, object content, Action click)
    {
        var btn = DesignNameScope.Register(scope, new Button { Name = name, Theme = IndustrialControlThemes.FlatButton, Content = content });
        btn.Click += (_, _) => click();
        return btn;
    }

    private static TextBlock MakeText(
        double size, IBrush fg, FontFamily font, string text = "",
        FontWeight weight = FontWeight.Normal, double? maxWidth = null,
        HorizontalAlignment align = HorizontalAlignment.Left, Thickness? margin = null, string? name = null)
    {
        var tb = new TextBlock
        {
            Name = name, Text = text, FontSize = size, FontWeight = weight, Foreground = fg, FontFamily = font,
            HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center,
        };
        if (maxWidth.HasValue) { tb.MaxWidth = maxWidth.Value; tb.TextTrimming = TextTrimming.CharacterEllipsis; }
        if (margin.HasValue) tb.Margin = margin.Value;
        return tb;
    }

    private static void Place(Canvas host, Control c, double x, double y) { SetLeft(c, x); SetTop(c, y); host.Children.Add(c); }

    private static void WireHoldOrClick(Button btn, Func<long> clockMs, Action onClick, Action onHold2s)
    {
        bool holding = false, suppress = false;
        long start = 0;
        btn.AddHandler(PointerPressedEvent, (_, _) => { holding = true; start = clockMs(); }, RoutingStrategies.Tunnel);
        btn.AddHandler(PointerReleasedEvent, (_, _) =>
        {
            if (holding && clockMs() - start >= HoldThresholdMs) { holding = false; suppress = true; onHold2s(); }
            else holding = false;
        }, RoutingStrategies.Tunnel);
        btn.PointerCaptureLost += (_, _) => holding = false;
        btn.Click += (_, _) => { if (suppress) { suppress = false; return; } onClick(); };
    }
}
