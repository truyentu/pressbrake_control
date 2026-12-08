using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private void ReloadOrSeedInitialState()
    {
        InitializeToolingCatalog();
        var defMat = new MaterialSnapshot(
            "MAT-S235-3MM", "S235JR 3mm DEMO", 1, 420.0, 210.0, 0.44, false, true, "DEMO");
        var defPunch = new PunchSnapshot(
            "PUNCH-STD-86", "Standard Punch 86 DEMO", 1, 120.0, 1.0, 86.0, 50.0, true, "DEMO");
        var defDie = new DieSnapshot(
            "DIE-V24-88", "Standard Die V24 88 DEMO", 1, 24.0, 60.0, 2.0, 88.0, 80.0, true, "DEMO");
        _materials[defMat.MaterialId] = defMat;
        _punches[defPunch.PunchId] = defPunch;
        _dies[defDie.DieId] = defDie;

        var rtRow = Store.GetObject(RuntimeKind, GlobalId);
        if (rtRow is null && Store.ListObjects(PartKind).Count == 0 && Store.ListObjects(MaterialKind).Count == 0)
        {
            (_transport as IProfileSwitchableTransport)?.SetActiveProfile(_profile.Kind);
            string utc = UtcNowIso();
            string rtJson = SerializeRuntimeState(
                1, _languageCode, _operatingMode, null, false, _lastCyclePhase, null, []);
            var seedReq = new CasMutationRequest(
                RequestKey.Create("sys:seed:catalog:v1", MasterScope, "SeedCatalog", rtJson),
                "SeedCatalog", RuntimeKind, GlobalId, 0, rtJson,
                UserRole.Service, "system-boot", "seed-demo-catalog", utc);
            Store.ExecuteCasMutation(seedReq, conn =>
            {
                UpsertObject(conn, MaterialKind, defMat.MaterialId, 1, ToJson(defMat.ToDto()), utc);
                UpsertObject(conn, PunchKind, defPunch.PunchId, 1, ToJson(defPunch.ToDto()), utc);
                UpsertObject(conn, DieKind, defDie.DieId, 1, ToJson(defDie.ToDto()), utc);
                UpsertObject(
                    conn, MachineProfileObjKind, GlobalId, _profile.ProfileRevision, ToJson(_profile.ToDto()), utc);
            });
            _snapshotRevision = 1;
            return;
        }

        long maxRev = 1;
        if (Store.GetObject(MachineProfileObjKind, GlobalId) is { } profRow)
        {
            maxRev = Math.Max(maxRev, profRow.Revision);
            _profile = FromProfileDto(FromJson<MachineProfileDto>(profRow.PayloadJson));
        }
        (_transport as IProfileSwitchableTransport)?.SetActiveProfile(_profile.Kind);
        BackupRestore.SetActiveProfile(_profile.Kind);
        Events.SetActiveProfile(_profile.Kind);
        MachineSettings.SyncSeedTopologyIfUnpersisted(_profile.Kind);

        LoadKind<MaterialDto>(MaterialKind, ref maxRev, (_, d) => _materials[d.MaterialId] = new(
            d.MaterialId, d.Name, d.Revision, d.NominalUtsMpa, d.EModulusGpa, d.KFactor, d.IsCustom, !d.IsCustom, d.DatasetKind));
        LoadKind<PunchDto>(PunchKind, ref maxRev, (_, d) => _punches[d.PunchId] = new(
            d.PunchId, d.Name, d.Revision, d.HeightMm, d.RadiusMm, d.AngleDeg, d.MaxLoadTonPerMeter, d.GeometryUsable, d.Provenance));
        LoadKind<DieDto>(DieKind, ref maxRev, (_, d) => _dies[d.DieId] = new(
            d.DieId, d.Name, d.Revision, d.VOpeningMm, d.HeightMm, d.RadiusMm, d.AngleDeg, d.MaxLoadTonPerMeter, d.GeometryUsable, d.Provenance));
        LoadKind<PartProgramDto>(PartKind, ref maxRev, (r, p) => _parts[p.PartId] = p with { Revision = r.Revision });
        foreach (var pt in _parts.Values) EnsureCatalogToolsRegisteredForPartNoLock(pt.PunchId, pt.DieId);
        LoadKind<PlannedStationDto[]>(PlannedStationsKind, ref maxRev, (r, sts) =>
        {
            if (sts is { Length: > 0 }) { _uiV2.SetPlannedStations(r.ObjectId, sts); RegisterCatalogToolsIntoCoreNoLock(sts); }
        });
        _uiV2.RefreshPlannedStationsFromCatalog();

        if (Store.GetObject(PartPinsKind, GlobalId) is { } pinRow)
        {
            maxRev = Math.Max(maxRev, pinRow.Revision);
            foreach (var kv in FromJson<Dictionary<string, PartDependencyPin>>(pinRow.PayloadJson))
                _pinnedPartRevisions[kv.Key] = kv.Value;
        }
        foreach (var obs in FlywheelStore.ListObservations(limit: 100_000))
            _consumedObservationIds.Add(obs.ObservationId);

        if (rtRow is not null)
        {
            var rt = FromJson<PersistedRuntimeState>(rtRow.PayloadJson);
            maxRev = Math.Max(maxRev, Math.Max(rtRow.Revision, rt.SnapshotRevision));
            _languageCode = rt.LanguageCode;
            _operatingMode = rt.OperatingMode;
            _activePartId = rt.ActivePartId;
            _hasTransportFault = rt.HasTransportFault;
            _lastCyclePhase = string.IsNullOrWhiteSpace(rt.LastCyclePhase) ? "Idle" : rt.LastCyclePhase;
            _lastCountedTelemetry = rt.LastCountedBoot is { } lb && rt.LastCountedSeq is { } ls ? (lb, ls) : null;
            _messages.AddRange(rt.Messages);
            _messageSeq = _messages.Count;
        }

        string bootUtc = UtcNowIso();
        var bootActivation = Store.Context.IsReadOnlyFallback
            ? null : BackupRestore.TryPrepareBootActivation(CurrentBootId, bootUtc);
        if (bootActivation is { } act)
        {
            _languageCode = act.Config.Preferences.LanguageCode;
            _operatingMode = act.Config.Preferences.OperatingMode;
            foreach (var pk in _parts.Keys.ToArray())
                _parts[pk] = _parts[pk] with { ValidationRequired = true };
        }

        _activePartId ??= _parts.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault();
        if (_activePartId is not null &&
            _parts.TryGetValue(_activePartId, out var apPart) &&
            _punches.TryGetValue(apPart.PunchId, out var ap) &&
            _dies.TryGetValue(apPart.DieId, out var ad))
        {
            _currentScene = apPart.ValidationRequired
                ? null : BuildSceneForPart(apPart, ap, ad, ++_renderSceneRevision);
            _machineReady = !apPart.ValidationRequired && !_hasTransportFault && bootActivation is null &&
                !BackupRestore.SuppressAutoMachineReady && !ParametersQuit.DemoRestartRequired && !MachineSettings.RehomeNeeded;
        }

        long prevRtRev = rtRow?.Revision ?? 0L;
        long bootSnapRev = Math.Max(maxRev, prevRtRev) + 1;
        if (!Store.Context.IsReadOnlyFallback)
        {
            string bootRtJson = SerializeRuntimeState(
                prevRtRev + 1, _languageCode, _operatingMode, _activePartId,
                _hasTransportFault, _lastCyclePhase, _lastCountedTelemetry, _messages);
            var bootReq = new CasMutationRequest(
                RequestKey.Create($"sys:boot:{CurrentBootId}", MasterScope, "BootRestore", bootRtJson),
                "BootRestore", RuntimeKind, GlobalId, prevRtRev, bootRtJson,
                UserRole.Service, "system-boot", "boot-restore", bootUtc);
            var bootCas = Store.ExecuteCasMutation(bootReq, bootActivation?.WriteBootCompanion);
            if (bootCas.Outcome == CasMutationOutcome.Committed)
            {
                bootSnapRev = bootCas.CurrentRevision;
                bootActivation?.ApplyInMemory();
            }
        }
        _snapshotRevision = bootSnapRev;
    }

    private (long Revision, string Json) CaptureSnapshotThreadSafe()
    {
        long now = _monoClockMs();
        var authSnap = Auth.CaptureSession(now);
        var statsSnap = Events.CaptureStatistics();
        var pqSnap = ParametersQuit.BuildStateDto(
            BackupRestore.IsRestartRequired, Owners.GetDirtyOwners(), MachineSettings.GetSummary());
        lock (_stateSync)
        {
            var snap = new FullStateSnapshotDto(
                MachineId, _snapshotRevision, CurrentBootId, _profile.ToDto(), authSnap,
                _languageCode, _operatingMode, _machineReady, _activePartId,
                _parts.Values.OrderBy(x => x.PartId, StringComparer.Ordinal).ToArray(),
                _punches.Values.OrderBy(x => x.PunchId, StringComparer.Ordinal).Select(x => x.ToDto()).ToArray(),
                _dies.Values.OrderBy(x => x.DieId, StringComparer.Ordinal).Select(x => x.ToDto()).ToArray(),
                _materials.Values.OrderBy(x => x.MaterialId, StringComparer.Ordinal).Select(x => x.ToDto()).ToArray(),
                _messages.ToArray(), _currentScene, _latestTelemetry, statsSnap, pqSnap);
            return (_snapshotRevision, ToJson(snap));
        }
    }

    private ConfigBackupPayload BuildActiveConfigNoLock()
        => new(
            new(MachineId, ProfileCode(), ConfigBackupRestoreService.ControllerKindToken, "mm", _profile.ProfileRevision),
            new(ConfigBackupRestoreService.CalibrationDatasetToken, 1),
            new(_languageCode, _operatingMode, 0));

    private TransferLibraryState BuildTransferLibraryState()
    {
        lock (_stateSync)
            return new(
                _profile.Kind,
                _parts.Values.OrderBy(x => x.PartId, StringComparer.Ordinal).ToArray(),
                _punches.Values.OrderBy(x => x.PunchId, StringComparer.Ordinal).Select(x => x.ToDto()).ToArray(),
                _dies.Values.OrderBy(x => x.DieId, StringComparer.Ordinal).Select(x => x.ToDto()).ToArray(),
                _materials.Values.OrderBy(x => x.MaterialId, StringComparer.Ordinal).Select(x => x.ToDto()).ToArray(),
                _activePartId, true,
                new Dictionary<string, PartDependencyPin>(_pinnedPartRevisions, StringComparer.Ordinal));
    }

    private string CurrentRtJson(long nextSnapRev)
        => SerializeRuntimeState(
            nextSnapRev, _languageCode, _operatingMode, _activePartId,
            _hasTransportFault, _lastCyclePhase, _lastCountedTelemetry, _messages);

    private void LoadKind<TDto>(string kind, ref long maxRev, Action<StoredObjectRecord, TDto> apply)
    {
        foreach (var r in Store.ListObjects(kind))
        {
            maxRev = Math.Max(maxRev, r.Revision);
            apply(r, FromJson<TDto>(r.PayloadJson));
        }
    }

    private long ObjRev(string kind, string id) => Store.GetObject(kind, id)?.Revision ?? 0L;
    private string ProfileCode() => _profile.Kind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
    private bool IsAnyRestartRequired() => BackupRestore.IsRestartRequired || ParametersQuit.DemoRestartRequired;

    private PartProgramDto[] InvalidatePartsWhere(Func<PartProgramDto, bool> pred)
        => _parts.Values.Where(pred).Select(p => p with
        {
            Revision = p.Revision + 1,
            ValidationRequired = true,
            Bends = p.Bends.Select(b => b with
            {
                AngleCorrectionDeg = 0.0, DepthCorrectionMm = 0.0,
                Y1IndepCorrMm = null, Y2IndepCorrMm = null, Calculation = null
            }).ToArray()
        }).ToArray();

    private void RefreshActiveSceneNoLock()
    {
        if (_activePartId is not null && _parts.TryGetValue(_activePartId, out var ap) && !ap.ValidationRequired &&
            _punches.TryGetValue(ap.PunchId, out var pu) && _dies.TryGetValue(ap.DieId, out var di))
        {
            _currentScene = BuildSceneForPart(ap, pu, di, ++_renderSceneRevision);
            _machineReady = !_hasTransportFault && !BackupRestore.SuppressAutoMachineReady &&
                !ParametersQuit.DemoRestartRequired && !MachineSettings.RehomeNeeded;
        }
        else { _currentScene = null; _machineReady = false; }
    }
}
