using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

[Collection("UiV2HeavyHeadless")]
public sealed class CncPhysicsUiV2IntegrationTests
{
    private static async Task YieldUiAsync()
    {
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
    }

    private static PartPhysicsSummaryDto BuildSampleSummary(bool bottomingInterlock, bool overload = false)
    {
        var step = new AirBendingPhysicsResultDto(
            StepNumber: 1,
            Regime: "SMALL_RADIUS_3PT",
            UnitMomentModelUsed: "SWIFT",
            ShoulderSpanWMm: 17.76,
            EffectiveDieOpeningMm: 17.76,
            NeutralRadiusRAMm: 3.0,
            CurvedArcLaMm: 2.43,
            StraightLegLdMm: 8.81,
            BendingStrainEpsB: 0.333,
            UnitMomentSigmaAMpa: 142.18,
            TargetAngleBetaDeg: 90.0,
            LoadedAngleBetaDeg: 87.34,
            PredictedSpringbackDeg: 2.66,
            UnloadedAngleBetaPrimeDeg: 90.0,
            ElasticOnlyUnload: false,
            PunchDepthMm: 6.613,
            MachineY1Mm: 113.39,
            MachineY2Mm: 113.39,
            NoScaleDeflectionMm: 0.0,
            AngleSensitivityDegPerMm: 12.034,
            ForceBdcKn: 140.22,
            ForcePeakStrokeKn: 157.27,
            ForceShopEstimateKn: 133.0,
            ForceGuardKn: 157.27,
            LoadPerMeterKnPerM: 157.27,
            CrowningTargetMm: 0.2145,
            BeamDeflectionBendingMm: 0.1916,
            TimoshenkoShearDeflectionMm: 0.014,
            BeamDeflectionTotalMm: 0.2056,
            DeVinEiDropRatio: 0.84,
            VorkovDinVMm: -3.326,
            BendAllowanceIsoMm: 4.71,
            BendDeductionIsoMm: 3.326,
            UnloadedRadiusRbaMm: 3.09,
            DieBottomingInterlock: bottomingInterlock,
            PunchAngleCollision: false,
            TonnageOverloadLock: overload,
            RecommendedDieId: bottomingInterlock ? "DIE-V16-85" : null,
            RecommendedDieName: bottomingInterlock ? "Wila OZU-013 V16 85° H60" : null,
            DieAngleDeg: bottomingInterlock ? 88.0 : 85.0,
            DieOpeningVMm: 16.0,
            PunchAngleDeg: 85.0,
            PunchRadiusMm: 2.0,
            SafetyWarnings: bottomingInterlock ? ["DIE_BOTTOMING_INTERLOCK"] : []);

        var dfm = new DfmAndEffortResultDto(
            GeometricFeasible: true,
            ConfigurationFeasible: true,
            UnfoldedBoundingAreaCm2: 1200.0,
            GeometricComplexityScore: 12.0,
            PredictedPartFlips: 2,
            PredictedToolChanges: 1,
            EstimatedBendTimeSec: 64.5,
            DfmScore0To100: 88,
            QuadrantSummary: "Q1_EASY",
            Diagnostics: ["DFM_OK"]);

        return new PartPhysicsSummaryDto(
            "PART-S235-2MM", "S235JR", "LOT-U6", 2.0,
            AnyDieBottomingInterlock: bottomingInterlock,
            AnyPunchAngleCollision: false,
            AnyTonnageOverload: overload,
            MaxPeakForceKn: 157.27,
            MaxLoadKnPerM: 157.27,
            LearnedLotSpringbackDeltaDeg: 0.0,
            BdtSourceSummary: "SHOP_BDT_EXACT (BD=3.35 mm · K=0.410)",
            StepPhysics: [step],
            BumpPlans: [],
            HemPlans: [],
            DfmEffort: dfm);
    }

    [AvaloniaFact]
    public async Task Dm05_And_Dm03_DisplayRealAirBendingPhysics_AndDieBottomingInterlockBanner()
    {
        using var vm = new DelemShellViewModel();
        vm.ResolveSequenceViaSwap56(); // Clear geometric collision so physics interlock is tested in isolation!
        vm.ApplyPartPhysicsSummary(BuildSampleSummary(bottomingInterlock: true));
        Assert.False(vm.IsStartPermitted); // DIE_BOTTOMING_INTERLOCK MUST lock START!
        vm.RequestNavigateMode("DM05-PROGRAM");

        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        try
        {
            var banner = win.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "DelemV2_Dm05InterlockBanner");
            Assert.NotNull(banner);
            var switchBtn = win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "DelemV2_Dm05SwitchDieBtn");
            Assert.NotNull(switchBtn);

            string allText = string.Join(" | ", win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""));
            Assert.Contains("SMALL_RADIUS_3PT", allText);
            Assert.Contains("140", allText);
            Assert.Contains("157", allText);
            Assert.Contains("12.03", allText);
            Assert.Contains("88/100", allText);
            Assert.Contains("SHOP_BDT_EXACT", allText);

            // Switch to DM03-TOOL-SETUP -> peak load + DIE_BOTTOMING_INTERLOCK reflected in banner
            vm.RequestNavigateMode("DM03-TOOL-SETUP");
            await YieldUiAsync();
            var toolBanner = win.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "DelemV2_ToolSegBanner");
            Assert.NotNull(toolBanner);
            string dm03Text = string.Join(" | ", toolBanner!.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""));
            Assert.Contains("DIE_BOTTOMING_INTERLOCK", dm03Text);
            Assert.Contains("157", dm03Text);

            // Clear bottoming interlock -> DM05 interlock banner disappears & START unblocks!
            vm.ApplyPartPhysicsSummary(BuildSampleSummary(bottomingInterlock: false));
            Assert.True(vm.IsStartPermitted);
            vm.RequestNavigateMode("DM05-PROGRAM");
            await YieldUiAsync();
            Assert.Null(win.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "DelemV2_Dm05InterlockBanner"));

            // Tonnage overload lock ALSO disables START
            vm.ApplyPartPhysicsSummary(BuildSampleSummary(bottomingInterlock: false, overload: true));
            Assert.False(vm.IsStartPermitted);
            // Material/thickness resolution tracks catalog product & DM08 material selection
            Assert.Equal("AL5052", vm.ResolveActiveMaterialCode());
            Assert.Equal(1.0, vm.ResolveActiveThicknessMm(), 3);
            vm.SelectMaterial(3); // STAINLESS 304
            Assert.Equal("AISI304", vm.ResolveActiveMaterialCode());
            vm.SelectMaterial(4); // HARDOX -> STRENX1300
            Assert.Equal("STRENX1300", vm.ResolveActiveMaterialCode());
        }
        finally { win.Close(); }
    }

    [AvaloniaFact]
    public async Task Dm06_And_Dm07_SixPhaseCycle_And_OneTrialJacobianKeypad_UpdateTelemetryAndY1()
    {
        using var vm = new DelemShellViewModel();
        vm.ApplyPartPhysicsSummary(BuildSampleSummary(bottomingInterlock: false));
        vm.RequestNavigateMode("DM06-AUTO");

        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        try
        {
            // 1. Step through all 6 phases (Fast -> Mute -> Pinch/X-Retract -> Bend/Dwell -> Decomp -> TDC -> Idle)
            var stepBtn = win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "DelemV2_SixPhaseStepBtn");
            Assert.NotNull(stepBtn);

            var phases = new List<BendCyclePhase>();
            for (int i = 0; i < 7; i++)
            {
                vm.StepSixPhaseCycle();
                await YieldUiAsync();
                phases.Add(vm.SixPhase.CurrentPhase);
            }
            Assert.Equal(
                [BendCyclePhase.FastApproach, BendCyclePhase.MuteTransition, BendCyclePhase.PinchAndXRetract,
                 BendCyclePhase.BendAndDwell, BendCyclePhase.Decompression, BendCyclePhase.TdcReindex, BendCyclePhase.Idle],
                phases);

            // 2. 1-Trial Analytical Jacobian widget: open measured angle keypad -> enter 92.0° -> Apply Jacobian
            var measBtn = win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "DelemV2_TrialMeasAngleBtn");
            Assert.NotNull(measBtn);
            measBtn!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.True(vm.IsKeypadOpen);
            vm.InputKeypadToken("C");
            vm.InputKeypadToken("9");
            vm.InputKeypadToken("2");
            vm.CommitKeypad();
            await YieldUiAsync();
            Assert.Equal(92.0, vm.CustomTrialMeasuredAngleDeg);

            double prevY = vm.CurrentBend.YMm;
            var applyBtn = win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "DelemV2_CasApplyBtn");
            Assert.NotNull(applyBtn);
            applyBtn!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.NotNull(vm.LatestTrialCorrection);
            Assert.Equal(-2.0, vm.LatestTrialCorrection!.AngleErrorCoreDeg, 2);
            Assert.True(vm.LatestTrialCorrection.DeltaDepthYMm > 0.0);
            Assert.NotEqual(prevY, vm.CurrentBend.YMm);

            // 3. DM07-MANUAL main tab hosts 6-Phase strip, real bend length, and 1-Trial Jacobian panel
            vm.RequestNavigateMode("DM07-MANUAL");
            vm.SetSubTab("main");
            await YieldUiAsync();
            Assert.NotNull(win.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "DelemV2_SixPhaseStrip"));
            Assert.NotNull(win.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "DelemV2_TrialJacobianPanel"));
            var manLenRow = win.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "DelemV2_ManRowLen");
            Assert.NotNull(manLenRow);
            string manLenTxt = string.Join(" ", manLenRow!.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""));
            Assert.Contains(vm.FormatLen(vm.CurrentBend.LenMm), manLenTxt);
        }
        finally { win.Close(); }
    }

    [AvaloniaFact]
    public async Task Dm08_ShopBdtTab_RendersEntries_AndSavesNewDraftEntry()
    {
        using var vm = new DelemShellViewModel();
        vm.RequestNavigateMode("DM08-SETTINGS");
        vm.SetSubTab("shop_bdt");

        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        try
        {
            var panel = win.GetVisualDescendants().OfType<StackPanel>().FirstOrDefault(s => s.Name == "DelemV2_ShopBdtPanel");
            Assert.NotNull(panel);
            var saveBtn = win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "DelemV2_BdtSaveBtn");
            Assert.NotNull(saveBtn);

            vm.BdtDraftMaterial = "AISI304";
            vm.BdtDraftThicknessMm = 2.0;
            vm.BdtDraftDieVMm = 16.0;
            vm.BdtDraftBendDeductionMm = 3.92;
            await vm.SaveShopBdtDraftToCoreAsync();
            await YieldUiAsync();

            Assert.Contains(vm.ShopBdtEntries, e => e.MaterialCode == "AISI304" && Math.Abs(e.BendDeductionMm - 3.92) < 1e-3);
            string text = string.Join(" | ", win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""));
            Assert.Contains("AISI304", text);
        }
        finally { win.Close(); }
    }
}
