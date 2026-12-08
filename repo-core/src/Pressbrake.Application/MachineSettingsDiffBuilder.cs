using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Application;

public static class MachineSettingsDiffBuilder
{
    private static readonly JsonSerializerOptions CmdJson =
        new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };

    private sealed record DriveEnvelopePayload(long? ExpectedRevision = null, MachineDriveConfigDto? Drive = null);
    private sealed record CalibEnvelopePayload(
        long? ExpectedRevision = null, MachineCalibrationLimitsDto? Calib = null, MachineCalibrationLimitsDto? Calibration = null);

    public static IReadOnlyList<MachineSettingsDiffItemDto> BuildDriveDiffs(MachineDriveConfigDto b, MachineDriveConfigDto a)
    {
        const ActivationImpactKind r = ActivationImpactKind.RehomeRequired;
        var d = new List<MachineSettingsDiffItemDto>();
        AddVal(d, "RamTopology", b.RamTopology, a.RamTopology, r);
        AddNum(d, "BendingLengthMm", b.BendingLengthMm, a.BendingLengthMm, r);
        AddNum(d, "ScrewCenterDistanceMm", b.ScrewCenterDistanceMm, a.ScrewCenterDistanceMm, r);
        AddNum(d, "ScaleCenterDistanceMm", b.ScaleCenterDistanceMm, a.ScaleCenterDistanceMm, r);
        AddNum(d, "MaxDaylightMm", b.MaxDaylightMm, a.MaxDaylightMm, r);
        AddNum(d, "MaxStrokeMm", b.MaxStrokeMm, a.MaxStrokeMm, r);
        AddVal(d, "YFeedbackMode", b.YFeedbackMode, a.YFeedbackMode, r);
        AddNum(d, "YScaleResolutionUm", b.YScaleResolutionUm, a.YScaleResolutionUm, r);
        AddVal(d, "ServoFeedbackPulsesPerRev", b.ServoFeedbackPulsesPerRev, a.ServoFeedbackPulsesPerRev, r);
        AddVal(d, "AopdLaserGuardInstalled", b.AopdLaserGuardInstalled, a.AopdLaserGuardInstalled, r);
        AddVal(d, "ForceTier", b.ForceTier, a.ForceTier, r);
        AddVal(d, "DualTorqueDoPin", b.DualTorqueDoPin, a.DualTorqueDoPin, r);
        AddVal(d, "Rs485BaudRate", b.Rs485BaudRate, a.Rs485BaudRate, r);
        AddVal(d, "Rs485Y1SlaveId", b.Rs485Y1SlaveId, a.Rs485Y1SlaveId, r);
        AddVal(d, "Rs485Y2SlaveId", b.Rs485Y2SlaveId, a.Rs485Y2SlaveId, r);
        AddNum(d, "AnalogFullScalePercent", b.AnalogFullScalePercent, a.AnalogFullScalePercent, r);
        AddVal(d, "ServoRatedRpm", b.ServoRatedRpm, a.ServoRatedRpm, r);
        AddVal(d, "ServoMaxRpm", b.ServoMaxRpm, a.ServoMaxRpm, r);
        AddNum(d, "ServoRatedTorqueNm", b.ServoRatedTorqueNm, a.ServoRatedTorqueNm, r);
        AddVal(d, "ServoMaxPeakTorquePercent", b.ServoMaxPeakTorquePercent, a.ServoMaxPeakTorquePercent, r);
        AddVal(d, "BrakeReleaseDelayMs", b.BrakeReleaseDelayMs, a.BrakeReleaseDelayMs, r);
        AddVal(d, "BrakeEngageDelayMs", b.BrakeEngageDelayMs, a.BrakeEngageDelayMs, r);
        for (int i = 0; i < Math.Min(b.Axes.Count, a.Axes.Count); i++)
        {
            var x = b.Axes[i]; var y = a.Axes[i]; string p = $"Axes[{y.AxisId}]";
            AddVal(d, $"{p}.Enabled", x.Enabled, y.Enabled, r); AddVal(d, $"{p}.Channel", x.Channel, y.Channel, r);
            AddVal(d, $"{p}.PulseMode", x.PulseMode, y.PulseMode, r); AddVal(d, $"{p}.MotorPulsesPerRev", x.MotorPulsesPerRev, y.MotorPulsesPerRev, r);
            AddVal(d, $"{p}.GearboxNum", x.GearboxNum, y.GearboxNum, r); AddVal(d, $"{p}.GearboxDenom", x.GearboxDenom, y.GearboxDenom, r);
            AddVal(d, $"{p}.PulleyTeethMotor", x.PulleyTeethMotor, y.PulleyTeethMotor, r); AddVal(d, $"{p}.PulleyTeethScrew", x.PulleyTeethScrew, y.PulleyTeethScrew, r);
            AddVal(d, $"{p}.ScrewLeadUm", x.ScrewLeadUm, y.ScrewLeadUm, r); AddVal(d, $"{p}.InvertPulseDir", x.InvertPulseDir, y.InvertPulseDir, r);
            AddVal(d, $"{p}.InvertEncoderDir", x.InvertEncoderDir, y.InvertEncoderDir, r); AddVal(d, $"{p}.HomingMethod", x.HomingMethod, y.HomingMethod, r);
            AddVal(d, $"{p}.SpecialIoLowActiveMask", x.SpecialIoLowActiveMask, y.SpecialIoLowActiveMask, r);
        }
        return d.AsReadOnly();
    }

    public static IReadOnlyList<MachineSettingsDiffItemDto> BuildCalibDiffs(MachineCalibrationLimitsDto b, MachineCalibrationLimitsDto a)
    {
        const ActivationImpactKind h = ActivationImpactKind.HotApplyStopped;
        var d = new List<MachineSettingsDiffItemDto>();
        AddNum(d, "NoScaleComplianceMmPerTon", b.NoScaleComplianceMmPerTon, a.NoScaleComplianceMmPerTon, h);
        AddNum(d, "MaxCompensationCapMm", b.MaxCompensationCapMm, a.MaxCompensationCapMm, h);
        AddNum(d, "MaxMotorToScaleSlipMm", b.MaxMotorToScaleSlipMm, a.MaxMotorToScaleSlipMm, h);
        AddNum(d, "FastApproachSpeedMmS", b.FastApproachSpeedMmS, a.FastApproachSpeedMmS, h);
        AddNum(d, "DefaultMuteOffsetMm", b.DefaultMuteOffsetMm, a.DefaultMuteOffsetMm, h);
        AddNum(d, "MaxWorkingSpeedMmS", b.MaxWorkingSpeedMmS, a.MaxWorkingSpeedMmS, h);
        AddNum(d, "DecompressionDistanceMm", b.DecompressionDistanceMm, a.DecompressionDistanceMm, h);
        AddNum(d, "DecompressionSpeedMmS", b.DecompressionSpeedMmS, a.DecompressionSpeedMmS, h);
        AddNum(d, "FastReturnSpeedMmS", b.FastReturnSpeedMmS, a.FastReturnSpeedMmS, h);
        AddNum(d, "RamAccMmS2", b.RamAccMmS2, a.RamAccMmS2, h); AddNum(d, "RamDecMmS2", b.RamDecMmS2, a.RamDecMmS2, h);
        AddNum(d, "EStopDecMmS2", b.EStopDecMmS2, a.EStopDecMmS2, h); AddVal(d, "SCurveJerkMs", b.SCurveJerkMs, a.SCurveJerkMs, h);
        AddNum(d, "DrivetrainEfficiency", b.DrivetrainEfficiency, a.DrivetrainEfficiency, h);
        AddNum(d, "MaxMachineTonnageTon", b.MaxMachineTonnageTon, a.MaxMachineTonnageTon, h);
        AddNum(d, "MaxSingleScrewTonnageTon", b.MaxSingleScrewTonnageTon, a.MaxSingleScrewTonnageTon, h);
        AddVal(d, "HighLoadDwellThresholdPct", b.HighLoadDwellThresholdPct, a.HighLoadDwellThresholdPct, h);
        AddNum(d, "MaxHighLoadDwellSec", b.MaxHighLoadDwellSec, a.MaxHighLoadDwellSec, h);
        AddNum(d, "CrowningGainMmPerTonPerM", b.CrowningGainMmPerTonPerM, a.CrowningGainMmPerTonPerM, h);
        AddNum(d, "InPositionWindowMm", b.InPositionWindowMm, a.InPositionWindowMm, h);
        AddNum(d, "MaxAllowedTiltMm", b.MaxAllowedTiltMm, a.MaxAllowedTiltMm, h);
        AddNum(d, "DynamicSkewWarningMm", b.DynamicSkewWarningMm, a.DynamicSkewWarningMm, h);
        AddNum(d, "CriticalSkewTripMm", b.CriticalSkewTripMm, a.CriticalSkewTripMm, h);
        AddVal(d, "AutoLubeWipeEveryStrokes", b.AutoLubeWipeEveryStrokes, a.AutoLubeWipeEveryStrokes, h);
        for (int i = 0; i < Math.Min(b.AxisCalibrations.Count, a.AxisCalibrations.Count); i++)
        {
            var x = b.AxisCalibrations[i]; var y = a.AxisCalibrations[i]; string p = $"AxisCalibrations[{y.AxisId}]";
            AddNum(d, $"{p}.ReferencePositionMm", x.ReferencePositionMm, y.ReferencePositionMm, ActivationImpactKind.RehomeRequired);
            AddNum(d, $"{p}.BacklashCompMm", x.BacklashCompMm, y.BacklashCompMm, h);
            AddNum(d, $"{p}.SoftLimitMinMm", x.SoftLimitMinMm, y.SoftLimitMinMm, h);
            AddNum(d, $"{p}.SoftLimitMaxMm", x.SoftLimitMaxMm, y.SoftLimitMaxMm, h);
        }
        return d.AsReadOnly();
    }

    public static IReadOnlyList<string> BuildActiveAxes(MachineDriveConfigDto drive)
    {
        var list = new List<string>(6) { "Y1" };
        if (drive.RamTopology == RamTopologyKind.DualScrewY1Y2) list.Add("Y2");
        foreach (var ax in drive.Axes)
            if (ax.Enabled && ax.AxisId is "X" or "R" or "Z1" or "Z2") list.Add(ax.AxisId);
        return list.AsReadOnly();
    }

    public static bool HasTopologyOrAxisEnableChange(MachineDriveConfigDto b, MachineDriveConfigDto a)
    {
        if (b.RamTopology != a.RamTopology || b.Axes.Count != a.Axes.Count) return true;
        for (int i = 0; i < b.Axes.Count; i++) if (b.Axes[i].Enabled != a.Axes[i].Enabled) return true;
        return false;
    }

    public static MachineDriveConfigDto AdaptDriveForProfile(MachineDriveConfigDto cur, MachineProfileKind nextKind)
    {
        var axes = cur.Axes.ToArray();
        if (nextKind == MachineProfileKind.SingleY)
        {
            axes[1] = axes[1] with { Enabled = false, Channel = AxisChannelKind.Unassigned };
            return cur with { Revision = cur.Revision + 1, RamTopology = RamTopologyKind.SingleScrewY, Axes = axes };
        }
        int nonCrownCount = 2 + axes.Skip(2).Take(4).Count(a => a.Enabled);
        if (axes[6].Enabled && axes[6].Channel is >= AxisChannelKind.Db25Axis0 and <= AxisChannelKind.Db25Axis5
            && (nonCrownCount == 6 || axes[6].Channel == AxisChannelKind.Db25Axis1))
            axes[6] = axes[6] with { Channel = AxisChannelKind.CanOpenNode };

        int holder = Array.FindIndex(axes, a => a.AxisId != "Y2" && a.Enabled && a.Channel == AxisChannelKind.Db25Axis1);
        if (holder >= 0)
        {
            var used = axes.Where((a, i) => i != 1 && a.Enabled).Select(a => a.Channel).ToHashSet();
            var free = Enumerable.Range((int)AxisChannelKind.Db25Axis0, 6).Select(v => (AxisChannelKind)v).First(ch => !used.Contains(ch));
            axes[holder] = axes[holder] with { Channel = free };
        }
        axes[1] = axes[1] with { Enabled = true, Channel = AxisChannelKind.Db25Axis1 };
        double screwDist = cur.ScrewCenterDistanceMm is >= 300.0 and <= 6500.0 ? cur.ScrewCenterDistanceMm : 2150.0;
        double scaleDist = cur.ScaleCenterDistanceMm is >= 300.0 and <= 6500.0 ? cur.ScaleCenterDistanceMm : 2050.0;
        int y2Slave = cur.Rs485Y2SlaveId is >= 1 and <= 247 && cur.Rs485Y2SlaveId != cur.Rs485Y1SlaveId
            ? cur.Rs485Y2SlaveId : (cur.Rs485Y1SlaveId == 2 ? 1 : 2);
        return cur with
        {
            Revision = cur.Revision + 1, RamTopology = RamTopologyKind.DualScrewY1Y2,
            ScrewCenterDistanceMm = screwDist, ScaleCenterDistanceMm = scaleDist, Rs485Y2SlaveId = y2Slave, Axes = axes
        };
    }

    public static bool TryParseDrivePayload(string? json, out long expectedRev, [NotNullWhen(true)] out MachineDriveConfigDto? drive)
    {
        expectedRev = 0; drive = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
            if (doc.RootElement.TryGetProperty("drive", out _) || doc.RootElement.TryGetProperty("Drive", out _))
            {
                var w = JsonSerializer.Deserialize<DriveEnvelopePayload>(json, CmdJson);
                if (w?.Drive is null) return false;
                drive = w.Drive; expectedRev = w.ExpectedRevision ?? w.Drive.Revision; return true;
            }
            drive = JsonSerializer.Deserialize<MachineDriveConfigDto>(json, CmdJson);
            if (drive is null) return false;
            expectedRev = drive.Revision; return true;
        }
        catch { return false; }
    }

    public static bool TryParseCalibPayload(string? json, out long expectedRev, [NotNullWhen(true)] out MachineCalibrationLimitsDto? calib)
    {
        expectedRev = 0; calib = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
            if (doc.RootElement.TryGetProperty("calib", out _) || doc.RootElement.TryGetProperty("Calib", out _)
                || doc.RootElement.TryGetProperty("calibration", out _) || doc.RootElement.TryGetProperty("Calibration", out _))
            {
                var w = JsonSerializer.Deserialize<CalibEnvelopePayload>(json, CmdJson);
                var c = w?.Calib ?? w?.Calibration;
                if (c is null) return false;
                calib = c; expectedRev = w!.ExpectedRevision ?? c.Revision; return true;
            }
            calib = JsonSerializer.Deserialize<MachineCalibrationLimitsDto>(json, CmdJson);
            if (calib is null) return false;
            expectedRev = calib.Revision; return true;
        }
        catch { return false; }
    }

    private static void AddVal<T>(List<MachineSettingsDiffItemDto> d, string p, T b, T a, ActivationImpactKind imp)
    { if (!EqualityComparer<T>.Default.Equals(b, a)) d.Add(new(p, b?.ToString() ?? "null", a?.ToString() ?? "null", imp)); }

    private static void AddNum(List<MachineSettingsDiffItemDto> d, string p, double b, double a, ActivationImpactKind imp)
    { if (b != a) d.Add(new(p, b.ToString("G", CultureInfo.InvariantCulture), a.ToString("G", CultureInfo.InvariantCulture), imp)); }
}
