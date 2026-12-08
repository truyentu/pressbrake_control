using System.Text.Json;
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Storage.Sqlite;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class MachineSettingsServiceTests : IDisposable
{
    private sealed class PlcStagingMockTransport : ITransport, IProfileSwitchableTransport
    {
        public string CyclePhase { get; set; } = "Idle";
        public bool Stopped { get; set; } = true;
        public long BootCounter { get; set; } = 1; public long Seq { get; set; } = 1;
        public string? ForceSyncRejectionCode { get; set; }
        public MachineProfileKind ActiveProfile { get; private set; } = MachineProfileKind.DualY1Y2;
        public Smc606PlcConfigEnvelopeDto? LastSyncedEnvelope { get; private set; }
        public bool IsHomed { get; private set; } = true;

        public void SetActiveProfile(MachineProfileKind profile) => ActiveProfile = profile;
        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
            => Task.FromResult(new TelemetryFrame(BootCounter, ++Seq, 100, 100, "VALID_SIM", CyclePhase, Stopped, []));

        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct)
        {
            Seq++;
            if (cmd.Operation == "SyncMachineSettings")
            {
                if (ForceSyncRejectionCode is { } forced) return Reject(cmd, forced);
                if (!Stopped) return Reject(cmd, "SMC606_AXIS_MOVING");
                var env = JsonSerializer.Deserialize<Smc606PlcConfigEnvelopeDto>(cmd.ParametersJson, ContractJson.DefaultOptions)!;
                if (env.DintStagingRegisters.Count is < 1 or > MachineSettingsDefaults.MaxStagingRegisters) return Reject(cmd, "SMC606_CFG_LEN_INVALID");
                if (MachineKinematicsCalculator.ComputeStagingCrc32(env.DintStagingRegisters) != env.ExpectedCrc32) return Reject(cmd, "SMC606_CFG_CRC32_MISMATCH");
                LastSyncedEnvelope = env; if (env.RehomeRequired) IsHomed = false;
                return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, BootCounter));
            }
            if (cmd.Operation == "HomeAllAxes") { if (!Stopped) return Reject(cmd, "SMC606_AXIS_MOVING"); IsHomed = true; }
            return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, BootCounter));
        }

        private Task<TransportReceipt> Reject(TransportCommand cmd, string code) => Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, false, code, BootCounter));
    }

    private readonly string _sandboxDir = Path.Combine(Path.GetTempPath(), $"pb-ms-{Guid.NewGuid():N}");
    private readonly SqliteAtomicStore _store;

    public MachineSettingsServiceTests()
    {
        Directory.CreateDirectory(_sandboxDir);
        _store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(Path.Combine(_sandboxDir, "ms-unit.db")));
    }

    public void Dispose() { }

    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
    private static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions)!;
    private static FullStateSnapshotDto Snap(CommandResult r) => FromJson<FullStateSnapshotDto>(r.SnapshotJson!);
    private static T Data<T>(CommandResult r) => FromJson<T>(CoreApplicationService.ExtractDataJson(r)!);

    private static string SamplePartJson(string id = "PART-MS-01") => ToJson(new PartProgramDto(
        id, "MS Bracket", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", true,
        [new BendStepDto(1, 90.0, 500.0, 50.0, 0.0, 150.0, 350.0, 20.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]));

    private static Task<CommandResult> SendAsync(CoreApplicationService svc, string lease, ref int seq, string action, object? payload = null)
    {
        int s = seq++;
        string prof = svc.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
        string json = payload is null ? "{}" : payload is string raw ? raw : ToJson(payload);
        var env = new CommandEnvelope($"tok-ms-{s:D4}", ProtocolVersion.Current,
            new SessionBinding(svc.MachineId, prof, lease, svc.CurrentBootId), svc.CurrentSnapshotRevision, lease, action, json);
        return svc.ExecuteCommandAsync(env, CancellationToken.None);
    }

    [Fact]
    public void DefaultBundle_RoleStoppedRevisionGates_AndSafetyDomainValidators_EnforceAllInterlocks()
    {
        var svc = new MachineSettingsService(_store);
        var bundle = svc.GetBundle();
        Assert.Equal(MachineDriveConfigDto.RequiredSchemaId, bundle.StoredDrive.SchemaId);
        Assert.Equal(1L, bundle.StoredDrive.Revision);
        Assert.Equal(MachineCalibrationLimitsDto.RequiredSchemaId, bundle.StoredCalib.SchemaId);
        Assert.Equal(1L, bundle.StoredCalib.Revision);
        Assert.Equal(["Y1", "Y2", "X", "R", "Z1", "Z2", "CROWN"], bundle.StoredDrive.Axes.Select(a => a.AxisId).ToArray());
        Assert.Equal(7, bundle.DerivedAxes.Count);
        Assert.All(bundle.DerivedAxes, d => Assert.False(d.ExceedsSafePulseFreq));
        Assert.False(bundle.RehomeNeeded);
        Assert.NotEqual(0u, bundle.StoredCrc32);

        var driveMod = bundle.StoredDrive with { BendingLengthMm = 3000.0 };
        var calibMod = bundle.StoredCalib with { FastApproachSpeedMmS = 90.0 };
        Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, svc.PreviewDrive(UserRole.Operator, true, false, 1, driveMod).ErrorCode);
        Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, svc.PreviewCalibration(UserRole.Setup, true, false, 1, calibMod).ErrorCode);
        Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, svc.PreviewDrive(UserRole.Service, false, false, 1, driveMod).ErrorCode);
        Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, svc.PreviewCalibration(UserRole.Service, false, false, 1, calibMod).ErrorCode);
        Assert.Equal(IpcProtocolV1.RevisionConflictCode, svc.PreviewDrive(UserRole.Service, true, false, 99, driveMod).ErrorCode);
        Assert.Equal(IpcProtocolV1.RevisionConflictCode, svc.PreviewCalibration(UserRole.Service, true, false, 99, calibMod).ErrorCode);

        var fastWork = bundle.StoredCalib with { MaxWorkingSpeedMmS = 14.0 };
        Assert.Equal("ISO12622_WORKING_SPEED_EXCEEDS_10MMS_WITHOUT_AOPD", svc.PreviewCalibration(UserRole.Service, true, false, 1, fastWork).ErrorCode);
        Assert.Null(MachineSettingsValidator.Validate(bundle.StoredDrive with { AopdLaserGuardInstalled = true }, bundle.StoredCalib with { MaxWorkingSpeedMmS = 25.0 }, out _));

        var highPprAxes = bundle.StoredDrive.Axes.Select(a => a.AxisId == "Y1" ? a with { MotorPulsesPerRev = 50_000 } : a).ToArray();
        Assert.Equal("SMC606_PULSE_FREQ_EXCEEDS_1_8MHZ", svc.PreviewDrive(UserRole.Service, true, false, 1, bundle.StoredDrive with { Axes = highPprAxes }).ErrorCode);

        var dupCh = bundle.StoredDrive.Axes.Select(a => a.AxisId == "R" ? a with { Channel = AxisChannelKind.Db25Axis2 } : a).ToArray();
        Assert.Equal("INVALID_OR_DUPLICATE_AXIS_CHANNEL", svc.PreviewDrive(UserRole.Service, true, false, 1, bundle.StoredDrive with { Axes = dupCh }).ErrorCode);
        var unassCh = bundle.StoredDrive.Axes.Select(a => a.AxisId == "X" ? a with { Channel = AxisChannelKind.Unassigned } : a).ToArray();
        Assert.Equal("INVALID_OR_DUPLICATE_AXIS_CHANNEL", svc.PreviewDrive(UserRole.Service, true, false, 1, bundle.StoredDrive with { Axes = unassCh }).ErrorCode);
        var overflow7 = bundle.StoredDrive.Axes.Select(a =>
            a.AxisId == "Z2" ? a with { Channel = AxisChannelKind.EtherCatEm02DpCh0 } :
            a.AxisId == "CROWN" ? a with { Channel = AxisChannelKind.Db25Axis5 } : a).ToArray();
        Assert.Equal("INVALID_OR_DUPLICATE_AXIS_CHANNEL", svc.PreviewDrive(UserRole.Service, true, false, 1, bundle.StoredDrive with { Axes = overflow7 }).ErrorCode);

        Assert.Equal("INVALID_STROKE_DAYLIGHT",
            svc.PreviewDrive(UserRole.Service, true, false, 1, bundle.StoredDrive with { MaxStrokeMm = 420.0, MaxDaylightMm = 420.0 }).ErrorCode);
        Assert.Equal("INVALID_SKEW_THRESHOLDS",
            svc.PreviewCalibration(UserRole.Service, true, false, 1, bundle.StoredCalib with { DynamicSkewWarningMm = 0.8, CriticalSkewTripMm = 0.8 }).ErrorCode);
        Assert.Equal("INVALID_SCURVE_JERK", svc.PreviewCalibration(UserRole.Service, true, false, 1, bundle.StoredCalib with { SCurveJerkMs = 0 }).ErrorCode);
    }

    [Fact]
    public async Task PreviewAndStandaloneApply_ClassifyImpactsAndMarkHomedCleanly()
    {
        var tx = new PlcStagingMockTransport();
        var svc = new MachineSettingsService(_store);
        var b = svc.GetBundle();
        var noScaleCand = b.StoredDrive with { BendingLengthMm = 3100.0, YFeedbackMode = YFeedbackModeKind.WithoutLinearScaleServoOaOb };
        var pvDrive = svc.PreviewDrive(UserRole.Service, true, false, 1, noScaleCand);
        Assert.True(pvDrive.Succeeded && pvDrive.Value!.OverallImpact == ActivationImpactKind.RehomeRequired);
        Assert.All(pvDrive.Value.Diffs, d => Assert.Equal(ActivationImpactKind.RehomeRequired, d.Impact));

        var hotCalib = b.StoredCalib with { FastApproachSpeedMmS = 85.0, DecompressionDistanceMm = 0.85, NoScaleComplianceMmPerTon = 0.019 };
        var pvHot = svc.PreviewCalibration(UserRole.Service, true, false, 1, hotCalib);
        Assert.True(pvHot.Succeeded && pvHot.Value!.Diffs.Count == 3 && pvHot.Value.OverallImpact == ActivationImpactKind.HotApplyStopped);

        var refChanged = b.StoredCalib.AxisCalibrations.Select(a => a.AxisId == "Y1" ? a with { ReferencePositionMm = 352.5 } : a).ToArray();
        var pvRehome = svc.PreviewCalibration(UserRole.Service, true, false, 1, hotCalib with { AxisCalibrations = refChanged });
        Assert.True(pvRehome.Succeeded && pvRehome.Value!.OverallImpact == ActivationImpactKind.RehomeRequired);

        var applied = await svc.ApplyDriveAsync(UserRole.Service, true, false, 1, b.StoredDrive with { BendingLengthMm = 3100.0 }, tx, "2026-11-24T12:00:00Z");
        Assert.True(applied.Succeeded && applied.Value!.RehomeNeeded && applied.Value.PlcVerifiedCrc32 == applied.Value.StoredCrc32);
        svc.MarkHomed("2026-11-24T12:01:00Z");
        Assert.True(!svc.RehomeNeeded && svc.GetSummary().SyncStage == "VERIFIED_RUNTIME");
    }

    [Fact]
    public async Task CoreIpc_ApplySingleScrewDrive_SqliteRestart_HomeAllAxes_HotCalib_AndPlcRejectRollback()
    {
        string ipcDb = Path.Combine(_sandboxDir, "ms-ipc.db");
        var tx = new PlcStagingMockTransport();
        int seq = 1; uint singleYCrc;

        using (var app1 = new CoreApplicationService("M-MS-01", ipcDb, tx, () => 1_000L, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            string lease = app1.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-ms", null, null)).LeaseId!;
            Assert.Equal(OperationOutcome.Committed, (await SendAsync(app1, lease, ref seq, "SavePart", SamplePartJson())).Receipt.Outcome);
            var unauthCalib = app1.MachineSettings.GetBundle().StoredCalib with { FastApproachSpeedMmS = 90.0 };
            var unauthRes = await SendAsync(app1, lease, ref seq, "MachineSettingsPreviewCalib", unauthCalib);
            Assert.Contains(IpcProtocolV1.AuthRoleForbiddenCode, unauthRes.ValidationErrors);

            await SendAsync(app1, lease, ref seq, "SetTestRole", new { Role = UserRole.Service });
            Assert.Contains("REAL_PARAMETERS_NO_SCHEMA_LOCKED", (await SendAsync(app1, lease, ref seq, "ParametersWriteReal")).ValidationErrors);

            _ = Data<MachineSettingsBundleDto>(await SendAsync(app1, lease, ref seq, "MachineSettingsGet"));
            var singleDrive = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.SingleScrewY);
            var pvSingle = await SendAsync(app1, lease, ref seq, "MachineSettingsPreviewDrive", new { ExpectedRevision = 1L, Drive = singleDrive });
            Assert.Equal(ActivationImpactKind.RehomeRequired, Data<MachineSettingsPreviewDto>(pvSingle).OverallImpact);

            tx.ForceSyncRejectionCode = "SMC606_CFG_CRC32_MISMATCH";
            var rejected = await SendAsync(app1, lease, ref seq, "MachineSettingsApplyDrive", new { ExpectedRevision = 1L, Drive = singleDrive });
            Assert.True(rejected.Receipt.Outcome == OperationOutcome.NotCommitted
                && rejected.ValidationErrors.Contains("SMC606_CFG_CRC32_MISMATCH")
                && app1.MachineSettings.GetBundle().StoredDrive.Revision == 1);
            tx.ForceSyncRejectionCode = null;

            var apDriveRes = await SendAsync(app1, lease, ref seq, "MachineSettingsApplyDrive", new { ExpectedRevision = 1L, Drive = singleDrive });
            var apBundle = Data<MachineSettingsBundleDto>(apDriveRes); var apSnap = Snap(apDriveRes);
            singleYCrc = apBundle.StoredCrc32;
            Assert.True(apDriveRes.Receipt.Outcome == OperationOutcome.Committed && apBundle.StoredDrive.Revision == 2
                && apBundle.RehomeNeeded && apBundle.PlcVerifiedCrc32 == singleYCrc);
            Assert.True(!tx.IsHomed && tx.ActiveProfile == MachineProfileKind.SingleY && apSnap.Profile.Kind == MachineProfileKind.SingleY && !apSnap.MachineReady);
            Assert.True(apSnap.ParametersQuit!.MachineSettings!.RehomeNeeded && apSnap.ParametersQuit.SchemaStatus == ParametersQuitService.LockedRealSchemaStatus);
        }

        using (var app2 = new CoreApplicationService("M-MS-01", ipcDb, tx, () => 2_000L, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            var hs2 = app2.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-ms", null, null));
            string lease2 = hs2.LeaseId!; var bootSnap = FromJson<FullStateSnapshotDto>(hs2.FullStateSnapshotJson!);
            Assert.True(bootSnap.Profile.Kind == MachineProfileKind.SingleY
                && bootSnap.ParametersQuit!.MachineSettings!.RehomeNeeded
                && !bootSnap.MachineReady && app2.MachineSettings.GetBundle().StoredDrive.Revision == 2);

            Assert.False(Snap(await SendAsync(app2, lease2, ref seq, "SavePart", SamplePartJson())).MachineReady);
            var homeRes = await SendAsync(app2, lease2, ref seq, "TransportCommand", new { Operation = "HomeAllAxes", ParametersJson = "{}" });
            Assert.True(homeRes.Receipt.Outcome == OperationOutcome.Committed && tx.IsHomed
                && !Snap(homeRes).ParametersQuit!.MachineSettings!.RehomeNeeded && Snap(homeRes).MachineReady);

            await SendAsync(app2, lease2, ref seq, "SetTestRole", new { Role = UserRole.Service });
            var curCalib = app2.MachineSettings.GetBundle().StoredCalib;
            var hotCalib = curCalib with { FastApproachSpeedMmS = 88.0, DecompressionDistanceMm = 0.75, NoScaleComplianceMmPerTon = 0.020 };
            var pvCalib = await SendAsync(app2, lease2, ref seq, "MachineSettingsPreviewCalib", new { ExpectedRevision = curCalib.Revision, Calib = hotCalib });
            Assert.Equal(ActivationImpactKind.HotApplyStopped, Data<MachineSettingsPreviewDto>(pvCalib).OverallImpact);

            var apCalRes = await SendAsync(app2, lease2, ref seq, "MachineSettingsApplyCalib", new { ExpectedRevision = curCalib.Revision, Calib = hotCalib });
            var calBundle = Data<MachineSettingsBundleDto>(apCalRes);
            Assert.True(apCalRes.Receipt.Outcome == OperationOutcome.Committed && calBundle.StoredCalib.Revision == 2 && !calBundle.RehomeNeeded && Snap(apCalRes).MachineReady);
            Assert.True(calBundle.StoredCrc32 != singleYCrc && calBundle.PlcVerifiedCrc32 == calBundle.StoredCrc32 && calBundle.SyncStage == "VERIFIED_RUNTIME");

            tx.ForceSyncRejectionCode = "UNSUPPORTED_OPERATION";
            var pendRes = await SendAsync(app2, lease2, ref seq, "MachineSettingsApplyCalib", hotCalib with { Revision = 2, FastReturnSpeedMmS = 95.0 });
            var pendBundle = Data<MachineSettingsBundleDto>(pendRes);
            Assert.True(pendBundle.SyncStage == "STORED_PENDING_PLC_SYNC" && pendBundle.PlcVerifiedCrc32 is null);
        }
    }
}
