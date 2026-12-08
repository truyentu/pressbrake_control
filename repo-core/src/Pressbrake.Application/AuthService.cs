using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

internal static class AppCasHelper
{
    public static void UpsertObj(SqliteConnection conn, string kind, string id, long rev, string json, string utc)
    {
        using var c = conn.CreateCommand();
        c.CommandText = "INSERT INTO objects (object_kind, object_id, revision, payload_json, updated_utc) VALUES ($k, $i, $r, $p, $u) ON CONFLICT(object_kind, object_id) DO UPDATE SET revision = excluded.revision, payload_json = excluded.payload_json, updated_utc = excluded.updated_utc;";
        c.Parameters.AddWithValue("$k", kind); c.Parameters.AddWithValue("$i", id); c.Parameters.AddWithValue("$r", rev); c.Parameters.AddWithValue("$p", json); c.Parameters.AddWithValue("$u", utc); c.ExecuteNonQuery();
    }
    public static TransferResult<T> CommitStandalone<T>(SqliteAtomicStore store, string scope, string action, string kind, string id, long expRev, string json, UserRole role, string actorSession, string detail, string utc, PreparedBackupMutation<T> prep)
    {
        var cas = store.ExecuteCasMutation(new CasMutationRequest(RequestKey.Create($"{kind}:{action}:{Guid.NewGuid():N}", scope, action, $"{expRev}:{utc}"), action, kind, id, expRev, json, role, actorSession, detail, utc), prep.WriteCompanion);
        if (cas.Outcome != CasMutationOutcome.Committed) return TransferResult<T>.Fail(cas.ErrorCode ?? IpcProtocolV1.RevisionConflictCode);
        prep.ApplyInMemory(); return TransferResult<T>.Ok(prep.Entry);
    }
}

public sealed class AuthService
{
    public const string CredentialsObjectKind = "AUTH_CREDENTIALS", AuditStateObjectKind = "AUTH_AUDIT_STATE", GlobalObjectId = "GLOBAL", DevSeedRequiredFlag = "DEV_SEED_ONLY";
    public const int Pbkdf2Iterations = 100_000, MaxAllowedPbkdf2Iterations = 1_000_000, SaltByteLength = 16, HashByteLength = 32, MaxFailedAttempts = 5;
    public const long AutoLockTimeoutMs = 600_000L, CooldownDurationMs = 30_000L;
    private sealed record PersistedAuthCredentials(int Iterations, string SetupSaltHex, string SetupHashHex, string ServicePinSaltHex, string ServicePinHashHex, string ServiceKeySaltHex, string ServiceKeyHashHex, string UpdatedUtc);
    private sealed record PersistedAuditState(long EventCount, string LastAction, string UpdatedUtc, string? DigestKey = null);
    private sealed record VerifiedCreds(int Iterations, byte[] SetupSalt, byte[] SetupHash, byte[] ServicePinSalt, byte[] ServicePinHash, byte[] ServiceKeySalt, byte[] ServiceKeyHash, string UpdatedUtc);

    private readonly object _sync = new();
    private readonly SqliteAtomicStore _store;
    private byte[] _digestKey = [];
    private VerifiedCreds? _creds;
    private long _credRevision, _auditRevision, _authEpoch = 1, _lastTouchMonoMs, _cooldownStartMonoMs;
    private long? _expiresAtMonoMs, _cooldownUntilMonoMs;
    private UserRole _role = UserRole.Operator;
    private bool _serviceKeyPresent;
    private int _failedAttempts;
    private string _sessionId = $"auth-{Guid.NewGuid():N}";

    public AuthService(SqliteAtomicStore store) { ArgumentNullException.ThrowIfNull(store); _store = store; LoadFromStore(); }
    public bool FirstBootPinRequired { get { lock (_sync) return _creds is null; } }
    public long AuthEpoch { get { lock (_sync) return _authEpoch; } }
    public UserRole EvaluateRole(long nowMonoMs) { lock (_sync) { CheckAutoLockNoLock(nowMonoMs); return _role; } }
    public AuthSessionDto CaptureSession(long nowMonoMs) { lock (_sync) { CheckAutoLockNoLock(nowMonoMs); return BuildSessionNoLock(); } }
    public void TouchActivity(long nowMonoMs) { lock (_sync) { CheckAutoLockNoLock(nowMonoMs); if (_role != UserRole.Operator) { _lastTouchMonoMs = nowMonoMs; _expiresAtMonoMs = AddClamped(nowMonoMs, AutoLockTimeoutMs); } } }
    public string ComputePayloadDigestTag(string? payloadJson) { byte[] utf8 = Encoding.UTF8.GetBytes(payloadJson ?? string.Empty); try { return "hmac-sha256:" + Convert.ToHexStringLower(HMACSHA256.HashData(_digestKey, utf8)); } finally { CryptographicOperations.ZeroMemory(utf8); } }
    public TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareLockToOperator(string utc) => PrepareLockCore(utc, out _, out _, out _);
    public AuthSessionDto LockToOperator()
    {
        string utc = UtcIso();
        if (!_store.Context.IsReadOnlyFallback && PrepareLockCore(utc, out long expRev, out string json, out UserRole prev) is { Succeeded: true, Value: { } prep } && AppCasHelper.CommitStandalone(_store, "AUTH_AUDIT_STATE:GLOBAL", "AuthLockOperator", AuditStateObjectKind, GlobalObjectId, expRev, json, prev, _sessionId, "lock-operator", utc, prep).Succeeded) return prep.Entry;
        lock (_sync) { if (_role != UserRole.Operator || _expiresAtMonoMs is not null || _serviceKeyPresent) { _role = UserRole.Operator; _expiresAtMonoMs = null; _serviceKeyPresent = false; _authEpoch++; _sessionId = $"auth-{Guid.NewGuid():N}"; } return BuildSessionNoLock(); }
    }

    public TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareProvisionFirstBoot(string? setupPin, string? servicePin, string? serviceKeyToken, string utc) => PrepareProvisionCore(setupPin, servicePin, serviceKeyToken, utc, out _, out _);
    public TransferResult<AuthSessionDto> ProvisionFirstBoot(string? setupPin, string? servicePin, string? serviceKeyToken)
    {
        string utc = UtcIso(); var prep = PrepareProvisionCore(setupPin, servicePin, serviceKeyToken, utc, out long expRev, out string json);
        return !prep.Succeeded ? TransferResult<AuthSessionDto>.Fail(prep.ErrorCode!) : AppCasHelper.CommitStandalone(_store, "AUTH_CREDENTIALS:GLOBAL", "ProvisionFirstBoot", CredentialsObjectKind, GlobalObjectId, expRev, json, UserRole.Operator, _sessionId, "auth-first-boot-provisioned", utc, prep.Value!);
    }

    public TransferResult<AuthSessionDto> SeedForAutomatedTest(string? devSeedFlag, string setupPin = "2468", string servicePin = "975310", string serviceKeyToken = "DEV-SVC-KEY-01", UserRole initialRole = UserRole.Setup, long nowMonoMs = 0)
    {
        if (!string.Equals(devSeedFlag, DevSeedRequiredFlag, StringComparison.Ordinal) || !Enum.IsDefined(initialRole)) return TransferResult<AuthSessionDto>.Fail("DEV_SEED_FORBIDDEN");
        if (FirstBootPinRequired && ProvisionFirstBoot(setupPin, servicePin, serviceKeyToken) is { Succeeded: false } err) return err;
        lock (_sync)
        {
            _role = initialRole; _lastTouchMonoMs = nowMonoMs; _expiresAtMonoMs = initialRole == UserRole.Operator ? null : AddClamped(nowMonoMs, AutoLockTimeoutMs);
            _serviceKeyPresent = initialRole == UserRole.Service; _failedAttempts = 0; _cooldownUntilMonoMs = null; _authEpoch++;
            return TransferResult<AuthSessionDto>.Ok(BuildSessionNoLock());
        }
    }

    public TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareUnlockSetup(string? pin, long nowMonoMs, string utc) => PrepareUnlockCore(false, pin, null, nowMonoMs, utc, out _, out _);
    public TransferResult<AuthSessionDto> UnlockSetup(string? pin, long nowMonoMs)
        => UtcIso() is var utc && PrepareUnlockCore(false, pin, null, nowMonoMs, utc, out long expRev, out string json) is var p && p.Succeeded
            ? AppCasHelper.CommitStandalone(_store, "AUTH_AUDIT_STATE:GLOBAL", "AuthUnlockSetup", AuditStateObjectKind, GlobalObjectId, expRev, json, UserRole.Setup, p.Value!.Entry.SessionId, "unlock-setup-ok", utc, p.Value) : TransferResult<AuthSessionDto>.Fail(p.ErrorCode!);
    public TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareUnlockService(string? pin, string? serviceKeyToken, long nowMonoMs, string utc) => PrepareUnlockCore(true, pin, serviceKeyToken, nowMonoMs, utc, out _, out _);
    public TransferResult<AuthSessionDto> UnlockService(string? pin, string? serviceKeyToken, long nowMonoMs)
        => UtcIso() is var utc && PrepareUnlockCore(true, pin, serviceKeyToken, nowMonoMs, utc, out long expRev, out string json) is var p && p.Succeeded
            ? AppCasHelper.CommitStandalone(_store, "AUTH_AUDIT_STATE:GLOBAL", "AuthUnlockService", AuditStateObjectKind, GlobalObjectId, expRev, json, UserRole.Service, p.Value!.Entry.SessionId, "unlock-service-ok", utc, p.Value) : TransferResult<AuthSessionDto>.Fail(p.ErrorCode!);

    public TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareChangePin(UserRole targetRole, string? currentPin, string? newPin, long nowMonoMs, string utc) => PrepareChangePinCore(targetRole, currentPin, newPin, nowMonoMs, utc, out _, out _, out _);
    public TransferResult<AuthSessionDto> ChangePin(UserRole targetRole, string? currentPin, string? newPin, long nowMonoMs)
    {
        string utc = UtcIso(); var prep = PrepareChangePinCore(targetRole, currentPin, newPin, nowMonoMs, utc, out long expRev, out string json, out UserRole actor);
        return !prep.Succeeded ? TransferResult<AuthSessionDto>.Fail(prep.ErrorCode!) : AppCasHelper.CommitStandalone(_store, "AUTH_CREDENTIALS:GLOBAL", "ChangePin", CredentialsObjectKind, GlobalObjectId, expRev, json, actor, _sessionId, $"auth-pin-changed:{targetRole}", utc, prep.Value!);
    }

    private TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareUnlockCore(bool svc, string? pin, string? serviceKeyToken, long nowMonoMs, string utc, out long expRev, out string json)
    {
        expRev = 0; json = string.Empty;
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        lock (_sync)
        {
            CheckAutoLockNoLock(nowMonoMs);
            if (_creds is null) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail(IpcProtocolV1.FirstBootPinRequiredCode);
            if (IsCooldownActiveNoLock(nowMonoMs)) { RecordAuthAuditNoSecret("AuthCooldownBlocked", _role, "cooldown-blocked"); return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("AUTH_COOLDOWN_ACTIVE"); }
            bool ok = svc ? (VerifySecret(pin, _creds.ServicePinSalt, _creds.ServicePinHash, _creds.Iterations) & VerifySecret(serviceKeyToken, _creds.ServiceKeySalt, _creds.ServiceKeyHash, _creds.Iterations)) : VerifySecret(pin, _creds.SetupSalt, _creds.SetupHash, _creds.Iterations);
            if (!ok) { RecordFailureNoLock(nowMonoMs); RecordAuthAuditNoSecret("AuthFailed", _role, svc ? "unlock-service-failed" : "unlock-setup-failed"); return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("AUTH_INVALID_CREDENTIALS"); }
            UserRole nextRole = svc ? UserRole.Service : UserRole.Setup; string nextSid = $"auth-{Guid.NewGuid():N}"; long nextExp = AddClamped(nowMonoMs, AutoLockTimeoutMs);
            expRev = SyncAuditRevNoLock(); long nextAuditRev = expRev + 1; string aJson = BuildAuditJsonNoLock(nextAuditRev, svc ? "AuthUnlockService" : "AuthUnlockSetup", utc); json = aJson;
            return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Ok(new(new(nextSid, nextRole, false, nextExp, svc), conn => AppCasHelper.UpsertObj(conn, AuditStateObjectKind, GlobalObjectId, nextAuditRev, aJson, utc),
                () => { lock (_sync) { _role = nextRole; _serviceKeyPresent = svc; _lastTouchMonoMs = nowMonoMs; _expiresAtMonoMs = nextExp; _failedAttempts = 0; _cooldownUntilMonoMs = null; _authEpoch++; _sessionId = nextSid; _auditRevision = Math.Max(_auditRevision, nextAuditRev); } }));
        }
    }
    private TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareLockCore(string utc, out long expRev, out string json, out UserRole prev)
    {
        expRev = 0; json = string.Empty; prev = UserRole.Operator;
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        lock (_sync)
        {
            prev = _role; string nextSid = _role != UserRole.Operator || _expiresAtMonoMs is not null || _serviceKeyPresent ? $"auth-{Guid.NewGuid():N}" : _sessionId;
            expRev = SyncAuditRevNoLock(); long nextAuditRev = expRev + 1; string aJson = BuildAuditJsonNoLock(nextAuditRev, "AuthLockOperator", utc); json = aJson;
            return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Ok(new(new(nextSid, UserRole.Operator, _creds is null, null, false), conn => AppCasHelper.UpsertObj(conn, AuditStateObjectKind, GlobalObjectId, nextAuditRev, aJson, utc),
                () => { lock (_sync) { if (_role != UserRole.Operator || _expiresAtMonoMs is not null || _serviceKeyPresent) { _role = UserRole.Operator; _expiresAtMonoMs = null; _serviceKeyPresent = false; _authEpoch++; _sessionId = nextSid; } _auditRevision = Math.Max(_auditRevision, nextAuditRev); } }));
        }
    }

    private TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareProvisionCore(string? setupPin, string? servicePin, string? serviceKeyToken, string utc, out long expRev, out string json)
    {
        expRev = 0; json = string.Empty;
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        lock (_sync) if (_creds is not null) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("ALREADY_PROVISIONED");
        if (!IsValidPin(setupPin) || !IsValidPin(servicePin)) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("INVALID_PIN_FORMAT");
        if (FixedTimeAsciiEquals(setupPin!, servicePin!)) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("SETUP_SERVICE_PIN_MUST_DIFFER");
        if (!IsValidServiceKey(serviceKeyToken)) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("INVALID_SERVICE_KEY_FORMAT");
        var (s1, s2, s3) = GenerateThreeDistinctSalts();
        var verified = new VerifiedCreds(Pbkdf2Iterations, s1, DeriveHash(setupPin!, s1, Pbkdf2Iterations), s2, DeriveHash(servicePin!, s2, Pbkdf2Iterations), s3, DeriveHash(serviceKeyToken!, s3, Pbkdf2Iterations), utc);
        string payload = JsonSerializer.Serialize(ToPersisted(verified), FileTransferService.StrictJson);
        lock (_sync)
        {
            if (_creds is not null) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("ALREADY_PROVISIONED");
            expRev = _credRevision; json = payload; long nextRev = _credRevision + 1, nextAuditRev = SyncAuditRevNoLock() + 1; string aJson = BuildAuditJsonNoLock(nextAuditRev, "ProvisionFirstBoot", utc);
            return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Ok(new(new(_sessionId, UserRole.Operator, false, null, false),
                conn => { AppCasHelper.UpsertObj(conn, CredentialsObjectKind, GlobalObjectId, nextRev, payload, utc); AppCasHelper.UpsertObj(conn, AuditStateObjectKind, GlobalObjectId, nextAuditRev, aJson, utc); },
                () => { lock (_sync) { _creds = verified; _credRevision = nextRev; _auditRevision = Math.Max(_auditRevision, nextAuditRev); _role = UserRole.Operator; _expiresAtMonoMs = null; _serviceKeyPresent = false; _failedAttempts = 0; _cooldownUntilMonoMs = null; _authEpoch++; } }));
        }
    }

    private TransferResult<PreparedBackupMutation<AuthSessionDto>> PrepareChangePinCore(UserRole targetRole, string? currentPin, string? newPin, long nowMonoMs, string utc, out long expRev, out string json, out UserRole actor)
    {
        expRev = 0; json = string.Empty; actor = UserRole.Operator;
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        lock (_sync)
        {
            CheckAutoLockNoLock(nowMonoMs); actor = _role;
            if (_creds is null) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail(IpcProtocolV1.FirstBootPinRequiredCode);
            if (IsCooldownActiveNoLock(nowMonoMs)) { RecordAuthAuditNoSecret("AuthCooldownBlocked", _role, "cooldown-blocked"); return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("AUTH_COOLDOWN_ACTIVE"); }
            if (targetRole is not (UserRole.Setup or UserRole.Service) || _role == UserRole.Operator || (_role == UserRole.Setup && targetRole != UserRole.Setup)) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
            bool authOk = _role == UserRole.Service ? (VerifySecret(currentPin, _creds.ServicePinSalt, _creds.ServicePinHash, _creds.Iterations) | (targetRole == UserRole.Setup && VerifySecret(currentPin, _creds.SetupSalt, _creds.SetupHash, _creds.Iterations))) : VerifySecret(currentPin, _creds.SetupSalt, _creds.SetupHash, _creds.Iterations);
            if (!authOk) { RecordFailureNoLock(nowMonoMs); RecordAuthAuditNoSecret("AuthFailed", _role, "change-pin-auth-failed"); return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("AUTH_INVALID_CREDENTIALS"); }
            if (!IsValidPin(newPin)) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("INVALID_PIN_FORMAT");
            if (targetRole == UserRole.Setup ? VerifySecret(newPin, _creds.ServicePinSalt, _creds.ServicePinHash, _creds.Iterations) : VerifySecret(newPin, _creds.SetupSalt, _creds.SetupHash, _creds.Iterations)) return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Fail("SETUP_SERVICE_PIN_MUST_DIFFER");
            byte[] nextSalt = NewNonMatchingSalt(_creds.SetupSalt, _creds.ServicePinSalt, _creds.ServiceKeySalt), nextHash = DeriveHash(newPin!, nextSalt, _creds.Iterations);
            var nextVerified = targetRole == UserRole.Setup ? _creds with { SetupSalt = nextSalt, SetupHash = nextHash, UpdatedUtc = utc } : _creds with { ServicePinSalt = nextSalt, ServicePinHash = nextHash, UpdatedUtc = utc };
            string payload = JsonSerializer.Serialize(ToPersisted(nextVerified), FileTransferService.StrictJson);
            expRev = _credRevision; json = payload; long nextRev = _credRevision + 1, nextExp = AddClamped(nowMonoMs, AutoLockTimeoutMs), nextAuditRev = SyncAuditRevNoLock() + 1; string aJson = BuildAuditJsonNoLock(nextAuditRev, "ChangePin", utc);
            var previewDto = new AuthSessionDto(_sessionId, _role, false, nextExp, _serviceKeyPresent);
            return TransferResult<PreparedBackupMutation<AuthSessionDto>>.Ok(new(previewDto,
                conn => { AppCasHelper.UpsertObj(conn, CredentialsObjectKind, GlobalObjectId, nextRev, payload, utc); AppCasHelper.UpsertObj(conn, AuditStateObjectKind, GlobalObjectId, nextAuditRev, aJson, utc); },
                () => { lock (_sync) { _creds = nextVerified; _credRevision = nextRev; _auditRevision = Math.Max(_auditRevision, nextAuditRev); _failedAttempts = 0; _cooldownUntilMonoMs = null; _lastTouchMonoMs = nowMonoMs; _expiresAtMonoMs = nextExp; _authEpoch++; } }));
        }
    }

    private void LoadFromStore()
    {
        var auditRow = _store.GetObject(AuditStateObjectKind, GlobalObjectId);
        _auditRevision = auditRow?.Revision ?? 0L;
        _digestKey = auditRow is not null && TryLoadDigestKey(auditRow.PayloadJson, out var loadedKey) ? loadedKey : RandomNumberGenerator.GetBytes(HashByteLength);
        if (_store.GetObject(CredentialsObjectKind, GlobalObjectId) is not { } row) return;
        var p = JsonSerializer.Deserialize<PersistedAuthCredentials>(row.PayloadJson, FileTransferService.StrictJson) ?? throw new DomainException("CORRUPT_AUTH_STORE", "Null auth credentials.");
        byte[] s1 = Convert.FromHexString(p.SetupSaltHex), h1 = Convert.FromHexString(p.SetupHashHex), s2 = Convert.FromHexString(p.ServicePinSaltHex), h2 = Convert.FromHexString(p.ServicePinHashHex), s3 = Convert.FromHexString(p.ServiceKeySaltHex), h3 = Convert.FromHexString(p.ServiceKeyHashHex);
        if (p.Iterations is < Pbkdf2Iterations or > MaxAllowedPbkdf2Iterations || s1.Length != SaltByteLength || s2.Length != SaltByteLength || s3.Length != SaltByteLength || h1.Length != HashByteLength || h2.Length != HashByteLength || h3.Length != HashByteLength || CryptographicOperations.FixedTimeEquals(s1, s2) || CryptographicOperations.FixedTimeEquals(s1, s3) || CryptographicOperations.FixedTimeEquals(s2, s3))
            throw new DomainException("CORRUPT_AUTH_STORE", "Invalid PBKDF2 credential dimensions.");
        _creds = new(p.Iterations, s1, h1, s2, h2, s3, h3, p.UpdatedUtc); _credRevision = row.Revision;
    }
    private long SyncAuditRevNoLock() => _auditRevision = _store.GetObject(AuditStateObjectKind, GlobalObjectId)?.Revision ?? _auditRevision;
    private string BuildAuditJsonNoLock(long rev, string action, string utc) => JsonSerializer.Serialize(new PersistedAuditState(rev, action, utc, EncodeAp(_digestKey)), FileTransferService.StrictJson);
    private void RecordAuthAuditNoSecret(string action, UserRole actor, string redactedDetail)
    {
        if (_store.Context.IsReadOnlyFallback) return;
        long expRev = SyncAuditRevNoLock(); string utc = UtcIso(), payload = BuildAuditJsonNoLock(expRev + 1, action, utc);
        var cas = _store.ExecuteCasMutation(new CasMutationRequest(RequestKey.Create($"auth:audit:{action}:{Guid.NewGuid():N}", "AUTH_AUDIT_STATE:GLOBAL", action, payload), action, AuditStateObjectKind, GlobalObjectId, expRev, payload, actor, _sessionId, redactedDetail, utc));
        if (cas.Outcome == CasMutationOutcome.Committed) _auditRevision = cas.CurrentRevision;
    }
    private static string EncodeAp(byte[] b) { Span<char> c = stackalloc char[b.Length * 2]; for (int i = 0; i < b.Length; i++) { c[i * 2] = (char)('A' + (b[i] >> 4)); c[i * 2 + 1] = (char)('A' + (b[i] & 0xF)); } return new string(c); }
    private static bool TryLoadDigestKey(string json, out byte[] key) { key = []; try { using var d = JsonDocument.Parse(json); string? s = d.RootElement.TryGetProperty("digestKey", out var p) ? p.GetString() : (d.RootElement.TryGetProperty("DigestKey", out var p2) ? p2.GetString() : null); if (s is null || s.Length != HashByteLength * 2) return false; key = new byte[HashByteLength]; for (int i = 0; i < HashByteLength; i++) { int hi = s[i * 2] - 'A', lo = s[i * 2 + 1] - 'A'; if ((uint)hi > 15u || (uint)lo > 15u) return false; key[i] = (byte)((hi << 4) | lo); } return true; } catch { return false; } }
    private static PersistedAuthCredentials ToPersisted(VerifiedCreds v) => new(v.Iterations, Convert.ToHexStringLower(v.SetupSalt), Convert.ToHexStringLower(v.SetupHash), Convert.ToHexStringLower(v.ServicePinSalt), Convert.ToHexStringLower(v.ServicePinHash), Convert.ToHexStringLower(v.ServiceKeySalt), Convert.ToHexStringLower(v.ServiceKeyHash), v.UpdatedUtc);
    private void CheckAutoLockNoLock(long nowMonoMs) { if (_role != UserRole.Operator && (nowMonoMs < _lastTouchMonoMs || (ulong)(nowMonoMs - _lastTouchMonoMs) >= (ulong)AutoLockTimeoutMs)) { _role = UserRole.Operator; _expiresAtMonoMs = null; _serviceKeyPresent = false; _authEpoch++; _sessionId = $"auth-{Guid.NewGuid():N}"; } }
    private bool IsCooldownActiveNoLock(long nowMonoMs) { if (_cooldownUntilMonoMs is not { } until) return false; if (nowMonoMs < _cooldownStartMonoMs || nowMonoMs < until) return true; _cooldownUntilMonoMs = null; _failedAttempts = 0; return false; }
    private void RecordFailureNoLock(long nowMonoMs) { if (++_failedAttempts >= MaxFailedAttempts) { _cooldownStartMonoMs = nowMonoMs; _cooldownUntilMonoMs = AddClamped(nowMonoMs, CooldownDurationMs); } }
    private AuthSessionDto BuildSessionNoLock() => new(_sessionId, _role, _creds is null, _expiresAtMonoMs, _serviceKeyPresent);
    internal void OverrideRoleForTest(UserRole role, long nowMonoMs) { lock (_sync) { _role = role; _lastTouchMonoMs = nowMonoMs; _expiresAtMonoMs = role == UserRole.Operator ? null : AddClamped(nowMonoMs, AutoLockTimeoutMs); _serviceKeyPresent = role == UserRole.Service; _authEpoch++; } }
    private static bool IsValidPin(string? pin) { if (pin is null || pin.Length is < 4 or > 8) return false; foreach (char c in pin) if (c is < '0' or > '9') return false; return true; }
    private static bool IsValidServiceKey(string? key) { if (key is null || key.Length is < 8 or > 64) return false; foreach (char c in key) if (c is < '!' or > '~') return false; return true; }
    private static bool FixedTimeAsciiEquals(string a, string b) { Span<byte> ba = stackalloc byte[16], bb = stackalloc byte[16]; for (int i = 0; i < 16; i++) { ba[i] = i < a.Length ? (byte)a[i] : (byte)0; bb[i] = i < b.Length ? (byte)b[i] : (byte)0; } bool eq = CryptographicOperations.FixedTimeEquals(ba, bb) & (a.Length == b.Length & a.Length <= 16); CryptographicOperations.ZeroMemory(ba); CryptographicOperations.ZeroMemory(bb); return eq; }
    private static byte[] DeriveHash(string secret, byte[] salt, int iterations) { byte[] utf8 = Encoding.UTF8.GetBytes(secret); try { return Rfc2898DeriveBytes.Pbkdf2(utf8, salt, iterations, HashAlgorithmName.SHA256, HashByteLength); } finally { CryptographicOperations.ZeroMemory(utf8); } }
    private static bool VerifySecret(string? candidate, byte[] salt, byte[] expectedHash, int iterations)
    {
        string bounded = candidate is null ? string.Empty : (candidate.Length > 128 ? candidate[..128] : candidate);
        byte[] utf8 = Encoding.UTF8.GetBytes(bounded), derived = Rfc2898DeriveBytes.Pbkdf2(utf8, salt, iterations, HashAlgorithmName.SHA256, HashByteLength);
        try { bool eq = CryptographicOperations.FixedTimeEquals(derived, expectedHash); return eq & (candidate is not null && candidate.Length <= 128); }
        finally { CryptographicOperations.ZeroMemory(utf8); CryptographicOperations.ZeroMemory(derived); }
    }
    private static (byte[] S1, byte[] S2, byte[] S3) GenerateThreeDistinctSalts() { byte[] s1 = RandomNumberGenerator.GetBytes(SaltByteLength), s2 = NewNonMatchingSalt(s1), s3 = NewNonMatchingSalt(s1, s2); return (s1, s2, s3); }
    private static byte[] NewNonMatchingSalt(params byte[][] existing) { while (true) { byte[] s = RandomNumberGenerator.GetBytes(SaltByteLength); if (existing.All(e => !CryptographicOperations.FixedTimeEquals(s, e))) return s; } }
    private static long AddClamped(long a, long delta) => a > long.MaxValue - delta ? long.MaxValue : a + delta;
    private static string UtcIso() => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
}
