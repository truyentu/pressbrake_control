using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry.Planning;

namespace Pressbrake.Application;

/// <summary>
/// Live IPC handlers for Chặng B CAM Planning (<c>STEP-3D-U4 + CAM-U5</c>):
/// <c>ComputeCamSequence</c>, <c>AutoSelectTooling</c>, <c>GetToolingCatalog</c>, and <c>ImportToolProfile</c> (JSON/DXF).
/// </summary>
public sealed partial class CoreApplicationService
{
    private sealed record ComputeCamSeqCmdPayload(
        string? PartId = null,
        int TimeBudgetMs = 1800,
        bool CommitResult = true,
        IReadOnlyList<TolerancePruningEngine.CriticalToleranceSpec>? Tolerances = null,
        TolerancePruningEngine.ProcessErrorSpec? ProcessErrors = null);

    private sealed record ImportToolProfileCmdPayload(
        string Format = "JSON",
        string? JsonContent = null,
        string? DxfContent = null,
        string? StlBase64 = null,
        string? StlContent = null,
        string? ToolId = null,
        string? Name = null,
        string Vendor = "CUSTOM",
        string Kind = "PUNCH",
        double MaxLoadKnPerM = 600.0,
        double? DieOpeningVMm = null,
        bool HasHornEndSegments = true,
        double HornLengthMm = 100.0);

    private CommandResult ExecuteComputeCamSequence(CommandEnvelope env, RequestKey reqKey)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseOptionalCmd(env.PayloadJson, new ComputeCamSeqCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        if (!TryResolveUiV2Part(p.PartId, out var part))
            return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");
        var mat = _materials.TryGetValue(part.MaterialId, out var m) ? m : _materials.Values.First();

        var (plan, updatedPart) = _uiV2.ComputeOptimalPlan(
            part, _profile, mat, p.Tolerances, p.ProcessErrors, Math.Clamp(p.TimeBudgetMs, 200, 5000));

        // Ensure all catalog punches/dies selected by the CAM planner exist in Core's runtime tool dictionaries
        RegisterCatalogToolsIntoCoreNoLock(plan.Stations);

        if (!p.CommitResult || !plan.Ok || plan.Steps.Count == 0)
            return ReadCommittedWithData(env, reqKey, ToJson(plan));

        long stRev = ObjRev(PlannedStationsKind, updatedPart.PartId) + 1;
        string stJson = plan.Stations.Count > 0 ? ToJson(plan.Stations) : "", stUtc = UtcNowIso();
        var saveRes = ExecuteSavePart(
            env with { Action = "SavePart", PayloadJson = ToJson(updatedPart) }, reqKey,
            plan.Stations.Count > 0 ? conn => UpsertObject(conn, PlannedStationsKind, updatedPart.PartId, stRev, stJson, stUtc) : null);
        if (saveRes.Receipt.Outcome != OperationOutcome.Committed) return saveRes;
        if (TryResolveUiV2Part(updatedPart.PartId, out var committedPart))
        {
            try
            {
                _ = _uiV2.EvaluatePartPhysics(
                    committedPart, _profile, mat, _punches, _dies, ShopBdtStore, MachineSettings.GetBundle(), DefaultDemoLot);
            }
            catch (DomainException) { }
        }
        return CacheCompleted(env.Token, saveRes with { ValidationErrors = ["DATA:" + ToJson(plan)] });
    }

    private CommandResult ExecuteGetToolingCatalog(CommandEnvelope env, RequestKey reqKey)
    {
        var entries = ToolCatalogStore.ListTools();
        return ReadCommittedWithData(env, reqKey, ToJson(entries));
    }

    private void RegisterCatalogToolsIntoCoreNoLock(IReadOnlyList<PlannedStationDto> stations)
    {
        lock (_stateSync)
        {
            foreach (var st in stations)
            {
                if (!_punches.ContainsKey(st.PunchId) && _uiV2.Catalog.FindById(st.PunchId) is { Kind: "PUNCH" } pc)
                    _punches[st.PunchId] = ToolingCatalog.ToPunchSnapshot(pc) with { PunchId = st.PunchId };
                if (!_dies.ContainsKey(st.DieId) && _uiV2.Catalog.FindById(st.DieId) is { Kind: "DIE" } dc)
                    _dies[st.DieId] = ToolingCatalog.ToDieSnapshot(dc) with { DieId = st.DieId };
            }
        }
    }
}
