using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;

namespace Pressbrake.Storage.Sqlite;

public sealed record StoredObjectRecord(string ObjectKind, string ObjectId, long Revision, string PayloadJson, string UpdatedUtc);

public sealed record AuditEntryRecord(
    long SeqId, string RecordedUtc, string ActorRole, string ActorSessionId, string Action,
    string ObjectKind, string ObjectId, string Token, string OutcomeCode, string RedactedDetail);

public sealed record CasMutationRequest(
    RequestKey RequestKey, string Action, string ObjectKind, string ObjectId, long ExpectedRevision,
    string NewPayloadJson, UserRole ActorRole, string ActorSessionId, string RedactedAuditDetail, string RecordedUtc);

public enum CasMutationOutcome { Committed = 0, IdempotentReplay = 1, TokenDigestMismatch = 2, RevisionConflict = 3, ReadOnlyRejected = 4 }

public sealed record CasMutationResult(
    CasMutationOutcome Outcome, string? ErrorCode, OperationReceipt? Receipt, long CurrentRevision, string? SnapshotJson);

public class SqliteAtomicStore
{
    private readonly record struct StoredOperationRow(
        string OwnerScope, string Action, string ObjectKind, string ObjectId,
        OperationOutcome Outcome, long ExpectedRev, long? NewRev, string RequestDigest, string? SnapshotJson);

    public SqliteStoreContext Context { get; }

    public SqliteAtomicStore(SqliteStoreContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Context = context;
    }

    public CasMutationResult ExecuteCasMutation(CasMutationRequest req, Action<SqliteConnection>? inTransactionCompanionWrite = null)
    {
        ValidateMutationRequest(req);
        if (Context.IsReadOnlyFallback)
            return new CasMutationResult(CasMutationOutcome.ReadOnlyRejected, SqliteDatabaseManager.ReadOnlyMigrationFallbackCode, null, 0, null);

        return ExecuteInImmediateTransaction(conn =>
        {
            var (currentRev, currentPayload) = ReadCurrentObjectState(conn, req.ObjectKind, req.ObjectId);
            var existingOp = ReadOperationRow(conn, req.RequestKey.Token);
            if (existingOp is { } op)
            {
                if (string.Equals(op.RequestDigest, req.RequestKey.RequestDigest, StringComparison.Ordinal)
                    && string.Equals(op.OwnerScope, req.RequestKey.OwnerScope, StringComparison.Ordinal)
                    && string.Equals(op.Action, req.Action, StringComparison.Ordinal)
                    && string.Equals(op.ObjectKind, req.ObjectKind, StringComparison.Ordinal)
                    && string.Equals(op.ObjectId, req.ObjectId, StringComparison.Ordinal)
                    && op.ExpectedRev == req.ExpectedRevision)
                {
                    var replayReceipt = new OperationReceipt(req.RequestKey.Token, op.Outcome, op.ExpectedRev, op.NewRev, op.RequestDigest);
                    return new CasMutationResult(CasMutationOutcome.IdempotentReplay, null, replayReceipt, currentRev > 0 ? currentRev : (op.NewRev ?? 0), op.SnapshotJson);
                }

                InsertAuditLedgerEntry(conn, req, IpcProtocolV1.TokenDigestMismatchCode);
                return new CasMutationResult(CasMutationOutcome.TokenDigestMismatch, IpcProtocolV1.TokenDigestMismatchCode, null, currentRev, currentPayload);
            }

            if (req.ExpectedRevision != currentRev)
            {
                InsertAuditLedgerEntry(conn, req, IpcProtocolV1.RevisionConflictCode);
                return new CasMutationResult(CasMutationOutcome.RevisionConflict, IpcProtocolV1.RevisionConflictCode, null, currentRev, currentPayload);
            }

            long newRev = checked(currentRev + 1);
            string resultDigest = RequestKey.Create(req.RequestKey.Token, req.RequestKey.OwnerScope, "RESULT:" + req.Action, req.NewPayloadJson).RequestDigest;

            using (var objCmd = SqliteDatabaseManager.CreateCmd(conn, """
                INSERT INTO objects (object_kind, object_id, revision, payload_json, updated_utc)
                VALUES ($kind, $id, $rev, $payload, $utc)
                ON CONFLICT(object_kind, object_id) DO UPDATE SET
                    revision = excluded.revision, payload_json = excluded.payload_json, updated_utc = excluded.updated_utc;
                """,
                ("$kind", req.ObjectKind), ("$id", req.ObjectId), ("$rev", newRev), ("$payload", req.NewPayloadJson), ("$utc", req.RecordedUtc)))
            {
                objCmd.ExecuteNonQuery();
            }

            using (var opCmd = SqliteDatabaseManager.CreateCmd(conn, """
                INSERT INTO operations (token, owner_scope, action, object_kind, object_id, request_digest, outcome, expected_revision, new_revision, result_digest, snapshot_json, recorded_utc)
                VALUES ($token, $scope, $action, $kind, $id, $reqDigest, $outcome, $expectedRev, $newRev, $resDigest, $snapshot, $utc);
                """,
                ("$token", req.RequestKey.Token), ("$scope", req.RequestKey.OwnerScope), ("$action", req.Action),
                ("$kind", req.ObjectKind), ("$id", req.ObjectId),
                ("$reqDigest", req.RequestKey.RequestDigest), ("$outcome", nameof(OperationOutcome.Committed)),
                ("$expectedRev", req.ExpectedRevision), ("$newRev", newRev), ("$resDigest", resultDigest),
                ("$snapshot", req.NewPayloadJson), ("$utc", req.RecordedUtc)))
            {
                opCmd.ExecuteNonQuery();
            }

            InsertAuditLedgerEntry(conn, req, "COMMITTED");
            inTransactionCompanionWrite?.Invoke(conn);

            var receipt = new OperationReceipt(req.RequestKey.Token, OperationOutcome.Committed, req.ExpectedRevision, newRev, req.RequestKey.RequestDigest);
            return new CasMutationResult(CasMutationOutcome.Committed, null, receipt, newRev, req.NewPayloadJson);
        });
    }

    public (OperationReceipt Receipt, string? SnapshotJson)? InspectOperation(string token)
    {
        RequireText(token, nameof(token));
        using var conn = SqliteDatabaseManager.OpenConnection(Context, writeRequired: false);
        if (ReadOperationRow(conn, token) is not { } op) return null;
        return (new OperationReceipt(token, op.Outcome, op.ExpectedRev, op.NewRev, op.RequestDigest), op.SnapshotJson);
    }

    public StoredObjectRecord? GetObject(string objectKind, string objectId)
    {
        RequireText(objectKind, nameof(objectKind));
        RequireText(objectId, nameof(objectId));
        using var conn = SqliteDatabaseManager.OpenConnection(Context, writeRequired: false);
        using var cmd = SqliteDatabaseManager.CreateCmd(conn,
            "SELECT object_kind, object_id, revision, payload_json, updated_utc FROM objects WHERE object_kind = $kind AND object_id = $id;",
            ("$kind", objectKind), ("$id", objectId));
        using var r = cmd.ExecuteReader();
        return r.Read() ? new StoredObjectRecord(r.GetString(0), r.GetString(1), r.GetInt64(2), r.GetString(3), r.GetString(4)) : null;
    }

    public IReadOnlyList<StoredObjectRecord> ListObjects(string objectKind)
    {
        RequireText(objectKind, nameof(objectKind));
        using var conn = SqliteDatabaseManager.OpenConnection(Context, writeRequired: false);
        using var cmd = SqliteDatabaseManager.CreateCmd(conn,
            "SELECT object_kind, object_id, revision, payload_json, updated_utc FROM objects WHERE object_kind = $kind ORDER BY object_id ASC;",
            ("$kind", objectKind));
        using var r = cmd.ExecuteReader();
        var list = new List<StoredObjectRecord>();
        while (r.Read()) list.Add(new StoredObjectRecord(r.GetString(0), r.GetString(1), r.GetInt64(2), r.GetString(3), r.GetString(4)));
        return list.AsReadOnly();
    }

    public IReadOnlyList<AuditEntryRecord> ListAuditEntries(int limit = 100, long afterSeqId = 0)
    {
        if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(limit), "Limit must be positive.");
        if (afterSeqId < 0) throw new ArgumentOutOfRangeException(nameof(afterSeqId), "Sequence cursor cannot be negative.");
        using var conn = SqliteDatabaseManager.OpenConnection(Context, writeRequired: false);
        using var cmd = SqliteDatabaseManager.CreateCmd(conn, """
            SELECT seq_id, recorded_utc, actor_role, actor_session_id, action, object_kind, object_id, token, outcome_code, redacted_detail
            FROM audit_ledger WHERE seq_id > $afterSeq ORDER BY seq_id ASC LIMIT $limit;
            """, ("$afterSeq", afterSeqId), ("$limit", limit));
        using var r = cmd.ExecuteReader();
        var list = new List<AuditEntryRecord>();
        while (r.Read())
        {
            list.Add(new AuditEntryRecord(
                r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
                r.GetString(5), r.GetString(6), r.GetString(7), r.GetString(8), r.GetString(9)));
        }

        return list.AsReadOnly();
    }

    protected internal T ExecuteInImmediateTransaction<T>(Func<SqliteConnection, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (Context.IsReadOnlyFallback)
            throw new InvalidOperationException(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);

        using var conn = SqliteDatabaseManager.OpenConnection(Context, writeRequired: true);
        SqliteDatabaseManager.ExecuteSql(conn, "BEGIN IMMEDIATE;");
        try
        {
            T result = work(conn);
            SqliteDatabaseManager.ExecuteSql(conn, "COMMIT;");
            return result;
        }
        catch
        {
            SqliteDatabaseManager.TryRollback(conn, Context.Pooling);
            throw;
        }
    }

    private static (long CurrentRevision, string? PayloadJson) ReadCurrentObjectState(SqliteConnection conn, string objectKind, string objectId)
    {
        using var cmd = SqliteDatabaseManager.CreateCmd(conn,
            "SELECT revision, payload_json FROM objects WHERE object_kind = $kind AND object_id = $id;",
            ("$kind", objectKind), ("$id", objectId));
        using var r = cmd.ExecuteReader();
        return r.Read() ? (r.GetInt64(0), r.GetString(1)) : (0L, null);
    }

    private static StoredOperationRow? ReadOperationRow(SqliteConnection conn, string token)
    {
        using var cmd = SqliteDatabaseManager.CreateCmd(conn,
            "SELECT owner_scope, action, object_kind, object_id, outcome, expected_revision, new_revision, request_digest, snapshot_json FROM operations WHERE token = $token;",
            ("$token", token));
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new StoredOperationRow(
            r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3),
            ParseStoredOutcome(r.GetString(4)), r.GetInt64(5),
            r.IsDBNull(6) ? null : r.GetInt64(6), r.GetString(7), r.IsDBNull(8) ? null : r.GetString(8));
    }

    private static OperationOutcome ParseStoredOutcome(string raw)
        => !string.IsNullOrEmpty(raw) && !char.IsAsciiDigit(raw[0]) && raw[0] is not ('-' or '+')
            && Enum.TryParse<OperationOutcome>(raw, ignoreCase: false, out var outcome)
            && Enum.IsDefined(outcome) && outcome != OperationOutcome.Unknown
            ? outcome
            : throw new DomainException("INVALID_STORED_OPERATION_OUTCOME", $"Invalid stored operation outcome '{raw}'.");

    private static void InsertAuditLedgerEntry(SqliteConnection conn, CasMutationRequest req, string outcomeCode)
    {
        using var cmd = SqliteDatabaseManager.CreateCmd(conn, """
            INSERT INTO audit_ledger (recorded_utc, actor_role, actor_session_id, action, object_kind, object_id, token, outcome_code, redacted_detail)
            VALUES ($utc, $role, $session, $action, $kind, $id, $token, $outcome, $detail);
            """,
            ("$utc", req.RecordedUtc), ("$role", req.ActorRole.ToString()), ("$session", req.ActorSessionId),
            ("$action", req.Action), ("$kind", req.ObjectKind), ("$id", req.ObjectId),
            ("$token", req.RequestKey.Token), ("$outcome", outcomeCode), ("$detail", req.RedactedAuditDetail));
        cmd.ExecuteNonQuery();
    }

    private static void ValidateMutationRequest(CasMutationRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);
        ArgumentNullException.ThrowIfNull(req.RequestKey);
        RequireText(req.Action, nameof(req.Action));
        RequireText(req.ObjectKind, nameof(req.ObjectKind));
        RequireText(req.ObjectId, nameof(req.ObjectId));
        RequireText(req.NewPayloadJson, nameof(req.NewPayloadJson));
        RequireText(req.ActorSessionId, nameof(req.ActorSessionId));
        RequireText(req.RecordedUtc, nameof(req.RecordedUtc));
        ArgumentNullException.ThrowIfNull(req.RedactedAuditDetail);
        if (req.ExpectedRevision < 0) throw new ArgumentOutOfRangeException(nameof(req), "ExpectedRevision cannot be negative.");
        if (!Enum.IsDefined(req.ActorRole)) throw new ArgumentOutOfRangeException(nameof(req), "ActorRole is undefined.");
    }

    private static void RequireText(string? value, string paramName)
        => _ = !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException($"{paramName} is required.", paramName);
}
