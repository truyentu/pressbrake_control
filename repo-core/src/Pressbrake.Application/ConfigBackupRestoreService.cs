using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed record BackupMachineDefinitionSection(string MachineId, string ProfileCode, string ControllerKind, string Unit, long ProfileRevision);
public sealed record BackupCalibrationSection(string DatasetId, long DatasetRevision);
public sealed record BackupPreferencesSection(string LanguageCode, string OperatingMode, int DisplayClockOffsetMinutes);
public sealed record ConfigBackupPayload(BackupMachineDefinitionSection MachineDefinition, BackupCalibrationSection Calibration, BackupPreferencesSection Preferences);
public sealed record ConfigBackupEnvelope(string BackupId, string Name, string Comment, string CreatedUtc, string SchemaVersion, long SizeBytes, string PayloadSha256Hex, string Sha256Hex, ConfigBackupPayload Payload);
public sealed record BackupDryRunDiff(string BackupId, string TargetSha256Hex, ConfigBackupPayload Before, ConfigBackupPayload After, IReadOnlyList<string> ChangedTokens);
public sealed record BackupStatusDto(string RestoreStage, bool RestartRequired, string? LastBackupId, string? PreparedForBackupId, string? PreimageBackupId, string? ActiveRestoredBackupId, IReadOnlyList<BackupEntryDto> Entries);
public sealed record PreparedBackupMutation<T>(T Entry, Action<SqliteConnection> WriteCompanion, Action ApplyInMemory);

public sealed class ConfigBackupRestoreService
{
    public const string RequiredSchemaVersion = "PB_CONFIG_BACKUP_FIXTURE/1", ControllerKindToken = "SMC606_SIM", CalibrationDatasetToken = "DEMO_CALIBRATION";
    public const int MaxBackupBytes = 32 * 1024;
    private const string CatalogKind = "BACKUP_CATALOG", StateKind = "BACKUP_STATE", GlobalId = "GLOBAL";
    private sealed record BackupCatalogRecord(string BackupId, string Name, string Comment, string FileName, string CreatedUtc, string MachineId, string ProfileCode, long ProfileRevision, string Sha256Hex, bool ProtectedCopy, bool Tombstoned);
    private sealed record PersistedBackupState(int NextSeq, string RestoreStage, bool RestartRequired, string? LastBackupId, string? PreparedForBackupId, string? PreparedTargetSha256Hex, string? PreimageBackupId, string? PreimageSha256Hex, string? ActiveRestoredBackupId, string? CommittedAtBootId, string? StoredConfigSha256Hex, ConfigBackupPayload? StoredConfig);
    private sealed record CanonicalEnvelopeDigest(string BackupId, string Name, string Comment, string CreatedUtc, string SchemaVersion, long SizeBytes, string PayloadSha256Hex);
    private readonly object _sync = new();
    private readonly SqliteAtomicStore _store;
    private readonly FileTransferService _transfer;
    private readonly string _machineId;
    private string _profileCode;
    private readonly Dictionary<string, BackupCatalogRecord> _catalog = new(StringComparer.Ordinal);
    private PersistedBackupState _state = new(1, "IDLE", false, null, null, null, null, null, null, null, null, null);
    private long _stateRev;
    public ConfigBackupRestoreService(string machineId, MachineProfileKind profileKind, SqliteAtomicStore store, FileTransferService transfer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(machineId); ArgumentNullException.ThrowIfNull(store); ArgumentNullException.ThrowIfNull(transfer);
        _machineId = machineId; _store = store; _transfer = transfer;
        _profileCode = profileKind == MachineProfileKind.SingleY ? "Y" : profileKind == MachineProfileKind.DualY1Y2 ? "Y1Y2" : throw new ArgumentException("Unsupported machine profile.", nameof(profileKind));
        LoadFromStore();
    }
    public void SetActiveProfile(MachineProfileKind profileKind) { string next = profileKind == MachineProfileKind.SingleY ? "Y" : profileKind == MachineProfileKind.DualY1Y2 ? "Y1Y2" : throw new ArgumentException("Unsupported machine profile.", nameof(profileKind)); lock (_sync) _profileCode = next; }
    public string RestoreStage { get { lock (_sync) return _state.RestoreStage; } }
    public bool IsRestartRequired { get { lock (_sync) return _state.RestartRequired; } }
    public bool SuppressAutoMachineReady { get { lock (_sync) return _state.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED"; } }
    public ConfigBackupPayload? PendingOrActiveStoredConfig { get { lock (_sync) return _state.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" ? _state.StoredConfig : null; } }
    public TransferResult<BackupStatusDto> ListBackups(UserRole role)
    {
        if (!Enum.IsDefined(role)) return TransferResult<BackupStatusDto>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        lock (_sync) return TransferResult<BackupStatusDto>.Ok(BuildStatusNoLock(_state, _catalog.Values));
    }
    public async Task<TransferResult<PreparedBackupMutation<BackupEntryDto>>> PrepareCreateAsync(UserRole role, string? name, string? comment, ConfigBackupPayload currentCommitted, string utc, CancellationToken ct = default, string? explicitId = null)
    {
        if (role is not (UserRole.Setup or UserRole.Service)) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (!ValidatePayloadInvariants(currentCommitted) || !string.Equals(currentCommitted.MachineDefinition.MachineId, _machineId, StringComparison.Ordinal) || !string.Equals(currentCommitted.MachineDefinition.ProfileCode, _profileCode, StringComparison.Ordinal))
            return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("INVALID_BACKUP_SCHEMA");
        if (!FileTransferService.ValidatePortableName(name, 64, out string normName) || (explicitId is not null && !FileTransferService.ValidatePortableName(explicitId, 64, out _))) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("INVALID_BACKUP_NAME");
        if (!FileTransferService.ValidateRunes(comment ?? string.Empty, 160, false, out string normComment)) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("INVALID_BACKUP_COMMENT");
        string backupId, fileName; PersistedBackupState baseState; long nextStateRev, nextCatRev; int seq;
        lock (_sync)
        {
            if (_state.RestartRequired || _state.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("RESTORE_VERIFICATION_PENDING");
            if (_catalog.Values.Any(c => !c.Tombstoned && string.Equals(c.Name, normName, StringComparison.OrdinalIgnoreCase))) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("DUPLICATE_BACKUP_NAME");
            seq = _state.NextSeq; while (explicitId is null && (_catalog.ContainsKey($"BKP-{seq:D4}") || _transfer.LocalFileExistsNoThrow($"BKP-{seq:D4}.pbcfg.json"))) seq++;
            backupId = explicitId ?? $"BKP-{seq:D4}"; if (_catalog.ContainsKey(backupId)) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("PACKAGE_ALREADY_EXISTS");
            fileName = backupId + ".pbcfg.json"; baseState = _state; nextStateRev = _stateRev + 1; nextCatRev = (_store.GetObject(CatalogKind, backupId)?.Revision ?? 0L) + 1;
        }
        var built = BuildArtifactBytes(backupId, normName, normComment, utc, currentCommitted);
        if (!built.Succeeded) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(built.ErrorCode!);
        var writeRes = await _transfer.WriteLocalConfigArtifactAsync(fileName, built.Value!.Bytes, ct).ConfigureAwait(false);
        if (!writeRes.Succeeded) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(writeRes.ErrorCode!);
        var rec = new BackupCatalogRecord(backupId, normName, normComment, fileName, utc, _machineId, _profileCode, currentCommitted.MachineDefinition.ProfileRevision, built.Value.Env.Sha256Hex, false, false);
        var nextState = baseState with { NextSeq = explicitId is null ? seq + 1 : baseState.NextSeq, LastBackupId = backupId };
        var dto = ToDto(rec);
        return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Ok(new(dto,
            conn => { UpsertObj(conn, CatalogKind, backupId, nextCatRev, ToJson(rec), utc); UpsertObj(conn, StateKind, GlobalId, nextStateRev, ToJson(nextState), utc); },
            () => { lock (_sync) { _catalog[backupId] = rec; _state = nextState; _stateRev = nextStateRev; } }));
    }
    public async Task<TransferResult<BackupDryRunDiff>> DryRunRestoreAsync(UserRole role, string? backupIdOrFile, ConfigBackupPayload currentCommitted, CancellationToken ct = default)
    {
        if (role != UserRole.Service) return TransferResult<BackupDryRunDiff>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        var loaded = await LoadAndVerifyBackupAsync(backupIdOrFile, ct).ConfigureAwait(false);
        if (!loaded.Succeeded) return TransferResult<BackupDryRunDiff>.Fail(loaded.ErrorCode!);
        var changes = BuildDiffTokens(currentCommitted, loaded.Value!.Payload);
        return changes.Count == 0 ? TransferResult<BackupDryRunDiff>.Fail("RESTORE_NO_OP") : TransferResult<BackupDryRunDiff>.Ok(new(loaded.Value.BackupId, loaded.Value.Sha256Hex, currentCommitted, loaded.Value.Payload, changes));
    }
    public async Task<TransferResult<PreparedBackupMutation<BackupEntryDto>>> PrepareSavePreimageAsync(UserRole role, string? targetBackupId, ConfigBackupPayload currentCommitted, string utc, CancellationToken ct = default)
    {
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (string.IsNullOrWhiteSpace(targetBackupId)) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("BACKUP_NOT_FOUND");
        lock (_sync)
        {
            if (_state.RestartRequired || _state.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("RESTORE_VERIFICATION_PENDING");
            if (!_catalog.TryGetValue(targetBackupId, out var tc) || tc.Tombstoned) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("BACKUP_NOT_FOUND");
        }
        var targetRes = await LoadAndVerifyBackupAsync(targetBackupId, ct).ConfigureAwait(false);
        if (!targetRes.Succeeded) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(targetRes.ErrorCode!);
        if (BuildDiffTokens(currentCommitted, targetRes.Value!.Payload).Count == 0) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("RESTORE_NO_OP");
        string preId, preName, preFile; PersistedBackupState baseState; long nextStateRev, nextCatRev; int seq;
        lock (_sync)
        {
            if (_state.RestartRequired || _state.RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail("RESTORE_VERIFICATION_PENDING");
            seq = _state.NextSeq; while (_catalog.ContainsKey($"BKP-{seq:D4}") || _transfer.LocalFileExistsNoThrow($"BKP-{seq:D4}.pbcfg.json")) seq++;
            string basePreName = "Preimage_" + targetBackupId;
            preId = $"BKP-{seq:D4}"; preName = _catalog.Values.Any(c => !c.Tombstoned && string.Equals(c.Name, basePreName, StringComparison.OrdinalIgnoreCase)) ? $"{basePreName}_{seq:D4}" : basePreName; preFile = preId + ".pbcfg.json";
            baseState = _state; nextStateRev = _stateRev + 1; nextCatRev = (_store.GetObject(CatalogKind, preId)?.Revision ?? 0L) + 1;
        }
        var built = BuildArtifactBytes(preId, preName, "Protected recovery preimage", utc, currentCommitted);
        if (!built.Succeeded) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(built.ErrorCode!);
        var writeRes = await _transfer.WriteLocalConfigArtifactAsync(preFile, built.Value!.Bytes, ct).ConfigureAwait(false);
        if (!writeRes.Succeeded) return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Fail(writeRes.ErrorCode!);
        var preRec = new BackupCatalogRecord(preId, preName, "Protected recovery preimage", preFile, utc, _machineId, _profileCode, currentCommitted.MachineDefinition.ProfileRevision, built.Value.Env.Sha256Hex, true, false);
        var nextState = baseState with { NextSeq = seq + 1, RestoreStage = "PREPARED", PreparedForBackupId = targetBackupId, PreparedTargetSha256Hex = targetRes.Value.Sha256Hex, PreimageBackupId = preId, PreimageSha256Hex = built.Value.Env.Sha256Hex };
        return TransferResult<PreparedBackupMutation<BackupEntryDto>>.Ok(new(ToDto(preRec),
            conn => { UpsertObj(conn, CatalogKind, preId, nextCatRev, ToJson(preRec), utc); UpsertObj(conn, StateKind, GlobalId, nextStateRev, ToJson(nextState), utc); },
            () => { lock (_sync) { _catalog[preId] = preRec; _state = nextState; _stateRev = nextStateRev; } }));
    }

    public async Task<TransferResult<PreparedBackupMutation<BackupStatusDto>>> PrepareApplyRestoreAsync(UserRole role, string? targetBackupId, string? machineIdConfirmation, string currentBootId, ConfigBackupPayload currentCommitted, string utc, CancellationToken ct = default)
    {
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        PersistedBackupState snap; long nextStateRev;
        lock (_sync)
        {
            if (_state.RestoreStage != "PREPARED" || !string.Equals(_state.PreparedForBackupId, targetBackupId, StringComparison.Ordinal) || _state.PreimageBackupId is not { } pid || !_catalog.TryGetValue(pid, out var pc) || pc.Tombstoned || !pc.ProtectedCopy)
                return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("PREIMAGE_REQUIRED");
            snap = _state; nextStateRev = _stateRev + 1;
        }
        if (!string.Equals(machineIdConfirmation, _machineId, StringComparison.Ordinal)) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("CONFIRMATION_MISMATCH");
        var targetRes = await LoadAndVerifyBackupAsync(targetBackupId, ct).ConfigureAwait(false);
        if (!targetRes.Succeeded) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail(targetRes.ErrorCode!);
        var preRes = await LoadAndVerifyBackupAsync(snap.PreimageBackupId, ct).ConfigureAwait(false);
        if (!preRes.Succeeded) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail(preRes.ErrorCode!);
        if (!string.Equals(targetRes.Value!.Sha256Hex, snap.PreparedTargetSha256Hex, StringComparison.OrdinalIgnoreCase) || !string.Equals(preRes.Value!.Sha256Hex, snap.PreimageSha256Hex, StringComparison.OrdinalIgnoreCase))
            return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("SHA256_MISMATCH");
        if (BuildDiffTokens(currentCommitted, preRes.Value.Payload).Count > 0) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("STALE_PREIMAGE_CONTEXT_DRIFT");
        if (BuildDiffTokens(currentCommitted, targetRes.Value.Payload).Count == 0) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("RESTORE_NO_OP");
        var nextState = snap with { RestoreStage = "PENDING_RESTART", RestartRequired = true, ActiveRestoredBackupId = targetBackupId, CommittedAtBootId = currentBootId, StoredConfigSha256Hex = targetRes.Value.PayloadSha256Hex, StoredConfig = targetRes.Value.Payload };
        BackupStatusDto dto; lock (_sync) dto = BuildStatusNoLock(nextState, _catalog.Values);
        return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Ok(new(dto,
            conn => UpsertObj(conn, StateKind, GlobalId, nextStateRev, ToJson(nextState), utc),
            () => { lock (_sync) { _state = nextState; _stateRev = nextStateRev; } }));
    }
    public async Task<TransferResult<PreparedBackupMutation<BackupStatusDto>>> PrepareRollbackAsync(UserRole role, string? requestedPreimageId, string currentBootId, string utc, CancellationToken ct = default)
    {
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        PersistedBackupState snap; long nextStateRev;
        lock (_sync)
        {
            if (_state.RestoreStage is not ("PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") || _state.PreimageBackupId is not { } pid || (!string.IsNullOrWhiteSpace(requestedPreimageId) && !string.Equals(requestedPreimageId, pid, StringComparison.Ordinal)) || !_catalog.TryGetValue(pid, out var pc) || pc.Tombstoned || !pc.ProtectedCopy)
                return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("PREIMAGE_REQUIRED");
            snap = _state; nextStateRev = _stateRev + 1;
        }
        var preRes = await LoadAndVerifyBackupAsync(snap.PreimageBackupId, ct).ConfigureAwait(false);
        if (!preRes.Succeeded) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail(preRes.ErrorCode!);
        if (!string.Equals(preRes.Value!.Sha256Hex, snap.PreimageSha256Hex, StringComparison.OrdinalIgnoreCase)) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("SHA256_MISMATCH");
        var nextState = snap with { RestoreStage = "PENDING_RESTART", RestartRequired = true, ActiveRestoredBackupId = snap.PreimageBackupId, CommittedAtBootId = currentBootId, StoredConfigSha256Hex = preRes.Value.PayloadSha256Hex, StoredConfig = preRes.Value.Payload };
        BackupStatusDto dto; lock (_sync) dto = BuildStatusNoLock(nextState, _catalog.Values);
        return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Ok(new(dto,
            conn => UpsertObj(conn, StateKind, GlobalId, nextStateRev, ToJson(nextState), utc),
            () => { lock (_sync) { _state = nextState; _stateRev = nextStateRev; } }));
    }
    public TransferResult<PreparedBackupMutation<BackupStatusDto>> PreparePostVerify(UserRole role, string currentBootId, ConfigBackupPayload activeRuntimeConfig, string utc)
    {
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        lock (_sync)
        {
            if (_state.RestoreStage == "PENDING_RESTART" || string.Equals(_state.CommittedAtBootId, currentBootId, StringComparison.Ordinal))
                return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("RESTART_REQUIRED_BEFORE_VERIFY");
            if (_state.RestoreStage != "VERIFY_REQUIRED" || _state.StoredConfig is null) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("VERIFY_NOT_PENDING");
            if (!string.Equals(_state.StoredConfig.MachineDefinition.MachineId, _machineId, StringComparison.Ordinal) || !string.Equals(_state.StoredConfig.MachineDefinition.ProfileCode, _profileCode, StringComparison.Ordinal) || !string.Equals(ComputePayloadSha(_state.StoredConfig), _state.StoredConfigSha256Hex, StringComparison.OrdinalIgnoreCase) || BuildDiffTokens(activeRuntimeConfig, _state.StoredConfig).Count > 0)
                return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("POST_VERIFY_DRIFT");
            long nextStateRev = _stateRev + 1;
            var nextState = _state with { RestoreStage = "VERIFIED_SIM", RestartRequired = false };
            var dto = BuildStatusNoLock(nextState, _catalog.Values);
            return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Ok(new(dto,
                conn => UpsertObj(conn, StateKind, GlobalId, nextStateRev, ToJson(nextState), utc),
                () => { lock (_sync) { _state = nextState; _stateRev = nextStateRev; } }));
        }
    }
    public TransferResult<PreparedBackupMutation<BackupStatusDto>> PrepareDelete(UserRole role, string? backupId, string? nameConfirmation, string utc)
    {
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(backupId) || !_catalog.TryGetValue(backupId, out var cat) || cat.Tombstoned) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("BACKUP_NOT_FOUND");
            if (cat.ProtectedCopy || string.Equals(_state.PreimageBackupId, backupId, StringComparison.Ordinal) || string.Equals(_state.ActiveRestoredBackupId, backupId, StringComparison.Ordinal) || (_state.RestoreStage == "PREPARED" && string.Equals(_state.PreparedForBackupId, backupId, StringComparison.Ordinal)))
                return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("PROTECTED_BACKUP_CANNOT_DELETE");
            if (!string.Equals(nameConfirmation, cat.Name, StringComparison.Ordinal)) return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Fail("CONFIRMATION_MISMATCH");
            var tomb = cat with { Tombstoned = true }; long nextCatRev = (_store.GetObject(CatalogKind, backupId)?.Revision ?? 1L) + 1;
            bool updateLast = string.Equals(_state.LastBackupId, backupId, StringComparison.Ordinal);
            var nextState = updateLast ? _state with { LastBackupId = _catalog.Values.Where(x => !x.Tombstoned && !x.ProtectedCopy && !string.Equals(x.BackupId, backupId, StringComparison.Ordinal)).OrderBy(x => x.BackupId, StringComparer.Ordinal).LastOrDefault()?.BackupId } : _state;
            long nextStateRev = _stateRev + 1;
            var dto = BuildStatusNoLock(nextState, _catalog.Values.Select(x => x.BackupId == backupId ? tomb : x));
            return TransferResult<PreparedBackupMutation<BackupStatusDto>>.Ok(new(dto,
                conn => { UpsertObj(conn, CatalogKind, backupId, nextCatRev, ToJson(tomb), utc); if (updateLast) UpsertObj(conn, StateKind, GlobalId, nextStateRev, ToJson(nextState), utc); },
                () => { lock (_sync) { _catalog[backupId] = tomb; if (updateLast) { _state = nextState; _stateRev = nextStateRev; } } }));
        }
    }

    internal (ConfigBackupPayload Config, Action<SqliteConnection> WriteBootCompanion, Action ApplyInMemory)? TryPrepareBootActivation(string currentBootId, string utc)
    {
        lock (_sync)
        {
            if (_state.RestoreStage != "PENDING_RESTART" || _state.StoredConfig is null || string.Equals(_state.CommittedAtBootId, currentBootId, StringComparison.Ordinal)) return null;
            if (!ValidatePayloadInvariants(_state.StoredConfig) || !string.Equals(_state.StoredConfig.MachineDefinition.MachineId, _machineId, StringComparison.Ordinal) || !string.Equals(_state.StoredConfig.MachineDefinition.ProfileCode, _profileCode, StringComparison.Ordinal)) return null;
            long nextStateRev = _stateRev + 1;
            var nextState = _state with { RestoreStage = "VERIFY_REQUIRED", RestartRequired = false };
            return (_state.StoredConfig, conn => UpsertObj(conn, StateKind, GlobalId, nextStateRev, ToJson(nextState), utc), () => { lock (_sync) { _state = nextState; _stateRev = nextStateRev; } });
        }
    }

    private async Task<TransferResult<ConfigBackupEnvelope>> LoadAndVerifyBackupAsync(string? idOrFile, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idOrFile)) return TransferResult<ConfigBackupEnvelope>.Fail("BACKUP_NOT_FOUND");
        BackupCatalogRecord? cat = null; string fileName;
        lock (_sync)
        {
            if (_catalog.TryGetValue(idOrFile, out var found)) { if (found.Tombstoned) return TransferResult<ConfigBackupEnvelope>.Fail("BACKUP_NOT_FOUND"); cat = found; fileName = found.FileName; }
            else if (idOrFile.EndsWith(".pbcfg.json", StringComparison.OrdinalIgnoreCase)) fileName = idOrFile;
            else return TransferResult<ConfigBackupEnvelope>.Fail("BACKUP_NOT_FOUND");
        }
        var raw = await _transfer.ReadRawZoneFileAsync(TransferZoneKind.Local, fileName, UserRole.Service, ct).ConfigureAwait(false);
        if (!raw.Succeeded) return TransferResult<ConfigBackupEnvelope>.Fail(raw.ErrorCode!);
        if (raw.Value!.Length > MaxBackupBytes) return TransferResult<ConfigBackupEnvelope>.Fail("BACKUP_SIZE_LIMIT_EXCEEDED");
        ReadOnlySpan<byte> span = raw.Value.AsSpan(); if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF) span = span[3..];
        ConfigBackupEnvelope? env;
        try { env = JsonSerializer.Deserialize<ConfigBackupEnvelope>(span, FileTransferService.StrictJson); } catch { return TransferResult<ConfigBackupEnvelope>.Fail("INVALID_BACKUP_SCHEMA"); }
        if (env is null || env.Payload is null || env.Payload.MachineDefinition is null || env.Payload.Calibration is null || env.Payload.Preferences is null) return TransferResult<ConfigBackupEnvelope>.Fail("INVALID_BACKUP_SCHEMA");
        if (!string.Equals(env.SchemaVersion, RequiredSchemaVersion, StringComparison.Ordinal)) return TransferResult<ConfigBackupEnvelope>.Fail("UNSUPPORTED_BACKUP_SCHEMA");
        if (!string.Equals(env.Payload.MachineDefinition.Unit, "mm", StringComparison.Ordinal)) return TransferResult<ConfigBackupEnvelope>.Fail("UNSUPPORTED_BACKUP_UNIT");
        if (!ValidatePayloadInvariants(env.Payload) || !FileTransferService.ValidatePortableName(env.BackupId, 64, out _) || string.IsNullOrWhiteSpace(env.CreatedUtc) || !FileTransferService.ValidatePortableName(env.Name, 64, out _) || !FileTransferService.ValidateRunes(env.Comment, 160, false, out _) || (cat is not null && !string.Equals(cat.BackupId, env.BackupId, StringComparison.Ordinal))) return TransferResult<ConfigBackupEnvelope>.Fail("INVALID_BACKUP_SCHEMA");
        string payJson = ToJson(env.Payload), paySha = FileTransferService.Sha256Utf8(payJson);
        string envSha = FileTransferService.Sha256Utf8(ToJson(new CanonicalEnvelopeDigest(env.BackupId, env.Name, env.Comment, env.CreatedUtc, env.SchemaVersion, env.SizeBytes, paySha)));
        if (env.SizeBytes != Encoding.UTF8.GetByteCount(payJson) || !string.Equals(paySha, env.PayloadSha256Hex, StringComparison.OrdinalIgnoreCase) || !string.Equals(envSha, env.Sha256Hex, StringComparison.OrdinalIgnoreCase))
            return TransferResult<ConfigBackupEnvelope>.Fail("SHA256_MISMATCH");
        if (!string.Equals(env.Payload.MachineDefinition.MachineId, _machineId, StringComparison.Ordinal)) return TransferResult<ConfigBackupEnvelope>.Fail("MACHINE_BINDING_MISMATCH");
        if (!string.Equals(env.Payload.MachineDefinition.ProfileCode, _profileCode, StringComparison.Ordinal)) return TransferResult<ConfigBackupEnvelope>.Fail("PROFILE_MISMATCH");
        if (cat is not null && !string.Equals(cat.Sha256Hex, env.Sha256Hex, StringComparison.OrdinalIgnoreCase)) return TransferResult<ConfigBackupEnvelope>.Fail("SHA256_MISMATCH");
        return TransferResult<ConfigBackupEnvelope>.Ok(env);
    }
    private static TransferResult<(ConfigBackupEnvelope Env, byte[] Bytes)> BuildArtifactBytes(string id, string name, string comment, string utc, ConfigBackupPayload payload)
    {
        string payJson = ToJson(payload), paySha = FileTransferService.Sha256Utf8(payJson); long payBytes = Encoding.UTF8.GetByteCount(payJson);
        string envSha = FileTransferService.Sha256Utf8(ToJson(new CanonicalEnvelopeDigest(id, name, comment, utc, RequiredSchemaVersion, payBytes, paySha)));
        var env = new ConfigBackupEnvelope(id, name, comment, utc, RequiredSchemaVersion, payBytes, paySha, envSha, payload);
        byte[] bytes = Encoding.UTF8.GetBytes(ToJson(env));
        return bytes.Length > MaxBackupBytes ? TransferResult<(ConfigBackupEnvelope, byte[])>.Fail("BACKUP_SIZE_LIMIT_EXCEEDED") : TransferResult<(ConfigBackupEnvelope, byte[])>.Ok((env, bytes));
    }
    private void LoadFromStore()
    {
        foreach (var r in _store.ListObjects(CatalogKind)) { var rec = JsonSerializer.Deserialize<BackupCatalogRecord>(r.PayloadJson, FileTransferService.StrictJson)!; _catalog[rec.BackupId] = rec; }
        if (_store.GetObject(StateKind, GlobalId) is { } sr) { _stateRev = sr.Revision; _state = JsonSerializer.Deserialize<PersistedBackupState>(sr.PayloadJson, FileTransferService.StrictJson)!; }
    }
    private static bool ValidatePayloadInvariants(ConfigBackupPayload p) => p?.MachineDefinition is { ProfileCode: "Y" or "Y1Y2", ControllerKind: ControllerKindToken, Unit: "mm", ProfileRevision: >= 1 } md && !string.IsNullOrWhiteSpace(md.MachineId)
        && p.Calibration is { DatasetId: CalibrationDatasetToken, DatasetRevision: >= 1 } && p.Preferences is { LanguageCode: "VI" or "EN", OperatingMode: "AUTO" or "SEMI" or "MANUAL", DisplayClockOffsetMinutes: >= -840 and <= 840 };
    private static List<string> BuildDiffTokens(ConfigBackupPayload b, ConfigBackupPayload a)
    {
        var list = new List<string>();
        if (b.MachineDefinition.ProfileRevision != a.MachineDefinition.ProfileRevision) list.Add($"MachineDefinition.ProfileRevision:{b.MachineDefinition.ProfileRevision}->{a.MachineDefinition.ProfileRevision}");
        if (b.Calibration.DatasetRevision != a.Calibration.DatasetRevision) list.Add($"Calibration.DatasetRevision:{b.Calibration.DatasetRevision}->{a.Calibration.DatasetRevision}");
        if (b.Preferences.LanguageCode != a.Preferences.LanguageCode) list.Add($"Preferences.LanguageCode:{b.Preferences.LanguageCode}->{a.Preferences.LanguageCode}");
        if (b.Preferences.OperatingMode != a.Preferences.OperatingMode) list.Add($"Preferences.OperatingMode:{b.Preferences.OperatingMode}->{a.Preferences.OperatingMode}");
        if (b.Preferences.DisplayClockOffsetMinutes != a.Preferences.DisplayClockOffsetMinutes) list.Add($"Preferences.DisplayClockOffsetMinutes:{b.Preferences.DisplayClockOffsetMinutes}->{a.Preferences.DisplayClockOffsetMinutes}");
        return list;
    }
    private static BackupEntryDto ToDto(BackupCatalogRecord r) => new(r.BackupId, r.CreatedUtc, r.MachineId, r.ProfileRevision, r.Sha256Hex, r.ProtectedCopy);
    private static BackupStatusDto BuildStatusNoLock(PersistedBackupState s, IEnumerable<BackupCatalogRecord> all) => new(s.RestoreStage, s.RestartRequired, s.LastBackupId, s.PreparedForBackupId, s.PreimageBackupId, s.ActiveRestoredBackupId, all.Where(x => !x.Tombstoned).OrderBy(x => x.BackupId, StringComparer.Ordinal).Select(ToDto).ToArray());
    private static string ComputePayloadSha(ConfigBackupPayload p) => FileTransferService.Sha256Utf8(ToJson(p));
    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, FileTransferService.StrictJson);
    private static void UpsertObj(SqliteConnection conn, string k, string id, long r, string p, string u)
    {
        using var c = conn.CreateCommand();
        c.CommandText = "INSERT INTO objects (object_kind, object_id, revision, payload_json, updated_utc) VALUES ($k, $i, $r, $p, $u) ON CONFLICT(object_kind, object_id) DO UPDATE SET revision = excluded.revision, payload_json = excluded.payload_json, updated_utc = excluded.updated_utc;";
        c.Parameters.AddWithValue("$k", k); c.Parameters.AddWithValue("$i", id); c.Parameters.AddWithValue("$r", r); c.Parameters.AddWithValue("$p", p); c.Parameters.AddWithValue("$u", u); c.ExecuteNonQuery();
    }
}
