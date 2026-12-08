using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class StepRecipeAnd16SlotTests
{
    private static PunchDto SamplePunch() => new("P-86", "Gooseneck 86", 1, 120.0, 1.0, 86.0, 60.0, true, "CATALOG");
    private static DieDto SampleDie() => new("D-V24", "Die V24", 1, 24.0, 60.0, 2.5, 86.0, 60.0, true, "CATALOG");

    private static BendStepDto SampleStep(
        double targetY1Mm = 150.0,
        double? targetY2Mm = 150.0,
        double forceKn = 98.0665,
        double speedMmS = 18.0,
        int dwellMs = 3000,
        double xMm = 120.0,
        double rMm = 25.0,
        double z1Mm = 300.0,
        double z2Mm = 2100.0,
        double openingMm = 45.0,
        CalculationStatus status = CalculationStatus.CalculatedSim,
        bool includeCalc = true)
    {
        var force = new ForceAdvisoryDto(
            "UTS_NOMINAL", forceKn * 1000.0, forceKn, forceKn / 9.80665,
            (forceKn / 9.80665) / 1.0, 32.0, 60.0, ForceAdvisoryDto.RequiredBadge, []);
        var calc = includeCalc
            ? new BendCalculationDto(status, 90.0, 6.2, targetY1Mm, targetY2Mm, null, force, [])
            : null;
        return new BendStepDto(
            1, 90.0, 1000.0, xMm, rMm, z1Mm, z2Mm, openingMm, speedMmS, dwellMs,
            0.0, 0.0, null, null, 1, null, calc);
    }

    [Fact]
    public void DefaultsAndValidator_Support7AxisCan0_5AxisDb25_And12AxisOn16SlotEtherCatCoe()
    {
        Assert.Equal(Smc606RegisterMap.ConfigPayloadMaxDints, MachineSettingsDefaults.MaxStagingRegisters);
        Assert.Equal(240, MachineSettingsDefaults.MaxStagingRegisters);

        var cal7 = MachineSettingsDefaults.CreateDefaultCalibration();
        var drv7 = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.DualScrewY1Y2);
        Assert.Equal(AxisChannelKind.CanOpenNode, drv7.Axes[6].Channel);
        Assert.Null(MachineSettingsValidator.Validate(drv7, cal7, out _));

        var drvSingle = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.SingleScrewY);
        Assert.Equal(AxisChannelKind.Db25Axis5, drvSingle.Axes[6].Channel);
        Assert.Null(MachineSettingsValidator.Validate(drvSingle, cal7, out _));

        var adapted = MachineSettingsDiffBuilder.AdaptDriveForProfile(drvSingle, MachineProfileKind.DualY1Y2);
        Assert.Equal(AxisChannelKind.CanOpenNode, adapted.Axes[6].Channel);
        Assert.Null(MachineSettingsValidator.Validate(adapted, cal7, out _));

        var drv5 = MachineSettingsDefaults.CreateFiveAxisDrive();
        Assert.Equal(AxisChannelKind.Db25Axis4, drv5.Axes[6].Channel);
        Assert.True(drv5.Axes[6].Enabled);
        Assert.False(drv5.Axes[4].Enabled);
        Assert.False(drv5.Axes[5].Enabled);
        Assert.Null(MachineSettingsValidator.Validate(drv5, cal7, out _));

        string[] ext12 = ["X2", "R2", "SF1", "SF2", "Y3"];
        var drv16 = MachineSettingsDefaults.CreateExpanded16SlotDrive(RamTopologyKind.DualScrewY1Y2, ext12);
        var cal16 = MachineSettingsDefaults.CreateExpanded16SlotCalibration();
        Assert.Equal(16, drv16.Axes.Count);
        Assert.Equal(16, cal16.AxisCalibrations.Count);
        Assert.Equal(Smc606RegisterMap.CanonicalSlotIds, drv16.Axes.Select(a => a.AxisId).ToArray());
        Assert.Equal(12, drv16.Axes.Count(a => a.Enabled));
        foreach (string id in ext12)
        {
            var ax = drv16.Axes.Single(a => a.AxisId == id);
            Assert.True(ax.Enabled);
            Assert.Equal(AxisChannelKind.EtherCatCoe, ax.Channel);
        }

        Assert.Null(MachineSettingsValidator.Validate(drv16, cal16, out var derived16));
        Assert.Equal(16, derived16.Count);
        var env16 = MachineSettingsDefaults.BuildPlcEnvelope(drv16, cal16, derived16, rehomeRequired: true);
        Assert.Equal(190, env16.DintStagingRegisters.Count);
        Assert.True(env16.DintStagingRegisters.Count <= MachineSettingsDefaults.MaxStagingRegisters);
        Assert.Equal(MachineKinematicsCalculator.ComputeStagingCrc32(env16.DintStagingRegisters), env16.ExpectedCrc32);

        // Multi-node CanOpenNode allowed on CROWN + AUX1..3, forbidden on X (slot 2)
        var auxCan = drv16 with
        {
            Axes = drv16.Axes.Select(a => a.AxisId == "AUX1"
                ? a with { Enabled = true, Channel = AxisChannelKind.CanOpenNode }
                : a).ToArray()
        };
        Assert.Null(MachineSettingsValidator.Validate(auxCan, cal16, out _));

        var badSlot2Ecat = drv16 with
        {
            Axes = drv16.Axes.Select(a => a.AxisId == "X"
                ? a with { Channel = AxisChannelKind.EtherCatCoe }
                : a).ToArray()
        };
        Assert.Equal("INVALID_OR_DUPLICATE_AXIS_CHANNEL", MachineSettingsValidator.Validate(badSlot2Ecat, cal16, out _));
    }

    [Fact]
    public void StepRecipeBuilder_ComputesLinearScaleVsNoScale_Crowning_Iso12622_ThermalDwell_And31DintCrc32()
    {
        var drvScale = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.DualScrewY1Y2);
        var cal = MachineSettingsDefaults.CreateDefaultCalibration();
        var punch = SamplePunch();
        var die = SampleDie();

        // Low-load (~10 ton = 77% rated): WithLinearScale -> zero deflection comp, ISO speed <= 10 mm/s, full dwell kept
        var lowStep = SampleStep(targetY1Mm: 150.0, targetY2Mm: 150.2, forceKn: 98.0665, speedMmS: 18.0, dwellMs: 1200);
        var rScale = StepRecipeBuilder.Build(
            7, lowStep, punch, die, 3.0, drvScale, cal,
            TriggerModeKind.RobotAutoCell, pinchPauseEnable: true, backgaugeRetractXMm: 12.5);

        Assert.Equal(7L, rScale.RecipeSeqId);
        Assert.Equal(TriggerModeKind.RobotAutoCell, rScale.TriggerMode);
        Assert.Equal(150_000, rScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexY1]);
        Assert.Equal(150_200, rScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexY2]);
        Assert.Equal(120_000, rScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexX]);
        Assert.Equal(25_000, rScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexR]);
        Assert.Equal(300_000, rScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexZ1]);
        Assert.Equal(2_100_000, rScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexZ2]);
        Assert.Equal(450, rScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexCrown]); // 10 ton/m * 0.045 = 0.450 mm
        Assert.Equal(3_000, rScale.PinchPointYUm);
        Assert.Equal(7_000, rScale.MuteYUm);
        Assert.Equal(48_000, rScale.ReturnYUm);
        Assert.True(rScale.PinchPauseEnable);
        Assert.Equal(12_500, rScale.BackgaugeRetractXUm);
        Assert.Equal(10_000, rScale.PressSpeedUmS); // Clamped by ISO 12622 (no AOPD => <= 10 mm/s)
        Assert.Equal(1200, rScale.DwellMs);
        Assert.Equal(600, rScale.DecompDistUm);
        Assert.Equal(4_000, rScale.DecompSpeedUmS);
        Assert.Equal(3_000, rScale.SheetThicknessUm);
        Assert.Equal(24_000, rScale.DieVOpeningUm);

        int[] packed = StepRecipeBuilder.PackRecipeDintsWithoutCrc(rScale);
        Assert.Equal(31, packed.Length);
        Assert.Equal(7, packed[0]);
        Assert.Equal(150_000, packed[15]);
        Assert.Equal(StepRecipeBuilder.ComputeRecipeCrc32(rScale), rScale.ExpectedCrc32);
        Assert.Equal(MachineKinematicsCalculator.ComputeStagingCrc32(packed), rScale.ExpectedCrc32);

        // High-load (~20 ton = 154% rated > 130% threshold) + WithoutLinearScaleServoOaOb + AOPD installed
        var drvNoScale = drvScale with
        {
            YFeedbackMode = YFeedbackModeKind.WithoutLinearScaleServoOaOb,
            AopdLaserGuardInstalled = true
        };
        var calFast = cal with { MaxWorkingSpeedMmS = 20.0 };
        var highStep = SampleStep(targetY1Mm: 150.0, targetY2Mm: 150.0, forceKn: 196.133, speedMmS: 18.0, dwellMs: 4000);
        var rNoScale = StepRecipeBuilder.Build(8, highStep, punch, die, 3.0, drvNoScale, calFast);

        double expectedCompMm = MachineKinematicsCalculator.ComputeNoScaleDeflectionMm(
            196.133, YFeedbackModeKind.WithoutLinearScaleServoOaOb, calFast.NoScaleComplianceMmPerTon, calFast.MaxCompensationCapMm);
        Assert.Equal(0.28, expectedCompMm, 4);
        Assert.Equal(149_720, rNoScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexY1]);
        Assert.Equal(149_720, rNoScale.SlotTargetPosUm[Smc606RegisterMap.SlotIndexY2]);
        Assert.Equal(18_000, rNoScale.PressSpeedUmS); // AOPD installed => up to 20 mm/s allowed
        Assert.Equal(1500, rNoScale.DwellMs); // Clamped to MaxHighLoadDwellSec (1.50 s) under I2t guard
        Assert.Equal(StepRecipeBuilder.ComputeRecipeCrc32(rNoScale), rNoScale.ExpectedCrc32);
    }

    [Fact]
    public void StepRecipeBuilder_FailsClosedOnMissingCalc_ExcessTilt_OrSoftLimitViolation()
    {
        var drv = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.DualScrewY1Y2);
        var cal = MachineSettingsDefaults.CreateDefaultCalibration();
        var punch = SamplePunch();
        var die = SampleDie();

        Assert.Throws<InvalidOperationException>(() =>
            StepRecipeBuilder.Build(1, SampleStep(includeCalc: false), punch, die, 3.0, drv, cal));
        Assert.Throws<InvalidOperationException>(() =>
            StepRecipeBuilder.Build(1, SampleStep(status: CalculationStatus.Stale), punch, die, 3.0, drv, cal));
        Assert.Throws<InvalidOperationException>(() =>
            StepRecipeBuilder.Build(1, SampleStep(targetY1Mm: 150.0, targetY2Mm: null), punch, die, 3.0, drv, cal));
        Assert.Throws<InvalidOperationException>(() =>
            StepRecipeBuilder.Build(1, SampleStep(targetY1Mm: 150.0, targetY2Mm: 152.0), punch, die, 3.0, drv, cal)); // 2.0 > 1.5mm
        Assert.Throws<InvalidOperationException>(() =>
            StepRecipeBuilder.Build(1, SampleStep(targetY1Mm: 4.0, targetY2Mm: 4.0), punch, die, 3.0, drv, cal)); // < 5.0mm min
        Assert.Throws<InvalidOperationException>(() =>
            StepRecipeBuilder.Build(1, SampleStep(xMm: 700.0), punch, die, 3.0, drv, cal)); // > 650.0mm max
        Assert.Throws<InvalidOperationException>(() =>
            StepRecipeBuilder.Build(1, SampleStep(), punch, die, 3.0, drv with { BendingLengthMm = 100.0 }, cal));
        Assert.Throws<ArgumentException>(() =>
            StepRecipeBuilder.Build(1, SampleStep(), punch, die, 3.0, drv, cal,
                extTargetsUm: new Dictionary<string, int> { ["BOGUS"] = 1000 }));
    }
}
