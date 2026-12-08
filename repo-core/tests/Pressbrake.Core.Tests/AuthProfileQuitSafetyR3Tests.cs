using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Core;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Pressbrake.Core.Tests;

public sealed class AuthProfileQuitSafetyR3Tests
{
    private sealed class EdgeControlledTransport : ITransport
    {
        public string Phase { get; set; } = "Idle";
        public long Seq { get; set; } = 1;
        public Task<TransportReceipt> SendCommandAsync(TransportCommand cmd, CancellationToken ct) { Seq++; return Task.FromResult(new TransportReceipt(cmd.CommandSequence, cmd.Token, true, null, 1)); }
        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct) => Task.FromResult(new TelemetryFrame(1, Seq, Seq * 20, Seq * 20, "VALID_SIM", Phase, Phase is "Idle" or "Completed" or "Stopped", []));
    }

    private static string NewTempDbPath() { string d = Path.Combine(Path.GetTempPath(), "pb-b3-u2b-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); return Path.Combine(d, "core.db"); }
    private static string NewPipeName() => "pb-u2b-ipc-" + Guid.NewGuid().ToString("N");
    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
    private static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions)!;
    private static FullStateSnapshotDto Snap(CommandResult r) => FromJson<FullStateSnapshotDto>(r.SnapshotJson!);
    private static T Data<T>(CommandResult r) => FromJson<T>(CoreApplicationService.ExtractDataJson(r)!);
    private static PartProgramDto MakePartDto(string id = "PART-PROF-01", double angCorr = 0.0, double depthCorr = 0.0) => new(id, "Profile Bracket", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", true, [new BendStepDto(1, 90.0, 500.0, 50.0, 0.0, 150.0, 350.0, 20.0, 10.0, 200, angCorr, depthCorr, null, null, 1, null, null)]);
    private static async Task<NamedPipeClientStream> ConnectPipeAsync(string pipeName, CancellationToken ct) { var c = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous); await c.ConnectAsync(15_000, ct); return c; }
    private static async Task<IpcFrameEnvelope> RoundTripAsync(Stream s, IpcFrameKind kind, long seq, object payload, CancellationToken ct) { await IpcFrameCodec.WriteFrameAsync(s, new IpcFrameEnvelope(kind, seq, ToJson(payload)), ct); return (await IpcFrameCodec.ReadFrameAsync(s, ct))!; }

    [Fact, Trait("SafetyGroup", "Unit")]
    public async Task Unit_FirstBootAuth_ProfileSwitchRevalidation_LogsStatsParameters_AndTwoPhaseQuitSim()
    {
        foreach (var badSeed in new string[][] { ["--dev-seed=WRONG"], ["--dev-seed="], ["--dev-seed"] })
        {
            using var so = new StringWriter(); using var se = new StringWriter();
            Assert.Equal(2, await CoreDaemonRunner.RunAsync(badSeed, so, se, CancellationToken.None));
            Assert.True(so.ToString().Length == 0 && se.ToString().Contains("DEV_SEED_FORBIDDEN", StringComparison.Ordinal));
        }
        Assert.Equal("DEV_SEED_FORBIDDEN", Assert.Throws<DomainException>(() => new CoreApplicationService("PB-BAD-SEED", NewTempDbPath(), new CoreFakeTransport("PB-BAD-SEED"), devSeedFlag: "BAD")).ErrorCode);
        using var cts = new CancellationTokenSource(25_000);
        string dbPath = NewTempDbPath(), pipe1 = NewPipeName(); long mono = 1_000, seq = 1;

        using (var app1 = new CoreApplicationService("PB-U2B-01", dbPath, new CoreFakeTransport("PB-U2B-01"), () => mono))
        await using (var srv1 = new LocalIpcServer(app1, pipe1))
        {
            srv1.Start(cts.Token);
            await using var c1 = await ConnectPipeAsync(pipe1, cts.Token);
            var hs1 = FromJson<HandshakeResponse>((await RoundTripAsync(c1, IpcFrameKind.HandshakeRequest, seq++, new HandshakeRequest(ProtocolVersion.Current, "hmi-u2b", null, null), cts.Token)).PayloadJson);
            string lease = hs1.LeaseId!; var initSnap = FromJson<FullStateSnapshotDto>(hs1.FullStateSnapshotJson!);
            Assert.True(hs1.Accepted && initSnap.Auth.FirstBootPinRequired && initSnap.Auth.Role == UserRole.Operator && !initSnap.Auth.ServiceKeyPresent);

            async Task<CommandResult> Send1Async(string action, object? payload = null, string? explicitToken = null, long? explicitRev = null)
            {
                string prof = app1.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2", pJson = payload is null ? "{}" : payload is string s ? s : ToJson(payload);
                var env = new CommandEnvelope(explicitToken ?? $"tok-u1-{seq}", ProtocolVersion.Current, new SessionBinding(app1.MachineId, prof, lease, app1.CurrentBootId), explicitRev ?? app1.CurrentSnapshotRevision, lease, action, pJson);
                return FromJson<CommandResult>((await RoundTripAsync(c1, IpcFrameKind.CommandEnvelope, seq++, env, cts.Token)).PayloadJson);
            }

            Assert.Contains(IpcProtocolV1.FirstBootPinRequiredCode, (await Send1Async("AuthUnlockSetup", new { Pin = "2468" })).ValidationErrors);
            var savePart = await Send1Async("SavePart", MakePartDto());
            Assert.True(savePart.Receipt.Outcome == OperationOutcome.Committed && Snap(savePart).MachineReady && !Assert.Single(Snap(savePart).Parts).ValidationRequired);
            await Send1Async("TransportCommand", new { Operation = "SetPedal", ParametersJson = "{\"pedal\":\"DownBend\"}" });
            await Send1Async("TransportCommand", new { Operation = "StartCycle", ParametersJson = "{}" });
            for (int i = 0; i < 4; i++) await Send1Async("TransportCommand", new { Operation = "Heartbeat", ParametersJson = "{}" });
            var relRes = await Send1Async("TransportCommand", new { Operation = "SetPedal", ParametersJson = "{\"pedal\":\"Released\"}" });
            Assert.True(Snap(relRes).Statistics!.LifetimeBends == 1 && Snap(relRes).Statistics!.PeriodBends == 1 && Snap(relRes).Statistics!.LifetimePowerMs > 0);

            var prov = await Send1Async("AuthProvisionFirstBoot", new { SetupPin = "246810", ServicePin = "975312", ServiceKeyToken = "SVC-KEY-R3-UNIT-01" });
            Assert.True(prov.Receipt.Outcome == OperationOutcome.Committed && !Snap(prov).Auth.FirstBootPinRequired && Snap(prov).Auth.Role == UserRole.Operator);
            Assert.True(app1.Auth.PrepareUnlockSetup("246810", mono, "2026-11-23T06:00:00Z").Succeeded && app1.CurrentAuthRole == UserRole.Operator);
            Assert.Contains("AUTH_INVALID_CREDENTIALS", (await Send1Async("AuthUnlockSetup", new { Pin = "000000" })).ValidationErrors);
            var reloadedLogs = new EventCursorService("PB-U2B-01", MachineProfileKind.DualY1Y2, new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath)));
            Assert.Contains(reloadedLogs.QuerySnapshot(UserRole.Service, 0, 20).Value!.Items, x => x.Code == "AUTH_UNLOCK_FAILED");
            var roStore = new SqliteAtomicStore(new SqliteStoreContext(dbPath, 1, true, dbPath, "sim-ro", false, dbPath));
            Assert.True(new AuthService(roStore).PrepareUnlockSetup("246810", mono, "2026-11-23T06:00:00Z").ErrorCode == SqliteDatabaseManager.ReadOnlyMigrationFallbackCode && !new EventCursorService("PB-U2B-01", MachineProfileKind.DualY1Y2, roStore).PersistDiagnosticLog("X", "WARN", "AUTH", "ro", "2026-11-23T06:00:00Z", true));

            long unlockExpRev = app1.CurrentSnapshotRevision; string rawUnlockJson = ToJson(new { Pin = "246810" });
            var unSetup = await Send1Async("AuthUnlockSetup", rawUnlockJson, explicitToken: "tok-auth-hmac-1", explicitRev: unlockExpRev);
            Assert.True(unSetup.Receipt.Outcome == OperationOutcome.Committed && Snap(unSetup).Auth.Role == UserRole.Setup && Snap(unSetup).Auth.ExpiresAtMonoMs == mono + AuthService.AutoLockTimeoutMs);
            Assert.NotEqual(RequestKey.Create("tok-auth-hmac-1", "RUNTIME_STATE:GLOBAL", "AuthUnlockSetup", $"{unlockExpRev}\n{rawUnlockJson}").RequestDigest, app1.Store.InspectOperation("tok-auth-hmac-1")!.Value.Receipt.RequestDigest);
            Assert.Equal(unSetup.Receipt, (await Send1Async("AuthUnlockSetup", rawUnlockJson, explicitToken: "tok-auth-hmac-1", explicitRev: unlockExpRev)).Receipt);
            Assert.Contains(IpcProtocolV1.TokenDigestMismatchCode, (await Send1Async("AuthUnlockSetup", ToJson(new { Pin = "999999" }), explicitToken: "tok-auth-hmac-1", explicitRev: unlockExpRev)).ValidationErrors);
            Assert.Contains(IpcProtocolV1.AuthRoleForbiddenCode, (await Send1Async("SwitchMachineProfile", new { TargetProfile = "Y" })).ValidationErrors);

            for (int k = 0; k < 300; k++) { mono += 2_000; Assert.NotNull(app1.HandleHeartbeat(new HeartbeatPing(lease, mono)).Pong); }
            Assert.Equal(UserRole.Operator, app1.CurrentAuthRole);
            var unSvc = await Send1Async("AuthUnlockService", new { Pin = "975312", ServiceKeyToken = "SVC-KEY-R3-UNIT-01" });
            Assert.True(unSvc.Receipt.Outcome == OperationOutcome.Committed && Snap(unSvc).Auth.Role == UserRole.Service && Snap(unSvc).Auth.ServiceKeyPresent);
            Assert.True(app1.Auth.PrepareLockToOperator("2026-11-23T06:05:00Z").Succeeded && app1.CurrentAuthRole == UserRole.Service);
            Assert.Equal(OperationOutcome.Committed, (await Send1Async("AuthChangePin", new { TargetRole = UserRole.Setup, CurrentPin = "975312", NewPin = "445566" })).Receipt.Outcome);

            double nomDepth = Snap(savePart).Parts[0].Bends[0].Calculation!.PenetrationDepthMm!.Value;
            var corr1 = await Send1Async("ApplyAngleCorrection", new { PartId = "PART-PROF-01", BendIndex = 1, ObservationId = "OBS-DIE-1", MeasuredAngleDeg = 92.0, MeasuredLocation = "CENTER", ObservedAppliedDepthMm = nomDepth });
            var corrBend1 = Snap(corr1).Parts[0].Bends[0];
            Assert.True(corr1.Receipt.Outcome == OperationOutcome.Committed && corrBend1.DepthCorrectionMm > 0.0 && corrBend1.AngleCorrectionDeg != 0.0);
            var editDie = await Send1Async("SaveDie", new DieDto("DIE-V24-88", "Standard Die V24 Rev2", 1, 24.0, 60.0, 2.0, 88.0, 80.0, true, "DEMO"));
            var partAfterDie = Assert.Single(Snap(editDie).Parts);
            Assert.True(editDie.Receipt.Outcome == OperationOutcome.Committed && partAfterDie.ValidationRequired && partAfterDie.Bends[0].DepthCorrectionMm == 0.0 && partAfterDie.Bends[0].AngleCorrectionDeg == 0.0 && partAfterDie.Bends[0].Calculation is null && !Snap(editDie).MachineReady);
            var resaveAfterDie = await Send1Async("SavePart", MakePartDto("PART-PROF-01", corrBend1.AngleCorrectionDeg, corrBend1.DepthCorrectionMm));
            var resavedBend = Assert.Single(Snap(resaveAfterDie).Parts).Bends[0];
            Assert.True(resaveAfterDie.Receipt.Outcome == OperationOutcome.Committed && !Snap(resaveAfterDie).Parts[0].ValidationRequired && resavedBend.DepthCorrectionMm == 0.0 && resavedBend.AngleCorrectionDeg == 0.0);
            var corr2 = await Send1Async("ApplyAngleCorrection", new { PartId = "PART-PROF-01", BendIndex = 1, ObservationId = "OBS-PROF-2", MeasuredAngleDeg = 92.0, MeasuredLocation = "CENTER", ObservedAppliedDepthMm = resavedBend.Calculation!.PenetrationDepthMm!.Value });
            Assert.True(Snap(corr2).Parts[0].Bends[0].DepthCorrectionMm > 0.0);

            app1.Owners.SetDirty(OwnerRegistry.PartOwner, true);
            Assert.Contains("DIRTY_OWNER_BLOCKED", (await Send1Async("SwitchMachineProfile", new { TargetProfile = "Y" })).ValidationErrors);
            app1.Owners.SetDirty(OwnerRegistry.PartOwner, false);
            var swRes = await Send1Async("SwitchMachineProfile", new { TargetProfile = "Y" });
            var swSnap = Snap(swRes); var invPart = Assert.Single(swSnap.Parts); var y2 = Assert.Single(swSnap.LatestTelemetry!.Axes, a => a.AxisId == "Y2");
            Assert.True(swRes.Receipt.Outcome == OperationOutcome.Committed && swSnap.Profile.Kind == MachineProfileKind.SingleY && swSnap.Profile.ProfileRevision == 2 && swSnap.Profile.DatumY0RightMm is null);
            Assert.True(invPart.ValidationRequired && invPart.Bends[0].DepthCorrectionMm == 0.0 && invPart.Bends[0].AngleCorrectionDeg == 0.0 && invPart.Bends[0].Calculation is null && swSnap.CurrentScene is null && !swSnap.MachineReady && y2.Quality == "UNMAPPED");

            var sysInfo = Data<SystemInfoDto>(await Send1Async("SystemGetInfo"));
            Assert.True(!sysInfo.HardwareAuthorized && sysInfo.ControllerMode == "SMC606_SIM");
            var stReset = await Send1Async("StatisticsResetPeriod", new { ConfirmationText = "RESET" });
            Assert.True(stReset.Receipt.Outcome == OperationOutcome.Committed && Snap(stReset).Statistics!.LifetimeBends == 1 && Snap(stReset).Statistics!.PeriodBends == 0);

            Assert.True(app1.Events.PersistDiagnosticLog("USER_DIAG_NOTE", "INFO", "HMI", "Unprotected note", "2026-11-23T06:10:00Z", isProtected: false));
            long unprotSeq = Assert.Single(Data<ServiceLogQueryResult>(await Send1Async("ServiceLogsQuery", new { PageIndex = 0, PageSize = 20 })).Items, x => x.Code == "USER_DIAG_NOTE").SequenceId;
            var overflowQ = Data<ServiceLogQueryResult>(await Send1Async("ServiceLogsQuery", new { PageIndex = int.MaxValue, PageSize = 64 }));
            Assert.True(overflowQ.TotalMatched >= 3 && overflowQ.Items.Count == 0);
            app1.Journal.MarkUnknown(new OperationReceipt("tok-pend-log", OperationOutcome.Unknown, 1, null, "sha256:pend"));
            Assert.Contains("PENDING_OPERATION_BLOCKED", (await Send1Async("ServiceLogsDelete", new { SequenceId = unprotSeq, ConfirmationText = "DELETE" })).ValidationErrors);
            Assert.Contains("PENDING_OPERATION_BLOCKED", (await Send1Async("ServiceLogsRotate", new { KeepLatestUnprotectedCount = 1 })).ValidationErrors);
            _ = app1.Journal.ResolveFromStorage(app1.Store, "tok-pend-log");
            var delLog = await Send1Async("ServiceLogsDelete", new { SequenceId = unprotSeq, ConfirmationText = "DELETE" });
            Assert.True(delLog.Receipt.Outcome == OperationOutcome.Committed && Data<int>(delLog) == 1);
            Assert.DoesNotContain(Data<ServiceLogQueryResult>(await Send1Async("ServiceLogsQuery", new { PageIndex = 0, PageSize = 20 })).Items, x => x.SequenceId == unprotSeq);
            string logsExp = CoreApplicationService.ExtractDataJson(await Send1Async("ServiceLogsExport", new { }))!;
            Assert.True(logsExp.Contains("DEMO_SERVICE_LOGS/1", StringComparison.Ordinal) && logsExp.Contains("\"ProfileCode\":\"Y\"", StringComparison.Ordinal));
            Assert.Equal(OperationOutcome.Committed, (await Send1Async("ServiceLogsRotate", new { KeepLatestUnprotectedCount = 1 })).Receipt.Outcome);

            Assert.Contains("REAL_PARAMETERS_NO_SCHEMA_LOCKED", (await Send1Async("ParametersWriteReal")).ValidationErrors);
            Assert.True(Data<DemoParametersPreview>(await Send1Async("ParametersPreviewDemo", new { ExpectedDemoRevision = 1L, DemoLabel = "R3-DEMO", DemoTimeoutMs = "2200", DemoModeEnum = "B" })).WillRequireRestart);
            var apDemo = await Send1Async("ParametersApplyDemo", new { ExpectedDemoRevision = 1L, DemoLabel = "R3-DEMO", DemoTimeoutMs = "2200", DemoModeEnum = "B" });
            Assert.True(apDemo.Receipt.Outcome == OperationOutcome.Committed && Snap(apDemo).ParametersQuit!.RestartRequired && Snap(apDemo).ParametersQuit!.DemoModeEnum == "A");
            Assert.Contains("RESTART_REQUIRED_BEFORE_VERIFY", (await Send1Async("ParametersVerifyReadback")).ValidationErrors);
        }

        string pipe2 = NewPipeName();
        using (var app2 = new CoreApplicationService("PB-U2B-01", dbPath, new CoreFakeTransport("PB-U2B-01"), () => mono))
        await using (var srv2 = new LocalIpcServer(app2, pipe2))
        {
            srv2.Start(cts.Token);
            await using var c2 = await ConnectPipeAsync(pipe2, cts.Token);
            var hs2 = await app2.HandleHandshakeAsync(new HandshakeRequest(ProtocolVersion.Current, "hmi-u2b", null, null), cts.Token);
            string lease2 = hs2.LeaseId!; var bootSnap = FromJson<FullStateSnapshotDto>(hs2.FullStateSnapshotJson!);
            Assert.True(bootSnap.Profile.Kind == MachineProfileKind.SingleY && bootSnap.Profile.ProfileRevision == 2 && !bootSnap.Auth.FirstBootPinRequired && bootSnap.ParametersQuit!.RestartRequired && !bootSnap.MachineReady);

            async Task<CommandResult> Send2Async(string action, object? payload = null, string? overrideLease = null)
            {
                string l = overrideLease ?? lease2, pJson = payload is null ? "{}" : payload is string s ? s : ToJson(payload);
                var env = new CommandEnvelope($"tok-u2-{seq}", ProtocolVersion.Current, new SessionBinding(app2.MachineId, "Y", l, app2.CurrentBootId), app2.CurrentSnapshotRevision, l, action, pJson);
                return FromJson<CommandResult>((await RoundTripAsync(c2, IpcFrameKind.CommandEnvelope, seq++, env, cts.Token)).PayloadJson);
            }

            Assert.Equal(OperationOutcome.Committed, (await Send2Async("AuthUnlockService", new { Pin = "975312", ServiceKeyToken = "SVC-KEY-R3-UNIT-01" })).Receipt.Outcome);
            var verDemo = await Send2Async("ParametersVerifyReadback");
            Assert.True(verDemo.Receipt.Outcome == OperationOutcome.Committed && !Snap(verDemo).ParametersQuit!.RestartRequired && Snap(verDemo).ParametersQuit!.DemoModeEnum == "B" && Snap(verDemo).ParametersQuit!.DemoLabel == "R3-DEMO");
            Assert.Contains("SYSTEM_MATERIAL_READONLY", (await Send2Async("SaveMaterial", new MaterialDto("MAT-S235-3MM", "Sys", 1, 420, 210, 0.44, true, "DEMO"))).ValidationErrors);
            Assert.Equal(OperationOutcome.Committed, (await Send2Async("SaveMaterial", new MaterialDto("MAT-CUST-01", "Alu 5052", 1, 230, 70, 0.42, true, "DEMO"))).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await Send2Async("SavePunch", new PunchDto("PUNCH-CUST-01", "Custom Punch", 1, 110, 1.2, 86, 45, true, "CUSTOM"))).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await Send2Async("SaveDie", new DieDto("DIE-CUST-01", "Custom Die", 1, 16, 60, 1.5, 88, 70, true, "CUSTOM"))).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await Send2Async("DeletePart", new { PartId = "PART-PROF-01" })).Receipt.Outcome);
            Assert.Empty(Snap(await Send2Async("QuitCancel")).Parts);

            var blockedTicket = Data<QuitTicket>(await Send2Async("QuitPrepare"));
            var directBlocked = await app2.ParametersQuit.ConfirmQuitAsync(blockedTicket.TicketId, UserRole.Service, app2.CurrentBootId, true, [], false,
                releaseOwnership: () => { app2.LeaseManager.ReleaseLease(lease2); app2.Owners.SetDirty(OwnerRegistry.PartOwner, true); return true; },
                recheckAfterReleaseAsync: _ => Task.FromResult<(UserRole, string?, bool, IReadOnlyList<string>?, bool)>((UserRole.Service, app2.CurrentBootId, true, app2.Owners.GetDirtyOwners(), false)), cts.Token);
            Assert.True(!directBlocked.Succeeded && directBlocked.ErrorCode == "DIRTY_OWNER_BLOCKED" && app2.ParametersQuit.QuitLifecyclePhase == "RELEASED_WAIT_GATES" && !app2.LeaseManager.IsValidActiveLease(lease2, mono));
            app2.Owners.SetDirty(OwnerRegistry.PartOwner, false);

            var raceTicket = app2.ParametersQuit.PrepareQuit(UserRole.Service, app2.CurrentBootId, true, [], false).Value!;
            var raceRes = await app2.ParametersQuit.ConfirmQuitAsync(raceTicket.TicketId, UserRole.Service, app2.CurrentBootId, true, [], false,
                releaseOwnership: () => { app2.ParametersQuit.ResetForNewSession(); return true; },
                recheckAfterReleaseAsync: _ => Task.FromResult<(UserRole, string?, bool, IReadOnlyList<string>?, bool)>((UserRole.Service, app2.CurrentBootId, true, [], false)), cts.Token);
            Assert.True(!raceRes.Succeeded && raceRes.ErrorCode == "STALE_QUIT_TICKET" && app2.ParametersQuit.QuitLifecyclePhase == "OPEN");

            lease2 = (await app2.HandleHandshakeAsync(new HandshakeRequest(ProtocolVersion.Current, "hmi-u2b-reacquire", null, null), cts.Token)).LeaseId!;
            var ticket = Data<QuitTicket>(await Send2Async("QuitPrepare"));
            var confQuit = await Send2Async("QuitConfirm", new { ticket.TicketId });
            Assert.True(confQuit.Receipt.Outcome == OperationOutcome.Committed && Snap(confQuit).ParametersQuit!.QuitLifecyclePhase == "CLOSED_SIM" && !app2.LeaseManager.IsValidActiveLease(lease2, mono));
            Assert.Contains(IpcProtocolV1.InvalidLeaseCode, (await Send2Async("SystemGetInfo", overrideLease: lease2)).ValidationErrors);
            var hs3 = FromJson<HandshakeResponse>((await RoundTripAsync(c2, IpcFrameKind.HandshakeRequest, seq++, new HandshakeRequest(ProtocolVersion.Current, "hmi-u2b-reopen", null, null), cts.Token)).PayloadJson);
            Assert.True(hs3.Accepted && FromJson<FullStateSnapshotDto>(hs3.FullStateSnapshotJson!).ParametersQuit!.QuitLifecyclePhase == "OPEN");
            string dump = string.Join('|', app2.Store.ListAuditEntries(500).Select(a => a.RedactedDetail)) + "|" + app2.Store.GetObject(AuthService.CredentialsObjectKind, "GLOBAL")!.PayloadJson;
            foreach (string secret in new[] { "246810", "975312", "445566", "SVC-KEY-R3-UNIT-01" }) Assert.DoesNotContain(secret, dump, StringComparison.Ordinal);
        }

        var edgeTx = new EdgeControlledTransport();
        using (var edgeApp = new CoreApplicationService("PB-EDGE-01", NewTempDbPath(), edgeTx, () => 2_000L, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            Assert.True(edgeApp.Auth.UnlockService("975310", "DEV-SVC-KEY-01", 2_000L).Succeeded);
            string el = edgeApp.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "edge-hmi", null, null)).LeaseId!;
            _ = edgeApp.Events.PrepareAppendDiagnosticLog("STAGE_ONLY", "INFO", "CORE", "not committed", "2026-11-23T06:20:00Z", false);
            Assert.DoesNotContain(edgeApp.Events.QuerySnapshot(UserRole.Service, 0, 20).Value!.Items, x => x.Code == "STAGE_ONLY");
            _ = edgeApp.Events.PrepareTelemetryStatsMutation("2026-11-23T06:20:00Z", new TelemetrySampleInput(1, 50, 1_000, "AUTO", true, false, true));
            Assert.Equal(0L, edgeApp.Events.CaptureStatistics().LifetimeBends);
            edgeTx.Phase = "Completed"; edgeTx.Seq = 5;
            _ = await edgeApp.ExecuteCommandAsync(new CommandEnvelope("tok-edge-chk", ProtocolVersion.Current, new SessionBinding("PB-EDGE-01", "Y1Y2", el, edgeApp.CurrentBootId), edgeApp.CurrentSnapshotRevision, el, "StatisticsResetPeriod", "{\"confirmationText\":\"NOPE\"}"), cts.Token);
            var hbEdge = await edgeApp.ExecuteCommandAsync(new CommandEnvelope("tok-edge-hb", ProtocolVersion.Current, new SessionBinding("PB-EDGE-01", "Y1Y2", el, edgeApp.CurrentBootId), edgeApp.CurrentSnapshotRevision, el, "TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}"), cts.Token);
            Assert.Equal(1L, Snap(hbEdge).Statistics!.LifetimeBends);
        }
    }

    [Fact, Trait("SafetyGroup", "Property")]
    public async Task Property_MonotonicAuthCooldown_ProfileRevision_StatsInvariants_AndEightWorkerContention()
    {
        long mono = 10_000;
        using (var app = new CoreApplicationService("PB-PROP-U2", NewTempDbPath(), new CoreFakeTransport("PB-PROP-U2"), () => mono, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "prop-single", null, null)).LeaseId!;
            app.Auth.LockToOperator();
            for (int i = 0; i < 5; i++) Assert.Equal("AUTH_INVALID_CREDENTIALS", app.Auth.UnlockSetup("0000", mono + i * 5).ErrorCode);
            Assert.Equal("AUTH_COOLDOWN_ACTIVE", app.Auth.UnlockSetup("2468", mono + 10_000).ErrorCode);
            mono += 30_100;
            Assert.True(app.Auth.UnlockService("975310", "DEV-SVC-KEY-01", mono).Succeeded);
            lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "prop-single", null, null)).LeaseId!;
            long prevProfRev = 1;
            for (int s = 0; s < 6; s++)
            {
                app.HandleHeartbeat(new HeartbeatPing(lease, mono));
                string curProf = app.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2", nextProf = curProf == "Y" ? "Y1Y2" : "Y";
                var r = await app.ExecuteCommandAsync(new CommandEnvelope($"tok-ps-{s}", ProtocolVersion.Current, new SessionBinding(app.MachineId, curProf, lease, app.CurrentBootId), app.CurrentSnapshotRevision, lease, "SwitchMachineProfile", ToJson(new { TargetProfile = nextProf })), CancellationToken.None);
                long newProfRev = Snap(r).Profile.ProfileRevision; var st = Snap(r).Statistics!;
                Assert.True(r.Receipt.Outcome == OperationOutcome.Committed && newProfRev == prevProfRev + 1 && st.LifetimeBends >= st.PeriodBends && st.PeriodBends >= 0);
                prevProfRev = newProfRev;
            }
        }

        using var cts = new CancellationTokenSource(25_000); string pipe = NewPipeName();
        using var cApp = new CoreApplicationService("PB-CONT-U2", NewTempDbPath(), new CoreFakeTransport("PB-CONT-U2"), () => 5_000L, devSeedFlag: AuthService.DevSeedRequiredFlag);
        cApp.Auth.UnlockService("975310", "DEV-SVC-KEY-01", 5_000L);
        await using var srv = new LocalIpcServer(cApp, pipe, maxConcurrentSessions: 12); srv.Start(cts.Token);
        string cLease = cApp.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "cont-owner", null, null)).LeaseId!;
        var committedRevs = new ConcurrentBag<long>();
        var workers = Enumerable.Range(0, 8).Select(w => Task.Run(async () =>
        {
            await using var client = await ConnectPipeAsync(pipe, cts.Token);
            for (int step = 0; step < 12; step++)
            {
                _ = await RoundTripAsync(client, IpcFrameKind.HeartbeatPing, step, new HeartbeatPing(cLease, 5_000), cts.Token);
                string prof = cApp.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
                (string act, string pay) = (step % 5) switch
                {
                    0 => ("ServiceLogsQuery", "{\"pageIndex\":0,\"pageSize\":6}"),
                    1 => ("ParametersPreviewDemo", "{\"expectedDemoRevision\":1,\"demoLabel\":\"P-LB\",\"demoTimeoutMs\":\"1500\",\"demoModeEnum\":\"A\"}"),
                    2 => ("SwitchMachineProfile", prof == "Y" ? "{\"targetProfile\":\"Y1Y2\"}" : "{\"targetProfile\":\"Y\"}"),
                    3 => ("QuitPrepare", "{}"),
                    _ => ("QuitCancel", "{}")
                };
                var env = new CommandEnvelope($"tok-cw{w}-s{step}", ProtocolVersion.Current, new SessionBinding(cApp.MachineId, prof, cLease, cApp.CurrentBootId), cApp.CurrentSnapshotRevision, cLease, act, pay);
                var res = FromJson<CommandResult>((await RoundTripAsync(client, IpcFrameKind.CommandEnvelope, step + 100, env, cts.Token)).PayloadJson);
                if (res.Receipt.Outcome == OperationOutcome.Committed && res.Receipt.NewRevision is { } nr && nr != env.ExpectedRevision) committedRevs.Add(nr);
            }
        }, cts.Token)).ToArray();
        await Task.WhenAll(workers);
        Assert.True(committedRevs.Count == committedRevs.Distinct().Count() && cApp.CurrentSnapshotRevision == cApp.Store.GetObject("RUNTIME_STATE", "GLOBAL")!.Revision);
    }

    [Fact, Trait("SafetyGroup", "Fuzz")]
    public async Task Fuzz_1500SeededPayloadsAcrossAuthProfileStatsLogsParametersQuit_ZeroUnhandledAndZeroLeaks()
    {
        var rng = new Random(20261123);
        using var app = new CoreApplicationService("PB-FUZZ-U2", NewTempDbPath(), new CoreFakeTransport("PB-FUZZ-U2"), () => 1_000L, devSeedFlag: AuthService.DevSeedRequiredFlag);
        app.Auth.UnlockService("975310", "DEV-SVC-KEY-01", 1_000L);
        string lease = app.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "fuzz-u2", null, null)).LeaseId!;
        string[] actions = ["AuthProvisionFirstBoot", "AuthUnlockSetup", "AuthUnlockService", "AuthChangePin", "AuthLock", "SwitchMachineProfile", "StatisticsResetPeriod", "ServiceLogsQuery", "ServiceLogsExport", "ServiceLogsDelete", "ServiceLogsRotate", "SystemGetInfo", "ParametersWriteReal", "ParametersPreviewDemo", "ParametersApplyDemo", "ParametersVerifyReadback", "QuitPrepare", "QuitConfirm", "QuitCancel"];
        string[] corpus = ["", "null", "[]", "{broken", "{\"pin\":\"FUZZ-PIN-887766\",\"serviceKeyToken\":\"FUZZ-KEY-TOKEN-99\"}", "{\"demoLabel\":\"bad\\uD800label\",\"demoTimeoutMs\":\"0100\",\"demoModeEnum\":\"Z\",\"expectedDemoRevision\":-9223372036854775808}", "{\"searchText\":\"C:/Users/Admin/x /media/usb/y <script> key FUZZ-KEY-TOKEN-99\",\"pageIndex\":-1,\"pageSize\":999}", "{\"targetProfile\":\"XYZ\"}", "{\"sequenceId\":9223372036854775807,\"confirmationText\":\"NO\"}"];
        for (int i = 0; i < 1_500; i++)
        {
            if (i % 50 == 0) { app.Auth.UnlockService("975310", "DEV-SVC-KEY-01", 1_000L); app.ParametersQuit.ResetForNewSession(); }
            string act = actions[rng.Next(actions.Length)], prof = app.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
            string pay = i % 3 == 0 ? corpus[rng.Next(corpus.Length)] : $"{{\"raw\":\"{rng.Next()}\\u0007\",\"n\":{(i % 2 == 0 ? long.MinValue : long.MaxValue)}}}";
            var env = new CommandEnvelope($"tok-fz-{i}", ProtocolVersion.Current, new SessionBinding(app.MachineId, prof, lease, app.CurrentBootId), app.CurrentSnapshotRevision, lease, act, pay);
            Assert.NotNull((await app.ExecuteCommandAsync(env, CancellationToken.None)).Receipt);
        }
        app.ParametersQuit.ResetForNewSession(); app.Auth.UnlockService("975310", "DEV-SVC-KEY-01", 1_000L);
        string profAfter = app.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
        var okInfo = await app.ExecuteCommandAsync(new CommandEnvelope("tok-fz-recover", ProtocolVersion.Current, new SessionBinding(app.MachineId, profAfter, lease, app.CurrentBootId), app.CurrentSnapshotRevision, lease, "SystemGetInfo", "{}"), CancellationToken.None);
        Assert.Equal(OperationOutcome.Committed, okInfo.Receipt.Outcome);
        string auditBlob = string.Join('|', app.Store.ListAuditEntries(2_000).Select(a => a.RedactedDetail)) + "|" + (app.Events.ExportSnapshot(UserRole.Service).Value ?? string.Empty);
        foreach (string s in new[] { "FUZZ-PIN-887766", "FUZZ-KEY-TOKEN-99", "DEV-SVC-KEY-01" }) Assert.DoesNotContain(s, auditBlob, StringComparison.Ordinal);
    }

    [Fact, Trait("SafetyGroup", "TimingResource")]
    public void TimingResource_Pbkdf2Latency_And2000SequentialLogStatsQuitEvaluations_BoundedTimeAndHeap()
    {
        using var app = new CoreApplicationService("PB-PERF-U2", NewTempDbPath(), new CoreFakeTransport("PB-PERF-U2"), () => 1_000L, devSeedFlag: AuthService.DevSeedRequiredFlag);
        _ = app.Auth.UnlockService("975310", "DEV-SVC-KEY-01", 1_000L);
        var swAuth = Stopwatch.StartNew();
        Assert.True(app.Auth.UnlockService("975310", "DEV-SVC-KEY-01", 1_010L).Succeeded);
        swAuth.Stop(); Assert.True(swAuth.ElapsedMilliseconds < 1_000, $"PBKDF2 elapsed={swAuth.ElapsedMilliseconds}ms");
        long memBefore = GC.GetTotalMemory(forceFullCollection: true); var sw = Stopwatch.StartNew();
        for (int i = 1; i <= 2_000; i++)
        {
            app.Events.AppendDiagnosticLog("PERF_LOG", "INFO", "PERF", $"iter={i} pin=246801 C:/Users/Test/a.txt", "2026-11-23T06:00:00Z");
            app.Events.IngestTelemetrySample(1, i, i * 20L, "AUTO", (i & 1) == 0, false, i % 10 == 0);
            _ = app.Events.CaptureStatistics();
            if (i % 20 == 0) _ = app.Events.QuerySnapshot(UserRole.Service, 0, 6, "iter");
            _ = app.ParametersQuit.PreviewDemoEdit(UserRole.Service, true, false, 1, "PERF-LB", "1500", "A");
            _ = app.ParametersQuit.BuildStateDto(false, []);
        }
        sw.Stop(); long memDelta = Math.Max(0L, GC.GetTotalMemory(forceFullCollection: true) - memBefore);
        var q = app.Events.QuerySnapshot(UserRole.Service, 0, 64).Value!;
        Assert.True(sw.ElapsedMilliseconds < 5_000 && memDelta < 8L * 1024 * 1024 && q.TotalMatched == EventCursorService.MaxCapacity && q.IsFull, $"elapsed={sw.ElapsedMilliseconds}ms, memDelta={memDelta}");
    }
}
