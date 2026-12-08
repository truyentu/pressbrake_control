using System.Text.Json;
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class MachineSettingsStage2ReviewTests
{
    private sealed class Stage2MockTransport : ITransport, IProfileSwitchableTransport
    {
        public bool Stopped { get; set; } = true;
        public long BootCounter { get; set; } = 1;
        public long Seq { get; set; } = 1;
        public Exception? SyncException { get; set; }
        public MachineProfileKind ActiveProfile { get; private set; } = MachineProfileKind.DualY1Y2;
        public void SetActiveProfile(MachineProfileKind profile) => ActiveProfile = profile;

        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
            => Task.FromResult(new TelemetryFrame(BootCounter, ++Seq, 100, 100, "VALID_SIM", "Idle", Stopped, []));

        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct)
        {
            Seq++;
            if (cmd.Operation == "SyncMachineSettings")
            {
                if (SyncException is { } ex) throw ex;
                var env = JsonSerializer.Deserialize<Smc606PlcConfigEnvelopeDto>(cmd.ParametersJson, ContractJson.DefaultOptions)!;
                if (MachineKinematicsCalculator.ComputeStagingCrc32(env.DintStagingRegisters) != env.ExpectedCrc32)
                    return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, false, "SMC606_CFG_CRC32_MISMATCH", BootCounter));
            }
            return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, BootCounter));
        }
    }

    private static (string DbPath, TransferZoneRoots Roots) CreateSandbox()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"pb-ms-s2-{Guid.NewGuid():N}");
        var roots = CoreApplicationService.CreateDefaultZoneRoots(Path.Combine(dir, "zones"));
        Directory.CreateDirectory(roots.LocalRoot);
        Directory.CreateDirectory(roots.UsbRoot);
        Directory.CreateDirectory(roots.SmbLan2Root);
        return (Path.Combine(dir, "core.db"), roots);
    }

    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);

    private static Task<CommandResult> SendAsync(CoreApplicationService svc, string lease, ref int seq, string action, object? payload = null)
    {
        int s = seq++;
        string prof = svc.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
        string json = payload is null ? "{}" : payload is string raw ? raw : ToJson(payload);
        var env = new CommandEnvelope($"tok-s2-{s:D4}", ProtocolVersion.Current,
            new SessionBinding(svc.MachineId, prof, lease, svc.CurrentBootId), svc.CurrentSnapshotRevision, lease, action, json);
        return svc.ExecuteCommandAsync(env, CancellationToken.None);
    }

    [Fact]
    public async Task Important1_EnvelopePayloads_WithOmittedOptionalProperties_ParseCleanlyUnderDotNet10ContractJson()
    {
        var d = MachineSettingsDefaults.CreateDefaultDrive() with { Revision = 4, BendingLengthMm = 2800.0 };
        var c = MachineSettingsDefaults.CreateDefaultCalibration() with { Revision = 7, FastApproachSpeedMmS = 95.0 };

        string driveNoExpRev = $"{{\"Drive\":{ToJson(d)}}}";
        Assert.True(MachineSettingsDiffBuilder.TryParseDrivePayload(driveNoExpRev, out long dRev, out var parsedD));
        Assert.Equal(4L, dRev);
        Assert.Equal(2800.0, parsedD!.BendingLengthMm);

        string calibAliasWithExpRev = $"{{\"ExpectedRevision\":1,\"Calibration\":{ToJson(c)}}}";
        Assert.True(MachineSettingsDiffBuilder.TryParseCalibPayload(calibAliasWithExpRev, out long cRev1, out var parsedC1));
        Assert.Equal(1L, cRev1);
        Assert.Equal(95.0, parsedC1!.FastApproachSpeedMmS);

        string calibAliasNoExpRev = $"{{\"Calibration\":{ToJson(c)}}}";
        Assert.True(MachineSettingsDiffBuilder.TryParseCalibPayload(calibAliasNoExpRev, out long cRev2, out _));
        Assert.Equal(7L, cRev2);

        var (db, roots) = CreateSandbox(); var tx = new Stage2MockTransport(); int seq = 1;
        using var app = new CoreApplicationService("M-S2-1", db, tx, () => 1_000L, transferRoots: roots, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag);
        string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-s2-1", null, null)).LeaseId!;
        await SendAsync(app, lease, ref seq, "SetTestRole", new { Role = UserRole.Service });

        var pvRes = await SendAsync(app, lease, ref seq, "MachineSettingsPreviewCalib", calibAliasWithExpRev);
        Assert.Equal(OperationOutcome.Committed, pvRes.Receipt.Outcome);
    }

    [Fact]
    public async Task Important2_SwitchMachineProfile_NormalizesRs485Y2SlaveId_AndFailsClosedOnInvalidAdaptedDrive()
    {
        var (db, roots) = CreateSandbox(); var tx = new Stage2MockTransport(); int seq = 1;
        using var app = new CoreApplicationService("M-S2-2", db, tx, () => 1_000L, transferRoots: roots, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag);
        string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-s2-2", null, null)).LeaseId!;
        await SendAsync(app, lease, ref seq, "SetTestRole", new { Role = UserRole.Service });

        var sameTopoSync = app.MachineSettings.PrepareSyncFromProfileSwitch(MachineProfileKind.DualY1Y2, "2026-11-24T00:00:00Z");
        Assert.True(sameTopoSync.Succeeded && sameTopoSync.Value is null);

        Assert.Equal(OperationOutcome.Committed, (await SendAsync(app, lease, ref seq, "SwitchMachineProfile", new { TargetProfile = "Y" })).Receipt.Outcome);

        var curSingle = app.MachineSettings.GetBundle().StoredDrive;
        var collidingSlaveSingle = curSingle with { Rs485Y1SlaveId = 2, Rs485Y2SlaveId = 2 };
        Assert.Equal(OperationOutcome.Committed, (await SendAsync(app, lease, ref seq, "MachineSettingsApplyDrive", collidingSlaveSingle)).Receipt.Outcome);

        var swDualOk = await SendAsync(app, lease, ref seq, "SwitchMachineProfile", new { TargetProfile = "Y1Y2" });
        Assert.Equal(OperationOutcome.Committed, swDualOk.Receipt.Outcome);
        var syncedDual = app.MachineSettings.GetBundle().StoredDrive;
        Assert.Equal(RamTopologyKind.DualScrewY1Y2, syncedDual.RamTopology);
        Assert.Equal(1, syncedDual.Rs485Y2SlaveId);

        Assert.Equal(OperationOutcome.Committed, (await SendAsync(app, lease, ref seq, "SwitchMachineProfile", new { TargetProfile = "Y" })).Receipt.Outcome);
        var single2 = app.MachineSettings.GetBundle().StoredDrive;
        var badHiddenY2 = single2 with
        {
            Axes = single2.Axes.Select(a => a.AxisId == "Y2" ? a with { MotorPulsesPerRev = 1_000_000, ScrewLeadUm = 5_000 } : a).ToArray()
        };
        Assert.Equal(OperationOutcome.Committed, (await SendAsync(app, lease, ref seq, "MachineSettingsApplyDrive", badHiddenY2)).Receipt.Outcome);

        var swDualBlocked = await SendAsync(app, lease, ref seq, "SwitchMachineProfile", new { TargetProfile = "Y1Y2" });
        Assert.Equal(OperationOutcome.NotCommitted, swDualBlocked.Receipt.Outcome);
        Assert.Contains("SMC606_PULSE_FREQ_EXCEEDS_1_8MHZ", swDualBlocked.ValidationErrors);
        Assert.Equal(MachineProfileKind.SingleY, app.TransferProfileKind);
        Assert.Equal(RamTopologyKind.SingleScrewY, app.MachineSettings.GetBundle().StoredDrive.RamTopology);
    }

    [Fact]
    public void Minor3_Validator_RejectsOutOfRangeSpecialIoMask_AndOutOfRangeAxisPositionBounds()
    {
        var d = MachineSettingsDefaults.CreateDefaultDrive();
        var c = MachineSettingsDefaults.CreateDefaultCalibration();

        foreach (int badMask in new[] { -1, 0x100 })
        {
            var badD = d with { Axes = d.Axes.Select(a => a.AxisId == "Y1" ? a with { SpecialIoLowActiveMask = badMask } : a).ToArray() };
            Assert.Equal("INVALID_SPECIAL_IO_MASK", MachineSettingsValidator.Validate(badD, c, out _));
        }

        var badRef = c with { AxisCalibrations = c.AxisCalibrations.Select(a => a.AxisId == "Y1" ? a with { ReferencePositionMm = 10_000.1 } : a).ToArray() };
        var badMin = c with { AxisCalibrations = c.AxisCalibrations.Select(a => a.AxisId == "X" ? a with { SoftLimitMinMm = -10_000.1 } : a).ToArray() };
        var badMax = c with { AxisCalibrations = c.AxisCalibrations.Select(a => a.AxisId == "X" ? a with { SoftLimitMaxMm = 10_000.1 } : a).ToArray() };
        Assert.Equal("INVALID_AXIS_CALIBRATION", MachineSettingsValidator.Validate(d, badRef, out _));
        Assert.Equal("INVALID_AXIS_CALIBRATION", MachineSettingsValidator.Validate(d, badMin, out _));
        Assert.Equal("INVALID_AXIS_CALIBRATION", MachineSettingsValidator.Validate(d, badMax, out _));
    }

    [Fact]
    public async Task Minor4_Regressions_StartCycleBlockedWhenRehomeNeeded_NoOpApplyRejected_AndTransportDisconnectPreservesRevision()
    {
        var (db, roots) = CreateSandbox(); var tx = new Stage2MockTransport(); int seq = 1;
        using var app = new CoreApplicationService("M-S2-4", db, tx, () => 1_000L, transferRoots: roots, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag);
        string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-s2-4", null, null)).LeaseId!;
        await SendAsync(app, lease, ref seq, "SetTestRole", new { Role = UserRole.Service });

        var noOpCal = await SendAsync(app, lease, ref seq, "MachineSettingsApplyCalib", app.MachineSettings.GetBundle().StoredCalib);
        Assert.Equal(OperationOutcome.NotCommitted, noOpCal.Receipt.Outcome);
        Assert.Contains("MACHINE_SETTINGS_NO_OP", noOpCal.ValidationErrors);
        Assert.Equal(1L, app.MachineSettings.GetBundle().StoredCalib.Revision);

        tx.SyncException = new TimeoutException("PLC sync timed out");
        var timeoutCal = await SendAsync(app, lease, ref seq, "MachineSettingsApplyCalib", app.MachineSettings.GetBundle().StoredCalib with { FastApproachSpeedMmS = 88.0 });
        Assert.Equal(OperationOutcome.NotCommitted, timeoutCal.Receipt.Outcome);
        Assert.Contains("TRANSPORT_DISCONNECTED", timeoutCal.ValidationErrors);
        Assert.Equal(1L, app.MachineSettings.GetBundle().StoredCalib.Revision);

        tx.SyncException = new InvalidOperationException("Socket closed");
        var ioExCal = await SendAsync(app, lease, ref seq, "MachineSettingsApplyCalib", app.MachineSettings.GetBundle().StoredCalib with { FastApproachSpeedMmS = 88.0 });
        Assert.Contains("TRANSPORT_DISCONNECTED", ioExCal.ValidationErrors);
        Assert.Equal(1L, app.MachineSettings.GetBundle().StoredCalib.Revision);

        tx.SyncException = null;
        var rehomeDrive = app.MachineSettings.GetBundle().StoredDrive with { BendingLengthMm = 3200.0 };
        Assert.Equal(OperationOutcome.Committed, (await SendAsync(app, lease, ref seq, "MachineSettingsApplyDrive", rehomeDrive)).Receipt.Outcome);
        Assert.True(app.MachineSettings.RehomeNeeded);

        var startBlocked = await SendAsync(app, lease, ref seq, "TransportCommand", new { Operation = "StartCycle", ParametersJson = "{}" });
        Assert.Equal(OperationOutcome.NotCommitted, startBlocked.Receipt.Outcome);
        Assert.Contains("SMC606_AXES_NOT_HOMED", startBlocked.ValidationErrors);
    }
}
