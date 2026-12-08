using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Application;

public static class MachineSettingsValidator
{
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

        IReadOnlyList<string>? canon = drive.Axes.Count == MachineSettingsDefaults.CanonicalAxisIds.Count
            ? MachineSettingsDefaults.CanonicalAxisIds
            : drive.Axes.Count == Smc606RegisterMap.SlotCount
                ? Smc606RegisterMap.CanonicalSlotIds
                : null;
        if (canon is null || calib.AxisCalibrations.Count != canon.Count)
            return "INVALID_AXIS_CONFIGURATION";

        for (int i = 0; i < canon.Count; i++)
        {
            if (drive.Axes[i] is null || calib.AxisCalibrations[i] is null
                || !string.Equals(drive.Axes[i].AxisId, canon[i], StringComparison.Ordinal)
                || !string.Equals(calib.AxisCalibrations[i].AxisId, canon[i], StringComparison.Ordinal))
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

        if (ValidateAxisChannels(drive, dual) is { } chErr) return chErr;
        if (ValidateDriveNumerics(drive, dual) is { } dErr) return dErr;
        if (ValidateCalibAndAxisNumerics(drive, calib) is { } cErr) return cErr;

        derivedAxes = MachineSettingsDefaults.ComputeDerivedAxes(drive, calib);
        double maxRapidMmS = Math.Max(calib.FastApproachSpeedMmS, calib.FastReturnSpeedMmS);
        for (int i = 0; i < derivedAxes.Count; i++)
        {
            bool isPulseChannel = drive.Axes[i].Channel is (>= AxisChannelKind.Db25Axis0 and <= AxisChannelKind.Db25Axis5)
                or AxisChannelKind.EtherCatEm02DpCh0;
            if (drive.Axes[i].Enabled && isPulseChannel
                && (derivedAxes[i].ExceedsSafePulseFreq
                    || maxRapidMmS * derivedAxes[i].PulsesPerMm > MachineKinematicsCalculator.MaxSafePulseFrequencyHz))
                return "SMC606_PULSE_FREQ_EXCEEDS_1_8MHZ";
        }
        return null;
    }

    private static string? ValidateAxisChannels(MachineDriveConfigDto drive, bool dual)
    {
        var usedSinglePorts = new HashSet<AxisChannelKind>();
        int baseEnabled = 0;
        for (int i = 0; i < drive.Axes.Count; i++)
        {
            var ax = drive.Axes[i];
            if (!Enum.IsDefined(ax.Channel)) return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";
            if (!Enum.IsDefined(ax.PulseMode) || !Enum.IsDefined(ax.HomingMethod)) return "INVALID_AXIS_CONFIGURATION";
            if (!ax.Enabled) continue;

            if (i < 7) baseEnabled++;
            if (ax.Channel == AxisChannelKind.Unassigned) return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";
            bool isMultiNode = ax.Channel is AxisChannelKind.EtherCatCoe or AxisChannelKind.CanOpenNode;
            if (!isMultiNode && !usedSinglePorts.Add(ax.Channel)) return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";
            if (!IsChannelAllowedForSlot(i, ax.Channel)) return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";
        }
        if (dual && baseEnabled == 7 && drive.Axes[6].Channel is not (
            AxisChannelKind.EtherCatEm02DpCh0 or AxisChannelKind.CanOpenNode
            or AxisChannelKind.Rs485Actuator or AxisChannelKind.EtherCatCoe))
            return "INVALID_OR_DUPLICATE_AXIS_CHANNEL";
        return null;
    }

    private static bool IsChannelAllowedForSlot(int slotIndex, AxisChannelKind ch) => slotIndex switch
    {
        >= 0 and <= 5 => ch is >= AxisChannelKind.Db25Axis0 and <= AxisChannelKind.Db25Axis5,
        6 => ch is (>= AxisChannelKind.Db25Axis0 and <= AxisChannelKind.Db25Axis5)
            or AxisChannelKind.EtherCatEm02DpCh0 or AxisChannelKind.CanOpenNode
            or AxisChannelKind.Rs485Actuator or AxisChannelKind.EtherCatCoe,
        >= 7 and <= 12 => ch == AxisChannelKind.EtherCatCoe,
        >= 13 and <= 15 => ch is AxisChannelKind.EtherCatCoe or AxisChannelKind.CanOpenNode,
        _ => false
    };

    private static string? ValidateDriveNumerics(MachineDriveConfigDto drive, bool dual)
    {
        if (drive.DualTorqueDoPin is { } pin && pin is < 0 or > 15)
            return "INVALID_FORCE_BUS_CONFIG";
        if (drive.ForceTier == ForceControlTierKind.Tier2Rs485Modbus
            && (drive.Rs485BaudRate is < 9600 or > 115200
                || drive.Rs485Y1SlaveId is < 1 or > 247
                || (dual && (drive.Rs485Y2SlaveId is < 1 or > 247 || drive.Rs485Y1SlaveId == drive.Rs485Y2SlaveId))))
            return "INVALID_FORCE_BUS_CONFIG";
        if (drive.ForceTier == ForceControlTierKind.Tier3AnalogEm06Ax
            && drive.AnalogFullScalePercent is < 100.0 or > 300.0)
            return "INVALID_FORCE_BUS_CONFIG";
        if (drive.ServoRatedRpm is < 500 or > 6000 || drive.ServoMaxRpm is < 500 or > 6000
            || drive.ServoMaxRpm < drive.ServoRatedRpm
            || drive.ServoRatedTorqueNm is < 0.1 or > 500.0
            || drive.ServoMaxPeakTorquePercent is < 100 or > 350)
            return "INVALID_SERVO_PARAMETERS";
        if (drive.BrakeReleaseDelayMs is < 20 or > 1000 || drive.BrakeEngageDelayMs is < 20 or > 1000)
            return "INVALID_BRAKE_DELAYS";
        if (drive.ServoFeedbackPulsesPerRev is < 200 or > 16_777_216
            || (drive.YFeedbackMode == YFeedbackModeKind.WithLinearScale
                && drive.YScaleResolutionUm is not (0.5 or 1.0 or 5.0 or 10.0)))
            return "INVALID_FEEDBACK_CONFIG";
        return null;
    }

    private static string? ValidateCalibAndAxisNumerics(MachineDriveConfigDto drive, MachineCalibrationLimitsDto calib)
    {
        if (calib.NoScaleComplianceMmPerTon is < 0.0 or > 0.250
            || calib.MaxCompensationCapMm is < 0.10 or > 5.00
            || calib.MaxMotorToScaleSlipMm is < 0.20 or > 5.00)
            return "INVALID_COMPENSATION_LIMITS";
        if (calib.FastApproachSpeedMmS is < 5.0 or > 250.0
            || calib.FastReturnSpeedMmS is < 5.0 or > 250.0
            || calib.DefaultMuteOffsetMm is < 1.5 or > 25.0
            || calib.DecompressionDistanceMm is < 0.05 or > 5.00
            || calib.DecompressionSpeedMmS is < 0.5 or > 15.0)
            return "INVALID_SPEED_LIMITS";
        if (calib.RamAccMmS2 is < 50.0 or > 5000.0
            || calib.RamDecMmS2 is < 50.0 or > 5000.0
            || calib.EStopDecMmS2 is < 50.0 or > 5000.0
            || calib.EStopDecMmS2 < calib.RamDecMmS2)
            return "INVALID_ACCEL_LIMITS";
        if (calib.DrivetrainEfficiency is < 0.50 or > 0.98)
            return "INVALID_DRIVETRAIN_EFFICIENCY";
        if (calib.MaxMachineTonnageTon is < 1.0 or > 500.0
            || calib.MaxSingleScrewTonnageTon is < 1.0 or > 300.0
            || calib.HighLoadDwellThresholdPct is < 100 or > 250
            || calib.MaxHighLoadDwellSec is < 0.10 or > 5.00
            || calib.CrowningGainMmPerTonPerM is < 0.0 or > 0.500)
            return "INVALID_TONNAGE_DWELL_LIMITS";
        if (calib.InPositionWindowMm is < 0.002 or > 0.100
            || calib.MaxAllowedTiltMm is < 0.0 or > 5.00
            || (calib.AutoLubeWipeEveryStrokes != 0 && calib.AutoLubeWipeEveryStrokes is < 50 or > 5000))
            return "INVALID_SYNC_LUBE_LIMITS";

        for (int i = 0; i < drive.Axes.Count; i++)
        {
            var ax = drive.Axes[i]; var ca = calib.AxisCalibrations[i];
            if (ax.SpecialIoLowActiveMask is < 0 or > 0xFF)
                return "INVALID_SPECIAL_IO_MASK";
            if (ax.MotorPulsesPerRev is < 200 or > 16_777_216
                || ax.GearboxNum is < 1 or > 10_000 || ax.GearboxDenom is < 1 or > 10_000
                || ax.PulleyTeethMotor is < 8 or > 500 || ax.PulleyTeethScrew is < 8 or > 500
                || ax.ScrewLeadUm is < 500 or > 200_000)
                return "INVALID_AXIS_DRIVETRAIN";
            if (ca.BacklashCompMm is < 0.0 or > 2.000
                || !(ca.ReferencePositionMm is >= -10_000.0 and <= 10_000.0)
                || !(ca.SoftLimitMinMm is >= -10_000.0 and <= 10_000.0)
                || !(ca.SoftLimitMaxMm is >= -10_000.0 and <= 10_000.0)
                || ca.SoftLimitMinMm >= ca.SoftLimitMaxMm)
                return "INVALID_AXIS_CALIBRATION";
        }
        return null;
    }
}
