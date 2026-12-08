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
/// Round-2 regression tests for <c>TOOLING-U7</c> HMI fixes:
/// (2) DM03 default <c>ActiveSetupFilter = 1</c> on Multi-Setup + non-overlapping stacked setup lanes when <c>All</c> is selected;
/// (3) real <c>DieOpeningVMm</c> propagation (<c>V32</c>/<c>V8</c>/fallback <c>16.0</c>) in <see cref="DelemFoilSimulationController"/>;
/// (4) widened <c>Tool ID</c>/<c>Shape</c> columns and non-overlay scrollbar gutter on <c>DmToolPickerModalView</c>.
/// </summary>
[Collection("UiV2HeavyHeadless")]
public sealed class ToolingU7Round2RegressionTests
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
    public async Task Dm03_MultiSetup_AutoSelectsSetup1_AndAllFilterRendersSeparateNonOverlappingSetupLanes()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        var acute = vm.FindCatalogTool("AMADA-AFH-ACUTE30-H120")!;
        var die16 = vm.FindCatalogTool("AMADA-DIE-V16-85-H60")!;
        PlannedStationDto[] stations =
        [
            new("ST-1", 1, acute.ToolId, die16.ToolId, acute.Name, die16.Name, acute.Shape, 90, 215, 250, 20, 20, false, 25, 120, 60, 180, 133, 480, true, true, acute.CFeatures, [new("STD", 250, 90, false)], "HOLDER-PROMECAM-H100", null, 0, 1),
            new("ST-2", 2, acute.ToolId, die16.ToolId, acute.Name, die16.Name, acute.Shape, 400, 575, 350, 20, 20, false, 25, 120, 60, 180, 133, 480, true, true, acute.CFeatures, [new("STD", 350, 400, false)], "HOLDER-PROMECAM-H100", null, 0, 1),
            new("ST-3", 3, acute.ToolId, die16.ToolId, acute.Name, die16.Name, acute.Shape, 810, 985, 350, 20, 20, false, 25, 120, 60, 180, 133, 480, true, true, acute.CFeatures, [new("STD", 350, 810, false)], "HOLDER-PROMECAM-H100", null, 0, 1),
            new("ST-4", 4, acute.ToolId, die16.ToolId, acute.Name, die16.Name, acute.Shape, 450, 625, 350, 20, 20, false, 25, 120, 60, 180, 133, 480, true, true, acute.CFeatures, [new("STD", 350, 450, false)], "HOLDER-PROMECAM-H100", null, 0, 2),
        ];
        var multiPlan = new MultiSetupPlanDto(1250.0, 60.0, true, 2,
            [new(1, 1070.0, 180.0, true, [1, 2, 3], [1, 2]), new(2, 350.0, 180.0, true, [4], [])],
            "Split 4 stations into 2 setups");
        var eval = new BendSequenceEvaluationDto("P1", true, true, 0,
            stations.Select(s => s.ToLegacySegmentDto()).ToArray(), []);
        var upd = new StationToolingUpdateResultDto(true, "P1", stations, multiPlan, eval, null);

        // When Multi-Setup activates from single setup -> ActiveSetupFilter MUST auto-switch to 1!
        vm.ActiveSetupFilter = 0;
        vm.ApplyStationToolingUpdate(upd, "✓ 4 stations · 2 Setups");
        vm.RequestNavigateMode("DM03-TOOL-SETUP");
        await YieldUiAsync();

        Assert.Equal(1, vm.ActiveSetupFilter);
        Assert.NotNull(FindControl<TextBlock>(win, "DelemV2_ToolStationLbl_1"));
        Assert.NotNull(FindControl<TextBlock>(win, "DelemV2_ToolStationLbl_2"));
        Assert.Null(FindControl<TextBlock>(win, "DelemV2_ToolStationLbl_4")); // Setup 2 hidden under default Setup 1 filter

        // When user explicitly selects "All" (ActiveSetupFilter = 0) -> Setup 1 & Setup 2 render in separate non-overlapping lanes!
        vm.ActiveSetupFilter = 0;
        vm.RaiseChanged();
        await YieldUiAsync();

        var lane1 = FindControl<Border>(win, "DelemV2_ToolSetupLane_1");
        var lane2 = FindControl<Border>(win, "DelemV2_ToolSetupLane_2");
        Assert.NotNull(lane1);
        Assert.NotNull(lane2);
        var p1 = lane1!.TranslatePoint(new Point(0, 0), win)!.Value;
        var p2 = lane2!.TranslatePoint(new Point(0, 0), win)!.Value;
        Assert.True(p2.Y >= p1.Y + lane1.Bounds.Height - 1.0,
            $"Setup 2 lane (Y={p2.Y:F1}) must sit cleanly below Setup 1 lane (bottom={p1.Y + lane1.Bounds.Height:F1}) without overlap");
        win.Close();
    }

    [AvaloniaFact]
    public async Task FoilSimulationController_PropagatesRealDieOpeningVMm_ForV32_V8_AndFallback16()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        var goose = vm.FindCatalogTool("AMADA-AFH-GOOSE86-H120")!;
        var dieV32 = vm.FindCatalogTool("AMADA-DIE-V32-85-H60")!;
        var dieV8 = vm.FindCatalogTool("AMADA-DIE-V8-85-H60")!;
        var dieHem = vm.FindCatalogTool("AMADA-SPRING-HEM-H60")!;

        // 1) Station with V32 die -> LatestFrame.DieOpeningVMm == 32.0
        vm.PlannedStations.Clear();
        vm.PlannedStations.Add(new("ST-1", 1, goose.ToolId, dieV32.ToolId, goose.Name, dieV32.Name, goose.Shape,
            400, 650, 500, 20, 20, false, 25, 120, 60, 180, 100, 480, true, true, goose.CFeatures, [new("STD", 500, 400, false)]));
        vm.FoilSim.SetPlannedStations(vm.PlannedStations);
        vm.Bends[0].Station = 1;
        vm.SyncFoilFrameToCurrentBend();
        Assert.Equal(32.0, vm.FoilSim.LatestFrame!.DieOpeningVMm, 2);

        // 2) Station with V8 narrow die -> LatestFrame.DieOpeningVMm == 8.0
        vm.PlannedStations[0] = vm.PlannedStations[0] with { DieId = dieV8.ToolId, DieName = dieV8.Name };
        vm.FoilSim.SetPlannedStations(vm.PlannedStations);
        vm.SyncFoilFrameToCurrentBend();
        Assert.Equal(8.0, vm.FoilSim.LatestFrame!.DieOpeningVMm, 2);

        // 3) Station with Spring Hemming die (Stage-1 pre-bend V12) -> LatestFrame.DieOpeningVMm == 12.0
        vm.PlannedStations[0] = vm.PlannedStations[0] with { DieId = dieHem.ToolId, DieName = dieHem.Name };
        vm.FoilSim.SetPlannedStations(vm.PlannedStations);
        vm.SyncFoilFrameToCurrentBend();
        Assert.Equal(12.0, vm.FoilSim.LatestFrame!.DieOpeningVMm, 2);

        // 4) Station with unknown/unmapped die -> falls back cleanly to 16.0
        vm.PlannedStations[0] = vm.PlannedStations[0] with { DieId = "UNKNOWN-DIE-NONE", DieName = "Unknown Die" };
        vm.Bends[0].DieLabel = "Unknown Die";
        vm.FoilSim.SetPlannedStations(vm.PlannedStations);
        vm.SyncFoilFrameToCurrentBend();
        Assert.Equal(16.0, vm.FoilSim.LatestFrame!.DieOpeningVMm, 2);
        win.Close();
    }

    [AvaloniaFact]
    public async Task DmToolPickerModal_AllocatesWideToolIdAndShapeColumns_AndNonOverlayScrollbarGutter()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        vm.RequestNavigateMode("DM04-BEND-SEQ");
        await vm.OpenToolPickerAsync("PUNCH");
        await YieldUiAsync();

        var scroll = FindControl<ScrollViewer>(win, "DelemV2_ToolPickScroll");
        Assert.NotNull(scroll);
        Assert.False(scroll!.AllowAutoHide);

        var omegaText = win.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(t => t.Text == "AMADA-AFH-SASH-OMEGA-H120");
        Assert.NotNull(omegaText);
        Assert.True(omegaText!.Bounds.Width >= 195.0,
            $"Tool ID column must be wide enough for AMADA-AFH-SASH-OMEGA-H120 without clipping (actual={omegaText.Bounds.Width:F1}px)");

        // Switch to Dies tab and verify HEMMING_DIE has plenty of Shape column width
        await vm.OpenToolPickerAsync("DIE");
        await YieldUiAsync();
        var hemShape = win.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(t => t.Text == "HEMMING_DIE");
        Assert.NotNull(hemShape);
        Assert.True(hemShape!.Bounds.Width >= 85.0,
            $"Shape column must fit HEMMING_DIE without clipping (actual={hemShape.Bounds.Width:F1}px)");

        var diagHdr = win.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(t => t.Text == "Diagnosis / Riser");
        Assert.NotNull(diagHdr);
        Assert.True(diagHdr!.Bounds.Width >= 320.0,
            $"Diagnosis / Riser column must fit full kN/m text without scrollbar clipping (actual={diagHdr.Bounds.Width:F1}px)");
        win.Close();
    }
}
