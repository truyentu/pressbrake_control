using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private async Task<CommandResult> ExecuteBackupActionAsync(
        CommandEnvelope env, RequestKey reqKey, CancellationToken ct)
    {
        UserRole role = CurrentAuthRole;
        string utc = UtcNowIso();
        if (env.Action == "BackupList")
        {
            var listed = BackupRestore.ListBackups(role);
            return listed.Succeeded
                ? ReadCommittedWithData(env, reqKey, ToJson(listed.Value!))
                : NotCommitted(env, reqKey, listed.ErrorCode!);
        }

        bool allowedRole = env.Action == "BackupCreate"
            ? role is UserRole.Setup or UserRole.Service
            : role == UserRole.Service;
        if (!allowedRole)
            return NotCommitted(env, reqKey, IpcProtocolV1.AuthRoleForbiddenCode);
        if (env.Action == "BackupDelete" && IsAnyRestartRequired())
            return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (Owners.GetDirtyOwners().Count > 0)
            return NotCommitted(env, reqKey, "DIRTY_OWNER_BLOCKED");
        if (!await CheckMachineStoppedFreshAsync(ct).ConfigureAwait(false))
            return NotCommitted(env, reqKey, IpcProtocolV1.MachineNotStoppedCode);

        switch (env.Action)
        {
            case "BackupDelete":
            {
                if (!TryParseCmd<BackupDeletePayload>(env.PayloadJson, out var dp))
                    return InvalidPayloadJson(env, reqKey);
                var del = BackupRestore.PrepareDelete(role, dp.BackupId, dp.NameConfirmation, utc);
                return del.Succeeded
                    ? CommitBackupMutation(env, reqKey, role, $"bkp-del={dp.BackupId}", utc, del.Value!, invalidateParts: false)
                    : NotCommitted(env, reqKey, del.ErrorCode!);
            }
            case "BackupCreate":
            {
                if (!TryParseCmd<BackupCreatePayload>(env.PayloadJson, out var cp))
                    return InvalidPayloadJson(env, reqKey);
                var cr = await BackupRestore.PrepareCreateAsync(
                    role, cp.Name, cp.Comment, GetCommittedConfig(), utc, ct).ConfigureAwait(false);
                return cr.Succeeded
                    ? CommitBackupMutation(env, reqKey, role, $"bkp-create={cr.Value!.Entry.BackupId}", utc, cr.Value, invalidateParts: false)
                    : NotCommitted(env, reqKey, cr.ErrorCode!);
            }
            case "BackupDryRun":
            {
                if (!TryParseCmd<BackupTargetPayload>(env.PayloadJson, out var drp))
                    return InvalidPayloadJson(env, reqKey);
                var dr = await BackupRestore.DryRunRestoreAsync(
                    role, drp.BackupId, GetCommittedConfig(), ct).ConfigureAwait(false);
                return dr.Succeeded
                    ? ReadCommittedWithData(env, reqKey, ToJson(dr.Value!))
                    : NotCommitted(env, reqKey, dr.ErrorCode!);
            }
            case "BackupSavePreimage":
            {
                if (!TryParseCmd<BackupTargetPayload>(env.PayloadJson, out var spp))
                    return InvalidPayloadJson(env, reqKey);
                var sp = await BackupRestore.PrepareSavePreimageAsync(
                    role, spp.BackupId, GetCommittedConfig(), utc, ct).ConfigureAwait(false);
                return sp.Succeeded
                    ? CommitBackupMutation(env, reqKey, role, $"bkp-pre={sp.Value!.Entry.BackupId}", utc, sp.Value, invalidateParts: false)
                    : NotCommitted(env, reqKey, sp.ErrorCode!);
            }
            case "BackupApplyRestore":
            {
                if (!TryParseCmd<BackupApplyPayload>(env.PayloadJson, out var ap))
                    return InvalidPayloadJson(env, reqKey);
                var ar = await BackupRestore.PrepareApplyRestoreAsync(
                    role, ap.BackupId, ap.MachineIdConfirmation, CurrentBootId, GetCommittedConfig(), utc, ct)
                    .ConfigureAwait(false);
                return ar.Succeeded
                    ? CommitBackupMutation(env, reqKey, role, $"bkp-apply={ap.BackupId}", utc, ar.Value!, invalidateParts: true)
                    : NotCommitted(env, reqKey, ar.ErrorCode!);
            }
            case "BackupRollback":
            {
                var rbp = string.IsNullOrWhiteSpace(env.PayloadJson)
                    ? new BackupRollbackPayload()
                    : (TryParseCmd<BackupRollbackPayload>(env.PayloadJson, out var parsedRb) ? parsedRb : null);
                if (rbp is null) return InvalidPayloadJson(env, reqKey);
                var rb = await BackupRestore.PrepareRollbackAsync(
                    role, rbp.PreimageBackupId, CurrentBootId, utc, ct).ConfigureAwait(false);
                return rb.Succeeded
                    ? CommitBackupMutation(env, reqKey, role, "bkp-rollback", utc, rb.Value!, invalidateParts: true)
                    : NotCommitted(env, reqKey, rb.ErrorCode!);
            }
            default:
            {
                ConfigBackupPayload activeCfg;
                lock (_stateSync) activeCfg = BuildActiveConfigNoLock();
                var pv = BackupRestore.PreparePostVerify(role, CurrentBootId, activeCfg, utc);
                return pv.Succeeded
                    ? CommitBackupMutation(env, reqKey, role, "bkp-verify", utc, pv.Value!, invalidateParts: false, forceNotReady: true)
                    : NotCommitted(env, reqKey, pv.ErrorCode!);
            }
        }
    }

    private CommandResult CommitBackupMutation<T>(
        CommandEnvelope env, RequestKey reqKey, UserRole role, string detail, string utc,
        PreparedBackupMutation<T> prep, bool invalidateParts, bool forceNotReady = false)
    {
        long nextSnapRev = _snapshotRevision + 1;
        var unvalParts = invalidateParts
            ? _parts.Values.Select(p => p with { Revision = p.Revision + 1, ValidationRequired = true }).ToArray()
            : [];
        return ExecuteMasterCas(
            env, reqKey, role, nextSnapRev, CurrentRtJson(nextSnapRev), detail, utc,
            conn =>
            {
                prep.WriteCompanion(conn);
                foreach (var up in unvalParts)
                    UpsertObject(conn, PartKind, up.PartId, up.Revision, ToJson(up), utc);
            },
            () =>
            {
                prep.ApplyInMemory();
                foreach (var up in unvalParts) _parts[up.PartId] = up;
                if (invalidateParts || forceNotReady) _machineReady = false;
            },
            ["DATA:" + ToJson(prep.Entry)]);
    }
}
