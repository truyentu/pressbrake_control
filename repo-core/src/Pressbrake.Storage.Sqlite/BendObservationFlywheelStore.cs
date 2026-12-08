using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;

namespace Pressbrake.Storage.Sqlite;

public sealed class BendObservationFlywheelStore
{
    public const string InvalidFlywheelRecordCode = "INVALID_FLYWHEEL_RECORD";
    public const string RedactionViolationCode = "FLYWHEEL_REDACTION_VIOLATION";
    public const string DuplicateMismatchCode = "FLYWHEEL_DUPLICATE_MISMATCH";
    public const string SimDemoOrigin = "SIM_DEMO";
    public const string PhysicalMeasuredOrigin = "PHYSICAL_MEASURED";

    private const string SelectColumnsSql = """
        observation_id, recorded_utc, machine_id, machine_profile, origin, schema_version,
        material_id, material_grade, material_lot, strength_uts_mpa, thickness_mm, bend_length_mm,
        punch_id, punch_radius_mm, punch_angle_deg, die_id, die_v_mm, die_radius_mm, die_angle_deg,
        bend_speed_mm_s, dwell_ms, target_angle_unloaded_deg, model_id, dataset_id, dataset_revision,
        nominal_depth_mm, applied_correction_mm, applied_depth_mm, predicted_force_n,
        measured_angle_unloaded_deg, measured_location, computed_delta_d_mm, springback_error_deg, outcome_status
        """;

    private static readonly string[] ForbiddenPathSegments = ["users", "home", "etc", "var", "mnt", "media", "root", "tmp"];
    private static readonly string[] ForbiddenSecretTokens = ["password", "passwd", "secret", "pin=", "token=", "apikey", "api_key", "credential"];

    private readonly SqliteAtomicStore _store;

    public BendObservationFlywheelStore(SqliteAtomicStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public static void ValidateFlywheelRecord(FlywheelExportRecordDto record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (!string.Equals(record.ExportSchema, FlywheelExportRecordDto.RequiredExportSchema, StringComparison.Ordinal))
            throw new DomainException(InvalidFlywheelRecordCode, $"ExportSchema must be '{FlywheelExportRecordDto.RequiredExportSchema}'.");

        RequireCleanText(record.ObservationId, nameof(record.ObservationId));
        RequireCleanText(record.RecordedUtc, nameof(record.RecordedUtc));
        if (!DateTimeOffset.TryParse(record.RecordedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _))
            throw new DomainException(InvalidFlywheelRecordCode, "RecordedUtc must be a valid ISO-8601 timestamp.");

        RequireCleanText(record.MachineId, nameof(record.MachineId));
        RequireCleanText(record.MachineProfile, nameof(record.MachineProfile));
        RequireCleanText(record.Origin, nameof(record.Origin));
        RequireCleanText(record.MaterialId, nameof(record.MaterialId));
        RequireCleanText(record.MaterialGrade, nameof(record.MaterialGrade));
        if (record.MaterialLot is not null) RequireCleanText(record.MaterialLot, nameof(record.MaterialLot));
        RequireCleanText(record.PunchId, nameof(record.PunchId));
        RequireCleanText(record.DieId, nameof(record.DieId));
        RequireCleanText(record.ModelId, nameof(record.ModelId));
        RequireCleanText(record.DatasetId, nameof(record.DatasetId));
        if (record.MeasuredLocation is not null) RequireCleanText(record.MeasuredLocation, nameof(record.MeasuredLocation));
        RequireCleanText(record.OutcomeStatus, nameof(record.OutcomeStatus));

        if (record.MachineProfile is not ("Y" or "Y1Y2"))
            throw new DomainException(InvalidFlywheelRecordCode, $"Invalid MachineProfile '{record.MachineProfile}'.");
        if (record.Origin is not (SimDemoOrigin or PhysicalMeasuredOrigin))
            throw new DomainException(InvalidFlywheelRecordCode, $"Invalid Origin '{record.Origin}'.");
        if (record.OutcomeStatus is not ("APPLIED" or "REJECTED" or "SCRAPPED" or "OK"))
            throw new DomainException(InvalidFlywheelRecordCode, $"Invalid OutcomeStatus '{record.OutcomeStatus}'.");
        if (record.MeasuredLocation is not (null or "CENTER" or "LEFT_Y1" or "RIGHT_Y2"))
            throw new DomainException(InvalidFlywheelRecordCode, $"Invalid MeasuredLocation '{record.MeasuredLocation}'.");
        if (record.SchemaVersion < 1 || record.DatasetRevision < 1 || record.DwellMs < 0)
            throw new DomainException(InvalidFlywheelRecordCode, "SchemaVersion, DatasetRevision, or DwellMs out of range.");

        RequirePositive(record.StrengthUtsMpa, nameof(record.StrengthUtsMpa));
        RequirePositive(record.ThicknessMm, nameof(record.ThicknessMm));
        RequirePositive(record.BendLengthMm, nameof(record.BendLengthMm));
        RequireNonNegative(record.PunchRadiusMm, nameof(record.PunchRadiusMm));
        RequireOpenAngle(record.PunchAngleDeg, nameof(record.PunchAngleDeg));
        RequirePositive(record.DieVMm, nameof(record.DieVMm));
        RequireNonNegative(record.DieRadiusMm, nameof(record.DieRadiusMm));
        RequireOpenAngle(record.DieAngleDeg, nameof(record.DieAngleDeg));
        RequirePositive(record.BendSpeedMmPerSec, nameof(record.BendSpeedMmPerSec));
        RequireOpenAngle(record.TargetAngleUnloadedDeg, nameof(record.TargetAngleUnloadedDeg));
        RequirePositive(record.NominalDepthMm, nameof(record.NominalDepthMm));
        RequireFinite(record.AppliedCorrectionMm, nameof(record.AppliedCorrectionMm));
        RequirePositive(record.AppliedDepthMm, nameof(record.AppliedDepthMm));
        if (record.PredictedForceN is { } fn) RequirePositive(fn, nameof(record.PredictedForceN));
        if (record.MeasuredAngleUnloadedDeg is { } ma) RequireOpenAngle(ma, nameof(record.MeasuredAngleUnloadedDeg));
        if (record.ComputedDeltaDMm is { } dd) RequireFinite(dd, nameof(record.ComputedDeltaDMm));
        if (record.SpringbackErrorDeg is { } sb) RequireFinite(sb, nameof(record.SpringbackErrorDeg));
    }

    public Action<SqliteConnection> CreateCompanionWriter(FlywheelExportRecordDto record)
    {
        ValidateFlywheelRecord(record);
        return conn => { ArgumentNullException.ThrowIfNull(conn); _ = InsertOrVerifyIdempotent(conn, record); };
    }

    public bool AppendObservation(FlywheelExportRecordDto record, UserRole actorRole, string actorSessionId)
    {
        ValidateFlywheelRecord(record);
        RequireSessionAndRole(actorRole, actorSessionId);
        if (_store.Context.IsReadOnlyFallback)
            throw new DomainException(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode, "Storage is in read-only migration fallback mode.");

        return _store.ExecuteInImmediateTransaction(conn =>
        {
            if (!InsertOrVerifyIdempotent(conn, record)) return false;
            InsertAuditEntry(
                conn, record.RecordedUtc, actorRole, actorSessionId, "AppendFlywheelObservation",
                "bend_observation", record.ObservationId, "obs:" + record.ObservationId,
                "COMMITTED", $"origin={record.Origin};outcome={record.OutcomeStatus}");
            return true;
        });
    }

    public IReadOnlyList<FlywheelExportRecordDto> QueryPhysicalCalibrationRecords(
        string? materialId = null, double? thicknessMm = null, string? dieId = null)
    {
        if (materialId is not null && string.IsNullOrWhiteSpace(materialId))
            throw new DomainException(InvalidFlywheelRecordCode, "materialId filter cannot be whitespace.");
        if (dieId is not null && string.IsNullOrWhiteSpace(dieId))
            throw new DomainException(InvalidFlywheelRecordCode, "dieId filter cannot be whitespace.");
        if (thicknessMm is { } t) RequirePositive(t, nameof(thicknessMm));

        using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
        using var cmd = SqliteDatabaseManager.CreateCmd(conn, $"""
            SELECT {SelectColumnsSql} FROM bend_observations
            WHERE origin = 'PHYSICAL_MEASURED'
              AND ($matId IS NULL OR material_id = $matId)
              AND ($t IS NULL OR ABS(thickness_mm - $t) <= 1e-6)
              AND ($dieId IS NULL OR die_id = $dieId)
            ORDER BY seq_no ASC;
            """, ("$matId", materialId), ("$t", thicknessMm), ("$dieId", dieId));
        using var reader = cmd.ExecuteReader();
        var list = new List<FlywheelExportRecordDto>();
        while (reader.Read())
        {
            var rec = MapReaderToDto(reader);
            if (!string.Equals(rec.Origin, PhysicalMeasuredOrigin, StringComparison.Ordinal))
                throw new DomainException("FLYWHEEL_ORIGIN_ISOLATION_BREACH", $"Non-physical origin '{rec.Origin}' blocked.");
            list.Add(rec);
        }

        return list.AsReadOnly();
    }

    public IReadOnlyList<FlywheelExportRecordDto> ListObservations(string? originFilter = null, int limit = 500)
    {
        if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit), "Limit must be >= 1.");
        ValidateOriginFilter(originFilter);
        using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
        return QueryByOrigin(conn, originFilter, limit);
    }

    public string ExportJsonl(UserRole callerRole, string callerSessionId, string? originFilter = null)
    {
        RequireSessionAndRole(callerRole, callerSessionId);
        string utcNow = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        if (callerRole != UserRole.Service)
        {
            if (!_store.Context.IsReadOnlyFallback)
            {
                string safeObj = originFilter is SimDemoOrigin or PhysicalMeasuredOrigin ? originFilter : (originFilter is null ? "ALL" : "FILTER");
                _store.ExecuteInImmediateTransaction(conn =>
                {
                    InsertAuditEntry(
                        conn, utcNow, callerRole, callerSessionId, "ExportFlywheelJsonl", "flywheel", safeObj,
                        "export:" + Guid.NewGuid().ToString("N"), IpcProtocolV1.AuthRoleForbiddenCode, "role_denied");
                    return 0;
                });
            }

            throw new DomainException(IpcProtocolV1.AuthRoleForbiddenCode, "Only Service role may export Data Flywheel JSONL.");
        }

        ValidateOriginFilter(originFilter);
        if (_store.Context.IsReadOnlyFallback)
        {
            using var roConn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
            return SerializeRecordsJsonl(QueryByOrigin(roConn, originFilter, limit: null));
        }

        return _store.ExecuteInImmediateTransaction(conn =>
        {
            var records = QueryByOrigin(conn, originFilter, limit: null);
            string jsonl = SerializeRecordsJsonl(records);
            InsertAuditEntry(
                conn, utcNow, callerRole, callerSessionId, "ExportFlywheelJsonl", "flywheel", originFilter ?? "ALL",
                "export:" + Guid.NewGuid().ToString("N"), "COMMITTED", $"count={records.Count};origin={originFilter ?? "ALL"}");
            return jsonl;
        });
    }

    private static string SerializeRecordsJsonl(IReadOnlyList<FlywheelExportRecordDto> records)
    {
        if (records.Count == 0) return string.Empty;
        var lines = new string[records.Count];
        for (int i = 0; i < records.Count; i++)
        {
            ValidateFlywheelRecord(records[i]);
            lines[i] = JsonSerializer.Serialize(records[i], ContractJson.DefaultOptions);
        }

        return string.Join('\n', lines);
    }

    private static IReadOnlyList<FlywheelExportRecordDto> QueryByOrigin(SqliteConnection conn, string? originFilter, int? limit)
    {
        string sql = limit.HasValue
            ? $"SELECT {SelectColumnsSql} FROM bend_observations WHERE ($origin IS NULL OR origin = $origin) ORDER BY seq_no ASC LIMIT $limit;"
            : $"SELECT {SelectColumnsSql} FROM bend_observations WHERE ($origin IS NULL OR origin = $origin) ORDER BY seq_no ASC;";
        using var cmd = limit.HasValue
            ? SqliteDatabaseManager.CreateCmd(conn, sql, ("$origin", originFilter), ("$limit", limit.Value))
            : SqliteDatabaseManager.CreateCmd(conn, sql, ("$origin", originFilter));
        using var reader = cmd.ExecuteReader();
        var list = new List<FlywheelExportRecordDto>();
        while (reader.Read()) list.Add(MapReaderToDto(reader));
        return list.AsReadOnly();
    }

    private static bool InsertOrVerifyIdempotent(SqliteConnection conn, FlywheelExportRecordDto r)
    {
        using (var chk = SqliteDatabaseManager.CreateCmd(conn,
            $"SELECT {SelectColumnsSql} FROM bend_observations WHERE observation_id = $obsId;", ("$obsId", r.ObservationId)))
        using (var reader = chk.ExecuteReader())
        {
            if (reader.Read())
            {
                if (!EqualityComparer<FlywheelExportRecordDto>.Default.Equals(MapReaderToDto(reader), r))
                    throw new DomainException(DuplicateMismatchCode, $"Observation '{r.ObservationId}' already exists with different content.");
                return false;
            }
        }

        using var ins = SqliteDatabaseManager.CreateCmd(conn, $"""
            INSERT INTO bend_observations ({SelectColumnsSql}) VALUES (
                $obsId, $utc, $mId, $mProf, $origin, $sVer, $matId, $matGrade, $matLot, $uts, $tMm, $bLen,
                $puId, $puRad, $puAng, $diId, $diV, $diRad, $diAng, $bSpd, $dwell, $tgtAng, $modId, $dsId, $dsRev,
                $nomD, $appCorr, $appD, $predF, $measAng, $measLoc, $deltaD, $sbErr, $outcome);
            """,
            ("$obsId", r.ObservationId), ("$utc", r.RecordedUtc), ("$mId", r.MachineId), ("$mProf", r.MachineProfile),
            ("$origin", r.Origin), ("$sVer", r.SchemaVersion), ("$matId", r.MaterialId), ("$matGrade", r.MaterialGrade),
            ("$matLot", r.MaterialLot ?? string.Empty), ("$uts", Norm(r.StrengthUtsMpa)), ("$tMm", Norm(r.ThicknessMm)),
            ("$bLen", Norm(r.BendLengthMm)), ("$puId", r.PunchId), ("$puRad", Norm(r.PunchRadiusMm)), ("$puAng", Norm(r.PunchAngleDeg)),
            ("$diId", r.DieId), ("$diV", Norm(r.DieVMm)), ("$diRad", Norm(r.DieRadiusMm)), ("$diAng", Norm(r.DieAngleDeg)),
            ("$bSpd", Norm(r.BendSpeedMmPerSec)), ("$dwell", r.DwellMs), ("$tgtAng", Norm(r.TargetAngleUnloadedDeg)),
            ("$modId", r.ModelId), ("$dsId", r.DatasetId), ("$dsRev", r.DatasetRevision),
            ("$nomD", Norm(r.NominalDepthMm)), ("$appCorr", Norm(r.AppliedCorrectionMm)), ("$appD", Norm(r.AppliedDepthMm)),
            ("$predF", Norm(r.PredictedForceN)), ("$measAng", Norm(r.MeasuredAngleUnloadedDeg)), ("$measLoc", r.MeasuredLocation),
            ("$deltaD", Norm(r.ComputedDeltaDMm)), ("$sbErr", Norm(r.SpringbackErrorDeg)), ("$outcome", r.OutcomeStatus));
        ins.ExecuteNonQuery();
        return true;
    }

    private static FlywheelExportRecordDto MapReaderToDto(SqliteDataReader r)
    {
        string rawLot = r.GetString(8);
        return new FlywheelExportRecordDto(
            FlywheelExportRecordDto.RequiredExportSchema,
            r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5),
            r.GetString(6), r.GetString(7), rawLot.Length == 0 ? null : rawLot,
            r.GetDouble(9), r.GetDouble(10), r.GetDouble(11),
            r.GetString(12), r.GetDouble(13), r.GetDouble(14), r.GetString(15), r.GetDouble(16), r.GetDouble(17), r.GetDouble(18),
            r.GetDouble(19), r.GetInt32(20), r.GetDouble(21), r.GetString(22), r.GetString(23), r.GetInt64(24),
            r.GetDouble(25), r.GetDouble(26), r.GetDouble(27),
            r.IsDBNull(28) ? null : r.GetDouble(28), r.IsDBNull(29) ? null : r.GetDouble(29),
            r.IsDBNull(30) ? null : r.GetString(30), r.IsDBNull(31) ? null : r.GetDouble(31),
            r.IsDBNull(32) ? null : r.GetDouble(32), r.GetString(33));
    }

    private static void InsertAuditEntry(
        SqliteConnection conn, string utc, UserRole role, string sessionId, string action,
        string objectKind, string objectId, string token, string outcomeCode, string detail)
    {
        using var cmd = SqliteDatabaseManager.CreateCmd(conn, """
            INSERT INTO audit_ledger (recorded_utc, actor_role, actor_session_id, action, object_kind, object_id, token, outcome_code, redacted_detail)
            VALUES ($utc, $role, $session, $action, $kind, $id, $token, $outcome, $detail);
            """,
            ("$utc", utc), ("$role", role.ToString()), ("$session", sessionId), ("$action", action),
            ("$kind", objectKind), ("$id", objectId), ("$token", token), ("$outcome", outcomeCode), ("$detail", detail));
        cmd.ExecuteNonQuery();
    }

    private static void RequireSessionAndRole(UserRole role, string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) throw new ArgumentException("Session ID is required.", nameof(sessionId));
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role), "UserRole is undefined.");
    }

    private static void ValidateOriginFilter(string? originFilter)
    {
        if (originFilter is not (null or SimDemoOrigin or PhysicalMeasuredOrigin))
            throw new DomainException(InvalidFlywheelRecordCode, $"Invalid originFilter '{originFilter}'.");
    }

    private static void RequireCleanText(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException(InvalidFlywheelRecordCode, $"{fieldName} is required.");
        for (int i = 0; i < value.Length; i++)
            if (value[i] < 0x20 || value[i] == 0x7F)
                throw new DomainException(InvalidFlywheelRecordCode, $"{fieldName} contains control characters.");
        if (ContainsRedactionViolation(value))
            throw new DomainException(RedactionViolationCode, $"Field '{fieldName}' contains forbidden host path, credential, or PII.");
    }

    private static bool ContainsRedactionViolation(string s)
    {
        if (s.Contains('\\') || s.Contains('@') || s.Contains(":/", StringComparison.Ordinal)
            || s.StartsWith('/') || s.StartsWith("~/", StringComparison.Ordinal)
            || s.Contains("../", StringComparison.Ordinal) || s.Contains("/..", StringComparison.Ordinal))
            return true;

        for (int i = 0; i < ForbiddenSecretTokens.Length; i++)
            if (s.Contains(ForbiddenSecretTokens[i], StringComparison.OrdinalIgnoreCase))
                return true;

        if (s.Contains('/'))
        {
            string[] parts = s.Split('/');
            for (int i = 0; i < parts.Length; i++)
                for (int j = 0; j < ForbiddenPathSegments.Length; j++)
                    if (string.Equals(parts[i], ForbiddenPathSegments[j], StringComparison.OrdinalIgnoreCase))
                        return true;
        }

        return false;
    }

    private static double Norm(double v) => v == 0.0 ? 0.0 : v;
    private static double? Norm(double? v) => v.HasValue ? Norm(v.Value) : null;
    private static void RequireFinite(double v, string name) { if (!double.IsFinite(v)) throw new DomainException(InvalidFlywheelRecordCode, $"{name} must be finite."); }
    private static void RequirePositive(double v, string name) { if (!double.IsFinite(v) || v <= 0.0) throw new DomainException(InvalidFlywheelRecordCode, $"{name} must be > 0."); }
    private static void RequireNonNegative(double v, string name) { if (!double.IsFinite(v) || v < 0.0) throw new DomainException(InvalidFlywheelRecordCode, $"{name} must be >= 0."); }
    private static void RequireOpenAngle(double v, string name) { if (!double.IsFinite(v) || v <= 0.0 || v >= 180.0) throw new DomainException(InvalidFlywheelRecordCode, $"{name} must be in (0, 180)."); }
}
