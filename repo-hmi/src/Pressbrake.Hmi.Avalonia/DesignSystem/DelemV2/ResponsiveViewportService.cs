namespace Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;

public enum DelemViewportTier
{
    TierXl1920x1080 = 0,
    TierL11600x900 = 1,
    TierL21366x768 = 2,
    TierM11280x800 = 3,
    TierM21280x1024 = 4,
}

public sealed record DelemViewportMetrics(
    DelemViewportTier Tier,
    string TierCode,
    int TargetWidth,
    int TargetHeight,
    bool IsCompactStack,
    double HeaderHeight,
    double ContextStripHeight,
    double ChevronBarHeight,
    double BottomBarHeight,
    double SubnavWidth,
    double IconRailWidth,
    double RightDockWidth,
    double CompactTopDockHeight,
    double ProgramSoftkeyWidth,
    double ActionSoftkeyWidth,
    double SidePreviewWidth,
    double ToolSetupUpperHeight,
    double MinTouchPx,
    double ReadoutFontSize,
    double BaseFontSize,
    double SmallFontSize,
    double RowPaddingY,
    int ProductGridColumns);

/// <summary>
/// 5-tier responsive breakpoint service (<c>UP-04</c> / <c>GB-05</c>) mapping physical viewport dimensions
/// to DA-69S 3-Zone Widescreen (<c>1920x1080</c>, <c>1600x900</c>, <c>1366x768</c>) or DA-69T 2-Band
/// Compact Stack (<c>1280x800</c>, <c>1280x1024</c>) without any <c>&lt;Viewbox&gt;</c> scaling blur.
/// </summary>
public static class ResponsiveViewportService
{
    public static readonly IReadOnlyList<(int Width, int Height, string Code)> TargetResolutions =
    [
        (1920, 1080, "TIER-XL"),
        (1600, 900, "TIER-L1"),
        (1366, 768, "TIER-L2"),
        (1280, 800, "TIER-M1"),
        (1280, 1024, "TIER-M2"),
    ];

    public static DelemViewportMetrics Resolve(double width, double height)
    {
        double w = double.IsFinite(width) && width > 100 ? width : 1920;
        double h = double.IsFinite(height) && height > 100 ? height : 1080;

        if (w >= 1800)
            return Build(DelemViewportTier.TierXl1920x1080);
        if (w >= 1500)
            return Build(DelemViewportTier.TierL11600x900);
        if (w >= 1340)
            return Build(DelemViewportTier.TierL21366x768);
        return h >= 920
            ? Build(DelemViewportTier.TierM21280x1024)
            : Build(DelemViewportTier.TierM11280x800);
    }

    public static bool TryParseResolutionArg(string? raw, out int width, out int height)
    {
        width = 1920;
        height = 1080;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string clean = raw.Trim().ToLowerInvariant().Replace('×', 'x');
        var parts = clean.Split('x', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0], out int w) || !int.TryParse(parts[1], out int h)) return false;
        if (w < 800 || w > 7680 || h < 600 || h > 4320) return false;
        width = w;
        height = h;
        return true;
    }

    public static DelemViewportMetrics Build(DelemViewportTier tier) => tier switch
    {
        DelemViewportTier.TierXl1920x1080 => new(
            tier, "TIER-XL", 1920, 1080, IsCompactStack: false,
            HeaderHeight: 40, ContextStripHeight: 42, ChevronBarHeight: 48, BottomBarHeight: 82,
            SubnavWidth: 216, IconRailWidth: 62, RightDockWidth: 520, CompactTopDockHeight: 0,
            ProgramSoftkeyWidth: 84, ActionSoftkeyWidth: 140, SidePreviewWidth: 420, ToolSetupUpperHeight: 370,
            MinTouchPx: 48, ReadoutFontSize: 34, BaseFontSize: 14, SmallFontSize: 12, RowPaddingY: 5.5, ProductGridColumns: 4),

        DelemViewportTier.TierL11600x900 => new(
            tier, "TIER-L1", 1600, 900, IsCompactStack: false,
            HeaderHeight: 36, ContextStripHeight: 36, ChevronBarHeight: 42, BottomBarHeight: 72,
            SubnavWidth: 184, IconRailWidth: 56, RightDockWidth: 436, CompactTopDockHeight: 0,
            ProgramSoftkeyWidth: 76, ActionSoftkeyWidth: 128, SidePreviewWidth: 360, ToolSetupUpperHeight: 296,
            MinTouchPx: 44, ReadoutFontSize: 28, BaseFontSize: 13, SmallFontSize: 11.5, RowPaddingY: 3.5, ProductGridColumns: 4),

        DelemViewportTier.TierL21366x768 => new(
            tier, "TIER-L2", 1366, 768, IsCompactStack: false,
            HeaderHeight: 32, ContextStripHeight: 32, ChevronBarHeight: 38, BottomBarHeight: 64,
            SubnavWidth: 156, IconRailWidth: 50, RightDockWidth: 372, CompactTopDockHeight: 0,
            ProgramSoftkeyWidth: 68, ActionSoftkeyWidth: 116, SidePreviewWidth: 324, ToolSetupUpperHeight: 236,
            MinTouchPx: 44, ReadoutFontSize: 23, BaseFontSize: 12, SmallFontSize: 11, RowPaddingY: 2.0, ProductGridColumns: 4),

        DelemViewportTier.TierM11280x800 => new(
            tier, "TIER-M1", 1280, 800, IsCompactStack: true,
            HeaderHeight: 32, ContextStripHeight: 32, ChevronBarHeight: 38, BottomBarHeight: 64,
            SubnavWidth: 98, IconRailWidth: 50, RightDockWidth: 0, CompactTopDockHeight: 172,
            ProgramSoftkeyWidth: 68, ActionSoftkeyWidth: 114, SidePreviewWidth: 316, ToolSetupUpperHeight: 244,
            MinTouchPx: 44, ReadoutFontSize: 23, BaseFontSize: 12, SmallFontSize: 10.8, RowPaddingY: 2.0, ProductGridColumns: 3),

        _ => new(
            DelemViewportTier.TierM21280x1024, "TIER-M2", 1280, 1024, IsCompactStack: true,
            HeaderHeight: 36, ContextStripHeight: 38, ChevronBarHeight: 42, BottomBarHeight: 74,
            SubnavWidth: 104, IconRailWidth: 54, RightDockWidth: 0, CompactTopDockHeight: 316,
            ProgramSoftkeyWidth: 72, ActionSoftkeyWidth: 120, SidePreviewWidth: 320, ToolSetupUpperHeight: 344,
            MinTouchPx: 44, ReadoutFontSize: 27, BaseFontSize: 13, SmallFontSize: 11.2, RowPaddingY: 3.5, ProductGridColumns: 3),
    };
}
