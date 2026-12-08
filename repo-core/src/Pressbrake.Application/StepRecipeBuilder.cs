using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Application;

public static class StepRecipeBuilder
{
    public const int PackedDintCountWithoutCrc = 31;
    private const double GravityKnPerTon = 9.80665;

    public static Smc606StepRecipeDto Build(
        long recipeSeqId,
        BendStepDto step,
        PunchDto punch,
        DieDto die,
        double sheetThicknessMm,
        MachineDriveConfigDto drive,
        MachineCalibrationLimitsDto calib,
        TriggerModeKind triggerMode = TriggerModeKind.OperatorPedal,
        bool pinchPauseEnable = false,
        double backgaugeRetractXMm = 0.0,
        IReadOnlyDictionary<string, int>? extTargetsUm = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(punch);
        ArgumentNullException.ThrowIfNull(die);
        ArgumentNullException.ThrowIfNull(drive);
        ArgumentNullException.ThrowIfNull(calib);
        if (recipeSeqId is < 1 or > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(recipeSeqId), recipeSeqId, "RecipeSeqId must fit positive DINT.");
        if (!Enum.IsDefined(triggerMode))
            throw new ArgumentOutOfRangeException(nameof(triggerMode), triggerMode, "Undefined trigger mode.");
        if (!double.IsFinite(sheetThicknessMm) || sheetThicknessMm < 0.0)
            throw new ArgumentOutOfRangeException(nameof(sheetThicknessMm), sheetThicknessMm, "Sheet thickness must be >= 0.");
        if (!double.IsFinite(backgaugeRetractXMm) || backgaugeRetractXMm < 0.0)
            throw new ArgumentOutOfRangeException(nameof(backgaugeRetractXMm), backgaugeRetractXMm, "Retract must be >= 0.");
        if (!double.IsFinite(die.VOpeningMm) || die.VOpeningMm <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(die), "Die V-opening must be > 0.");

        if (MachineSettingsValidator.Validate(drive, calib, out var derivedAxes) is { } cfgErr)
            throw new InvalidOperationException($"Invalid machine settings: {cfgErr}");

        var calc = step.Calculation;
        if (calc is null || calc.Status != CalculationStatus.CalculatedSim || calc.TargetYLeftMm is not { } rawY1Mm)
            throw new InvalidOperationException("Bend step calculation is missing, stale, or lacks TargetYLeftMm.");

        bool dual = drive.RamTopology == RamTopologyKind.DualScrewY1Y2;
        if (dual && calc.TargetYRightMm is null)
            throw new InvalidOperationException("Dual-screw topology requires TargetYRightMm in BendCalculationDto.");
        double rawY2Mm = dual ? calc.TargetYRightMm!.Value : rawY1Mm;

        double forceKn = ExtractForceKn(calc.ForceAdvisory);
        double compMm = MachineKinematicsCalculator.ComputeNoScaleDeflectionMm(
            forceKn, drive.YFeedbackMode, calib.NoScaleComplianceMmPerTon, calib.MaxCompensationCapMm);
        double targetY1Mm = rawY1Mm - compMm;
        double targetY2Mm = dual ? rawY2Mm - compMm : targetY1Mm;
        if (dual && Math.Abs(targetY1Mm - targetY2Mm) > calib.MaxAllowedTiltMm + 1e-9)
            throw new InvalidOperationException($"Y1/Y2 target tilt exceeds MaxAllowedTiltMm ({calib.MaxAllowedTiltMm} mm).");

        bool crownEnabled = drive.Axes.Count > Smc606RegisterMap.SlotIndexCrown
            && drive.Axes[Smc606RegisterMap.SlotIndexCrown].Enabled;
        double? crownMm = MachineKinematicsCalculator.ComputeCrowningTargetMm(
            forceKn, step.BendLengthMm, crownEnabled, calib.CrowningGainMmPerTonPerM);
        double targetCrownMm = crownEnabled ? (crownMm ?? calc.CrowningMm ?? 0.0) : 0.0;

        int[] slotsUm = BuildSlotTargets(drive, step, targetY1Mm, targetY2Mm, targetCrownMm, extTargetsUm);
        ValidateSoftLimits(drive, calib, slotsUm);

        double isoCapMmS = drive.AopdLaserGuardInstalled ? 25.0 : 10.0;
        double maxSpeedMmS = Math.Min(calib.MaxWorkingSpeedMmS, isoCapMmS);
        double reqSpeedMmS = step.SpeedMmPerSec > 0.0 ? step.SpeedMmPerSec : maxSpeedMmS;
        int pressSpeedUmS = Math.Max(1, MmToUm(Math.Min(reqSpeedMmS, maxSpeedMmS)));

        double loadPct = ComputeLoadPercent(forceKn, dual, drive, derivedAxes);
        int maxPeakPermille = Math.Min(Smc606StepRecipeDto.MaxTorqueLimitPermille, drive.ServoMaxPeakTorquePercent * 10);
        int torquePermille = forceKn > 0.0
            ? Math.Clamp((int)Math.Round(loadPct * 10.0), Smc606StepRecipeDto.MinTorqueLimitPermille, maxPeakPermille)
            : Math.Min(1000, maxPeakPermille);

        int dwellMs = Math.Max(0, step.DwellMs);
        if (loadPct > calib.HighLoadDwellThresholdPct)
            dwellMs = Math.Min(dwellMs, Math.Max(0, (int)Math.Round(calib.MaxHighLoadDwellSec * 1000.0)));

        var draft = new Smc606StepRecipeDto(
            RecipeSeqId: recipeSeqId,
            ExpectedCrc32: 0u,
            TriggerMode: triggerMode,
            MuteYUm: MmToUm(sheetThicknessMm + calib.DefaultMuteOffsetMm),
            PinchPointYUm: MmToUm(sheetThicknessMm),
            PinchPauseEnable: pinchPauseEnable,
            BackgaugeRetractXUm: MmToUm(backgaugeRetractXMm),
            PressSpeedUmS: pressSpeedUmS,
            DwellMs: dwellMs,
            DecompDistUm: Math.Max(0, MmToUm(calib.DecompressionDistanceMm)),
            DecompSpeedUmS: Math.Max(1, MmToUm(calib.DecompressionSpeedMmS)),
            ReturnYUm: MmToUm(sheetThicknessMm + Math.Max(0.0, step.OpeningMm)),
            TorqueLimitPermille: torquePermille,
            SheetThicknessUm: MmToUm(sheetThicknessMm),
            DieVOpeningUm: Math.Max(1, MmToUm(die.VOpeningMm)),
            SlotTargetPosUm: slotsUm);

        return draft with { ExpectedCrc32 = ComputeRecipeCrc32(draft) };
    }

    public static int[] PackRecipeDintsWithoutCrc(Smc606StepRecipeDto recipe, uint optionFlags = 0u)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var dints = new int[PackedDintCountWithoutCrc];
        dints[0] = checked((int)recipe.RecipeSeqId);
        dints[1] = (int)recipe.TriggerMode;
        dints[2] = recipe.MuteYUm;
        dints[3] = recipe.PinchPointYUm;
        dints[4] = recipe.PinchPauseEnable ? 1 : 0;
        dints[5] = recipe.BackgaugeRetractXUm;
        dints[6] = recipe.PressSpeedUmS;
        dints[7] = recipe.DwellMs;
        dints[8] = recipe.DecompDistUm;
        dints[9] = recipe.DecompSpeedUmS;
        dints[10] = recipe.ReturnYUm;
        dints[11] = recipe.TorqueLimitPermille;
        dints[12] = recipe.SheetThicknessUm;
        dints[13] = recipe.DieVOpeningUm;
        dints[14] = unchecked((int)optionFlags);
        for (int i = 0; i < Smc606RegisterMap.SlotCount; i++)
            dints[15 + i] = recipe.SlotTargetPosUm[i];
        return dints;
    }

    public static uint ComputeRecipeCrc32(Smc606StepRecipeDto recipe, uint optionFlags = 0u)
        => MachineKinematicsCalculator.ComputeStagingCrc32(PackRecipeDintsWithoutCrc(recipe, optionFlags));

    private static int[] BuildSlotTargets(
        MachineDriveConfigDto drive, BendStepDto step, double targetY1Mm, double targetY2Mm,
        double targetCrownMm, IReadOnlyDictionary<string, int>? extTargetsUm)
    {
        var slots = new int[Smc606RegisterMap.SlotCount];
        slots[Smc606RegisterMap.SlotIndexY1] = MmToUm(targetY1Mm);
        if (drive.Axes[1].Enabled) slots[Smc606RegisterMap.SlotIndexY2] = MmToUm(targetY2Mm);
        if (drive.Axes[2].Enabled) slots[Smc606RegisterMap.SlotIndexX] = MmToUm(step.BackgaugeXMm);
        if (drive.Axes[3].Enabled) slots[Smc606RegisterMap.SlotIndexR] = MmToUm(step.BackgaugeRMm);
        if (drive.Axes[4].Enabled) slots[Smc606RegisterMap.SlotIndexZ1] = MmToUm(step.FingerZ1Mm);
        if (drive.Axes[5].Enabled) slots[Smc606RegisterMap.SlotIndexZ2] = MmToUm(step.FingerZ2Mm);
        if (drive.Axes[6].Enabled) slots[Smc606RegisterMap.SlotIndexCrown] = MmToUm(targetCrownMm);

        if (extTargetsUm is not null)
        {
            foreach (var (axisId, um) in extTargetsUm)
            {
                if (!Smc606RegisterMap.TryGetSlotIndex(axisId, out int idx))
                    throw new ArgumentException($"Unknown expansion axis slot '{axisId}'.", nameof(extTargetsUm));
                slots[idx] = um;
            }
        }
        return slots;
    }

    private static void ValidateSoftLimits(
        MachineDriveConfigDto drive, MachineCalibrationLimitsDto calib, int[] slotsUm)
    {
        for (int i = 0; i < drive.Axes.Count; i++)
        {
            if (!drive.Axes[i].Enabled) continue;
            var cal = calib.AxisCalibrations[i];
            double posMm = slotsUm[i] / 1000.0;
            if (posMm < cal.SoftLimitMinMm - 1e-6 || posMm > cal.SoftLimitMaxMm + 1e-6)
                throw new InvalidOperationException(
                    $"Axis '{drive.Axes[i].AxisId}' target {posMm:F3} mm violates [{cal.SoftLimitMinMm:F3}, {cal.SoftLimitMaxMm:F3}].");
        }
    }

    private static double ExtractForceKn(ForceAdvisoryDto? advisory)
        => advisory?.ForceN is { } fn && fn > 0.0 ? fn / 1000.0
        : advisory?.ForceTon is { } ft && ft > 0.0 ? ft * GravityKnPerTon : 0.0;

    private static double ComputeLoadPercent(
        double forceKn, bool dual, MachineDriveConfigDto drive, IReadOnlyList<DerivedAxisKinematicsDto> derived)
    {
        if (forceKn <= 0.0) return 0.0;
        double peakSingleTon = derived[0].SingleScrewPeakTonnageTon;
        double ratedSingleTon = peakSingleTon / (drive.ServoMaxPeakTorquePercent / 100.0);
        double ratedTotalTon = ratedSingleTon * (dual ? 2.0 : 1.0);
        return ratedTotalTon > 0.0 ? ((forceKn / GravityKnPerTon) / ratedTotalTon) * 100.0 : 0.0;
    }

    private static int MmToUm(double mm)
        => (int)Math.Clamp(Math.Round(mm * 1000.0, MidpointRounding.AwayFromZero), int.MinValue, int.MaxValue);
}
