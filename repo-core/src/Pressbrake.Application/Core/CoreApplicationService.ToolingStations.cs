using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry.Planning;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private CommandResult ExecuteEvaluateStepToolCandidates(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseOptionalCmd(env.PayloadJson, new EvalStepToolCandCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        if (!TryResolveUiV2Part(p.PartId, out var part))
            return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");
        var mat = _materials.TryGetValue(part.MaterialId, out var m) ? m : _materials.Values.First();
        var res = _uiV2.EvaluateStepToolCandidates(part, p.StepNumber, p.Kind, _profile, mat, ToolCatalogStore.ListTools(), p.StationNumber);
        return ReadCommittedWithData(env, reqKey, ToJson(res));
    }

    private CommandResult ExecuteAssignStepToolOverride(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<AssignStepToolCmdPayload>(env.PayloadJson, out var p)) return InvalidPayloadJson(env, reqKey);
        if (!TryResolveUiV2Part(p.PartId, out var part)) return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");

        var (stations, multiSetup, updatedPart) = _uiV2.AssignStepToolOverride(
            part, _profile, p.StepNumber, p.PunchId, p.DieId, p.PunchFlipped, p.HolderId, p.RiserId, p.StationNumber, commitStations: false);
        var nextPart = updatedPart with { Revision = part.Revision + 1 };
        var mat = _materials.TryGetValue(nextPart.MaterialId, out var m) ? m : _materials.Values.First();
        string utc = UtcNowIso(), partJson = ToJson(nextPart), stationsJson = ToJson(stations);
        long nextRev = _snapshotRevision + 1, stRev = ObjRev(PlannedStationsKind, nextPart.PartId) + 1;

        StationToolingUpdateResultDto? outDto = null;
        var res = ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"tool_override={nextPart.PartId}:S{p.StepNumber}", utc,
            conn =>
            {
                UpsertObject(conn, PartKind, nextPart.PartId, nextPart.Revision, partJson, utc);
                UpsertObject(conn, PlannedStationsKind, nextPart.PartId, stRev, stationsJson, utc);
            },
            () =>
            {
                RegisterCatalogToolsIntoCoreNoLock(stations);
                _uiV2.SetPlannedStations(nextPart.PartId, stations);
                _parts[nextPart.PartId] = nextPart;
                _uiV2.InvalidatePhysicsCache(nextPart.PartId);
                RefreshActiveSceneNoLock();
                var eval = _uiV2.Evaluate(nextPart, _profile, _punches, _dies);
                PartPhysicsSummaryDto? phys = null;
                try { phys = _uiV2.EvaluatePartPhysics(nextPart, _profile, mat, _punches, _dies, ShopBdtStore, MachineSettings.GetBundle(), DefaultDemoLot); }
                catch (DomainException) { }
                outDto = new StationToolingUpdateResultDto(true, nextPart.PartId, stations, multiSetup, eval, phys);
            });
        return res.Receipt.Outcome == OperationOutcome.Committed && outDto is not null
            ? CacheCompleted(env.Token, res with { ValidationErrors = ["DATA:" + ToJson(outDto)] }) : res;
    }

    private CommandResult ExecuteAddOrRemoveToolStation(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<AddRemoveStationCmdPayload>(env.PayloadJson, out var p)) return InvalidPayloadJson(env, reqKey);
        if (!TryResolveUiV2Part(p.PartId, out var part)) return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");

        var (stations, multiSetup, updatedPart) = _uiV2.AddOrRemoveToolStation(
            part, _profile, p.Operation, p.StationNumber, p.PunchId, p.DieId, p.LengthMm, p.FlippedOrientation, p.HolderId, p.RiserId, commitStations: false);
        bool partChanged = !string.Equals(updatedPart.PunchId, part.PunchId, StringComparison.Ordinal)
            || !string.Equals(updatedPart.DieId, part.DieId, StringComparison.Ordinal);
        var nextPart = partChanged ? updatedPart with { Revision = part.Revision + 1 } : part;
        var mat = _materials.TryGetValue(nextPart.MaterialId, out var m) ? m : _materials.Values.First();
        string utc = UtcNowIso(), stationsJson = ToJson(stations), partJson = partChanged ? ToJson(nextPart) : "";
        long nextRev = _snapshotRevision + 1, stRev = ObjRev(PlannedStationsKind, nextPart.PartId) + 1;

        StationToolingUpdateResultDto? outDto = null;
        var res = ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"station_{p.Operation}={nextPart.PartId}:{stations.Count}", utc,
            conn =>
            {
                UpsertObject(conn, PlannedStationsKind, nextPart.PartId, stRev, stationsJson, utc);
                if (partChanged) UpsertObject(conn, PartKind, nextPart.PartId, nextPart.Revision, partJson, utc);
            },
            () =>
            {
                RegisterCatalogToolsIntoCoreNoLock(stations);
                _uiV2.SetPlannedStations(nextPart.PartId, stations);
                if (partChanged) _parts[nextPart.PartId] = nextPart;
                _uiV2.InvalidatePhysicsCache(nextPart.PartId);
                RefreshActiveSceneNoLock();
                var eval = _uiV2.Evaluate(nextPart, _profile, _punches, _dies);
                PartPhysicsSummaryDto? phys = null;
                try { phys = _uiV2.EvaluatePartPhysics(nextPart, _profile, mat, _punches, _dies, ShopBdtStore, MachineSettings.GetBundle(), DefaultDemoLot); }
                catch (DomainException) { }
                outDto = new StationToolingUpdateResultDto(true, nextPart.PartId, stations, multiSetup, eval, phys);
            });
        return res.Receipt.Outcome == OperationOutcome.Committed && outDto is not null
            ? CacheCompleted(env.Token, res with { ValidationErrors = ["DATA:" + ToJson(outDto)] }) : res;
    }

    private void SyncToolEntryIntoLegacyDictNoLock(ToolCatalogEntryDto e)
    {
        if (e.Kind == "PUNCH") _punches[e.ToolId] = ToolingCatalog.ToPunchSnapshot(e);
        else if (e.Kind == "DIE") _dies[e.ToolId] = ToolingCatalog.ToDieSnapshot(e);
    }

    private void EnsureCatalogToolsRegisteredForPartNoLock(string? punchId, string? dieId)
    {
        if (!string.IsNullOrWhiteSpace(punchId) && !_punches.ContainsKey(punchId)
            && _uiV2.Catalog.FindById(punchId) is { Kind: "PUNCH" } p)
            _punches[punchId] = ToolingCatalog.ToPunchSnapshot(p) with { PunchId = punchId };
        if (!string.IsNullOrWhiteSpace(dieId) && !_dies.ContainsKey(dieId)
            && _uiV2.Catalog.FindById(dieId) is { Kind: "DIE" } d)
            _dies[dieId] = ToolingCatalog.ToDieSnapshot(d) with { DieId = dieId };
    }
}
