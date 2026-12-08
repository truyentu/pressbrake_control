using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Application;

public static class MachineSettingsDefaults
{
    public const int MaxStagingRegisters = Smc606RegisterMap.ConfigPayloadMaxDints;

    public static IReadOnlyList<string> CanonicalAxisIds { get; } =
        ["Y1", "Y2", "X", "R", "Z1", "Z2", "CROWN"];

    public static MachineDriveConfigDto CreateDefaultDrive(
        RamTopologyKind topology = RamTopologyKind.DualScrewY1Y2)
    {
        bool dual = topology == RamTopologyKind.DualScrewY1Y2;
        AxisDrivetrainConfigDto[] axes =
        [
            MakeAxis("Y1", true, AxisChannelKind.Db25Axis0, 10000, 5, 1, 24, 48, 16000, false),
            MakeAxis("Y2", dual, dual ? AxisChannelKind.Db25Axis1 : AxisChannelKind.Unassigned, 10000, 5, 1, 24, 48, 16000, false),
            MakeAxis("X", true, dual ? AxisChannelKind.Db25Axis2 : AxisChannelKind.Db25Axis1, 10000, 1, 1, 20, 40, 10000, false),
            MakeAxis("R", true, dual ? AxisChannelKind.Db25Axis3 : AxisChannelKind.Db25Axis2, 10000, 5, 1, 20, 20, 5000, false),
            MakeAxis("Z1", true, dual ? AxisChannelKind.Db25Axis4 : AxisChannelKind.Db25Axis3, 10000, 1, 1, 20, 30, 20000, false),
            MakeAxis("Z2", true, dual ? AxisChannelKind.Db25Axis5 : AxisChannelKind.Db25Axis4, 10000, 1, 1, 20, 30, 20000, true),
            MakeAxis("CROWN", true, dual ? AxisChannelKind.CanOpenNode : AxisChannelKind.Db25Axis5, 4000, 10, 1, 20, 20, 4000, false)
        ];
        return BuildDriveRecord(topology, axes);
    }

    public static MachineDriveConfigDto CreateFiveAxisDrive()
    {
        AxisDrivetrainConfigDto[] axes =
        [
            MakeAxis("Y1", true, AxisChannelKind.Db25Axis0, 10000, 5, 1, 24, 48, 16000, false),
            MakeAxis("Y2", true, AxisChannelKind.Db25Axis1, 10000, 5, 1, 24, 48, 16000, false),
            MakeAxis("X", true, AxisChannelKind.Db25Axis2, 10000, 1, 1, 20, 40, 10000, false),
            MakeAxis("R", true, AxisChannelKind.Db25Axis3, 10000, 5, 1, 20, 20, 5000, false),
            MakeAxis("Z1", false, AxisChannelKind.Unassigned, 10000, 1, 1, 20, 30, 20000, false),
            MakeAxis("Z2", false, AxisChannelKind.Unassigned, 10000, 1, 1, 20, 30, 20000, true),
            MakeAxis("CROWN", true, AxisChannelKind.Db25Axis4, 4000, 10, 1, 20, 20, 4000, false)
        ];
        return BuildDriveRecord(RamTopologyKind.DualScrewY1Y2, axes);
    }

    public static MachineDriveConfigDto CreateExpanded16SlotDrive(
        RamTopologyKind topology = RamTopologyKind.DualScrewY1Y2,
        IReadOnlyCollection<string>? enabledExpansionSlots = null)
    {
        var enabled = enabledExpansionSlots is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(enabledExpansionSlots, StringComparer.Ordinal);
        AxisChannelKind ExtCh(string id) => enabled.Contains(id) ? AxisChannelKind.EtherCatCoe : AxisChannelKind.Unassigned;

        var baseDrive = CreateDefaultDrive(topology);
        var axes = new List<AxisDrivetrainConfigDto>(Smc606RegisterMap.SlotCount);
        axes.AddRange(baseDrive.Axes);
        axes.AddRange(
        [
            MakeAxis("X2", enabled.Contains("X2"), ExtCh("X2"), 10000, 1, 1, 20, 40, 10000, false),
            MakeAxis("R2", enabled.Contains("R2"), ExtCh("R2"), 10000, 5, 1, 20, 20, 5000, false),
            MakeAxis("SF1", enabled.Contains("SF1"), ExtCh("SF1"), 10000, 10, 1, 20, 40, 10000, false),
            MakeAxis("SF2", enabled.Contains("SF2"), ExtCh("SF2"), 10000, 10, 1, 20, 40, 10000, false),
            MakeAxis("Y3", enabled.Contains("Y3"), ExtCh("Y3"), 10000, 5, 1, 24, 48, 16000, false),
            MakeAxis("Y4", enabled.Contains("Y4"), ExtCh("Y4"), 10000, 5, 1, 24, 48, 16000, false),
            MakeAxis("AUX1", enabled.Contains("AUX1"), ExtCh("AUX1"), 10000, 5, 1, 20, 20, 10000, false),
            MakeAxis("AUX2", enabled.Contains("AUX2"), ExtCh("AUX2"), 10000, 5, 1, 20, 20, 10000, false),
            MakeAxis("AUX3", enabled.Contains("AUX3"), ExtCh("AUX3"), 10000, 5, 1, 20, 20, 10000, false)
        ]);
        return baseDrive with { Axes = axes };
    }

    public static MachineCalibrationLimitsDto CreateDefaultCalibration()
    {
        AxisCalibrationItemDto[] calAxes =
        [
            new("Y1", 350.0, 0.0, 5.0, 355.0),
            new("Y2", 350.0, 0.0, 5.0, 355.0),
            new("X", 600.0, 0.020, 10.0, 650.0),
            new("R", 150.0, 0.015, 0.0, 200.0),
            new("Z1", 200.0, 0.030, 50.0, 1200.0),
            new("Z2", 2300.0, 0.030, 1300.0, 2450.0),
            new("CROWN", 0.0, 0.010, 0.0, 5.0)
        ];
        return BuildCalibRecord(calAxes);
    }

    public static MachineCalibrationLimitsDto CreateExpanded16SlotCalibration()
    {
        var baseCal = CreateDefaultCalibration();
        var items = new List<AxisCalibrationItemDto>(Smc606RegisterMap.SlotCount);
        items.AddRange(baseCal.AxisCalibrations);
        items.AddRange(
        [
            new("X2", 600.0, 0.020, 10.0, 650.0),
            new("R2", 150.0, 0.015, 0.0, 200.0),
            new("SF1", 0.0, 0.010, 0.0, 75.0),
            new("SF2", 0.0, 0.010, 0.0, 75.0),
            new("Y3", 350.0, 0.0, 5.0, 355.0),
            new("Y4", 350.0, 0.0, 5.0, 355.0),
            new("AUX1", 0.0, 0.010, 0.0, 500.0),
            new("AUX2", 0.0, 0.010, 0.0, 500.0),
            new("AUX3", 0.0, 0.010, 0.0, 500.0)
        ]);
        return baseCal with { AxisCalibrations = items };
    }

    public static IReadOnlyList<DerivedAxisKinematicsDto> ComputeDerivedAxes(
        MachineDriveConfigDto drive, MachineCalibrationLimitsDto calib)
    {
        var result = new DerivedAxisKinematicsDto[drive.Axes.Count];
        for (int i = 0; i < drive.Axes.Count; i++)
        {
            result[i] = MachineKinematicsCalculator.ComputeAxis(
                drive.Axes[i], drive.ServoMaxRpm, drive.ServoRatedTorqueNm,
                drive.ServoMaxPeakTorquePercent, calib.DrivetrainEfficiency, calib.FastApproachSpeedMmS);
        }
        return Array.AsReadOnly(result);
    }

    public static int[] PackStagingRegisters(
        MachineDriveConfigDto drive, MachineCalibrationLimitsDto calib,
        IReadOnlyList<DerivedAxisKinematicsDto> derivedAxes)
    {
        ArgumentNullException.ThrowIfNull(drive);
        ArgumentNullException.ThrowIfNull(calib);
        ArgumentNullException.ThrowIfNull(derivedAxes);

        var regs = new List<int>(192)
        {
            (int)Math.Clamp(drive.Revision, 1, int.MaxValue),
            (int)Math.Clamp(calib.Revision, 1, int.MaxValue),
            (int)drive.RamTopology,
            (int)drive.YFeedbackMode,
            (int)drive.ForceTier,
            (drive.AopdLaserGuardInstalled ? 1 : 0) | (((drive.DualTorqueDoPin ?? -1) & 0xFF) << 8),
            ScaleInt(drive.BendingLengthMm, 1_000.0), ScaleInt(drive.ScrewCenterDistanceMm, 1_000.0),
            ScaleInt(drive.ScaleCenterDistanceMm, 1_000.0), ScaleInt(drive.MaxDaylightMm, 1_000.0),
            ScaleInt(drive.MaxStrokeMm, 1_000.0), ScaleInt(drive.YScaleResolutionUm, 1_000.0),
            drive.ServoFeedbackPulsesPerRev, drive.Rs485BaudRate, drive.Rs485Y1SlaveId, drive.Rs485Y2SlaveId,
            ScaleInt(drive.AnalogFullScalePercent, 10.0), drive.ServoRatedRpm, drive.ServoMaxRpm,
            ScaleInt(drive.ServoRatedTorqueNm, 1_000.0), drive.ServoMaxPeakTorquePercent,
            (drive.BrakeReleaseDelayMs << 16) | (drive.BrakeEngageDelayMs & 0xFFFF),
            ScaleInt(calib.NoScaleComplianceMmPerTon, 1_000_000.0), ScaleInt(calib.MaxCompensationCapMm, 1_000.0),
            ScaleInt(calib.MaxMotorToScaleSlipMm, 1_000.0), ScaleInt(calib.FastApproachSpeedMmS, 1_000.0),
            ScaleInt(calib.DefaultMuteOffsetMm, 1_000.0), ScaleInt(calib.MaxWorkingSpeedMmS, 1_000.0),
            ScaleInt(calib.DecompressionDistanceMm, 1_000.0), ScaleInt(calib.DecompressionSpeedMmS, 1_000.0),
            ScaleInt(calib.FastReturnSpeedMmS, 1_000.0), ScaleInt(calib.RamAccMmS2, 1_000.0),
            ScaleInt(calib.RamDecMmS2, 1_000.0), ScaleInt(calib.EStopDecMmS2, 1_000.0),
            calib.SCurveJerkMs, ScaleInt(calib.DrivetrainEfficiency, 10_000.0),
            ScaleInt(calib.MaxMachineTonnageTon, 1_000.0), ScaleInt(calib.MaxSingleScrewTonnageTon, 1_000.0),
            calib.HighLoadDwellThresholdPct, ScaleInt(calib.MaxHighLoadDwellSec, 1_000.0),
            ScaleInt(calib.CrowningGainMmPerTonPerM, 1_000_000.0), ScaleInt(calib.InPositionWindowMm, 1_000_000.0),
            ScaleInt(calib.MaxAllowedTiltMm, 1_000.0), ScaleInt(calib.DynamicSkewWarningMm, 1_000.0),
            ScaleInt(calib.CriticalSkewTripMm, 1_000.0), calib.AutoLubeWipeEveryStrokes
        };

        int count = Math.Min(drive.Axes.Count, Math.Min(calib.AxisCalibrations.Count, derivedAxes.Count));
        for (int i = 0; i < count; i++)
        {
            var ax = drive.Axes[i]; var ca = calib.AxisCalibrations[i]; var dv = derivedAxes[i];
            int flags = (ax.Enabled ? 1 : 0) | ((int)ax.Channel << 2) | ((int)ax.PulseMode << 8)
                | ((ax.InvertPulseDir ? 1 : 0) << 12) | ((ax.InvertEncoderDir ? 1 : 0) << 13)
                | ((int)ax.HomingMethod << 14) | ((ax.SpecialIoLowActiveMask & 0xFF) << 16);
            regs.AddRange([
                flags, dv.PlcRatioNumerator, dv.PlcRatioDenominator, ax.ScrewLeadUm, ax.MotorPulsesPerRev,
                ScaleInt(ca.ReferencePositionMm, 1_000.0), ScaleInt(ca.BacklashCompMm, 1_000_000.0),
                ScaleInt(ca.SoftLimitMinMm, 1_000.0), ScaleInt(ca.SoftLimitMaxMm, 1_000.0)
            ]);
        }
        return [.. regs];
    }

    public static Smc606PlcConfigEnvelopeDto BuildPlcEnvelope(
        MachineDriveConfigDto drive, MachineCalibrationLimitsDto calib,
        IReadOnlyList<DerivedAxisKinematicsDto> derivedAxes, bool rehomeRequired)
    {
        int[] regs = PackStagingRegisters(drive, calib, derivedAxes);
        uint crc32 = MachineKinematicsCalculator.ComputeStagingCrc32(regs);
        bool crown = drive.Axes.Any(a => a.AxisId == "CROWN" && a.Enabled);
        long cfgRev = Math.Max(1L, drive.Revision + calib.Revision - 1L);
        return new(cfgRev, crc32, rehomeRequired, drive.RamTopology, drive.YFeedbackMode, crown, calib.CriticalSkewTripMm, regs);
    }

    private static MachineDriveConfigDto BuildDriveRecord(RamTopologyKind topology, IReadOnlyList<AxisDrivetrainConfigDto> axes)
        => new(MachineDriveConfigDto.RequiredSchemaId, 1, topology,
            2500.0, 2150.0, 2050.0, 420.0, 200.0, YFeedbackModeKind.WithLinearScale, 1.0, 10000, false,
            ForceControlTierKind.Tier2Rs485Modbus, null, 115200, 1, 2, 250.0,
            2000, 3000, 19.1, 250, 80, 150, axes);

    private static MachineCalibrationLimitsDto BuildCalibRecord(IReadOnlyList<AxisCalibrationItemDto> calAxes)
        => new(MachineCalibrationLimitsDto.RequiredSchemaId, 1,
            0.014, 2.00, 1.50, 100.0, 4.0, 10.0, 0.60, 4.0, 110.0,
            800.0, 800.0, 2000.0, 60, 0.85, 32.0, 16.0, 130, 1.50,
            0.045, 0.005, 1.50, 0.30, 1.00, 300, calAxes);

    private static AxisDrivetrainConfigDto MakeAxis(
        string id, bool en, AxisChannelKind ch, int ppr, int ng, int dg, int zm, int zs, int leadUm, bool invDir)
        => new(id, en, ch, PulseOutputModeKind.PulseDirMode0, ppr, ng, dg, zm, zs, leadUm, invDir, false, HomingMethodKind.OrgAndEzLatch, 0x0F);

    private static int ScaleInt(double value, double factor)
        => (int)Math.Clamp(Math.Round(value * factor), int.MinValue, int.MaxValue);
}
