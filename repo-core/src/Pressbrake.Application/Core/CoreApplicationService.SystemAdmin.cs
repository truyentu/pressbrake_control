using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private CommandResult ExecuteAuthAction(CommandEnvelope env, RequestKey reqKey, UserRole role, long now)
    {
        if (Store.Context.IsReadOnlyFallback)
            return NotCommitted(env, reqKey, SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        string utc = UtcNowIso();
        long nextSnap = _snapshotRevision + 1;
        switch (env.Action)
        {
            case "AuthProvisionFirstBoot":
                if (!TryParseCmd<AuthProvisionPayload>(env.PayloadJson, out var pp)) return InvalidPayloadJson(env, reqKey);
                var prov = Auth.PrepareProvisionFirstBoot(pp.SetupPin, pp.ServicePin, pp.ServiceKeyToken, utc);
                return prov.Succeeded
                    ? CommitWithLog(env, reqKey, UserRole.Operator, nextSnap, "auth-first-boot-provisioned",
                        utc, prov.Value!, "AUTH_PROVISIONED", "AUTH", "First-boot credentials provisioned")
                    : NotCommitted(env, reqKey, prov.ErrorCode!);
            case "AuthUnlockSetup":
                if (!TryParseCmd<AuthUnlockPayload>(env.PayloadJson, out var usp)) return InvalidPayloadJson(env, reqKey);
                var uSetup = Auth.PrepareUnlockSetup(usp.Pin, now, utc);
                if (!uSetup.Succeeded)
                {
                    Events.PersistDiagnosticLog(
                        "AUTH_UNLOCK_FAILED", "WARN", "AUTH", $"Setup unlock rejected ({uSetup.ErrorCode})", utc, true);
                    return NotCommitted(env, reqKey, uSetup.ErrorCode!);
                }
                return CommitWithLog(env, reqKey, UserRole.Setup, nextSnap, "auth-unlock-setup",
                    utc, uSetup.Value!, "AUTH_UNLOCK_SETUP", "AUTH", "Setup session unlocked");
            case "AuthUnlockService":
                if (!TryParseCmd<AuthUnlockPayload>(env.PayloadJson, out var svp)) return InvalidPayloadJson(env, reqKey);
                var uSvc = Auth.PrepareUnlockService(svp.Pin, svp.ServiceKeyToken, now, utc);
                if (!uSvc.Succeeded)
                {
                    Events.PersistDiagnosticLog(
                        "AUTH_UNLOCK_FAILED", "WARN", "AUTH", $"Service unlock rejected ({uSvc.ErrorCode})", utc, true);
                    return NotCommitted(env, reqKey, uSvc.ErrorCode!);
                }
                return CommitWithLog(env, reqKey, UserRole.Service, nextSnap, "auth-unlock-service",
                    utc, uSvc.Value!, "AUTH_UNLOCK_SERVICE", "AUTH", "Service session unlocked");
            case "AuthChangePin":
                if (!TryParseCmd<AuthChangePinPayload>(env.PayloadJson, out var cpp)) return InvalidPayloadJson(env, reqKey);
                var chg = Auth.PrepareChangePin(cpp.TargetRole, cpp.CurrentPin, cpp.NewPin, now, utc);
                return chg.Succeeded
                    ? CommitWithLog(env, reqKey, role, nextSnap, $"auth-pin-changed:{cpp.TargetRole}",
                        utc, chg.Value!, "AUTH_PIN_CHANGED", "AUTH", $"PIN rotated for {cpp.TargetRole}")
                    : NotCommitted(env, reqKey, chg.ErrorCode!);
            default:
                var lk = Auth.PrepareLockToOperator(utc);
                return lk.Succeeded
                    ? ExecuteMasterCas(env, reqKey, UserRole.Operator, nextSnap, CurrentRtJson(nextSnap),
                        "auth-lock-operator", utc, lk.Value!.WriteCompanion, lk.Value.ApplyInMemory,
                        ["DATA:" + ToJson(lk.Value.Entry)])
                    : NotCommitted(env, reqKey, lk.ErrorCode!);
        }
    }

    private async Task<CommandResult> ExecuteEventsOrInfoActionAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, CancellationToken ct)
    {
        if (env.Action == "SystemGetInfo")
        {
            var info = new SystemInfoDto(
                "1.1.0", IpcProtocolV1.PackageSemVer, "SMC606_SIM",
                OperatingSystem.IsLinux() ? "linux-x64" : "win-x64", false, "DEMO_CALIBRATION");
            return ReadCommittedWithData(env, reqKey, ToJson(info));
        }

        string utc = UtcNowIso();
        long nextSnap = _snapshotRevision + 1;
        switch (env.Action)
        {
            case "StatisticsResetPeriod":
                if (!TryParseCmd<StatsResetPayload>(env.PayloadJson, out var srp)) return InvalidPayloadJson(env, reqKey);
                if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
                bool stopped = await CheckMachineStoppedFreshAsync(ct).ConfigureAwait(false);
                var rp = Events.PrepareResetPeriod(
                    role, stopped, Owners.GetDirtyOwners().Count > 0,
                    srp.ConfirmationText, utc, Journal.GetPendingOperations().Count > 0);
                return rp.Succeeded
                    ? CommitWithLog(env, reqKey, role, nextSnap, "stats-period-reset",
                        utc, rp.Value!, "STATS_PERIOD_RESET", "STATS", "Period counters reset")
                    : NotCommitted(env, reqKey, rp.ErrorCode!);
            case "ServiceLogsQuery":
                if (!TryParseOptionalCmd(env.PayloadJson, new LogsQueryPayload(), out var qp))
                    return InvalidPayloadJson(env, reqKey);
                var qr = Events.QuerySnapshot(
                    role, qp.PageIndex, qp.PageSize, qp.SearchText, qp.SeverityFilter, qp.FromUtc, qp.ToUtc);
                return qr.Succeeded ? ReadCommittedWithData(env, reqKey, ToJson(qr.Value!)) : NotCommitted(env, reqKey, qr.ErrorCode!);
            case "ServiceLogsExport":
                if (!TryParseOptionalCmd(env.PayloadJson, new LogsQueryPayload(), out var ep))
                    return InvalidPayloadJson(env, reqKey);
                var er = Events.ExportSnapshot(role, ep.SearchText, ep.SeverityFilter, ep.FromUtc, ep.ToUtc);
                return er.Succeeded ? ReadCommittedWithData(env, reqKey, er.Value!) : NotCommitted(env, reqKey, er.ErrorCode!);
            case "ServiceLogsDelete":
                if (!TryParseCmd<LogsDeletePayload>(env.PayloadJson, out var dp)) return InvalidPayloadJson(env, reqKey);
                if (role != UserRole.Service) return NotCommitted(env, reqKey, IpcProtocolV1.AuthRoleForbiddenCode);
                if (Journal.GetPendingOperations().Count > 0) return NotCommitted(env, reqKey, "PENDING_OPERATION_BLOCKED");
                var del = Events.PrepareDeleteEntry(role, dp.SequenceId, dp.ConfirmationText, utc);
                return del.Succeeded
                    ? ExecuteMasterCas(env, reqKey, role, nextSnap, CurrentRtJson(nextSnap), $"log-del={dp.SequenceId}",
                        utc, del.Value!.WriteCompanion, del.Value.ApplyInMemory, ["DATA:" + ToJson(del.Value.Entry)])
                    : NotCommitted(env, reqKey, del.ErrorCode!);
            default:
                if (!TryParseOptionalCmd(env.PayloadJson, new LogsRotatePayload(), out var rotP))
                    return InvalidPayloadJson(env, reqKey);
                if (role != UserRole.Service) return NotCommitted(env, reqKey, IpcProtocolV1.AuthRoleForbiddenCode);
                if (Journal.GetPendingOperations().Count > 0) return NotCommitted(env, reqKey, "PENDING_OPERATION_BLOCKED");
                var rot = Events.PrepareRotate(role, rotP.KeepLatestUnprotectedCount, utc);
                return rot.Succeeded
                    ? ExecuteMasterCas(env, reqKey, role, nextSnap, CurrentRtJson(nextSnap),
                        $"log-rotate={rotP.KeepLatestUnprotectedCount}", utc, rot.Value!.WriteCompanion,
                        rot.Value.ApplyInMemory, ["DATA:" + ToJson(rot.Value.Entry)])
                    : NotCommitted(env, reqKey, rot.ErrorCode!);
        }
    }

    private async Task<CommandResult> ExecuteParamsQuitActionAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, CancellationToken ct)
    {
        if (env.Action == "ParametersWriteReal")
            return NotCommitted(env, reqKey, ParametersQuit.TryWriteRealParameters().ErrorCode!);
        if (env.Action != "ParametersPreviewDemo" && Store.Context.IsReadOnlyFallback)
            return NotCommitted(env, reqKey, SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (env.Action == "QuitCancel")
        {
            long cSnap = _snapshotRevision + 1;
            return ExecuteMasterCas(
                env, reqKey, role, cSnap, CurrentRtJson(cSnap), "quit-cancelled", UtcNowIso(),
                null, ParametersQuit.CancelQuit);
        }

        bool stopped = await CheckMachineStoppedFreshAsync(ct).ConfigureAwait(false);
        string utc = UtcNowIso();
        long nextSnap = _snapshotRevision + 1;
        switch (env.Action)
        {
            case "ParametersPreviewDemo":
                if (!TryParseCmd<DemoParamsPayload>(env.PayloadJson, out var pvp)) return InvalidPayloadJson(env, reqKey);
                var pv = ParametersQuit.PreviewDemoEdit(
                    role, stopped, Journal.GetPendingOperations().Count > 0,
                    pvp.ExpectedDemoRevision, pvp.DemoLabel, pvp.DemoTimeoutMs, pvp.DemoModeEnum);
                return pv.Succeeded ? ReadCommittedWithData(env, reqKey, ToJson(pv.Value!)) : NotCommitted(env, reqKey, pv.ErrorCode!);
            case "ParametersApplyDemo":
                if (BackupRestore.IsRestartRequired) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
                if (!TryParseCmd<DemoParamsPayload>(env.PayloadJson, out var app)) return InvalidPayloadJson(env, reqKey);
                var ap = ParametersQuit.PrepareApplyDemoEdit(
                    role, stopped, Journal.GetPendingOperations().Count > 0,
                    app.ExpectedDemoRevision, app.DemoLabel, app.DemoTimeoutMs, app.DemoModeEnum, CurrentBootId, utc);
                if (!ap.Succeeded) return NotCommitted(env, reqKey, ap.ErrorCode!);
                return ExecuteMasterCas(
                    env, reqKey, role, nextSnap, CurrentRtJson(nextSnap),
                    $"demo-apply={ap.Value!.Entry.DemoRevision}", utc, ap.Value.WriteCompanion,
                    () =>
                    {
                        ap.Value.ApplyInMemory();
                        Owners.SetDirty(OwnerRegistry.ParametersOwner, false);
                        if (ParametersQuit.DemoRestartRequired) _machineReady = false;
                    },
                    ["DATA:" + ToJson(ap.Value.Entry)]);
            case "ParametersVerifyReadback":
                var vr = ParametersQuit.PrepareVerifyDemoRuntimeReadback(role, CurrentBootId, utc, stopped);
                return vr.Succeeded
                    ? ExecuteMasterCas(env, reqKey, role, nextSnap, CurrentRtJson(nextSnap), "demo-readback-verified",
                        utc, vr.Value!.WriteCompanion, vr.Value.ApplyInMemory, ["DATA:" + ToJson(vr.Value.Entry)])
                    : NotCommitted(env, reqKey, vr.ErrorCode!);
            case "QuitPrepare":
                var qp = ParametersQuit.PrepareQuitMutation(
                    role, CurrentBootId, stopped, Owners.GetDirtyOwners(), Journal.GetPendingOperations().Count > 0);
                return qp.Succeeded
                    ? ExecuteMasterCas(env, reqKey, role, nextSnap, CurrentRtJson(nextSnap),
                        $"quit-prepare={qp.Value!.Entry.TicketId}", utc, null,
                        qp.Value.ApplyInMemory, ["DATA:" + ToJson(qp.Value.Entry)])
                    : NotCommitted(env, reqKey, qp.ErrorCode!);
            default:
                if (!TryParseCmd<QuitConfirmPayload>(env.PayloadJson, out var qcp)) return InvalidPayloadJson(env, reqKey);
                var qc = await ParametersQuit.ConfirmQuitAsync(
                    qcp.TicketId, role, CurrentBootId, stopped,
                    Owners.GetDirtyOwners(), Journal.GetPendingOperations().Count > 0,
                    releaseOwnership: () =>
                    {
                        LeaseManager.ReleaseLease(env.ActorSessionId);
                        return !LeaseManager.IsValidActiveLease(env.ActorSessionId, _monoClockMs());
                    },
                    recheckAfterReleaseAsync: async token => (
                        Auth.EvaluateRole(_monoClockMs()), CurrentBootId,
                        await CheckMachineStoppedFreshAsync(token).ConfigureAwait(false),
                        Owners.GetDirtyOwners(), Journal.GetPendingOperations().Count > 0),
                    ct).ConfigureAwait(false);
                return qc.Succeeded
                    ? ExecuteMasterCas(env, reqKey, role, nextSnap, CurrentRtJson(nextSnap), "quit-confirmed-closed-sim",
                        utc, null, () => { qc.Value!.ApplyInMemory(); _machineReady = false; },
                        ["DATA:" + ToJson(qc.Value!.Entry)])
                    : NotCommitted(env, reqKey, qc.ErrorCode!);
        }
    }
}
