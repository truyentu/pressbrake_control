using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;

/// <summary>
/// Frozen Delem DA-69S / DA-69T flat industrial palette tokens verified against <c>B01</c>
/// (<c>docs/ui-v2-da69s/docs/drafts/g1-w1/prototype.css</c>).
/// </summary>
public static class DelemV2Palette
{
    public const string FontFamilyName = "Segoe UI, Inter, sans-serif";
    public static readonly FontFamily UiFont = new(FontFamilyName);
    public static readonly FontFamily MonoFont = new("Consolas, monospace");

    public static readonly IBrush ChromeTopBg = Brush(0xF3, 0xF2, 0xED);
    public static readonly IBrush ContextStripBg = Brush(0x9C, 0x9B, 0x93);
    public static readonly IBrush ChevronBarBg = Brush(0xEC, 0xEA, 0xE2);
    public static readonly IBrush ChevronItemBg = Brush(0xDC, 0xDA, 0xD0);
    public static readonly IBrush SubnavRailBg = Brush(0xDE, 0xDB, 0xD1);
    public static readonly IBrush SubnavItemBg = Brush(0xE6, 0xE3, 0xDA);
    public static readonly IBrush IconRailBg = Brush(0xE4, 0xE2, 0xD8);
    public static readonly IBrush RailBtnBg = Brush(0xF3, 0xF2, 0xEC);
    public static readonly IBrush SubjectTabBarBg = Brush(0xE3, 0xE1, 0xD8);
    public static readonly IBrush SubjectTabIdleBg = Brush(0xD5, 0xD2, 0xC6);
    public static readonly IBrush WorkspaceBg = Brush(0xFF, 0xFF, 0xFF);
    public static readonly IBrush SummaryCardBg = Brush(0xF0, 0xEF, 0xEA);
    public static readonly IBrush PanelSideBg = Brush(0xF7, 0xF6, 0xF1);
    public static readonly IBrush SoftkeyColBg = Brush(0xF1, 0xF0, 0xEB);
    public static readonly IBrush SoftkeySecondaryBg = Brush(0xDC, 0xE6, 0xF0);
    public static readonly IBrush SoftkeyProgramBg = Brush(0xB9, 0xCD, 0xE0);
    public static readonly IBrush BottomBarBg = Brush(0xEA, 0xE7, 0xDC);
    public static readonly IBrush Canvas3dBg = Brush(0xEE, 0xF0, 0xF2);
    public static readonly IBrush ToolRulerBg = Brush(0x46, 0x68, 0x96);
    public static readonly IBrush ToolBedBg = Brush(0x34, 0x52, 0x7A);
    public static readonly IBrush KeypadBg = Brush(0x0E, 0x43, 0x6B);
    public static readonly IBrush KeypadBtnBg = Brush(0xEA, 0xED, 0xF0);
    public static readonly IBrush ModalBackdropBg = new ImmutableSolidColorBrush(Color.FromArgb(0x6B, 0x0F, 0x17, 0x2A));
    public static readonly IBrush ModalSurfaceBg = Brush(0xF4, 0xF3, 0xEE);
    public static readonly IBrush ModalHeaderBg = Brush(0xDD, 0xE2, 0xE7);
    public static readonly IBrush ModalFooterBg = Brush(0xE6, 0xE4, 0xDC);
    public static readonly IBrush TableHeaderBg = Brush(0xDF, 0xE3, 0xE8);
    public static readonly IBrush SettingBarBg = Brush(0xF8, 0xFA, 0xFC);
    public static readonly IBrush SettingBarSelectedBg = Brush(0xFF, 0xFB, 0xEB);
    public static readonly IBrush CasHintBg = Brush(0xED, 0xF7, 0xF5);
    public static readonly IBrush CollisionRowBg = Brush(0xFE, 0xF2, 0xF2);
    public static readonly IBrush WarnBannerBg = Brush(0xFF, 0xF7, 0xED);
    public static readonly IBrush InfoBannerBg = Brush(0xEF, 0xF6, 0xFF);
    public static readonly IBrush OkBannerBg = Brush(0xEC, 0xFD, 0xF5);
    public static readonly IBrush ReadoutBoxBg = Brush(0xF2, 0xF7, 0xFC);
    public static readonly IBrush SimPillBg = Brush(0xE6, 0xEF, 0xF7);
    public static readonly IBrush SafeLockPillBg = Brush(0x14, 0x53, 0x2D);
    public static readonly IBrush ActiveModeTintBg = new ImmutableSolidColorBrush(Color.FromArgb(0x22, 0x2B, 0x68, 0x9C));
    public static readonly IBrush HudBarBg = new ImmutableSolidColorBrush(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF));
    public static readonly IBrushVpChip ChipIdleBg = new();

    public static readonly IBrush DelemBlue = Brush(0x2B, 0x68, 0x9C);
    public static readonly IBrush DelemDarkBlue = Brush(0x1C, 0x4B, 0x74);
    public static readonly IBrush DelemRed = Brush(0xC9, 0x30, 0x2C);
    public static readonly IBrush UpgradeTeal = Brush(0x0F, 0x76, 0x6E);
    public static readonly IBrush StatusValidGreen = Brush(0x2E, 0x8B, 0x3C);
    public static readonly IBrush StatusWarnAmber = Brush(0xD9, 0x77, 0x06);
    public static readonly IBrush StatusCollisionRed = Brush(0xC6, 0x28, 0x28);
    public static readonly IBrush CreaseActiveOrange = Brush(0xFF, 0x6D, 0x00);
    public static readonly IBrush CreaseDoneTeal = Brush(0x00, 0xA8, 0x96);
    public static readonly IBrush JogActiveSlate = Brush(0x5A, 0x66, 0x72);

    public static readonly IBrush TextPrimary = Brush(0x22, 0x26, 0x2A);
    public static readonly IBrush TextSecondary = Brush(0x55, 0x5B, 0x62);
    public static readonly IBrush TextLabelBlue = Brush(0x3A, 0x6B, 0x9C);
    public static readonly IBrush TextWhite = Brush(0xFF, 0xFF, 0xFF);
    public static readonly IBrush TextCollisionDark = Brush(0x99, 0x1B, 0x1B);
    public static readonly IBrush TextWarnDark = Brush(0x9A, 0x34, 0x12);
    public static readonly IBrush TextOkDark = Brush(0x14, 0x53, 0x2D);
    public static readonly IBrush TextSafeLockLight = Brush(0xBB, 0xF7, 0xD0);

    public static readonly IBrush BorderSubtle = Brush(0xCB, 0xC8, 0xBC);
    public static readonly IBrush BorderRow = Brush(0xE5, 0xE3, 0xDC);
    public static readonly IBrush BorderCasHint = Brush(0x9A, 0xD5, 0xCA);
    public static readonly IBrush BorderCollision = Brush(0xF8, 0x71, 0x71);
    public static readonly IBrush BorderWarn = Brush(0xFD, 0xBA, 0x74);
    public static readonly IBrush BorderInfo = Brush(0x93, 0xC5, 0xFD);

    public sealed class IBrushVpChip
    {
        public IBrush Idle { get; } = new ImmutableSolidColorBrush(Color.FromArgb(0xE0, 0x1C, 0x4B, 0x74));
        public IBrush Active { get; } = Brush(0xD9, 0x77, 0x06);
    }

    public static ImmutableSolidColorBrush Brush(byte r, byte g, byte b) =>
        new(Color.FromRgb(r, g, b));
}
