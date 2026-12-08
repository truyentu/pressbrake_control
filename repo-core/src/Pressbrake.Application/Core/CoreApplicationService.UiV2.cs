using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private readonly UiV2CadCamService _uiV2 = new();

    private sealed record ImportStepCmdPayload(
        string? StepContent = null,
        string? RelativeFileName = null,
        TransferZoneKind Zone = TransferZoneKind.Usb,
        string FileName = "imported_part.step",
        double KFactor = 0.44,
        string MaterialId = "MAT-S235-3MM",
        string PunchId = "PUNCH-STD-86",
        string DieId = "DIE-V24-88",
        bool CommitPart = true,
        StepUnfoldResultDto? SidecarUnfold = null);

    private sealed record EvaluateSeqCmdPayload(string? PartId = null);

    private sealed record ReorderSeqCmdPayload(
        string PartId, string Operation, int StepA, int StepB = 0, int? StationNumber = null);

    private sealed record ConfigureStationsCmdPayload(
        string PartId, IReadOnlyList<ToolStationSegmentDto> Stations);

    private sealed record ViewportFocusCmdPayload(
        bool? GhostUpperTool = null, bool? CreaseHighlight = null, string? CameraPreset = null);

    public UiV2CadCamService UiV2CadCam => _uiV2;

    private CommandResult ExecuteUiV2Action(CommandEnvelope env, RequestKey reqKey, UserRole role) => env.Action switch
    {
        "ImportStepPart" => ExecuteImportStepPart(env, reqKey),
        "EvaluateBendSequence" => ExecuteEvaluateBendSequence(env, reqKey),
        "ReorderBendSequence" => ExecuteReorderBendSequence(env, reqKey),
        "ConfigureToolStations" => ExecuteConfigureToolStations(env, reqKey, role),
        "SetViewportFocus" => ExecuteSetViewportFocus(env, reqKey, role),
        "ComputeCamSequence" or "AutoSelectTooling" => ExecuteComputeCamSequence(env, reqKey),
        "GetToolingCatalog" => ExecuteGetToolingCatalog(env, reqKey),
        "ImportToolProfile" or "GetToolingCatalogBundle" or "UpsertToolDefinition" or "DeleteToolDefinition"
            or "ExportToolSegmentStl" or "EvaluateStepToolCandidates" or "AssignStepToolOverride" or "AddOrRemoveToolStation"
            => ExecuteToolingAction(env, reqKey, role),
        _ => ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, "UNKNOWN_COMMAND_ACTION"),
    };

    private CommandResult ExecuteImportStepPart(CommandEnvelope env, RequestKey reqKey)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<ImportStepCmdPayload>(env.PayloadJson, out var p)) return InvalidPayloadJson(env, reqKey);
        if (!_materials.TryGetValue(p.MaterialId, out var mat) ||
            !_punches.TryGetValue(p.PunchId, out var punch) ||
            !_dies.TryGetValue(p.DieId, out var die))
            return NotCommitted(env, reqKey, "LIBRARY_REFERENCE_NOT_FOUND");

        string? stepText = p.StepContent;
        string fileName = p.FileName;
        if (string.IsNullOrWhiteSpace(stepText) && !string.IsNullOrWhiteSpace(p.RelativeFileName))
        {
            string zoneRoot = p.Zone switch
            {
                TransferZoneKind.Local => TransferRoots.LocalRoot,
                TransferZoneKind.SmbLan2 => TransferRoots.SmbLan2Root,
                _ => TransferRoots.UsbRoot,
            };
            string safeName = Path.GetFileName(p.RelativeFileName);
            string full = Path.GetFullPath(Path.Combine(zoneRoot, safeName));
            if (!full.StartsWith(Path.GetFullPath(zoneRoot), StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
                return NotCommitted(env, reqKey, "STEP_FILE_NOT_FOUND");
            stepText = File.ReadAllText(full);
            fileName = safeName;
        }

        StepUnfoldResultDto unfolded;
        if (p.SidecarUnfold is { Ok: true, FoilTree: not null } sc)
        {
            var normPart = NormalizeSidecarPart(sc, mat.MaterialId, punch.PunchId, die.DieId);
            unfolded = sc with { GeneratedPart = normPart };
        }
        else
        {
            unfolded = _uiV2.UnfoldStep(stepText, fileName, p.KFactor, die.VOpeningMm, mat.MaterialId, punch.PunchId, die.DieId);
        }
        if (!unfolded.Ok || unfolded.GeneratedPart is null)
            return NotCommitted(env, reqKey, unfolded.ErrorCode ?? StepSheetMetalUnfolder.InvalidStepErrorCode);
        if (p.CommitPart && unfolded.FlatPattern2D is { HasSelfOverlap: true })
            return NotCommitted(env, reqKey, "ERR_FLAT_SELF_OVERLAP");
        if (!p.CommitPart)
            return ReadCommittedWithData(env, reqKey, ToJson(unfolded));

        var saveEnv = env with { Action = "SavePart", PayloadJson = ToJson(unfolded.GeneratedPart) };
        var saved = ExecuteSavePart(saveEnv, reqKey);
        if (saved.Receipt.Outcome != OperationOutcome.Committed) return saved;
        var savedPart = _parts[unfolded.GeneratedPart.PartId];
        if (unfolded.FoilTree is not null) _uiV2.SetFoilTree(savedPart.PartId, unfolded.FoilTree);
        var finalRes = unfolded with { GeneratedPart = savedPart };
        return CacheCompleted(env.Token, saved with { ValidationErrors = ["DATA:" + ToJson(finalRes)] });
    }

    private static string NormalizePartId(string? rawId)
    {
        if (string.IsNullOrWhiteSpace(rawId)) return "STEP-IMPORT";
        var clean = rawId.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').Take(28).ToArray();
        return clean.Length == 0 ? "STEP-IMPORT" : new string(clean);
    }

    private bool TryResolveUiV2Part(string? rawPartId, out PartProgramDto part)
    {
        if (!string.IsNullOrWhiteSpace(rawPartId))
        {
            if (_parts.TryGetValue(rawPartId, out part!)) return true;
            string norm = NormalizePartId(rawPartId);
            if (_parts.TryGetValue(norm, out part!)) return true;
        }
        if (!string.IsNullOrWhiteSpace(_activePartId) && _parts.TryGetValue(_activePartId, out part!))
            return true;
        part = null!;
        return false;
    }

    private static PartProgramDto NormalizeSidecarPart(
        StepUnfoldResultDto sc, string materialId, string punchId, string dieId)
    {
        string rawId = string.IsNullOrWhiteSpace(sc.GeneratedPart?.PartId) ? sc.PartName : sc.GeneratedPart!.PartId;
        string pid = NormalizePartId(rawId);
        var srcBends = sc.DetectedBends;
        var steps = srcBends.Count > 0
            ? srcBends.Select((b, idx) => new BendStepDto(
                idx + 1, Math.Clamp(b.BendAngleDeg, 15.0, 179.9), Math.Max(10.0, b.BendLengthMm),
                Math.Round(Math.Max(15.0, b.BendPositionMm * 0.45), 3), 0.0,
                Math.Round(Math.Max(10.0, b.BendLengthMm) * 0.2, 1),
                Math.Round(Math.Max(10.0, b.BendLengthMm) * 0.8, 1),
                35.0, 10.0, 200, 0.0, 0.0, null, null, 1,
                $"C={b.BendOrder};DIR={b.Direction};FLIP={(b.Direction == "DOWN" ? 1 : 0)};ST=1", null)).ToArray()
            : [new BendStepDto(1, 90.0, Math.Max(40.0, sc.FlatWidthMm), 40.0, 0.0, 20.0, 80.0, 35.0, 10.0, 200, 0.0, 0.0, null, null, 1, "C=1;DIR=UP;FLIP=0;ST=1", null)];
        return new PartProgramDto(
            pid, sc.PartName, 1, materialId, Math.Clamp(Math.Round(sc.ThicknessMm, 3), 0.2, 25.0),
            punchId, dieId, "VI", false, steps);
    }

    private CommandResult ExecuteEvaluateBendSequence(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseOptionalCmd(env.PayloadJson, new EvaluateSeqCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        if (!TryResolveUiV2Part(p.PartId, out var part))
            return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");
        var eval = _uiV2.Evaluate(part, _profile, _punches, _dies);
        return ReadCommittedWithData(env, reqKey, ToJson(eval));
    }

    private CommandResult ExecuteReorderBendSequence(CommandEnvelope env, RequestKey reqKey)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<ReorderSeqCmdPayload>(env.PayloadJson, out var p) ||
            string.IsNullOrWhiteSpace(p.PartId) || !TryResolveUiV2Part(p.PartId, out var part))
            return NotCommitted(env, reqKey, "PART_OR_BEND_NOT_FOUND");

        var mutated = _uiV2.MutateSequence(part, _profile, p.Operation, p.StepA, p.StepB, p.StationNumber);
        var saveRes = ExecuteSavePart(env with { Action = "SavePart", PayloadJson = ToJson(mutated) }, reqKey);
        if (saveRes.Receipt.Outcome != OperationOutcome.Committed) return saveRes;
        var eval = _uiV2.Evaluate(_parts[part.PartId], _profile, _punches, _dies);
        return CacheCompleted(env.Token, saveRes with { ValidationErrors = ["DATA:" + ToJson(eval)] });
    }

    private CommandResult ExecuteConfigureToolStations(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<ConfigureStationsCmdPayload>(env.PayloadJson, out var p) ||
            string.IsNullOrWhiteSpace(p.PartId) || !TryResolveUiV2Part(p.PartId, out var part) || p.Stations is not { Count: > 0 })
            return InvalidPayloadJson(env, reqKey);
        foreach (var st in p.Stations)
        {
            if (!_punches.ContainsKey(st.PunchId) && _uiV2.Catalog.FindById(st.PunchId) is { Kind: "PUNCH" } pc)
                _punches[pc.ToolId] = Pressbrake.Simulation.Geometry.Planning.ToolingCatalog.ToPunchSnapshot(pc);
            if (!_dies.ContainsKey(st.DieId) && _uiV2.Catalog.FindById(st.DieId) is { Kind: "DIE" } dc)
                _dies[dc.ToolId] = Pressbrake.Simulation.Geometry.Planning.ToolingCatalog.ToDieSnapshot(dc);
            if (!_punches.ContainsKey(st.PunchId) || !_dies.ContainsKey(st.DieId))
                return NotCommitted(env, reqKey, "LIBRARY_REFERENCE_NOT_FOUND");
        }
        long nextRev = _snapshotRevision + 1;
        BendSequenceEvaluationDto? eval = null;
        return ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"st={part.PartId}:{p.Stations.Count}", UtcNowIso(),
            null, () =>
            {
                _uiV2.SetStations(part.PartId, p.Stations);
                eval = _uiV2.Evaluate(part, _profile, _punches, _dies);
            }, ["DATA:" + ToJson(_uiV2.Evaluate(part, _profile, _punches, _dies))]) switch
        {
            var res when eval is not null && res.Receipt.Outcome == OperationOutcome.Committed =>
                CacheCompleted(env.Token, res with { ValidationErrors = ["DATA:" + ToJson(eval)] }),
            var res => res,
        };
    }

    private CommandResult ExecuteSetViewportFocus(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (!TryParseOptionalCmd(env.PayloadJson, new ViewportFocusCmdPayload(), out var p))
            return InvalidPayloadJson(env, reqKey);
        var focus = _uiV2.UpdateViewportFocus(p.GhostUpperTool, p.CreaseHighlight, p.CameraPreset);
        long nextRev = _snapshotRevision + 1;
        return ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"vp={focus.CameraPreset}", UtcNowIso(),
            null, static () => { }, ["DATA:" + ToJson(focus)]);
    }

    private IReadOnlyList<string> CheckStartCycleUiV2InterlocksNoLock()
    {
        if (_activePartId is null || !_parts.TryGetValue(_activePartId, out var part) || part.Bends.Count < 1) return [];
        var blocks = new List<string>(4);
        if (_uiV2.GetLatestPhysics(part.PartId, part.Revision) is { } phys)
        {
            if (phys.AnyDieBottomingInterlock) blocks.Add("DIE_BOTTOMING_INTERLOCK");
            if (phys.AnyPunchAngleCollision) blocks.Add("PUNCH_ANGLE_COLLISION");
            if (phys.AnyTonnageOverload) blocks.Add("TONNAGE_OVERLOAD_LOCK");
        }
        if (!_uiV2.Evaluate(part, _profile, _punches, _dies).AllStepsClear)
            blocks.Add("SEQUENCE_COLLISION_INTERLOCK");
        return blocks;
    }
}
