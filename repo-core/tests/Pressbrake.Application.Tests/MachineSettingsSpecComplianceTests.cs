using System.Text.Json;
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class MachineSettingsSpecComplianceTests
{
    private sealed class ComplianceMockTransport : ITransport, IProfileSwitchableTransport
    {
        public string CyclePhase { get; set; } = "Idle";
        public bool Stopped { get; set; } = true;
        public long BootCounter { get; set; } = 1; public long Seq { get; set; } = 1;
        public string? ForceSyncRejectionCode { get; set; }
        public MachineProfileKind ActiveProfile { get; private set; } = MachineProfileKind.DualY1Y2;
        public void SetActiveProfile(MachineProfileKind profile) => ActiveProfile = profile;
        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct) => Task.FromResult(new TelemetryFrame(BootCounter, ++Seq, 100, 100, "VALID_SIM", CyclePhase, Stopped, []));

        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct)
        {
            Seq++;
            if (cmd.Operation == "SyncMachineSettings")
            {
                if (ForceSyncRejectionCode is { } code) return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, false, code, BootCounter));
                if (!Stopped) return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, false, "SMC606_AXIS_MOVING", BootCounter));
                var env = JsonSerializer.Deserialize<Smc606PlcConfigEnvelopeDto>(cmd.ParametersJson, ContractJson.DefaultOptions)!;
                if (MachineKinematicsCalculator.ComputeStagingCrc32(env.DintStagingRegisters) != env.ExpectedCrc32)
                    return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, false, "SMC606_CFG_CRC32_MISMATCH", BootCounter));
            }
            return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, BootCounter));
        }
    }

    private static (string DbPath, TransferZoneRoots Roots) CreateSandbox()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"pb-ms-spec-{Guid.NewGuid():N}");
        var roots = CoreApplicationService.CreateDefaultZoneRoots(Path.Combine(dir, "zones"));
        Directory.CreateDirectory(roots.LocalRoot); Directory.CreateDirectory(roots.UsbRoot); Directory.CreateDirectory(roots.SmbLan2Root);
        return (Path.Combine(dir, "core.db"), roots);
    }

    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
    private static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions)!;
    private static FullStateSnapshotDto Snap(CommandResult r) => FromJson<FullStateSnapshotDto>(r.SnapshotJson!);
    private static T Data<T>(CommandResult r) => FromJson<T>(CoreApplicationService.ExtractDataJson(r)!);

    private static PartProgramDto MakePart(string id, string name) => new(
        id, name, 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", true,
        [new BendStepDto(1, 90.0, 500.0, 50.0, 0.0, 150.0, 350.0, 20.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    private static Task<CommandResult> SendAsync(CoreApplicationService svc, string lease, ref int seq, string action, object? payload = null)
    {
        int s = seq++; string prof = svc.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
        string json = payload is null ? "{}" : payload is string raw ? raw : ToJson(payload);
        var env = new CommandEnvelope($"tok-sp-{s:D4}", ProtocolVersion.Current,
            new SessionBinding(svc.MachineId, prof, lease, svc.CurrentBootId), svc.CurrentSnapshotRevision, lease, action, json);
        return svc.ExecuteCommandAsync(env, CancellationToken.None);
    }

    [Fact]
    public async Task Gap1_TransferImportPackage_WhileRehomeNeeded_NeverSetsMachineReadyTrue()
    {
        var (srcDb, srcRoots) = CreateSandbox(); var (dstDb, dstRoots) = CreateSandbox();
        var tx = new ComplianceMockTransport(); int seq = 1;
        using (var src = new CoreApplicationService("M-G1", srcDb, tx, () => 1_000L, transferRoots: srcRoots, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            string l = src.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-g1-src", null, null)).LeaseId!;
            await SendAsync(src, l, ref seq, "SavePart", MakePart("PART-IMP-02", "Imported Pkg Part"));
            await SendAsync(src, l, ref seq, "TransferExportPackage", new { Zone = TransferZoneKind.Usb, PackageName = "G1Pkg", SelectedKeys = new[] { FileTransferService.MakePartKey("PART-IMP-02") }, IncludeDependenciesConsent = true });
            File.Copy(Path.Combine(srcRoots.UsbRoot, "G1Pkg.pblib.json"), Path.Combine(dstRoots.UsbRoot, "G1Pkg.pblib.json"));
        }

        using var dst = new CoreApplicationService("M-G1", dstDb, tx, () => 2_000L, transferRoots: dstRoots, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag);
        string lease = dst.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-g1-dst", null, null)).LeaseId!;
        Assert.True(Snap(await SendAsync(dst, lease, ref seq, "SavePart", MakePart("PART-ACTIVE-01", "Active Valid Part"))).MachineReady);
        await SendAsync(dst, lease, ref seq, "SetTestRole", new { Role = UserRole.Service });

        var cal = dst.MachineSettings.GetBundle().StoredCalib;
        var rehomeCal = cal with { AxisCalibrations = cal.AxisCalibrations.Select(a => a.AxisId == "Y1" ? a with { ReferencePositionMm = 351.0 } : a).ToArray() };
        Assert.True(!Snap(await SendAsync(dst, lease, ref seq, "MachineSettingsApplyCalib", rehomeCal)).MachineReady && dst.MachineSettings.RehomeNeeded);

        var conflicts = new Dictionary<string, TransferConflictDecision>
        {
            ["PUNCH_PUNCH-STD-86"] = new(TransferConflictAction.Rename, "Imp Punch 86"),
            ["DIE_DIE-V24-88"] = new(TransferConflictAction.Rename, "Imp Die V24"),
            ["MATERIAL_MAT-S235-3MM"] = new(TransferConflictAction.Rename, "Imp S235")
        };
        var impRes = await SendAsync(dst, lease, ref seq, "TransferImportPackage", new { Zone = TransferZoneKind.Usb, RelativeFileName = "G1Pkg.pblib.json", ConflictDecisions = conflicts });
        Assert.Equal(OperationOutcome.Committed, impRes.Receipt.Outcome);
        Assert.False(Snap(impRes).MachineReady);
    }

    [Fact]
    public async Task Gap2_BidirectionalProfileSync_AndAuxAxisChangesUpdateProfileRevisionAndActiveAxes()
    {
        var (db, roots) = CreateSandbox(); var tx = new ComplianceMockTransport(); int seq = 1;
        using var app = new CoreApplicationService("M-G2", db, tx, () => 1_000L, transferRoots: roots, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag);
        string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-g2", null, null)).LeaseId!;
        await SendAsync(app, lease, ref seq, "SetTestRole", new { Role = UserRole.Service });

        var swY = await SendAsync(app, lease, ref seq, "SwitchMachineProfile", new { TargetProfile = "Y" });
        Assert.Equal(MachineProfileKind.SingleY, Snap(swY).Profile.Kind);
        Assert.Equal(RamTopologyKind.SingleScrewY, app.MachineSettings.GetBundle().StoredDrive.RamTopology);

        var calAfterSw = await SendAsync(app, lease, ref seq, "MachineSettingsApplyCalib", app.MachineSettings.GetBundle().StoredCalib with { FastApproachSpeedMmS = 92.0 });
        Assert.Equal(MachineProfileKind.SingleY, Snap(calAfterSw).Profile.Kind);

        var singleWithCrownDb25 = MachineSettingsDefaults.CreateDefaultDrive(RamTopologyKind.SingleScrewY) with { Revision = app.MachineSettings.GetBundle().StoredDrive.Revision, BendingLengthMm = 2600.0 };
        Assert.Equal(OperationOutcome.Committed, (await SendAsync(app, lease, ref seq, "MachineSettingsApplyDrive", singleWithCrownDb25)).Receipt.Outcome);
        var swDual = await SendAsync(app, lease, ref seq, "SwitchMachineProfile", new { TargetProfile = "Y1Y2" });
        var dualBundle = app.MachineSettings.GetBundle();
        Assert.True(Snap(swDual).Profile.Kind == MachineProfileKind.DualY1Y2 && dualBundle.StoredDrive.RamTopology == RamTopologyKind.DualScrewY1Y2);
        Assert.Null(MachineSettingsValidator.Validate(dualBundle.StoredDrive, dualBundle.StoredCalib, out _));

        long profRevBeforeAux = Snap(swDual).Profile.ProfileRevision;
        var fourAxisDrive = dualBundle.StoredDrive with { Axes = dualBundle.StoredDrive.Axes.Select(a => a.AxisId is "Z1" or "Z2" ? a with { Enabled = false, Channel = AxisChannelKind.Unassigned } : a).ToArray() };
        var auxSnap = Snap(await SendAsync(app, lease, ref seq, "MachineSettingsApplyDrive", fourAxisDrive));
        Assert.Equal(profRevBeforeAux + 1, auxSnap.Profile.ProfileRevision);
        Assert.Equal(["Y1", "Y2", "X", "R"], auxSnap.Profile.ActiveAxes);
    }

    [Fact]
    public void Gap3_ValidatorEnforcesAllSpecSection4_1And4_2Bounds_AndFastReturnPulseCeiling()
    {
        var d = MachineSettingsDefaults.CreateDefaultDrive(); var c = MachineSettingsDefaults.CreateDefaultCalibration();
        Assert.Null(MachineSettingsValidator.Validate(d, c, out _));
        Assert.Null(MachineSettingsValidator.Validate(d with { YScaleResolutionUm = 0.5, DualTorqueDoPin = 15 }, c with { AutoLubeWipeEveryStrokes = 0 }, out _));

        foreach (var badD in new[]
        {
            d with { MaxStrokeMm = 49.0 }, d with { MaxDaylightMm = 1001.0 }, d with { YScaleResolutionUm = 2.5 },
            d with { DualTorqueDoPin = 16 }, d with { DualTorqueDoPin = -1 }, d with { Rs485BaudRate = 4800 },
            d with { Rs485Y1SlaveId = 2, Rs485Y2SlaveId = 2 }, d with { ForceTier = ForceControlTierKind.Tier3AnalogEm06Ax, AnalogFullScalePercent = 95.0 },
            d with { ServoRatedRpm = 450 }, d with { ServoMaxRpm = 6001 }, d with { ServoRatedTorqueNm = 0.05 }, d with { ServoRatedTorqueNm = 501.0 },
            d with { ServoMaxPeakTorquePercent = 351 }, d with { BrakeReleaseDelayMs = 15 }, d with { BrakeEngageDelayMs = 1001 },
            d with { Axes = d.Axes.Select(a => a.AxisId == "X" ? a with { PulleyTeethMotor = 7 } : a).ToArray() },
            d with { Axes = d.Axes.Select(a => a.AxisId == "X" ? a with { GearboxNum = 10_001 } : a).ToArray() },
            d with { Axes = d.Axes.Select(a => a.AxisId == "X" ? a with { ScrewLeadUm = 400 } : a).ToArray() }
        }) Assert.NotNull(MachineSettingsValidator.Validate(badD, c, out _));

        Assert.Equal("SMC606_PULSE_FREQ_EXCEEDS_1_8MHZ", MachineSettingsValidator.Validate(d, c with { FastReturnSpeedMmS = 200.0 }, out _));
        Assert.Equal("INVALID_SCURVE_JERK", MachineSettingsValidator.Validate(d, c with { SCurveJerkMs = 9 }, out _));
        Assert.Equal("INVALID_SKEW_THRESHOLDS", MachineSettingsValidator.Validate(d, c with { DynamicSkewWarningMm = 0.04 }, out _));
        Assert.Equal("INVALID_SKEW_THRESHOLDS", MachineSettingsValidator.Validate(d, c with { DynamicSkewWarningMm = 0.10, CriticalSkewTripMm = 0.19 }, out _));

        foreach (var badC in new[]
        {
            c with { NoScaleComplianceMmPerTon = 0.251 }, c with { MaxCompensationCapMm = 0.09 }, c with { MaxMotorToScaleSlipMm = 0.19 },
            c with { FastApproachSpeedMmS = 4.9 }, c with { FastReturnSpeedMmS = 251.0 }, c with { DefaultMuteOffsetMm = 1.4 },
            c with { DecompressionDistanceMm = 0.04 }, c with { DecompressionSpeedMmS = 15.1 }, c with { RamAccMmS2 = 49.0 },
            c with { EStopDecMmS2 = 5001.0 }, c with { DrivetrainEfficiency = 0.49 }, c with { DrivetrainEfficiency = 0.99 },
            c with { MaxMachineTonnageTon = 501.0 }, c with { MaxSingleScrewTonnageTon = 301.0 }, c with { HighLoadDwellThresholdPct = 99 },
            c with { MaxHighLoadDwellSec = 0.09 }, c with { CrowningGainMmPerTonPerM = 0.51 }, c with { InPositionWindowMm = 0.001 },
            c with { MaxAllowedTiltMm = 5.01 }, c with { AutoLubeWipeEveryStrokes = 25 },
            c with { AxisCalibrations = c.AxisCalibrations.Select(a => a.AxisId == "X" ? a with { BacklashCompMm = 2.001 } : a).ToArray() }
        }) Assert.NotNull(MachineSettingsValidator.Validate(d, badC, out _));
    }

    [Fact]
    public async Task Gap4And5_StagingIncludesAllSixDriveFields_AndMachineSettingsVerifyPlcTransitionsSyncStage()
    {
        var d = MachineSettingsDefaults.CreateDefaultDrive(); var c = MachineSettingsDefaults.CreateDefaultCalibration();
        uint baseCrc = MachineSettingsDefaults.BuildPlcEnvelope(d, c, MachineSettingsDefaults.ComputeDerivedAxes(d, c), false).ExpectedCrc32;
        foreach (var v in new[]
        {
            d with { Rs485BaudRate = 57600 }, d with { Rs485Y1SlaveId = 3 }, d with { Rs485Y2SlaveId = 4 },
            d with { AnalogFullScalePercent = 200.0 }, d with { ServoRatedTorqueNm = 22.5 }, d with { ServoMaxPeakTorquePercent = 280 }
        }) Assert.NotEqual(baseCrc, MachineSettingsDefaults.BuildPlcEnvelope(v, c, MachineSettingsDefaults.ComputeDerivedAxes(v, c), false).ExpectedCrc32);

        var (db, roots) = CreateSandbox(); var tx = new ComplianceMockTransport { ForceSyncRejectionCode = "UNSUPPORTED_OPERATION" }; int seq = 1;
        using (var app = new CoreApplicationService("M-G5", db, tx, () => 1_000L, transferRoots: roots, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-g5", null, null)).LeaseId!;
            Assert.Contains(IpcProtocolV1.AuthRoleForbiddenCode, (await SendAsync(app, lease, ref seq, "MachineSettingsVerifyPlc")).ValidationErrors);
            await SendAsync(app, lease, ref seq, "SetTestRole", new { Role = UserRole.Service });

            var pend = Data<MachineSettingsBundleDto>(await SendAsync(app, lease, ref seq, "MachineSettingsApplyCalib", c with { FastApproachSpeedMmS = 90.0 }));
            Assert.True(pend.SyncStage == "STORED_PENDING_PLC_SYNC" && pend.PlcVerifiedCrc32 is null);

            tx.ForceSyncRejectionCode = null;
            var verRes = await SendAsync(app, lease, ref seq, "MachineSettingsVerifyPlc");
            var verBundle = Data<MachineSettingsBundleDto>(verRes);
            Assert.True(verRes.Receipt.Outcome == OperationOutcome.Committed && verBundle.SyncStage == "VERIFIED_RUNTIME" && verBundle.PlcVerifiedCrc32 == verBundle.StoredCrc32);
        }

        using var rebooted = new CoreApplicationService("M-G5", db, tx, () => 2_000L, transferRoots: roots);
        Assert.Equal("VERIFIED_RUNTIME", rebooted.MachineSettings.GetBundle().SyncStage);
    }
}
