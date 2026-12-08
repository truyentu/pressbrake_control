using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;

/// <summary>
/// Immutable industrial HMI color tokens and layout geometry constants
/// extracted from approved PB01-B03 (panel.css) and contextual menu specs.
/// </summary>
public static class IndustrialPalette
{
    public const string DefaultFontFamily = "Segoe UI, Arial, sans-serif";

    // Fixed 1280x800 kiosk layout geometry constants
    public const double ViewportWidth = 1280;
    public const double ViewportHeight = 800;
    public const double LeftRailWidth = 100;
    public const double ServiceSlimRailWidth = 64;
    public const double TopBarHeight = 30;
    public const double BottomBarHeight = 30;
    public const double ContentWidth = ViewportWidth - LeftRailWidth;
    public const double ContentHeight = ViewportHeight - TopBarHeight - BottomBarHeight;
    public const double NavMenuWidth = 444;
    public const double PartMenuWidth = 507;
    public const double MenuRowHeight = 66;
    public const double DialogWidth = 690;
    public const double WideDialogWidth = 960;
    public const double DialogMaxHeight = 710;
    public const double DialogCornerRadius = 7;
    public const double DialogBorderThickness = 3;
    public const double TileCornerRadius = 3;

    // Primary chrome, rail, bars, canvas and base inks
    public static readonly Color WhiteColor = Color.FromRgb(0xFF, 0xFF, 0xFF);
    public static readonly Color ShellBackdropColor = Color.FromRgb(0xD7, 0xDF, 0xE0);
    public static readonly Color CanvasGrayColor = Color.FromRgb(0xEE, 0xEE, 0xEE);
    public static readonly Color BodyInkColor = Color.FromRgb(0x24, 0x30, 0x33);
    public static readonly Color RailTealColor = Color.FromRgb(0x4C, 0x98, 0xA8);
    public static readonly Color BarInkColor = Color.FromRgb(0xE8, 0xF2, 0xF3);
    public static readonly Color RailIconInkColor = Color.FromRgb(0xDE, 0xEC, 0xEC);
    public static readonly Color ClockInkColor = Color.FromRgb(0x17, 0x34, 0x3C);

    // Contextual menu overlays (REVIEW-NAVIGATION.html / REVIEW-PB02.html)
    public static readonly Color MenuRowTealColor = Color.FromRgb(0x4B, 0x97, 0xA7);
    public static readonly Color MenuDividerGrayColor = Color.FromRgb(0x92, 0x9B, 0x9B);
    public static readonly Color PartMenuCloseRedColor = Color.FromRgb(0xF1, 0x29, 0x19);
    // CSS #FFFFFF69 (#RRGGBBAA) -> ARGB(0x69, 0xFF, 0xFF, 0xFF)
    public static readonly Color PartMenuDeferredInkColor = Color.FromArgb(0x69, 0xFF, 0xFF, 0xFF);
    // CSS #00000088 / #0008 (#RRGGBBAA) -> ARGB(0x88, 0x00, 0x00, 0x00)
    public static readonly Color MenuDimVeilColor = Color.FromArgb(0x88, 0x00, 0x00, 0x00);
    public static readonly Color NavMenuSelectedOutlineColor = Color.FromRgb(0xFF, 0xDC, 0x72);
    public static readonly Color PartMenuSelectedOutlineColor = Color.FromRgb(0xF4, 0xD0, 0x63);

    // Bottom action tiles, F-keys, edge tabs and run tile
    public static readonly Color BottomTileTealColor = Color.FromRgb(0x6B, 0x93, 0x94);
    public static readonly Color BottomTileInkColor = Color.FromRgb(0xE2, 0xEB, 0xEB);
    public static readonly Color UpTileGrayColor = Color.FromRgb(0xA1, 0xA6, 0xA4);
    public static readonly Color UpTileInkColor = Color.FromRgb(0xE7, 0xEC, 0xE8);
    public static readonly Color GaugeInkColor = Color.FromRgb(0x25, 0x47, 0x4B);
    public static readonly Color FKeyInkColor = Color.FromRgb(0x29, 0x49, 0x4E);
    public static readonly Color AttributesLimeColor = Color.FromRgb(0x8F, 0xC2, 0x3C);
    public static readonly Color AttributesInkColor = Color.FromRgb(0x26, 0x3F, 0x41);
    public static readonly Color AttributesSheetFillColor = Color.FromRgb(0xEE, 0xF4, 0xE9);
    public static readonly Color RunGreenColor = Color.FromRgb(0x16, 0xC5, 0x10);
    public static readonly Color EdgeTabGrayColor = Color.FromRgb(0xC2, 0xC7, 0xC5);
    public static readonly Color EdgeInkColor = Color.FromRgb(0x48, 0x5B, 0x5E);

    // Secondary readout and axis metadata inks
    public static readonly Color ModeInkColor = Color.FromRgb(0x65, 0x7D, 0x80);
    public static readonly Color XModeInkColor = Color.FromRgb(0x78, 0x86, 0x8A);
    public static readonly Color StationInkColor = Color.FromRgb(0xA1, 0xAA, 0xA9);
    public static readonly Color YReadInkColor = Color.FromRgb(0x75, 0x87, 0x8B);
    public static readonly Color CorrectionsInkColor = Color.FromRgb(0x81, 0x90, 0x8D);
    public static readonly Color AxisActualInkColor = Color.FromRgb(0x7D, 0x8F, 0x91);
    public static readonly Color AxisCorrectionInkColor = Color.FromRgb(0x69, 0x80, 0x84);
    public static readonly Color UnitInkColor = Color.FromRgb(0x73, 0x87, 0x8B);

    // Modal veil, dialog framing, option rows and action buttons
    // CSS #203A3A5A (#RRGGBBAA) -> ARGB(0x5A, 0x20, 0x3A, 0x3A)
    public static readonly Color ModalVeilColor = Color.FromArgb(0x5A, 0x20, 0x3A, 0x3A);
    public static readonly Color DialogBackgroundColor = Color.FromRgb(0xF8, 0xF8, 0xF5);
    public static readonly Color DialogBorderColor = Color.FromRgb(0x54, 0x8E, 0x9A);
    // CSS #183A3B66 (#RRGGBBAA) -> ARGB(0x66, 0x18, 0x3A, 0x3B)
    public static readonly Color DialogShadowColor = Color.FromArgb(0x66, 0x18, 0x3A, 0x3B);
    public static readonly Color ContextInkColor = Color.FromRgb(0x60, 0x77, 0x7C);
    public static readonly Color OptionTealColor = Color.FromRgb(0x69, 0x96, 0x98);
    public static readonly Color OptionSelectedBackgroundColor = Color.FromRgb(0x85, 0xAB, 0x46);
    public static readonly Color OptionSelectedInkColor = Color.FromRgb(0x19, 0x33, 0x36);
    public static readonly Color OptionLockedBackgroundColor = Color.FromRgb(0xD5, 0xDC, 0xDA);
    public static readonly Color OptionLockedInkColor = Color.FromRgb(0x5E, 0x70, 0x71);
    public static readonly Color ConfirmButtonBackgroundColor = Color.FromRgb(0x8A, 0xC1, 0x3A);
    public static readonly Color ConfirmButtonInkColor = Color.FromRgb(0x24, 0x36, 0x38);
    public static readonly Color CancelButtonBackgroundColor = Color.FromRgb(0xDC, 0xE3, 0xE1);
    public static readonly Color CancelButtonInkColor = Color.FromRgb(0x35, 0x4B, 0x4E);

    // Keypad, input box, banners, copy/quick controls and cleaning overlay
    public static readonly Color KeypadKeyInkColor = Color.FromRgb(0x13, 0x2D, 0x33);
    public static readonly Color KeypadSmallKeyInkColor = Color.FromRgb(0xEF, 0xF4, 0xF4);
    public static readonly Color KeypadConfirmBackgroundColor = Color.FromRgb(0x84, 0xB7, 0x3C);
    public static readonly Color KeypadCancelRedColor = Color.FromRgb(0xCE, 0x32, 0x1D);
    public static readonly Color InputBorderColor = Color.FromRgb(0xAD, 0xC6, 0xC7);
    public static readonly Color InputInkColor = Color.FromRgb(0x1C, 0x37, 0x3B);
    public static readonly Color KeyDisabledBackgroundColor = Color.FromRgb(0xC6, 0xD0, 0xCC);
    public static readonly Color KeyDisabledInkColor = Color.FromRgb(0x68, 0x7B, 0x77);
    public static readonly Color NoticeBackgroundColor = Color.FromRgb(0xE5, 0xEC, 0xE9);
    public static readonly Color NoticeBorderColor = Color.FromRgb(0x7F, 0x9D, 0x91);
    public static readonly Color ErrorBackgroundColor = Color.FromRgb(0xF5, 0xE3, 0xDA);
    public static readonly Color ErrorBorderColor = Color.FromRgb(0xC2, 0x59, 0x47);
    public static readonly Color ErrorInkColor = Color.FromRgb(0xA3, 0x34, 0x2B);
    public static readonly Color CleaningBackgroundColor = Color.FromRgb(0x18, 0x39, 0x40);
    public static readonly Color FocusOutlineAmberColor = Color.FromRgb(0xE6, 0xA5, 0x30);
    public static readonly Color QuickTileBackgroundColor = Color.FromRgb(0xE1, 0xEB, 0xE7);
    public static readonly Color QuickTileBorderColor = Color.FromRgb(0xB6, 0xCD, 0xC4);
    public static readonly Color FilterChipBackgroundColor = Color.FromRgb(0xE2, 0xEA, 0xE8);
    public static readonly Color TableDividerBorderColor = Color.FromRgb(0xC6, 0xD5, 0xD0);
    public static readonly Color CopyExcludedInkColor = Color.FromRgb(0x82, 0x91, 0x8F);
    public static readonly Color ReadOnlyRowInkColor = Color.FromRgb(0x78, 0x90, 0x88);
    public static readonly Color ModeFootInkColor = Color.FromRgb(0x68, 0x7E, 0x7E);
    public static readonly Color ReceiptInkColor = Color.FromRgb(0x3C, 0x6B, 0x64);

    // Wave-2 CybTouch Sky-Blue family (PB07, PB07-CUSTOM, PB10, PB11*)
    public static readonly Color SkyCanvasColor = Color.FromRgb(0xA9, 0xC5, 0xDF);
    public static readonly Color SkyPanelBorderColor = Color.FromRgb(0x7E, 0x9C, 0xB5);
    public static readonly Color SkySelectedRowBlueColor = Color.FromRgb(0x00, 0x70, 0xBA);
    public static readonly Color SkyHeaderTealColor = Color.FromRgb(0x59, 0x90, 0x9E);
    public static readonly Color SkyPrimaryBtnTealColor = Color.FromRgb(0x33, 0x76, 0x84);
    public static readonly Color SkySecondaryBtnColor = Color.FromRgb(0x75, 0x94, 0x96);
    public static readonly Color IoLedOnGreenColor = Color.FromRgb(0x24, 0xD6, 0x28);
    public static readonly Color IoLedOffGrayColor = Color.FromRgb(0x84, 0x98, 0xA8);

    // Wave-2 Service Ice-Slate family (INFORMATION, STATISTICS, SERVICE-LOGS, PARAMETERS-QUIT)
    public static readonly Color ServiceCanvasColor = Color.FromRgb(0xD9, 0xE4, 0xE8);
    public static readonly Color ServiceCardColor = Color.FromRgb(0xEE, 0xF2, 0xEE);
    public static readonly Color ServiceTableHeaderColor = Color.FromRgb(0xC5, 0xD5, 0xDA);
    public static readonly Color ServiceWarnBannerBgColor = Color.FromRgb(0xF7, 0xE7, 0xB4);
    public static readonly Color ServiceWarnBannerBorderColor = Color.FromRgb(0xC5, 0xA1, 0x3B);

    // Wave-2 Explorer, Tool Diagram and Alarm/Stop tokens
    public static readonly Color ExplorerCanvasColor = Color.FromRgb(0xF0, 0xF3, 0xF2);
    public static readonly Color ExplorerPaneBgColor = Color.FromRgb(0xF7, 0xF9, 0xF8);
    public static readonly Color EmergencyStopRedColor = Color.FromRgb(0xF0, 0x16, 0x16);
    public static readonly Color MessagesStopBrickColor = Color.FromRgb(0xC4, 0x3C, 0x29);
    public static readonly Color ActiveAlarmBannerYellowColor = Color.FromRgb(0xE8, 0xD8, 0x58);
    public static readonly Color ToolDiagramTealBgColor = Color.FromRgb(0x4B, 0x91, 0xA1);
    public static readonly Color ToolProfileOliveColor = Color.FromRgb(0x48, 0x6B, 0x49);

    // Immutable thread-safe brushes (no AvaloniaObject thread affinity)
    public static readonly ISolidColorBrush WhiteBrush = Brush(WhiteColor);
    public static readonly ISolidColorBrush ShellBackdropBrush = Brush(ShellBackdropColor);
    public static readonly ISolidColorBrush CanvasGrayBrush = Brush(CanvasGrayColor);
    public static readonly ISolidColorBrush BodyInkBrush = Brush(BodyInkColor);
    public static readonly ISolidColorBrush RailTealBrush = Brush(RailTealColor);
    public static readonly ISolidColorBrush BarInkBrush = Brush(BarInkColor);
    public static readonly ISolidColorBrush RailIconInkBrush = Brush(RailIconInkColor);
    public static readonly ISolidColorBrush ClockInkBrush = Brush(ClockInkColor);

    public static readonly ISolidColorBrush MenuRowTealBrush = Brush(MenuRowTealColor);
    public static readonly ISolidColorBrush MenuDividerGrayBrush = Brush(MenuDividerGrayColor);
    public static readonly ISolidColorBrush PartMenuCloseRedBrush = Brush(PartMenuCloseRedColor);
    public static readonly ISolidColorBrush PartMenuDeferredInkBrush = Brush(PartMenuDeferredInkColor);
    public static readonly ISolidColorBrush MenuDimVeilBrush = Brush(MenuDimVeilColor);
    public static readonly ISolidColorBrush NavMenuSelectedOutlineBrush = Brush(NavMenuSelectedOutlineColor);
    public static readonly ISolidColorBrush PartMenuSelectedOutlineBrush = Brush(PartMenuSelectedOutlineColor);

    public static readonly ISolidColorBrush BottomTileTealBrush = Brush(BottomTileTealColor);
    public static readonly ISolidColorBrush BottomTileInkBrush = Brush(BottomTileInkColor);
    public static readonly ISolidColorBrush UpTileGrayBrush = Brush(UpTileGrayColor);
    public static readonly ISolidColorBrush UpTileInkBrush = Brush(UpTileInkColor);
    public static readonly ISolidColorBrush GaugeInkBrush = Brush(GaugeInkColor);
    public static readonly ISolidColorBrush FKeyInkBrush = Brush(FKeyInkColor);
    public static readonly ISolidColorBrush AttributesLimeBrush = Brush(AttributesLimeColor);
    public static readonly ISolidColorBrush AttributesInkBrush = Brush(AttributesInkColor);
    public static readonly ISolidColorBrush AttributesSheetFillBrush = Brush(AttributesSheetFillColor);
    public static readonly ISolidColorBrush RunGreenBrush = Brush(RunGreenColor);
    public static readonly ISolidColorBrush EdgeTabGrayBrush = Brush(EdgeTabGrayColor);
    public static readonly ISolidColorBrush EdgeInkBrush = Brush(EdgeInkColor);

    public static readonly ISolidColorBrush ModeInkBrush = Brush(ModeInkColor);
    public static readonly ISolidColorBrush XModeInkBrush = Brush(XModeInkColor);
    public static readonly ISolidColorBrush StationInkBrush = Brush(StationInkColor);
    public static readonly ISolidColorBrush YReadInkBrush = Brush(YReadInkColor);
    public static readonly ISolidColorBrush CorrectionsInkBrush = Brush(CorrectionsInkColor);
    public static readonly ISolidColorBrush AxisActualInkBrush = Brush(AxisActualInkColor);
    public static readonly ISolidColorBrush AxisCorrectionInkBrush = Brush(AxisCorrectionInkColor);
    public static readonly ISolidColorBrush UnitInkBrush = Brush(UnitInkColor);

    public static readonly ISolidColorBrush ModalVeilBrush = Brush(ModalVeilColor);
    public static readonly ISolidColorBrush DialogBackgroundBrush = Brush(DialogBackgroundColor);
    public static readonly ISolidColorBrush DialogBorderBrush = Brush(DialogBorderColor);
    public static readonly ISolidColorBrush DialogShadowBrush = Brush(DialogShadowColor);
    public static readonly ISolidColorBrush ContextInkBrush = Brush(ContextInkColor);
    public static readonly ISolidColorBrush OptionTealBrush = Brush(OptionTealColor);
    public static readonly ISolidColorBrush OptionSelectedBackgroundBrush = Brush(OptionSelectedBackgroundColor);
    public static readonly ISolidColorBrush OptionSelectedInkBrush = Brush(OptionSelectedInkColor);
    public static readonly ISolidColorBrush OptionLockedBackgroundBrush = Brush(OptionLockedBackgroundColor);
    public static readonly ISolidColorBrush OptionLockedInkBrush = Brush(OptionLockedInkColor);
    public static readonly ISolidColorBrush ConfirmButtonBackgroundBrush = Brush(ConfirmButtonBackgroundColor);
    public static readonly ISolidColorBrush ConfirmButtonInkBrush = Brush(ConfirmButtonInkColor);
    public static readonly ISolidColorBrush CancelButtonBackgroundBrush = Brush(CancelButtonBackgroundColor);
    public static readonly ISolidColorBrush CancelButtonInkBrush = Brush(CancelButtonInkColor);

    public static readonly ISolidColorBrush KeypadKeyInkBrush = Brush(KeypadKeyInkColor);
    public static readonly ISolidColorBrush KeypadSmallKeyInkBrush = Brush(KeypadSmallKeyInkColor);
    public static readonly ISolidColorBrush KeypadConfirmBackgroundBrush = Brush(KeypadConfirmBackgroundColor);
    public static readonly ISolidColorBrush KeypadCancelRedBrush = Brush(KeypadCancelRedColor);
    public static readonly ISolidColorBrush InputBorderBrush = Brush(InputBorderColor);
    public static readonly ISolidColorBrush InputInkBrush = Brush(InputInkColor);
    public static readonly ISolidColorBrush KeyDisabledBackgroundBrush = Brush(KeyDisabledBackgroundColor);
    public static readonly ISolidColorBrush KeyDisabledInkBrush = Brush(KeyDisabledInkColor);
    public static readonly ISolidColorBrush NoticeBackgroundBrush = Brush(NoticeBackgroundColor);
    public static readonly ISolidColorBrush NoticeBorderBrush = Brush(NoticeBorderColor);
    public static readonly ISolidColorBrush ErrorBackgroundBrush = Brush(ErrorBackgroundColor);
    public static readonly ISolidColorBrush ErrorBorderBrush = Brush(ErrorBorderColor);
    public static readonly ISolidColorBrush ErrorInkBrush = Brush(ErrorInkColor);
    public static readonly ISolidColorBrush CleaningBackgroundBrush = Brush(CleaningBackgroundColor);
    public static readonly ISolidColorBrush FocusOutlineAmberBrush = Brush(FocusOutlineAmberColor);
    public static readonly ISolidColorBrush QuickTileBackgroundBrush = Brush(QuickTileBackgroundColor);
    public static readonly ISolidColorBrush QuickTileBorderBrush = Brush(QuickTileBorderColor);
    public static readonly ISolidColorBrush FilterChipBackgroundBrush = Brush(FilterChipBackgroundColor);
    public static readonly ISolidColorBrush TableDividerBorderBrush = Brush(TableDividerBorderColor);
    public static readonly ISolidColorBrush CopyExcludedInkBrush = Brush(CopyExcludedInkColor);
    public static readonly ISolidColorBrush ReadOnlyRowInkBrush = Brush(ReadOnlyRowInkColor);
    public static readonly ISolidColorBrush ModeFootInkBrush = Brush(ModeFootInkColor);
    public static readonly ISolidColorBrush ReceiptInkBrush = Brush(ReceiptInkColor);

    public static readonly ISolidColorBrush SkyCanvasBrush = Brush(SkyCanvasColor);
    public static readonly ISolidColorBrush SkyPanelBorderBrush = Brush(SkyPanelBorderColor);
    public static readonly ISolidColorBrush SkySelectedRowBlueBrush = Brush(SkySelectedRowBlueColor);
    public static readonly ISolidColorBrush SkyHeaderTealBrush = Brush(SkyHeaderTealColor);
    public static readonly ISolidColorBrush SkyPrimaryBtnTealBrush = Brush(SkyPrimaryBtnTealColor);
    public static readonly ISolidColorBrush SkySecondaryBtnBrush = Brush(SkySecondaryBtnColor);
    public static readonly ISolidColorBrush IoLedOnGreenBrush = Brush(IoLedOnGreenColor);
    public static readonly ISolidColorBrush IoLedOffGrayBrush = Brush(IoLedOffGrayColor);

    public static readonly ISolidColorBrush ServiceCanvasBrush = Brush(ServiceCanvasColor);
    public static readonly ISolidColorBrush ServiceCardBrush = Brush(ServiceCardColor);
    public static readonly ISolidColorBrush ServiceTableHeaderBrush = Brush(ServiceTableHeaderColor);
    public static readonly ISolidColorBrush ServiceWarnBannerBgBrush = Brush(ServiceWarnBannerBgColor);
    public static readonly ISolidColorBrush ServiceWarnBannerBorderBrush = Brush(ServiceWarnBannerBorderColor);

    public static readonly ISolidColorBrush ExplorerCanvasBrush = Brush(ExplorerCanvasColor);
    public static readonly ISolidColorBrush ExplorerPaneBgBrush = Brush(ExplorerPaneBgColor);
    public static readonly ISolidColorBrush EmergencyStopRedBrush = Brush(EmergencyStopRedColor);
    public static readonly ISolidColorBrush MessagesStopBrickBrush = Brush(MessagesStopBrickColor);
    public static readonly ISolidColorBrush ActiveAlarmBannerYellowBrush = Brush(ActiveAlarmBannerYellowColor);
    public static readonly ISolidColorBrush ToolDiagramTealBgBrush = Brush(ToolDiagramTealBgColor);
    public static readonly ISolidColorBrush ToolProfileOliveBrush = Brush(ToolProfileOliveColor);

    private static ISolidColorBrush Brush(Color color) => new ImmutableSolidColorBrush(color);
}
