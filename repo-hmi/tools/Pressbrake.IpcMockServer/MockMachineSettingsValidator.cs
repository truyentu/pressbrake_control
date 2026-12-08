using Pressbrake.Contracts.Dto;

namespace Pressbrake.IpcMockServer;

internal static class MockMachineSettingsValidator
{
    public const double MaxSafePulseFreqHz = 1_800_000.0;
    public const int MaxPlcDintTerm = 2_000_000_000;
    private static readonly string[] CanonAxes = ["Y1", "Y2", "X", "R", "Z1", "Z2", "CROWN"];

    public static string? Validate(
        MachineDriveConfigDto? drive,
        MachineCalibrationLimitsDto? calib,
        out IReadOnlyList<DerivedAxisKinematicsDto> derivedAxes)
    {
        derivedAxes = [];
        if (drive is null || calib is null
            || !Enum.IsDefined(drive.RamTopology)
            || !Enum.IsDefined(drive.YFeedbackMode)
            || !Enum.IsDefined(drive.ForceTier))
            return "INVALID_MACHINE_SETTINGS_PAYLOAD";

        if (drive.Axes.Count != CanonAxes.Length || calib.AxisCalibrations.Count != CanonAxes.Length)
            return "INVALID_AXIS_CONFIGURATION";
        for (int i = 0; i < CanonAxes.Length; i++)
        {
            if (drive.Axes[i] is null || calib.AxisCalibrations[i] is null
                || drive.Axes[i].AxisId != CanonAxes[i]
                || calib.AxisCalibrations[i].AxisId != CanonAxes[i])
                return "INVALID_AXIS_CONFIGURATION";
        }

        bool dual = drive.RamTopology == RamTopologyKind.DualScrewY1Y2;
        if (!drive.Axes[0].Enabled || (dual && !drive.Axes[1].Enabled) || (!dual && drive.Axes[1].Enabled))
            return "INVALID_TOPOLOGY_AXIS_STATE";
        if (drive.MaxStrokeMm is < 50.0 or > 1000.0
            || drive.MaxDaylightMm is < 50.0 or > 1000.0
            || drive.MaxStrokeMm >= drive.MaxDaylightMm)
            return "INVALID_STROKE_DAYLIGHT";
        if (drive.BendingLengthMm is < 300.0 or > 6000.0)
            return "INVALID_BENDING_LENGTH";
        if (dual && drive.ScrewCenterDistanceMm is < 300.0 or > 6500.0)
            return "INVALID_SCREW_CENTER_DISTANCE";
        if (dual && drive.YFeedbackMode == YFeedbackModeKind.WithLinearScale
            && drive.ScaleCenterDistanceMm is < 300.0 or > 6500.0)
            return "INVALID_SCALE_CENTER_DISTANCE";

        if (calib.SCurveJerkMs is < 10 or > 500)
            return "INVALID_SCURVE_JERK";
        if (calib.DynamicSkewWarningMm is < 0.05 or > 2.00
            || calib.CriticalSkewTripMm is < 0.20 or > 5.00
            || calib.CriticalSkewTripMm <= calib.DynamicSkewWarningMm)
            return "INVALID_SKEW_THRESHOLDS";

        if (calib.MaxWorkingSpeedMmS <= 0.0)
            return "INVALID_SPEED_LIMITS";
        if (!drive.AopdLaserGuardInstalled && calib.MaxWorkingSpeedMmS > 10.0)
            return "ISO12622_WORKING_SPEED_EXCEEDS_10MMS_WITHOUT_AOPD";
        if (drive.AopdLaserGuardInstalled && calib.MaxWorkingSpeedMmS > 25.0)
            return "MAX_WORKING_SPEED_EXCEEDS_25MMS";

        var usedChannels = new HashSet<AxisChannelKind>();
        int enabledCount = 0;
        foreach (var ax in drive.Axes)
        {
            if (!Enum.IsDefined(ax.Channel)) return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";
            if (!Enum.IsDefined(ax.PulseMode) || !Enum.IsDefined(ax.HomingMethod))
                return "INVALID_AXIS_CONFIGURATION";
            if (!ax.Enabled) continue;
            enabledCount++;
            if (ax.Channel == AxisChannelKind.Unassigned || !usedChannels.Add(ax.Channel))
                return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";
            if (ax.AxisId != "CROWN" && ax.Channel is < AxisChannelKind.Db25Axis0 or > AxisChannelKind.Db25Axis5)
                return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";
        }
        if (dual && enabledCount == 7 && drive.Axes[6].Channel is not (
            AxisChannelKind.EtherCatEm02DpCh0 or AxisChannelKind.CanOpenNode or AxisChannelKind.Rs485Actuator))
            return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";

        if (ValidateNumerics(drive, calib, dual) is { } nErr) return nErr;

        derivedAxes = ComputeAllDerived(drive, calib);
        double maxRapid = Math.Max(calib.FastApproachSpeedMmS, calib.FastReturnSpeedMmS);
        for (int i = 0; i < derivedAxes.Count; i++)
        {
            if (drive.Axes[i].Enabled && (derivedAxes[i].ExceedsSafePulseFreq
                || maxRapid * derivedAxes[i].PulsesPerMm > MaxSafePulseFreqHz))
                return "SMC606_PULSE_FREQ_EXCEEDS_1_8MHZ";
        }
        return null;
    }

    private static string? ValidateNumerics(
        MachineDriveConfigDto d, MachineCalibrationLimitsDto c, bool dual)
    {
        if (d.DualTorqueDoPin is { } pin && pin is < 0 or > 15) return "INVALID_FORCE_BUS_CONFIG";
        if (d.ForceTier == ForceControlTierKind.Tier2Rs485Modbus
            && (d.Rs485BaudRate is < 9600 or > 115200 || d.Rs485Y1SlaveId is < 1 or > 247
                || (dual && (d.Rs485Y2SlaveId is < 1 or > 247 || d.Rs485Y1SlaveId == d.Rs485Y2SlaveId))))
            return "INVALID_FORCE_BUS_CONFIG";
        if (d.ForceTier == ForceControlTierKind.Tier3AnalogEm06Ax
            && d.AnalogFullScalePercent is < 100.0 or > 300.0)
            return "INVALID_FORCE_BUS_CONFIG";
        if (d.ServoRatedRpm is < 500 or > 6000 || d.ServoMaxRpm is < 500 or > 6000
            || d.ServoMaxRpm < d.ServoRatedRpm || d.ServoRatedTorqueNm is < 0.1 or > 500.0
            || d.ServoMaxPeakTorquePercent is < 100 or > 350)
            return "INVALID_SERVO_PARAMETERS";
        if (d.BrakeReleaseDelayMs is < 20 or > 1000 || d.BrakeEngageDelayMs is < 20 or > 1000)
            return "INVALID_BRAKE_DELAYS";
        if (d.ServoFeedbackPulsesPerRev is < 200 or > 16_777_216
            || (d.YFeedbackMode == YFeedbackModeKind.WithLinearScale
                && d.YScaleResolutionUm is not (0.5 or 1.0 or 5.0 or 10.0)))
            return "INVALID_FEEDBACK_CONFIG";
        if (c.NoScaleComplianceMmPerTon is < 0.0 or > 0.250
            || c.MaxCompensationCapMm is < 0.10 or > 5.00 || c.MaxMotorToScaleSlipMm is < 0.20 or > 5.00)
            return "INVALID_COMPENSATION_LIMITS";
        if (c.FastApproachSpeedMmS is < 5.0 or > 250.0 || c.FastReturnSpeedMmS is < 5.0 or > 250.0
            || c.DefaultMuteOffsetMm is < 1.5 or > 25.0 || c.DecompressionDistanceMm is < 0.05 or > 5.00
            || c.DecompressionSpeedMmS is < 0.5 or > 15.0)
            return "INVALID_SPEED_LIMITS";
        if (c.RamAccMmS2 is < 50.0 or > 5000.0 || c.RamDecMmS2 is < 50.0 or > 5000.0
            || c.EStopDecMmS2 is < 50.0 or > 5000.0 || c.EStopDecMmS2 < c.RamDecMmS2)
            return "INVALID_ACCEL_LIMITS";
        if (c.DrivetrainEfficiency is < 0.50 or > 0.98) return "INVALID_DRIVETRAIN_EFFICIENCY";
        if (c.MaxMachineTonnageTon is < 1.0 or > 500.0 || c.MaxSingleScrewTonnageTon is < 1.0 or > 300.0
            || c.HighLoadDwellThresholdPct is < 100 or > 250 || c.MaxHighLoadDwellSec is < 0.10 or > 5.00
            || c.CrowningGainMmPerTonPerM is < 0.0 or > 0.500)
            return "INVALID_TONNAGE_DWELL_LIMITS";
        if (c.InPositionWindowMm is < 0.002 or > 0.100 || c.MaxAllowedTiltMm is < 0.0 or > 5.00
            || (c.AutoLubeWipeEveryStrokes != 0 && c.AutoLubeWipeEveryStrokes is < 50 or > 5000))
            return "INVALID_SYNC_LUBE_LIMITS";
        for (int i = 0; i < 7; i++)
        {
            var ax = d.Axes[i]; var ca = c.AxisCalibrations[i];
            if (ax.SpecialIoLowActiveMask is < 0 or > 0xFF) return "INVALID_SPECIAL_IO_MASK";
            if (ax.MotorPulsesPerRev is < 200 or > 16_777_216
                || ax.GearboxNum is < 1 or > 10_000 || ax.GearboxDenom is < 1 or > 10_000
                || ax.PulleyTeethMotor is < 8 or > 500 || ax.PulleyTeethScrew is < 8 or > 500
                || ax.ScrewLeadUm is < 500 or > 200_000)
                return "INVALID_AXIS_DRIVETRAIN";
            if (ca.BacklashCompMm is < 0.0 or > 2.000
                || ca.ReferencePositionMm is < -10_000.0 or > 10_000.0
                || ca.SoftLimitMinMm is < -10_000.0 or > 10_000.0
                || ca.SoftLimitMaxMm is < -10_000.0 or > 10_000.0
                || ca.SoftLimitMinMm >= ca.SoftLimitMaxMm)
                return "INVALID_AXIS_CALIBRATION";
        }
        return null;
    }

    public static IReadOnlyList<DerivedAxisKinematicsDto> ComputeAllDerived(
        MachineDriveConfigDto d, MachineCalibrationLimitsDto c) =>
        d.Axes.Select(ax =>
        {
            double iTot = ((double)ax.GearboxNum / ax.GearboxDenom) * ((double)ax.PulleyTeethScrew / ax.PulleyTeethMotor);
            double lead = (ax.ScrewLeadUm / 1000.0) / iTot;
            Int128 rn = (Int128)1000 * ax.MotorPulsesPerRev * ax.GearboxNum * ax.PulleyTeethScrew;
            Int128 rd = (Int128)ax.ScrewLeadUm * ax.GearboxDenom * ax.PulleyTeethMotor, a = rn, b = rd;
            while (b != 0) { Int128 t = b; b = a % b; a = t; }
            Int128 g = a <= 0 ? 1 : a, n = rn / g, dn = rd / g;
            var (plcN, plcD) = BoundToDint(n, dn);
            double ppm = (double)n / (double)dn, freq = c.FastApproachSpeedMmS * ppm;
            double ton = (2.0 * Math.PI * d.ServoRatedTorqueNm * (d.ServoMaxPeakTorquePercent / 100.0)
                * iTot * c.DrivetrainEfficiency) / (ax.ScrewLeadUm * 1e-6) / 9806.65;
            return new DerivedAxisKinematicsDto(
                ax.AxisId, iTot, lead, ppm, plcN, plcD, (d.ServoMaxRpm / 60.0) * lead, freq, ton, freq > MaxSafePulseFreqHz);
        }).ToArray();

    public static (int Num, int Den) BoundToDint(Int128 n, Int128 d)
    {
        if (n <= MaxPlcDintTerm && d <= MaxPlcDintTerm) return ((int)n, (int)d);
        Int128 a = n, b = d, p0 = 0, q0 = 1, p1 = 1, q1 = 0;
        while (b != 0)
        {
            Int128 q = a / b, r = a % b, p2 = q * p1 + p0, q2 = q * q1 + q0;
            if (p2 > MaxPlcDintTerm || q2 > MaxPlcDintTerm)
            {
                Int128 tp = p1 == 0 ? q : (MaxPlcDintTerm - p0) / p1;
                Int128 tq = q1 == 0 ? q : (MaxPlcDintTerm - q0) / q1;
                Int128 t = Int128.Min(tp, tq);
                if (t > 0)
                {
                    Int128 ps = t * p1 + p0, qs = t * q1 + q0;
                    if (p1 == 0 || q1 == 0 || (a - t * b) * q1 < b * qs) { p1 = ps; q1 = qs; }
                }
                break;
            }
            p0 = p1; q0 = q1; p1 = p2; q1 = q2; a = b; b = r;
        }
        return ((int)Int128.Clamp(p1, 1, MaxPlcDintTerm), (int)Int128.Clamp(q1, 1, MaxPlcDintTerm));
    }
}
