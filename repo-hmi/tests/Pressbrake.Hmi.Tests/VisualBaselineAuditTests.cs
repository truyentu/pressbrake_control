using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using Pressbrake.IpcMockServer;
using SkiaSharp;
using Xunit;
using Vp = Pressbrake.Hmi.Tests.VisualParityAssertions;

namespace Pressbrake.Hmi.Tests;

public sealed class VisualBaselineAuditTests
{
    public sealed record VisualAuditManifestEntry(
        string BaselineId, string Language, string FileName, int Width, int Height,
        long SizeBytes, string Sha256Hex, int DistinctColors, string MigrationTier);

    private static readonly string[] BaselineIds =
    [
        "PB01", "NAV-MENU", "PB02", "PB02-PART-MENU", "PB03", "PB04", "PB05", "PB06",
        "PB07", "PB07-CUSTOM", "PB08", "PB09", "PB10", "PB11", "PB11-P1", "PB11-P2",
        "PB11-P3", "PB11-P4", "PB11-P5", "PB11-P6", "PB11-CLOCK", "PB12", "TRANSFER",
        "BACKUP-RESTORE", "INFORMATION", "STATISTICS", "SERVICE-LOGS", "PARAMETERS-QUIT"
    ];

    private static PartProgramDto MakeAuditPart(string id = "PART-VIS-01") => new(
        id, "AuditBracket3mm", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 135.0, 500.0, 95.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    private static string ResolveScreenshotsDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Pressbrake.Hmi.slnx"))) dir = dir.Parent;
        if (dir is null) throw new InvalidOperationException("Could not locate Pressbrake.Hmi.slnx root.");
        return Directory.CreateDirectory(Path.Combine(dir.FullName, "artifacts", "screenshots")).FullName;
    }

    [AvaloniaFact]
    public async Task All28Baselines_Render1280x800_InBothViAndEn_AndWrite56NonBlankPngsPlusManifest()
    {
        Assert.Equal(28, BaselineIds.Distinct(StringComparer.Ordinal).Count());
        long nowMs = 10_000;
        string pipe = $"pb-vis-audit-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-VIS-01", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.SeedStatisticsForTest(128, 100, 12, 36_000_000L, 7_200_000L, 1_800_000L, 900_000L, 300_000L);
        server.Start();

        await using var client = new LocalIpcClient("hmi-vis-audit", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        await SendCommittedAsync(client, "TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}");
        await SendCommittedAsync(client, "SavePart", MakeAuditPart());

        var localizer = new HmiLocalizer();
        using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
        shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-VIS-01")), "B-1");
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        await SendCommittedAsync(client, "BackupCreate", new { name = "AuditBaseline", comment = "Visual audit seed" });
        await SendCommittedAsync(client, "TransferExportPackage", new
        {
            zone = TransferZoneKind.Local, packageName = "AuditSeedPkg.pbpart.json",
            selectedKeys = new[] { "PART_PART-VIS-01" }, includeDependenciesConsent = true, comment = "Audit"
        });

        string outDir = ResolveScreenshotsDirectory();
        var entries = new List<VisualAuditManifestEntry>(56);
        var shaByKey = new Dictionary<string, string>(StringComparer.Ordinal);
        var window = new KioskShellWindow(shell);
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((1280.0, 800.0), (window.Bounds.Width, window.Bounds.Height));

            foreach (string lang in new[] { "VI", "EN" })
            {
                localizer.SetLanguage(lang);
                await SendCommittedAsync(client, "SetLanguage", new { languageCode = lang });

                foreach (string id in BaselineIds)
                {
                    nowMs += 10;
                    Assert.True(await client.SendHeartbeatTickAsync(nowMs));
                    NavigateBaseline(shell, id);
                    await RefreshAsyncScreenIfNeeded(shell, id);

                    using var decoded = Vp.CaptureBitmap(window);
                    string fileName = $"{id}_{lang}.png";
                    string filePath = Path.Combine(outDir, fileName);
                    using (var data = decoded.Encode(SKEncodedImageFormat.Png, 100))
                    using (var fs = File.Open(filePath, FileMode.Create, FileAccess.Write, FileShare.Read))
                        data.SaveTo(fs);

                    byte[] bytes = await File.ReadAllBytesAsync(filePath);
                    int distinctColors = Vp.AssertPngHeaderAndDistinctColors(bytes, decoded, fileName);
                    Vp.AssertMigratedBaselineParity(decoded, id, lang);

                    string sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
                    shaByKey[$"{id}_{lang}"] = sha256;
                    string tier = ScreenModuleRegistry.IsFullBleedScreen(id, null) || id == "PB02-PART-MENU"
                        ? "MIGRATED_PARITY_VERIFIED" : "LEGACY_PENDING_WAVE2";
                    entries.Add(new(id, lang, fileName, 1280, 800, bytes.Length, sha256, distinctColors, tier));
                }
            }

            Assert.True(shell.NavigateTo("PB01-PREVIEW-2D3D", pushReturnTicket: false));
            using var previewBmp = Vp.CaptureBitmap(window);
            Vp.AssertIndustrialChrome(previewBmp, "PB01-PREVIEW-2D3D");
            VisualWave2ParityAssertions.AssertLowDark(previewBmp, "PB01-PREVIEW-2D3D", 110, 40, 1240, 105);
        }
        finally { window.Close(); Dispatcher.UIThread.RunJobs(); }

        Assert.Equal(56, entries.Count);
        Assert.All(entries, e => Assert.Equal("MIGRATED_PARITY_VERIFIED", e.MigrationTier));
        foreach (string id in BaselineIds) Assert.NotEqual(shaByKey[$"{id}_VI"], shaByKey[$"{id}_EN"]);

        string manifestPath = Path.Combine(outDir, "visual-audit-manifest.json");
        var jsonOpts = new JsonSerializerOptions(ContractJson.DefaultOptions) { WriteIndented = true };
        await File.WriteAllBytesAsync(manifestPath, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entries, jsonOpts)));
        Assert.True(File.Exists(manifestPath));
    }

    [AvaloniaFact]
    public async Task GoldenScreenAndNavMenu_InteractiveStates_RenderVerifiedVisualTransitions()
    {
        await AssertSingleYProfileHidesY2Async();

        long nowMs = 20_000;
        string pipe = $"pb-vis-int-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-VIS-INT", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-vis-int", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        await SendCommittedAsync(client, "SavePart", MakeAuditPart());

        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts[0]), "B-1");
        Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
        var pb01 = Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel);

        var window = new KioskShellWindow(shell);
        try
        {
            window.Show();
            using (var bmpDual = Vp.CaptureBitmap(window))
            {
                Assert.True(Vp.CountMatchingInRect(bmpDual, 636, 232, 846, 262, px => Vp.ColorMatches(px, Vp.YReadInk, 35)) >= 25);
                Assert.True(Vp.RatioMatchingInRect(bmpDual, 24, 260, 76, 320, px => Vp.ColorMatches(px, Vp.TealChrome, 8)) >= 0.98);
            }

            Assert.True(pb01.NextOrAddBend());
            using (var bmpStep2 = Vp.CaptureBitmap(window))
                Assert.True(Vp.CountMatchingInRect(bmpStep2, 24, 260, 76, 320, px => Vp.ColorMatches(px, Vp.RailIconInk, 30)) >= 40);
            Assert.True(pb01.PreviousBend());

            Assert.True(pb01.EditBendField(KeypadFieldSpecs.X));
            using (var bmpKp = Vp.CaptureBitmap(window))
            {
                var overlay = window.FindControl<TouchKeypadOverlayView>("TouchKeypadOverlay")!;
                Vp.AssertKeypadEntryParity(bmpKp, overlay.FindControl<Button>("KeypadConfirmButton")!, window);
            }

            Assert.True(shell.Keypad.OpenCopyPreview());
            using (var bmpCopy = Vp.CaptureBitmap(window))
                Assert.True(Vp.RatioMatchingInRect(bmpCopy, 225, 250, 295, 500, px => Vp.ColorMatches(px, Vp.DialogBg, 10)) >= 0.65);
            shell.Keypad.Cancel();

            var pb01View = Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            pb01View.FindControl<Button>("ModeLoopButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            using (var bmpSemi = Vp.CaptureBitmap(window)) Vp.AssertCycleModeDialogParity(bmpSemi);
            var semiBtn = pb01View.GetVisualDescendants().OfType<Button>()
                .First(b => b.IsEffectivelyVisible && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "SEMI"));
            semiBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("SEMI", shell.OperatingMode);
            Assert.Contains(pb01View.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Y1–Y2 · SEMI");

            Assert.True(shell.NavigateTo("NAV-MENU"));
            var navVm = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            using (var bmpRoot = Vp.CaptureBitmap(window))
                Assert.True(Vp.RatioMatchingInRect(bmpRoot, 120, 512, 520, 562, px => Vp.ColorMatches(px, Vp.MenuTeal, 10)) < 0.05);
            Assert.True(navVm.SelectItem("NM02"));
            using (var bmpMore = Vp.CaptureBitmap(window))
                Assert.True(Vp.RatioMatchingInRect(bmpMore, 120, 512, 520, 562, px => Vp.ColorMatches(px, Vp.MenuTeal, 8)) >= 0.70);
            Assert.True(navVm.SelectItem("NM05"));
            using (var bmpSvc = Vp.CaptureBitmap(window))
                Assert.True(Vp.RatioMatchingInRect(bmpSvc, 120, 386, 520, 490, px => Vp.ColorMatches(px, Vp.MenuTeal, 8)) >= 0.70);

            Assert.True(shell.ScreenCleaning.TryStart());
            using var bmpClean = Vp.CaptureBitmap(window);
            Vp.AssertCleaningOverlayParity(bmpClean);
        }
        finally { window.Close(); Dispatcher.UIThread.RunJobs(); }
    }

    private static async Task AssertSingleYProfileHidesY2Async()
    {
        long nowMs = 15_000;
        string pipe = $"pb-vis-sy-{Guid.NewGuid():N}";
        await using var srv = new MockIpcServer("PB-VIS-SY", MachineProfileKind.SingleY, pipeName: pipe, monoClockMs: () => nowMs);
        srv.Start();
        await using var cli = new LocalIpcClient("hmi-vis-sy", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await cli.ConnectAndHandshakeAsync()).Accepted);
        await SendCommittedAsync(cli, "SavePart", MakeAuditPart("PART-SY"));
        using var sh = new KioskShellViewModel(cli, new HmiLocalizer(), () => nowMs);
        sh.LoadWorkingPart(WorkingPartState.FromDto(sh.LatestSnapshot!.Parts[0]), "B-1");
        Assert.True(sh.NavigateTo("PB01", pushReturnTicket: false));
        var win = new KioskShellWindow(sh);
        try
        {
            win.Show();
            using var bmp = Vp.CaptureBitmap(win);
            Assert.True(Vp.RatioMatchingInRect(bmp, 636, 232, 846, 262, px => Vp.ColorMatches(px, Vp.CanvasLight, 4)) >= 0.98);
        }
        finally { win.Close(); Dispatcher.UIThread.RunJobs(); }
    }

    private static async Task SendCommittedAsync(LocalIpcClient client, string action, object payload)
    {
        string json = payload is string s ? s : JsonSerializer.Serialize(payload, ContractJson.DefaultOptions);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync(action, json)).Receipt.Outcome);
    }

    private static void NavigateBaseline(KioskShellViewModel shell, string id)
    {
        if (id == "PB02-PART-MENU") { Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false)); Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenPartMenu(); }
        else if (id == "PARAMETERS-QUIT") Assert.True(shell.NavigateTo("PARAMETERS-QUIT", new ParametersQuitViewModel(shell, "PARAMETERS"), pushReturnTicket: false));
        else Assert.True(shell.NavigateTo(id, pushReturnTicket: false));
    }

    private static async Task RefreshAsyncScreenIfNeeded(KioskShellViewModel shell, string id)
    {
        switch (id)
        {
            case "TRANSFER": var tr = Assert.IsType<TransferViewModel>(shell.CurrentPageViewModel); Assert.True(tr.SetDirection("IMPORT")); Assert.True(await tr.RefreshZoneAsync()); break;
            case "BACKUP-RESTORE": Assert.True(await Assert.IsType<BackupRestoreViewModel>(shell.CurrentPageViewModel).RefreshAsync()); break;
            case "INFORMATION": Assert.True(await Assert.IsType<InformationViewModel>(shell.CurrentPageViewModel).RefreshAsync()); break;
            case "SERVICE-LOGS": Assert.True(await Assert.IsType<ServiceLogsViewModel>(shell.CurrentPageViewModel).RefreshAsync()); break;
        }
    }
}
