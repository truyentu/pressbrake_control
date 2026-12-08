using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    public async Task<CommandResult> ExecuteCommandAsync(CommandEnvelope? envelope, CancellationToken ct = default)
    {
        ThrowIfDisposed();
        await _commandGate.WaitAsync(ct).ConfigureAwait(false);
        bool inFlightLeaseRegistered = false;
        try
        {
            long now = _monoClockMs();
        if (envelope is null || string.IsNullOrWhiteSpace(envelope.Token) || string.IsNullOrWhiteSpace(envelope.Action) || envelope.ExpectedRevision < 0)
            return ErrorNoSnap(envelope?.Token ?? string.Empty, Math.Max(0, envelope?.ExpectedRevision ?? 0), string.Empty, "INVALID_COMMAND_ENVELOPE");
        var compat = ProtocolVersion.CheckCompatibility(ProtocolVersion.Current, envelope.Protocol);
        if (!compat.IsCompatible)
            return ErrorNoSnap(envelope.Token, envelope.ExpectedRevision, string.Empty, compat.RejectionCode ?? ProtocolVersion.MismatchRejectionCode);

            if (!LeaseManager.IsValidActiveLease(envelope.ActorSessionId, now))
                return ErrorNoSnap(envelope.Token, envelope.ExpectedRevision, string.Empty, IpcProtocolV1.InvalidLeaseCode);
            if (envelope.Binding is null || string.IsNullOrWhiteSpace(envelope.Binding.SessionId) ||
                !string.Equals(envelope.Binding.SessionId, envelope.ActorSessionId, StringComparison.Ordinal) ||
                !string.Equals(envelope.Binding.MachineId, MachineId, StringComparison.Ordinal) ||
                !string.Equals(envelope.Binding.BootId, CurrentBootId, StringComparison.Ordinal) ||
                !string.Equals(envelope.Binding.Profile, ProfileCode(), StringComparison.Ordinal))
                return ErrorNoSnap(envelope.Token, envelope.ExpectedRevision, string.Empty, "SESSION_BINDING_MISMATCH");
            if (!LeaseManager.BeginValidatedCommand(envelope.ActorSessionId, now))
                return ErrorNoSnap(envelope.Token, envelope.ExpectedRevision, string.Empty, IpcProtocolV1.InvalidLeaseCode);
            inFlightLeaseRegistered = true;

            string digestBody = envelope.Action.StartsWith("Auth", StringComparison.Ordinal)
                ? Auth.ComputePayloadDigestTag(envelope.PayloadJson) : (envelope.PayloadJson ?? string.Empty);
            var reqKey = RequestKey.Create(
                envelope.Token, MasterScope, envelope.Action, $"{envelope.ExpectedRevision}\n{digestBody}");

            if (TryResolveReplayOrPending(envelope, reqKey) is { } replay) return replay;
            if (envelope.ExpectedRevision != _snapshotRevision)
                return NotCommitted(envelope, reqKey, IpcProtocolV1.RevisionConflictCode);
            if (ParametersQuit.QuitLifecyclePhase == "CLOSED_SIM")
                return NotCommitted(envelope, reqKey, "SESSION_CLOSED_SIM");

            UserRole role = Auth.EvaluateRole(now);
            if (role != UserRole.Operator &&
                envelope.Action is not ("AuthLock" or "AuthUnlockSetup" or "AuthUnlockService"))
                Auth.TouchActivity(now);

            return await DispatchActionAsync(envelope, reqKey, role, now, ct).ConfigureAwait(false);
        }
        finally
        {
            if (inFlightLeaseRegistered && envelope is not null)
                LeaseManager.EndValidatedCommand(envelope.ActorSessionId, _monoClockMs());
            _commandGate.Release();
        }
    }

    private CommandResult? TryResolveReplayOrPending(CommandEnvelope env, RequestKey reqKey)
    {
        if (_completedResults.TryGetValue(env.Token, out var cached))
            return string.Equals(cached.Receipt.RequestDigest, reqKey.RequestDigest, StringComparison.Ordinal)
                ? cached
                : ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, IpcProtocolV1.TokenDigestMismatchCode);
        if (Store.InspectOperation(env.Token) is { } persisted)
            return string.Equals(persisted.Receipt.RequestDigest, reqKey.RequestDigest, StringComparison.Ordinal)
                ? WithCurrentSnap(persisted.Receipt, [])
                : ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, IpcProtocolV1.TokenDigestMismatchCode);
        if (Journal.TryGetPending(env.Token, out var pending) && pending is not null)
            return string.Equals(pending.RequestDigest, reqKey.RequestDigest, StringComparison.Ordinal)
                ? WithCurrentSnap(pending, ["OPERATION_OUTCOME_UNKNOWN_RECONCILE_REQUIRED"])
                : ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, IpcProtocolV1.TokenDigestMismatchCode);
        if (Journal.TryGetReconciled(env.Token, out var rec) && rec is not null)
            return string.Equals(rec.RequestDigest, reqKey.RequestDigest, StringComparison.Ordinal)
                ? WithCurrentSnap(rec, ["NOT_COMMITTED_REPLAY"])
                : ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, IpcProtocolV1.TokenDigestMismatchCode);
        return null;
    }

    private async Task<CommandResult> DispatchActionAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, long now, CancellationToken ct) => env.Action switch
    {
        "SavePart" => ExecuteSavePart(env, reqKey),
        "DeletePart" or "SavePunch" or "SaveDie" or "SaveMaterial"
            => await ExecuteLibraryEditAsync(env, reqKey, role, ct).ConfigureAwait(false),
        "SetLanguage" => ExecuteSetLanguage(env, reqKey),
        "SetOperatingMode" => ExecuteSetOperatingMode(env, reqKey),
        "TransportCommand" => await ExecuteTransportCommandAsync(env, reqKey, ct).ConfigureAwait(false),
        "ApplyAngleCorrection" => ExecuteApplyAngleCorrection(env, reqKey),
        "AcknowledgeMessage" => ExecuteAcknowledgeMessage(env, reqKey),
        "SetTestRole" => ExecuteSetTestRole(env, reqKey, role, now),
        "AuthProvisionFirstBoot" or "AuthUnlockSetup" or "AuthUnlockService" or "AuthChangePin" or "AuthLock"
            => ExecuteAuthAction(env, reqKey, role, now),
        "SwitchMachineProfile" => await ExecuteSwitchProfileAsync(env, reqKey, role, ct).ConfigureAwait(false),
        "SystemGetInfo" or "StatisticsResetPeriod" or "ServiceLogsQuery" or "ServiceLogsExport"
            or "ServiceLogsDelete" or "ServiceLogsRotate"
            => await ExecuteEventsOrInfoActionAsync(env, reqKey, role, ct).ConfigureAwait(false),
        "ParametersWriteReal" or "ParametersPreviewDemo" or "ParametersApplyDemo"
            or "ParametersVerifyReadback" or "QuitPrepare" or "QuitConfirm" or "QuitCancel"
            => await ExecuteParamsQuitActionAsync(env, reqKey, role, ct).ConfigureAwait(false),
        "MachineSettingsGet" or "MachineSettingsPreviewDrive" or "MachineSettingsApplyDrive"
            or "MachineSettingsPreviewCalib" or "MachineSettingsApplyCalib" or "MachineSettingsVerifyPlc"
            => await ExecuteMachineSettingsActionAsync(env, reqKey, role, ct).ConfigureAwait(false),
        "TransferListZone" or "TransferExportPackage" or "TransferInspectPackage"
            or "TransferImportPackage" or "TransferImportDxfTool"
            => await ExecuteTransferActionAsync(env, reqKey, ct).ConfigureAwait(false),
        "BackupList" or "BackupCreate" or "BackupDryRun" or "BackupSavePreimage"
            or "BackupApplyRestore" or "BackupRollback" or "BackupPostVerify" or "BackupDelete"
            => await ExecuteBackupActionAsync(env, reqKey, ct).ConfigureAwait(false),
        "ImportStepPart" or "EvaluateBendSequence" or "ReorderBendSequence" or "ConfigureToolStations" or "SetViewportFocus" or "ComputeCamSequence" or "AutoSelectTooling" or "GetToolingCatalog" or "ImportToolProfile" or "GetToolingCatalogBundle" or "UpsertToolDefinition" or "DeleteToolDefinition" or "ExportToolSegmentStl" or "EvaluateStepToolCandidates" or "AssignStepToolOverride" or "AddOrRemoveToolStation"
            => ExecuteUiV2Action(env, reqKey, role),
        "EvaluatePartPhysics" or "ApplyOneTrialJacobian" or "ApplyRecommendedDie" or "ListShopBdt" or "UpsertShopBdtEntry" or "ListLotCalibrations" or "PlanBumpBend" or "PlanTwoStageHem"
            => ExecuteCncPhysicsAction(env, reqKey, role),
        _ => ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, "UNKNOWN_COMMAND_ACTION")
    };

    private CommandResult ExecuteSetLanguage(CommandEnvelope env, RequestKey reqKey)
        => !TryParseCmd<LanguagePayload>(env.PayloadJson, out var lp) ? InvalidPayloadJson(env, reqKey)
            : IsAnyRestartRequired() ? NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING")
            : lp.LanguageCode is "VI" or "EN"
                ? CommitRuntimeMutation(env, reqKey, lp.LanguageCode, _operatingMode, _messages, $"lang={lp.LanguageCode}")
                : NotCommitted(env, reqKey, "INVALID_LANGUAGE_CODE");

    private CommandResult ExecuteSetOperatingMode(CommandEnvelope env, RequestKey reqKey)
        => !TryParseCmd<ModePayload>(env.PayloadJson, out var mp) ? InvalidPayloadJson(env, reqKey)
            : IsAnyRestartRequired() ? NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING")
            : mp.Mode is "AUTO" or "SEMI" or "MANUAL"
                ? CommitRuntimeMutation(env, reqKey, _languageCode, mp.Mode, _messages, $"mode={mp.Mode}")
                : NotCommitted(env, reqKey, "INVALID_OPERATING_MODE");

    private CommandResult ExecuteSetTestRole(CommandEnvelope env, RequestKey reqKey, UserRole role, long now)
    {
        if (!_allowTestRoleOverride) return NotCommitted(env, reqKey, IpcProtocolV1.AuthRoleForbiddenCode);
        if (!TryParseCmd<SetRolePayload>(env.PayloadJson, out var rp) || !Enum.IsDefined(rp.Role))
            return InvalidPayloadJson(env, reqKey);
        long nextRev = _snapshotRevision + 1;
        return ExecuteMasterCas(env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"role={rp.Role}",
            UtcNowIso(), null, () => Auth.OverrideRoleForTest(rp.Role, now));
    }

    private CommandResult ExecuteAcknowledgeMessage(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseCmd<AckMessagePayload>(env.PayloadJson, out var p)) return InvalidPayloadJson(env, reqKey);
        int idx = string.IsNullOrWhiteSpace(p.MessageId) ? -1
            : _messages.FindIndex(m => string.Equals(m.MessageId, p.MessageId, StringComparison.Ordinal));
        if (idx < 0) return NotCommitted(env, reqKey, "MESSAGE_NOT_FOUND");
        var nextMessages = _messages.ToList();
        nextMessages[idx] = nextMessages[idx] with { Acknowledged = true };
        return CommitRuntimeMutation(env, reqKey, _languageCode, _operatingMode, nextMessages, $"ack={p.MessageId}");
    }

    private CommandResult CommitRuntimeMutation(
        CommandEnvelope env, RequestKey reqKey, string lang, string mode,
        List<ActiveMessageDto> nextMessages, string detail)
    {
        long nextSnapRev = _snapshotRevision + 1;
        string rtJson = SerializeRuntimeState(
            nextSnapRev, lang, mode, _activePartId, _hasTransportFault, _lastCyclePhase, _lastCountedTelemetry, nextMessages);
        return ExecuteMasterCas(env, reqKey, CurrentAuthRole, nextSnapRev, rtJson, detail, UtcNowIso(), null, () =>
        {
            _languageCode = lang;
            _operatingMode = mode;
            if (!ReferenceEquals(nextMessages, _messages)) { _messages.Clear(); _messages.AddRange(nextMessages); }
        });
    }

    private CommandResult ExecuteMasterCas(
        CommandEnvelope env, RequestKey reqKey, UserRole role, long nextSnapRev, string rtJson,
        string detail, string utc, Action<SqliteConnection>? companion, Action applyState,
        IReadOnlyList<string>? diag = null)
    {
        var req = new CasMutationRequest(
            reqKey, env.Action, RuntimeKind, GlobalId, _snapshotRevision, rtJson, role, env.ActorSessionId, detail, utc);
        var cas = Store.ExecuteCasMutation(req, companion);
        if (cas.Outcome != CasMutationOutcome.Committed)
            return NotCommitted(env, reqKey, cas.ErrorCode ?? IpcProtocolV1.RevisionConflictCode);
        lock (_stateSync) { applyState(); _snapshotRevision = nextSnapRev; }
        return CommitAndCache(env, reqKey, nextSnapRev, diag);
    }

    private CommandResult CommitWithLog<T>(
        CommandEnvelope env, RequestKey reqKey, UserRole role, long nextSnap, string detail,
        string utc, PreparedBackupMutation<T> prep, string logCode, string logSrc, string logSummary)
    {
        var lg = Events.PrepareAppendDiagnosticLog(logCode, "INFO", logSrc, logSummary, utc, true);
        return ExecuteMasterCas(
            env, reqKey, role, nextSnap, CurrentRtJson(nextSnap), detail, utc,
            c => { prep.WriteCompanion(c); lg.WriteCompanion(c); },
            () => { prep.ApplyInMemory(); lg.ApplyInMemory(); },
            ["DATA:" + ToJson(prep.Entry)]);
    }

    private CommandResult InvalidPayloadJson(CommandEnvelope env, RequestKey reqKey)
        => ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, "INVALID_PAYLOAD_JSON");

    private CommandResult ReadCommittedWithData(CommandEnvelope env, RequestKey reqKey, string dataJson)
        => CacheCompleted(env.Token, new(
            new(env.Token, OperationOutcome.Committed, env.ExpectedRevision, _snapshotRevision, reqKey.RequestDigest),
            _snapshotRevision, CaptureSnapshotThreadSafe().Json, ["DATA:" + dataJson]));

    private CommandResult CommitAndCache(CommandEnvelope env, RequestKey reqKey, long rev, IReadOnlyList<string>? diag = null)
    {
        var (snapRev, snapJson) = CaptureSnapshotThreadSafe();
        return CacheCompleted(env.Token, new(
            new(env.Token, OperationOutcome.Committed, env.ExpectedRevision, rev, reqKey.RequestDigest),
            snapRev, snapJson, diag ?? []));
    }

    private CommandResult CacheCompleted(string token, CommandResult result)
    {
        if (!_completedResults.ContainsKey(token))
        {
            while (_completedResults.Count >= MaxCompletedEntries && _completedOrder.Count > 0)
                _completedResults.Remove(_completedOrder.Dequeue());
            _completedOrder.Enqueue(token);
        }
        return _completedResults[token] = result;
    }

    private CommandResult NotCommitted(CommandEnvelope env, RequestKey reqKey, params string[] codes)
    {
        var r = new OperationReceipt(env.Token, OperationOutcome.NotCommitted, env.ExpectedRevision, null, reqKey.RequestDigest);
        Journal.RecordTerminal(r);
        return WithCurrentSnap(r, codes);
    }

    private CommandResult WithCurrentSnap(OperationReceipt receipt, IReadOnlyList<string> errors)
    { var (rev, snap) = CaptureSnapshotThreadSafe(); return new(receipt, rev, snap, errors); }
    private CommandResult ErrorNoSnap(string token, long rev, string digest, string code)
        => new(new(token, OperationOutcome.Error, rev, null, digest), CurrentSnapshotRevision, null, [code]);
    private CommandResult ErrorWithSnap(string token, long rev, string digest, string code)
        => WithCurrentSnap(new(token, OperationOutcome.Error, rev, null, digest), [code]);
}
