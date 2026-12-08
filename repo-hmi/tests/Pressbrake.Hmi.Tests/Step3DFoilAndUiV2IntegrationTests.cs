using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Features.DelemCad;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

[Collection("UiV2HeavyHeadless")]
public sealed class Step3DFoilAndUiV2IntegrationTests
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
            string candidate = System.IO.Path.Combine(dir.FullName, "sidecar-g2-overlay", "backend", "tests", "golden_step", "parts", fileName);
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException($"Golden STEP part not found: {fileName}");
    }

    [AvaloniaFact]
    public async Task Dm01AndDm02_LoadRealGoldenStepFiles_RejectsClosedTube_AndRendersRealFlatPatternAnd3DFoil()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        try
        {
            vm.RequestNavigateMode("DM01-PRODUCTS");
            vm.OpenModal("step");
            await YieldUiAsync();

            // Verify OS File Picker button exists alongside sample fixtures
            var browseBtn = win.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_StepBrowseOsBtn");
            Assert.True(browseBtn.IsVisible);

            // 1. Real Golden L4 Closed Tube STEP must be rejected (ERR_NON_SHEET_METAL)
            string tubePath = FindGoldenStepPath("L4_01_Trap_Closed_Tube_Square_2mm.step");
            var tubeRes = await vm.LoadExternalStepFileAsync(tubePath, commitImmediately: false);
            await YieldUiAsync();
            Assert.False(tubeRes.Ok);
            Assert.Equal("ERR_NON_SHEET_METAL", tubeRes.ErrorCode);
            Assert.Equal("6000_Cage", vm.CurrentProduct.Id);

            // 2. Real Golden L1 L-bracket STEP loads cleanly with FlatPattern2D + FoilHingeTree
            string l90Path = FindGoldenStepPath("L1_01_L_Bracket_90deg_2mm.step");
            var l90Res = await vm.LoadExternalStepFileAsync(l90Path, commitImmediately: false);
            await YieldUiAsync();
            Assert.True(l90Res.Ok);
            Assert.NotNull(l90Res.FlatPattern2D);
            Assert.NotNull(l90Res.FoilTree);
            Assert.Single(l90Res.DetectedBends);
            Assert.NotNull(win.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "DelemV2_StepPickedFileLabel"));
            Assert.NotNull(win.GetVisualDescendants().OfType<Canvas>().FirstOrDefault(c => c.Name == "DelemV2_Foil3DPreviewCanvas"));

            // Commit to workspace and inspect DM02-DRAWING (Unfolded 2D + 3D Foil sync)
            win.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_StepConvertBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            vm.OpenModal(null);
            vm.RequestNavigateMode("DM02-DRAWING");
            vm.DrawingViewMode = "unfolded";
            vm.RaiseChanged();
            await YieldUiAsync();

            var visuals2d = win.GetVisualDescendants().ToList();
            Assert.Empty(visuals2d.OfType<Viewbox>());
            Assert.Contains(visuals2d.OfType<Canvas>(), c => c.Name == "DelemV2_RealFlatPatternCanvas");
            Assert.Contains(visuals2d.OfType<Polygon>(), p => p.Name == "DelemV2_FlatOuterPoly");
            Assert.Contains(visuals2d.OfType<Line>(), l => l.Name == "DelemV2_FlatBendLine_B1");

            vm.DrawingViewMode = "3d";
            vm.RaiseChanged();
            await YieldUiAsync();
            Assert.Contains(win.GetVisualDescendants().OfType<Canvas>(), c => c.Name == "DelemV2_Foil3DPreviewCanvas");
        }
        finally
        {
            win.Close();
            await YieldUiAsync();
        }
    }

    [AvaloniaFact]
    public void SidecarJsonResponse_DeserializesHolesCountersinksSkewHingesAndSelfOverlap_AndRendersInDm02()
    {
        const string sidecarJson = """
        {
          "ok": true, "error_code": null, "part_name": "L3_Countersink_Hopper",
          "classification": "SHEET_METAL_WITH_HOLES", "thickness_mm": 2.0, "k_factor": 0.38,
          "flat_length_mm": 180.0, "flat_width_mm": 120.0,
          "bends": [
            {"bendOrder": 1, "bendAngleDeg": 90.0, "innerRadiusMm": 2.0, "bendLengthMm": 120.0, "bendPositionMm": 60.0, "bendAllowanceMm": 4.3, "bendDeductionMm": 3.7, "direction": "UP"},
            {"bendOrder": 2, "bendAngleDeg": 135.0, "innerRadiusMm": 0.0, "bendLengthMm": 110.0, "bendPositionMm": 130.0, "bendAllowanceMm": 0.4, "bendDeductionMm": 1.2, "direction": "DOWN"}
          ],
          "flat_pattern_2d": {
            "outerContour2D": [{"xMm":0,"yMm":0},{"xMm":180,"yMm":0},{"xMm":180,"yMm":120},{"xMm":0,"yMm":120}],
            "innerHoleLoops2D": [[{"xMm":20,"yMm":20},{"xMm":40,"yMm":20},{"xMm":40,"yMm":40},{"xMm":20,"yMm":40}]],
            "bendLines2D": [
              {"bendId":"B1","bendOrder":1,"start":{"xMm":60,"yMm":0},"end":{"xMm":60,"yMm":120},"includedAngleBetaDeg":90,"deflectionAngleThetaDeg":90,"direction":"UP","bendKind":"STANDARD","innerRadiusMm":2.0,"bendAllowanceMm":4.3,"bendDeductionMm":3.7,"effectiveKFactor":0.38,"bendLengthMm":120,"isVirtualBend":false},
              {"bendId":"B2","bendOrder":2,"start":{"xMm":125,"yMm":5},"end":{"xMm":140,"yMm":115},"includedAngleBetaDeg":135,"deflectionAngleThetaDeg":45,"direction":"DOWN","bendKind":"VIRTUAL_SHARP","innerRadiusMm":0.0,"bendAllowanceMm":0.4,"bendDeductionMm":1.2,"effectiveKFactor":0.25,"bendLengthMm":110,"isVirtualBend":true}
            ],
            "countersinks": [{"center":{"xMm":95,"yMm":60},"throughDiameterMm":6.0,"outerDiameterMm":12.0,"coneAngleDeg":90.0,"flangeId":1}],
            "widthMm": 180.0, "heightMm": 120.0, "flatAreaMm2": 21200.0,
            "hasSelfOverlap": true, "overlapPairs": ["F0-F2"]
          },
          "foil_hinge_tree": {
            "partName": "L3_Countersink_Hopper", "thicknessMm": 2.0, "rootFlangeId": 0, "allBendsParallel": false,
            "flanges": [
              {"flangeId":0,"parentFlangeId":null,"connectingBendId":null,"isBaseWeb":true,"flatVertices":[{"x":0,"y":0,"z":0},{"x":60,"y":0,"z":0},{"x":60,"y":120,"z":0},{"x":0,"y":120,"z":0}],"triangleIndices":[0,1,2,0,2,3],"cadEdgeSegments":[{"x":0,"y":0,"z":0},{"x":60,"y":0,"z":0}],"flatNormal":{"x":0,"y":0,"z":1}}
            ],
            "hinges": []
          },
          "diagnostics": ["FLAT_SELF_OVERLAP"]
        }
        """;

        var dto = DelemStepSidecarClient.ParseSidecarResponse(sidecarJson, "hopper.step");
        Assert.True(dto.Ok);
        Assert.NotNull(dto.FlatPattern2D);
        Assert.NotNull(dto.FoilTree);
        Assert.False(dto.FoilTree!.AllBendsParallel);
        Assert.True(dto.FlatPattern2D!.HasSelfOverlap);
        Assert.Single(dto.FlatPattern2D.InnerHoleLoops2D);
        Assert.Single(dto.FlatPattern2D.Countersinks);

        using var vm = new DelemShellViewModel();
        var canvas = Dm02FlatAnd3DCanvasRenderer.RenderRealFlatPattern2D(dto.FlatPattern2D, vm);
        Assert.Contains(canvas.Children.OfType<Polygon>(), p => p.Name == "DelemV2_FlatHolePoly_0");
        Assert.Contains(canvas.Children.OfType<Ellipse>(), e => e.Name == "DelemV2_FlatCountersink_0");
        Assert.Contains(canvas.Children.OfType<Line>(), l => l.Name == "DelemV2_FlatBendLine_B1");
        Assert.Contains(canvas.Children.OfType<Line>(), l => l.Name == "DelemV2_FlatBendLine_B2");
        Assert.Contains(canvas.Children.OfType<TextBlock>(), t => t.Text?.Contains("SELF-OVERLAP") == true);
    }

    [AvaloniaFact]
    public async Task Dm04AndDm06_Foil60FpsUnbendBendAnimation_SequentialReindex_AndMidStrokeCollisionRedHighlight()
    {
        // Construct a return-flange trap: legs [35, 90, 65, 55] with 3x90° UP bends -> Steps 1..2 CLEAR, Step 3 hits punch mid-stroke (~22°)!
        var bends = new StepBendFeatureDto[]
        {
            new(1, 90.0, 2.0, 180.0, 35.0, 4.3, 3.7, "UP"),
            new(2, 90.0, 2.0, 180.0, 130.0, 4.3, 3.7, "UP"),
            new(3, 90.0, 2.0, 180.0, 200.0, 4.3, 3.7, "UP"),
        };
        var (flat, foil) = DelemStepBrepClientEngine.BuildFlatAndFoilFromLegs("L4_PunchBack_Trap", 2.0, 180.0, 0.44, [35.0, 90.0, 65.0, 55.0], bends);
        var part = new PartProgramDto("L4_PunchBack_Trap", "Trap", 1, "MAT-S235-3MM", 2.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
            bends.Select((b, i) => new BendStepDto(i + 1, 90.0, 180.0, 40.0, 10.0, 40, 140, 35, 10, 200, 0, 0, null, null, 1, "UP", null)).ToArray());
        var unfold = new StepUnfoldResultDto(true, null, "L4_PunchBack_Trap", 2.0, flat.WidthMm, flat.HeightMm, 0.44,
            flat.OuterContour2D, bends, part, flat, foil, "SHEET_METAL", []);

        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        try
        {
            vm.CommitUnfoldResult(unfold);
            Assert.True(vm.Bends[2].HasCollision);

            // Navigate to DM04-BEND-SEQ & test smooth 60 fps Unbend (90->0) then Bend (0->90) on Step 1
            vm.RequestNavigateMode("DM04-BEND-SEQ");
            vm.SelectBend(0);
            await YieldUiAsync();

            vm.TriggerFoilUnbendStep();
            Assert.True(vm.FoilSim.IsAnimating);
            for (int f = 0; f < 40 && vm.FoilSim.IsAnimating; f++) vm.FoilSim.AdvanceAnimationTick(0.016);
            Assert.Equal(0.0, vm.FoilSim.ActiveAngleThetaDeg, 1);

            vm.TriggerFoilBendStep();
            Assert.True(vm.FoilSim.IsAnimating);
            Assert.Equal(0.0, vm.FoilSim.ActiveAngleThetaDeg, 2);
            Assert.True(vm.FoilSim.AdvanceAnimationTick(0.016));
            Assert.InRange(vm.FoilSim.ActiveAngleThetaDeg, 1.0, 10.0);
            for (int f = 0; f < 40 && vm.FoilSim.IsAnimating; f++) vm.FoilSim.AdvanceAnimationTick(0.016);
            Assert.False(vm.FoilSim.IsAnimating);
            Assert.Equal(90.0, vm.FoilSim.ActiveAngleThetaDeg, 1);

            // Sequential Play 1 -> 3 must Re-index steps 1..3 and STOP on Step 3 collision with red highlight!
            vm.TriggerFoilPlayAllSequence();
            for (int f = 0; f < 160 && vm.FoilSim.IsAnimating; f++) vm.FoilSim.AdvanceAnimationTick(0.016);
            await YieldUiAsync();
            Assert.False(vm.FoilSim.IsAnimating);
            Assert.Equal(2, vm.SelectedBendIndex);
            Assert.NotNull(vm.FoilSim.ActiveDiagnostic);
            Assert.True(vm.FoilSim.ActiveDiagnostic!.HasCollision);
            Assert.InRange(vm.FoilSim.ActiveDiagnostic.StopAngleThetaDeg, 5.0, 89.5);
            Assert.NotNull(vm.FoilSim.LatestFrame);
            Assert.True(vm.FoilSim.LatestFrame!.HasCollision);
            Assert.Contains(vm.FoilSim.LatestFrame.Flanges, fl => fl.IsColliding);

            // Verify DM06-AUTO syncs Foil frame + Tooling Focus
            vm.RequestNavigateMode("DM06-AUTO");
            await YieldUiAsync();
            Assert.True(vm.SceneStore.HasActiveFoilFrame);
            Assert.Equal(1.0, win.Shared3DDock.Viewport3D.Camera.Zoom, 2);
            vm.ToggleToolingFocus();
            await YieldUiAsync();
            Assert.Equal(1.85, win.Shared3DDock.Viewport3D.Camera.Zoom, 2);
            Assert.Empty(win.GetVisualDescendants().OfType<Viewbox>());

            // Verify DOWN bend Re-index lifts active flange UP (+Y), never downward into die!
            var zBends = new StepBendFeatureDto[] { new(1, 90, 2, 180, 50, 4.3, 3.7, "UP"), new(2, 90, 2, 180, 150, 4.3, 3.7, "DOWN") };
            var (_, zFoil) = DelemStepBrepClientEngine.BuildFlatAndFoilFromLegs("Z_Down", 2.0, 180.0, 0.44, [50, 100, 50], zBends);
            var zFrame = FoilHingeKinematicsClient.BuildMachineReindexedFrame(zFoil, "B2", new Dictionary<string, double> { ["B1"] = 90.0 }, 90.0, 1250.0, false, 50.0, 12.0);
            var f2 = zFrame.Flanges.Single(f => f.FlangeId == 2);
            float f2MaxY = Enumerable.Range(0, f2.InterleavedPosNorm.Length / 6).Max(i => f2.InterleavedPosNorm[i * 6 + 1]);
            Assert.True(f2MaxY > 20f, $"DOWN bend flange must lift UP (+Y), got maxY={f2MaxY}");

            // Verify 2D Self-Overlap blank is blocked on commit (kb/02 §4.6) & Core 4-Level BVH diagnostics override client preview
            string prevProd = vm.CurrentProduct.Id;
            var ovFlat = flat with { HasSelfOverlap = true, OverlapPairs = ["F0-F2"] };
            vm.CommitUnfoldResult(unfold with { PartName = "Overlap_Blocked", FlatPattern2D = ovFlat });
            Assert.Equal(prevProd, vm.CurrentProduct.Id);
            Assert.True(vm.StepUnfoldIsError);

            var coreDiag = new CollisionDiagnosticDto(1, "B1", true, "BVH_3D_4LEVEL", "PUNCH", 0, 42.5, 90.0, 93.0, -2.0, new(-10, 40, 1200), new(10, 60, 1300), false, "COLLISION_BLOCKED", 220.0, "USE_GOOSENECK_PUNCH", "Core BVH hit");
            vm.ApplyCoreSequenceEvaluation(new BendSequenceEvaluationDto(prevProd, false, false, 1, [], [new(1, 1, 1, true, "COLLISION_PUNCH", "PUNCH", 40, 40, 10, 1100, 1300, false, "S1", coreDiag)]));
            vm.SelectBend(0);
            Assert.Equal("Core BVH hit", vm.FoilSim.ActiveDiagnostic?.DiagnosticMessage);
        }
        finally
        {
            win.Close();
            await YieldUiAsync();
        }
    }
}
