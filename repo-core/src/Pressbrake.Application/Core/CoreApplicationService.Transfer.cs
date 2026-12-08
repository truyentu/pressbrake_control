using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private async Task<CommandResult> ExecuteTransferActionAsync(
        CommandEnvelope env, RequestKey reqKey, CancellationToken ct)
    {
        UserRole role = CurrentAuthRole;
        if (env.Action == "TransferListZone")
        {
            if (!TryParseCmd<TransferZonePayload>(env.PayloadJson, out var lz))
                return InvalidPayloadJson(env, reqKey);
            var lr = await FileTransfer.ListZoneFilesAsync(lz.Zone, role, ct).ConfigureAwait(false);
            return lr.Succeeded
                ? ReadCommittedWithData(env, reqKey, ToJson(lr.Value!))
                : NotCommitted(env, reqKey, lr.ErrorCode!);
        }

        if (env.Action == "TransferInspectPackage")
        {
            if (!TryParseCmd<TransferInspectCmdPayload>(env.PayloadJson, out var ip))
                return InvalidPayloadJson(env, reqKey);
            var ir = await FileTransfer.InspectPackageAsync(
                ip.Zone, ip.RelativeFileName, role, _profile.Kind, ct).ConfigureAwait(false);
            return ir.Succeeded
                ? ReadCommittedWithData(env, reqKey, ToJson(ir.Value!))
                : NotCommitted(env, reqKey, ir.ErrorCode!);
        }

        if (IsAnyRestartRequired())
            return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (Owners.GetDirtyOwners().Count > 0)
            return NotCommitted(env, reqKey, "DIRTY_OWNER_BLOCKED");
        if (!await CheckMachineStoppedFreshAsync(ct).ConfigureAwait(false))
            return NotCommitted(env, reqKey, IpcProtocolV1.MachineNotStoppedCode);

        return env.Action switch
        {
            "TransferExportPackage" => await ExecuteTransferExportAsync(env, reqKey, role, ct).ConfigureAwait(false),
            "TransferImportPackage" => await ExecuteTransferImportAsync(env, reqKey, role, ct).ConfigureAwait(false),
            _ => await ExecuteTransferImportDxfToolAsync(env, reqKey, role, ct).ConfigureAwait(false)
        };
    }

    private async Task<CommandResult> ExecuteTransferExportAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, CancellationToken ct)
    {
        if (!TryParseCmd<TransferExportCmdPayload>(env.PayloadJson, out var ep))
            return InvalidPayloadJson(env, reqKey);
        var expReq = new TransferExportRequest(
            ep.Zone, role, ep.PackageName, BuildTransferLibraryState(),
            ep.SelectedKeys, ep.IncludeDependenciesConsent, ep.Comment);
        var expRes = await FileTransfer.ExportPackageAsync(expReq, ct).ConfigureAwait(false);
        if (!expRes.Succeeded) return NotCommitted(env, reqKey, expRes.ErrorCode!);
        long expSnap = _snapshotRevision + 1;
        string expUtc = UtcNowIso();
        return ExecuteMasterCas(
            env, reqKey, role, expSnap, CurrentRtJson(expSnap),
            $"export={expRes.Value!.PackageId}", expUtc, null, static () => { },
            ["DATA:" + ToJson(expRes.Value)]);
    }

    private async Task<CommandResult> ExecuteTransferImportAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, CancellationToken ct)
    {
        if (!TryParseCmd<TransferImportCmdPayload>(env.PayloadJson, out var imp))
            return InvalidPayloadJson(env, reqKey);
        var impReq = new TransferImportRequest(
            imp.Zone, role, imp.RelativeFileName, BuildTransferLibraryState(),
            imp.SelectedKeys, imp.ConflictDecisions);
        var impRes = await FileTransfer.ImportPackageAsync(impReq, ct).ConfigureAwait(false);
        if (!impRes.Succeeded) return NotCommitted(env, reqKey, impRes.ErrorCode!);

        var nextLib = impRes.Value!.UpdatedLibrary;
        string? nextActive = _activePartId;
        long impSnap = _snapshotRevision + 1;
        long pinsRev = ObjRev(PartPinsKind, GlobalId) + 1;
        string impUtc = UtcNowIso();
        string pinsJson = ToJson(nextLib.PinnedPartRevisions ?? new Dictionary<string, PartDependencyPin>());
        string rtJson = SerializeRuntimeState(
            impSnap, _languageCode, _operatingMode, nextActive,
            _hasTransportFault, _lastCyclePhase, _lastCountedTelemetry, _messages);
        return ExecuteMasterCas(
            env, reqKey, role, impSnap, rtJson, $"import={impRes.Value.Manifest.PackageId}", impUtc,
            conn =>
            {
                foreach (var m in nextLib.Materials) UpsertObject(conn, MaterialKind, m.MaterialId, m.Revision, ToJson(m), impUtc);
                foreach (var pu in nextLib.Punches) UpsertObject(conn, PunchKind, pu.PunchId, pu.Revision, ToJson(pu), impUtc);
                foreach (var d in nextLib.Dies) UpsertObject(conn, DieKind, d.DieId, d.Revision, ToJson(d), impUtc);
                foreach (var pt in nextLib.Parts) UpsertObject(conn, PartKind, pt.PartId, pt.Revision, ToJson(pt), impUtc);
                UpsertObject(conn, PartPinsKind, GlobalId, pinsRev, pinsJson, impUtc);
            },
            () =>
            {
                foreach (var m in nextLib.Materials)
                    _materials[m.MaterialId] = new(
                        m.MaterialId, m.Name, m.Revision, m.NominalUtsMpa,
                        m.EModulusGpa, m.KFactor, m.IsCustom, !m.IsCustom, m.DatasetKind);
                foreach (var pu in nextLib.Punches)
                    _punches[pu.PunchId] = new(
                        pu.PunchId, pu.Name, pu.Revision, pu.HeightMm, pu.RadiusMm,
                        pu.AngleDeg, pu.MaxLoadTonPerMeter, pu.GeometryUsable, pu.Provenance);
                foreach (var d in nextLib.Dies)
                    _dies[d.DieId] = new(
                        d.DieId, d.Name, d.Revision, d.VOpeningMm, d.HeightMm, d.RadiusMm,
                        d.AngleDeg, d.MaxLoadTonPerMeter, d.GeometryUsable, d.Provenance);
                foreach (var pt in nextLib.Parts) _parts[pt.PartId] = pt;
                _pinnedPartRevisions.Clear();
                if (nextLib.PinnedPartRevisions is not null)
                    foreach (var kv in nextLib.PinnedPartRevisions) _pinnedPartRevisions[kv.Key] = kv.Value;
                _activePartId = nextActive;
                if (_activePartId is not null &&
                    _parts.TryGetValue(_activePartId, out var ap) &&
                    _punches.TryGetValue(ap.PunchId, out var apu) &&
                    _dies.TryGetValue(ap.DieId, out var adi))
                    _currentScene = BuildSceneForPart(ap, apu, adi, ++_renderSceneRevision);
                _machineReady =
                    _activePartId is not null &&
                    _parts.TryGetValue(_activePartId, out var rdyP) &&
                    !rdyP.ValidationRequired &&
                    !_hasTransportFault &&
                    !BackupRestore.SuppressAutoMachineReady &&
                    !ParametersQuit.DemoRestartRequired &&
                    !MachineSettings.RehomeNeeded;
            },
            ["DATA:" + ToJson(impRes.Value.Receipts)]);
    }

    private async Task<CommandResult> ExecuteTransferImportDxfToolAsync(
        CommandEnvelope env, RequestKey reqKey, UserRole role, CancellationToken ct)
    {
        if (!TryParseCmd<TransferImportDxfToolPayload>(env.PayloadJson, out var dxfP) ||
            string.IsNullOrWhiteSpace(dxfP.ToolKind))
            return InvalidPayloadJson(env, reqKey);
        var dxfRes = await FileTransfer.ImportDxfFromZoneAsync(
            dxfP.Zone, dxfP.RelativeFileName, role, ct).ConfigureAwait(false);
        if (!dxfRes.Succeeded) return NotCommitted(env, reqKey, dxfRes.ErrorCode!);
        try
        {
            string dxfUtc = UtcNowIso();
            long dxfSnap = _snapshotRevision + 1;
            if (string.Equals(dxfP.ToolKind, "PUNCH", StringComparison.OrdinalIgnoreCase))
            {
                var dto = DxfProfileImporter.CreateDraftPunch(
                    dxfP.ToolId, dxfP.Name, dxfRes.Value!, dxfP.RadiusMm, dxfP.AngleDeg);
                if (_punches.ContainsKey(dto.PunchId) ||
                    _punches.Values.Any(x => string.Equals(x.Name, dto.Name, StringComparison.OrdinalIgnoreCase)))
                    return NotCommitted(env, reqKey, "TOOL_ALREADY_EXISTS");
                var snap = new PunchSnapshot(
                    dto.PunchId, dto.Name, 1, dto.HeightMm, dto.RadiusMm,
                    dto.AngleDeg, dto.MaxLoadTonPerMeter, dto.GeometryUsable, dto.Provenance);
                return ExecuteMasterCas(
                    env, reqKey, role, dxfSnap, CurrentRtJson(dxfSnap), $"dxf-punch={dto.PunchId}", dxfUtc,
                    conn => UpsertObject(conn, PunchKind, dto.PunchId, 1, ToJson(dto), dxfUtc),
                    () => _punches[dto.PunchId] = snap, ["DATA:" + ToJson(dto)]);
            }
            if (string.Equals(dxfP.ToolKind, "DIE", StringComparison.OrdinalIgnoreCase))
            {
                var dto = DxfProfileImporter.CreateDraftDie(
                    dxfP.ToolId, dxfP.Name, dxfRes.Value!, dxfP.VOpeningMm, dxfP.RadiusMm, dxfP.AngleDeg);
                if (_dies.ContainsKey(dto.DieId) ||
                    _dies.Values.Any(x => string.Equals(x.Name, dto.Name, StringComparison.OrdinalIgnoreCase)))
                    return NotCommitted(env, reqKey, "TOOL_ALREADY_EXISTS");
                var snap = new DieSnapshot(
                    dto.DieId, dto.Name, 1, dto.VOpeningMm, dto.HeightMm, dto.RadiusMm,
                    dto.AngleDeg, dto.MaxLoadTonPerMeter, dto.GeometryUsable, dto.Provenance);
                return ExecuteMasterCas(
                    env, reqKey, role, dxfSnap, CurrentRtJson(dxfSnap), $"dxf-die={dto.DieId}", dxfUtc,
                    conn => UpsertObject(conn, DieKind, dto.DieId, 1, ToJson(dto), dxfUtc),
                    () => _dies[dto.DieId] = snap, ["DATA:" + ToJson(dto)]);
            }
            return NotCommitted(env, reqKey, "INVALID_DRAFT_TOOL");
        }
        catch (DomainException dex)
        {
            return NotCommitted(env, reqKey, dex.ErrorCode);
        }
    }
}
