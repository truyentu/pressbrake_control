using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

[Collection("UiV2HeavyHeadless")]
public sealed class ToolingU7HmiTests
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
    public async Task Dm09_Loads28RealTools_Holders_Risers_DrawsReal2DContours_AndWiresCrudWearStl()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        Assert.Equal(28, vm.ToolCatalog.Count);
        Assert.Equal(15, vm.CatalogPunches.Count);
        Assert.Equal(13, vm.CatalogDies.Count);
        Assert.Equal(3, vm.ToolHolders.Count);
        Assert.Equal(4, vm.DieRisers.Count);

        // Navigate to DM09 -> Punches tab
        vm.RequestNavigateMode("DM09-MACHINE");
        vm.SetSubTab("punches");
        await YieldUiAsync();

        Assert.NotNull(FindControl<Button>(win, "DelemV2_PunchRow_0"));
        Assert.NotNull(FindControl<Button>(win, "DelemV2_PunchRow_14"));
        Assert.NotNull(FindControl<Button>(win, "DelemV2_HolderRow_HOLDER-PROMECAM-H100"));
        var polys = win.GetVisualDescendants().OfType<Polygon>().ToArray();
        Assert.True(polys.Length >= 1 && polys.Any(p => p.Points.Count >= 5), "DM09 must render true ProfileContour2D polygon");

        // Create new punch, update wear regrind height, export STL, then safe 2-step delete
        int beforeCount = vm.ToolCatalog.Count;
        await vm.CreateNewToolViaCoreAsync("PUNCH");
        await YieldUiAsync();
        Assert.Equal(beforeCount + 1, vm.ToolCatalog.Count);
        string createdId = vm.CatalogPunches[^1].ToolId;

        await vm.UpdateToolMeasuredHeightViaCoreAsync(createdId, 119.55);
        await YieldUiAsync();
        Assert.Equal(119.55, vm.FindCatalogTool(createdId)!.Extended!.MeasuredHeightMm, 3);

        var stlRes = await vm.ExportToolStlViaCoreAsync(createdId, 100.0, "LEFT");
        Assert.NotNull(stlRes);
        Assert.True(stlRes!.Ok && stlRes.IsManifoldWatertight);

        vm.RequestDeleteTool(createdId);
        await YieldUiAsync();
        Assert.NotNull(FindControl<Border>(win, "DelemV2_ToolDeleteConfirmBar"));
        await vm.ConfirmDeleteToolViaCoreAsync();
        await YieldUiAsync();
        Assert.Null(vm.FindCatalogTool(createdId));
        Assert.Equal(beforeCount, vm.ToolCatalog.Count);

        // Switch to Dies tab -> verify 13 real dies + 4 Die Risers rendered
        vm.SetSubTab("dies");
        await YieldUiAsync();
        Assert.NotNull(FindControl<Grid>(win, "DelemV2_MacDiesPanel"));
        Assert.NotNull(FindControl<Button>(win, "DelemV2_DieRow_0"));
        Assert.NotNull(FindControl<Button>(win, "DelemV2_DieRow_12"));
        Assert.NotNull(FindControl<Button>(win, "DelemV2_RiserRow_RISER-H50"));
        win.Close();
    }

    [AvaloniaFact]
    public async Task Dm04_Dm05_Dm03_ToolPicker_GreenYellowRed_AndLiveSwap_And3DExtrudedToolingFrame()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        // 1. DM05-PROGRAM: click DelemV2_ProgTilePunch -> opens DmToolPickerModalView with Top-3 + Green/Yellow/Red
        vm.RequestNavigateMode("DM05-PROGRAM");
        await YieldUiAsync();
        var punchTile = FindControl<Button>(win, "DelemV2_ProgTilePunch");
        Assert.NotNull(punchTile);
        punchTile!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await YieldUiAsync();

        Assert.Equal("tool_picker", vm.ActiveModal);
        Assert.NotNull(FindControl<Border>(win, "DelemV2_ToolPickerModal"));
        Assert.NotNull(FindControl<Button>(win, "DelemV2_ToolPickTop_0"));
        Assert.NotNull(vm.ActiveToolCandidates);
        Assert.Equal(15, vm.ActiveToolCandidates!.AllCandidates.Count);
        Assert.Contains(vm.ActiveToolCandidates.AllCandidates, c => c.Status == ToolCandidateScoreDto.StatusSafeSameSetup);
        Assert.Contains(vm.ActiveToolCandidates.AllCandidates, c => c.Status == ToolCandidateScoreDto.StatusNeedsRiserOrNewSetup);

        // Switch to Die tab inside picker
        var dieTab = FindControl<Button>(win, "DelemV2_ToolPickDieTab");
        Assert.NotNull(dieTab);
        dieTab!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await YieldUiAsync();
        Assert.Equal("DIE", vm.ToolPickerKind);
        Assert.Equal(13, vm.ActiveToolCandidates!.AllCandidates.Count);

        // Apply Top-1 die candidate -> closes modal and updates active bend die label
        var chosenDie = vm.ActiveToolCandidates.TopSuggestions[0];
        await vm.ApplyToolPickerCandidateAsync(chosenDie);
        await YieldUiAsync();
        Assert.Null(vm.ActiveModal);
        Assert.Equal(chosenDie.ToolName, vm.CurrentBend.DieLabel);

        // 2. DM04-BEND-SEQ: open Tool Picker via DelemV2_SeqPickToolBtn & verify 3D FoilRenderFrame has extruded contours
        vm.RequestNavigateMode("DM04-BEND-SEQ");
        await YieldUiAsync();
        var seqPickBtn = FindControl<Button>(win, "DelemV2_SeqPickToolBtn");
        Assert.NotNull(seqPickBtn);
        seqPickBtn!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await YieldUiAsync();
        Assert.NotNull(FindControl<Border>(win, "DelemV2_ToolPickerModal"));
        vm.OpenModal(null);
        await YieldUiAsync();

        var frame = vm.FoilSim.LatestFrame;
        Assert.NotNull(frame);
        Assert.NotNull(frame!.ToolingVisuals);
        Assert.NotEmpty(frame.ToolingVisuals!.Stations);
        Assert.True(frame.ToolingVisuals.Stations[0].PunchContour2D.Count >= 5);
        Assert.True(frame.ToolingVisuals.Stations[0].DieContour2D.Count >= 5);
        Assert.Equal(100.0, frame.ToolingVisuals.Stations[0].HolderHeightMm, 1);

        // 3. DM03-TOOL-SETUP: add station, cycle holder & riser, open STL import modal
        vm.RequestNavigateMode("DM03-TOOL-SETUP");
        await YieldUiAsync();
        Assert.NotNull(FindControl<Button>(win, "DelemV2_ToolHolderBtn"));
        Assert.NotNull(FindControl<Button>(win, "DelemV2_ToolRiserBtn"));
        Assert.NotNull(FindControl<Button>(win, "DelemV2_ToolPickBtn"));

        await vm.AddToolStationViaCoreAsync();
        await vm.CycleSelectedStationHolderAsync();
        await vm.CycleSelectedStationRiserAsync();
        await YieldUiAsync();
        Assert.NotEmpty(vm.PlannedStations);
        Assert.NotNull(vm.SelectedRiserId);

        vm.OpenModal("tool_import");
        await YieldUiAsync();
        Assert.NotNull(FindControl<Button>(win, "DelemV2_ToolImpSampleStlBtn"));
        win.Close();
    }

    [AvaloniaFact]
    public async Task HornClip_StepStation1Sync_MultiSetup3DFilter_AndDm03RealAnglesAndDieProfile()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        // 1) Sutherland-Hodgman Horn ear clip produces valid CCW non-self-intersecting polygon for ALL 15 seed punches
        foreach (var p in vm.CatalogPunches)
        {
            double cut = Math.Max(22.0, p.Extended?.HornEarHeightMm ?? 34.0);
            var clipped = FoilOpenGlRenderer.ClipContourBelowY(p.ProfileContour2D, cut);
            Assert.True(clipped.Count >= 3, $"{p.ToolId} clip failed");
            Assert.True(clipped.Max(pt => pt.YMm) <= cut + 1e-3, $"{p.ToolId} exceeds yCut");
            double area2 = 0.0;
            for (int i = 0; i < clipped.Count; i++)
            { var a = clipped[i]; var b = clipped[(i + 1) % clipped.Count]; area2 += a.XMm * b.YMm - b.XMm * a.YMm; }
            Assert.True(area2 > 50.0, $"{p.ToolId} area2={area2}");
            Assert.False(HasSelfIntersection(clipped), $"{p.ToolId} horn ear polygon self-intersects!");
        }

        // 2) Multi-Setup 3D filter renders ONLY active setup (0 overlap) & never leaks SelectedRiserId onto null-riser station
        var acute30 = vm.FindCatalogTool("AMADA-AFH-ACUTE30-H120")!;
        var die16 = vm.FindCatalogTool("AMADA-DIE-V16-85-H60")!;
        vm.SelectedRiserId = "RISER-H50";
        vm.PlannedStations.Clear();
        vm.PlannedStations.Add(new("ST-1", 1, acute30.ToolId, die16.ToolId, acute30.Name, die16.Name, acute30.Shape,
            100, 350, 500, 20, 20, false, 25, 120, 60, 180, 120, 500, true, true, acute30.CFeatures, [new("STD", 500, 100, false)],
            "HOLDER-PROMECAM-H100", null, 0.0, 1));
        vm.PlannedStations.Add(new("ST-2", 2, acute30.ToolId, die16.ToolId, acute30.Name, die16.Name, acute30.Shape,
            100, 350, 500, 20, 20, false, 25, 120, 60, 230, 120, 500, true, true, acute30.CFeatures, [new("STD", 500, 100, false)],
            null, "RISER-H50", 50.0, 2));
        vm.FoilSim.SetPlannedStations(vm.PlannedStations);
        vm.Bends[0].Station = 1;
        vm.ActiveSetupFilter = 0;
        vm.SyncFoilFrameToCurrentBend();
        await YieldUiAsync();

        var vis1 = vm.FoilSim.LatestFrame!.ToolingVisuals!.Stations;
        Assert.Single(vis1);
        Assert.Equal(1, vis1[0].StationNumber);
        Assert.Equal(0.0, vis1[0].RiserHeightMm, 2); // No leak from vm.SelectedRiserId!
        Assert.Equal(100.0, vis1[0].HolderHeightMm, 2);

        vm.ActiveSetupFilter = 2;
        vm.SyncFoilFrameToCurrentBend();
        var vis2 = vm.FoilSim.LatestFrame!.ToolingVisuals!.Stations;
        Assert.Single(vis2);
        Assert.Equal(2, vis2[0].StationNumber);
        Assert.Equal(50.0, vis2[0].RiserHeightMm, 2);
        Assert.Equal(0.0, vis2[0].HolderHeightMm, 2); // Station 2 has HolderId=null -> 0!

        // 3) DM03 uses real catalog angles/radii (30° R0.6), real summary bar (not fake 290mm), and Die side profile when Die row selected
        vm.Stations.Clear();
        vm.Stations.Add(new(1, "Punch", acute30.Name, 500, 350, "normal", "both (L+R Horn)", 120, acute30.TipAngleDeg, acute30.TipRadiusMm));
        vm.Stations.Add(new(1, "Die", die16.Name, 500, 350, "normal", "—", 60, die16.TipAngleDeg, die16.TipRadiusMm));
        vm.SelectedToolRow = 1; // Select Die row
        vm.RequestNavigateMode("DM03-TOOL-SETUP");
        await YieldUiAsync();
        var txts = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
        Assert.DoesNotContain(txts, t => t.Contains("Common Shut-H=290mm"));
        Assert.Contains(txts, t => t.Contains("AMADA-DIE-V16-85-H60"));
        Assert.Equal(30.0, vm.Stations[0].AngleDeg, 2);
        Assert.Equal(0.6, vm.Stations[0].RadiusMm, 2);
        win.Close();
    }

    private static bool HasSelfIntersection(IReadOnlyList<Point2DDto> p)
    {
        for (int i = 0; i < p.Count; i++)
        for (int j = i + 2; j < p.Count; j++)
        {
            if (i == 0 && j == p.Count - 1) continue;
            var a = p[i]; var b = p[(i + 1) % p.Count]; var c = p[j]; var d = p[(j + 1) % p.Count];
            double d1 = (b.XMm - a.XMm) * (c.YMm - a.YMm) - (b.YMm - a.YMm) * (c.XMm - a.XMm);
            double d2 = (b.XMm - a.XMm) * (d.YMm - a.YMm) - (b.YMm - a.YMm) * (d.XMm - a.XMm);
            double d3 = (d.XMm - c.XMm) * (a.YMm - c.YMm) - (d.YMm - c.YMm) * (a.XMm - c.XMm);
            double d4 = (d.XMm - c.XMm) * (b.YMm - c.YMm) - (d.YMm - c.YMm) * (b.XMm - c.XMm);
            if (((d1 > 1e-4 && d2 < -1e-4) || (d1 < -1e-4 && d2 > 1e-4)) &&
                ((d3 > 1e-4 && d4 < -1e-4) || (d3 < -1e-4 && d4 > 1e-4))) return true;
        }
        return false;
    }
}
