using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Chặng D (<c>TOOLING-U7</c>) Interactive Green/Yellow/Red <c>Tool Picker</c>, Live Station Add/Remove/Swap,
/// Holder &amp; Die Riser Assignment, and Multi-Setup (<c>Setup 1 / Setup 2</c>) IPC handlers.
/// </summary>
public sealed partial class DelemShellViewModel
{
    public async Task OpenToolPickerAsync(string kind, int? stationNumberOverride = null)
    {
        ToolPickerKind = string.Equals(kind, "DIE", StringComparison.OrdinalIgnoreCase) ? "DIE" : "PUNCH";
        ToolPickerStationOverride = stationNumberOverride;
        ActiveModal = "tool_picker";
        int stepNum = Math.Clamp(SelectedBendIndex + 1, 1, Math.Max(1, Bends.Count));
        string curId = ResolveActiveStepToolId(ToolPickerKind, stationNumberOverride);
        double refShut = ActiveCamPlan?.CommonShutHeightMm ?? 180.0;
        ActiveToolCandidates = DelemToolingOfflineSeed.BuildOfflineCandidatePreview(
            ResolveCorePartId(), stepNum, ToolPickerKind, ToolCatalog, DieRisers, curId, refShut, CurrentBend.AngleDeg, CurrentBend.HasCollision);
        ToolPickerPreviewToolId = ActiveToolCandidates.TopSuggestions.FirstOrDefault()?.ToolId ?? curId;
        RaiseChanged();

        if (_ipc is not { IsConnected: true }) return;
        try
        {
            await EnsureCurrentPartRegisteredInCoreAsync().ConfigureAwait(false);
            string payload = JsonSerializer.Serialize(new { partId = ResolveCorePartId(), stepNumber = stepNum, kind = ToolPickerKind, stationNumber = stationNumberOverride }, ContractJson.DefaultOptions);
            var res = await _ipc.SendCommandAsync("EvaluateStepToolCandidates", payload).ConfigureAwait(false);
            if (ExtractIpcDataJson(res) is { } json && JsonSerializer.Deserialize<StepToolCandidatesResultDto>(json, ContractJson.DefaultOptions) is { } live)
                PostToUi(() => { ActiveToolCandidates = live; ToolPickerPreviewToolId = live.TopSuggestions.FirstOrDefault()?.ToolId ?? curId; RaiseChanged(); });
        }
        catch { }
    }

    public async Task ApplyToolPickerCandidateAsync(ToolCandidateScoreDto cand)
    {
        int stepNum = Math.Clamp(SelectedBendIndex + 1, 1, Math.Max(1, Bends.Count));
        bool isDie = string.Equals(cand.Kind, "DIE", StringComparison.OrdinalIgnoreCase);
        int stNum = ToolPickerStationOverride ?? CurrentBend.Station;
        var curSt = PlannedStations.FirstOrDefault(s => s.StationNumber == stNum);
        string? effHolder = curSt is not null ? (curSt.HolderId ?? "") : null;
        string effRiser = cand.SuggestedRiserId is not null ? cand.SuggestedRiserId : (curSt is not null ? (curSt.RiserId ?? "") : "");
        ActiveModal = null;
        if (_ipc is { IsConnected: true })
        {
            try
            {
                await EnsureCurrentPartRegisteredInCoreAsync().ConfigureAwait(false);
                string payload = JsonSerializer.Serialize(new
                {
                    partId = ResolveCorePartId(), stepNumber = stepNum,
                    punchId = isDie ? null : cand.ToolId, dieId = isDie ? cand.ToolId : null,
                    punchFlipped = isDie ? (bool?)null : cand.RecommendedFlip,
                    holderId = effHolder, riserId = effRiser, stationNumber = stNum,
                }, ContractJson.DefaultOptions);
                var res = await _ipc.SendCommandAsync("AssignStepToolOverride", payload).ConfigureAwait(false);
                if (ExtractIpcDataJson(res) is { } json && JsonSerializer.Deserialize<StationToolingUpdateResultDto>(json, ContractJson.DefaultOptions) is { Ok: true } upd)
                {
                    PostToUi(() => ApplyStationToolingUpdate(upd, $"✓ Đã đổi {(isDie ? "Cối" : "Chày")} bước {stepNum} → {cand.ToolId}"));
                    return;
                }
                PostToUi(() => SetToolingBanner($"Lỗi đổi dao bước {stepNum}: {res.ValidationErrors.FirstOrDefault() ?? res.Receipt.Outcome.ToString()}", true));
                return;
            }
            catch (Exception ex) { PostToUi(() => SetToolingBanner(ex.Message, true)); return; }
        }
        ApplyOfflineToolSwap(cand, isDie);
    }

    public Task AddToolStationViaCoreAsync() => MutateToolStationViaCoreAsync("ADD");
    public Task RemoveSelectedToolStationViaCoreAsync() => MutateToolStationViaCoreAsync("REMOVE");

    public async Task CycleSelectedStationHolderAsync()
    {
        if (ToolHolders.Count == 0) return;
        int stNum = ResolveSelectedStationNumber();
        var curSt = PlannedStations.FirstOrDefault(s => s.StationNumber == stNum);
        string? curId = curSt is not null ? curSt.HolderId : (string.IsNullOrWhiteSpace(SelectedHolderId) ? null : SelectedHolderId);
        int cur = string.IsNullOrWhiteSpace(curId) ? -1 : ToolHolders.FindIndex(h => string.Equals(h.HolderId, curId, StringComparison.OrdinalIgnoreCase));
        string? nextHolder = cur + 1 < ToolHolders.Count ? ToolHolders[cur + 1].HolderId : null;
        SelectedHolderId = nextHolder ?? "";
        await ApplyHolderOrRiserToSelectedStationAsync(stNum, nextHolder, curSt is not null ? curSt.RiserId : SelectedRiserId).ConfigureAwait(false);
    }

    public async Task CycleSelectedStationRiserAsync()
    {
        int stNum = ResolveSelectedStationNumber();
        var curSt = PlannedStations.FirstOrDefault(s => s.StationNumber == stNum);
        string? curId = curSt is not null ? curSt.RiserId : SelectedRiserId;
        int cur = string.IsNullOrWhiteSpace(curId) ? -1 : DieRisers.FindIndex(r => string.Equals(r.RiserId, curId, StringComparison.OrdinalIgnoreCase));
        string? nextRiser = cur + 1 < DieRisers.Count ? DieRisers[cur + 1].RiserId : null;
        SelectedRiserId = nextRiser;
        await ApplyHolderOrRiserToSelectedStationAsync(stNum, curSt is not null ? curSt.HolderId : (string.IsNullOrWhiteSpace(SelectedHolderId) ? null : SelectedHolderId), nextRiser).ConfigureAwait(false);
    }

    private async Task ApplyHolderOrRiserToSelectedStationAsync(int stNum, string? holderId, string? riserId)
    {
        if (_ipc is { IsConnected: true })
        {
            try
            {
                await EnsureCurrentPartRegisteredInCoreAsync().ConfigureAwait(false);
                string payload = JsonSerializer.Serialize(new
                {
                    partId = ResolveCorePartId(), stepNumber = Math.Clamp(SelectedBendIndex + 1, 1, Math.Max(1, Bends.Count)),
                    holderId = holderId ?? "", riserId = riserId ?? "", stationNumber = stNum,
                }, ContractJson.DefaultOptions);
                var res = await _ipc.SendCommandAsync("AssignStepToolOverride", payload).ConfigureAwait(false);
                if (ExtractIpcDataJson(res) is { } json && JsonSerializer.Deserialize<StationToolingUpdateResultDto>(json, ContractJson.DefaultOptions) is { Ok: true } upd)
                { PostToUi(() => ApplyStationToolingUpdate(upd, $"✓ S{stNum}: Holder={holderId ?? "NONE"}, Riser={riserId ?? "NONE"}")); return; }
                PostToUi(() => SetToolingBanner($"Lỗi gán Holder/Riser: {res.ValidationErrors.FirstOrDefault() ?? res.Receipt.Outcome.ToString()}", true));
                return;
            }
            catch (Exception ex) { PostToUi(() => SetToolingBanner(ex.Message, true)); return; }
        }
        int pIdx = PlannedStations.FindIndex(s => s.StationNumber == stNum);
        if (pIdx >= 0)
        {
            double rH = FindCatalogDieRiser(riserId)?.HeightMm ?? 0.0;
            PlannedStations[pIdx] = PlannedStations[pIdx] with { HolderId = holderId, RiserId = riserId, RiserHeightMm = rH };
            FoilSim.SetPlannedStations(PlannedStations);
            RebuildStationRowsFromPlanned();
        }
        SyncFoilFrameToCurrentBend();
        RaiseChanged();
    }

    public async Task UpdateSelectedStationFlipViaCoreAsync(int stationNum, bool flipped)
    {
        if (_ipc is not { IsConnected: true }) return;
        try
        {
            await EnsureCurrentPartRegisteredInCoreAsync().ConfigureAwait(false);
            string payload = JsonSerializer.Serialize(new
            {
                partId = ResolveCorePartId(), operation = "UPDATE", stationNumber = stationNum, flippedOrientation = flipped,
            }, ContractJson.DefaultOptions);
            var res = await _ipc.SendCommandAsync("AddOrRemoveToolStation", payload).ConfigureAwait(false);
            if (ExtractIpcDataJson(res) is { } json && JsonSerializer.Deserialize<StationToolingUpdateResultDto>(json, ContractJson.DefaultOptions) is { Ok: true } upd)
                PostToUi(() => ApplyStationToolingUpdate(upd, $"✓ Đã đảo chiều chày S{stationNum} ({(flipped ? "reversed" : "normal")})"));
        }
        catch { }
    }

    private async Task MutateToolStationViaCoreAsync(string op)
    {
        int stNum = ResolveSelectedStationNumber();
        var refSt = PlannedStations.FirstOrDefault();
        string defPunch = refSt?.PunchId ?? FindCatalogTool("AMADA-AFH-GOOSE86-H120")?.ToolId ?? CatalogPunches.FirstOrDefault()?.ToolId ?? "AMADA-AFH-GOOSE86-H120";
        string defDie = refSt?.DieId ?? FindCatalogTool("AMADA-DIE-V16-85-H60")?.ToolId ?? CatalogDies.FirstOrDefault()?.ToolId ?? "AMADA-DIE-V16-85-H60";
        string? addHolder = refSt is not null ? refSt.HolderId : null;
        string? addRiser = refSt is not null ? refSt.RiserId : SelectedRiserId;
        if (_ipc is { IsConnected: true })
        {
            try
            {
                await EnsureCurrentPartRegisteredInCoreAsync().ConfigureAwait(false);
                string payload = JsonSerializer.Serialize(new
                {
                    partId = ResolveCorePartId(), operation = op, stationNumber = stNum,
                    punchId = defPunch, dieId = defDie, lengthMm = 350.0,
                    holderId = addHolder, riserId = addRiser,
                }, ContractJson.DefaultOptions);
                var res = await _ipc.SendCommandAsync("AddOrRemoveToolStation", payload).ConfigureAwait(false);
                if (ExtractIpcDataJson(res) is { } json && JsonSerializer.Deserialize<StationToolingUpdateResultDto>(json, ContractJson.DefaultOptions) is { Ok: true } upd)
                { PostToUi(() => ApplyStationToolingUpdate(upd, $"✓ Trạm dao ({op}): tổng {upd.PlannedStations.Count} trạm · {upd.MultiSetupPlan.TotalSetups} Setup")); return; }
                PostToUi(() => SetToolingBanner($"Lỗi trạm dao ({op}): {res.ValidationErrors.FirstOrDefault() ?? res.Receipt.Outcome.ToString()}", true));
                return;
            }
            catch (Exception ex) { PostToUi(() => SetToolingBanner(ex.Message, true)); return; }
        }
        if (op == "ADD")
        {
            double bedLen = ResolveActiveBedLengthMm();
            int nextNum = (PlannedStations.Count > 0 ? PlannedStations.Max(s => s.StationNumber) : Stations.Max(s => s.Station)) + 1;
            double zStart = Math.Min(bedLen - 350.0, PlannedStations.Count > 0 ? PlannedStations.Max(s => s.ZStartMm + s.LengthMm) + 60.0 : 120.0);
            var p = FindCatalogTool(defPunch) ?? CatalogPunches.FirstOrDefault();
            var d = FindCatalogTool(defDie) ?? CatalogDies.FirstOrDefault();
            double pH = p?.WorkingHeightMm ?? 120, dH = d?.WorkingHeightMm ?? 60;
            double hH = FindCatalogHolder(addHolder)?.HeightMm ?? 0, rH = FindCatalogDieRiser(addRiser)?.HeightMm ?? 0;
            PlannedStations.Add(new($"ST-{nextNum}", nextNum, p?.ToolId ?? defPunch, d?.ToolId ?? defDie,
                p?.Name ?? "Gooseneck H120", d?.Name ?? "V16 H60", p?.Shape ?? "GOOSENECK", Math.Max(0.0, zStart), Math.Max(0.0, zStart) + 175.0, 350.0, 20, 20, false, 0,
                pH, dH, pH + hH + dH + rH, 120, 450, p?.HasHornEndSegments ?? true, p?.HasHornEndSegments ?? true, p?.CFeatures ?? [], [new("STD", 350, Math.Max(0.0, zStart), false)],
                addHolder, addRiser, rH, 1));
            RebuildStationRowsFromPlanned();
        }
        else if (PlannedStations.Count > 1) { PlannedStations.RemoveAll(s => s.StationNumber == stNum); RebuildStationRowsFromPlanned(); }
        RecomputeOfflineMultiSetup(); RebuildStationRowsFromPlanned(); FoilSim.SetPlannedStations(PlannedStations); SyncFoilFrameToCurrentBend(); RaiseChanged();
    }

    public void ApplyStationToolingUpdate(StationToolingUpdateResultDto upd, string banner)
    {
        PlannedStations.Clear(); PlannedStations.AddRange(upd.PlannedStations);
        SyncActiveSetupFilterForPlan(upd.MultiSetupPlan);
        FoilSim.SetPlannedStations(PlannedStations);
        RebuildStationRowsFromPlanned();
        ApplyCoreSequenceEvaluation(upd.Evaluation);
        if (PlannedStations.Count > 0)
        {
            int fallbackSt = PlannedStations[0].StationNumber;
            foreach (var b in Bends)
            {
                var ps = PlannedStations.FirstOrDefault(s => s.StationNumber == b.Station) ?? PlannedStations[0];
                if (b.Station != ps.StationNumber) b.Station = fallbackSt;
                b.PunchLabel = ps.PunchName; b.DieLabel = ps.DieName; b.PosMm = ps.ZCenterMm;
            }
        }
        if (upd.Physics is { } ph) ApplyPartPhysicsSummary(ph);
        SetToolingBanner(banner, false);
        SyncFoilFrameToCurrentBend();
        RaiseChanged();
    }

    private void ApplyOfflineToolSwap(ToolCandidateScoreDto cand, bool isDie)
    {
        int stNum = ToolPickerStationOverride ?? CurrentBend.Station;
        var tool = FindCatalogTool(cand.ToolId);
        if (isDie) CurrentBend.DieLabel = cand.ToolName; else CurrentBend.PunchLabel = cand.ToolName;
        int pIdx = PlannedStations.FindIndex(s => s.StationNumber == stNum);
        if (pIdx >= 0 && tool is not null)
        {
            string? nextRiser = cand.SuggestedRiserId is null ? PlannedStations[pIdx].RiserId : (cand.SuggestedRiserId.Length == 0 ? null : cand.SuggestedRiserId);
            PlannedStations[pIdx] = isDie
                ? PlannedStations[pIdx] with { DieId = tool.ToolId, DieName = tool.Name, DieHeightMm = tool.WorkingHeightMm, RiserId = nextRiser, RiserHeightMm = cand.SuggestedRiserHeightMm }
                : PlannedStations[pIdx] with { PunchId = tool.ToolId, PunchName = tool.Name, PunchShape = tool.Shape, WorkingHeightMm = tool.WorkingHeightMm, FlippedOrientation = cand.RecommendedFlip, CFeatures = tool.CFeatures, RiserId = nextRiser, RiserHeightMm = cand.SuggestedRiserHeightMm };
        }
        FoilSim.SetPlannedStations(PlannedStations);
        if (PlannedStations.Count > 0) RebuildStationRowsFromPlanned();
        RecalculateSequenceCollisionsAndAxes();
        SetToolingBanner($"✓ Đổi {(isDie ? "Cối" : "Chày")}: {cand.ToolId} (offline)", false);
        RaiseChanged();
    }

    private void RebuildStationRowsFromPlanned()
    {
        Stations.Clear();
        foreach (var st in PlannedStations)
        {
            var pCat = FindCatalogTool(st.PunchId); var dCat = FindCatalogTool(st.DieId);
            string orient = st.FlippedOrientation ? "reversed" : "normal";
            string heel = (st.HasLeftHorn, st.HasRightHorn) switch { (true, true) => "both (L+R Horn)", (true, false) => "left Horn", (false, true) => "right Horn", _ => "none" };
            Stations.Add(new(st.StationNumber, "Punch", st.PunchName, st.LengthMm, st.ZCenterMm, orient, heel, st.WorkingHeightMm, pCat?.TipAngleDeg ?? (st.PunchShape == "ACUTE" ? 30.0 : 86.0), pCat?.TipRadiusMm ?? 1.0));
            Stations.Add(new(st.StationNumber, "Die", st.DieName, st.LengthMm, st.ZCenterMm, "normal", st.RiserId ?? "—", st.DieHeightMm + st.RiserHeightMm, dCat?.TipAngleDeg ?? 85.0, dCat?.TipRadiusMm ?? 2.0));
        }
        SelectedToolRow = Math.Clamp(SelectedToolRow, 0, Math.Max(0, Stations.Count - 1));
    }

    private void RecomputeOfflineMultiSetup() =>
        SyncActiveSetupFilterForPlan(DelemToolingOfflineSeed.PartitionOfflineStations(PlannedStations, ResolveActiveBedLengthMm(), Bends));

    private int ResolveSelectedStationNumber() => !ToolSegmentsView && Stations.Count > 0 ? Stations[Math.Clamp(SelectedToolRow, 0, Stations.Count - 1)].Station : (PlannedStations.FirstOrDefault()?.StationNumber ?? CurrentBend.Station);
    private string ResolveActiveStepToolId(string kind, int? stOverride)
    {
        int stNum = stOverride ?? CurrentBend.Station;
        var ps = PlannedStations.FirstOrDefault(s => s.StationNumber == stNum);
        return kind == "DIE" ? (ps?.DieId ?? CurrentBend.DieLabel ?? "AMADA-DIE-V16-85-H60") : (ps?.PunchId ?? CurrentBend.PunchLabel ?? "AMADA-AFH-STR86-H120");
    }
}
