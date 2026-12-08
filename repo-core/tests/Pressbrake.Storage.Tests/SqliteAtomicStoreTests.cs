using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;
using Xunit;

namespace Pressbrake.Storage.Tests;

public sealed class SqliteAtomicStoreTests
{
    private static string NewTempDbPath()
        => Path.Combine(Path.GetTempPath(), "pb-b1-u5-tests", Guid.NewGuid().ToString("N") + ".db");

    private static CasMutationRequest MakeRequest(
        string token, string objectKind, string objectId, long expectedRev, string payloadJson,
        string action = "SavePart", UserRole role = UserRole.Setup, string detail = "unit-test")
    {
        var key = RequestKey.Create(token, $"{objectKind}:{objectId}", action, payloadJson);
        return new CasMutationRequest(key, action, objectKind, objectId, expectedRev, payloadJson, role, "sess-01", detail, "2026-11-22T12:00:00Z");
    }

    [Fact]
    public void OpenOrMigrate_EnforcesWalFullForeignKeysBusyTimeoutAndSchemaV1()
    {
        var dbPath = NewTempDbPath();
        var ctx = SqliteDatabaseManager.OpenOrMigrate(dbPath);
        Assert.True(!ctx.IsReadOnlyFallback && ctx.SchemaVersion == 1 && ctx.BackupPathCreated is null && ctx.MigrationError is null);

        using var conn = SqliteDatabaseManager.OpenConnection(dbPath, SqliteOpenMode.ReadWriteCreate, pooling: false);
        var pragmas = SqliteDatabaseManager.ReadActivePragmas(conn);
        Assert.Equal(("wal", 2L, 1L, 5000L), pragmas);

        using var badAuthCmd = conn.CreateCommand();
        badAuthCmd.CommandText = "INSERT INTO auth_credentials(role, salt_hex, hash_hex, iterations, updated_utc) VALUES ('Service', 'aa', 'bb', 99999, '2026-11-22T00:00:00Z');";
        Assert.Throws<SqliteException>(() => badAuthCmd.ExecuteNonQuery());
    }

    [Fact]
    public void ExecuteCasMutation_CreateUpdateAndRevisionConflict_PreservesPayloadAndRecordsAudit()
    {
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath()));

        var r1 = store.ExecuteCasMutation(MakeRequest("tok-1", "part", "P-100", 0, "{\"rev\":1}"));
        Assert.True(r1.Outcome == CasMutationOutcome.Committed && r1.ErrorCode is null && r1.CurrentRevision == 1 && r1.Receipt?.NewRevision == 1);

        var r2 = store.ExecuteCasMutation(MakeRequest("tok-2", "part", "P-100", 1, "{\"rev\":2}"));
        Assert.True(r2.Outcome == CasMutationOutcome.Committed && r2.CurrentRevision == 2 && r2.Receipt?.NewRevision == 2);

        var conflict = store.ExecuteCasMutation(MakeRequest("tok-stale", "part", "P-100", 1, "{\"rev\":999}"));
        Assert.True(conflict.Outcome == CasMutationOutcome.RevisionConflict && conflict.ErrorCode == IpcProtocolV1.RevisionConflictCode);
        Assert.True(conflict.Receipt is null && conflict.CurrentRevision == 2 && conflict.SnapshotJson == "{\"rev\":2}");

        var stored = store.GetObject("part", "P-100");
        Assert.True(stored is not null && stored.Revision == 2 && stored.PayloadJson == "{\"rev\":2}");
        Assert.Single(store.ListObjects("part"));
        Assert.Null(store.InspectOperation("tok-stale"));

        var audits = store.ListAuditEntries();
        Assert.Equal(["COMMITTED", "COMMITTED", IpcProtocolV1.RevisionConflictCode], audits.Select(a => a.OutcomeCode).ToArray());
        Assert.Equal(2, store.ListAuditEntries(limit: 10, afterSeqId: audits[0].SeqId).Count);
    }

    [Fact]
    public void ExecuteCasMutation_IdempotentReplayAndTokenDigestMismatch_EnforceG25R03()
    {
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath()));

        var req1 = MakeRequest("tok-idem", "part", "P-200", 0, "{\"v\":1}");
        var first = store.ExecuteCasMutation(req1);
        var req2 = MakeRequest("tok-next", "part", "P-200", 1, "{\"v\":2}");
        var second = store.ExecuteCasMutation(req2);

        var replay1 = store.ExecuteCasMutation(req1);
        Assert.True(replay1.Outcome == CasMutationOutcome.IdempotentReplay && replay1.ErrorCode is null && replay1.Receipt == first.Receipt && replay1.SnapshotJson == "{\"v\":1}");
        var replay2 = store.ExecuteCasMutation(req2);
        Assert.True(replay2.Outcome == CasMutationOutcome.IdempotentReplay && replay2.Receipt == second.Receipt);
        Assert.Equal(2, store.GetObject("part", "P-200")!.Revision);

        var mismatch = store.ExecuteCasMutation(MakeRequest("tok-next", "part", "P-200", 1, "{\"v\":999}"));
        Assert.True(mismatch.Outcome == CasMutationOutcome.TokenDigestMismatch && mismatch.ErrorCode == IpcProtocolV1.TokenDigestMismatchCode && mismatch.Receipt is null);
        Assert.Equal(CasMutationOutcome.TokenDigestMismatch, store.ExecuteCasMutation(req1 with { ExpectedRevision = 2 }).Outcome);
        Assert.Equal(CasMutationOutcome.TokenDigestMismatch, store.ExecuteCasMutation(req1 with { ObjectId = "P-2" }).Outcome);
        var crossScope = store.ExecuteCasMutation(MakeRequest("tok-next", "part", "P-OTHER", 0, "{\"v\":2}"));
        Assert.Equal(CasMutationOutcome.TokenDigestMismatch, crossScope.Outcome);
        Assert.Equal("{\"v\":2}", store.GetObject("part", "P-200")!.PayloadJson);
        Assert.Null(store.GetObject("part", "P-2"));
        Assert.Null(store.GetObject("part", "P-OTHER"));
        Assert.Equal(IpcProtocolV1.TokenDigestMismatchCode, store.ListAuditEntries().Last().OutcomeCode);
    }

    [Fact]
    public void InspectOperation_DistinguishesCommittedFromUncommittedUnknownTokens()
    {
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath()));
        var committed = store.ExecuteCasMutation(MakeRequest("tok-ok", "die", "D-01", 0, "{\"v\":16}"));

        var inspected = store.InspectOperation("tok-ok");
        Assert.True(inspected is not null && inspected.Value.Receipt == committed.Receipt && inspected.Value.SnapshotJson == "{\"v\":16}");
        Assert.Null(store.InspectOperation("tok-never-committed"));
    }

    [Fact]
    public void ExecuteCasMutation_CrashBeforeCommit_RollsBackObjectsOperationsAndAuditAtomically()
    {
        var dbPath = NewTempDbPath();
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));

        var ex = Assert.Throws<InvalidOperationException>(() => store.ExecuteCasMutation(
            MakeRequest("tok-crash", "part", "P-CRASH", 0, "{\"crash\":true}"),
            conn =>
            {
                using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = "SELECT (SELECT COUNT(*) FROM objects) + (SELECT COUNT(*) FROM operations) + (SELECT COUNT(*) FROM audit_ledger);";
                Assert.Equal(3L, (long)checkCmd.ExecuteScalar()!);
                throw new InvalidOperationException("SIMULATED_POWER_LOSS_BEFORE_COMMIT");
            }));
        Assert.Contains("SIMULATED_POWER_LOSS_BEFORE_COMMIT", ex.Message, StringComparison.Ordinal);

        var reopened = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));
        Assert.Null(reopened.GetObject("part", "P-CRASH"));
        Assert.Null(reopened.InspectOperation("tok-crash"));
        Assert.Empty(reopened.ListAuditEntries());
    }

    [Fact]
    public void AuditLedgerTriggers_BlockDirectSqlUpdateAndDeleteWithImmutableAbort()
    {
        var dbPath = NewTempDbPath();
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));
        store.ExecuteCasMutation(MakeRequest("tok-a1", "punch", "PU-1", 0, "{\"h\":120}", role: UserRole.Service));

        using (var conn = SqliteDatabaseManager.OpenConnection(dbPath, SqliteOpenMode.ReadWriteCreate, pooling: false))
        {
            using var upd = conn.CreateCommand();
            upd.CommandText = "UPDATE audit_ledger SET redacted_detail = 'tampered';";
            Assert.Contains("AUDIT_LEDGER_IMMUTABLE", Assert.Throws<SqliteException>(() => upd.ExecuteNonQuery()).Message, StringComparison.Ordinal);

            using var del = conn.CreateCommand();
            del.CommandText = "DELETE FROM audit_ledger;";
            Assert.Contains("AUDIT_LEDGER_IMMUTABLE", Assert.Throws<SqliteException>(() => del.ExecuteNonQuery()).Message, StringComparison.Ordinal);
        }

        var audits = store.ListAuditEntries();
        Assert.True(audits.Count == 1 && audits[0].RedactedDetail == "unit-test");
    }

    [Fact]
    public async Task ExecuteCasMutation_EightConcurrentWorkersAtSameRevision_OneCommitsSevenConflictZeroBusyCrash()
    {
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath()));
        store.ExecuteCasMutation(MakeRequest("tok-seed", "part", "P-CONC", 0, "{\"rev\":1}"));

        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
        {
            var req = MakeRequest($"tok-w-{i}", "part", "P-CONC", 1, $"{{\"worker\":{i}}}");
            await startGate.Task;
            return store.ExecuteCasMutation(req);
        })).ToArray();

        startGate.SetResult();
        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(r => r.Outcome == CasMutationOutcome.Committed && r.Receipt?.NewRevision == 2));
        Assert.Equal(7, results.Count(r => r.Outcome == CasMutationOutcome.RevisionConflict && r.ErrorCode == IpcProtocolV1.RevisionConflictCode));
        Assert.Equal(2, store.GetObject("part", "P-CONC")!.Revision);
        Assert.Equal(9, store.ListAuditEntries().Count);
    }

    [Fact]
    public void OpenOrMigrate_CreatesVerifiedBackupAndFallsBackToReadOnlyOnMigrationFailure()
    {
        var okDb = NewTempDbPath();
        new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(okDb)).ExecuteCasMutation(MakeRequest("tok-m1", "part", "P-OK", 0, "{\"v\":1}"));

        var ctxV2 = SqliteDatabaseManager.OpenOrMigrate(okDb, [new SqliteMigrationStep(2, "CREATE TABLE mig_v2_probe (id TEXT PRIMARY KEY);")]);
        Assert.True(!ctxV2.IsReadOnlyFallback && ctxV2.SchemaVersion == 2 && ctxV2.MigrationError is null);
        Assert.True(!string.IsNullOrWhiteSpace(ctxV2.BackupPathCreated) && new FileInfo(ctxV2.BackupPathCreated!).Length > 0);

        var failDb = NewTempDbPath();
        var seeded = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(failDb)).ExecuteCasMutation(MakeRequest("tok-f1", "part", "P-SAFE", 0, "{\"safe\":true}"));

        var ctxFail = SqliteDatabaseManager.OpenOrMigrate(failDb,
        [
            new SqliteMigrationStep(2, "CREATE TABLE mig_step_v2 (k TEXT PRIMARY KEY); INSERT INTO mig_step_v2(k) VALUES ('ok');"),
            new SqliteMigrationStep(3, "CREATE TABLE broken_table (id INTEGER; SYNTAX_ERR")
        ]);
        Assert.True(ctxFail.IsReadOnlyFallback && ctxFail.SchemaVersion == 1 && !string.IsNullOrWhiteSpace(ctxFail.ReadOnlySourcePath) && !string.IsNullOrWhiteSpace(ctxFail.MigrationError));
        Assert.True(!string.IsNullOrWhiteSpace(ctxFail.BackupPathCreated) && new FileInfo(ctxFail.BackupPathCreated!).Length > 0);

        var fallbackStore = new SqliteAtomicStore(ctxFail);
        var preserved = fallbackStore.GetObject("part", "P-SAFE");
        Assert.True(preserved is not null && preserved.Revision == 1 && preserved.PayloadJson == "{\"safe\":true}");
        var inspectedOp = fallbackStore.InspectOperation("tok-f1");
        Assert.True(inspectedOp is not null && inspectedOp.Value.Receipt == seeded.Receipt);

        using (var directOrig = SqliteDatabaseManager.OpenConnection(failDb, SqliteOpenMode.ReadOnly, pooling: false))
        {
            using var chk = directOrig.CreateCommand();
            chk.CommandText = "SELECT MAX(version) FROM schema_meta;";
            Assert.Equal(1L, (long)chk.ExecuteScalar()!);
            chk.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'mig_step_v2';";
            Assert.Equal(0L, (long)chk.ExecuteScalar()!);
            chk.CommandText = "SELECT payload_json FROM objects WHERE object_kind = 'part' AND object_id = 'P-SAFE';";
            Assert.Equal("{\"safe\":true}", (string)chk.ExecuteScalar()!);
        }

        var rejected = fallbackStore.ExecuteCasMutation(MakeRequest("tok-f2", "part", "P-SAFE", 1, "{\"safe\":false}"));
        Assert.True(rejected.Outcome == CasMutationOutcome.ReadOnlyRejected && rejected.ErrorCode == "STORAGE_READONLY_MIGRATION_FALLBACK");
    }

    [Fact]
    public void OpenOrMigrate_RejectsMemoryDbUnsupportedSchemaVersionAndUnsafeMigrationSql()
    {
        Assert.Equal("MEMORY_DB_NOT_SUPPORTED", Assert.Throws<DomainException>(() => SqliteDatabaseManager.OpenOrMigrate(":memory:")).ErrorCode);
        Assert.Equal("MEMORY_DB_NOT_SUPPORTED", Assert.Throws<DomainException>(() => SqliteDatabaseManager.OpenOrMigrate("Data Source=:memory:;Mode=Memory")).ErrorCode);
        Assert.Equal("INVALID_MIGRATION_SQL", Assert.Throws<DomainException>(() =>
            SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath(), [new SqliteMigrationStep(2, "CREATE TABLE t(x INT); COMMIT;")])).ErrorCode);

        var futureDb = NewTempDbPath();
        new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(futureDb)).ExecuteCasMutation(MakeRequest("tok-v1", "part", "P-KEEP", 0, "{\"keep\":1}"));
        using (var conn = SqliteDatabaseManager.OpenConnection(futureDb, SqliteOpenMode.ReadWriteCreate, pooling: false))
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO schema_meta(version, applied_utc) VALUES (99, '2026-11-22T00:00:00Z');";
            cmd.ExecuteNonQuery();
        }

        Assert.Equal("UNSUPPORTED_SCHEMA_VERSION", Assert.Throws<DomainException>(() => SqliteDatabaseManager.OpenOrMigrate(futureDb)).ErrorCode);
        using var verifyConn = SqliteDatabaseManager.OpenConnection(futureDb, SqliteOpenMode.ReadOnly, pooling: false);
        using var verifyCmd = verifyConn.CreateCommand();
        verifyCmd.CommandText = "SELECT payload_json FROM objects WHERE object_kind = 'part' AND object_id = 'P-KEEP';";
        Assert.Equal("{\"keep\":1}", (string)verifyCmd.ExecuteScalar()!);
    }
}
