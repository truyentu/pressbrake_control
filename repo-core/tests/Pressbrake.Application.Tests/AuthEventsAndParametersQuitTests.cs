using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Storage.Sqlite;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class AuthEventsAndParametersQuitTests
{
    private static (string DbPath, SqliteAtomicStore Store) CreateStore()
    {
        string dir = Path.Combine(Path.GetTempPath(), "pb-b3-u2a-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir); string dbPath = Path.Combine(dir, "u2a.db");
        return (dbPath, new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath)));
    }

    [Fact]
    public void AuthService_FirstBootPin_Pbkdf2Unlock_TenMinuteMonotonicAutoLock_Cooldown_DevSeedGate_AndZeroPlaintextInSqlite()
    {
        var (dbPath, store) = CreateStore();
        var auth = new AuthService(store);
        Assert.True(auth.FirstBootPinRequired && auth.EvaluateRole(1_000) == UserRole.Operator);
        Assert.Equal(IpcProtocolV1.FirstBootPinRequiredCode, auth.UnlockSetup("2468", 1_000).ErrorCode);
        Assert.Equal(IpcProtocolV1.FirstBootPinRequiredCode, auth.UnlockService("135790", "SVC-KEY-9988", 1_000).ErrorCode);
        Assert.Equal(IpcProtocolV1.FirstBootPinRequiredCode, auth.ChangePin(UserRole.Setup, "2468", "1122", 1_000).ErrorCode);
        Assert.Equal("DEV_SEED_FORBIDDEN", auth.SeedForAutomatedTest("WRONG_FLAG").ErrorCode);
        Assert.Equal("INVALID_PIN_FORMAT", auth.ProvisionFirstBoot("12a4", "135790", "SVC-KEY-9988").ErrorCode);
        Assert.Equal("INVALID_PIN_FORMAT", auth.ProvisionFirstBoot("123456789", "135790", "SVC-KEY-9988").ErrorCode);
        Assert.Equal("SETUP_SERVICE_PIN_MUST_DIFFER", auth.ProvisionFirstBoot("2468", "2468", "SVC-KEY-9988").ErrorCode);
        Assert.Equal("INVALID_SERVICE_KEY_FORMAT", auth.ProvisionFirstBoot("2468", "135790", "short").ErrorCode);

        var prov = auth.ProvisionFirstBoot("246801", "975310", "SVC-TOKEN-ALPHA99");
        Assert.True(prov.Succeeded && !auth.FirstBootPinRequired && auth.EvaluateRole(1_000) == UserRole.Operator);
        Assert.Equal("ALREADY_PROVISIONED", auth.ProvisionFirstBoot("1111", "2222", "SVC-TOKEN-ALPHA99").ErrorCode);

        long epoch0 = auth.AuthEpoch;
        var uSetup = auth.UnlockSetup("246801", 10_000);
        Assert.True(uSetup.Succeeded && uSetup.Value!.Role == UserRole.Setup && uSetup.Value.ExpiresAtMonoMs == 610_000 && !uSetup.Value.ServiceKeyPresent && auth.AuthEpoch > epoch0);
        Assert.Equal(UserRole.Setup, auth.EvaluateRole(609_999));
        Assert.Equal(UserRole.Operator, auth.EvaluateRole(610_000));
        Assert.Null(auth.CaptureSession(610_000).ExpiresAtMonoMs);

        Assert.True(auth.UnlockSetup("246801", 700_000).Succeeded);
        auth.TouchActivity(1_000_000);
        Assert.Equal(UserRole.Setup, auth.EvaluateRole(1_599_999));
        Assert.Equal("AUTH_INVALID_CREDENTIALS", auth.UnlockService("975310", "WRONG-KEY-999", 1_600_000).ErrorCode);
        var uSvc = auth.UnlockService("975310", "SVC-TOKEN-ALPHA99", 1_600_000);
        Assert.True(uSvc.Succeeded && uSvc.Value!.Role == UserRole.Service && uSvc.Value.ServiceKeyPresent);
        Assert.True(auth.ChangePin(UserRole.Setup, "975310", "556677", 1_601_000).Succeeded);
        auth.LockToOperator();
        Assert.Equal(UserRole.Operator, auth.EvaluateRole(1_602_000));

        var audits = store.ListAuditEntries();
        Assert.Contains(audits, a => a.Action == "AuthFailed");
        Assert.Contains(audits, a => a.Action == "AuthUnlockSetup");
        Assert.Contains(audits, a => a.Action == "AuthUnlockService");
        string credJson = store.GetObject(AuthService.CredentialsObjectKind, "GLOBAL")!.PayloadJson + "|" + store.GetObject(AuthService.AuditStateObjectKind, "GLOBAL")!.PayloadJson;
        string auditBlob = string.Join('|', audits.Select(a => a.RedactedDetail));
        foreach (string secret in new[] { "246801", "975310", "556677", "SVC-TOKEN-ALPHA99", "WRONG-KEY-999" })
            Assert.True(!credJson.Contains(secret, StringComparison.Ordinal) && !auditBlob.Contains(secret, StringComparison.Ordinal));

        var reloaded = new AuthService(new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath)));
        Assert.False(reloaded.FirstBootPinRequired);
        for (int i = 0; i < 5; i++) Assert.Equal("AUTH_INVALID_CREDENTIALS", reloaded.UnlockSetup("246801", 2_000_000 + i * 10).ErrorCode);
        Assert.Equal("AUTH_COOLDOWN_ACTIVE", reloaded.UnlockSetup("556677", 2_010_000).ErrorCode);
        Assert.True(reloaded.UnlockSetup("556677", 2_030_050).Succeeded);
        var (_, seedStore) = CreateStore();
        var seeded = new AuthService(seedStore);
        Assert.True(seeded.SeedForAutomatedTest("DEV_SEED_ONLY", initialRole: UserRole.Service, nowMonoMs: 500).Succeeded && seeded.EvaluateRole(500) == UserRole.Service);
    }

    [Fact]
    public void EventCursorService_StatisticsAccumulation_GapFlag_BootSessionZero_PeriodReset_AndServiceLogsRedactionFilterExportRotate()
    {
        var (dbPath, store) = CreateStore();
        var svc = new EventCursorService("M-EV-01", MachineProfileKind.DualY1Y2, store);
        Assert.False(svc.IngestTelemetrySample(1, 1, long.MinValue, "AUTO", false, false, false));
        svc = new EventCursorService("M-EV-01", MachineProfileKind.DualY1Y2, store);
        Assert.True(svc.IngestTelemetrySample(1, 1, 1_000, "AUTO", false, false, false));
        Assert.False(svc.IngestTelemetrySample(1, 1, 1_200, "AUTO", true, false, true));
        Assert.True(svc.IngestTelemetrySample(1, 2, 1_500, "AUTO", true, true, true));
        var s1 = svc.CaptureStatistics();
        Assert.True(s1.LifetimeBends == 1 && s1.PeriodBends == 1 && s1.SessionBends == 1 && s1.LifetimePowerMs == 500 && s1.PeriodRunningMs == 500 && s1.PeriodAlarmMs == 500 && !s1.IncompletePowerLossFlag);
        Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, svc.ResetPeriod(UserRole.Service, true, false, "RESET", "2026-11-23T01:00:00Z").ErrorCode);
        Assert.True(svc.IngestTelemetrySample(1, 3, long.MaxValue, "AUTO", false, false, false));
        Assert.True(svc.IngestTelemetrySample(1, 4, 0, "AUTO", false, false, false));
        Assert.True(svc.CaptureStatistics().IncompletePowerLossFlag && svc.CaptureStatistics().LifetimePowerMs == 500);
        Assert.True(svc.PersistStatisticsCheckpoint("tok-stat-chk-1", "2026-11-23T01:00:00Z").Succeeded);

        var rebooted = new EventCursorService("M-EV-01", MachineProfileKind.DualY1Y2, new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath)));
        Assert.True(rebooted.CaptureStatistics().LifetimeBends == 1 && rebooted.CaptureStatistics().PeriodBends == 1 && rebooted.CaptureStatistics().SessionBends == 0);
        Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, rebooted.ResetPeriod(UserRole.Setup, true, false, "RESET", "2026-11-23T01:05:00Z").ErrorCode);
        Assert.Equal("PENDING_OPERATION_BLOCKED", rebooted.ResetPeriod(UserRole.Service, true, false, "RESET", "2026-11-23T01:05:00Z", hasPendingOperations: true).ErrorCode);
        Assert.Equal("DIRTY_OWNER_BLOCKED", rebooted.ResetPeriod(UserRole.Service, true, true, "RESET", "2026-11-23T01:05:00Z").ErrorCode);
        Assert.Equal("CONFIRMATION_MISMATCH", rebooted.ResetPeriod(UserRole.Service, true, false, "NOPE", "2026-11-23T01:05:00Z").ErrorCode);
        var resetRes = rebooted.ResetPeriod(UserRole.Service, true, false, "RESET", "2026-11-23T01:05:00Z");
        Assert.True(resetRes.Succeeded && resetRes.Value!.LifetimeBends == 1 && resetRes.Value.PeriodBends == 0 && resetRes.Value.PeriodRunningMs == 0 && resetRes.Value.PeriodAlarmMs == 0);

        rebooted.AppendDiagnosticLog("AUTH_FAIL", "WARN", "AUTH", "{\"pin\":\"246801\"} key DEV-SVC-KEY-01 at C:/Users/Admin/a.txt <script>alert(1)</script>", "2026-11-23T02:00:00Z", isProtected: true);
        rebooted.AppendDiagnosticLog("TX_RETRY", "ERROR", "SMC606", "Retry /media/pressbrake-usb/x token=SECRET99", "2026-11-23T02:10:00Z", isProtected: false);
        rebooted.AppendDiagnosticLog("BOOT_NOTE", "INFO", "CORE", "Unverified clock note", null, isProtected: false);
        Assert.True(rebooted.PersistLogsCheckpoint("tok-log-chk-1", "2026-11-23T02:15:00Z").Succeeded);
        Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, rebooted.QuerySnapshot(UserRole.Operator).ErrorCode);
        Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, rebooted.QuerySnapshot(UserRole.Setup).ErrorCode);
        Assert.Equal("INVALID_UTC_RANGE", rebooted.QuerySnapshot(UserRole.Service, fromUtc: "2026-11-23T03:00:00Z", toUtc: "2026-11-23T02:00:00Z").ErrorCode);

        var allLogs = rebooted.QuerySnapshot(UserRole.Service).Value!;
        Assert.Equal(3, allLogs.TotalMatched);
        foreach (string leak in new[] { "246801", "DEV-SVC-KEY-01", "SECRET99", "C:/Users", "/media/", "<script>" })
            Assert.All(allLogs.Items, item => Assert.DoesNotContain(leak, item.RedactedSummary, StringComparison.Ordinal));
        Assert.Equal(2, rebooted.QuerySnapshot(UserRole.Service, fromUtc: "2026-11-23T01:59:00Z", toUtc: "2026-11-23T02:30:00Z").Value!.TotalMatched);
        string expJson = rebooted.ExportSnapshot(UserRole.Service, severityFilter: "WARN").Value!;
        Assert.True(expJson.Contains("DEMO_SERVICE_LOGS/1", StringComparison.Ordinal) && !expJson.Contains("246801", StringComparison.Ordinal));
        Assert.Equal("LOG_ENTRY_PROTECTED", rebooted.DeleteEntry(UserRole.Service, 1, "DELETE", "2026-11-23T03:00:00Z").ErrorCode);
        Assert.True(rebooted.RotateLogs(UserRole.Service, keepLatestUnprotectedCount: 0, "2026-11-23T03:01:00Z").Succeeded);
        Assert.Equal([3L, 1L], rebooted.QuerySnapshot(UserRole.Service).Value!.Items.Select(x => x.SequenceId).ToArray());
        for (int i = 0; i < EventCursorService.MaxCapacity + 5; i++) rebooted.AppendDiagnosticLog("FILL", "INFO", "TEST", "msg", "2026-11-23T04:00:00Z");
        var fullSnap = rebooted.QuerySnapshot(UserRole.Service).Value!;
        Assert.True(fullSnap.IsFull && fullSnap.DroppedCount >= 5);
    }

    [Fact]
    public void ParametersQuitService_NoSchemaLock_DemoEditorStrictValidationAndRestartReadback_AndTwoPhaseQuitSim()
    {
        var (_, store) = CreateStore();
        var pq = new ParametersQuitService(store);
        Assert.Equal("REAL_PARAMETERS_NO_SCHEMA_LOCKED", pq.TryWriteRealParameters().ErrorCode);
        foreach (string badTimeout in new[] { "0100", "1e3", "1,000", "+500", "99", "5001" }) Assert.False(ParametersQuitService.TryParseStrictDemoTimeout(badTimeout, out _));
        Assert.True(ParametersQuitService.TryParseStrictDemoTimeout("2500", out int okMs) && okMs == 2500);
        Assert.Equal("INVALID_DEMO_LABEL", pq.PreviewDemoEdit(UserRole.Service, true, false, 1, "bad\uD800label", "1200", "A").ErrorCode);
        Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, pq.PreviewDemoEdit(UserRole.Setup, true, false, 1, "LB", "1200", "A").ErrorCode);
        Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, pq.PreviewDemoEdit(UserRole.Service, false, false, 1, "LB", "1200", "A").ErrorCode);
        var prev = pq.PreviewDemoEdit(UserRole.Service, true, false, 1, "BENCH-02", "2500", "B");
        Assert.True(prev.Succeeded && prev.Value!.WillRequireRestart);
        var appRes = pq.ApplyDemoEdit(UserRole.Service, true, false, 1, "BENCH-02", "2500", "B", "boot-1", "2026-11-23T05:00:00Z");
        Assert.True(appRes.Succeeded && pq.DemoRestartRequired && pq.BuildStateDto(false, []).DemoLabel == "DEMO" && pq.LastDemoPreimage?.DemoLabel == "DEMO");
        Assert.Equal("RESTART_REQUIRED_BEFORE_VERIFY", pq.VerifyDemoRuntimeReadback(UserRole.Service, "boot-1", "2026-11-23T05:01:00Z").ErrorCode);
        Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, pq.VerifyDemoRuntimeReadback(UserRole.Service, "boot-2", "2026-11-23T05:01:30Z", isMachineStopped: false).ErrorCode);
        Assert.True(pq.VerifyDemoRuntimeReadback(UserRole.Service, "boot-2", "2026-11-23T05:02:00Z").Succeeded && !pq.DemoRestartRequired && pq.BuildStateDto(false, []).DemoModeEnum == "B");

        Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, pq.PrepareQuit(UserRole.Operator, "boot-2", false, [], false).ErrorCode);
        Assert.Equal("PENDING_OPERATION_BLOCKED", pq.PrepareQuit(UserRole.Operator, "boot-2", true, [], true).ErrorCode);
        Assert.Equal("DIRTY_OWNER_BLOCKED", pq.PrepareQuit(UserRole.Operator, "boot-2", true, ["PART"], false).ErrorCode);
        var tFailRel = pq.PrepareQuit(UserRole.Operator, "boot-2", true, [], false).Value!;
        Assert.Equal("OWNERSHIP_NOT_RELEASED", pq.ConfirmQuit(tFailRel.TicketId, UserRole.Operator, "boot-2", true, [], false, releaseOwnership: () => false).ErrorCode);
        Assert.Equal("PREPARING_QUIT", pq.QuitLifecyclePhase);
        Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, pq.ConfirmQuit(tFailRel.TicketId, UserRole.Operator, "boot-2", true, [], false, releaseOwnership: () => true, recheckAfterRelease: () => (UserRole.Operator, "boot-2", false, [], false)).ErrorCode);
        Assert.Equal("RELEASED_WAIT_GATES", pq.QuitLifecyclePhase);
        var ticket2 = pq.PrepareQuit(UserRole.Operator, "boot-2", true, [], false).Value!;
        bool leaseReleased = false;
        var closed = pq.ConfirmQuit(ticket2.TicketId, UserRole.Operator, "boot-2", true, [], false, releaseOwnership: () => { leaseReleased = true; return true; });
        Assert.True(closed.Succeeded && leaseReleased && pq.QuitLifecyclePhase == "CLOSED_SIM");
        pq.ResetForNewSession();
        Assert.Equal("OPEN", pq.QuitLifecyclePhase);
    }
}
