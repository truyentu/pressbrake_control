using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class ContractsV11Tests
{
    private static readonly JsonSerializerOptions JsonOpts = ContractJson.DefaultOptions;

    private static FullStateSnapshotDto BuildSnapshot(
        List<string> axes,
        List<string> calcDiag,
        List<BendStepDto> bends,
        List<PartProgramDto> parts,
        List<PunchDto> punches,
        List<DieDto> dies,
        List<MaterialDto> materials,
        List<ActiveMessageDto> messages,
        List<string> dirtyOwners)
    {
        var profile = new MachineProfileDto(
            "M01", MachineProfileKind.DualY1Y2, 2, 12.0, 1250.0, axes, 100.0, 0.0, -1, 100.0, 0.0, -1);
        var auth = new AuthSessionDto("sess-1", UserRole.Setup, false, 600_000, false);
        var force = new ForceAdvisoryDto(
            "UTS_TENSILE_NOMINAL", 104737.5, 209.475, 10.68, 21.36, 12.0, 35.0,
            ForceAdvisoryDto.RequiredBadge, ["FORCE_OK"]);
        var calc = new BendCalculationDto(
            CalculationStatus.CalculatedSim, 90.0, 4.25, 95.75, 95.75, null, force, calcDiag);
        var bend = new BendStepDto(
            1, 90.0, 500.0, 45.0, 10.0, 150.0, 650.0, 25.0, 10.0, 200, -0.5, 0.05, null, null, 1, null, calc);
        bends.Add(bend);
        parts.Add(new PartProgramDto("P-01", "Bracket", 3, "MAT-S235", 3.0, "PU-01", "DI-01", "vi", false, bends));
        punches.Add(new PunchDto("PU-01", "Gooseneck 88", 1, 120.0, 1.0, 88.0, 35.0, true, "CATALOG"));
        dies.Add(new DieDto("DI-01", "V24-88", 1, 24.0, 60.0, 2.5, 88.0, 50.0, true, "CATALOG"));
        materials.Add(new MaterialDto("MAT-S235", "S235JR", 1, 400.0, 210.0, 0.44, false, "DEMO"));
        messages.Add(new ActiveMessageDto(
            "MSG-1", "PB12_INFO_01", "INFO", "CORE", "Sẵn sàng mô phỏng", "Simulation ready", false, true, "2026-11-22T10:00:00Z"));
        var scene = new RenderSceneDto(
            4, [new Polygon2DDto("SHEET", [new Point2DDto(0, 0), new Point2DDto(50, 3)])],
            [new ExtrudedMesh3DDto("DIE", 0, 500, [new Point2DDto(0, 0), new Point2DDto(24, 0)])],
            RenderSceneDto.RequiredCollisionBadge, []);
        var telemetry = new TelemetryFrame(1, 9, 1000, 1002, "VALID_SIM", "Idle", true, [new AxisFeedbackDto("Y1", 100.0, 100.0, "VALID")]);
        var stats = new StatisticsSnapshotDto(1200, 45, 5, 3600000, 90000, 0, false);
        var pq = new ParametersQuitStateDto("NO_SCHEMA", "Demo", 1000, "A", false, "OPEN", dirtyOwners);
        return new FullStateSnapshotDto(
            "M01", 7, "BOOT-1", profile, auth, "vi", "AUTO", false, "P-01",
            parts, punches, dies, materials, messages, scene, telemetry, stats, pq);
    }

    [Fact]
    public void VersionAndProtocolConstants_PreserveWireV10AndExposeSemVer110()
    {
        Assert.Equal(new ProtocolVersion(1, 1), ProtocolVersion.Current);
        Assert.Equal("1.3.0", IpcProtocolV1.PackageSemVer);
        Assert.Equal(new Version(1, 3, 0, 0), typeof(IpcProtocolV1).Assembly.GetName().Version);
        Assert.Equal("/run/pressbrake/core.sock", IpcProtocolV1.DefaultUnixSocketPath);
        Assert.Equal("pressbrake-core-ipc", IpcProtocolV1.DefaultNamedPipeName);
        Assert.Equal(4 * 1024 * 1024, IpcProtocolV1.MaxFrameBytes);
        Assert.Equal(1000, IpcProtocolV1.HeartbeatIntervalMs);
        Assert.Equal(3000, IpcProtocolV1.HeartbeatTimeoutMs);
        Assert.Equal(20, IpcProtocolV1.MovingTelemetryHz);
        Assert.Equal(2, IpcProtocolV1.IdleTelemetryHz);
        Assert.Equal("CORE_DISCONNECTED", IpcProtocolV1.CoreDisconnectedCode);
        Assert.Equal("ACTIVE_HMI_LEASE_HELD", IpcProtocolV1.ActiveLeaseBusyCode);
        Assert.Equal("INVALID_OR_EXPIRED_LEASE", IpcProtocolV1.InvalidLeaseCode);
        Assert.Equal("REVISION_CONFLICT", IpcProtocolV1.RevisionConflictCode);
        Assert.Equal("TOKEN_DIGEST_MISMATCH", IpcProtocolV1.TokenDigestMismatchCode);
        Assert.Equal("AUTH_ROLE_FORBIDDEN", IpcProtocolV1.AuthRoleForbiddenCode);
        Assert.Equal("MACHINE_NOT_STOPPED", IpcProtocolV1.MachineNotStoppedCode);
        Assert.Equal("FIRST_BOOT_PIN_REQUIRED", IpcProtocolV1.FirstBootPinRequiredCode);
        Assert.Equal(8, Smc606ContractConstants.ModbusStationId);
        Assert.Equal(6, Smc606ContractConstants.EncoderChannelCount);
        Assert.Equal(500, Smc606ContractConstants.DefaultWatchdogTimeoutMs);
        Assert.Equal(0.5, Smc606ContractConstants.DefaultMaxY1Y2SkewMm);
    }

    [Fact]
    public void FullStateSnapshot_RoundTripsIsolatesListsAndSupportsStructuralEquality()
    {
        List<string> axes1 = ["Y1", "Y2", "X", "R", "Z1", "Z2"], diag1 = ["DEMO_CALIBRATION"], dirty1 = ["PB04"];
        List<BendStepDto> bends1 = []; List<PartProgramDto> parts1 = []; List<PunchDto> punches1 = [];
        List<DieDto> dies1 = []; List<MaterialDto> mats1 = []; List<ActiveMessageDto> msgs1 = [];
        var snap1 = BuildSnapshot(axes1, diag1, bends1, parts1, punches1, dies1, mats1, msgs1, dirty1);
        var snap2 = BuildSnapshot(["Y1", "Y2", "X", "R", "Z1", "Z2"], ["DEMO_CALIBRATION"], [], [], [], [], [], [], ["PB04"]);

        axes1.Add("MUTATED"); diag1.Add("MUTATED"); bends1.Clear(); parts1.Clear();
        punches1.Clear(); dies1.Clear(); mats1.Clear(); msgs1.Clear(); dirty1.Add("MUTATED");

        Assert.Equal(6, snap1.Profile.ActiveAxes.Count);
        Assert.Single(snap1.Parts);
        Assert.Single(snap1.Parts[0].Bends);
        Assert.Single(snap1.Parts[0].Bends[0].Calculation!.Diagnostics);
        Assert.Single(snap1.ParametersQuit!.DirtyOwners);
        Assert.Equal(snap1, snap2);
        Assert.Equal(snap1.GetHashCode(), snap2.GetHashCode());

        var roundTripped = JsonSerializer.Deserialize<FullStateSnapshotDto>(JsonSerializer.Serialize(snap1, JsonOpts), JsonOpts);
        Assert.Equal(snap1, roundTripped);
        Assert.Equal(snap1.GetHashCode(), roundTripped!.GetHashCode());
    }

    [Fact]
    public void IpcTransportServiceAndFlywheelExportDtos_RoundTripAndIsolateLists()
    {
        var frame = new IpcFrameEnvelope(IpcFrameKind.CommandEnvelope, 12, "{\"action\":\"Ping\"}");
        var inspectReq = new InspectOperationRequest("lease-1", "tok-5");
        var inspectRes = new InspectOperationResponse("tok-5", new OperationReceipt("tok-5", OperationOutcome.Committed, 2, 3, "sha256:1"), 3);
        var telemetry = new TelemetryFrame(1, 2, 100, 101, "VALID_SIM", "Moving", false, [new AxisFeedbackDto("Y1", 50.0, 49.98, "VALID")]);
        var serverEvt = new IpcServerEventDto(8, "TELEMETRY", 3, 2, telemetry, null);

        var faults = new List<string> { "NONE" };
        var smc = new Smc606StateSnapshotDto(1, 10, 10, true, false, PedalState.ReadyMid, 0.02, faults);
        faults.Add("EXTRA");
        Assert.Single(smc.ActiveFaultCodes);

        var corr = new AngleCorrectionDto("P-01", 1, "obs-1", 90.0, 91.2, "CENTER", 0.08, 0.13);
        var ids = new List<string> { "P-01", "PU-01" };
        var manifest = new TransferManifestDto("PKG-1", "1.0", "abcdef0123456789", 4096, ids);
        ids.Add("DI-01");
        Assert.Equal(2, manifest.IncludedIds.Count);

        var backup = new BackupEntryDto("BKP-1", "2026-11-22T11:00:00Z", "M01", 2, "0123456789abcdef", true);
        var sysInfo = new SystemInfoDto("0.1.0", IpcProtocolV1.PackageSemVer, "FAKE_SIM", "linux-x64", false, "SIMULATED");
        var logEntry = new ServiceLogEntryDto(15, "2026-11-22T11:01:00Z", "SL_AUTH_01", "WARN", "AUTH", "PIN retry");
        var fw = new FlywheelExportRecordDto(
            FlywheelExportRecordDto.RequiredExportSchema, "obs-1", "2026-11-22T11:02:00Z", "M01", "Y1Y2", "SIM_DEMO", 1,
            "MAT-S235", "S235JR", "LOT-A1", 400.0, 3.0, 500.0, "PU-01", 1.0, 88.0, "DI-01", 24.0, 2.5, 88.0,
            10.0, 200, 90.0, "AIR_BEND_V1", "DEMO_S235_3MM_V24", 1, 4.20, 0.05, 4.25, 104737.5,
            90.4, "CENTER", 0.03, 0.4, "APPLIED");

        Assert.Equal(frame, JsonSerializer.Deserialize<IpcFrameEnvelope>(JsonSerializer.Serialize(frame, JsonOpts), JsonOpts));
        Assert.Equal(inspectReq, JsonSerializer.Deserialize<InspectOperationRequest>(JsonSerializer.Serialize(inspectReq, JsonOpts), JsonOpts));
        Assert.Equal(inspectRes, JsonSerializer.Deserialize<InspectOperationResponse>(JsonSerializer.Serialize(inspectRes, JsonOpts), JsonOpts));
        Assert.Equal(serverEvt, JsonSerializer.Deserialize<IpcServerEventDto>(JsonSerializer.Serialize(serverEvt, JsonOpts), JsonOpts));
        Assert.Equal(smc, JsonSerializer.Deserialize<Smc606StateSnapshotDto>(JsonSerializer.Serialize(smc, JsonOpts), JsonOpts));
        Assert.Equal(smc.GetHashCode(), new Smc606StateSnapshotDto(1, 10, 10, true, false, PedalState.ReadyMid, 0.02, ["NONE"]).GetHashCode());
        Assert.Equal(corr, JsonSerializer.Deserialize<AngleCorrectionDto>(JsonSerializer.Serialize(corr, JsonOpts), JsonOpts));
        Assert.Equal(manifest, JsonSerializer.Deserialize<TransferManifestDto>(JsonSerializer.Serialize(manifest, JsonOpts), JsonOpts));
        Assert.Equal(manifest.GetHashCode(), new TransferManifestDto("PKG-1", "1.0", "abcdef0123456789", 4096, ["P-01", "PU-01"]).GetHashCode());
        Assert.Equal(backup, JsonSerializer.Deserialize<BackupEntryDto>(JsonSerializer.Serialize(backup, JsonOpts), JsonOpts));
        Assert.Equal(sysInfo, JsonSerializer.Deserialize<SystemInfoDto>(JsonSerializer.Serialize(sysInfo, JsonOpts), JsonOpts));
        Assert.Equal(logEntry, JsonSerializer.Deserialize<ServiceLogEntryDto>(JsonSerializer.Serialize(logEntry, JsonOpts), JsonOpts));
        Assert.Equal(fw, JsonSerializer.Deserialize<FlywheelExportRecordDto>(JsonSerializer.Serialize(fw, JsonOpts), JsonOpts));
        Assert.Equal(TransferZoneKind.SmbLan2, JsonSerializer.Deserialize<TransferZoneKind>("\"SmbLan2\"", JsonOpts));
    }

    [Fact]
    public void NewEnums_DefaultToDefinedZeroAndRejectIntegersOrUnknownTokens()
    {
        Assert.Equal(IpcFrameKind.Unknown, default);
        Assert.Equal(PedalState.Unknown, default);
        Assert.Equal(MachineProfileKind.Unknown, default);
        Assert.Equal(CalculationStatus.Unknown, default);
        Assert.Equal(UserRole.Operator, default);
        Assert.Equal(TransferZoneKind.Unknown, default);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<IpcFrameKind>("0", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<IpcFrameKind>("\"BOGUS\"", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PedalState>("1", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PedalState>("\"BOGUS\"", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<MachineProfileKind>("2", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CalculationStatus>("6", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UserRole>("2", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UserRole>("\"Admin\"", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TransferZoneKind>("3", JsonOpts));
    }

    [Fact]
    public void NonFiniteDoublesAndInvalidFlywheelSchema_FailClosed()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Smc606StateSnapshotDto(1, 1, 1, true, false, PedalState.Released, double.NaN, []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MachineProfileDto("M01", MachineProfileKind.SingleY, 1, double.PositiveInfinity, 1000, ["Y"], null, null, null, null, null, null));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MachineProfileDto("M01", MachineProfileKind.SingleY, 1, 6.0, 1000, ["Y"], double.NegativeInfinity, null, null, null, null, null));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BendCalculationDto(CalculationStatus.Invalid, double.NaN, null, null, null, null, null, []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BendStepDto(1, 90, 500, 40, 0, 100, 400, 20, double.NaN, 0, 0, 0, null, null, 1, null, null));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PartProgramDto("P1", "N", 1, "M1", double.NaN, "PU1", "DI1", "vi", true, []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PunchDto("PU1", "P", 1, 100, 1, 88, double.PositiveInfinity, true, "CAT"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DieDto("DI1", "D", 1, 24, 60, double.NaN, 88, null, true, "CAT"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MaterialDto("M1", "S235", 1, 400, 210, double.NegativeInfinity, false, "DEMO"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AngleCorrectionDto("P1", 1, "obs-1", 90, 91, "CENTER", double.NaN, 0));

        var validFw = new FlywheelExportRecordDto(
            FlywheelExportRecordDto.RequiredExportSchema, "obs-1", "2026-11-22T11:02:00Z", "M01", "Y", "SIM_DEMO", 1,
            "M1", "S235", null, 400.0, 3.0, 500.0, "PU1", 1.0, 88.0, "DI1", 24.0, 2.5, 88.0,
            10.0, 0, 90.0, "M", "D", 1, 4.0, 0.0, 4.0, null, null, null, null, null, "OK");
        Assert.Throws<ArgumentException>(() => validFw with { ExportSchema = "PB_FLYWHEEL/999" });
        Assert.Throws<ArgumentOutOfRangeException>(() => validFw with { SpringbackErrorDeg = double.NaN });
        var badFwJson = JsonSerializer.Serialize(validFw, JsonOpts).Replace("PB_FLYWHEEL/1", "WRONG_SCHEMA", StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => JsonSerializer.Deserialize<FlywheelExportRecordDto>(badFwJson, JsonOpts));
    }
}
