using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed record DemoParametersSnapshot(string DemoLabel, int DemoTimeoutMs, string DemoModeEnum, long DemoRevision);
public sealed record DemoParametersPreview(DemoParametersSnapshot Before, DemoParametersSnapshot After, bool WillRequireRestart);
public sealed record QuitTicket(string TicketId, string PinnedBootId, UserRole PinnedRole);

public sealed class ParametersQuitService
{
    public const string LockedRealSchemaStatus = "NO_SCHEMA", DemoEditorSchema = "DEMO_EDITOR/1", DemoStateKind = "DEMO_PARAMETERS", GlobalObjectId = "GLOBAL";
    private sealed record PersistedDemoState(DemoParametersSnapshot Stored, DemoParametersSnapshot Runtime, string Stage, bool RestartRequired, string? CommittedBootId);

    private readonly object _sync = new();
    private readonly SqliteAtomicStore _store;
    private PersistedDemoState _demo = new(new("DEMO", 1000, "A", 1), new("DEMO", 1000, "A", 1), "IDLE", false, null);
    private long _demoObjRev;
    private DemoParametersSnapshot? _lastDemoPreimage;
    private QuitTicket? _activeQuitTicket;
    private string _quitPhase = "OPEN";

    public ParametersQuitService(SqliteAtomicStore store) { ArgumentNullException.ThrowIfNull(store); _store = store; LoadFromStore(); }
    public string QuitLifecyclePhase { get { lock (_sync) return _quitPhase; } }
    public bool DemoRestartRequired { get { lock (_sync) return _demo.RestartRequired; } }
    public DemoParametersSnapshot StoredDemo { get { lock (_sync) return _demo.Stored; } }
    public DemoParametersSnapshot RuntimeDemo { get { lock (_sync) return _demo.Runtime; } }
    public DemoParametersSnapshot? LastDemoPreimage { get { lock (_sync) return _lastDemoPreimage; } }
    public TransferResult<bool> TryWriteRealParameters() => TransferResult<bool>.Fail("REAL_PARAMETERS_NO_SCHEMA_LOCKED");
    public ParametersQuitStateDto BuildStateDto(bool externalRestartRequired, IReadOnlyList<string> dirtyOwners, MachineSettingsSummaryDto? machineSettings = null) { lock (_sync) return new(LockedRealSchemaStatus, _demo.Runtime.DemoLabel, _demo.Runtime.DemoTimeoutMs, _demo.Runtime.DemoModeEnum, externalRestartRequired || _demo.RestartRequired, _quitPhase, dirtyOwners, machineSettings); }

    public static bool TryParseStrictDemoTimeout(string? raw, out int ms)
    {
        ms = 0;
        if (string.IsNullOrEmpty(raw) || raw.Length > 4 || (raw.Length > 1 && raw[0] == '0')) return false;
        int val = 0; foreach (char c in raw) { if (c is < '0' or > '9') return false; val = val * 10 + (c - '0'); }
        if (val is < 100 or > 5_000) return false;
        ms = val; return true;
    }

    public TransferResult<DemoParametersPreview> PreviewDemoEdit(UserRole role, bool isMachineStopped, bool hasPendingOperations, long expectedDemoRevision, string? rawLabel, string? rawTimeoutMs, string? rawModeEnum)
    {
        lock (_sync) return ValidateDemoGatesNoLock(role, isMachineStopped, hasPendingOperations, expectedDemoRevision, rawLabel, rawTimeoutMs, rawModeEnum, out var cand, out bool needRestart) is { } err
            ? TransferResult<DemoParametersPreview>.Fail(err) : TransferResult<DemoParametersPreview>.Ok(new(_demo.Stored, cand, needRestart));
    }

    public TransferResult<PreparedBackupMutation<DemoParametersSnapshot>> PrepareApplyDemoEdit(UserRole role, bool isMachineStopped, bool hasPendingOperations, long expectedDemoRevision, string? rawLabel, string? rawTimeoutMs, string? rawModeEnum, string currentBootId, string utc) => PrepareApplyDemoCore(role, isMachineStopped, hasPendingOperations, expectedDemoRevision, rawLabel, rawTimeoutMs, rawModeEnum, currentBootId, utc, out _, out _);
    public TransferResult<DemoParametersSnapshot> ApplyDemoEdit(UserRole role, bool isMachineStopped, bool hasPendingOperations, long expectedDemoRevision, string? rawLabel, string? rawTimeoutMs, string? rawModeEnum, string currentBootId, string utc)
        => PrepareApplyDemoCore(role, isMachineStopped, hasPendingOperations, expectedDemoRevision, rawLabel, rawTimeoutMs, rawModeEnum, currentBootId, utc, out long expRev, out string json) is var p && p.Succeeded
            ? AppCasHelper.CommitStandalone(_store, "DEMO_PARAMETERS:GLOBAL", "ApplyDemoEdit", DemoStateKind, GlobalObjectId, expRev, json, role, "service-demo", "apply-demo-edit", utc, p.Value!)
            : TransferResult<DemoParametersSnapshot>.Fail(p.ErrorCode!);
    public TransferResult<PreparedBackupMutation<DemoParametersSnapshot>> PrepareVerifyDemoRuntimeReadback(UserRole role, string currentBootId, string utc, bool isMachineStopped = true) => PrepareVerifyCore(role, currentBootId, isMachineStopped, utc, out _, out _);
    public TransferResult<DemoParametersSnapshot> VerifyDemoRuntimeReadback(UserRole role, string currentBootId, string utc, bool isMachineStopped = true)
        => PrepareVerifyCore(role, currentBootId, isMachineStopped, utc, out long expRev, out string json) is var p && p.Succeeded
            ? AppCasHelper.CommitStandalone(_store, "DEMO_PARAMETERS:GLOBAL", "VerifyDemoReadback", DemoStateKind, GlobalObjectId, expRev, json, role, "service-demo", "verify-demo-readback", utc, p.Value!)
            : TransferResult<DemoParametersSnapshot>.Fail(p.ErrorCode!);

    public TransferResult<PreparedBackupMutation<QuitTicket>> PrepareQuitMutation(UserRole role, string? currentBootId, bool isMachineStopped, IReadOnlyList<string>? dirtyOwners, bool hasPendingOperations)
    {
        lock (_sync)
        {
            if (_quitPhase == "RELEASING_OWNERSHIP") return TransferResult<PreparedBackupMutation<QuitTicket>>.Fail("PENDING_OPERATION_BLOCKED");
            if (ValidateQuitGatesNoLock(role, currentBootId, isMachineStopped, dirtyOwners, hasPendingOperations) is { } err) return TransferResult<PreparedBackupMutation<QuitTicket>>.Fail(err);
            var ticket = new QuitTicket($"quit-{Guid.NewGuid():N}", currentBootId!, role);
            return TransferResult<PreparedBackupMutation<QuitTicket>>.Ok(new(ticket, static _ => { }, () => { lock (_sync) { _activeQuitTicket = ticket; _quitPhase = "PREPARING_QUIT"; } }));
        }
    }
    public TransferResult<QuitTicket> PrepareQuit(UserRole role, string? currentBootId, bool isMachineStopped, IReadOnlyList<string>? dirtyOwners, bool hasPendingOperations)
    {
        var p = PrepareQuitMutation(role, currentBootId, isMachineStopped, dirtyOwners, hasPendingOperations);
        if (!p.Succeeded) return TransferResult<QuitTicket>.Fail(p.ErrorCode!);
        p.Value!.ApplyInMemory(); return TransferResult<QuitTicket>.Ok(p.Value.Entry);
    }

    public async Task<TransferResult<PreparedBackupMutation<string>>> ConfirmQuitAsync(string? ticketId, UserRole role, string? currentBootId, bool isMachineStopped, IReadOnlyList<string>? dirtyOwners, bool hasPendingOperations, Func<bool>? releaseOwnership = null, Func<CancellationToken, Task<(UserRole Role, string? BootId, bool IsStopped, IReadOnlyList<string>? DirtyOwners, bool HasPending)>>? recheckAfterReleaseAsync = null, CancellationToken ct = default)
    {
        lock (_sync)
        {
            if (_quitPhase != "PREPARING_QUIT" || _activeQuitTicket is not { } t || !string.Equals(t.TicketId, ticketId, StringComparison.Ordinal) || !string.Equals(t.PinnedBootId, currentBootId, StringComparison.Ordinal) || t.PinnedRole != role) return TransferResult<PreparedBackupMutation<string>>.Fail("STALE_QUIT_TICKET");
            if (ValidateQuitGatesNoLock(role, currentBootId, isMachineStopped, dirtyOwners, hasPendingOperations) is { } err) return TransferResult<PreparedBackupMutation<string>>.Fail(err);
            _quitPhase = "RELEASING_OWNERSHIP";
        }
        bool released; try { released = releaseOwnership?.Invoke() ?? true; } catch { released = false; }
        if (!released) { lock (_sync) { if (_quitPhase == "RELEASING_OWNERSHIP") _quitPhase = "PREPARING_QUIT"; } return TransferResult<PreparedBackupMutation<string>>.Fail("OWNERSHIP_NOT_RELEASED"); }
        (UserRole Role, string? BootId, bool IsStopped, IReadOnlyList<string>? DirtyOwners, bool HasPending) rc;
        try { rc = recheckAfterReleaseAsync is not null ? await recheckAfterReleaseAsync(ct).ConfigureAwait(false) : (role, currentBootId, isMachineStopped, dirtyOwners, hasPendingOperations); }
        catch { lock (_sync) { if (_quitPhase == "RELEASING_OWNERSHIP") { _activeQuitTicket = null; _quitPhase = "RELEASED_WAIT_GATES"; } } throw; }
        lock (_sync)
        {
            if (_quitPhase != "RELEASING_OWNERSHIP") return TransferResult<PreparedBackupMutation<string>>.Fail("STALE_QUIT_TICKET");
            if (_activeQuitTicket is not { } t2 || !string.Equals(t2.TicketId, ticketId, StringComparison.Ordinal) || !string.Equals(t2.PinnedBootId, rc.BootId, StringComparison.Ordinal) || t2.PinnedRole != rc.Role)
            { _activeQuitTicket = null; _quitPhase = "RELEASED_WAIT_GATES"; return TransferResult<PreparedBackupMutation<string>>.Fail("STALE_QUIT_TICKET"); }
            if (ValidateQuitGatesNoLock(rc.Role, rc.BootId, rc.IsStopped, rc.DirtyOwners, rc.HasPending) is { } err2)
            { _activeQuitTicket = null; _quitPhase = "RELEASED_WAIT_GATES"; return TransferResult<PreparedBackupMutation<string>>.Fail(err2); }
            _activeQuitTicket = null; _quitPhase = "RELEASED_WAIT_GATES";
            return TransferResult<PreparedBackupMutation<string>>.Ok(new("CLOSED_SIM", static _ => { }, () => { lock (_sync) { if (_quitPhase == "RELEASED_WAIT_GATES") _quitPhase = "CLOSED_SIM"; } }));
        }
    }
    public TransferResult<string> ConfirmQuit(string? ticketId, UserRole role, string? currentBootId, bool isMachineStopped, IReadOnlyList<string>? dirtyOwners, bool hasPendingOperations, Func<bool>? releaseOwnership = null, Func<(UserRole Role, string? BootId, bool IsStopped, IReadOnlyList<string>? DirtyOwners, bool HasPending)>? recheckAfterRelease = null)
    {
        var c = ConfirmQuitAsync(ticketId, role, currentBootId, isMachineStopped, dirtyOwners, hasPendingOperations, releaseOwnership, recheckAfterRelease is null ? null : _ => Task.FromResult(recheckAfterRelease()), CancellationToken.None).GetAwaiter().GetResult();
        if (!c.Succeeded) return TransferResult<string>.Fail(c.ErrorCode!);
        c.Value!.ApplyInMemory(); return TransferResult<string>.Ok(c.Value.Entry);
    }
    public void CancelQuit() { lock (_sync) if (_quitPhase is "PREPARING_QUIT" or "RELEASED_WAIT_GATES") { _activeQuitTicket = null; _quitPhase = "OPEN"; } }
    public void ResetForNewSession() { lock (_sync) { _activeQuitTicket = null; _quitPhase = "OPEN"; } }

    private TransferResult<PreparedBackupMutation<DemoParametersSnapshot>> PrepareApplyDemoCore(UserRole role, bool isMachineStopped, bool hasPendingOperations, long expectedDemoRevision, string? rawLabel, string? rawTimeoutMs, string? rawModeEnum, string currentBootId, string utc, out long expRev, out string json)
    {
        expRev = 0; json = string.Empty;
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (string.IsNullOrWhiteSpace(currentBootId)) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail("INVALID_BOOT_SESSION");
        lock (_sync)
        {
            if (ValidateDemoGatesNoLock(role, isMachineStopped, hasPendingOperations, expectedDemoRevision, rawLabel, rawTimeoutMs, rawModeEnum, out var cand, out bool needRestart) is { } err) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail(err);
            var preimage = _demo.Stored; bool combinedRestart = _demo.RestartRequired || needRestart;
            string? pinnedBoot = needRestart ? currentBootId : (_demo.CommittedBootId ?? currentBootId);
            var nextState = new PersistedDemoState(cand, _demo.Runtime, combinedRestart ? "RESTART_REQUIRED" : "VERIFY_REQUIRED", combinedRestart, pinnedBoot);
            expRev = _demoObjRev; long nextObjRev = _demoObjRev + 1; string payload = JsonSerializer.Serialize(nextState, FileTransferService.StrictJson); json = payload;
            return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Ok(new(cand, conn => AppCasHelper.UpsertObj(conn, DemoStateKind, GlobalObjectId, nextObjRev, payload, utc), () => { lock (_sync) { _lastDemoPreimage = preimage; _demo = nextState; _demoObjRev = nextObjRev; } }));
        }
    }
    private TransferResult<PreparedBackupMutation<DemoParametersSnapshot>> PrepareVerifyCore(UserRole role, string currentBootId, bool isMachineStopped, string utc, out long expRev, out string json)
    {
        expRev = 0; json = string.Empty;
        if (role != UserRole.Service) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (!isMachineStopped) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail(IpcProtocolV1.MachineNotStoppedCode);
        if (_store.Context.IsReadOnlyFallback) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (string.IsNullOrWhiteSpace(currentBootId)) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail("INVALID_BOOT_SESSION");
        lock (_sync)
        {
            if (_demo.Stage is not ("VERIFY_REQUIRED" or "RESTART_REQUIRED")) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail("VERIFY_NOT_PENDING");
            if (_demo.RestartRequired && string.Equals(_demo.CommittedBootId, currentBootId, StringComparison.Ordinal)) return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Fail("RESTART_REQUIRED_BEFORE_VERIFY");
            var nextState = _demo with { Runtime = _demo.Stored, Stage = "VERIFIED_SIM", RestartRequired = false };
            expRev = _demoObjRev; long nextObjRev = _demoObjRev + 1; string payload = JsonSerializer.Serialize(nextState, FileTransferService.StrictJson); json = payload;
            return TransferResult<PreparedBackupMutation<DemoParametersSnapshot>>.Ok(new(nextState.Runtime, conn => AppCasHelper.UpsertObj(conn, DemoStateKind, GlobalObjectId, nextObjRev, payload, utc), () => { lock (_sync) { _demo = nextState; _demoObjRev = nextObjRev; } }));
        }
    }
    private string? ValidateDemoGatesNoLock(UserRole role, bool isStopped, bool hasPending, long expectedRev, string? rawLabel, string? rawTimeout, string? rawMode, out DemoParametersSnapshot cand, out bool needRestart)
    {
        cand = _demo.Stored; needRestart = false;
        if (role != UserRole.Service) return IpcProtocolV1.AuthRoleForbiddenCode;
        if (hasPending) return "PENDING_OPERATION_BLOCKED";
        if (!isStopped) return IpcProtocolV1.MachineNotStoppedCode;
        if (expectedRev != _demo.Stored.DemoRevision) return IpcProtocolV1.RevisionConflictCode;
        if (string.IsNullOrWhiteSpace(rawLabel) || rawLabel != rawLabel.Trim() || !FileTransferService.ValidateRunes(rawLabel, 24, false, out string normLabel)) return "INVALID_DEMO_LABEL";
        if (!TryParseStrictDemoTimeout(rawTimeout, out int ms)) return "INVALID_DEMO_TIMEOUT";
        if (rawMode is not ("A" or "B")) return "INVALID_DEMO_MODE";
        if (normLabel == _demo.Stored.DemoLabel && ms == _demo.Stored.DemoTimeoutMs && rawMode == _demo.Stored.DemoModeEnum) return "DEMO_EDIT_NO_OP";
        needRestart = rawMode != _demo.Stored.DemoModeEnum; cand = new(normLabel, ms, rawMode, _demo.Stored.DemoRevision + 1);
        return null;
    }
    private string? ValidateQuitGatesNoLock(UserRole role, string? bootId, bool isStopped, IReadOnlyList<string>? dirtyOwners, bool hasPending)
        => !Enum.IsDefined(role) ? IpcProtocolV1.AuthRoleForbiddenCode : string.IsNullOrWhiteSpace(bootId) ? "INVALID_BOOT_SESSION"
        : _quitPhase == "CLOSED_SIM" ? "ALREADY_CLOSED" : !isStopped ? IpcProtocolV1.MachineNotStoppedCode
        : hasPending ? "PENDING_OPERATION_BLOCKED" : dirtyOwners is null || dirtyOwners.Count > 0 ? "DIRTY_OWNER_BLOCKED" : null;
    private void LoadFromStore() { if (_store.GetObject(DemoStateKind, GlobalObjectId) is { } r) { _demoObjRev = r.Revision; _demo = JsonSerializer.Deserialize<PersistedDemoState>(r.PayloadJson, FileTransferService.StrictJson)!; } }
}
