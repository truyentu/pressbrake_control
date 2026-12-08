using System.Globalization;
using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class CoreApplicationServiceTests
{
    private sealed class FakeAppTransport : ITransport
    {
        public Exception? NextException { get; set; }
        public string CurrentCyclePhase { get; set; } = "Idle";
        public long TelemetrySeq { get; set; } = 1; public long BootCounter { get; set; } = 1;
        public bool AutoAdvanceSeq { get; set; } = true;

        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct)
        {
            if (NextException is { } ex) { NextException = null; throw ex; }
            if (cmd.Binding.BootId != $"BOOT-{BootCounter}") return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, false, "SMC606_BOOT_COUNTER_MISMATCH", BootCounter));
            if (cmd.Operation == "StartCycle") CurrentCyclePhase = "Completed";
            else if (cmd.Operation is "RequestStop" or "ResetFaults") CurrentCyclePhase = "Idle";
            if (AutoAdvanceSeq) TelemetrySeq++;
            return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, BootCounter));
        }

        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
            => NextException is { } ex ? FailTelemetry(ex) : Task.FromResult(new TelemetryFrame(BootCounter, TelemetrySeq, 100, 100, "MONOTONIC_OK", CurrentCyclePhase, CurrentCyclePhase is "Idle" or "Completed" or "Stopped", []));

        private Task<TelemetryFrame> FailTelemetry(Exception ex) { NextException = null; throw ex; }
    }

    private static string NewTempDbPath() => Path.Combine(Path.GetTempPath(), "pb-b1-u6a-tests", Guid.NewGuid().ToString("N") + ".db");
    private static FullStateSnapshotDto ParseSnap(string? json) => JsonSerializer.Deserialize<FullStateSnapshotDto>(json!, ContractJson.DefaultOptions)!;
    private static string PartJson(string partId = "PART-101", double angleDeg = 90.0, double forgedCorrMm = 0.0) => JsonSerializer.Serialize(new PartProgramDto(partId, "Bracket 3mm", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", true, [new BendStepDto(1, angleDeg, 500.0, 50.0, 0.0, 150.0, 350.0, 20.0, 10.0, 200, 0.0, forgedCorrMm, null, null, 1, null, null)]), ContractJson.DefaultOptions);
    private static HandshakeRequest HsReq(string client, string? boot = null, long? rev = null) => new(ProtocolVersion.Current, client, boot, rev);
    private static CommandEnvelope MakeEnv(CoreApplicationService svc, string leaseId, string token, long rev, string action, string json, string profile = "Y1Y2") => new(token, ProtocolVersion.Current, new SessionBinding(svc.MachineId, profile, leaseId, svc.CurrentBootId), rev, leaseId, action, json);
    private static Task<CommandResult> Exec(CoreApplicationService svc, string leaseId, string token, long rev, string action, string json, string profile = "Y1Y2") => svc.ExecuteCommandAsync(MakeEnv(svc, leaseId, token, rev, action, json, profile), CancellationToken.None);

    [Fact]
    public void Handshake_Heartbeat_LeaseAndOwnerRegistry_EnforceSingleActiveLeaseAndTimeout()
    {
        long mono = 1_000;
        using var svc = new CoreApplicationService("M-LEASE-01", NewTempDbPath(), new FakeAppTransport(), () => mono);
        var badVer = svc.HandleHandshake(new HandshakeRequest(new ProtocolVersion(2, 0), "hmi-1", null, null));
        Assert.True(!badVer.Accepted && badVer.RejectionCode == ProtocolVersion.MismatchRejectionCode && badVer.FullStateSnapshotJson is null);
        Assert.Equal("INVALID_CLIENT_INSTANCE_ID", svc.HandleHandshake(HsReq("   ")).RejectionCode);

        var h1 = svc.HandleHandshake(HsReq("hmi-1"));
        var initSnap = ParseSnap(h1.FullStateSnapshotJson);
        Assert.True(h1.Accepted && h1.CurrentSnapshotRevision == initSnap.SnapshotRevision && initSnap.Materials.Any(m => m.MaterialId == "MAT-S235-3MM") && initSnap.Punches.Any(p => p.PunchId == "PUNCH-STD-86") && initSnap.Dies.Any(d => d.DieId == "DIE-V24-88"));

        mono = 4_000;
        var busy = svc.HandleHandshake(HsReq("hmi-2"));
        Assert.True(!busy.Accepted && busy.RejectionCode == IpcProtocolV1.ActiveLeaseBusyCode && busy.FullStateSnapshotJson is null);
        Assert.Equal(4_000, svc.HandleHeartbeat(new HeartbeatPing(h1.LeaseId!, mono)).Pong!.ServerMonoMs);

        mono = 5_000;
        var h1Reconnect = svc.HandleHandshake(HsReq("hmi-1", svc.CurrentBootId, h1.CurrentSnapshotRevision));
        Assert.True(h1Reconnect.Accepted && h1Reconnect.LeaseId != h1.LeaseId && h1Reconnect.FullStateSnapshotJson is not null);
        Assert.Equal(IpcProtocolV1.InvalidLeaseCode, svc.HandleHeartbeat(new HeartbeatPing(h1.LeaseId!, mono)).ErrorCode);

        mono = 8_001;
        var h2 = svc.HandleHandshake(HsReq("hmi-2"));
        Assert.True(h2.Accepted && !string.IsNullOrWhiteSpace(h2.LeaseId) && h2.FullStateSnapshotJson is not null);
        svc.Owners.SetDirty("PART", true); svc.Owners.SetDirty("PUNCH_LIB", true); svc.Owners.SetDirty("PART", false);
        Assert.True(!svc.Owners.IsDirty("PART") && svc.Owners.IsDirty("PUNCH_LIB") && svc.Owners.GetDirtyOwners().SequenceEqual(["PUNCH_LIB"]));
        svc.LeaseManager.ReleaseLease(h2.LeaseId!);
        Assert.False(svc.LeaseManager.IsValidActiveLease(h2.LeaseId, mono));

        var journal = new OperationJournal(maxEntries: 2);
        journal.MarkUnknown(new OperationReceipt("t1", OperationOutcome.Unknown, 1, null, "d1"));
        journal.MarkUnknown(new OperationReceipt("t2", OperationOutcome.Unknown, 1, null, "d2"));
        journal.MarkUnknown(new OperationReceipt("t3", OperationOutcome.Unknown, 1, null, "d3"));
        Assert.Equal(["t2", "t3"], journal.GetPendingOperations().Select(x => x.Token).ToArray());
    }

    [Fact]
    public async Task SavePart_SetLanguage_CasConflictAndIdempotency_PreserveCalculationAndScrubForgedCorrections()
    {
        using var svc = new CoreApplicationService("M-CALC-01", NewTempDbPath(), new FakeAppTransport(), () => 500);
        var hs = svc.HandleHandshake(HsReq("hmi-main"));
        string lease = hs.LeaseId!;
        var badJsonRes = await Exec(svc, lease, "tok-bad-json", hs.CurrentSnapshotRevision, "SavePart", "{not-valid-json");
        Assert.True(badJsonRes.Receipt.Outcome == OperationOutcome.Error && badJsonRes.ValidationErrors.Contains("INVALID_PAYLOAD_JSON"));
        var emptyIdEnv = MakeEnv(svc, lease, "tok-empty-id", hs.CurrentSnapshotRevision, "SavePart", PartJson("   "));
        var emptyIdRes = await svc.ExecuteCommandAsync(emptyIdEnv, CancellationToken.None);
        Assert.True(emptyIdRes.Receipt.Outcome == OperationOutcome.NotCommitted && emptyIdRes.ValidationErrors.Contains("INVALID_PART_PAYLOAD"));
        var emptyIdReplayMismatch = await svc.ExecuteCommandAsync(emptyIdEnv with { PayloadJson = PartJson("PART-OTHER") }, CancellationToken.None);
        Assert.True(emptyIdReplayMismatch.Receipt.Outcome == OperationOutcome.Error && emptyIdReplayMismatch.ValidationErrors.Contains(IpcProtocolV1.TokenDigestMismatchCode));

        var saveEnv = MakeEnv(svc, lease, "tok-save-1", hs.CurrentSnapshotRevision, "SavePart", PartJson("PART-101", 90.0, forgedCorrMm: 1.75));
        var saveRes = await svc.ExecuteCommandAsync(saveEnv, CancellationToken.None);
        var snap1 = ParseSnap(saveRes.SnapshotJson);
        var bend1 = Assert.Single(Assert.Single(snap1.Parts).Bends);
        var calc1 = bend1.Calculation!;
        Assert.True(saveRes.Receipt.Outcome == OperationOutcome.Committed && snap1.MachineReady && snap1.ActivePartId == "PART-101" && bend1.DepthCorrectionMm == 0.0);
        Assert.True(calc1.Status == CalculationStatus.CalculatedSim && calc1.CrowningMm is null && calc1.PenetrationDepthMm == 9.1 && calc1.ForceAdvisory!.Badge == ForceAdvisoryDto.RequiredBadge);
        Assert.True(snap1.CurrentScene is not null && snap1.CurrentScene.CollisionBadge == RenderSceneDto.RequiredCollisionBadge && snap1.CurrentScene.Polygons2D.Count >= 5);
        Assert.Equal(saveRes.Receipt, svc.HandleInspect(new InspectOperationRequest(lease, "tok-save-1")).Receipt);

        var langRes = await Exec(svc, lease, "tok-lang-1", saveRes.CurrentSnapshotRevision, "SetLanguage", "{\"languageCode\":\"EN\"}");
        var snap2 = ParseSnap(langRes.SnapshotJson);
        Assert.True(langRes.Receipt.Outcome == OperationOutcome.Committed && snap2.LanguageCode == "EN" && snap2.MachineReady && Equals(calc1, Assert.Single(Assert.Single(snap2.Parts).Bends).Calculation));
        var modeRes = await Exec(svc, lease, "tok-mode-1", langRes.CurrentSnapshotRevision, "SetOperatingMode", "{\"mode\":\"SEMI\"}");
        Assert.Equal("SEMI", ParseSnap(modeRes.SnapshotJson).OperatingMode);

        var staleEnv = MakeEnv(svc, lease, "tok-stale-1", hs.CurrentSnapshotRevision, "SetLanguage", "{\"languageCode\":\"VI\"}");
        var staleRes = await svc.ExecuteCommandAsync(staleEnv, CancellationToken.None);
        Assert.True(staleRes.Receipt.Outcome == OperationOutcome.NotCommitted && staleRes.ValidationErrors.Contains(IpcProtocolV1.RevisionConflictCode));
        Assert.Equal(OperationOutcome.NotCommitted, (await svc.ExecuteCommandAsync(staleEnv, CancellationToken.None)).Receipt.Outcome);
        var staleMutated = await svc.ExecuteCommandAsync(staleEnv with { PayloadJson = "{\"languageCode\":\"EN\"}" }, CancellationToken.None);
        Assert.True(staleMutated.Receipt.Outcome == OperationOutcome.Error && staleMutated.ValidationErrors.Contains(IpcProtocolV1.TokenDigestMismatchCode));

        Assert.Equal(saveRes.Receipt, (await svc.ExecuteCommandAsync(saveEnv, CancellationToken.None)).Receipt);
        var tamperedRes = await svc.ExecuteCommandAsync(saveEnv with { PayloadJson = PartJson("PART-999") }, CancellationToken.None);
        Assert.True(tamperedRes.Receipt.Outcome == OperationOutcome.Error && tamperedRes.ValidationErrors.Contains(IpcProtocolV1.TokenDigestMismatchCode));
        var bindRes = await svc.ExecuteCommandAsync(saveEnv with { Token = "tok-bind-err", Binding = new SessionBinding(svc.MachineId, "Y1Y2", "other-sess", svc.CurrentBootId) }, CancellationToken.None);
        Assert.True(bindRes.Receipt.Outcome == OperationOutcome.Error && bindRes.ValidationErrors.Contains("SESSION_BINDING_MISMATCH"));
    }

    [Fact]
    public async Task TransportCommand_CycleCounting_DisconnectUnknownAndInspectReconcile()
    {
        var tx = new FakeAppTransport();
        using var svc = new CoreApplicationService("M-TX-01", NewTempDbPath(), tx, () => 1_000);
        var hs = svc.HandleHandshake(HsReq("hmi-tx"));
        string lease = hs.LeaseId!;
        var saveRes = await Exec(svc, lease, "tok-tx-part", hs.CurrentSnapshotRevision, "SavePart", PartJson());
        tx.AutoAdvanceSeq = false; tx.TelemetrySeq = 42;
        var cyc1 = await Exec(svc, lease, "tok-cyc-1", saveRes.CurrentSnapshotRevision, "TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}");
        var stats1 = ParseSnap(cyc1.SnapshotJson).Statistics!;
        Assert.True(cyc1.Receipt.Outcome == OperationOutcome.Committed && stats1.LifetimeBends == 1 && stats1.PeriodBends == 1 && stats1.SessionBends == 1);
        var hbSameSeq = await Exec(svc, lease, "tok-cyc-dup", cyc1.CurrentSnapshotRevision, "TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}");
        var dupStart = await Exec(svc, lease, "tok-cyc-dup2", hbSameSeq.CurrentSnapshotRevision, "TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}");
        Assert.Equal(1L, ParseSnap(dupStart.SnapshotJson).Statistics!.LifetimeBends);

        tx.NextException = new TimeoutException("Simulated transport link loss");
        var dropRes = await Exec(svc, lease, "tok-tx-drop", dupStart.CurrentSnapshotRevision, "TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}");
        var dropSnap = ParseSnap(dropRes.SnapshotJson);
        var pb12Msg = Assert.Single(dropSnap.Messages);
        Assert.True(dropRes.Receipt.Outcome == OperationOutcome.Unknown && dropRes.CurrentSnapshotRevision > dupStart.CurrentSnapshotRevision && !dropSnap.MachineReady && !pb12Msg.Acknowledged);

        var hsReconnect = svc.HandleHandshake(HsReq("hmi-tx", svc.CurrentBootId, dropRes.CurrentSnapshotRevision));
        lease = hsReconnect.LeaseId!;
        Assert.Contains(hsReconnect.PendingOperations, op => op.Token == "tok-tx-drop" && op.Outcome == OperationOutcome.Unknown);
        Assert.Equal(OperationOutcome.NotCommitted, (await svc.HandleInspectAsync(new InspectOperationRequest(lease, "tok-tx-drop"))).Receipt!.Outcome);
        Assert.Equal(saveRes.Receipt, svc.HandleInspect(new InspectOperationRequest(lease, "tok-tx-part")).Receipt);
        var hsClean = svc.HandleHandshake(HsReq("hmi-tx", svc.CurrentBootId, dropRes.CurrentSnapshotRevision));
        Assert.Empty(hsClean.PendingOperations);
        var ackSnap = ParseSnap((await Exec(svc, hsClean.LeaseId!, "tok-ack-1", hsClean.CurrentSnapshotRevision, "AcknowledgeMessage", $"{{\"messageId\":\"{pb12Msg.MessageId}\"}}")).SnapshotJson);
        Assert.True(Assert.Single(ackSnap.Messages).Acknowledged && !ackSnap.MachineReady && ackSnap.Statistics!.LifetimeBends == 1);
        var resetSnap = ParseSnap((await Exec(svc, hsClean.LeaseId!, "tok-rst-1", ackSnap.SnapshotRevision, "TransportCommand", "{\"operation\":\"ResetFaults\",\"parametersJson\":\"{}\"}")).SnapshotJson);
        Assert.True(resetSnap.MachineReady);
    }

    [Fact]
    public async Task ApplyAngleCorrection_FlywheelSimDemo_StaleDepthAndDurableRestartFromSqlite()
    {
        var dbPath = NewTempDbPath();
        double savedDepthCorr; long preRestartRev;
        using (var svc1 = new CoreApplicationService("M-FLY-01", dbPath, new FakeAppTransport(), () => 2_000, MachineProfileKind.SingleY))
        {
            var hs1 = svc1.HandleHandshake(HsReq("hmi-fly"));
            var rSave = await Exec(svc1, hs1.LeaseId!, "tok-p1", hs1.CurrentSnapshotRevision, "SavePart", PartJson(), "Y");
            var rCyc = await Exec(svc1, hs1.LeaseId!, "tok-c1", rSave.CurrentSnapshotRevision, "TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}", "Y");
            Assert.Equal(1L, ParseSnap(rCyc.SnapshotJson).Statistics!.LifetimeBends);

            var rStaleDepth = await Exec(svc1, hs1.LeaseId!, "tok-corr-stale", rCyc.CurrentSnapshotRevision, "ApplyAngleCorrection", "{\"partId\":\"PART-101\",\"bendIndex\":1,\"observationId\":\"OBS-101\",\"measuredAngleDeg\":92.0,\"measuredLocation\":\"CENTER\",\"observedAppliedDepthMm\":8.5}", "Y");
            Assert.True(rStaleDepth.Receipt.Outcome == OperationOutcome.NotCommitted && rStaleDepth.ValidationErrors.Contains("STALE_OBSERVED_APPLIED_DEPTH"));

            var rCorr = await Exec(svc1, hs1.LeaseId!, "tok-corr-1", rCyc.CurrentSnapshotRevision, "ApplyAngleCorrection", "{\"partId\":\"PART-101\",\"bendIndex\":1,\"observationId\":\"OBS-101\",\"measuredAngleDeg\":92.0,\"measuredLocation\":\"CENTER\",\"observedAppliedDepthMm\":9.1}", "Y");
            var corrBend = Assert.Single(Assert.Single(ParseSnap(rCorr.SnapshotJson).Parts).Bends);
            Assert.True(rCorr.Receipt.Outcome == OperationOutcome.Committed && corrBend.DepthCorrectionMm > 0.0 && corrBend.Calculation!.Status == CalculationStatus.CalculatedSim);
            savedDepthCorr = corrBend.DepthCorrectionMm; preRestartRev = rCorr.CurrentSnapshotRevision;

            var flyObs = Assert.Single(svc1.FlywheelStore.ListObservations());
            Assert.True(flyObs.ExportSchema == FlywheelExportRecordDto.RequiredExportSchema && flyObs.Origin == "SIM_DEMO" && flyObs.ObservationId == "OBS-101" && flyObs.MeasuredAngleUnloadedDeg == 92.0);
            Assert.Empty(svc1.FlywheelStore.QueryPhysicalCalibrationRecords());
            var rDupObs = await Exec(svc1, hs1.LeaseId!, "tok-corr-dup", rCorr.CurrentSnapshotRevision, "ApplyAngleCorrection", "{\"partId\":\"PART-101\",\"bendIndex\":1,\"observationId\":\"OBS-101\",\"measuredAngleDeg\":94.0,\"measuredLocation\":\"CENTER\",\"observedAppliedDepthMm\":9.1}", "Y");
            Assert.True(rDupObs.Receipt.Outcome == OperationOutcome.NotCommitted && svc1.FlywheelStore.ListObservations().Count == 1);
        }

        using var svc2 = new CoreApplicationService("M-FLY-01", dbPath, new FakeAppTransport(), () => 2_000, MachineProfileKind.SingleY);
        var hs2 = svc2.HandleHandshake(HsReq("hmi-fly"));
        var restoredSnap = ParseSnap(hs2.FullStateSnapshotJson);
        var restoredBend = Assert.Single(Assert.Single(restoredSnap.Parts).Bends);
        Assert.True(hs2.Accepted && hs2.CurrentSnapshotRevision > preRestartRev && restoredSnap.ActivePartId == "PART-101" && restoredSnap.Statistics!.LifetimeBends == 1 && restoredBend.DepthCorrectionMm == savedDepthCorr);
        Assert.Equal("OBS-101", Assert.Single(svc2.FlywheelStore.ListObservations("SIM_DEMO")).ObservationId);

        var dupAfterRestart = await Exec(svc2, hs2.LeaseId!, "tok-corr-dup-restart", hs2.CurrentSnapshotRevision, "ApplyAngleCorrection", $"{{\"partId\":\"PART-101\",\"bendIndex\":1,\"observationId\":\"OBS-101\",\"measuredAngleDeg\":91.5,\"measuredLocation\":\"CENTER\",\"observedAppliedDepthMm\":{restoredBend.Calculation!.PenetrationDepthMm!.Value.ToString(CultureInfo.InvariantCulture)}}}", "Y");
        Assert.True(dupAfterRestart.Receipt.Outcome == OperationOutcome.NotCommitted && dupAfterRestart.ValidationErrors.Contains("DUPLICATE_OBSERVATION_ID"));
        var geomChanged = await Exec(svc2, hs2.LeaseId!, "tok-geom-scrub", hs2.CurrentSnapshotRevision, "SavePart", PartJson("PART-101", angleDeg: 105.0, forgedCorrMm: savedDepthCorr), "Y");
        Assert.Equal(0.0, Assert.Single(Assert.Single(ParseSnap(geomChanged.SnapshotJson).Parts).Bends).DepthCorrectionMm);
    }
}
