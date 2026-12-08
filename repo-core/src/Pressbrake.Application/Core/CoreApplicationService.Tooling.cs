using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry;
using Pressbrake.Simulation.Geometry.Planning;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

/// <summary>
/// Chặng D (<c>TOOLING-U7</c>) persistent SQLite tool catalog + 2D→3D/STL + interactive Tool Picker &amp;
/// Multi-Setup IPC handlers on <see cref="CoreApplicationService"/>.
/// </summary>
public sealed partial class CoreApplicationService
{
    public SqliteToolCatalogStore ToolCatalogStore { get; private set; } = null!;

    private void InitializeToolingCatalog()
    {
        ToolCatalogStore = new SqliteToolCatalogStore(Store);
        _uiV2.Catalog.SyncFromBundle(ToolCatalogStore.GetBundle(), preserveLegacyAliases: true);
    }

    private CommandResult ExecuteToolingAction(CommandEnvelope env, RequestKey reqKey, UserRole role) => env.Action switch
    {
        "GetToolingCatalogBundle" => ReadCommittedWithData(env, reqKey, ToJson(ToolCatalogStore.GetBundle())),
        "UpsertToolDefinition" => ExecuteUpsertToolDefinition(env, reqKey, role),
        "DeleteToolDefinition" => ExecuteDeleteToolDefinition(env, reqKey, role),
        "ImportToolProfile" => ExecuteImportToolProfileV2(env, reqKey, role),
        "ExportToolSegmentStl" => ExecuteExportToolSegmentStl(env, reqKey),
        "EvaluateStepToolCandidates" => ExecuteEvaluateStepToolCandidates(env, reqKey),
        "AssignStepToolOverride" => ExecuteAssignStepToolOverride(env, reqKey, role),
        "AddOrRemoveToolStation" => ExecuteAddOrRemoveToolStation(env, reqKey, role),
        _ => ErrorWithSnap(env.Token, env.ExpectedRevision, reqKey.RequestDigest, "UNKNOWN_COMMAND_ACTION"),
    };

    private CommandResult ExecuteUpsertToolDefinition(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<ToolCatalogEntryDto>(env.PayloadJson, out var entry)
            || string.IsNullOrWhiteSpace(entry.ToolId) || string.IsNullOrWhiteSpace(entry.Name))
            return InvalidPayloadJson(env, reqKey);

        if (entry.ProfileContour2D.Count >= 3)
        {
            try
            {
                var ccw = ToolGeometryExtruder.NormalizeCcwAndValidate(entry.ProfileContour2D, out _);
                entry = entry with { ProfileContour2D = ccw };
            }
            catch (Exception) { return NotCommitted(env, reqKey, "INVALID_TOOL_CONTOUR"); }
        }

        string utc = UtcNowIso();
        long nextRev = _snapshotRevision + 1;
        var res = ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"tool_upsert={entry.ToolId}", utc,
            ToolCatalogStore.CreateUpsertCompanionWriter(entry, utc),
            () =>
            {
                _uiV2.Catalog.Upsert(entry);
                SyncToolEntryIntoLegacyDictNoLock(entry);
                _uiV2.RefreshPlannedStationsFromCatalog();
            });
        if (res.Receipt.Outcome != OperationOutcome.Committed) return res;
        var outDto = new ToolMutationResultDto(true, "UPSERT", entry.ToolId, ToolCatalogStore.ListTools().Count, entry);
        return CacheCompleted(env.Token, res with { ValidationErrors = ["DATA:" + ToJson(outDto)] });
    }

    private CommandResult ExecuteDeleteToolDefinition(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<DeleteToolCmdPayload>(env.PayloadJson, out var p) || string.IsNullOrWhiteSpace(p.ToolId))
            return InvalidPayloadJson(env, reqKey);

        string id = p.ToolId.Trim();
        var target = ToolCatalogStore.FindTool(id);
        if (target is null) return NotCommitted(env, reqKey, "TOOL_NOT_FOUND");
        string canonId = target.ToolId;
        if (ToolCatalogStore.ListTools(target.Kind).Count <= 1)
            return NotCommitted(env, reqKey, "CANNOT_DELETE_LAST_TOOL");
        if (_parts.Values.Any(pt => string.Equals(pt.PunchId, canonId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(pt.DieId, canonId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(pt.PunchId, id, StringComparison.OrdinalIgnoreCase)
                || string.Equals(pt.DieId, id, StringComparison.OrdinalIgnoreCase))
            || _uiV2.IsToolInUseByAnyStation(canonId))
            return NotCommitted(env, reqKey, "TOOL_IN_USE_BY_PART");

        long nextRev = _snapshotRevision + 1;
        var res = ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"tool_delete={canonId}", UtcNowIso(),
            ToolCatalogStore.CreateDeleteCompanionWriter(canonId),
            () =>
            {
                _uiV2.Catalog.Remove(canonId);
                _punches.Remove(canonId);
                _dies.Remove(canonId);
                _uiV2.InvalidatePhysicsCache();
            });
        if (res.Receipt.Outcome != OperationOutcome.Committed) return res;
        var outDto = new ToolMutationResultDto(true, "DELETE", canonId, ToolCatalogStore.ListTools().Count);
        return CacheCompleted(env.Token, res with { ValidationErrors = ["DATA:" + ToJson(outDto)] });
    }

    private CommandResult ExecuteImportToolProfileV2(CommandEnvelope env, RequestKey reqKey, UserRole role)
    {
        if (IsAnyRestartRequired()) return NotCommitted(env, reqKey, "RESTART_REQUIRED_PENDING");
        if (!TryParseCmd<ImportToolProfileCmdPayload>(env.PayloadJson, out var p))
            return InvalidPayloadJson(env, reqKey);

        string fmt = (p.Format ?? "JSON").Trim().ToUpperInvariant();
        ToolCatalogEntryDto[] imported;
        if (fmt == "DXF")
        {
            if (string.IsNullOrWhiteSpace(p.DxfContent) || string.IsNullOrWhiteSpace(p.ToolId) || string.IsNullOrWhiteSpace(p.Name))
                return NotCommitted(env, reqKey, "INVALID_DXF_TOOL_PAYLOAD");
            var parsed = DxfProfileImporter.Parse(p.DxfContent);
            if (!parsed.Succeeded || parsed.Profile is null)
                return NotCommitted(env, reqKey, parsed.ErrorCode ?? "DXF_MALFORMED_SYNTAX");
            var built = ToolDxfAndStlImporter.BuildToolEntryFromContour(
                parsed.Profile.ContourMm, p.ToolId, p.Name, p.Kind, p.Vendor,
                p.MaxLoadKnPerM, p.DieOpeningVMm, p.HasHornEndSegments, p.HornLengthMm);
            if (!built.Succeeded || built.Entry is null)
                return NotCommitted(env, reqKey, built.ErrorCode ?? "INVALID_DXF_TOOL_CONTOUR");
            imported = [built.Entry];
        }
        else if (fmt == "STL")
        {
            if (string.IsNullOrWhiteSpace(p.ToolId) || string.IsNullOrWhiteSpace(p.Name))
                return NotCommitted(env, reqKey, "INVALID_STL_TOOL_PAYLOAD");
            byte[] rawBytes;
            try
            {
                rawBytes = !string.IsNullOrWhiteSpace(p.StlBase64)
                    ? Convert.FromBase64String(p.StlBase64)
                    : (!string.IsNullOrWhiteSpace(p.StlContent) ? System.Text.Encoding.UTF8.GetBytes(p.StlContent) : []);
            }
            catch { return NotCommitted(env, reqKey, "STL_INVALID_BASE64"); }
            var built = ToolDxfAndStlImporter.ImportFromStl(
                rawBytes, p.ToolId, p.Name, p.Kind, p.Vendor, p.MaxLoadKnPerM, p.DieOpeningVMm, p.HasHornEndSegments, p.HornLengthMm);
            if (!built.Succeeded || built.Entry is null)
                return NotCommitted(env, reqKey, built.ErrorCode ?? "STL_MALFORMED_OR_EMPTY");
            imported = [built.Entry];
        }
        else
        {
            if (string.IsNullOrWhiteSpace(p.JsonContent)) return NotCommitted(env, reqKey, "EMPTY_TOOL_JSON");
            try
            {
                var parsedEntries = ToolingCatalog.ParseEntriesFromJson(p.JsonContent);
                if (parsedEntries.Count <= 0) return NotCommitted(env, reqKey, "EMPTY_TOOL_JSON");
                var validated = new List<ToolCatalogEntryDto>(parsedEntries.Count);
                foreach (var e in parsedEntries)
                {
                    if (string.IsNullOrWhiteSpace(e.ToolId) || string.IsNullOrWhiteSpace(e.Name))
                        return NotCommitted(env, reqKey, "INVALID_TOOL_CATALOG_JSON");
                    if (e.ProfileContour2D.Count >= 3)
                    {
                        try { validated.Add(e with { ProfileContour2D = ToolGeometryExtruder.NormalizeCcwAndValidate(e.ProfileContour2D, out _) }); }
                        catch { return NotCommitted(env, reqKey, "INVALID_TOOL_CONTOUR"); }
                    }
                    else validated.Add(e);
                }
                imported = [.. validated];
            }
            catch { return NotCommitted(env, reqKey, "INVALID_TOOL_CATALOG_JSON"); }
        }

        string utc = UtcNowIso();
        long nextRev = _snapshotRevision + 1;
        return ExecuteMasterCas(
            env, reqKey, role, nextRev, CurrentRtJson(nextRev), $"tool_import={fmt}:{imported.Length}", utc,
            conn => { foreach (var e in imported) ToolCatalogStore.CreateUpsertCompanionWriter(e, utc)(conn); },
            () =>
            {
                foreach (var e in imported) { _uiV2.Catalog.Upsert(e); SyncToolEntryIntoLegacyDictNoLock(e); }
                _uiV2.RefreshPlannedStationsFromCatalog();
            },
            ["DATA:" + ToJson(imported)]);
    }

    private CommandResult ExecuteExportToolSegmentStl(CommandEnvelope env, RequestKey reqKey)
    {
        if (!TryParseCmd<ExportToolStlCmdPayload>(env.PayloadJson, out var p) || string.IsNullOrWhiteSpace(p.ToolId))
            return InvalidPayloadJson(env, reqKey);
        var entry = ToolCatalogStore.FindTool(p.ToolId) ?? _uiV2.Catalog.FindById(p.ToolId);
        if (entry is null || entry.ProfileContour2D.Count < 3)
            return NotCommitted(env, reqKey, "TOOL_CONTOUR_NOT_FOUND");

        double len = Math.Clamp(p.LengthMm, 10.0, 4000.0);
        string hornSide = string.IsNullOrWhiteSpace(p.HornSide) ? "NONE" : p.HornSide.Trim().ToUpperInvariant();
        double earH = entry.Extended?.HornEarHeightMm ?? 36.0;
        double relW = entry.Extended?.HornReliefWidthMm ?? 28.0;
        var mesh = ToolGeometryExtruder.ExtrudeSegment(entry.ProfileContour2D, 0.0, len, hornSide, earH, relW);
        byte[] stl = ToolGeometryExtruder.WriteBinaryStl(mesh.Triangles, $"Pressbrake {entry.ToolId} L={len:F0}mm {hornSide}");

        string outDir = Path.Combine(TransferRoots.LocalRoot, "tools-stl");
        Directory.CreateDirectory(outDir);
        string safeId = string.Concat(entry.ToolId.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
        string fname = string.IsNullOrWhiteSpace(p.FileName) ? $"{safeId}_L{len:F0}_{hornSide}.stl" : Path.GetFileName(p.FileName);
        if (!fname.EndsWith(".stl", StringComparison.OrdinalIgnoreCase)) fname += ".stl";
        string fullPath = Path.Combine(outDir, fname);
        File.WriteAllBytes(fullPath, stl);

        var dto = new ExportToolSegmentStlResultDto(
            true, entry.ToolId, len, hornSide, mesh.Triangles.Count,
            Math.Round(mesh.Area2DMm2, 3), Math.Round(mesh.SignedVolumeMm3, 3),
            mesh.IsManifoldWatertight, fullPath, Convert.ToBase64String(stl));
        return ReadCommittedWithData(env, reqKey, ToJson(dto));
    }
}
