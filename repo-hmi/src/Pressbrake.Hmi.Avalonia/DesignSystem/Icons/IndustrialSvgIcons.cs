using Avalonia.Media;

namespace Pressbrake.Hmi.Avalonia.DesignSystem.Icons;

/// <summary>
/// Pure vector path layer descriptor. Holds only strings, numbers, and enums
/// so static icon metadata never touches <see cref="StreamGeometry.Parse"/>.
/// </summary>
public sealed record SvgPathLayer(
    string Data,
    bool FillWithForeground = false,
    bool StrokeWithForeground = false,
    string? FixedFillHex = null,
    string? FixedStrokeHex = null,
    double StrokeThickness = 0,
    PenLineCap StrokeLineCap = PenLineCap.Flat,
    PenLineJoin StrokeLineJoin = PenLineJoin.Miter,
    IReadOnlyList<double>? StrokeDashArray = null,
    bool UseNonZeroFillRule = true);

/// <summary>
/// Optional text glyph overlay positioned inside an SVG viewBox.
/// </summary>
public sealed record SvgTextOverlay(
    string Text,
    double X,
    double Y,
    double FontSize,
    bool IsSvgBaseline = true,
    string? FixedFillHex = null);

/// <summary>
/// Pure metadata descriptor for an industrial SVG icon.
/// </summary>
public sealed record SvgIconSpec(
    string Key,
    double ViewBoxWidth,
    double ViewBoxHeight,
    IReadOnlyList<SvgPathLayer> Layers,
    IReadOnlyList<SvgTextOverlay>? TextOverlays = null);

/// <summary>
/// Exact industrial SVG icon descriptors from approved PB01-B03 panel.js
/// plus clean vector specs for left-rail navigation and material glyphs.
/// </summary>
public static class IndustrialSvgIcons
{
    private const double StandardWidth = 85;
    private const double StandardHeight = 80;
    private const double TileWidth = 95;
    private const double TileHeight = 100;

    public static readonly SvgIconSpec Angle = new(
        "angle",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer(
                "M10 38 42 65 75 37",
                StrokeWithForeground: true,
                StrokeThickness: 13,
                StrokeLineCap: PenLineCap.Round),
            new SvgPathLayer(
                "M32 27q11-13 23 0",
                StrokeWithForeground: true,
                StrokeThickness: 3),
        ],
        [
            new SvgTextOverlay("α", 37, 15, 19),
        ]);

    public static readonly SvgIconSpec Corrections = new(
        "corrections",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer(
                "m9 25 32 20 32-20",
                StrokeWithForeground: true,
                StrokeThickness: 4,
                StrokeDashArray: [7.0, 5.0]),
            new SvgPathLayer(
                "m9 44 32 16 32-16",
                StrokeWithForeground: true,
                StrokeThickness: 9,
                StrokeLineCap: PenLineCap.Round),
        ]);

    public static readonly SvgIconSpec Stop = new(
        "stop",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer("M2 12h28v11h35v12H2Z", FillWithForeground: true),
        ]);

    public static readonly SvgIconSpec Support = new(
        "support",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer("M2 27h63v9H2Z", FillWithForeground: true),
            new SvgPathLayer("M10 12h35v15H10Z", FillWithForeground: true),
        ]);

    public static readonly SvgIconSpec R = new(
        "r",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer("M8 25h60v15H8Z", FillWithForeground: true),
            new SvgPathLayer(
                "m23 27-6 5 6 5m3-10 6 5-6 5",
                FixedStrokeHex: "#EEEEEE",
                StrokeThickness: 2),
        ]);

    public static readonly SvgIconSpec Z1 = new(
        "z1",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer(
                "M8 15h60v10H8Zm10 10h10v14H18Zm30 0h10v14H48Z",
                FillWithForeground: true),
            new SvgPathLayer(
                "M34 47H10m0 0 8-6m-8 6 8 6",
                StrokeWithForeground: true,
                StrokeThickness: 2),
        ]);

    public static readonly SvgIconSpec Z2 = new(
        "z2",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer(
                "M8 15h60v10H8Zm10 10h10v14H18Zm30 0h10v14H48Z",
                FillWithForeground: true),
            new SvgPathLayer(
                "M35 47h25m0 0-8-6m8 6-8 6",
                StrokeWithForeground: true,
                StrokeThickness: 2),
        ]);

    public static readonly SvgIconSpec Punch = new(
        "punch",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer(
                "M28 0h15v23l-9 15 7 12-17 28-10-18 11-17-9-13Z",
                FillWithForeground: true),
        ]);

    public static readonly SvgIconSpec Die = new(
        "die",
        StandardWidth,
        StandardHeight,
        [
            new SvgPathLayer(
                "M4 15h17l12 25 12-25h17v61H4Z",
                FillWithForeground: true),
        ]);

    public static readonly SvgIconSpec Up = new(
        "up",
        TileWidth,
        TileHeight,
        [
            new SvgPathLayer(
                "m39 10 25 31H48v15H30V41H14Z "
                + "M30 62h18v11H30Zm0 18h18v7H30Z",
                FillWithForeground: true),
        ]);

    public static readonly SvgIconSpec List = new(
        "list",
        TileWidth,
        TileHeight,
        [
            new SvgPathLayer(
                "M17 5h30l20 20v64H17Z M47 5v20h20 "
                + "M27 39h29m-29 13h29m-29 13h29m-29 13h29",
                StrokeWithForeground: true,
                StrokeThickness: 4),
        ]);

    public static readonly SvgIconSpec Gauge = new(
        "gauge",
        TileWidth,
        TileHeight,
        [
            new SvgPathLayer(
                "M13 78q0-37 43-39m-15-13 17 13-17 12"
                + "M18 83h35m4-66h18L67 44Z",
                StrokeWithForeground: true,
                StrokeThickness: 6),
            new SvgPathLayer("m53 83 14 13 16-13", FillWithForeground: true),
        ]);

    public static readonly SvgIconSpec Attributes = new(
        "attributes",
        TileWidth,
        TileHeight,
        [
            new SvgPathLayer(
                "M18 24h46v64H18Z M28 14h46v64H28Z M38 4h46v64H38Z "
                + "M25 37h31m-31 13h31m-31 13h31",
                StrokeWithForeground: true,
                FixedFillHex: "#EEF4E9",
                StrokeThickness: 3),
        ]);

    // Clean vector specs for left-rail navigation icons (overview-vi.png)
    public static readonly SvgIconSpec RailNext = new(
        "rail-next",
        80,
        80,
        [
            new SvgPathLayer("M16 10 L68 40 L16 70 Z", FillWithForeground: true),
        ]);

    public static readonly SvgIconSpec RailPrev = new(
        "rail-prev",
        80,
        80,
        [
            new SvgPathLayer("M64 10 L12 40 L64 70 Z", FillWithForeground: true),
        ]);

    public static readonly SvgIconSpec RailStatus = new(
        "rail-status",
        80,
        80,
        [
            new SvgPathLayer(
                "M26 68 V14 M13 27 L26 12 L39 27 "
                + "M54 12 V66 M41 53 L54 68 L67 53",
                StrokeWithForeground: true,
                StrokeThickness: 5.5,
                StrokeLineCap: PenLineCap.Round,
                StrokeLineJoin: PenLineJoin.Round),
        ]);

    public static readonly SvgIconSpec RailMenu = new(
        "rail-menu",
        80,
        80,
        [
            new SvgPathLayer(
                "M14 14 H66 V66 H14 Z "
                + "M14 27 H66 M14 40 H66 M14 53 H66",
                StrokeWithForeground: true,
                StrokeThickness: 5),
        ]);

    public static readonly SvgIconSpec Material = new(
        "material",
        40,
        28,
        [
            new SvgPathLayer(
                "M11 5 H35 L29 23 H5 Z",
                StrokeWithForeground: true,
                StrokeThickness: 2.5),
        ]);

    private static readonly IReadOnlyDictionary<string, SvgIconSpec> ByKey =
        new Dictionary<string, SvgIconSpec>(StringComparer.OrdinalIgnoreCase)
        {
            [Angle.Key] = Angle,
            [Corrections.Key] = Corrections,
            [Stop.Key] = Stop,
            [Support.Key] = Support,
            [R.Key] = R,
            [Z1.Key] = Z1,
            [Z2.Key] = Z2,
            [Punch.Key] = Punch,
            [Die.Key] = Die,
            [Up.Key] = Up,
            [List.Key] = List,
            [Gauge.Key] = Gauge,
            [Attributes.Key] = Attributes,
            [RailNext.Key] = RailNext,
            [RailPrev.Key] = RailPrev,
            [RailStatus.Key] = RailStatus,
            [RailMenu.Key] = RailMenu,
            [Material.Key] = Material,
        };

    public static bool TryGet(string key, out SvgIconSpec spec)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            spec = null!;
            return false;
        }

        return ByKey.TryGetValue(key, out spec!);
    }

    public static SvgIconSpec Get(string key) =>
        TryGet(key, out var spec)
            ? spec
            : throw new KeyNotFoundException($"Unknown industrial SVG icon key '{key}'.");
}
