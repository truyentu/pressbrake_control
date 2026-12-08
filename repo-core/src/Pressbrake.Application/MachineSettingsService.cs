using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed class MachineSettingsService
{
    public const string StateObjectKind = "MACHINE_SETTINGS", DriveObjectKind = "MACHINE_DRIVE_CFG", CalibObjectKind = "MACHINE_CALIB_CFG", GlobalObjectId = "GLOBAL";
    internal readonly record struct StagedApply(PreparedBackupMutation<MachineSettingsBundleDto> Prep, long ExpObjRev, string StateJson);
    private sealed record PersistedMachineSettings(MachineDriveConfigDto Drive, MachineCalibrationLimitsDto Calib, string SyncStage, uint StoredCrc32, uint? PlcVerifiedCrc32, bool RehomeNeeded);

    private readonly object _sync = new();
    private readonly SqliteAtomicStore _store;
    private readonly string _machineId;
    private PersistedMachineSettings _state;
    private IReadOnlyList<DerivedAxisKinematicsDto> _derived;
    private long _objRev, _standaloneSeq;

    public MachineSettingsService(SqliteAtomicStore store, MachineProfileKind initialProfile = MachineProfileKind.DualY1Y2, string machineId = "M01")
    {
        ArgumentNullException.ThrowIfNull(store); ArgumentException.ThrowIfNullOrWhiteSpace(machineId);
        _store = store; _machineId = machineId;
        var seedDrive = MachineSettingsDefaults.CreateDefaultDrive(ToTopo(initialProfile));
        var seedCalib = MachineSettingsDefaults.CreateDefaultCalibration();
        _derived = MachineSettingsDefaults.ComputeDerivedAxes(seedDrive, seedCalib);
        _state = new(seedDrive, seedCalib, "DEFAULT_SEED", MachineSettingsDefaults.BuildPlcEnvelope(seedDrive, seedCalib, _derived, false).ExpectedCrc32, null, false);
        LoadFromStore();
    }

    public bool RehomeNeeded { get { lock (_sync) return _state.RehomeNeeded; } }
    public MachineSettingsBundleDto GetBundle() { lock (_sync) return ToBundle(_state, _derived); }
    public MachineSettingsSummaryDto GetSummary()
    {
        lock (_sync) return new(_state.Drive.Revision, _state.Calib.Revision, _state.Drive.RamTopology, _state.Drive.YFeedbackMode,
            _state.Drive.ForceTier, _state.Drive.Axes.Count(a => a.Enabled), _state.Drive.Axes.Any(a => a.AxisId == "CROWN" && a.Enabled),
            _state.SyncStage, _state.StoredCrc32, _state.PlcVerifiedCrc32, _state.RehomeNeeded);
    }

    internal void SyncSeedTopologyIfUnpersisted(MachineProfileKind profileKind)
    {
        lock (_sync)
        {
            if (_objRev > 0 || _state.Drive.RamTopology == ToTopo(profileKind)) return;
            var d = MachineSettingsDefaults.CreateDefaultDrive(ToTopo(profileKind));
            _derived = MachineSettingsDefaults.ComputeDerivedAxes(d, _state.Calib);
            _state = _state with { Drive = d, StoredCrc32 = MachineSettingsDefaults.BuildPlcEnvelope(d, _state.Calib, _derived, false).ExpectedCrc32 };
        }
    }

    public TransferResult<MachineSettingsPreviewDto> PreviewDrive(UserRole role, bool isStopped, bool hasPending, long expectedRev, MachineDriveConfigDto? cand)
    {
        lock (_sync)
            return CheckGates(role, isStopped, hasPending, expectedRev, _state.Drive.Revision) is { } gErr ? TransferResult<MachineSettingsPreviewDto>.Fail(gErr)
                : MachineSettingsValidator.Validate(cand, _state.Calib, out var derived) is { } vErr ? TransferResult<MachineSettingsPreviewDto>.Fail(vErr)
                : TransferResult<MachineSettingsPreviewDto>.Ok(new("DRIVE", _state.Drive.Revision, ActivationImpactKind.RehomeRequired, MachineSettingsDiffBuilder.BuildDriveDiffs(_state.Drive, cand!), derived));
    }

    public TransferResult<MachineSettingsPreviewDto> PreviewCalibration(UserRole role, bool isStopped, bool hasPending, long expectedRev, MachineCalibrationLimitsDto? cand)
    {
        lock (_sync)
        {
            if (CheckGates(role, isStopped, hasPending, expectedRev, _state.Calib.Revision) is { } gErr) return TransferResult<MachineSettingsPreviewDto>.Fail(gErr);
            if (MachineSettingsValidator.Validate(_state.Drive, cand, out var derived) is { } vErr) return TransferResult<MachineSettingsPreviewDto>.Fail(vErr);
            var diffs = MachineSettingsDiffBuilder.BuildCalibDiffs(_state.Calib, cand!);
            var impact = diffs.Any(x => x.Impact == ActivationImpactKind.RehomeRequired) ? ActivationImpactKind.RehomeRequired : ActivationImpactKind.HotApplyStopped;
            return TransferResult<MachineSettingsPreviewDto>.Ok(new("CALIB", _state.Calib.Revision, impact, diffs, derived));
        }
    }

    public Task<TransferResult<MachineSettingsBundleDto>> ApplyDriveAsync(UserRole role, bool isStopped, bool hasPending, long expectedRev, MachineDriveConfigDto? cand, ITransport? transport, string utc, CancellationToken ct = default)
        => CommitStandaloneAsync("ApplyDrive", role, isStopped, hasPending, expectedRev, cand, null, transport, utc, ct);
    public Task<TransferResult<MachineSettingsBundleDto>> ApplyCalibrationAsync(UserRole role, bool isStopped, bool hasPending, long expectedRev, MachineCalibrationLimitsDto? cand, ITransport? transport, string utc, CancellationToken ct = default)
        => CommitStandaloneAsync("ApplyCalib", role, isStopped, hasPending, expectedRev, null, cand, transport, utc, ct);

    internal async Task<TransferResult<StagedApply>> PrepareApplyWithPlcAsync(
        UserRole role, bool isStopped, bool hasPending, long expectedRev, MachineDriveConfigDto? driveCand, MachineCalibrationLimitsDto? calibCand,
        ITransport? transport, SessionBinding? binding, Func<long>? nextCmdSeq, string token, string utc, CancellationToken ct)
    {
        if (_store.Context.IsReadOnlyFallback) return FailStage(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        MachineDriveConfigDto nextDrive; MachineCalibrationLimitsDto nextCalib;
        IReadOnlyList<DerivedAxisKinematicsDto> derived; bool rehomeNeeded; long expObjRev; string curProf;
        lock (_sync)
        {
            bool isDrive = driveCand is not null;
            if (CheckGates(role, isStopped, hasPending, expectedRev, isDrive ? _state.Drive.Revision : _state.Calib.Revision) is { } gErr) return FailStage(gErr);
            var rawD = isDrive ? driveCand! : _state.Drive; var rawC = isDrive ? _state.Calib : calibCand!;
            if (MachineSettingsValidator.Validate(rawD, rawC, out derived) is { } vErr) return FailStage(vErr);
            var diffs = isDrive ? MachineSettingsDiffBuilder.BuildDriveDiffs(_state.Drive, rawD) : MachineSettingsDiffBuilder.BuildCalibDiffs(_state.Calib, rawC);
            if (diffs.Count == 0) return FailStage("MACHINE_SETTINGS_NO_OP");
            rehomeNeeded = _state.RehomeNeeded || isDrive || diffs.Any(x => x.Impact == ActivationImpactKind.RehomeRequired);
            nextDrive = isDrive ? rawD with { Revision = _state.Drive.Revision + 1 } : _state.Drive;
            nextCalib = isDrive ? _state.Calib : rawC with { Revision = _state.Calib.Revision + 1 };
            expObjRev = _objRev; curProf = ToProfCode(_state.Drive.RamTopology);
        }
        var plcEnv = MachineSettingsDefaults.BuildPlcEnvelope(nextDrive, nextCalib, derived, rehomeNeeded);
        uint? verifiedCrc = null; string syncStage = "STORED_PENDING_PLC_SYNC";
        if (transport is not null)
        {
            var syncErr = await SendPlcEnvelopeAsync(transport, binding, curProf, nextCmdSeq, token, plcEnv, ct).ConfigureAwait(false);
            if (syncErr is null) { verifiedCrc = plcEnv.ExpectedCrc32; syncStage = rehomeNeeded ? "VERIFIED_PLC_REHOME_NEEDED" : "VERIFIED_RUNTIME"; }
            else if (syncErr is not ("UNSUPPORTED_OPERATION" or "SMC606_UNKNOWN_OPERATION" or "UNKNOWN_OPERATION")) return FailStage(syncErr);
        }
        lock (_sync)
            return _objRev != expObjRev ? FailStage(IpcProtocolV1.RevisionConflictCode)
                : TransferResult<StagedApply>.Ok(BuildPreparedNoLock(nextDrive, nextCalib, derived, syncStage, plcEnv.ExpectedCrc32, verifiedCrc, rehomeNeeded, utc));
    }

    internal async Task<TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>>> PrepareVerifyPlcAsync(
        UserRole role, bool isStopped, bool hasPending, ITransport transport, SessionBinding? binding, Func<long>? nextCmdSeq, string token, string utc, CancellationToken ct)
    {
        if (_store.Context.IsReadOnlyFallback) return FailPrep(SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        PersistedMachineSettings snap; IReadOnlyList<DerivedAxisKinematicsDto> derived; long expObjRev;
        lock (_sync)
        {
            if (CheckGates(role, isStopped, hasPending, 0, 0) is { } gErr) return FailPrep(gErr);
            snap = _state; derived = _derived; expObjRev = _objRev;
        }
        var plcEnv = MachineSettingsDefaults.BuildPlcEnvelope(snap.Drive, snap.Calib, derived, snap.RehomeNeeded);
        if (await SendPlcEnvelopeAsync(transport, binding, ToProfCode(snap.Drive.RamTopology), nextCmdSeq, token, plcEnv, ct).ConfigureAwait(false) is { } err) return FailPrep(err);
        string nextStage = snap.RehomeNeeded ? "VERIFIED_PLC_REHOME_NEEDED" : "VERIFIED_RUNTIME";
        lock (_sync)
            return _objRev != expObjRev ? FailPrep(IpcProtocolV1.RevisionConflictCode)
                : TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>>.Ok(
                    BuildPreparedNoLock(snap.Drive, snap.Calib, derived, nextStage, plcEnv.ExpectedCrc32, plcEnv.ExpectedCrc32, snap.RehomeNeeded, utc).Prep);
    }

    public TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>?> PrepareSyncFromProfileSwitch(MachineProfileKind nextKind, string utc)
    {
        lock (_sync)
        {
            if (_state.Drive.RamTopology == ToTopo(nextKind))
                return MachineSettingsValidator.Validate(_state.Drive, _state.Calib, out _) is { } sErr ? FailOpt(sErr) : OkOpt(null);
            var nextDrive = MachineSettingsDiffBuilder.AdaptDriveForProfile(_state.Drive, nextKind);
            if (MachineSettingsValidator.Validate(nextDrive, _state.Calib, out var derived) is { } vErr) return FailOpt(vErr);
            var plcEnv = MachineSettingsDefaults.BuildPlcEnvelope(nextDrive, _state.Calib, derived, _state.RehomeNeeded);
            return OkOpt(BuildPreparedNoLock(nextDrive, _state.Calib, derived, "STORED_PENDING_PLC_SYNC", plcEnv.ExpectedCrc32, null, _state.RehomeNeeded, utc).Prep);
        }
    }
    public PreparedBackupMutation<MachineSettingsBundleDto>? PrepareMarkHomed(string utc) => PrepareMarkHomedCore(utc)?.Prep;
    public void MarkHomed(string? utc = null)
    {
        string ts = string.IsNullOrWhiteSpace(utc) ? DateTimeOffset.UtcNow.ToString("O") : utc;
        if (PrepareMarkHomedCore(ts) is not { } s) return;
        if (_store.Context.IsReadOnlyFallback) { s.Prep.ApplyInMemory(); return; }
        _ = AppCasHelper.CommitStandalone(_store, "MACHINE_SETTINGS:GLOBAL", "MarkHomed", StateObjectKind, GlobalObjectId, s.ExpObjRev, s.StateJson, UserRole.Service, "system-homing", "axes-homed", ts, s.Prep);
    }
    private StagedApply? PrepareMarkHomedCore(string utc)
    {
        lock (_sync)
            return !_state.RehomeNeeded ? null
                : BuildPreparedNoLock(_state.Drive, _state.Calib, _derived, _state.PlcVerifiedCrc32 == _state.StoredCrc32 ? "VERIFIED_RUNTIME" : _state.SyncStage, _state.StoredCrc32, _state.PlcVerifiedCrc32, false, utc);
    }
    private StagedApply BuildPreparedNoLock(
        MachineDriveConfigDto drive, MachineCalibrationLimitsDto calib, IReadOnlyList<DerivedAxisKinematicsDto> derived, string stage, uint storedCrc, uint? verifiedCrc, bool rehome, string utc)
    {
        long expRev = _objRev, nextObjRev = _objRev + 1;
        var nextState = new PersistedMachineSettings(drive, calib, stage, storedCrc, verifiedCrc, rehome);
        string sJson = ToJson(nextState), dJson = ToJson(drive), cJson = ToJson(calib);
        var prep = new PreparedBackupMutation<MachineSettingsBundleDto>(ToBundle(nextState, derived),
            conn =>
            {
                AppCasHelper.UpsertObj(conn, StateObjectKind, GlobalObjectId, nextObjRev, sJson, utc);
                AppCasHelper.UpsertObj(conn, DriveObjectKind, GlobalObjectId, drive.Revision, dJson, utc);
                AppCasHelper.UpsertObj(conn, CalibObjectKind, GlobalObjectId, calib.Revision, cJson, utc);
            },
            () => { lock (_sync) { _state = nextState; _derived = derived; _objRev = Math.Max(_objRev, nextObjRev); } });
        return new(prep, expRev, sJson);
    }

    private async Task<string?> SendPlcEnvelopeAsync(ITransport transport, SessionBinding? binding, string curProf, Func<long>? nextCmdSeq, string token, Smc606PlcConfigEnvelopeDto plcEnv, CancellationToken ct)
    {
        try
        {
            var effBind = binding ?? new SessionBinding(_machineId, curProf, "svc", $"BOOT-{(await transport.ReadTelemetryAsync(ct).ConfigureAwait(false)).BootCounter}");
            long cmdSeq = nextCmdSeq?.Invoke() ?? Interlocked.Increment(ref _standaloneSeq);
            var rec = await transport.SendCommandAsync(new(cmdSeq, token, effBind, "SyncMachineSettings", ToJson(plcEnv)), ct).ConfigureAwait(false);
            return rec.Accepted ? null : (rec.RejectionCode ?? "TRANSPORT_COMMAND_REJECTED");
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException) { return "TRANSPORT_DISCONNECTED"; }
    }

    private async Task<TransferResult<MachineSettingsBundleDto>> CommitStandaloneAsync(string action, UserRole role, bool isStopped, bool hasPending, long expRev, MachineDriveConfigDto? dCand, MachineCalibrationLimitsDto? cCand, ITransport? transport, string utc, CancellationToken ct)
    {
        var p = await PrepareApplyWithPlcAsync(role, isStopped, hasPending, expRev, dCand, cCand, transport, null, null, $"ms-{Guid.NewGuid():N}", utc, ct).ConfigureAwait(false);
        return !p.Succeeded ? TransferResult<MachineSettingsBundleDto>.Fail(p.ErrorCode!)
            : AppCasHelper.CommitStandalone(_store, "MACHINE_SETTINGS:GLOBAL", action, StateObjectKind, GlobalObjectId, p.Value.ExpObjRev, p.Value.StateJson, role, "service-ms", action, utc, p.Value.Prep);
    }
    private void LoadFromStore()
    {
        if (_store.GetObject(StateObjectKind, GlobalObjectId) is not { } row) return;
        var loaded = JsonSerializer.Deserialize<PersistedMachineSettings>(row.PayloadJson, ContractJson.DefaultOptions)!;
        _derived = MachineSettingsDefaults.ComputeDerivedAxes(loaded.Drive, loaded.Calib); _state = loaded; _objRev = row.Revision;
    }

    private static TransferResult<StagedApply> FailStage(string code) => TransferResult<StagedApply>.Fail(code);
    private static TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>> FailPrep(string code) => TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>>.Fail(code);
    private static TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>?> FailOpt(string code) => TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>?>.Fail(code);
    private static TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>?> OkOpt(PreparedBackupMutation<MachineSettingsBundleDto>? v) => TransferResult<PreparedBackupMutation<MachineSettingsBundleDto>?>.Ok(v);
    private static string? CheckGates(UserRole role, bool isStopped, bool hasPending, long expRev, long curRev)
        => role != UserRole.Service ? IpcProtocolV1.AuthRoleForbiddenCode : hasPending ? "PENDING_OPERATION_BLOCKED"
        : !isStopped ? IpcProtocolV1.MachineNotStoppedCode : expRev != curRev ? IpcProtocolV1.RevisionConflictCode : null;
    private static RamTopologyKind ToTopo(MachineProfileKind k) => k == MachineProfileKind.SingleY ? RamTopologyKind.SingleScrewY : RamTopologyKind.DualScrewY1Y2;
    private static string ToProfCode(RamTopologyKind t) => t == RamTopologyKind.SingleScrewY ? "Y" : "Y1Y2";
    private static MachineSettingsBundleDto ToBundle(PersistedMachineSettings s, IReadOnlyList<DerivedAxisKinematicsDto> d) => new(s.Drive, s.Calib, d, s.SyncStage, s.StoredCrc32, s.PlcVerifiedCrc32, s.RehomeNeeded);
    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
}
