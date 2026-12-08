using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private async Task<CommandResult> ExecuteTransportCommandAsync(
        CommandEnvelope env, RequestKey reqKey, CancellationToken ct)
    {
        if (Store.Context.IsReadOnlyFallback) return NotCommitted(env, reqKey, SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (!TryParseCmd<TransportCmdPayload>(env.PayloadJson, out var p)) return InvalidPayloadJson(env, reqKey);
        if (p.Operation is not ("Heartbeat" or "SetPedal" or "StartCycle" or "JogAxis" or "RequestStop" or "ResetFaults" or "HomeAllAxes"))
            return NotCommitted(env, reqKey, "INVALID_TRANSPORT_OPERATION");
        if (p.Operation is "StartCycle" or "JogAxis")
        {
            if (BackupRestore.SuppressAutoMachineReady) return NotCommitted(env, reqKey, "RESTORE_VERIFICATION_PENDING");
            if (ParametersQuit.DemoRestartRequired) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
            if (p.Operation == "StartCycle" && MachineSettings.RehomeNeeded)
                return NotCommitted(env, reqKey, "SMC606_AXES_NOT_HOMED");
            if (p.Operation == "StartCycle" && CheckStartCycleUiV2InterlocksNoLock() is { Count: > 0 } uiV2Blocks)
                return NotCommitted(env, reqKey, [.. uiV2Blocks]);
        }

        TransportReceipt txReceipt;
        TelemetryFrame telemetry;
        TelemetryFrame? initTel = null;
        try
        {
            if (_latestTelemetry is null)
            {
                initTel = await _transport.ReadTelemetryAsync(ct).ConfigureAwait(false);
                lock (_stateSync) { _latestTelemetry = initTel; _lastCyclePhase = initTel.CyclePhase; }
            }
            var txCmd = new TransportCommand(
                ++_transportCmdSeq, env.Token,
                env.Binding with { BootId = $"BOOT-{_latestTelemetry!.BootCounter}" },
                p.Operation, p.ParametersJson ?? "{}");
            txReceipt = await _transport.SendCommandAsync(txCmd, ct).ConfigureAwait(false);
            telemetry = await _transport.ReadTelemetryAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException)
        {
            return HandleTransportDisconnect(env, reqKey);
        }

        if (!txReceipt.Accepted)
        {
            lock (_stateSync) { _latestTelemetry = telemetry; _lastCyclePhase = telemetry.CyclePhase; }
            return NotCommitted(env, reqKey, txReceipt.RejectionCode ?? "TRANSPORT_COMMAND_REJECTED");
        }

        var cursor = (telemetry.BootCounter, telemetry.Sequence);
        bool risingCompleted = !string.Equals(_lastCyclePhase, "Completed", StringComparison.Ordinal) &&
            string.Equals(telemetry.CyclePhase, "Completed", StringComparison.Ordinal) &&
            _lastCountedTelemetry != cursor;
        bool nextFault = !string.Equals(p.Operation, "ResetFaults", StringComparison.Ordinal) && _hasTransportFault;
        var nextCounted = risingCompleted ? cursor : _lastCountedTelemetry;
        long nextSnapRev = _snapshotRevision + 1;
        string okUtc = UtcNowIso();
        string rtJson = SerializeRuntimeState(
            nextSnapRev, _languageCode, _operatingMode, _activePartId,
            nextFault, telemetry.CyclePhase, nextCounted, _messages);
        bool hasAlarm = nextFault || telemetry.CyclePhase == "Faulted" ||
            _messages.Any(m => !m.Acknowledged && m.Severity == "ALARM");
        bool isRunning = !telemetry.StoppedEvidence &&
            telemetry.CyclePhase is not ("Idle" or "Completed" or "Stopped" or "Faulted");
        var curSample = new TelemetrySampleInput(
            telemetry.BootCounter, telemetry.Sequence, telemetry.SourceMonoMs,
            _operatingMode, isRunning, hasAlarm, risingCompleted);
        var statsPrep = initTel is not null && initTel.BootCounter == telemetry.BootCounter && initTel.Sequence < telemetry.Sequence
            ? Events.PrepareTelemetryStatsMutation(
                okUtc,
                new TelemetrySampleInput(
                    initTel.BootCounter, initTel.Sequence, initTel.SourceMonoMs,
                    _operatingMode, !initTel.StoppedEvidence, _hasTransportFault, false),
                curSample)
            : Events.PrepareTelemetryStatsMutation(okUtc, curSample);

        var homePrep = p.Operation == "HomeAllAxes" ? MachineSettings.PrepareMarkHomed(okUtc) : null;
        string detail = risingCompleted ? $"op={p.Operation};completed=1" : $"op={p.Operation}";
        return ExecuteMasterCas(
            env, reqKey, UserRole.Operator, nextSnapRev, rtJson, detail, okUtc,
            conn => { statsPrep.WriteCompanion(conn); homePrep?.WriteCompanion(conn); },
            () =>
            {
                statsPrep.ApplyInMemory();
                homePrep?.ApplyInMemory();
                _latestTelemetry = telemetry;
                _lastCyclePhase = telemetry.CyclePhase;
                _lastCountedTelemetry = nextCounted;
                _hasTransportFault = nextFault;
                _machineReady = (_activePartId is not null && _parts.TryGetValue(_activePartId, out var ap) && !ap.ValidationRequired) &&
                    !nextFault && !BackupRestore.SuppressAutoMachineReady &&
                    !ParametersQuit.DemoRestartRequired && !MachineSettings.RehomeNeeded;
            });
    }

    private CommandResult HandleTransportDisconnect(CommandEnvelope env, RequestKey reqKey)
    {
        var unknownReceipt = new OperationReceipt(
            env.Token, OperationOutcome.Unknown, env.ExpectedRevision, null, reqKey.RequestDigest);
        Journal.MarkUnknown(unknownReceipt);
        string utc = UtcNowIso();
        var faultMsg = new ActiveMessageDto(
            $"MSG-{++_messageSeq:D4}", "PB12_TRANSPORT_DISCONNECTED", "ALARM", "PB12",
            "Mất kết nối kênh truyền điều khiển", "Transport channel disconnected", true, false, utc);
        long nextFaultRev = _snapshotRevision + 1;
        if (!Store.Context.IsReadOnlyFallback)
        {
            string faultRtJson = SerializeRuntimeState(
                nextFaultRev, _languageCode, _operatingMode, _activePartId,
                true, _lastCyclePhase, _lastCountedTelemetry, _messages.Append(faultMsg).ToList());
            var fReq = new CasMutationRequest(
                RequestKey.Create($"sys:txfault:{CurrentBootId}:{_messageSeq}", MasterScope, "TransportDisconnect", faultRtJson),
                "TransportDisconnect", RuntimeKind, GlobalId, _snapshotRevision, faultRtJson,
                UserRole.Operator, "system-monitor", "transport-disconnected", utc);
            var fCas = Store.ExecuteCasMutation(fReq);
            if (fCas.Outcome == CasMutationOutcome.Committed) nextFaultRev = fCas.CurrentRevision;
        }
        lock (_stateSync)
        {
            _hasTransportFault = true;
            _machineReady = false;
            _messages.Add(faultMsg);
            _snapshotRevision = nextFaultRev;
        }
        return WithCurrentSnap(unknownReceipt, ["TRANSPORT_DISCONNECTED"]);
    }

    private async Task<bool> CheckMachineStoppedFreshAsync(CancellationToken ct)
    {
        if (_hasTransportFault) return false;
        try
        {
            var tel = await _transport.ReadTelemetryAsync(ct).ConfigureAwait(false);
            lock (_stateSync) _latestTelemetry = tel;
            return !_hasTransportFault && tel.StoppedEvidence && tel.CyclePhase is "Idle" or "Completed" or "Stopped";
        }
        catch { return false; }
    }

    private async Task<CommandResult> ExecuteMachineSettingsActionAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, CancellationToken ct)
    {
        if (env.Action == "MachineSettingsGet")
            return ReadCommittedWithData(env, reqKey, ToJson(MachineSettings.GetBundle()));
        bool stopped = await CheckMachineStoppedFreshAsync(ct).ConfigureAwait(false);
        bool hasPend = Journal.GetPendingOperations().Count > 0;
        string utc = UtcNowIso();
        var txBind = _latestTelemetry is { } lt
            ? env.Binding with { BootId = $"BOOT-{lt.BootCounter}" } : env.Binding;
        if (env.Action == "MachineSettingsVerifyPlc")
        {
            if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
            if (BackupRestore.SuppressAutoMachineReady || BackupRestore.RestoreStage == "PREPARED")
                return NotCommitted(env, reqKey, "RESTORE_VERIFICATION_PENDING");
            var vp = await MachineSettings.PrepareVerifyPlcAsync(
                role, stopped, hasPend, _transport, txBind, () => ++_transportCmdSeq, env.Token, utc, ct)
                .ConfigureAwait(false);
            long vSnap = _snapshotRevision + 1;
            return vp.Succeeded
                ? ExecuteMasterCas(
                    env, reqKey, role, vSnap, CurrentRtJson(vSnap), "ms-verify-plc", utc,
                    vp.Value!.WriteCompanion, vp.Value.ApplyInMemory, ["DATA:" + ToJson(vp.Value.Entry)])
                : NotCommitted(env, reqKey, vp.ErrorCode!);
        }

        bool isDrive = env.Action is "MachineSettingsPreviewDrive" or "MachineSettingsApplyDrive";
        bool isPreview = env.Action is "MachineSettingsPreviewDrive" or "MachineSettingsPreviewCalib";
        MachineDriveConfigDto? dCand = null;
        MachineCalibrationLimitsDto? cCand = null;
        long expRev;
        bool parsed = isDrive
            ? MachineSettingsDiffBuilder.TryParseDrivePayload(env.PayloadJson, out expRev, out dCand)
            : MachineSettingsDiffBuilder.TryParseCalibPayload(env.PayloadJson, out expRev, out cCand);
        if (!parsed) return InvalidPayloadJson(env, reqKey);
        if (isPreview)
        {
            var pv = isDrive
                ? MachineSettings.PreviewDrive(role, stopped, hasPend, expRev, dCand)
                : MachineSettings.PreviewCalibration(role, stopped, hasPend, expRev, cCand);
            return pv.Succeeded ? ReadCommittedWithData(env, reqKey, ToJson(pv.Value!)) : NotCommitted(env, reqKey, pv.ErrorCode!);
        }

        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (BackupRestore.SuppressAutoMachineReady || BackupRestore.RestoreStage == "PREPARED")
            return NotCommitted(env, reqKey, "RESTORE_VERIFICATION_PENDING");
        var prevDrive = MachineSettings.GetBundle().StoredDrive;
        var prepRes = await MachineSettings.PrepareApplyWithPlcAsync(
            role, stopped, hasPend, expRev, dCand, cCand, _transport, txBind, () => ++_transportCmdSeq, env.Token, utc, ct)
            .ConfigureAwait(false);
        if (!prepRes.Succeeded) return NotCommitted(env, reqKey, prepRes.ErrorCode!);

        var prep = prepRes.Value.Prep;
        var nextDrive = prep.Entry.StoredDrive;
        var targetKind = nextDrive.RamTopology == RamTopologyKind.SingleScrewY
            ? MachineProfileKind.SingleY : MachineProfileKind.DualY1Y2;
        var nextAxes = MachineSettingsDiffBuilder.BuildActiveAxes(nextDrive);
        bool profChanged = isDrive && (targetKind != _profile.Kind ||
            MachineSettingsDiffBuilder.HasTopologyOrAxisEnableChange(prevDrive, nextDrive) ||
            !_profile.ActiveAxes.SequenceEqual(nextAxes, StringComparer.Ordinal));
        var nextProf = profChanged
            ? BuildProfileState(MachineId, targetKind, _profile.ProfileRevision + 1) with { ActiveAxes = nextAxes } : null;
        var invParts = nextProf is not null ? InvalidatePartsWhere(static _ => true) : [];
        long nextSnap = _snapshotRevision + 1;
        return ExecuteMasterCas(
            env, reqKey, role, nextSnap, CurrentRtJson(nextSnap), $"ms-apply={env.Action}", utc,
            conn =>
            {
                prep.WriteCompanion(conn);
                if (nextProf is not null)
                    UpsertObject(conn, MachineProfileObjKind, GlobalId, nextProf.ProfileRevision, ToJson(nextProf.ToDto()), utc);
                foreach (var up in invParts) UpsertObject(conn, PartKind, up.PartId, up.Revision, ToJson(up), utc);
            },
            () =>
            {
                prep.ApplyInMemory();
                if (nextProf is not null)
                {
                    _profile = nextProf;
                    foreach (var up in invParts) _parts[up.PartId] = up;
                    (_transport as IProfileSwitchableTransport)?.SetActiveProfile(targetKind);
                    BackupRestore.SetActiveProfile(targetKind);
                    Events.SetActiveProfile(targetKind);
                }
                RefreshActiveSceneNoLock();
                Owners.SetDirty(OwnerRegistry.ParametersOwner, false);
                (_transport as ISimVariantSyncTransport)?.TrySyncMachineVariant(
                    prep.Entry.StoredDrive, prep.Entry.StoredCalib);
            },
            ["DATA:" + ToJson(prep.Entry)]);
    }
}
