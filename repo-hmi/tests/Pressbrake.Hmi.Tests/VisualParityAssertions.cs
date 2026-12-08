using System.Buffers.Binary;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using SkiaSharp;
using Xunit;

namespace Pressbrake.Hmi.Tests;

internal static class VisualParityAssertions
{
    internal static readonly SKColor TealChrome = new(0x4C, 0x98, 0xA8);
    internal static readonly SKColor MenuTeal = new(0x4B, 0x97, 0xA7);
    internal static readonly SKColor CanvasLight = new(0xEE, 0xEE, 0xEE);
    internal static readonly SKColor DialogBg = new(0xF8, 0xF8, 0xF5);
    internal static readonly SKColor UpGray = new(0xA1, 0xA6, 0xA4);
    internal static readonly SKColor TileTeal = new(0x6B, 0x93, 0x94);
    internal static readonly SKColor AttrLime = new(0x8F, 0xC2, 0x3C);
    internal static readonly SKColor RunGreen = new(0x16, 0xC5, 0x10);
    internal static readonly SKColor EdgeGray = new(0xC2, 0xC7, 0xC5);
    internal static readonly SKColor ConfirmGreen = new(0x84, 0xB7, 0x3C);
    internal static readonly SKColor CleanDark = new(0x18, 0x39, 0x40);
    internal static readonly SKColor RailIconInk = new(0xDE, 0xEC, 0xEC);
    internal static readonly SKColor YReadInk = new(0x75, 0x87, 0x8B);
    internal static readonly SKColor AlarmYellow = new(0xE8, 0xD8, 0x58);

    internal static bool IsLegacyDark(SKColor px) => px.Red < 35 && px.Green < 35 && px.Blue < 40;

    internal static SKBitmap CaptureBitmap(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var ms = new MemoryStream();
        frame!.Save(ms);
        var bmp = SKBitmap.Decode(ms.ToArray());
        Assert.NotNull(bmp);
        Assert.Equal((1280, 800), (bmp!.Width, bmp.Height));
        return bmp;
    }

    internal static bool ColorMatches(SKColor px, byte r, byte g, byte b, int tol = 8) =>
        Math.Abs(px.Red - r) <= tol && Math.Abs(px.Green - g) <= tol && Math.Abs(px.Blue - b) <= tol;

    internal static bool ColorMatches(SKColor px, SKColor target, int tol = 8) =>
        ColorMatches(px, target.Red, target.Green, target.Blue, tol);

    internal static double RatioMatchingInRect(SKBitmap bmp, int x0, int y0, int x1, int y1, Func<SKColor, bool> pred)
    {
        int matched = 0, total = 0;
        int sx0 = Math.Clamp(x0, 0, bmp.Width - 1), sx1 = Math.Clamp(x1, 0, bmp.Width);
        int sy0 = Math.Clamp(y0, 0, bmp.Height - 1), sy1 = Math.Clamp(y1, 0, bmp.Height);
        for (int y = sy0; y < sy1; y++)
            for (int x = sx0; x < sx1; x++)
            {
                total++;
                if (pred(bmp.GetPixel(x, y))) matched++;
            }
        return total == 0 ? 0.0 : (double)matched / total;
    }

    internal static int CountMatchingInRect(SKBitmap bmp, int x0, int y0, int x1, int y1, Func<SKColor, bool> pred)
    {
        int matched = 0;
        int sx0 = Math.Clamp(x0, 0, bmp.Width - 1), sx1 = Math.Clamp(x1, 0, bmp.Width);
        int sy0 = Math.Clamp(y0, 0, bmp.Height - 1), sy1 = Math.Clamp(y1, 0, bmp.Height);
        for (int y = sy0; y < sy1; y++)
            for (int x = sx0; x < sx1; x++)
                if (pred(bmp.GetPixel(x, y))) matched++;
        return matched;
    }

    internal static int CountDistinctFromInRect(SKBitmap bmp, int x0, int y0, int x1, int y1, SKColor bg, int minL1 = 25) =>
        CountMatchingInRect(bmp, x0, y0, x1, y1, px =>
            Math.Abs(px.Red - bg.Red) + Math.Abs(px.Green - bg.Green) + Math.Abs(px.Blue - bg.Blue) > minL1);

    internal static (int X0, int Y0, int X1, int Y1) GetControlWindowRect(Control control, TopLevel topLevel)
    {
        var origin = control.TranslatePoint(new Point(0, 0), topLevel);
        Assert.NotNull(origin);
        return (
            (int)Math.Round(origin!.Value.X),
            (int)Math.Round(origin.Value.Y),
            (int)Math.Round(origin.Value.X + control.Bounds.Width),
            (int)Math.Round(origin.Value.Y + control.Bounds.Height));
    }

    internal static void AssertIndustrialChrome(
        SKBitmap bmp, string tag, bool expectMenuIcon = true, bool allowAlarmTopBar = false)
    {
        double rail = RatioMatchingInRect(bmp, 8, 320, 88, 620, px => ColorMatches(px, TealChrome, 8));
        Assert.True(rail >= 0.75, $"{tag}: Left rail #4C98A8 ratio={rail:P1} < 75%.");

        if (expectMenuIcon)
        {
            int menuInk = CountDistinctFromInRect(bmp, 20, 668, 80, 736, TealChrome, 25);
            Assert.True(menuInk >= 30, $"{tag}: Menu rail icon ink={menuInk} < 30.");
        }

        double topBar = RatioMatchingInRect(bmp, 110, 4, 1180, 26,
            px => ColorMatches(px, TealChrome, 8) || (allowAlarmTopBar && ColorMatches(px, AlarmYellow, 12)));
        Assert.True(topBar >= 0.60, $"{tag}: Top bar ratio={topBar:P1} < 60%.");

        double bottomBar = RatioMatchingInRect(bmp, 110, 774, 1180, 796, px => ColorMatches(px, TealChrome, 8));
        Assert.True(bottomBar >= 0.60, $"{tag}: Bottom footer #4C98A8 ratio={bottomBar:P1} < 60%.");
    }

    internal static void AssertPb01OverviewParity(SKBitmap bmp, string tag)
    {
        AssertIndustrialChrome(bmp, tag);

        double canvas = RatioMatchingInRect(bmp, 110, 40, 1240, 620, px => ColorMatches(px, CanvasLight, 8));
        Assert.True(canvas >= 0.65, $"{tag}: Main canvas #EEEEEE ratio={canvas:P1} < 65%.");

        double dark = RatioMatchingInRect(bmp, 110, 40, 1240, 620, px => px.Red < 35 && px.Green < 35 && px.Blue < 40);
        Assert.True(dark < 0.02, $"{tag}: Legacy dark pixel ratio={dark:P2} >= 2%.");

        (string Name, int X0, int Y0, int X1, int Y1)[] iconZones =
        [
            ("Material", 500, 34, 528, 58), ("Punch", 812, 84, 848, 136), ("Die", 1034, 84, 1070, 136),
            ("Angle", 171, 179, 257, 254), ("Corrections", 860, 191, 936, 257), ("Finger", 140, 286, 204, 324),
            ("R", 139, 371, 219, 412), ("Z1", 559, 280, 639, 321), ("Z2", 559, 371, 639, 412),
        ];
        foreach (var (name, x0, y0, x1, y1) in iconZones)
        {
            int ink = CountDistinctFromInRect(bmp, x0, y0, x1, y1, CanvasLight, 25);
            Assert.True(ink >= 25, $"{tag}: SVG icon '{name}' ink={ink} < 25.");
        }

        AssertTileWithInk(bmp, tag, "Up", 145, 655, 245, 745, UpGray, 0.55, 30);
        AssertTileWithInk(bmp, tag, "List", 280, 655, 380, 745, TileTeal, 0.55, 30);
        AssertTileWithInk(bmp, tag, "Gauge", 415, 655, 515, 745, TileTeal, 0.55, 30);
        AssertTileWithInk(bmp, tag, "Attributes", 950, 655, 1050, 745, AttrLime, 0.55, 30);

        double f1 = RatioMatchingInRect(bmp, 805, 650, 860, 692, px => ColorMatches(px, TileTeal, 8));
        Assert.True(f1 >= 0.50, $"{tag}: F1 tile #6B9394 ratio={f1:P1} < 50%.");

        double runBg = RatioMatchingInRect(bmp, 1148, 650, 1268, 750, px => ColorMatches(px, RunGreen, 8));
        int runWhite = CountMatchingInRect(bmp, 1148, 650, 1268, 750, px => px.Red > 220 && px.Green > 220 && px.Blue > 220);
        Assert.True(runBg >= 0.55 && runWhite >= 40, $"{tag}: Run/INDEX bg={runBg:P1}, whiteInk={runWhite}.");

        double tab1 = RatioMatchingInRect(bmp, 1254, 375, 1276, 435, px => ColorMatches(px, EdgeGray, 8));
        double tab2 = RatioMatchingInRect(bmp, 1254, 528, 1276, 588, px => ColorMatches(px, EdgeGray, 8));
        Assert.True(tab1 >= 0.55 && tab2 >= 0.55, $"{tag}: Edge tabs #C2C7C5 ratios={tab1:P1}, {tab2:P1}.");
    }

    internal static void AssertPb02PartMenuParity(SKBitmap bmp, string tag)
    {
        AssertIndustrialChrome(bmp, tag);

        double dimmed = RatioMatchingInRect(bmp, 650, 120, 1200, 600, px =>
            px.Red is >= 95 and <= 130 && px.Green is >= 95 and <= 130 && px.Blue is >= 95 and <= 130);
        double pureCanvas = RatioMatchingInRect(bmp, 650, 120, 1200, 600, px => ColorMatches(px, CanvasLight, 4));
        Assert.True(dimmed >= 0.65 && pureCanvas == 0.0, $"{tag}: Dimmed right canvas={dimmed:P1}, pure#EEE={pureCanvas:P2}.");

        double menuBg = RatioMatchingInRect(bmp, 110, 250, 595, 765, px => ColorMatches(px, MenuTeal, 8));
        Assert.True(menuBg >= 0.65, $"{tag}: Part menu #4B97A7 ratio={menuBg:P1} < 65%.");

        int whiteRows = CountMatchingInRect(bmp, 130, 250, 520, 565, px => px.Red > 215 && px.Green > 215 && px.Blue > 215);
        Assert.True(whiteRows >= 80, $"{tag}: Part menu rows 1-5 white ink={whiteRows} < 80.");

        int redClose = CountMatchingInRect(bmp, 205, 576, 295, 638, px => px.Red >= 200 && px.Green <= 80 && px.Blue <= 70);
        Assert.True(redClose >= 20, $"{tag}: Part menu row 6 red close glyph={redClose} < 20.");

        int deferredInk = CountMatchingInRect(bmp, 130, 644, 500, 768, px =>
            px.Red >= 115 && px.Red <= 215 && px.Green >= 155 && px.Blue >= 165
            && !ColorMatches(px, MenuTeal, 12));
        Assert.True(deferredInk >= 40, $"{tag}: Part menu rows 7-8 deferred ink={deferredInk} < 40.");
    }

    internal static void AssertNavMenuRootParity(SKBitmap bmp, string tag)
    {
        AssertIndustrialChrome(bmp, tag);

        double dimmed = RatioMatchingInRect(bmp, 150, 80, 900, 520, px =>
            px.Red is >= 95 and <= 135 && px.Green is >= 95 and <= 135 && px.Blue is >= 95 and <= 135);
        Assert.True(dimmed >= 0.60, $"{tag}: Dimmed upper canvas={dimmed:P1} < 60%.");

        double rootMenu = RatioMatchingInRect(bmp, 110, 578, 535, 765, px => ColorMatches(px, MenuTeal, 8));
        Assert.True(rootMenu >= 0.65, $"{tag}: Root menu #4B97A7 ratio={rootMenu:P1} < 65%.");
    }

    internal static void AssertKeypadEntryParity(SKBitmap bmp, Button confirmButton, TopLevel topLevel)
    {
        double outerDim = RatioMatchingInRect(bmp, 115, 55, 260, 180, px => px.Red < 200 && px.Green > px.Red);
        double cardBg = RatioMatchingInRect(bmp, 360, 250, 640, 560, px => ColorMatches(px, DialogBg, 10));
        Assert.True(outerDim >= 0.50, $"Keypad veil dim ratio={outerDim:P1} < 50%.");
        Assert.True(cardBg >= 0.60, $"Keypad #F8F8F5 interior ratio={cardBg:P1} < 60%.");

        var r = GetControlWindowRect(confirmButton, topLevel);
        double confirmRatio = RatioMatchingInRect(bmp, r.X0, r.Y0, r.X1, r.Y1, px => ColorMatches(px, ConfirmGreen, 10));
        Assert.True(confirmRatio >= 0.55, $"Keypad confirm #84B73C ratio={confirmRatio:P1} < 55%.");
    }

    internal static void AssertCycleModeDialogParity(SKBitmap bmp)
    {
        double hdr = RatioMatchingInRect(bmp, 420, 175, 860, 275, px => ColorMatches(px, TealChrome, 10));
        double body = RatioMatchingInRect(bmp, 360, 280, 920, 560, px => ColorMatches(px, DialogBg, 10));
        Assert.True(hdr >= 0.30 && body >= 0.25, $"Cycle Mode dialog header={hdr:P1}, body={body:P1}.");
    }

    internal static void AssertCleaningOverlayParity(SKBitmap bmp)
    {
        double railClean = RatioMatchingInRect(bmp, 20, 250, 85, 500, px => ColorMatches(px, CleanDark, 8));
        double bodyClean = RatioMatchingInRect(bmp, 200, 120, 1050, 620, px => ColorMatches(px, CleanDark, 8));
        Assert.True(railClean >= 0.80 && bodyClean >= 0.80, $"Cleaning #183940 rail={railClean:P1}, body={bodyClean:P1}.");
    }

    internal static int AssertPngHeaderAndDistinctColors(byte[] bytes, SKBitmap decoded, string fileName)
    {
        Assert.True(bytes.Length > 5_000, $"Expected > 5,000 bytes for {fileName}, got {bytes.Length}.");
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
        Assert.Equal("IHDR", Encoding.ASCII.GetString(bytes, 12, 4));
        Assert.Equal((1280, 800), (BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4))));
        var sampled = new HashSet<uint>();
        for (int y = 4; y < decoded.Height; y += 8)
            for (int x = 4; x < decoded.Width; x += 8)
            {
                var px = decoded.GetPixel(x, y);
                sampled.Add(((uint)px.Red << 16) | ((uint)px.Green << 8) | px.Blue);
            }
        Assert.True(sampled.Count >= 4, $"Expected >= 4 distinct sampled colors in {fileName}.");
        return sampled.Count;
    }

    internal static void AssertMigratedBaselineParity(SKBitmap bmp, string id, string lang)
    {
        if (id == "PB01") AssertPb01OverviewParity(bmp, $"{id}_{lang}");
        else if (id == "PB02-PART-MENU") AssertPb02PartMenuParity(bmp, $"{id}_{lang}");
        else if (id == "NAV-MENU") AssertNavMenuRootParity(bmp, $"{id}_{lang}");
        else VisualWave2ParityAssertions.AssertWave2BaselineParity(bmp, id, lang);
    }

    private static void AssertTileWithInk(
        SKBitmap bmp, string tag, string name, int x0, int y0, int x1, int y1,
        SKColor bg, double minBgRatio, int minInkPixels)
    {
        double ratio = RatioMatchingInRect(bmp, x0, y0, x1, y1, px => ColorMatches(px, bg, 8));
        int ink = CountDistinctFromInRect(bmp, x0, y0, x1, y1, bg, 25);
        Assert.True(ratio >= minBgRatio && ink >= minInkPixels, $"{tag}: Tile '{name}' bg={ratio:P1}, ink={ink}.");
    }
}
