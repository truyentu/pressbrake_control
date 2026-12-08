using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private async Task<CommandResult> ExecuteLibraryEditAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, CancellationToken ct)
    {
        if (role is not (UserRole.Setup or UserRole.Service))
            return NotCommitted(env, reqKey, IpcProtocolV1.AuthRoleForbiddenCode);
        if (Store.Context.IsReadOnlyFallback)
            return NotCommitted(env, reqKey, SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (Journal.GetPendingOperations().Count > 0) return NotCommitted(env, reqKey, "PENDING_OPERATION_BLOCKED");
        if (!await CheckMachineStoppedFreshAsync(ct).ConfigureAwait(false))
            return NotCommitted(env, reqKey, IpcProtocolV1.MachineNotStoppedCode);

        string utc = UtcNowIso();
        long nextSnap = _snapshotRevision + 1;
        try
        {
            return env.Action switch
            {
                "DeletePart" => ExecuteDeletePart(env, reqKey, role, nextSnap, utc),
                "SavePunch" => ExecuteSavePunch(env, reqKey, role, nextSnap, utc),
                "SaveDie" => ExecuteSaveDie(env, reqKey, role, nextSnap, utc),
                _ => ExecuteSaveMaterial(env, reqKey, role, nextSnap, utc)
            };
        }
        catch (DomainException dex)
        {
            string code = env.Action switch
            {
                "SavePunch" => "INVALID_PUNCH_PAYLOAD",
                "SaveDie" => "INVALID_DIE_PAYLOAD",
                "SaveMaterial" => "INVALID_MATERIAL_PAYLOAD",
                _ => dex.ErrorCode
            };
            return NotCommitted(env, reqKey, code);
        }
    }

    private CommandResult ExecuteDeletePart(
        CommandEnvelope env, RequestKey reqKey, UserRole role, long nextSnap, string utc)
    {
        if (!TryParseCmd<PartIdPayload>(env.PayloadJson, out var dp) || string.IsNullOrWhiteSpace(dp.PartId))
            return InvalidPayloadJson(env, reqKey);
        if (!_parts.ContainsKey(dp.PartId)) return NotCommitted(env, reqKey, "PART_NOT_FOUND");
        string? nextAct = string.Equals(_activePartId, dp.PartId, StringComparison.Ordinal)
            ? _parts.Keys.Where(k => k != dp.PartId).OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault()
            : _activePartId;
        var nextPins = new Dictionary<string, PartDependencyPin>(_pinnedPartRevisions, StringComparer.Ordinal);
        nextPins.Remove(dp.PartId);
        long pinsRev = ObjRev(PartPinsKind, GlobalId) + 1;
        string pinsJson = ToJson(nextPins);
        string rtJson = SerializeRuntimeState(
            nextSnap, _languageCode, _operatingMode, nextAct,
            _hasTransportFault, _lastCyclePhase, _lastCountedTelemetry, _messages);
        return ExecuteMasterCas(
            env, reqKey, role, nextSnap, rtJson, $"part-del={dp.PartId}", utc,
            conn =>
            {
                using var delCmd = conn.CreateCommand();
                delCmd.CommandText = "DELETE FROM objects WHERE object_kind = 'PART' AND object_id = $id;";
                delCmd.Parameters.AddWithValue("$id", dp.PartId);
                delCmd.ExecuteNonQuery();
                UpsertObject(conn, PartPinsKind, GlobalId, pinsRev, pinsJson, utc);
            },
            () =>
            {
                _parts.Remove(dp.PartId);
                _pinnedPartRevisions.Remove(dp.PartId);
                _activePartId = nextAct;
                RefreshActiveSceneNoLock();
                Owners.SetDirty(OwnerRegistry.PartOwner, false);
            });
    }

    private CommandResult ExecuteSavePunch(
        CommandEnvelope env, RequestKey reqKey, UserRole role, long nextSnap, string utc)
    {
        if (!TryParseCmd<PunchDto>(env.PayloadJson, out var pu)) return InvalidPayloadJson(env, reqKey);
        long rev = (_punches.TryGetValue(pu.PunchId, out var opu) ? opu.Revision : 0) + 1;
        string prov = string.IsNullOrWhiteSpace(pu.Provenance) ? "CUSTOM" : pu.Provenance;
        var snap = new PunchSnapshot(
            pu.PunchId, pu.Name, rev, pu.HeightMm, pu.RadiusMm,
            pu.AngleDeg, pu.MaxLoadTonPerMeter, pu.GeometryUsable, prov);
        var parts = InvalidatePartsWhere(p => p.PunchId == snap.PunchId);
        string dtoJson = ToJson(snap.ToDto());
        return ExecuteMasterCas(
            env, reqKey, role, nextSnap, CurrentRtJson(nextSnap), $"punch={snap.PunchId}", utc,
            conn =>
            {
                UpsertObject(conn, PunchKind, snap.PunchId, snap.Revision, dtoJson, utc);
                foreach (var up in parts) UpsertObject(conn, PartKind, up.PartId, up.Revision, ToJson(up), utc);
            },
            () =>
            {
                _punches[snap.PunchId] = snap;
                foreach (var up in parts) _parts[up.PartId] = up;
                RefreshActiveSceneNoLock();
                Owners.SetDirty(OwnerRegistry.PunchLibOwner, false);
            },
            ["DATA:" + dtoJson]);
    }

    private CommandResult ExecuteSaveDie(
        CommandEnvelope env, RequestKey reqKey, UserRole role, long nextSnap, string utc)
    {
        if (!TryParseCmd<DieDto>(env.PayloadJson, out var di)) return InvalidPayloadJson(env, reqKey);
        long rev = (_dies.TryGetValue(di.DieId, out var odi) ? odi.Revision : 0) + 1;
        string prov = string.IsNullOrWhiteSpace(di.Provenance) ? "CUSTOM" : di.Provenance;
        var snap = new DieSnapshot(
            di.DieId, di.Name, rev, di.VOpeningMm, di.HeightMm, di.RadiusMm,
            di.AngleDeg, di.MaxLoadTonPerMeter, di.GeometryUsable, prov);
        var parts = InvalidatePartsWhere(p => p.DieId == snap.DieId);
        string dtoJson = ToJson(snap.ToDto());
        return ExecuteMasterCas(
            env, reqKey, role, nextSnap, CurrentRtJson(nextSnap), $"die={snap.DieId}", utc,
            conn =>
            {
                UpsertObject(conn, DieKind, snap.DieId, snap.Revision, dtoJson, utc);
                foreach (var up in parts) UpsertObject(conn, PartKind, up.PartId, up.Revision, ToJson(up), utc);
            },
            () =>
            {
                _dies[snap.DieId] = snap;
                foreach (var up in parts) _parts[up.PartId] = up;
                RefreshActiveSceneNoLock();
                Owners.SetDirty(OwnerRegistry.DieLibOwner, false);
            },
            ["DATA:" + dtoJson]);
    }

    private CommandResult ExecuteSaveMaterial(
        CommandEnvelope env, RequestKey reqKey, UserRole role, long nextSnap, string utc)
    {
        if (!TryParseCmd<MaterialDto>(env.PayloadJson, out var mt)) return InvalidPayloadJson(env, reqKey);
        if (_materials.TryGetValue(mt.MaterialId, out var curMt) && curMt.IsSystemDefault)
            return NotCommitted(env, reqKey, "SYSTEM_MATERIAL_READONLY");
        string dsKind = string.IsNullOrWhiteSpace(mt.DatasetKind) ? "DEMO" : mt.DatasetKind;
        var snap = new MaterialSnapshot(
            mt.MaterialId, mt.Name, (curMt?.Revision ?? 0) + 1,
            mt.NominalUtsMpa, mt.EModulusGpa, mt.KFactor, true, false, dsKind);
        var parts = InvalidatePartsWhere(p => p.MaterialId == snap.MaterialId);
        string dtoJson = ToJson(snap.ToDto());
        return ExecuteMasterCas(
            env, reqKey, role, nextSnap, CurrentRtJson(nextSnap), $"mat={snap.MaterialId}", utc,
            conn =>
            {
                UpsertObject(conn, MaterialKind, snap.MaterialId, snap.Revision, dtoJson, utc);
                foreach (var up in parts) UpsertObject(conn, PartKind, up.PartId, up.Revision, ToJson(up), utc);
            },
            () =>
            {
                _materials[snap.MaterialId] = snap;
                foreach (var up in parts) _parts[up.PartId] = up;
                RefreshActiveSceneNoLock();
                Owners.SetDirty(OwnerRegistry.MaterialLibOwner, false);
            },
            ["DATA:" + dtoJson]);
    }

    private async Task<CommandResult> ExecuteSwitchProfileAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, CancellationToken ct)
    {
        if (role != UserRole.Service) return NotCommitted(env, reqKey, IpcProtocolV1.AuthRoleForbiddenCode);
        if (Store.Context.IsReadOnlyFallback)
            return NotCommitted(env, reqKey, SqliteDatabaseManager.ReadOnlyMigrationFallbackCode);
        if (!TryParseCmd<SwitchProfilePayload>(env.PayloadJson, out var p)) return InvalidPayloadJson(env, reqKey);
        if (p.TargetProfile is not ("Y" or "Y1Y2")) return NotCommitted(env, reqKey, "INVALID_MACHINE_PROFILE");
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (BackupRestore.SuppressAutoMachineReady || BackupRestore.RestoreStage == "PREPARED")
            return NotCommitted(env, reqKey, "RESTORE_VERIFICATION_PENDING");
        if (Owners.GetDirtyOwners().Count > 0) return NotCommitted(env, reqKey, "DIRTY_OWNER_BLOCKED");
        if (Journal.GetPendingOperations().Count > 0) return NotCommitted(env, reqKey, "PENDING_OPERATION_BLOCKED");
        if (!await CheckMachineStoppedFreshAsync(ct).ConfigureAwait(false))
            return NotCommitted(env, reqKey, IpcProtocolV1.MachineNotStoppedCode);

        var nextKind = p.TargetProfile == "Y" ? MachineProfileKind.SingleY : MachineProfileKind.DualY1Y2;
        if (nextKind == _profile.Kind) return NotCommitted(env, reqKey, "PROFILE_SWITCH_NO_OP");
        long nextSnap = _snapshotRevision + 1;
        string utc = UtcNowIso(), rtJson = CurrentRtJson(nextSnap);
        var msSync = MachineSettings.PrepareSyncFromProfileSwitch(nextKind, utc);
        if (!msSync.Succeeded) return NotCommitted(env, reqKey, msSync.ErrorCode!);
        var syncPrep = msSync.Value;
        var activeDrive = syncPrep?.Entry.StoredDrive ?? MachineSettings.GetBundle().StoredDrive;
        var nextProf = BuildProfileState(MachineId, nextKind, _profile.ProfileRevision + 1) with
            { ActiveAxes = MachineSettingsDiffBuilder.BuildActiveAxes(activeDrive) };
        var invParts = InvalidatePartsWhere(static _ => true);
        string profJson = ToJson(nextProf.ToDto());
        var swLog = Events.PrepareAppendDiagnosticLog(
            "PROFILE_SWITCHED", "INFO", "CORE",
            $"Switched machine profile to {p.TargetProfile} rev={nextProf.ProfileRevision}", utc, true);
        var casReq = new CasMutationRequest(
            reqKey, env.Action, RuntimeKind, GlobalId, _snapshotRevision, rtJson, role,
            env.ActorSessionId, $"profile={p.TargetProfile}:rev={nextProf.ProfileRevision}", utc);
        var cas = Store.ExecuteCasMutation(casReq, conn =>
        {
            UpsertObject(conn, MachineProfileObjKind, GlobalId, nextProf.ProfileRevision, profJson, utc);
            syncPrep?.WriteCompanion(conn);
            foreach (var up in invParts) UpsertObject(conn, PartKind, up.PartId, up.Revision, ToJson(up), utc);
            swLog.WriteCompanion(conn);
        });
        if (cas.Outcome != CasMutationOutcome.Committed)
            return NotCommitted(env, reqKey, cas.ErrorCode ?? IpcProtocolV1.RevisionConflictCode);

        (_transport as IProfileSwitchableTransport)?.SetActiveProfile(nextKind);
        BackupRestore.SetActiveProfile(nextKind);
        Events.SetActiveProfile(nextKind);
        TelemetryFrame? freshTel = null;
        try { freshTel = await _transport.ReadTelemetryAsync(ct).ConfigureAwait(false); } catch { }
        lock (_stateSync)
        {
            swLog.ApplyInMemory();
            syncPrep?.ApplyInMemory();
            _profile = nextProf;
            foreach (var up in invParts) _parts[up.PartId] = up;
            _currentScene = null;
            _machineReady = false;
            if (freshTel is not null) _latestTelemetry = freshTel;
            _snapshotRevision = nextSnap;
        }
        return CommitAndCache(env, reqKey, nextSnap, ["DATA:" + profJson]);
    }
}
