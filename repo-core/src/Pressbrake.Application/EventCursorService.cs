using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed record ServiceLogQueryResult(IReadOnlyList<ServiceLogEntryDto> Items, int TotalMatched, int PageIndex, int PageSize, bool IsFull, long DroppedCount);
public readonly record struct TelemetrySampleInput(long BootCounter, long Seq, long MonoMs, string? OperatingMode, bool? IsRunning, bool? HasActiveAlarm, bool RisingCycleCompleted);

public sealed class EventCursorService
{
    public const string StatisticsStateKind = "STATISTICS_STATE", ServiceLogsKind = "SERVICE_LOGS", GlobalObjectId = "GLOBAL", LogExportSchema = "DEMO_SERVICE_LOGS/1";
    public const int MaxCapacity = 256, MaxLogCapacity = MaxCapacity, DefaultPageSize = 6;
    public const long MaxMonotonicGapMs = 2_000L;
    private static readonly Regex SecretKvRegex = new(@"(?i)(?:[""']?[a-z0-9_-]*(?:pin|pass(?:word)?|secret|token|key)[a-z0-9_-]*[""']?\s*[:=]\s*[""']?[^\s,""'}\]]+|\b(?:pin|pass(?:word)?|secret|token|key|bearer)\s+[^\s,""'}\]]+)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex PathRegex = new(@"(?:[A-Za-z]:[\\/][^\s,;<>""']+|\\\\[^\s,;<>""']+|/(?:home|Users|etc|var|mnt|media|opt|srv|dev|proc|sys|run|tmp|root)/[^\s,;<>""']*)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private sealed record PersistedStatsState(long LifetimeBends, long PeriodBaseBends, long LifetimePowerMs, long PeriodBasePowerMs, long LifetimeRunningMs, long PeriodBaseRunningMs, long LifetimeAlarmMs, long PeriodBaseAlarmMs, bool IncompletePowerLossFlag, long? LastCycleBoot, long? LastCycleSeq);
    private sealed record PersistedLogRecord(ServiceLogEntryDto Entry, bool IsProtected);
    private sealed record PersistedLogsEnvelope(long NextSeq, long DroppedCount, IReadOnlyList<PersistedLogRecord> Entries);
    private sealed record ServiceLogExportEnvelope(string Schema, bool Redacted, string MachineId, string ProfileCode, long StoreRevision, IReadOnlyList<ServiceLogEntryDto> Items);

    private readonly object _sync = new();
    private readonly SqliteAtomicStore _store;
    private readonly string _machineId;
    private string _profileCode;
    private readonly List<PersistedLogRecord> _logs = [];
    private PersistedStatsState _stats = new(0, 0, 0, 0, 0, 0, 0, 0, false, null, null);
    private long _statsRev, _logsRev, _sessionBends, _nextLogSeq, _droppedCount;
    private long? _lastTelBoot;
    private long _lastTelSeq, _lastTelMonoMs;
    private bool _lastRunning;

    public EventCursorService(string machineId, MachineProfileKind profileKind, SqliteAtomicStore store)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(machineId); ArgumentNullException.ThrowIfNull(store);
        _machineId = machineId; _store = store;
        _profileCode = profileKind == MachineProfileKind.SingleY ? "Y" : profileKind == MachineProfileKind.DualY1Y2 ? "Y1Y2" : throw new ArgumentException("Unsupported machine profile.", nameof(profileKind));
        LoadFromStore();
    }
    public void SetActiveProfile(MachineProfileKind profileKind) { string next = profileKind == MachineProfileKind.SingleY ? "Y" : profileKind == MachineProfileKind.DualY1Y2 ? "Y1Y2" : throw new ArgumentException("Unsupported machine profile.", nameof(profileKind)); lock (_sync) _profileCode = next; }
    public StatisticsSnapshotDto CaptureStatistics() { lock (_sync) return BuildStatsDtoNoLock(_stats, _sessionBends); }

    public bool IngestTelemetrySample(long bootCounter, long seq, long monoMs, string? operatingMode, bool? isRunning, bool? hasActiveAlarm, bool risingCycleCompleted)
    {
        lock (_sync)
        {
            if (bootCounter < 0 || seq <= 0 || monoMs < 0) { _stats = _stats with { IncompletePowerLossFlag = true }; return false; }
            bool hadSeqGap = false;
            if (_lastTelBoot == bootCounter)
            {
                if (seq <= _lastTelSeq) return false;
                if (_lastTelSeq == long.MaxValue || seq > _lastTelSeq + 1) { _stats = _stats with { IncompletePowerLossFlag = true }; hadSeqGap = true; }
                else if (monoMs < _lastTelMonoMs || monoMs - _lastTelMonoMs > MaxMonotonicGapMs) _stats = _stats with { IncompletePowerLossFlag = true };
                else
                {
                    long dt = monoMs - _lastTelMonoMs;
                    bool incomplete = _stats.IncompletePowerLossFlag || operatingMode is not ("AUTO" or "SEMI" or "MANUAL") || isRunning is null || hasActiveAlarm is null;
                    if (!TryCheckedAdd(_stats.LifetimePowerMs, dt, out long nextPower) || !TryCheckedAdd(_stats.LifetimeRunningMs, isRunning == true ? dt : 0L, out long nextRun) || !TryCheckedAdd(_stats.LifetimeAlarmMs, hasActiveAlarm == true ? dt : 0L, out long nextAlarm))
                        _stats = _stats with { IncompletePowerLossFlag = true };
                    else _stats = _stats with { LifetimePowerMs = nextPower, LifetimeRunningMs = nextRun, LifetimeAlarmMs = nextAlarm, IncompletePowerLossFlag = incomplete };
                }
                _lastTelSeq = seq; _lastTelMonoMs = monoMs; _lastRunning = isRunning == true;
            }
            else
            {
                _lastTelBoot = bootCounter; _lastTelSeq = seq; _lastTelMonoMs = monoMs; _lastRunning = isRunning == true;
                if (seq > 1) _stats = _stats with { IncompletePowerLossFlag = true };
            }
            if (!hadSeqGap && risingCycleCompleted && (_stats.LastCycleBoot != bootCounter || _stats.LastCycleSeq != seq))
            {
                if (!TryCheckedAdd(_stats.LifetimeBends, 1L, out long nextLife) || !TryCheckedAdd(_sessionBends, 1L, out long nextSess)) _stats = _stats with { IncompletePowerLossFlag = true };
                else { _sessionBends = nextSess; _stats = _stats with { LifetimeBends = nextLife, LastCycleBoot = bootCounter, LastCycleSeq = seq }; }
            }
            return true;
        }
    }

    public PreparedBackupMutation<StatisticsSnapshotDto> PrepareTelemetryStatsMutation(string utc, params ReadOnlySpan<TelemetrySampleInput> samples)
    {
        lock (_sync)
        {
            var saved = (_stats, _sessionBends, _lastTelBoot, _lastTelSeq, _lastTelMonoMs, _lastRunning);
            foreach (var s in samples) IngestTelemetrySample(s.BootCounter, s.Seq, s.MonoMs, s.OperatingMode, s.IsRunning, s.HasActiveAlarm, s.RisingCycleCompleted);
            var next = (_stats, _sessionBends, _lastTelBoot, _lastTelSeq, _lastTelMonoMs, _lastRunning);
            (_stats, _sessionBends, _lastTelBoot, _lastTelSeq, _lastTelMonoMs, _lastRunning) = saved;
            long nextRev = _statsRev + 1; string json = JsonSerializer.Serialize(next.Item1, FileTransferService.StrictJson);
            return new(BuildStatsDtoNoLock(next.Item1, next.Item2), conn => AppCasHelper.UpsertObj(conn, StatisticsStateKind, GlobalObjectId, nextRev, json, utc),
                () => { lock (_sync) { (_stats, _sessionBends, _lastTelBoot, _lastTelSeq, _lastTelMonoMs, _lastRunning) = next; _statsRev = Math.Max(_statsRev, nextRev); } });
        }
    }

    public PreparedBackupMutation<StatisticsSnapshotDto> PrepareStatisticsCheckpoint(string utc)
    {
        lock (_sync)
        {
            var snap = _stats; long nextRev = _statsRev + 1; var dto = BuildStatsDtoNoLock(snap, _sessionBends);
            string json = JsonSerializer.Serialize(snap, FileTransferService.StrictJson);
            return new(dto, conn => AppCasHelper.UpsertObj(conn, StatisticsStateKind, GlobalObjectId, nextRev, json, utc), () => { lock (_sync) _statsRev = Math.Max(_statsRev, nextRev); });
        }
    }
    public TransferResult<StatisticsSnapshotDto> PersistStatisticsCheckpoint(string token, string utc)
    {
        if (_store.Context.IsReadOnlyFallback) return TransferResult<StatisticsSnapshotDto>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        PersistedStatsState snap; long expRev; StatisticsSnapshotDto dto;
        lock (_sync) { snap = _stats; expRev = _statsRev; dto = BuildStatsDtoNoLock(snap, _sessionBends); }
        string json = JsonSerializer.Serialize(snap, FileTransferService.StrictJson);
        var cas = _store.ExecuteCasMutation(new CasMutationRequest(RequestKey.Create(token, "STATISTICS_STATE:GLOBAL", "CheckpointStats", json), "CheckpointStats", StatisticsStateKind, GlobalObjectId, expRev, json, UserRole.Service, "core-stats", "stats-checkpoint", utc));
        if (cas.Outcome != CasMutationOutcome.Committed) return TransferResult<StatisticsSnapshotDto>.Fail(cas.ErrorCode ?? IpcProtocolV1.RevisionConflictCode);
        lock (_sync) _statsRev = cas.CurrentRevision;
        return TransferResult<StatisticsSnapshotDto>.Ok(dto);
    }

    public PreparedBackupMutation<int> PrepareLogsCheckpoint(string utc)
    {
        lock (_sync)
        {
            var snap = _logs.ToArray(); long nextRev = _logsRev + 1;
            string json = JsonSerializer.Serialize(new PersistedLogsEnvelope(_nextLogSeq, _droppedCount, snap), FileTransferService.StrictJson);
            return new(snap.Length, conn => AppCasHelper.UpsertObj(conn, ServiceLogsKind, GlobalObjectId, nextRev, json, utc), () => { lock (_sync) _logsRev = Math.Max(_logsRev, nextRev); });
        }
    }
    public TransferResult<int> PersistLogsCheckpoint(string token, string utc)
    {
        if (_store.Context.IsReadOnlyFallback) return TransferResult<int>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        long expRev; string json; int count;
        lock (_sync) { expRev = _logsRev; count = _logs.Count; json = JsonSerializer.Serialize(new PersistedLogsEnvelope(_nextLogSeq, _droppedCount, _logs.ToArray()), FileTransferService.StrictJson); }
        var cas = _store.ExecuteCasMutation(new CasMutationRequest(RequestKey.Create(token, "SERVICE_LOGS:GLOBAL", "CheckpointLogs", json), "CheckpointLogs", ServiceLogsKind, GlobalObjectId, expRev, json, UserRole.Service, "core-logs", "logs-checkpoint", utc));
        if (cas.Outcome != CasMutationOutcome.Committed) return TransferResult<int>.Fail(cas.ErrorCode ?? IpcProtocolV1.RevisionConflictCode);
        lock (_sync) _logsRev = cas.CurrentRevision;
        return TransferResult<int>.Ok(count);
    }

    public TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>> PrepareResetPeriod(UserRole role, bool isMachineStopped, bool hasDirtyOwners, string? confirmationText, string utc, bool hasPendingOperations = false) => PrepareResetCore(role, isMachineStopped, hasDirtyOwners, hasPendingOperations, confirmationText, utc, out _, out _);
    public TransferResult<StatisticsSnapshotDto> ResetPeriod(UserRole role, bool isMachineStopped, bool hasDirtyOwners, string? confirmationText, string utc, bool hasPendingOperations = false)
        => PrepareResetCore(role, isMachineStopped, hasDirtyOwners, hasPendingOperations, confirmationText, utc, out long expRev, out string json) is var p && p.Succeeded
            ? AppCasHelper.CommitStandalone(_store, "STATISTICS_STATE:GLOBAL", "ResetPeriod", StatisticsStateKind, GlobalObjectId, expRev, json, role, "service-stats", "period-reset", utc, p.Value!)
            : TransferResult<StatisticsSnapshotDto>.Fail(p.ErrorCode!);

    private TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>> PrepareResetCore(UserRole role, bool isMachineStopped, bool hasDirtyOwners, bool hasPendingOperations, string? confirmationText, string utc, out long expRev, out string json)
    {
        expRev = 0; json = string.Empty;
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        lock (_sync)
        {
            if (!isMachineStopped || _lastRunning) return TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>>.Fail(IpcProtocolV1.MachineNotStoppedCode);
            if (hasPendingOperations) return TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>>.Fail("PENDING_OPERATION_BLOCKED");
            if (hasDirtyOwners) return TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>>.Fail("DIRTY_OWNER_BLOCKED");
            if (!string.Equals(confirmationText, "RESET", StringComparison.Ordinal)) return TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>>.Fail("CONFIRMATION_MISMATCH");
            var next = _stats with { PeriodBaseBends = _stats.LifetimeBends, PeriodBasePowerMs = _stats.LifetimePowerMs, PeriodBaseRunningMs = _stats.LifetimeRunningMs, PeriodBaseAlarmMs = _stats.LifetimeAlarmMs };
            expRev = _statsRev; long nextRev = _statsRev + 1; string payload = JsonSerializer.Serialize(next, FileTransferService.StrictJson); json = payload;
            return TransferResult<PreparedBackupMutation<StatisticsSnapshotDto>>.Ok(new(BuildStatsDtoNoLock(next, _sessionBends),
                conn => AppCasHelper.UpsertObj(conn, StatisticsStateKind, GlobalObjectId, nextRev, payload, utc),
                () => { lock (_sync) { _stats = next; _statsRev = nextRev; } }));
        }
    }

    public bool AppendDiagnosticLog(string? code, string? severity, string? source, string? rawSummary, string? recordedUtc, bool isProtected = false)
    {
        string safeCode = SanitizeToken(code, "DIAG_UNMAPPED"), safeSource = SanitizeToken(source, "CORE");
        string safeSev = (severity ?? string.Empty).Trim().ToUpperInvariant() switch { "INFO" => "INFO", "WARN" => "WARN", "ERROR" => "ERROR", "FATAL" => "FATAL", _ => "UNKNOWN" };
        string normUtc = TryParseExplicitUtc(recordedUtc, out var dt) ? dt.ToString("O", CultureInfo.InvariantCulture) : "UNKNOWN";
        string redacted = RedactSummary(rawSummary, safeCode);
        lock (_sync) { if (_logs.Count >= MaxCapacity) { _droppedCount++; return false; } _logs.Add(new(new(++_nextLogSeq, normUtc, safeCode, safeSev, safeSource, redacted), isProtected)); return true; }
    }
    public PreparedBackupMutation<bool> PrepareAppendDiagnosticLog(string? code, string? severity, string? source, string? rawSummary, string? recordedUtc, bool isProtected = false) => PrepareAppendLogCore(code, severity, source, rawSummary, recordedUtc, isProtected, out _, out _, out _);
    public bool PersistDiagnosticLog(string? code, string? severity, string? source, string? rawSummary, string utc, bool isProtected = false)
        => !_store.Context.IsReadOnlyFallback && PrepareAppendLogCore(code, severity, source, rawSummary, utc, isProtected, out long expRev, out string json, out string safeCode) is var p
            && AppCasHelper.CommitStandalone(_store, "SERVICE_LOGS:GLOBAL", "AppendDiagnosticLog", ServiceLogsKind, GlobalObjectId, expRev, json, UserRole.Service, "core-logs", $"diag:{safeCode}", utc, p).Succeeded && p.Entry;
    private PreparedBackupMutation<bool> PrepareAppendLogCore(string? code, string? severity, string? source, string? rawSummary, string? recordedUtc, bool isProtected, out long expRev, out string json, out string safeCode)
    {
        safeCode = SanitizeToken(code, "DIAG_UNMAPPED"); string safeSource = SanitizeToken(source, "CORE"), redacted = RedactSummary(rawSummary, safeCode);
        string safeSev = (severity ?? string.Empty).Trim().ToUpperInvariant() switch { "INFO" => "INFO", "WARN" => "WARN", "ERROR" => "ERROR", "FATAL" => "FATAL", _ => "UNKNOWN" };
        string normUtc = TryParseExplicitUtc(recordedUtc, out var dt) ? dt.ToString("O", CultureInfo.InvariantCulture) : "UNKNOWN", storeUtc = normUtc == "UNKNOWN" ? DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture) : normUtc;
        lock (_sync)
        {
            bool ok = _logs.Count < MaxCapacity; long nextSeq = ok ? _nextLogSeq + 1 : _nextLogSeq, nextDrop = ok ? _droppedCount : _droppedCount + 1;
            var rec = ok ? new PersistedLogRecord(new(nextSeq, normUtc, safeCode, safeSev, safeSource, redacted), isProtected) : null;
            expRev = _logsRev; long nextRev = _logsRev + 1; string payload = JsonSerializer.Serialize(new PersistedLogsEnvelope(nextSeq, nextDrop, ok ? _logs.Append(rec!).ToArray() : _logs.ToArray()), FileTransferService.StrictJson); json = payload;
            return new(ok, conn => AppCasHelper.UpsertObj(conn, ServiceLogsKind, GlobalObjectId, nextRev, payload, storeUtc), () => { lock (_sync) { if (ok) { _logs.Add(rec!); _nextLogSeq = nextSeq; } else _droppedCount = nextDrop; _logsRev = Math.Max(_logsRev, nextRev); } });
        }
    }

    public TransferResult<ServiceLogQueryResult> QuerySnapshot(UserRole role, int pageIndex = 0, int pageSize = DefaultPageSize, string? searchText = null, string? severityFilter = null, string? fromUtc = null, string? toUtc = null)
    {
        if (role != UserRole.Service) return TransferResult<ServiceLogQueryResult>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (pageIndex < 0 || pageSize is < 1 or > 64) return TransferResult<ServiceLogQueryResult>.Fail("INVALID_LOG_PAGE");
        long skip = (long)pageIndex * pageSize;
        return TryFilterLogs(searchText, severityFilter, fromUtc, toUtc, out var matched, out bool isFull, out long dropped, out _, out string? err)
            ? TransferResult<ServiceLogQueryResult>.Ok(new(skip >= matched.Count ? [] : matched.Skip((int)skip).Take(pageSize).ToArray(), matched.Count, pageIndex, pageSize, isFull, dropped))
            : TransferResult<ServiceLogQueryResult>.Fail(err!);
    }
    public TransferResult<string> ExportSnapshot(UserRole role, string? searchText = null, string? severityFilter = null, string? fromUtc = null, string? toUtc = null)
    {
        if (role != UserRole.Service) return TransferResult<string>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        return TryFilterLogs(searchText, severityFilter, fromUtc, toUtc, out var matched, out _, out _, out long rev, out string? err)
            ? TransferResult<string>.Ok(JsonSerializer.Serialize(new ServiceLogExportEnvelope(LogExportSchema, true, _machineId, _profileCode, rev, matched), FileTransferService.StrictJson))
            : TransferResult<string>.Fail(err!);
    }

    public TransferResult<PreparedBackupMutation<int>> PrepareDeleteEntry(UserRole role, long sequenceId, string? confirmationText, string utc) => PrepareDeleteCore(role, sequenceId, confirmationText, utc, out _, out _);
    public TransferResult<int> DeleteEntry(UserRole role, long sequenceId, string? confirmationText, string utc)
        => PrepareDeleteCore(role, sequenceId, confirmationText, utc, out long expRev, out string json) is var p && p.Succeeded
            ? AppCasHelper.CommitStandalone(_store, "SERVICE_LOGS:GLOBAL", "DeleteLogEntry", ServiceLogsKind, GlobalObjectId, expRev, json, role, "service-logs", $"del-log:{sequenceId}", utc, p.Value!)
            : TransferResult<int>.Fail(p.ErrorCode!);
    public TransferResult<PreparedBackupMutation<int>> PrepareRotate(UserRole role, int keepLatestUnprotectedCount, string utc) => PrepareRotateCore(role, keepLatestUnprotectedCount, utc, out _, out _);
    public TransferResult<int> RotateLogs(UserRole role, int keepLatestUnprotectedCount, string utc)
        => PrepareRotateCore(role, keepLatestUnprotectedCount, utc, out long expRev, out string json) is var p && p.Succeeded
            ? AppCasHelper.CommitStandalone(_store, "SERVICE_LOGS:GLOBAL", "RotateServiceLogs", ServiceLogsKind, GlobalObjectId, expRev, json, role, "service-logs", "rotate-logs", utc, p.Value!)
            : TransferResult<int>.Fail(p.ErrorCode!);

    private TransferResult<PreparedBackupMutation<int>> PrepareDeleteCore(UserRole role, long sequenceId, string? confirmationText, string utc, out long expRev, out string json)
    {
        expRev = 0; json = string.Empty;
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<int>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<int>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (!string.Equals(confirmationText, "DELETE", StringComparison.Ordinal)) return TransferResult<PreparedBackupMutation<int>>.Fail("CONFIRMATION_MISMATCH");
        lock (_sync)
        {
            int idx = _logs.FindIndex(x => x.Entry.SequenceId == sequenceId);
            if (idx < 0) return TransferResult<PreparedBackupMutation<int>>.Fail("LOG_ENTRY_NOT_FOUND");
            if (_logs[idx].IsProtected) return TransferResult<PreparedBackupMutation<int>>.Fail("LOG_ENTRY_PROTECTED");
            var nextEntries = _logs.Where(x => x.Entry.SequenceId != sequenceId).ToList();
            expRev = _logsRev; long nextRev = _logsRev + 1; string payload = JsonSerializer.Serialize(new PersistedLogsEnvelope(_nextLogSeq, _droppedCount, nextEntries), FileTransferService.StrictJson); json = payload;
            return TransferResult<PreparedBackupMutation<int>>.Ok(new(1, conn => AppCasHelper.UpsertObj(conn, ServiceLogsKind, GlobalObjectId, nextRev, payload, utc), () => { lock (_sync) { _logs.RemoveAll(x => x.Entry.SequenceId == sequenceId); _logsRev = nextRev; } }));
        }
    }
    private TransferResult<PreparedBackupMutation<int>> PrepareRotateCore(UserRole role, int keepLatestUnprotectedCount, string utc, out long expRev, out string json)
    {
        expRev = 0; json = string.Empty;
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<int>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<int>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (keepLatestUnprotectedCount < 0) return TransferResult<PreparedBackupMutation<int>>.Fail("INVALID_RETENTION_COUNT");
        lock (_sync)
        {
            var purgeIds = _logs.Where(x => !x.IsProtected && TryParseExplicitUtc(x.Entry.RecordedUtc, out _)).OrderByDescending(x => x.Entry.SequenceId).Skip(keepLatestUnprotectedCount).Select(x => x.Entry.SequenceId).ToHashSet();
            var nextEntries = _logs.Where(x => !purgeIds.Contains(x.Entry.SequenceId)).ToList();
            expRev = _logsRev; long nextRev = _logsRev + 1; string payload = JsonSerializer.Serialize(new PersistedLogsEnvelope(_nextLogSeq, _droppedCount, nextEntries), FileTransferService.StrictJson); json = payload;
            return TransferResult<PreparedBackupMutation<int>>.Ok(new(purgeIds.Count, conn => AppCasHelper.UpsertObj(conn, ServiceLogsKind, GlobalObjectId, nextRev, payload, utc), () => { lock (_sync) { _logs.RemoveAll(x => purgeIds.Contains(x.Entry.SequenceId)); _logsRev = nextRev; } }));
        }
    }

    private bool TryFilterLogs(string? search, string? sev, string? fromUtc, string? toUtc, out List<ServiceLogEntryDto> matched, out bool isFull, out long dropped, out long rev, out string? error)
    {
        matched = []; isFull = false; dropped = 0; rev = 0; error = null; DateTimeOffset? fromDt = null, toDt = null;
        if (!string.IsNullOrWhiteSpace(fromUtc)) { if (!TryParseExplicitUtc(fromUtc, out var f)) { error = "INVALID_UTC_RANGE"; return false; } fromDt = f; }
        if (!string.IsNullOrWhiteSpace(toUtc)) { if (!TryParseExplicitUtc(toUtc, out var t)) { error = "INVALID_UTC_RANGE"; return false; } toDt = t; }
        if (fromDt.HasValue && toDt.HasValue && fromDt.Value > toDt.Value) { error = "INVALID_UTC_RANGE"; return false; }
        string? q = string.IsNullOrWhiteSpace(search) ? null : search.Trim(), sf = string.IsNullOrWhiteSpace(sev) ? null : sev.Trim().ToUpperInvariant();
        lock (_sync)
        {
            isFull = _logs.Count >= MaxCapacity; dropped = _droppedCount; rev = _logsRev;
            foreach (var item in _logs.OrderByDescending(x => x.Entry.SequenceId))
            {
                var e = item.Entry;
                if (sf is not null && !string.Equals(e.Severity, sf, StringComparison.Ordinal)) continue;
                if (fromDt.HasValue || toDt.HasValue) { if (!TryParseExplicitUtc(e.RecordedUtc, out var rowDt) || (fromDt.HasValue && rowDt < fromDt.Value) || (toDt.HasValue && rowDt > toDt.Value)) continue; }
                if (q is not null && !e.SequenceId.ToString(CultureInfo.InvariantCulture).Contains(q, StringComparison.OrdinalIgnoreCase) && !e.Code.Contains(q, StringComparison.OrdinalIgnoreCase) && !e.Source.Contains(q, StringComparison.OrdinalIgnoreCase) && !e.RedactedSummary.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
                matched.Add(e);
            }
        }
        return true;
    }
    private void LoadFromStore()
    {
        if (_store.GetObject(StatisticsStateKind, GlobalObjectId) is { } sr) { _statsRev = sr.Revision; _stats = JsonSerializer.Deserialize<PersistedStatsState>(sr.PayloadJson, FileTransferService.StrictJson)!; }
        if (_store.GetObject(ServiceLogsKind, GlobalObjectId) is { } lr) { _logsRev = lr.Revision; var env = JsonSerializer.Deserialize<PersistedLogsEnvelope>(lr.PayloadJson, FileTransferService.StrictJson)!; _nextLogSeq = env.NextSeq; _droppedCount = env.DroppedCount; _logs.AddRange(env.Entries); }
    }
    private static string RedactSummary(string? raw, string fallbackCode)
    {
        if (string.IsNullOrWhiteSpace(raw)) return $"DEMO:{fallbackCode}";
        string bounded = raw.Length > 512 ? raw[..512] : raw;
        var sb = new StringBuilder(bounded.Length); foreach (char c in bounded) sb.Append(c <= 0x1F || c == 0x7F || c is '<' or '>' ? ' ' : c);
        string compact = string.Join(' ', PathRegex.Replace(SecretKvRegex.Replace(sb.ToString(), "[REDACTED]"), "[REDACTED_PATH]").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return compact.Length == 0 ? $"DEMO:{fallbackCode}" : (compact.Length > 160 ? compact[..160] : compact);
    }
    private static string SanitizeToken(string? raw, string fallback) { if (string.IsNullOrWhiteSpace(raw)) return fallback; var sb = new StringBuilder(48); foreach (char c in raw.Trim().ToUpperInvariant()) if ((char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or ':') && sb.Length < 48) sb.Append(c); return sb.Length == 0 ? fallback : sb.ToString(); }
    private static bool TryParseExplicitUtc(string? s, out DateTimeOffset utc) { utc = default; return !string.IsNullOrWhiteSpace(s) && s.Contains('T', StringComparison.Ordinal) && (s.EndsWith('Z') || s.EndsWith('z') || s.IndexOf('+', 10) >= 0 || s.IndexOf('-', 10) >= 0) && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utc); }
    private static bool TryCheckedAdd(long cur, long delta, out long sum) { if (delta < 0 || cur > long.MaxValue - delta) { sum = cur; return false; } sum = cur + delta; return true; }
    private static StatisticsSnapshotDto BuildStatsDtoNoLock(PersistedStatsState s, long sessionBends) => new(s.LifetimeBends, Math.Max(0L, s.LifetimeBends - s.PeriodBaseBends), sessionBends, s.LifetimePowerMs, Math.Max(0L, s.LifetimeRunningMs - s.PeriodBaseRunningMs), Math.Max(0L, s.LifetimeAlarmMs - s.PeriodBaseAlarmMs), s.IncompletePowerLossFlag);
}
