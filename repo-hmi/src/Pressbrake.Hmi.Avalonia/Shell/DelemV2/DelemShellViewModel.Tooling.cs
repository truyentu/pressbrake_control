using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Chặng D (<c>TOOLING-U7</c>) Industrial Tooling Catalog (28+ Amada/Wila tools + 3 Holders + 4 Die Risers),
/// SQLite CRUD + Wear Regrind Height + Binary <c>.STL</c> Export on <see cref="DelemShellViewModel"/>.
/// </summary>
public sealed partial class DelemShellViewModel
{
    public List<ToolHolderSpecDto> ToolHolders { get; } = [];
    public List<DieRiserSpecDto> DieRisers { get; } = [];
    public int SelectedDieIndex { get; set; }
    public string SelectedHolderId { get; set; } = "HOLDER-PROMECAM-H100";
    public string? SelectedRiserId { get; set; }
    public MultiSetupPlanDto? ActiveMultiSetupPlan { get; private set; }
    public int ActiveSetupFilter { get; set; }
    public StepToolCandidatesResultDto? ActiveToolCandidates { get; private set; }
    public string ToolPickerKind { get; private set; } = "PUNCH";
    public int? ToolPickerStationOverride { get; private set; }
    public string? ToolPickerPreviewToolId { get; set; }
    public string? PendingDeleteToolId { get; private set; }
    public string? ToolingBannerMessage { get; private set; }
    public bool ToolingBannerIsError { get; private set; }
    public ExportToolSegmentStlResultDto? LastStlExport { get; private set; }

    public IReadOnlyList<ToolCatalogEntryDto> CatalogPunches => ToolCatalog.Where(t => t.Kind == "PUNCH").ToArray();
    public IReadOnlyList<ToolCatalogEntryDto> CatalogDies => ToolCatalog.Where(t => t.Kind == "DIE").ToArray();

    public ToolCatalogEntryDto? FindCatalogTool(string? toolId)
    {
        if (string.IsNullOrWhiteSpace(toolId)) return null;
        string key = toolId.Trim();
        var hit = ToolCatalog.FirstOrDefault(t => string.Equals(t.ToolId, key, StringComparison.OrdinalIgnoreCase))
            ?? ToolCatalog.FirstOrDefault(t => string.Equals(t.Name, key, StringComparison.OrdinalIgnoreCase));
        if (hit is not null) return hit;
        return DelemToolingOfflineSeed.ResolveLegacyAlias(key) is { } alias
            ? ToolCatalog.FirstOrDefault(t => string.Equals(t.ToolId, alias, StringComparison.OrdinalIgnoreCase))
            : null;
    }
    public ToolHolderSpecDto? FindCatalogHolder(string? holderId)
        => string.IsNullOrWhiteSpace(holderId) ? null : ToolHolders.FirstOrDefault(h => string.Equals(h.HolderId, holderId.Trim(), StringComparison.OrdinalIgnoreCase));
    public DieRiserSpecDto? FindCatalogDieRiser(string? riserId)
        => string.IsNullOrWhiteSpace(riserId) ? null : DieRisers.FirstOrDefault(r => string.Equals(r.RiserId, riserId.Trim(), StringComparison.OrdinalIgnoreCase));

    private void InitializeToolingSubsystem()
    {
        ApplyToolingCatalogBundle(DelemToolingOfflineSeed.LoadDefault(), raiseEvent: false);
        FoilSim.AttachToolingResolvers(new ToolingVisualResolvers(
            FindCatalogTool, FindCatalogHolder, FindCatalogDieRiser, () => PlannedStations,
            () => SelectedHolderId, () => SelectedRiserId, () => ActiveSetupFilter));
    }

    public double ResolveActiveBedLengthMm()
        => ActiveMultiSetupPlan is { BedLengthMm: > 100.0 } mp ? mp.BedLengthMm
            : (_ipc?.LatestSnapshot?.Profile is { BedLengthMm: > 100.0 } prof ? prof.BedLengthMm : 2500.0);

    public void ApplyToolingCatalogBundle(ToolCatalogBundleDto bundle, bool raiseEvent = true)
    {
        ToolCatalog.Clear(); ToolCatalog.AddRange(bundle.Tools);
        ToolHolders.Clear(); ToolHolders.AddRange(bundle.Holders);
        DieRisers.Clear(); DieRisers.AddRange(bundle.DieRisers);
        Punches.Clear();
        foreach (var p in CatalogPunches)
            Punches.Add(new DelemPunchItem(p.ToolId, p.Shape.ToLowerInvariant(), $"{p.TipAngleDeg:F1}°",
                $"{p.WorkingHeightMm:F1}", $"{p.TipRadiusMm:F2}", $"{p.MaxLoadKnPerM:F0} kN/m",
                p.HasHornEndSegments ? "EU+Horn" : "EU-Std"));
        SelectedPunchIndex = Math.Clamp(SelectedPunchIndex, 0, Math.Max(0, Punches.Count - 1));
        SelectedDieIndex = Math.Clamp(SelectedDieIndex, 0, Math.Max(0, CatalogDies.Count - 1));
        if (ToolHolders.Count > 0 && FindCatalogHolder(SelectedHolderId) is null) SelectedHolderId = ToolHolders[0].HolderId;
        if (raiseEvent) { SyncFoilFrameToCurrentBend(); RaiseChanged(); }
    }

    public async Task RefreshToolingCatalogFromCoreAsync()
    {
        if (_ipc is not { IsConnected: true }) return;
        try
        {
            var res = await _ipc.SendCommandAsync("GetToolingCatalogBundle", "{}").ConfigureAwait(false);
            if (ExtractIpcDataJson(res) is { } json && JsonSerializer.Deserialize<ToolCatalogBundleDto>(json, ContractJson.DefaultOptions) is { Tools.Count: > 0 } bundle)
                PostToUi(() => ApplyToolingCatalogBundle(bundle));
        }
        catch { }
    }

    public async Task CreateNewToolViaCoreAsync(string kind)
    {
        int seq = ToolCatalog.Count + 1;
        while (FindCatalogTool(DelemToolingOfflineSeed.CreateNewTemplateTool(kind, seq).ToolId) is not null) seq++;
        var next = DelemToolingOfflineSeed.CreateNewTemplateTool(kind, seq);
        if (_ipc is { IsConnected: true })
        {
            try
            {
                var res = await _ipc.SendCommandAsync("UpsertToolDefinition", JsonSerializer.Serialize(next, ContractJson.DefaultOptions)).ConfigureAwait(false);
                if (res.Receipt.Outcome == OperationOutcome.Committed)
                {
                    await RefreshToolingCatalogFromCoreAsync().ConfigureAwait(false);
                    PostToUi(() => { SetToolingBanner($"✓ Đã tạo & lưu SQLite: {next.ToolId}", false); SelectToolInCatalog(next); });
                    return;
                }
                PostToUi(() => SetToolingBanner($"Lỗi tạo dao: {res.ValidationErrors.FirstOrDefault() ?? res.Receipt.Outcome.ToString()}", true));
                return;
            }
            catch (Exception ex) { PostToUi(() => SetToolingBanner(ex.Message, true)); return; }
        }
        ToolCatalog.Add(next);
        ApplyToolingCatalogBundle(new ToolCatalogBundleDto([.. ToolCatalog], [.. ToolHolders], [.. DieRisers]));
        SelectToolInCatalog(next);
        SetToolingBanner($"✓ Đã tạo {next.ToolId} (offline preview)", false);
    }

    public async Task UpdateToolMeasuredHeightViaCoreAsync(string toolId, double measuredHeightMm)
    {
        if (FindCatalogTool(toolId) is not { } cur) return;
        double clamped = Math.Clamp(Math.Round(measuredHeightMm, 3), 20.0, 350.0);
        var ext = (cur.Extended ?? ToolCatalogExtendedMetadataDto.CreateDefault(cur.WorkingHeightMm)) with { MeasuredHeightMm = clamped };
        var updated = cur with { Extended = ext };
        double deltaWear = Math.Round(ext.NominalHeightMm - clamped, 3);
        if (_ipc is { IsConnected: true })
        {
            try
            {
                var res = await _ipc.SendCommandAsync("UpsertToolDefinition", JsonSerializer.Serialize(updated, ContractJson.DefaultOptions)).ConfigureAwait(false);
                if (res.Receipt.Outcome == OperationOutcome.Committed)
                {
                    await RefreshToolingCatalogFromCoreAsync().ConfigureAwait(false);
                    await RefreshCncPhysicsFromCoreAsync().ConfigureAwait(false);
                    PostToUi(() => SetToolingBanner($"✓ Đã lưu H_meas={clamped:F2} mm (ΔH_wear={deltaWear:+0.00;-0.00} mm → tự bù Y)", false));
                    return;
                }
                PostToUi(() => SetToolingBanner($"Lỗi lưu H_meas: {res.ValidationErrors.FirstOrDefault() ?? res.Receipt.Outcome.ToString()}", true));
                return;
            }
            catch (Exception ex) { PostToUi(() => SetToolingBanner(ex.Message, true)); return; }
        }
        int idx = ToolCatalog.FindIndex(t => t.ToolId == cur.ToolId);
        if (idx >= 0) ToolCatalog[idx] = updated;
        SetToolingBanner($"✓ H_meas={clamped:F2} mm (ΔH={deltaWear:+0.00;-0.00} mm, offline)", false);
        RaiseChanged();
    }

    public void RequestDeleteTool(string toolId) { PendingDeleteToolId = toolId; RaiseChanged(); }
    public void CancelDeleteTool() { PendingDeleteToolId = null; RaiseChanged(); }

    public async Task ConfirmDeleteToolViaCoreAsync()
    {
        if (string.IsNullOrWhiteSpace(PendingDeleteToolId)) return;
        string id = PendingDeleteToolId!;
        PendingDeleteToolId = null;
        if (_ipc is { IsConnected: true })
        {
            try
            {
                var res = await _ipc.SendCommandAsync("DeleteToolDefinition", JsonSerializer.Serialize(new { toolId = id }, ContractJson.DefaultOptions)).ConfigureAwait(false);
                if (res.Receipt.Outcome == OperationOutcome.Committed)
                {
                    await RefreshToolingCatalogFromCoreAsync().ConfigureAwait(false);
                    PostToUi(() => SetToolingBanner($"✓ Đã xóa dao {id} khỏi SQLite", false));
                    return;
                }
                PostToUi(() => SetToolingBanner($"Không thể xóa {id}: {res.ValidationErrors.FirstOrDefault() ?? "REJECTED"}", true));
                return;
            }
            catch (Exception ex) { PostToUi(() => SetToolingBanner(ex.Message, true)); return; }
        }
        ToolCatalog.RemoveAll(t => t.ToolId == id);
        ApplyToolingCatalogBundle(new ToolCatalogBundleDto([.. ToolCatalog], [.. ToolHolders], [.. DieRisers]));
        SetToolingBanner($"✓ Đã xóa {id} (offline)", false);
    }

    public async Task<ExportToolSegmentStlResultDto?> ExportToolStlViaCoreAsync(string toolId, double lengthMm = 100.0, string hornSide = "NONE")
    {
        if (_ipc is { IsConnected: true })
        {
            try
            {
                string payload = JsonSerializer.Serialize(new { toolId, lengthMm, hornSide }, ContractJson.DefaultOptions);
                var res = await _ipc.SendCommandAsync("ExportToolSegmentStl", payload).ConfigureAwait(false);
                if (ExtractIpcDataJson(res) is { } json && JsonSerializer.Deserialize<ExportToolSegmentStlResultDto>(json, ContractJson.DefaultOptions) is { Ok: true } exp)
                {
                    PostToUi(() => { LastStlExport = exp; SetToolingBanner($"✓ STL: {Path.GetFileName(exp.OutputPath)} ({exp.TriangleCount} tris, Manifold={(exp.IsManifoldWatertight ? "OK" : "ERR")})", false); });
                    return exp;
                }
                PostToUi(() => SetToolingBanner($"Lỗi xuất STL: {res.ValidationErrors.FirstOrDefault() ?? "FAILED"}", true));
                return null;
            }
            catch (Exception ex) { PostToUi(() => SetToolingBanner(ex.Message, true)); return null; }
        }
        var off = new ExportToolSegmentStlResultDto(true, toolId, lengthMm, hornSide, 36, 2400.0, 240000.0, true, $"{toolId}_L{lengthMm:F0}.stl", DelemToolingOfflineSeed.BuildSamplePunchStlBase64());
        LastStlExport = off;
        SetToolingBanner($"✓ STL (offline): {off.OutputPath} ({off.TriangleCount} tris)", false);
        return off;
    }

    private void SelectToolInCatalog(ToolCatalogEntryDto e)
    {
        if (e.Kind == "DIE") SelectedDieIndex = Math.Max(0, CatalogDies.ToList().FindIndex(x => x.ToolId == e.ToolId));
        else SelectedPunchIndex = Math.Max(0, CatalogPunches.ToList().FindIndex(x => x.ToolId == e.ToolId));
        RaiseChanged();
    }

    internal void SyncActiveSetupFilterForPlan(MultiSetupPlanDto? next)
    {
        bool wasMulti = ActiveMultiSetupPlan is { RequiresMultiSetup: true };
        ActiveMultiSetupPlan = next;
        if (next is { RequiresMultiSetup: true })
        {
            if (!wasMulti || ActiveSetupFilter > next.TotalSetups)
                ActiveSetupFilter = 1;
        }
        else
        {
            ActiveSetupFilter = 0;
        }
    }

    internal void SyncActiveSetupFilterToCurrentBend()
    {
        if (PlannedStations.Count == 0 || Bends.Count == 0) return;
        bool multi = ActiveMultiSetupPlan is { RequiresMultiSetup: true }
            || PlannedStations.Select(s => s.SetupNumber).Distinct().Count() > 1;
        if (!multi) return;
        if (PlannedStations.FirstOrDefault(s => s.StationNumber == CurrentBend.Station) is { } st)
            ActiveSetupFilter = st.SetupNumber;
    }

    private void SetToolingBanner(string msg, bool isErr) { ToolingBannerMessage = msg; ToolingBannerIsError = isErr; RaiseChanged(); }
}
