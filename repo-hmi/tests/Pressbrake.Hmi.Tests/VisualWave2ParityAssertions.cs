using SkiaSharp;
using Xunit;
using Vp = Pressbrake.Hmi.Tests.VisualParityAssertions;

namespace Pressbrake.Hmi.Tests;

internal static class VisualWave2ParityAssertions
{
    private static readonly SKColor SkyCanvas = new(0xA9, 0xC5, 0xDF);
    private static readonly SKColor SkySelectedBlue = new(0x00, 0x70, 0xBA);
    private static readonly SKColor SkyHeaderTeal = new(0x59, 0x90, 0x9E);
    private static readonly SKColor SkyPrimaryTeal = new(0x36, 0x70, 0x7D);
    private static readonly SKColor SkySecondarySlate = new(0x75, 0x94, 0x96);
    private static readonly SKColor BackupDryRunGreen = new(0x2E, 0x7D, 0x32);
    private static readonly SKColor ServiceCanvas = new(0xD9, 0xE4, 0xE8);
    private static readonly SKColor ServiceWarnBanner = new(0xF7, 0xE7, 0xB4);
    private static readonly SKColor ToolDiagramTeal = new(0x4B, 0x91, 0xA1);
    private static readonly SKColor ToolOlive = new(0x48, 0x6B, 0x49);
    private static readonly SKColor MessagesStopBrick = new(0xC4, 0x3C, 0x29);

    internal static void AssertWave2BaselineParity(SKBitmap bmp, string id, string lang)
    {
        string tag = $"{id}_{lang}";
        switch (id)
        {
            case "PB02":
            case "TRANSFER":
            case "BACKUP-RESTORE":
                AssertExplorerFamily(bmp, id, tag);
                break;

            case "PB07":
            case "PB07-CUSTOM":
            case "PB10":
            case "PB11":
            case "PB11-P1":
            case "PB11-P2":
            case "PB11-P3":
            case "PB11-P4":
            case "PB11-P5":
            case "PB11-P6":
            case "PB11-CLOCK":
                AssertSkyBlueFamily(bmp, id, tag);
                break;

            case "INFORMATION":
            case "STATISTICS":
            case "SERVICE-LOGS":
            case "PARAMETERS-QUIT":
                AssertServiceSlimFamily(bmp, tag);
                break;

            case "PB03":
            case "PB04":
            case "PB05":
            case "PB06":
            case "PB08":
            case "PB09":
            case "PB12":
                AssertStandardLightFamily(bmp, id, tag);
                break;

            default:
                Assert.Fail($"{tag}: Unmapped baseline id '{id}' has no Wave-2 visual parity assertions.");
                break;
        }
    }

    private static void AssertExplorerFamily(SKBitmap bmp, string id, string tag)
    {
        double topBar = Vp.RatioMatchingInRect(bmp, 30, 4, 1200, 24, px => Vp.ColorMatches(px, Vp.TealChrome, 8));
        double botBar = Vp.RatioMatchingInRect(bmp, 30, 776, 1200, 796, px => Vp.ColorMatches(px, Vp.TealChrome, 8));
        Assert.True(topBar >= 0.55 && botBar >= 0.55, $"{tag}: Explorer top={topBar:P1}, bot={botBar:P1} (< 55%).");

        double leftStripTeal = Vp.RatioMatchingInRect(bmp, 12, 200, 80, 550, px => Vp.ColorMatches(px, Vp.TealChrome, 8));
        Assert.True(leftStripTeal < 0.08, $"{tag}: Explorer unexpectedly drew 100px teal rail ({leftStripTeal:P1} >= 8%).");

        double light = Vp.RatioMatchingInRect(bmp, 30, 40, 1250, 750, px => px.Red >= 220 && px.Green >= 225 && px.Blue >= 225);
        Assert.True(light >= 0.50, $"{tag}: Explorer light dominance={light:P1} < 50%.");
        AssertLowDark(bmp, tag, 30, 40, 1250, 750);

        if (id == "PB02")
        {
            int teal = Vp.CountMatchingInRect(bmp, 20, 80, 1260, 680,
                px => Vp.ColorMatches(px, Vp.MenuTeal, 10) || Vp.ColorMatches(px, Vp.TealChrome, 10));
            Assert.True(teal >= 200, $"{tag}: PB02 selected/header teal={teal} < 200.");
        }
        else if (id == "TRANSFER")
        {
            int stage = Vp.CountMatchingInRect(bmp, 270, 250, 470, 560, px => Vp.ColorMatches(px, Vp.ConfirmGreen, 14));
            Assert.True(stage >= 400, $"{tag}: TRANSFER stage green={stage} < 400.");
        }
        else if (id == "BACKUP-RESTORE")
        {
            int accent = Vp.CountMatchingInRect(bmp, 20, 40, 1260, 760,
                px => Vp.ColorMatches(px, BackupDryRunGreen, 16)
                    || Vp.ColorMatches(px, Vp.ConfirmGreen, 14)
                    || Vp.ColorMatches(px, Vp.MenuTeal, 10));
            Assert.True(accent >= 300, $"{tag}: BACKUP-RESTORE accent={accent} < 300.");
        }
    }

    private static void AssertSkyBlueFamily(SKBitmap bmp, string id, string tag)
    {
        Vp.AssertIndustrialChrome(bmp, tag, expectMenuIcon: id is not ("PB11-CLOCK" or "PB07-CUSTOM"));

        double sky = Vp.RatioMatchingInRect(bmp, 115, 45, 1250, 755, px => Vp.ColorMatches(px, SkyCanvas, 10));
        Assert.True(sky >= 0.28, $"{tag}: Sky-Blue #A9C5DF ratio={sky:P1} < 28%.");
        AssertLowDark(bmp, tag, 115, 45, 1250, 755);

        if (id == "PB07")
        {
            int cobalt = Vp.CountMatchingInRect(bmp, 120, 90, 1240, 500, px => Vp.ColorMatches(px, SkySelectedBlue, 12));
            Assert.True(cobalt >= 1_000, $"{tag}: PB07 cobalt selected row={cobalt} < 1000.");
        }
        else if (id == "PB10")
        {
            int stopRed = Vp.CountMatchingInRect(bmp, 1080, 620, 1270, 765, px => px.Red >= 210 && px.Green <= 50 && px.Blue <= 50);
            Assert.True(stopRed >= 1_500, $"{tag}: PB10 red STOP={stopRed} < 1500.");
        }
        else if (id == "PB11-CLOCK")
        {
            int primaryBtn = Vp.CountMatchingInRect(bmp, 115, 670, 450, 768, px => Vp.ColorMatches(px, SkyPrimaryTeal, 12));
            int stepTiles = Vp.CountMatchingInRect(bmp, 320, 110, 850, 380, px => Vp.ColorMatches(px, SkySecondarySlate, 14));
            int selField = Vp.CountMatchingInRect(bmp, 130, 100, 330, 210, px => px.Red >= 185 && px.Green >= 215 && px.Blue >= 225);
            Assert.True(primaryBtn >= 400 && stepTiles >= 3_000 && selField >= 4_000,
                $"{tag}: PB11-CLOCK save={primaryBtn}, stepTiles={stepTiles}, selField={selField}.");
        }
        else if (id == "PB11" || id.StartsWith("PB11-P", StringComparison.Ordinal))
        {
            int primaryBtn = Vp.CountMatchingInRect(bmp, 115, 670, 450, 768, px => Vp.ColorMatches(px, SkyPrimaryTeal, 12));
            Assert.True(primaryBtn >= 400, $"{tag}: PB11 primary button #36707D={primaryBtn} < 400.");
            if (id is "PB11-P5" or "PB11-P6")
            {
                int listHdr = Vp.CountMatchingInRect(bmp, 130, 180, 1050, 340, px => Vp.ColorMatches(px, SkyHeaderTeal, 10));
                Assert.True(listHdr >= 800, $"{tag}: {id} list header #59909E={listHdr} < 800.");
            }
        }
    }

    private static void AssertServiceSlimFamily(SKBitmap bmp, string tag)
    {
        double slimRail = Vp.RatioMatchingInRect(bmp, 6, 120, 58, 680, px => Vp.ColorMatches(px, Vp.TealChrome, 8));
        Assert.True(slimRail >= 0.75, $"{tag}: Service 64px rail #4C98A8 ratio={slimRail:P1} < 75%.");

        int backInk = Vp.CountDistinctFromInRect(bmp, 6, 708, 58, 768, Vp.TealChrome, 25);
        Assert.True(backInk >= 40, $"{tag}: Service back button ink={backInk} < 40.");

        double gutterTeal = Vp.RatioMatchingInRect(bmp, 70, 120, 98, 680, px => Vp.ColorMatches(px, Vp.TealChrome, 8));
        double gutterSlate = Vp.RatioMatchingInRect(bmp, 66, 120, 82, 680, px => Vp.ColorMatches(px, ServiceCanvas, 10));
        Assert.True(gutterTeal < 0.05 && gutterSlate >= 0.75,
            $"{tag}: Service gutter teal[70..98]={gutterTeal:P1} (<5%), slate[66..82]={gutterSlate:P1} (>=75%).");

        double topBar = Vp.RatioMatchingInRect(bmp, 100, 4, 1180, 24, px => Vp.ColorMatches(px, Vp.TealChrome, 8));
        double botBar = Vp.RatioMatchingInRect(bmp, 100, 776, 1180, 796, px => Vp.ColorMatches(px, Vp.TealChrome, 8));
        Assert.True(topBar >= 0.50 && botBar >= 0.50, $"{tag}: Service top={topBar:P1}, bot={botBar:P1} (< 50%).");

        double surface = Vp.RatioMatchingInRect(bmp, 75, 40, 1260, 760,
            px => Vp.ColorMatches(px, ServiceCanvas, 14) || (px.Red >= 225 && px.Green >= 230 && px.Blue >= 225));
        Assert.True(surface >= 0.60, $"{tag}: Service Ice-Slate/card ratio={surface:P1} < 60%.");

        int banner = Vp.CountMatchingInRect(bmp, 75, 65, 1265, 260, px => Vp.ColorMatches(px, ServiceWarnBanner, 14));
        Assert.True(banner >= 1_500, $"{tag}: Service amber notice #F7E7B4={banner} < 1500.");
        AssertLowDark(bmp, tag, 75, 40, 1260, 760);
    }

    private static void AssertStandardLightFamily(SKBitmap bmp, string id, string tag)
    {
        Vp.AssertIndustrialChrome(bmp, tag, allowAlarmTopBar: id == "PB12");

        double light = Vp.RatioMatchingInRect(bmp, 115, 40, 1250, 640, px => px.Red >= 220 && px.Green >= 220 && px.Blue >= 220);
        Assert.True(light >= 0.35, $"{tag}: Light canvas ratio={light:P1} < 35%.");
        AssertLowDark(bmp, tag, 115, 40, 1250, 640);

        switch (id)
        {
            case "PB03":
                int selRow = Vp.CountMatchingInRect(bmp, 110, 70, 1260, 300, px => Vp.ColorMatches(px, Vp.MenuTeal, 10));
                int lime = Vp.CountMatchingInRect(bmp, 120, 640, 1260, 760, px => Vp.ColorMatches(px, Vp.AttrLime, 10));
                Assert.True(selRow >= 1_000 && lime >= 1_000, $"{tag}: PB03 selRow={selRow}, lime={lime}.");
                break;

            case "PB04":
                int start = Vp.CountMatchingInRect(bmp, 1050, 640, 1270, 765, px => px.Green >= 180 && px.Green > px.Red + 30);
                Assert.True(start >= 800, $"{tag}: PB04 green START={start} < 800.");
                break;

            case "PB05":
            case "PB06":
                int card = Vp.CountMatchingInRect(bmp, 720, 45, 1260, 480, px => Vp.ColorMatches(px, ToolDiagramTeal, 10));
                int poly = Vp.CountMatchingInRect(bmp, 720, 45, 1260, 480, px => Vp.ColorMatches(px, ToolOlive, 12));
                Assert.True(card >= 15_000 && poly >= 400, $"{tag}: {id} diagram={card}, olive={poly}.");
                break;

            case "PB08":
                int cards = Vp.CountMatchingInRect(bmp, 115, 70, 1255, 620, px => px.Red >= 248 && px.Green >= 248 && px.Blue >= 248);
                int tiles = Vp.CountMatchingInRect(bmp, 115, 640, 1265, 765,
                    px => Vp.ColorMatches(px, SkyPrimaryTeal, 12) || Vp.ColorMatches(px, Vp.TileTeal, 10));
                Assert.True(cards >= 40_000 && tiles >= 1_000, $"{tag}: PB08 whiteCards={cards}, tiles={tiles}.");
                break;

            case "PB09":
                int stop = Vp.CountMatchingInRect(bmp, 1080, 620, 1270, 765, px => px.Red >= 210 && px.Green <= 50 && px.Blue <= 50);
                Assert.True(stop >= 1_500, $"{tag}: PB09 red STOP={stop} < 1500.");
                break;

            case "PB12":
                int brick = Vp.CountMatchingInRect(bmp, 1080, 620, 1270, 765, px => Vp.ColorMatches(px, MessagesStopBrick, 14));
                Assert.True(brick >= 1_200, $"{tag}: PB12 brick STOP={brick} < 1200.");
                break;
        }
    }

    internal static void AssertLowDark(SKBitmap bmp, string tag, int x0, int y0, int x1, int y1)
    {
        double dark = Vp.RatioMatchingInRect(bmp, x0, y0, x1, y1, Vp.IsLegacyDark);
        Assert.True(dark < 0.02, $"{tag}: Legacy dark pixel ratio={dark:P2} >= 2%.");
    }
}
