using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class DelemUiV2EdgeCaseRegressionTests
{
    private static async Task YieldUiAsync(Window win)
    {
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
        win.UpdateLayout();
    }
    [Fact]
    public void StepBrepClientEngine_ConvergesOnFilletedGb02_Acute45_ReturnCChannel_AndInchUnits()
    {
        // 1. Canonical GB-02 filleted U-channel (outer 50x100x50 mm, t=3.0 mm, Ri=2.0 mm, Ro=5.0 mm, L=200 mm)
        var uChannel3Mm = new (double X, double Y)[]
        {
            (0.0, 50.0), (0.0, 0.0), (100.0, 0.0), (100.0, 50.0),
            (97.0, 50.0), (97.0, 3.0), (3.0, 3.0), (3.0, 50.0),
        };
        // Build with sharp outer/inner walls + fillet radii hint? Wait: in UiV2StepAndCollisionBenchmarksTests,
        // uChannel3Mm is sharp-cornered (MinDist == 0), so straight legs = (50-5) + (100-10) + (50-5) = 180.0 mm!
        string uStep = DelemStepBrepClientEngine.BuildExtrudedPolygonStep(
            uChannel3Mm, 200.0, "U_Channel_100x50x3mm", [2.0, 5.0]);
        var ok = DelemStepBrepClientEngine.UnfoldStepContent(uStep, "U_Channel_100x50x3mm.step", kFactor: 0.44);
        Assert.True(ok.Ok);
        Assert.Equal(3.0, ok.ThicknessMm, 2);
        Assert.Equal(2, ok.DetectedBends.Count);
        double expectedBa = (Math.PI * 0.5) * (2.0 + 0.44 * 3.0);
        double expectedFlatMm = 45.0 + 90.0 + 45.0 + 2.0 * expectedBa;
        Assert.InRange(Math.Abs(ok.FlatLengthMm - expectedFlatMm), 0.0, 0.05);

        // 2. True filleted U-channel where planar webs already stop at tangent points (MinDist > 0.06):
        // Left web y in [5..50], bottom web x in [-45..45], right web y in [5..50] -> straight legs = 45 + 90 + 45 = 180 mm!
        var filletedPts = new List<(double X, double Y)> { (-50.0, 50.0) };
        for (int k = 0; k <= 8; k++)
        {
            double a = Math.PI + (0.5 * Math.PI) * (k / 8.0);
            filletedPts.Add((-45.0 + 5.0 * Math.Cos(a), 5.0 + 5.0 * Math.Sin(a)));
        }
        for (int k = 0; k <= 8; k++)
        {
            double a = 1.5 * Math.PI + (0.5 * Math.PI) * (k / 8.0);
            filletedPts.Add((45.0 + 5.0 * Math.Cos(a), 5.0 + 5.0 * Math.Sin(a)));
        }
        filletedPts.Add((50.0, 50.0));
        filletedPts.Add((47.0, 50.0));
        for (int k = 0; k <= 8; k++)
        {
            double a = 2.0 * Math.PI - (0.5 * Math.PI) * (k / 8.0);
            filletedPts.Add((45.0 + 2.0 * Math.Cos(a), 5.0 + 2.0 * Math.Sin(a)));
        }
        for (int k = 0; k <= 8; k++)
        {
            double a = 1.5 * Math.PI - (0.5 * Math.PI) * (k / 8.0);
            filletedPts.Add((-45.0 + 2.0 * Math.Cos(a), 5.0 + 2.0 * Math.Sin(a)));
        }
        filletedPts.Add((-47.0, 50.0));
        string filletedStep = DelemStepBrepClientEngine.BuildExtrudedPolygonStep(
            filletedPts, 200.0, "U_Filleted_100x50x3mm", [2.0, 5.0]);
        var filOk = DelemStepBrepClientEngine.UnfoldStepContent(filletedStep, "U_Filleted_100x50x3mm.step", kFactor: 0.44);
        Assert.True(filOk.Ok);
        Assert.Equal(2, filOk.DetectedBends.Count);
        Assert.InRange(Math.Abs(filOk.FlatLengthMm - expectedFlatMm), 0.0, 0.25);

        // 3. Acute 45.0° bend + "PINCH_GUARD" filename must NOT false-trigger INCH scaling
        double ang = 135.0 * Math.PI / 180.0, c = Math.Cos(ang), s = Math.Sin(ang);
        double p2x = 80.0 + 60.0 * c, p2y = 60.0 * s;
        string acuteStep = DelemStepBrepClientEngine.BuildExtrudedPolygonStep(
            [(0.0, -1.0), (82.414214, -1.0), (p2x + s, p2y - c), (p2x - s, p2y + c), (77.585786, 1.0), (0.0, 1.0)],
            150.0, "PINCH_GUARD_ACUTE45", [2.0, 4.0]);
        var acuteOk = DelemStepBrepClientEngine.UnfoldStepContent(acuteStep, "PINCH_GUARD_ACUTE45.step", kFactor: 0.44);
        Assert.True(acuteOk.Ok);
        Assert.Single(acuteOk.DetectedBends);
        Assert.InRange(acuteOk.DetectedBends[0].BendAngleDeg, 44.95, 45.05);

        // 4. 4-bend Return C-channel (disconnected coplanar top return lips must NOT merge or sort wrongly by Centroid.X)
        string retCStep = DelemStepBrepClientEngine.BuildExtrudedPolygonStep(
            [(-60, 0), (60, 0), (60, 50), (35, 50), (35, 48), (58, 48), (58, 2), (-58, 2), (-58, 48), (-35, 48), (-35, 50), (-60, 50)],
            200.0, "Return_C_Channel", [2.0, 4.0]);
        var retCOk = DelemStepBrepClientEngine.UnfoldStepContent(retCStep, "Return_C_Channel.step", kFactor: 0.44);
        Assert.True(retCOk.Ok);
        Assert.Equal(4, retCOk.DetectedBends.Count);
        Assert.All(retCOk.DetectedBends, b =>
        {
            Assert.InRange(b.BendAngleDeg, 89.95, 90.05);
            Assert.Equal("UP", b.Direction);
        });

        // 5. Explicit INCH header scales 2.0 in x 4.0 in x 0.10 in -> 2.54 mm thickness
        var inchPoly = uChannel3Mm.Select(p => (p.X / 25.4, p.Y / 25.4)).ToArray();
        string inchStep = DelemStepBrepClientEngine
            .BuildExtrudedPolygonStep(inchPoly, 200.0 / 25.4, "Bracket_Inch", [2.0 / 25.4, 5.0 / 25.4])
            .Replace("SI_UNIT(.MILLI.,.METRE.)", "CONVERSION_BASED_UNIT('INCH',#13)");
        var inchOk = DelemStepBrepClientEngine.UnfoldStepContent(inchStep, "Bracket_Inch.step", kFactor: 0.44);
        Assert.True(inchOk.Ok);
        Assert.InRange(Math.Abs(inchOk.ThicknessMm - 3.0), 0.0, 0.05);
        Assert.InRange(Math.Abs(inchOk.FlatLengthMm - expectedFlatMm), 0.0, 0.10);
    }

    private static void ClickNamedButton(Control root, string name)
    {
        var btn = root.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == name);
        Assert.True(btn is not null, $"Expected button '{name}' in visual tree.");
        btn!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    [AvaloniaFact]
    public async Task KeypadInchRoundTrip_MidEditUnitToggle_CrowningCommit_ChevronToggle_AndHudIdleCaseWork()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1366, initialHeight: 768);
        win.Show();
        await YieldUiAsync(win);

        try
        {
            // 1. Switch to inch, open length keypad on ProgRowLen -> enters 10.0 inch -> saves 254.0 mm!
            vm.ToggleUnitLen();
            Assert.Equal("inch", vm.UnitLen);
            vm.RequestNavigateMode("DM05-PROGRAM");
            await YieldUiAsync(win);

            ClickNamedButton(win, "DelemV2_ProgRowLen");
            await YieldUiAsync(win);
            Assert.True(vm.IsKeypadOpen);
            Assert.Contains("inch", vm.KeypadLabel);
            Assert.Equal("3.622", vm.KeypadBuffer); // 92.0 mm / 25.4 = 3.622 inch

            vm.InputKeypadToken("C");
            vm.InputKeypadToken("1");
            vm.InputKeypadToken("0");
            vm.CommitKeypad();
            await YieldUiAsync(win);
            Assert.Equal(254.0, vm.CurrentBend.LenMm, 2);

            // 2. Open length keypad in inch ("10"), toggle unit back to mm mid-edit -> buffer rescales to "254"!
            ClickNamedButton(win, "DelemV2_ProgRowLen");
            await YieldUiAsync(win);
            Assert.Equal("10", vm.KeypadBuffer);
            vm.ToggleUnitLen();
            Assert.Equal("mm", vm.UnitLen);
            Assert.Equal("254", vm.KeypadBuffer);
            vm.CommitKeypad();
            await YieldUiAsync(win);
            Assert.Equal(254.0, vm.CurrentBend.LenMm, 2);

            // 3. ChevronAllBendsBtn in DM05-PROGRAM toggles ProgramSubTab <-> all_bends cleanly
            ClickNamedButton(win, "DelemV2_ChevronAllBendsBtn");
            await YieldUiAsync(win);
            Assert.Equal("all_bends", vm.ProgramSubTab);
            ClickNamedButton(win, "DelemV2_ChevronAllBendsBtn");
            await YieldUiAsync(win);
            Assert.Equal("bend_params", vm.ProgramSubTab);

            // 4. DM06-AUTO TileCrown ("DF ±") commits CrowningMm instead of discarding it!
            vm.RequestNavigateMode("DM06-AUTO");
            await YieldUiAsync(win);
            ClickNamedButton(win, "DelemV2_TileCrown");
            vm.InputKeypadToken("C");
            vm.InputKeypadToken("0");
            vm.InputKeypadToken(".");
            vm.InputKeypadToken("3");
            vm.InputKeypadToken("5");
            vm.CommitKeypad();
            await YieldUiAsync(win);
            Assert.Equal(0.35, vm.CrowningMm, 3);

            // 5. Importing 2-bend .STEP updates context strip to 2/2 (not hardcoded 11/11), and re-selecting 6000_Cage restores 11 bends!
            vm.SelectedStepFileIndex = 0;
            vm.ConvertSelectedStepFile();
            await YieldUiAsync(win);
            Assert.Equal(2, vm.Bends.Count);
            Assert.DoesNotContain(win.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("11/11") == true);

            vm.RequestNavigateMode("DM01-PRODUCTS");
            await YieldUiAsync(win);
            ClickNamedButton(win, "DelemV2_ProdCard_6000_Cage");
            await YieldUiAsync(win);
            Assert.Equal(11, vm.Bends.Count);

            // 6. Mixed-case Sidecar "Idle" + "H0" promotes to "Completed | H3" after START cycle completes
            vm.RequestNavigateMode("DM06-AUTO");
            await YieldUiAsync(win);
            const string mixedCaseIdleJson = """
            {
              "cycle_phase": "Idle",
              "pressbrake_state": { "sub_phase": "Idle", "active_bend_index": 7, "committed_bends": [], "automation_handshake": "H0" }
            }
            """;
            using (var doc = JsonDocument.Parse(mixedCaseIdleJson)) vm.SceneStore.ApplySimStateFrame(doc.RootElement);
            vm.ResolveSequenceViaSwap56();
            vm.TriggerSixPhaseCycle(useTimer: false);
            for (int t = 0; t < 40 && vm.SixPhase.IsRunning; t++)
                vm.SixPhase.AdvanceTick(0.15);
            await YieldUiAsync(win);
            win.Shared3DDock.UpdateHudOnly();
            var hud = win.Shared3DDock.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "DelemV2_HudPhaseText");
            Assert.NotNull(hud);
            Assert.StartsWith("Completed | H3 |", hud!.Text);
            Assert.Contains("(7 done)", hud.Text);
        }
        finally
        {
            win.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
