using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class MachineSettingsContractsTests
{
    private static readonly JsonSerializerOptions JsonOpts = ContractJson.DefaultOptions;

    private static AxisDrivetrainConfigDto SampleAxis(string id = "Y1", AxisChannelKind ch = AxisChannelKind.Db25Axis0)
        => new(id, true, ch, PulseOutputModeKind.PulseDirMode0, 10000, 5, 1, 30, 60, 10000, false, false,
            HomingMethodKind.OrgAndEzLatch, 0x03);

    private static MachineDriveConfigDto SampleDrive(IReadOnlyList<AxisDrivetrainConfigDto> axes)
        => new(MachineDriveConfigDto.RequiredSchemaId, 3, RamTopologyKind.DualScrewY1Y2,
            1250.0, 1050.0, 1120.0, 380.0, 150.0, YFeedbackModeKind.WithLinearScale, 1.0, 10000, true,
            ForceControlTierKind.Tier2Rs485Modbus, 4, 38400, 1, 2, 100.0, 3000, 4500, 7.5, 300, 120, 80, axes);

    private static AxisCalibrationItemDto SampleAxisCalib(string id = "Y1")
        => new(id, 150.0, 0.02, 0.0, 150.0);

    private static MachineCalibrationLimitsDto SampleCalib(IReadOnlyList<AxisCalibrationItemDto> items)
        => new(MachineCalibrationLimitsDto.RequiredSchemaId, 4, 0.035, 1.2, 0.5, 100.0, 6.0, 10.0,
            1.5, 5.0, 100.0, 600.0, 600.0, 2000.0, 40, 0.88, 40.0, 22.0, 80, 5.0, 0.012, 0.01,
            2.0, 0.25, 0.5, 500, items);

    private static DerivedAxisKinematicsDto SampleDerived(string id = "Y1")
        => new(id, 10.0, 1.0, 10000.0, 10000, 1, 75.0, 1_000_000.0, 20.5, true);

    [Fact]
    public void DriveAndCalibrationDtos_RoundTripIsolateListsAndMatchValueEquality()
    {
        Assert.Equal("MACHINE_DRIVE/1", MachineDriveConfigDto.RequiredSchemaId);
        Assert.Equal("MACHINE_CALIB/1", MachineCalibrationLimitsDto.RequiredSchemaId);

        var axesList = new List<AxisDrivetrainConfigDto>
        {
            SampleAxis("Y1", AxisChannelKind.Db25Axis0),
            SampleAxis("Y2", AxisChannelKind.Db25Axis1)
        };
        var drive1 = SampleDrive(axesList);
        var drive2 = SampleDrive([SampleAxis("Y1", AxisChannelKind.Db25Axis0), SampleAxis("Y2", AxisChannelKind.Db25Axis1)]);
        axesList.Add(SampleAxis("X", AxisChannelKind.Db25Axis2));

        Assert.Equal(2, drive1.Axes.Count);
        Assert.Equal(drive1, drive2);
        Assert.Equal(drive1.GetHashCode(), drive2.GetHashCode());

        var driveBack = JsonSerializer.Deserialize<MachineDriveConfigDto>(JsonSerializer.Serialize(drive1, JsonOpts), JsonOpts);
        Assert.Equal(drive1, driveBack);
        Assert.Equal(drive1.GetHashCode(), driveBack!.GetHashCode());

        var calibList = new List<AxisCalibrationItemDto> { SampleAxisCalib("Y1"), SampleAxisCalib("Y2") };
        var calib1 = SampleCalib(calibList);
        var calib2 = SampleCalib([SampleAxisCalib("Y1"), SampleAxisCalib("Y2")]);
        calibList.Clear();

        Assert.Equal(2, calib1.AxisCalibrations.Count);
        Assert.Equal(calib1, calib2);
        Assert.Equal(calib1.GetHashCode(), calib2.GetHashCode());

        var calibBack = JsonSerializer.Deserialize<MachineCalibrationLimitsDto>(JsonSerializer.Serialize(calib1, JsonOpts), JsonOpts);
        Assert.Equal(calib1, calibBack);
        Assert.Equal(calib1.GetHashCode(), calibBack!.GetHashCode());
    }

    [Fact]
    public void DerivedPreviewPlcSummaryAndBundleDtos_RoundTripIsolateListsAndMatchValueEquality()
    {
        var diffList = new List<MachineSettingsDiffItemDto>
        {
            new("Axes[0].ScrewLeadUm", "10000", "5000", ActivationImpactKind.RehomeRequired)
        };
        var derivedList = new List<DerivedAxisKinematicsDto> { SampleDerived("Y1") };
        var preview1 = new MachineSettingsPreviewDto(
            "DRIVE", 3, ActivationImpactKind.RehomeRequired, diffList, derivedList);
        var preview2 = new MachineSettingsPreviewDto(
            "DRIVE", 3, ActivationImpactKind.RehomeRequired,
            [new MachineSettingsDiffItemDto("Axes[0].ScrewLeadUm", "10000", "5000", ActivationImpactKind.RehomeRequired)],
            [SampleDerived("Y1")]);
        diffList.Clear();
        derivedList.Clear();

        Assert.Single(preview1.Diffs);
        Assert.Single(preview1.DerivedAxes);
        Assert.Equal(preview1, preview2);
        Assert.Equal(preview1.GetHashCode(), preview2.GetHashCode());
        Assert.Equal(preview1, JsonSerializer.Deserialize<MachineSettingsPreviewDto>(JsonSerializer.Serialize(preview1, JsonOpts), JsonOpts));

        var regsList = new List<int> { 10000, 1, 500 };
        var plcEnv1 = new Smc606PlcConfigEnvelopeDto(
            7, 0xCAFEBABEu, true, RamTopologyKind.DualScrewY1Y2, YFeedbackModeKind.WithLinearScale, true, 0.5, regsList);
        var plcEnv2 = new Smc606PlcConfigEnvelopeDto(
            7, 0xCAFEBABEu, true, RamTopologyKind.DualScrewY1Y2, YFeedbackModeKind.WithLinearScale, true, 0.5, [10000, 1, 500]);
        regsList.Add(999);

        Assert.Equal(3, plcEnv1.DintStagingRegisters.Count);
        Assert.Equal(plcEnv1, plcEnv2);
        Assert.Equal(plcEnv1.GetHashCode(), plcEnv2.GetHashCode());
        Assert.Equal(plcEnv1, JsonSerializer.Deserialize<Smc606PlcConfigEnvelopeDto>(JsonSerializer.Serialize(plcEnv1, JsonOpts), JsonOpts));

        var readback = new Smc606PlcConfigReadbackDto(7, 0xCAFEBABEu, false, "VERIFIED_STOPPED");
        Assert.Equal(readback, JsonSerializer.Deserialize<Smc606PlcConfigReadbackDto>(JsonSerializer.Serialize(readback, JsonOpts), JsonOpts));

        var summary = new MachineSettingsSummaryDto(
            3, 4, RamTopologyKind.DualScrewY1Y2, YFeedbackModeKind.WithLinearScale,
            ForceControlTierKind.Tier2Rs485Modbus, 4, true, "PLC_VERIFIED", 0x12345678u, 0x12345678u, false);
        Assert.Equal(summary, JsonSerializer.Deserialize<MachineSettingsSummaryDto>(JsonSerializer.Serialize(summary, JsonOpts), JsonOpts));

        var bundleDerived = new List<DerivedAxisKinematicsDto> { SampleDerived("Y1"), SampleDerived("Y2") };
        var bundle1 = new MachineSettingsBundleDto(
            SampleDrive([SampleAxis("Y1")]), SampleCalib([SampleAxisCalib("Y1")]),
            bundleDerived, "STORED_ONLY", 0xAABBCCDDu, null, true);
        var bundle2 = new MachineSettingsBundleDto(
            SampleDrive([SampleAxis("Y1")]), SampleCalib([SampleAxisCalib("Y1")]),
            [SampleDerived("Y1"), SampleDerived("Y2")], "STORED_ONLY", 0xAABBCCDDu, null, true);
        bundleDerived.Clear();

        Assert.Equal(2, bundle1.DerivedAxes.Count);
        Assert.Equal(bundle1, bundle2);
        Assert.Equal(bundle1.GetHashCode(), bundle2.GetHashCode());
        Assert.Equal(bundle1, JsonSerializer.Deserialize<MachineSettingsBundleDto>(JsonSerializer.Serialize(bundle1, JsonOpts), JsonOpts));
    }

    [Fact]
    public void MachineSettingsEnums_UseStrictStringsAndRejectNumbersOrBogusTokens()
    {
        Assert.Equal(RamTopologyKind.SingleScrewY, default);
        Assert.Equal(YFeedbackModeKind.WithLinearScale, default);
        Assert.Equal(ForceControlTierKind.Tier1DriveFixed, default);
        Assert.Equal(AxisChannelKind.Unassigned, default);
        Assert.Equal(PulseOutputModeKind.PulseDirMode0, default);
        Assert.Equal(HomingMethodKind.OrgAndEzLatch, default);
        Assert.Equal(ActivationImpactKind.HotApplyStopped, default);

        Assert.Equal("\"DualScrewY1Y2\"", JsonSerializer.Serialize(RamTopologyKind.DualScrewY1Y2, JsonOpts));
        Assert.Equal("\"WithoutLinearScaleServoOaOb\"", JsonSerializer.Serialize(YFeedbackModeKind.WithoutLinearScaleServoOaOb, JsonOpts));
        Assert.Equal("\"Tier3AnalogEm06Ax\"", JsonSerializer.Serialize(ForceControlTierKind.Tier3AnalogEm06Ax, JsonOpts));
        Assert.Equal("\"EtherCatEm02DpCh0\"", JsonSerializer.Serialize(AxisChannelKind.EtherCatEm02DpCh0, JsonOpts));
        Assert.Equal("\"CwCcwMode5\"", JsonSerializer.Serialize(PulseOutputModeKind.CwCcwMode5, JsonOpts));
        Assert.Equal("\"OrgSwitchOnly\"", JsonSerializer.Serialize(HomingMethodKind.OrgSwitchOnly, JsonOpts));
        Assert.Equal("\"RehomeRequired\"", JsonSerializer.Serialize(ActivationImpactKind.RehomeRequired, JsonOpts));

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RamTopologyKind>("1", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RamTopologyKind>("\"BOGUS\"", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<YFeedbackModeKind>("0", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ForceControlTierKind>("2", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<AxisChannelKind>("9", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PulseOutputModeKind>("4", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<HomingMethodKind>("1", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ActivationImpactKind>("1", JsonOpts));
    }

    [Fact]
    public void NonFiniteDoublesAndInvalidSchemas_FailClosed()
    {
        var drive = SampleDrive([SampleAxis()]);
        Assert.Throws<ArgumentException>(() => drive with { SchemaId = "MACHINE_DRIVE/99" });
        Assert.Throws<ArgumentOutOfRangeException>(() => drive with { BendingLengthMm = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => drive with { ScrewCenterDistanceMm = double.PositiveInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => drive with { ScaleCenterDistanceMm = double.NegativeInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => drive with { MaxDaylightMm = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => drive with { MaxStrokeMm = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => drive with { YScaleResolutionUm = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => drive with { AnalogFullScalePercent = double.PositiveInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => drive with { ServoRatedTorqueNm = double.NaN });

        var badDriveJson = JsonSerializer.Serialize(drive, JsonOpts).Replace("MACHINE_DRIVE/1", "WRONG", StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => JsonSerializer.Deserialize<MachineDriveConfigDto>(badDriveJson, JsonOpts));

        var item = SampleAxisCalib();
        Assert.Throws<ArgumentOutOfRangeException>(() => item with { ReferencePositionMm = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => item with { BacklashCompMm = double.PositiveInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => item with { SoftLimitMinMm = double.NegativeInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => item with { SoftLimitMaxMm = double.NaN });

        var calib = SampleCalib([item]);
        Assert.Throws<ArgumentException>(() => calib with { SchemaId = "MACHINE_CALIB/2" });
        Assert.Throws<ArgumentOutOfRangeException>(() => calib with { NoScaleComplianceMmPerTon = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => calib with { FastApproachSpeedMmS = double.PositiveInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => calib with { DrivetrainEfficiency = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => calib with { CrowningGainMmPerTonPerM = double.NegativeInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => calib with { CriticalSkewTripMm = double.NaN });

        var badCalibJson = JsonSerializer.Serialize(calib, JsonOpts).Replace("MACHINE_CALIB/1", "WRONG", StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => JsonSerializer.Deserialize<MachineCalibrationLimitsDto>(badCalibJson, JsonOpts));

        var derived = SampleDerived();
        Assert.Throws<ArgumentOutOfRangeException>(() => derived with { PulsesPerMm = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => derived with { PeakPulseFreqAtApproachHz = double.PositiveInfinity });

        var plcEnv = new Smc606PlcConfigEnvelopeDto(
            1, 1u, false, RamTopologyKind.SingleScrewY, YFeedbackModeKind.WithoutLinearScaleServoOaOb, false, 0.5, [1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => plcEnv with { CriticalSkewTripMm = double.NaN });
    }

    [Fact]
    public void ParametersQuitStateDto_SupportsLegacy7ArgAndOptionalMachineSettings8Arg()
    {
        var legacy = new ParametersQuitStateDto("NO_SCHEMA", "Demo", 1000, "A", false, "OPEN", ["PB04"]);
        Assert.Null(legacy.MachineSettings);
        Assert.Equal(legacy, JsonSerializer.Deserialize<ParametersQuitStateDto>(JsonSerializer.Serialize(legacy, JsonOpts), JsonOpts));

        const string v10JsonWithoutMachineSettings =
            "{\"SchemaStatus\":\"NO_SCHEMA\",\"DemoLabel\":\"Demo\",\"DemoTimeoutMs\":1000," +
            "\"DemoModeEnum\":\"A\",\"RestartRequired\":false,\"QuitLifecyclePhase\":\"OPEN\",\"DirtyOwners\":[\"PB04\"]}";
        var fromV10Json = JsonSerializer.Deserialize<ParametersQuitStateDto>(v10JsonWithoutMachineSettings, JsonOpts);
        Assert.Equal(legacy, fromV10Json);

        var summary = new MachineSettingsSummaryDto(
            1, 2, RamTopologyKind.DualScrewY1Y2, YFeedbackModeKind.WithLinearScale,
            ForceControlTierKind.Tier1DriveFixed, 4, true, "STORED_ONLY", 0x11223344u, null, true);
        var withSettings1 = new ParametersQuitStateDto(
            "MACHINE_SETTINGS_READY", "Demo", 1000, "A", false, "OPEN", new List<string> { "PB04" }, summary);
        var withSettings2 = new ParametersQuitStateDto(
            "MACHINE_SETTINGS_READY", "Demo", 1000, "A", false, "OPEN", ["PB04"], summary);

        Assert.Equal(withSettings1, withSettings2);
        Assert.Equal(withSettings1.GetHashCode(), withSettings2.GetHashCode());
        Assert.NotEqual(legacy, withSettings1);
        Assert.Equal(withSettings1, JsonSerializer.Deserialize<ParametersQuitStateDto>(JsonSerializer.Serialize(withSettings1, JsonOpts), JsonOpts));
    }

    [Fact]
    public void ProtocolVersion11_Accepts10And11ClientsWhileServer10Rejects11Client()
    {
        Assert.Equal(new ProtocolVersion(1, 1), ProtocolVersion.Current);
        Assert.Equal("1.3.0", IpcProtocolV1.PackageSemVer);

        var server11Client10 = ProtocolVersion.CheckCompatibility(new ProtocolVersion(1, 1), new ProtocolVersion(1, 0));
        var server11Client11 = ProtocolVersion.CheckCompatibility(new ProtocolVersion(1, 1), new ProtocolVersion(1, 1));
        var server10Client11 = ProtocolVersion.CheckCompatibility(new ProtocolVersion(1, 0), new ProtocolVersion(1, 1));

        Assert.True(server11Client10.IsCompatible);
        Assert.Null(server11Client10.RejectionCode);
        Assert.True(server11Client11.IsCompatible);
        Assert.Null(server11Client11.RejectionCode);
        Assert.False(server10Client11.IsCompatible);
        Assert.Equal(ProtocolVersion.MismatchRejectionCode, server10Client11.RejectionCode);
    }
}
