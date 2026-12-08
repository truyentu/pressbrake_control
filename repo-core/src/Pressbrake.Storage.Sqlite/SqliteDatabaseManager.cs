using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Pressbrake.Domain;

namespace Pressbrake.Storage.Sqlite;

public sealed record SqliteMigrationStep(int TargetVersion, string Sql, string Description = "");

public sealed record SqliteStoreContext(
    string DbPath, int SchemaVersion, bool IsReadOnlyFallback,
    string? BackupPathCreated, string? MigrationError,
    bool Pooling = false, string? ReadOnlySourcePath = null)
{
    public string? ReadOnlySourcePath { get; init => field = ValidateReadOnlySource(IsReadOnlyFallback, value); }
        = ValidateReadOnlySource(IsReadOnlyFallback, ReadOnlySourcePath);

    internal static string? ValidateReadOnlySource(bool isReadOnlyFallback, string? path)
        => isReadOnlyFallback && string.IsNullOrWhiteSpace(path)
            ? throw new DomainException("INVALID_READONLY_FALLBACK_SOURCE", "ReadOnlySourcePath is required when IsReadOnlyFallback is true.")
            : path;
}

public static class SqliteDatabaseManager
{
    public const int BaseSchemaVersion = 1;
    public const int RequiredBusyTimeoutMs = 5000;
    public const string ReadOnlyMigrationFallbackCode = "STORAGE_READONLY_MIGRATION_FALLBACK";
    public const string AuditLedgerImmutableCode = "AUDIT_LEDGER_IMMUTABLE";
    public const string FlywheelObservationsImmutableCode = "FLYWHEEL_OBSERVATIONS_IMMUTABLE";

    private static readonly Regex MemoryModeRegex = new(@"(?:^|;|\?|&)\s*mode\s*=\s*memory\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex SqlStripLiteralsAndCommentsRegex = new(@"'(?:''|[^'])*'|""(?:""""|[^""])*""|--[^\r\n]*|/\*[\s\S]*?\*/", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex TriggerBlockRegex = new(@"\bCREATE\s+(?:TEMP(?:ORARY)?\s+)?TRIGGER\b[^;]*?\bBEGIN\b(?:(?!;\s*END\b)[\s\S])*?;\s*END\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex ForbiddenMigrationKeywordsRegex = new(@"\b(?:COMMIT|ROLLBACK|VACUUM|ATTACH|DETACH)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex ForbiddenStandaloneTxRegex = new(@"(?:^|;)\s*(?:END(?:\s+TRANSACTION)?|BEGIN(?:\s+(?:DEFERRED|IMMEDIATE|EXCLUSIVE))?(?:\s+TRANSACTION)?)\s*(?:;|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private const string SchemaV1Sql = """
        CREATE TABLE IF NOT EXISTS schema_meta (version INTEGER PRIMARY KEY, applied_utc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS objects (
            object_kind TEXT NOT NULL, object_id TEXT NOT NULL,
            revision INTEGER NOT NULL CHECK(revision >= 1),
            payload_json TEXT NOT NULL, updated_utc TEXT NOT NULL,
            PRIMARY KEY(object_kind, object_id)
        );
        CREATE TABLE IF NOT EXISTS operations (
            token TEXT PRIMARY KEY, owner_scope TEXT NOT NULL, action TEXT NOT NULL,
            object_kind TEXT NOT NULL, object_id TEXT NOT NULL,
            request_digest TEXT NOT NULL,
            outcome TEXT NOT NULL CHECK(outcome IN ('Requested', 'Committed', 'NotCommitted', 'Error')),
            expected_revision INTEGER NOT NULL CHECK(expected_revision >= 0),
            new_revision INTEGER NULL, result_digest TEXT NULL, snapshot_json TEXT NULL, recorded_utc TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS audit_ledger (
            seq_id INTEGER PRIMARY KEY AUTOINCREMENT, recorded_utc TEXT NOT NULL,
            actor_role TEXT NOT NULL, actor_session_id TEXT NOT NULL, action TEXT NOT NULL,
            object_kind TEXT NOT NULL, object_id TEXT NOT NULL, token TEXT NOT NULL,
            outcome_code TEXT NOT NULL, redacted_detail TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS trg_audit_no_update BEFORE UPDATE ON audit_ledger
        BEGIN SELECT RAISE(ABORT, 'AUDIT_LEDGER_IMMUTABLE'); END;
        CREATE TRIGGER IF NOT EXISTS trg_audit_no_delete BEFORE DELETE ON audit_ledger
        BEGIN SELECT RAISE(ABORT, 'AUDIT_LEDGER_IMMUTABLE'); END;
        CREATE TABLE IF NOT EXISTS auth_credentials (
            role TEXT PRIMARY KEY, salt_hex TEXT NOT NULL, hash_hex TEXT NOT NULL,
            iterations INTEGER NOT NULL CHECK(iterations >= 100000), updated_utc TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS bend_observations (
            seq_no INTEGER PRIMARY KEY AUTOINCREMENT,
            observation_id TEXT NOT NULL UNIQUE, recorded_utc TEXT NOT NULL, machine_id TEXT NOT NULL,
            machine_profile TEXT NOT NULL CHECK(machine_profile IN ('Y', 'Y1Y2')),
            origin TEXT NOT NULL CHECK(origin IN ('SIM_DEMO', 'PHYSICAL_MEASURED')),
            schema_version INTEGER NOT NULL CHECK(schema_version >= 1),
            material_id TEXT NOT NULL, material_grade TEXT NOT NULL, material_lot TEXT NOT NULL,
            strength_uts_mpa REAL NOT NULL CHECK(strength_uts_mpa > 0),
            thickness_mm REAL NOT NULL CHECK(thickness_mm > 0),
            bend_length_mm REAL NOT NULL CHECK(bend_length_mm > 0),
            punch_id TEXT NOT NULL, punch_radius_mm REAL NOT NULL CHECK(punch_radius_mm >= 0),
            punch_angle_deg REAL NOT NULL CHECK(punch_angle_deg > 0 AND punch_angle_deg < 180),
            die_id TEXT NOT NULL, die_v_mm REAL NOT NULL CHECK(die_v_mm > 0),
            die_radius_mm REAL NOT NULL CHECK(die_radius_mm >= 0),
            die_angle_deg REAL NOT NULL CHECK(die_angle_deg > 0 AND die_angle_deg < 180),
            bend_speed_mm_s REAL NOT NULL CHECK(bend_speed_mm_s > 0),
            dwell_ms INTEGER NOT NULL CHECK(dwell_ms >= 0),
            target_angle_unloaded_deg REAL NOT NULL CHECK(target_angle_unloaded_deg > 0 AND target_angle_unloaded_deg < 180),
            model_id TEXT NOT NULL, dataset_id TEXT NOT NULL,
            dataset_revision INTEGER NOT NULL CHECK(dataset_revision >= 1),
            nominal_depth_mm REAL NOT NULL CHECK(nominal_depth_mm > 0),
            applied_correction_mm REAL NOT NULL,
            applied_depth_mm REAL NOT NULL CHECK(applied_depth_mm > 0),
            predicted_force_n REAL NULL CHECK(predicted_force_n IS NULL OR predicted_force_n > 0),
            measured_angle_unloaded_deg REAL NULL CHECK(measured_angle_unloaded_deg IS NULL OR (measured_angle_unloaded_deg > 0 AND measured_angle_unloaded_deg < 180)),
            measured_location TEXT NULL CHECK(measured_location IS NULL OR measured_location IN ('CENTER', 'LEFT_Y1', 'RIGHT_Y2')),
            computed_delta_d_mm REAL NULL, springback_error_deg REAL NULL,
            outcome_status TEXT NOT NULL CHECK(outcome_status IN ('APPLIED', 'REJECTED', 'SCRAPPED', 'OK'))
        );
        CREATE INDEX IF NOT EXISTS idx_bend_observations_origin_mat_die ON bend_observations (origin, material_id, die_id);
        CREATE TRIGGER IF NOT EXISTS trg_flywheel_no_update BEFORE UPDATE ON bend_observations
        BEGIN SELECT RAISE(ABORT, 'FLYWHEEL_OBSERVATIONS_IMMUTABLE'); END;
        CREATE TRIGGER IF NOT EXISTS trg_flywheel_no_delete BEFORE DELETE ON bend_observations
        BEGIN SELECT RAISE(ABORT, 'FLYWHEEL_OBSERVATIONS_IMMUTABLE'); END;
        """;

    public static SqliteConnection OpenConnection(string dbPath, SqliteOpenMode mode = SqliteOpenMode.ReadWriteCreate, bool pooling = false)
    {
        if (string.IsNullOrWhiteSpace(dbPath)) throw new ArgumentException("Database path is required.", nameof(dbPath));
        bool isMemory = IsMemoryDataSource(dbPath);
        string resolved = isMemory ? dbPath : Path.GetFullPath(dbPath);
        if (!isMemory && mode == SqliteOpenMode.ReadWriteCreate && Path.GetDirectoryName(resolved) is { Length: > 0 } dir)
            Directory.CreateDirectory(dir);

        var csb = new SqliteConnectionStringBuilder { DataSource = resolved, Mode = mode, Pooling = pooling, DefaultTimeout = 5 };
        var conn = new SqliteConnection(csb.ToString());
        try { conn.Open(); EnforcePragmas(conn, mode == SqliteOpenMode.ReadOnly, isMemory); return conn; }
        catch { if (pooling) TryClearPool(conn); conn.Dispose(); throw; }
    }

    public static SqliteConnection OpenConnection(SqliteStoreContext context, bool writeRequired = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.IsReadOnlyFallback)
            return OpenConnection(context.DbPath, SqliteOpenMode.ReadWriteCreate, context.Pooling);
        if (writeRequired)
            throw new InvalidOperationException(ReadOnlyMigrationFallbackCode);
        string roSource = SqliteStoreContext.ValidateReadOnlySource(true, context.ReadOnlySourcePath)!;
        return OpenConnection(roSource, SqliteOpenMode.ReadOnly, context.Pooling);
    }

    public static (string JournalMode, long Synchronous, long ForeignKeys, long BusyTimeout) ReadActivePragmas(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        string journal = (ExecuteScalar(connection, "PRAGMA journal_mode;")?.ToString() ?? string.Empty).ToLowerInvariant();
        long sync = Convert.ToInt64(ExecuteScalar(connection, "PRAGMA synchronous;"), CultureInfo.InvariantCulture);
        long fk = Convert.ToInt64(ExecuteScalar(connection, "PRAGMA foreign_keys;"), CultureInfo.InvariantCulture);
        long busy = Convert.ToInt64(ExecuteScalar(connection, "PRAGMA busy_timeout;"), CultureInfo.InvariantCulture);
        return (journal, sync, fk, busy);
    }

    public static SqliteStoreContext OpenOrMigrate(
        string dbPath, IReadOnlyList<SqliteMigrationStep>? extraMigrations = null, bool pooling = false)
    {
        if (string.IsNullOrWhiteSpace(dbPath)) throw new ArgumentException("Database path is required.", nameof(dbPath));
        if (IsMemoryDataSource(dbPath))
            throw new DomainException("MEMORY_DB_NOT_SUPPORTED", "In-memory SQLite databases are not supported by durable WAL store.");

        var validatedSteps = ValidateMigrations(extraMigrations);
        int maxSupportedVersion = validatedSteps.Count > 0 ? validatedSteps[^1].TargetVersion : BaseSchemaVersion;
        string fullPath = Path.GetFullPath(dbPath);

        using var conn = OpenConnection(fullPath, SqliteOpenMode.ReadWriteCreate, pooling);
        int currentVersion;
        try { currentVersion = EnsureBaseSchemaV1(conn, maxSupportedVersion, pooling); }
        catch { conn.Close(); if (pooling) TryClearPool(conn); throw; }

        var pending = validatedSteps.Where(m => m.TargetVersion > currentVersion).ToList();
        if (pending.Count == 0)
            return new SqliteStoreContext(fullPath, currentVersion, false, null, null, pooling, null);

        int preMigrationVersion = currentVersion;
        string suffix = Guid.NewGuid().ToString("N")[..8];
        string backupPath = $"{fullPath}.bak-v{preMigrationVersion}-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{suffix}";
        CreateVerifiedOnlineBackup(conn, backupPath);

        try
        {
            ExecuteSql(conn, "BEGIN IMMEDIATE;");
            foreach (var step in pending)
            {
                ExecuteSql(conn, step.Sql);
                using var metaCmd = CreateCmd(conn,
                    "INSERT INTO schema_meta(version, applied_utc) VALUES ($ver, $utc);",
                    ("$ver", step.TargetVersion), ("$utc", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
                metaCmd.ExecuteNonQuery();
                currentVersion = step.TargetVersion;
            }

            ExecuteSql(conn, "COMMIT;");
            return new SqliteStoreContext(fullPath, currentVersion, false, backupPath, null, pooling, null);
        }
        catch (Exception ex)
        {
            TryRollback(conn, pooling);
            conn.Close();
            if (pooling) TryClearPool(conn);
            using var roProbe = OpenConnection(backupPath, SqliteOpenMode.ReadOnly, pooling: false);
            return new SqliteStoreContext(fullPath, preMigrationVersion, true, backupPath, ex.Message, pooling, backupPath);
        }
    }

    private static bool IsMemoryDataSource(string dbPath)
        => dbPath.Contains(":memory:", StringComparison.OrdinalIgnoreCase) || MemoryModeRegex.IsMatch(dbPath);

    private static IReadOnlyList<SqliteMigrationStep> ValidateMigrations(IReadOnlyList<SqliteMigrationStep>? extraMigrations)
    {
        if (extraMigrations is null || extraMigrations.Count == 0) return [];
        var list = new List<SqliteMigrationStep>(extraMigrations.Count);
        int prevVersion = BaseSchemaVersion;
        for (int i = 0; i < extraMigrations.Count; i++)
        {
            var step = extraMigrations[i] ?? throw new DomainException("INVALID_MIGRATION_SQL", $"Migration step[{i}] cannot be null.");
            if (step.TargetVersion <= prevVersion)
                throw new DomainException("INVALID_MIGRATION_SQL", $"Migration TargetVersion {step.TargetVersion} must strictly increase above {prevVersion}.");
            if (string.IsNullOrWhiteSpace(step.Sql))
                throw new DomainException("INVALID_MIGRATION_SQL", $"Migration step v{step.TargetVersion} SQL cannot be empty.");
            string stripped = SqlStripLiteralsAndCommentsRegex.Replace(step.Sql, " ");
            string withoutTriggers = TriggerBlockRegex.Replace(stripped, " ");
            if (ForbiddenMigrationKeywordsRegex.IsMatch(stripped) || ForbiddenStandaloneTxRegex.IsMatch(withoutTriggers))
                throw new DomainException("INVALID_MIGRATION_SQL", $"Migration step v{step.TargetVersion} contains forbidden transaction/database statement.");
            prevVersion = step.TargetVersion;
            list.Add(step);
        }

        return list;
    }

    private static int EnsureBaseSchemaV1(SqliteConnection conn, int maxSupportedVersion, bool pooling)
    {
        ExecuteSql(conn, "BEGIN IMMEDIATE;");
        try
        {
            long hasMeta = Convert.ToInt64(
                ExecuteScalar(conn, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'schema_meta';"),
                CultureInfo.InvariantCulture);
            if (hasMeta > 0)
            {
                object? rawVer = ExecuteScalar(conn, "SELECT MAX(version) FROM schema_meta;");
                long? existing = rawVer is null or DBNull ? null : Convert.ToInt64(rawVer, CultureInfo.InvariantCulture);
                if (existing is null or <= 0 || existing > maxSupportedVersion)
                    throw new DomainException("UNSUPPORTED_SCHEMA_VERSION", $"Database schema version '{existing}' exceeds supported max {maxSupportedVersion} or is invalid.");
                ExecuteSql(conn, "COMMIT;");
                return (int)existing.Value;
            }

            ExecuteSql(conn, SchemaV1Sql);
            using (var cmd = CreateCmd(conn,
                "INSERT INTO schema_meta(version, applied_utc) VALUES ($ver, $utc);",
                ("$ver", BaseSchemaVersion), ("$utc", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))))
            {
                cmd.ExecuteNonQuery();
            }

            int applied = Convert.ToInt32(ExecuteScalar(conn, "SELECT MAX(version) FROM schema_meta;"), CultureInfo.InvariantCulture);
            ExecuteSql(conn, "COMMIT;");
            return applied;
        }
        catch
        {
            TryRollback(conn, pooling);
            throw;
        }
    }

    private static void CreateVerifiedOnlineBackup(SqliteConnection sourceConn, string backupPath)
    {
        var csb = new SqliteConnectionStringBuilder { DataSource = backupPath, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false };
        using (var backupConn = new SqliteConnection(csb.ToString()))
        {
            backupConn.Open();
            sourceConn.BackupDatabase(backupConn);
            ExecuteSql(backupConn, "PRAGMA journal_mode = DELETE; PRAGMA synchronous = FULL;");
            string integrity = (ExecuteScalar(backupConn, "PRAGMA integrity_check;")?.ToString() ?? string.Empty).Trim();
            if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
                throw new DomainException("SQLITE_BACKUP_CORRUPT", $"Backup integrity_check failed: {integrity}");
        }

        var info = new FileInfo(backupPath);
        if (!info.Exists || info.Length <= 0)
            throw new InvalidOperationException("SQLITE_BACKUP_VERIFICATION_FAILED");
    }

    private static void EnforcePragmas(SqliteConnection conn, bool isReadOnly, bool isMemory)
    {
        ExecuteSql(conn, $"PRAGMA busy_timeout = {RequiredBusyTimeoutMs}; PRAGMA foreign_keys = ON;");
        if (isReadOnly)
        {
            ExecuteSql(conn, "PRAGMA query_only = ON;");
            _ = ExecuteScalar(conn, "SELECT count(*) FROM sqlite_master;");
            return;
        }

        ExecuteSql(conn, "PRAGMA journal_mode = WAL; PRAGMA synchronous = FULL;");
        var active = ReadActivePragmas(conn);
        bool journalOk = isMemory || string.Equals(active.JournalMode, "wal", StringComparison.Ordinal);
        if (!journalOk || active.Synchronous != 2 || active.ForeignKeys != 1 || active.BusyTimeout != RequiredBusyTimeoutMs)
            throw new InvalidOperationException("SQLITE_PRAGMA_ENFORCEMENT_FAILED");
    }

    internal static SqliteCommand CreateCmd(SqliteConnection conn, string sql, params ReadOnlySpan<(string Name, object? Value)> parameters)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, val) in parameters)
            cmd.Parameters.AddWithValue(name, val ?? DBNull.Value);
        return cmd;
    }

    internal static void ExecuteSql(SqliteConnection conn, string sql) { using var cmd = conn.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery(); }

    internal static object? ExecuteScalar(SqliteConnection conn, string sql) { using var cmd = conn.CreateCommand(); cmd.CommandText = sql; return cmd.ExecuteScalar(); }

    internal static void TryRollback(SqliteConnection conn, bool pooling = false)
    {
        try { ExecuteSql(conn, "ROLLBACK;"); }
        catch { if (pooling) TryClearPool(conn); }
    }

    internal static void TryClearPool(SqliteConnection conn) { try { SqliteConnection.ClearPool(conn); } catch { } }
}
