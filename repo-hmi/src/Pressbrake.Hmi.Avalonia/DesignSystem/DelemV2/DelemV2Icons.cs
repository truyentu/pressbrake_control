using Avalonia.Controls;
using Avalonia.Media;
using PathShape = Avalonia.Controls.Shapes.Path;

namespace Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;

/// <summary>
/// Vector SVG path library for Delem DA-69S UI-V2 (<c>0</c> duplicate icon paths across all
/// 10 global modes, sub-tabs, CAD rails, and viewport manipulators).
/// Uses a <c>[ThreadStatic]</c> geometry cache so <see cref="Geometry"/> (<c>AvaloniaObject</c>)
/// instances are never shared across worker threads and the Avalonia UI thread.
/// </summary>
public static class DelemV2Icons
{
    public static readonly IReadOnlyDictionary<string, string> PathDataByKey =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["products"] = "M3 7 A2 2 0 0 1 5 5 H9 L11 7 H19 A2 2 0 0 1 21 9 V17 A2 2 0 0 1 19 19 H5 A2 2 0 0 1 3 17 Z",
            ["drawing"] = "M4 20 H20 M6 16 L14.5 7.5 L17.5 10.5 L9 19 H6 Z M13 6 L16 9",
            ["tool_setup"] = "M5 4 H19 V8 L14 12 V14 L19 18 V20 H5 V18 L10 14 V12 L5 8 Z",
            ["bend_seq"] = "M5 17 L10 11 L14 15 L19 8 M16 8 H19 V11 M4 20 H20",
            ["program"] = "M5 3 H19 V21 H5 Z M8 8 H16 M8 12 H16 M8 16 H13",
            ["auto"] = "M7 4 L19 12 L7 20 Z",
            ["manual"] = "M9 11 V5 H11 V10 M11 10 V4 H13 V10 M13 10 V5 H15 V11 M15 11 V7 H17 V15 L13 20 H8 L5 14 L7 13 L9 15 Z",
            ["settings"] = "M4 7 H14 M18 7 H20 M4 12 H8 M12 12 H20 M4 17 H16 M14 5 H18 V9 H14 Z M8 10 H12 V14 H8 Z M16 15 H20 V19 H16 Z",
            ["machine"] = "M5 3 H19 V9 H14 V14 H19 V21 H5 V17 H11 V9 H5 Z",
            ["help"] = "M3 12 A9 9 0 1 1 21 12 A9 9 0 1 1 3 12 M9.5 9.5 C9.5 7.5 14.5 7.5 14.5 10 C14.5 11.8 12 12.2 12 14 M12 17 H12.2",
            ["calculator"] = "M5 3 H19 V21 H5 Z M8 7 H16 M8 12 H10 M14 12 H16 M8 16 H10 M14 16 H16",
            ["keylock"] = "M5 11 H19 V21 H5 Z M8 11 V7 A4 4 0 0 1 15.2 5",
            ["keylocked"] = "M5 11 H19 V21 H5 Z M8 11 V7 A4 4 0 0 1 16 7 V11",
            ["chevron_mode"] = "M4 8 L8 4 L12 8 M8 4 V20 M14 7 H20 M14 12 H20 M14 17 H20",
            ["tab_main"] = "M3 4 H21 V20 H3 Z M3 10 H21 M11 10 V20",
            ["tab_all_bends"] = "M3 4 H21 V20 H3 Z M3 9 H21 M3 14 H21 M9 4 V20 M15 4 V20",
            ["tab_graphical"] = "M12 3 L20 7.5 V16.5 L12 21 L4 16.5 V7.5 Z M12 12 L20 7.5 M12 12 V21 M12 12 L4 7.5",
            ["tab_macro"] = "M5 11 A6 6 0 1 1 17 11 A6 6 0 1 1 5 11 M20 20 L15.5 15.5",
            ["tab_manual_pos"] = "M4 12 A8 8 0 1 1 20 12 A8 8 0 1 1 4 12 M12 4 V7 M12 17 V20 M4 12 H7 M17 12 H20",
            ["tab_corrections"] = "M7 6 V14 M3 10 H11 M14 17 H21 M19 5 L6 19",
            ["tab_diagnostics"] = "M3 12 H7 L9.5 6 L13.5 18 L16 12 H21",
            ["shift_product"] = "M4 12 H20 M8 8 L4 12 L8 16 M16 8 L20 12 L16 16",
            ["shift_gauge"] = "M3 16 H13 V11 H21 M7 11 L4 14 L7 17",
            ["notes"] = "M5 5 H19 V16 H9 L5 20 Z",
            ["add_bend"] = "M4 17 H12 L16 9 M17 11 V19 M13 15 H21",
            ["ghost_tool"] = "M6 3 H18 V10 L12 16 L6 10 Z M4 20 H20",
            ["camera_focus"] = "M4 8 V4 H8 M16 4 H20 V8 M20 16 V20 H16 M8 20 H4 V16 M9 12 A3 3 0 1 1 15 12 A3 3 0 1 1 9 12",
            ["zoom_fit"] = "M4 9 V5 H8 M16 5 H20 V9 M20 15 V19 H16 M8 19 H4 V15",
            ["view_2d"] = "M4 15 H10 V9 H20",
            ["view_3d"] = "M12 2 L20 6.5 V17.5 L12 22 L4 17.5 V6.5 Z M4 6.5 L12 11 L20 6.5 M12 11 V22",
            ["view_unfold"] = "M4 4 H20 V20 H4 Z M4 9 H20 M4 15 H20",
            ["select_cursor"] = "M6 4 L18 12 L12 13 L15 20 L12 21 L9 14 L6 18 Z",
            ["add_surface"] = "M4 17 H13 V10 M17 6 V12 M14 9 H20",
            ["measure_proj"] = "M8 4 H16 M8 20 H16 M12 4 V20",
            ["orbit_3d"] = "M3 12 A9 4 0 1 1 21 12 A9 4 0 1 1 3 12 M8 12 A4 9 0 1 1 16 12 A4 9 0 1 1 8 12",
            ["finger_rear"] = "M3 10 H11 V15 H3 Z M13 10 H21 V15 H13 Z M7 15 V20 M17 15 V20",
            ["turn_part"] = "M4 12 A8 8 0 0 1 18 7 M18 3 V7 H14 M20 12 A8 8 0 0 1 6 17 M6 21 V17 H10",
            ["flip_part"] = "M12 3 V21 M4 7 L9 12 L4 17 Z M20 7 L15 12 L20 17 Z",
            ["seg_view"] = "M3 7 H8 V17 H3 Z M10 7 H14 V17 H10 Z M16 7 H21 V17 H16 Z",
            ["alarm_tri"] = "M12 3 L2 20 H22 Z M12 9 V14 M12 17 H12.3",
            ["diag_alpha"] = "M6 21 H26 M6 21 L22 6 M18 21 A11 11 0 0 0 14.5 13",
            ["diag_x"] = "M4 16 H18 V10 H30 M8 21 H18 M8 19 V23 M18 19 V23",
            ["diag_crown"] = "M4 18 Q16 11 28 18 M4 21 H28",
            ["diag_len"] = "M6 10 H26 V20 H6 Z M6 6 H26 M6 4 V8 M26 4 V8",
            ["diag_count"] = "M10 6 L7 20 M17 6 L14 20 M6 10 H19 M5 16 H18 M23 8 L27 19",
            ["punch_std"] = "M9 2 H17 V12 L13 22 L9 12 Z",
            ["punch_goose"] = "M9 2 H17 V10 L13 22 H11 L8 15 L12 11 L8 8 Z",
        };

    public static readonly string[] TenModeIconKeys =
    [
        "products", "drawing", "tool_setup", "bend_seq", "program",
        "auto", "manual", "settings", "machine", "help"
    ];

    [ThreadStatic]
    private static Dictionary<string, Geometry>? _threadCache;

    public static Geometry ParseCached(string svgPath)
    {
        var cache = _threadCache ??= new Dictionary<string, Geometry>(StringComparer.Ordinal);
        if (!cache.TryGetValue(svgPath, out var geom))
        {
            geom = Geometry.Parse(svgPath);
            cache[svgPath] = geom;
        }
        return geom;
    }

    public static Control Create(string key, double size, IBrush stroke, double thickness = 1.7)
    {
        if (!PathDataByKey.TryGetValue(key, out string? data))
            data = PathDataByKey["help"];
        return new PathShape
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Data = ParseCached(data),
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
        };
    }
}
