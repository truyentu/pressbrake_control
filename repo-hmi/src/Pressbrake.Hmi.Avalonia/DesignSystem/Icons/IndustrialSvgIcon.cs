using System.Globalization;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using SvgPathShape = Avalonia.Controls.Shapes.Path;

namespace Pressbrake.Hmi.Avalonia.DesignSystem.Icons;

/// <summary>
/// Reusable Avalonia <see cref="UserControl"/> that lazily parses <see cref="StreamGeometry"/>
/// from an <see cref="SvgIconSpec"/> on UI creation and renders vector layers in a scaled Viewbox.
/// </summary>
public sealed class IndustrialSvgIcon : UserControl
{
    public static readonly StyledProperty<SvgIconSpec?> IconSpecProperty =
        AvaloniaProperty.Register<IndustrialSvgIcon, SvgIconSpec?>(nameof(IconSpec));

    public static readonly StyledProperty<IBrush?> IconForegroundProperty =
        AvaloniaProperty.Register<IndustrialSvgIcon, IBrush?>(nameof(IconForeground));

    public static readonly StyledProperty<Stretch> IconStretchProperty =
        AvaloniaProperty.Register<IndustrialSvgIcon, Stretch>(nameof(IconStretch), Stretch.Uniform);

    private readonly List<(SvgPathShape Shape, SvgPathLayer Layer)> _renderedPaths = [];
    private readonly List<(TextBlock Text, SvgTextOverlay Overlay)> _renderedTexts = [];
    private Viewbox? _viewbox;
    private bool _needsRebuild;

    public IndustrialSvgIcon()
    {
        AttachedToVisualTree += OnAttachedToVisualTree;
    }

    public IndustrialSvgIcon(
        SvgIconSpec spec,
        IBrush? foreground = null,
        double? width = null,
        double? height = null)
        : this()
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (foreground is not null) IconForeground = foreground;
        if (width.HasValue) Width = width.Value;
        if (height.HasValue) Height = height.Value;
        IconSpec = spec;
    }

    public IndustrialSvgIcon(
        string iconKey,
        IBrush? foreground = null,
        double? width = null,
        double? height = null)
        : this(IndustrialSvgIcons.Get(iconKey), foreground, width, height)
    {
    }

    public SvgIconSpec? IconSpec
    {
        get => GetValue(IconSpecProperty);
        set => SetValue(IconSpecProperty, value);
    }

    public IBrush? IconForeground
    {
        get => GetValue(IconForegroundProperty);
        set => SetValue(IconForegroundProperty, value);
    }

    public Stretch IconStretch
    {
        get => GetValue(IconStretchProperty);
        set => SetValue(IconStretchProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IconSpecProperty)
        {
            _needsRebuild = true;
            TryBuildVisual();
        }
        else if (change.Property == IconForegroundProperty || change.Property == ForegroundProperty)
        {
            ApplyForegroundBrushes();
        }
        else if (change.Property == IconStretchProperty && _viewbox is not null)
        {
            _viewbox.Stretch = IconStretch;
        }
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_needsRebuild || (_viewbox is null && IconSpec is not null))
        {
            TryBuildVisual();
        }
        else
        {
            ApplyForegroundBrushes();
        }
    }

    private void TryBuildVisual()
    {
        var spec = IconSpec;
        if (spec is null)
        {
            _renderedPaths.Clear();
            _renderedTexts.Clear();
            _viewbox = null;
            Content = null;
            _needsRebuild = false;
            return;
        }

        // Defer StreamGeometry.Parse when running without an initialized Avalonia Application.
        if (Application.Current is null)
        {
            _needsRebuild = true;
            return;
        }

        _renderedPaths.Clear();
        _renderedTexts.Clear();

        var canvas = new Canvas
        {
            Width = spec.ViewBoxWidth,
            Height = spec.ViewBoxHeight,
            ClipToBounds = false,
        };

        IBrush activeBrush = ResolveActiveForeground();

        foreach (var layer in spec.Layers)
        {
            var shape = BuildPathShape(layer, activeBrush);
            _renderedPaths.Add((shape, layer));
            canvas.Children.Add(shape);
        }

        if (spec.TextOverlays is not null)
        {
            var fontFamily = new FontFamily(IndustrialPalette.DefaultFontFamily);
            foreach (var overlay in spec.TextOverlays)
            {
                var textBlock = BuildTextOverlay(overlay, fontFamily, activeBrush);
                _renderedTexts.Add((textBlock, overlay));
                canvas.Children.Add(textBlock);
            }
        }

        _viewbox = new Viewbox { Stretch = IconStretch, Child = canvas };
        Content = _viewbox;
        _needsRebuild = false;
    }

    private static SvgPathShape BuildPathShape(SvgPathLayer layer, IBrush activeBrush)
    {
        var shape = new SvgPathShape
        {
            Data = StreamGeometry.Parse(PreparePathMarkup(layer)),
            Fill = ResolveLayerBrush(layer.FixedFillHex, layer.FillWithForeground, activeBrush),
            Stroke = ResolveLayerBrush(layer.FixedStrokeHex, layer.StrokeWithForeground, activeBrush),
            StrokeThickness = layer.StrokeThickness,
            StrokeLineCap = layer.StrokeLineCap,
            StrokeJoin = layer.StrokeLineJoin,
        };

        if (layer.StrokeDashArray is { Count: > 0 } dashes && layer.StrokeThickness > 0)
        {
            var scaled = new AvaloniaList<double>(dashes.Count);
            foreach (double segment in dashes)
            {
                scaled.Add(segment / layer.StrokeThickness);
            }

            shape.StrokeDashArray = scaled;
        }

        return shape;
    }

    private static TextBlock BuildTextOverlay(
        SvgTextOverlay overlay,
        FontFamily fontFamily,
        IBrush activeBrush)
    {
        var textBlock = new TextBlock
        {
            Text = overlay.Text,
            FontSize = overlay.FontSize,
            FontFamily = fontFamily,
            Foreground = overlay.FixedFillHex is not null
                ? ParseCssHexBrush(overlay.FixedFillHex)
                : activeBrush,
        };

        Canvas.SetLeft(textBlock, overlay.X);
        double top = overlay.IsSvgBaseline ? overlay.Y - (overlay.FontSize * 0.85) : overlay.Y;
        Canvas.SetTop(textBlock, top);
        return textBlock;
    }

    private void ApplyForegroundBrushes()
    {
        if (_renderedPaths.Count == 0 && _renderedTexts.Count == 0)
        {
            return;
        }

        IBrush activeBrush = ResolveActiveForeground();

        foreach (var (shape, layer) in _renderedPaths)
        {
            if (layer.FixedFillHex is null && layer.FillWithForeground) shape.Fill = activeBrush;
            if (layer.FixedStrokeHex is null && layer.StrokeWithForeground) shape.Stroke = activeBrush;
        }

        foreach (var (text, overlay) in _renderedTexts)
        {
            if (overlay.FixedFillHex is null) text.Foreground = activeBrush;
        }
    }

    private IBrush ResolveActiveForeground() =>
        IconForeground ?? Foreground ?? IndustrialPalette.BodyInkBrush;

    private static string PreparePathMarkup(SvgPathLayer layer)
    {
        bool hasFill = layer.FillWithForeground || layer.FixedFillHex is not null;
        if (!hasFill || !layer.UseNonZeroFillRule)
        {
            return layer.Data;
        }

        if (layer.Data.StartsWith("F0", StringComparison.OrdinalIgnoreCase)
            || layer.Data.StartsWith("F1", StringComparison.OrdinalIgnoreCase))
        {
            return layer.Data;
        }

        return "F1 " + layer.Data;
    }

    private static IBrush? ResolveLayerBrush(string? fixedHex, bool useForeground, IBrush active) =>
        fixedHex is not null ? ParseCssHexBrush(fixedHex) : (useForeground ? active : null);

    private static ISolidColorBrush ParseCssHexBrush(string cssHex)
    {
        ReadOnlySpan<char> hex = cssHex.AsSpan().Trim();
        if (hex.StartsWith("#")) hex = hex[1..];

        if (hex.Length == 3)
        {
            return new ImmutableSolidColorBrush(Color.FromRgb(
                ParseHexNibble(hex[0]),
                ParseHexNibble(hex[1]),
                ParseHexNibble(hex[2])));
        }

        if (hex.Length is 6 or 8)
        {
            byte r = byte.Parse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte g = byte.Parse(hex[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte b = byte.Parse(hex[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte a = hex.Length == 8
                ? byte.Parse(hex[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                : (byte)0xFF;
            return new ImmutableSolidColorBrush(Color.FromArgb(a, r, g, b));
        }

        throw new FormatException($"Unsupported CSS hex color '{cssHex}'.");
    }

    private static byte ParseHexNibble(char c)
    {
        byte nibble = byte.Parse(
            new ReadOnlySpan<char>(in c),
            NumberStyles.HexNumber,
            CultureInfo.InvariantCulture);
        return (byte)((nibble << 4) | nibble);
    }
}
