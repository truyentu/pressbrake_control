using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

[Collection("UiV2HeavyHeadless")]
public sealed class CamPlanningUiV2IntegrationTests
{
    private static async Task YieldUiAsync()
    {
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
    }

    private static string FindGoldenStepPath(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string p = Path.Combine(dir.FullName, "sidecar-g2-overlay", "backend", "tests", "golden_step", "parts", fileName);
            if (File.Exists(p)) return p;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(fileName);
    }

    [AvaloniaFact]
    public async Task Dm02_Dm03_Dm04_Dm05_CamSequencePlan_RealStepLabel_Horns_Mirror_AndBackgaugeSync()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        try
        {
            // 1. Load real L4_05 STEP part -> DM02 must NOT show hardcoded "Flange J (Red Crease)"!
            var l405 = await vm.LoadExternalStepFileAsync(
                FindGoldenStepPath("L4_05_Trap_MidStroke_PunchBack_Collision_2mm.step"), commitImmediately: true);
            Assert.True(l405.Ok);
            vm.RequestNavigateMode("DM02-DRAWING");
            await YieldUiAsync();
            var segTb = win.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "DelemV2_DrawActiveSegText");
            Assert.DoesNotContain("Flange J", segTb.Text);
            Assert.Contains("B1", segTb.Text);

            // 2. Apply a full multi-station CAM plan (Gooseneck C-Feature + L/R Horn + CPF X1/X2/R/Z1/Z2 + X-Retract)
            var cf = new PunchCFeatureDto(-1, 4.8, 20.0, 128.0);
            var st1 = new PlannedStationDto(
                "ST-1", 1, "PUNCH-GOOSE-H170", "DIE-V16-85", "Wila BIU-013 Gooseneck H170", "Wila OZU-013 V16", "GOOSENECK",
                1080.0, 1250.0, 340.0, 45.0, 45.0, false, 25.0, 170.0, 60.0, 230.0, 133.0, 550.0, true, true, [cf],
                [new("LEFT_HORN", 100, 1080, false), new("STD", 100, 1180, false), new("STD", 40, 1280, false), new("RIGHT_HORN", 100, 1320, false)]);
            var diagOk = new CollisionDiagnosticDto(1, "B3", false, "FAST_2D_PARALLEL", "NONE", null, 93, 90, 93, 12, null, null, true, "Z_SLIDE_LEFT", 110, "CLEAR", "OK");
            var bg1 = new BackgaugeCpfPoseDto(64.5, 64.5, 10.0, 1140.0, 1360.0, true, 25.0, "EDGE_STOP", "CPF-1", 0.94, 0.62);
            var bg2 = new BackgaugeCpfPoseDto(128.0, 128.0, 10.0, 1140.0, 1360.0, false, 0.0, "EDGE_STOP", "CPF-2", 0.91, 0.54);
            var bg3 = new BackgaugeCpfPoseDto(62.5, 62.5, 12.0, 1140.0, 1360.0, true, 25.0, "EDGE_STOP", "CPF-3", 0.89, 0.51);
            var plan = new CamSequencePlanResultDto(
                true, l405.PartName, true, true, "BRANCH_AND_BOUND_WEIGHTED_ASTAR", 18.4, 9, 0, 2, 0, 4.2, 0.0,
                true, 230.0, true, ["PATTERN_U"], null, null, null, [st1],
                [new(1, 3, "B3", 1, st1.PunchId, st1.DieId, false, "*1", "NONE", 90, 90, 240, 32, 133, bg1, 0.12, 0.2, 0.62, 1.3, diagOk),
                 new(2, 1, "B1", 1, st1.PunchId, st1.DieId, false, "*1", "NONE", 90, 90, 240, 32, 133, bg2, 0.11, 0.2, 0.54, 1.4, diagOk with { StepIndex = 2, BendId = "B1" }),
                 new(3, 2, "B2", 1, st1.PunchId, st1.DieId, true, "*2", "ROTATE_Z_180", 90, 90, 240, 32, 133, bg3, 0.10, 0.25, 0.51, 1.5, diagOk with { StepIndex = 3, BendId = "B2" })]);
            vm.ApplyCamSequencePlan(plan);
            await YieldUiAsync();

            // 3. Verify DM03 renders multi-station bed canvas, Horn segments, Shut-H summary & Tool Import modal!
            vm.RequestNavigateMode("DM03-TOOL-SETUP");
            vm.ToolSegmentsView = true;
            vm.RaiseChanged();
            await YieldUiAsync();
            Assert.Contains(win.GetVisualDescendants().OfType<Canvas>(), c => c.Name == "DelemV2_ToolMultiStationBedCanvas");
            Assert.Contains(win.GetVisualDescendants().OfType<Border>(), b => b.Name == "DelemV2_ToolLayoutSummaryBar");
            Assert.Contains(win.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("100H") == true);

            win.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_ToolImportProfileBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.Contains(win.GetVisualDescendants().OfType<Border>(), b => b.Name == "DelemV2_ToolImportModal");
            win.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_ToolImpSampleDxfBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.False(vm.ToolImportIsError);
            Assert.Contains("DXF", vm.ToolImportStatus ?? "");
            vm.OpenModal(null);

            // 4. Verify DM04 renders Gooseneck C-Feature 3D frame, Compute Sequence & Manual Mirror (*1 <-> *2)
            vm.RequestNavigateMode("DM04-BEND-SEQ");
            vm.SelectBend(2);
            await YieldUiAsync();
            Assert.NotNull(vm.FoilSim.LatestFrame);
            Assert.Equal("GOOSENECK", vm.FoilSim.LatestFrame!.PunchShape);
            Assert.True(vm.FoilSim.LatestFrame.HasLeftHorn && vm.FoilSim.LatestFrame.HasRightHorn);
            Assert.True(vm.FoilSim.LatestFrame.RetractEnabled);
            Assert.Equal("*2", vm.CurrentBend.HorizontalMirrorTag);

            win.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_SeqMirrorBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.Equal("*1", vm.CurrentBend.HorizontalMirrorTag);

            // 5. Verify DM05 Program numerical view & All Bends table sync X1/X2, R, Z1/Z2, X-Retract & Punch/Die!
            vm.RequestNavigateMode("DM05-PROGRAM");
            vm.SelectBend(0);
            await YieldUiAsync();
            var allTxt = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(allTxt, t => t.Contains("Wila BIU-013 Gooseneck H170"));
            Assert.Contains(allTxt, t => t.Contains("ON (25.0)"));
            Assert.Contains(allTxt, t => t.Contains("1140 / 1360"));
            Assert.Empty(win.GetVisualDescendants().OfType<Viewbox>());

            vm.SetSubTab("all_bends");
            await YieldUiAsync();
            var tblTxt = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(tblTxt, t => t.Contains("ON 25"));
            Assert.Contains(tblTxt, t => t.Contains("1140/1360"));

            // 6. Verify 2-station narrow layout on DM03 staggers labels (no overlap!), FlipSelectedTool preserves PunchId,
            //    DM05 dock shows real planned station count, and top chrome does NOT show hardcoded 2.76 mm on STEP collision!
            var stNarrow1 = new PlannedStationDto("ST-1", 1, "PUNCH-GOOSE-H170", "DIE-V16-85", "Goose S1", "V16", "GOOSENECK",
                480.0, 555.0, 150.0, 40.0, 40.0, false, 25.0, 170.0, 60.0, 230.0, 140.0, 700.0, true, true, [cf],
                [new("LEFT_HORN", 50, 480, false), new("STD", 50, 530, false), new("RIGHT_HORN", 50, 580, false)]);
            var stNarrow2 = new PlannedStationDto("ST-2", 2, "PUNCH-GOOSE-H170", "DIE-V16-85", "Goose S2", "V16", "GOOSENECK",
                670.0, 725.0, 110.0, 30.0, 30.0, false, 25.0, 170.0, 60.0, 230.0, 140.0, 700.0, true, true, [cf],
                [new("LEFT_HORN", 50, 670, false), new("STD", 10, 720, false), new("RIGHT_HORN", 50, 730, false)]);
            vm.ApplyCamSequencePlan(plan with { Stations = [stNarrow1, stNarrow2] });
            vm.RequestNavigateMode("DM03-TOOL-SETUP");
            vm.ToolSegmentsView = false;
            vm.RaiseChanged();
            await YieldUiAsync();
            var lbl1 = win.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "DelemV2_ToolStationLbl_1");
            var lbl2 = win.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "DelemV2_ToolStationLbl_2");
            Assert.NotEqual(Canvas.GetTop(lbl1), Canvas.GetTop(lbl2));

            vm.SelectedToolRow = 2; // S2 Punch
            vm.FlipSelectedTool();
            await YieldUiAsync();
            Assert.True(vm.PlannedStations[1].FlippedOrientation);
            Assert.Equal("PUNCH-GOOSE-H170", vm.PlannedStations[1].PunchId);

            // ToggleFlipPart on imported STEP toggles mirror cleanly without self-cancellation
            vm.RequestNavigateMode("DM04-BEND-SEQ");
            vm.SelectBend(2);
            string beforeMirror = vm.CurrentBend.HorizontalMirrorTag;
            vm.ToggleFlipPart();
            await YieldUiAsync();
            Assert.NotEqual(beforeMirror, vm.CurrentBend.HorizontalMirrorTag);
            if (!vm.CollisionResolved)
            {
                var topTxt = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
                Assert.DoesNotContain(topTxt, t => t.Contains("2.76"));
            }

            // DM05 right dock displays actual 2 Planned Stations (not hardcoded 3 Segmented Stations)
            vm.RequestNavigateMode("DM05-PROGRAM");
            await YieldUiAsync();
            var dockTxt = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(dockTxt, t => t.Contains("2 Planned Stations"));
        }
        finally
        {
            win.Close();
            await YieldUiAsync();
        }
    }

    [Fact]
    public async Task LocalIpcClient_SameClientIdRestart_AutoGeneratedTokensDoNotCollide()
    {
        long nowMs = 1_000;
        string pipeName = $"pb-hmi-restart-tok-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs);
        server.Start();

        var partA = new PartProgramDto("PART-A", "Session A", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "EN", true,
            [new(1, 90.0, 200.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0, 0, null, null, 1, null, null)]);
        var partB = new PartProgramDto("PART-B", "Session B", 1, "MAT-S235-3MM", 2.0, "PUNCH-STD-86", "DIE-V24-88", "EN", true,
            [new(1, 80.0, 180.0, 40.0, 8.0, 150.0, 350.0, 25.0, 10.0, 200, 0, 0, null, null, 1, null, null)]);

        string tokA;
        await using (var client1 = new LocalIpcClient("hmi-PB-SIM-01", pipeName: pipeName, monoClockMs: () => nowMs))
        {
            Assert.True((await client1.ConnectAndHandshakeAsync()).Accepted);
            var r1 = await client1.SendCommandAsync("SavePart", JsonSerializer.Serialize(partA, ContractJson.DefaultOptions));
            Assert.Equal(OperationOutcome.Committed, r1.Receipt.Outcome);
            tokA = r1.Receipt.Token;
        }

        // Restart HMI with identical ClientInstanceId against same running Core ledger:
        // auto-generated token MUST include per-instance nonce so it never hits TOKEN_DIGEST_MISMATCH.
        nowMs += 500;
        await using (var client2 = new LocalIpcClient("hmi-PB-SIM-01", pipeName: pipeName, monoClockMs: () => nowMs))
        {
            Assert.True((await client2.ConnectAndHandshakeAsync()).Accepted);
            var r2 = await client2.SendCommandAsync("SavePart", JsonSerializer.Serialize(partB, ContractJson.DefaultOptions));
            Assert.Equal(OperationOutcome.Committed, r2.Receipt.Outcome);
            Assert.DoesNotContain("TOKEN_DIGEST_MISMATCH", r2.ValidationErrors);
            Assert.NotEqual(tokA, r2.Receipt.Token);
        }
    }
}
