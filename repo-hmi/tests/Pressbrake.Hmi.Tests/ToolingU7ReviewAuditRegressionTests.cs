using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

/// <summary>
/// Independent adversarial review regression tests for Chặng D (<c>TOOLING-U7</c>):
/// (1) Dense multi-setup "All" bed lanes never crash <c>Math.Clamp</c> &amp; support 3 setups at 1366×768;
/// (2) Active-setup sync across <c>DM03 → DM04/DM05</c>, <c>CycleStepStation</c> to Setup 2, and DM05 2D dock;
/// (3) Legacy tool ID alias lookup (<c>DIE-V24-88</c>, <c>PUNCH-STD-86</c>) for real <c>DieOpeningVMm</c> &amp; 3D contours;
/// (4) Single-line <c>Load kN/m</c> header, localized EN/VI badges, and narrow <c>1280×800</c> layout on <c>DmToolPickerModalView</c>;
/// (5) Offline multi-setup greedy partitioning without bed overflow.
/// </summary>
[Collection("UiV2HeavyHeadless")]
public sealed class ToolingU7ReviewAuditRegressionTests
{
    private static async Task YieldUiAsync()
    {
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
    }

    private static T? FindControl<T>(Visual root, string name) where T : Control
        => root.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name);

    [AvaloniaFact]
    public async Task Dm03_AllView_WithNineDenseStationsInSetup1_AndThreeSetupsAt1366x768_NeverThrowsClampCrash()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1366, initialHeight: 768);
        win.Show();
        await YieldUiAsync();

        var goose = vm.FindCatalogTool("AMADA-AFH-GOOSE86-H120")!;
        var die16 = vm.FindCatalogTool("AMADA-DIE-V16-85-H60")!;
        var stations = new List<PlannedStationDto>();
        // 9 narrow stations packed into Setup 1 on a 2500mm bed + Setup 2 + Setup 3
        for (int i = 0; i < 9; i++)
        {
            double zs = 40.0 + i * 260.0;
            stations.Add(new($"ST-{i + 1}", i + 1, goose.ToolId, die16.ToolId, goose.Name, die16.Name, goose.Shape,
                zs, zs + 100.0, 200.0, 20, 20, false, 25, 120, 60, 180, 133, 450, true, true, goose.CFeatures, [new("STD", 200, zs, false)], null, null, 0, 1));
        }
        stations.Add(new("ST-10", 10, goose.ToolId, die16.ToolId, goose.Name, die16.Name, goose.Shape,
            800, 1250, 900, 20, 20, false, 25, 120, 60, 180, 133, 450, true, true, goose.CFeatures, [new("STD", 900, 800, false)], null, null, 0, 2));
        stations.Add(new("ST-11", 11, goose.ToolId, die16.ToolId, goose.Name, die16.Name, goose.Shape,
            800, 1250, 900, 20, 20, false, 25, 120, 60, 180, 133, 450, true, true, goose.CFeatures, [new("STD", 900, 800, false)], null, null, 0, 3));

        var multiPlan = new MultiSetupPlanDto(2500.0, 60.0, true, 3,
            [new(1, 2280.0, 180.0, true, [1, 2, 3, 4, 5, 6, 7, 8, 9], [1]), new(2, 900.0, 180.0, true, [10], []), new(3, 900.0, 180.0, true, [11], [])],
            "3 setups");
        var eval = new BendSequenceEvaluationDto("P-DENSE", true, true, 0, stations.Select(s => s.ToLegacySegmentDto()).ToArray(), []);
        vm.ApplyStationToolingUpdate(new StationToolingUpdateResultDto(true, "P-DENSE", stations, multiPlan, eval, null), "3 Setups");
        vm.ActiveSetupFilter = 0; // Explicitly select "All" -> previously crashed Math.Clamp!
        vm.RequestNavigateMode("DM03-TOOL-SETUP");
        await YieldUiAsync();

        Assert.NotNull(FindControl<ScrollViewer>(win, "DelemV2_ToolMultiSetupLanesScroll"));
        Assert.NotNull(FindControl<Border>(win, "DelemV2_ToolSetupLane_1"));
        Assert.NotNull(FindControl<Border>(win, "DelemV2_ToolSetupLane_2"));
        Assert.NotNull(FindControl<Border>(win, "DelemV2_ToolSetupLane_3"));
        win.Close();
    }

    [AvaloniaFact]
    public async Task MultiSetup_Dm03ToDm04Dm05Navigation_AndCycleStepToSetup2_Keeps3DAndDockSyncedToActiveBend()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        var goose = vm.FindCatalogTool("AMADA-AFH-GOOSE86-H120")!;
        var dieV16 = vm.FindCatalogTool("AMADA-DIE-V16-85-H60")!;
        var dieV32 = vm.FindCatalogTool("AMADA-DIE-V32-85-H60")!;
        PlannedStationDto[] stations =
        [
            new("ST-1", 1, goose.ToolId, dieV16.ToolId, goose.Name, dieV16.Name, goose.Shape, 90, 215, 250, 20, 20, false, 25, 120, 60, 180, 133, 450, true, true, goose.CFeatures, [new("STD", 250, 90, false)], null, null, 0, 1),
            new("ST-2", 2, goose.ToolId, dieV32.ToolId, goose.Name, dieV32.Name, goose.Shape, 450, 625, 350, 20, 20, false, 25, 120, 60, 230, 70, 450, true, true, goose.CFeatures, [new("STD", 350, 450, false)], null, "RISER-H50", 50, 2),
        ];
        var multiPlan = new MultiSetupPlanDto(1250.0, 60.0, true, 2,
            [new(1, 250.0, 180.0, true, [1], [1]), new(2, 350.0, 230.0, true, [2], [])], "2 setups");
        vm.ApplyStationToolingUpdate(new StationToolingUpdateResultDto(true, "P-SYNC", stations, multiPlan,
            new BendSequenceEvaluationDto("P-SYNC", true, true, 0, stations.Select(s => s.ToLegacySegmentDto()).ToArray(), []), null), "2 Setups");

        // User inspects Setup 2 on DM03, then navigates to DM04 where active bend is on S1 (Setup 1)
        vm.RequestNavigateMode("DM03-TOOL-SETUP");
        vm.ActiveSetupFilter = 2;
        vm.SyncFoilFrameToCurrentBend();
        vm.RequestNavigateMode("DM04-BEND-SEQ");
        await YieldUiAsync();

        var visOnS1 = vm.FoilSim.LatestFrame!.ToolingVisuals!.Stations;
        Assert.Contains(visOnS1, s => s.StationNumber == 1 && s.IsActiveStation);
        Assert.DoesNotContain(visOnS1, s => s.StationNumber == 2);
        Assert.Equal(16.0, vm.FoilSim.LatestFrame!.DieOpeningVMm, 2);

        // Assign active bend to Station 2 (Setup 2, V32 + RISER-H50) via CycleStepStation -> 3D + DieOpeningVMm MUST switch to Setup 2!
        vm.CycleStepStation(vm.SelectedBendIndex);
        await YieldUiAsync();
        Assert.Equal(2, vm.CurrentBend.Station);
        var visOnS2 = vm.FoilSim.LatestFrame!.ToolingVisuals!.Stations;
        Assert.Single(visOnS2);
        Assert.Equal(2, visOnS2[0].StationNumber);
        Assert.Equal(50.0, visOnS2[0].RiserHeightMm, 2);
        Assert.Equal(32.0, vm.FoilSim.LatestFrame!.DieOpeningVMm, 2);

        // Navigate to DM05 while ActiveSetupFilter = 0 -> right dock MUST still show only active Setup (not mix Setup 1 + Setup 2)
        vm.ActiveSetupFilter = 0;
        vm.RequestNavigateMode("DM05-PROGRAM");
        await YieldUiAsync();
        var dockTxts = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
        Assert.Contains(dockTxts, t => t.Contains("Setup 2", StringComparison.Ordinal) && t.Contains("Active: S2", StringComparison.Ordinal));
        win.Close();
    }

    [AvaloniaFact]
    public async Task LegacyToolAliases_ResolveRealContoursAndDieVOpening_AndOfflineAddPartitionsStrictlyWithinBed()
    {
        using var vm = new DelemShellViewModel();
        Assert.Equal("AMADA-AFH-STR86-H120", vm.FindCatalogTool("PUNCH-STD-86")?.ToolId);
        Assert.Equal("AMADA-DIE-V24-85-H60", vm.FindCatalogTool("DIE-V24-88")?.ToolId);
        Assert.Equal("AMADA-DIE-V32-85-H60", vm.FindCatalogTool("DIE-V32-86")?.ToolId);
        Assert.Equal("AMADA-DIE-V16-85-H60", vm.FindCatalogTool("WILA-OZU013")?.ToolId);

        // Legacy station PUNCH-STD-86 / DIE-V24-88 MUST produce real extruded contours & DieOpeningVMm = 24.0 (not fallback 16.0 / blunt box!)
        vm.PlannedStations.Clear();
        vm.PlannedStations.Add(new("ST-1", 1, "PUNCH-STD-86", "DIE-V24-88", "Wila BIU-011", "Wila V24", "STRAIGHT",
            400, 600, 400, 20, 20, false, 0, 120, 60, 180, 93, 1000, false, false, [], [new("STD", 400, 400, false)]));
        vm.FoilSim.SetPlannedStations(vm.PlannedStations);
        vm.Bends[0].Station = 1;
        vm.SyncFoilFrameToCurrentBend();
        Assert.Equal(24.0, vm.FoilSim.LatestFrame!.DieOpeningVMm, 2);
        Assert.True(vm.FoilSim.LatestFrame!.ToolingVisuals!.Stations[0].PunchContour2D.Count >= 5);
        Assert.True(vm.FoilSim.LatestFrame!.ToolingVisuals!.Stations[0].DieContour2D.Count >= 5);

        // Offline ADD of 8 stations (350mm each) on 2500mm bed MUST partition cleanly with EVERY setup <= 2500mm
        for (int i = 0; i < 7; i++) await vm.AddToolStationViaCoreAsync();
        Assert.NotNull(vm.ActiveMultiSetupPlan);
        Assert.True(vm.ActiveMultiSetupPlan!.RequiresMultiSetup);
        Assert.All(vm.ActiveMultiSetupPlan.Setups, g => Assert.True(g.SpanMm <= vm.ActiveMultiSetupPlan.BedLengthMm + 1e-6,
            $"Setup {g.SetupNumber} overflowed bed: {g.SpanMm} > {vm.ActiveMultiSetupPlan.BedLengthMm}"));
    }

    [AvaloniaFact]
    public async Task DmToolPickerModal_SingleLineLoadHeader_EnLocalization_AndNarrow1280x800Fit()
    {
        using var vm = new DelemShellViewModel();
        vm.SetLanguage("EN");
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1280, initialHeight: 800);
        win.Show();
        await YieldUiAsync();

        vm.RequestNavigateMode("DM04-BEND-SEQ");
        await vm.OpenToolPickerAsync("PUNCH");
        await YieldUiAsync();

        var loadHdr = win.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Text == "Load kN/m");
        Assert.NotNull(loadHdr);
        Assert.True(loadHdr!.Bounds.Height <= 22.0, $"Header 'Load kN/m' wrapped onto 2 lines (height={loadHdr.Bounds.Height:F1}px)");

        // EN badges MUST be localized (not hardcoded Vietnamese "XANH ✓" / "VÀNG ⚠" / "ĐỎ ✕")
        var texts = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
        Assert.DoesNotContain(texts, t => t.Contains("XANH ✓") || t.Contains("VÀNG ⚠") || t.Contains("ĐỎ ✕"));
        Assert.Contains(texts, t => t.Contains("GREEN ✓") || t.Contains("WARN ⚠") || t.Contains("RED ✕"));

        var omega = win.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Text == "AMADA-AFH-SASH-OMEGA-H120");
        Assert.NotNull(omega);
        Assert.True(omega!.Bounds.Width >= 180.0, $"Narrow 1280x800 Tool ID column width too small ({omega.Bounds.Width:F1}px)");
        win.Close();

        // Also assert single-line 'Load kN/m' header at 1600x900 (VI)
        using var vm1600 = new DelemShellViewModel();
        var win1600 = new DelemShellWindow(vm1600, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win1600.Show();
        await YieldUiAsync();
        vm1600.RequestNavigateMode("DM04-BEND-SEQ");
        await vm1600.OpenToolPickerAsync("PUNCH");
        await YieldUiAsync();
        var loadHdr1600 = win1600.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Text == "Load kN/m");
        Assert.NotNull(loadHdr1600);
        Assert.True(loadHdr1600!.Bounds.Height <= 22.0, $"1600x900 'Load kN/m' header wrapped (height={loadHdr1600.Bounds.Height:F1}px)");
        Assert.True(loadHdr1600.Bounds.Width >= 75.0, $"1600x900 'Load kN/m' header width too narrow ({loadHdr1600.Bounds.Width:F1}px)");
        win1600.Close();
    }
}
