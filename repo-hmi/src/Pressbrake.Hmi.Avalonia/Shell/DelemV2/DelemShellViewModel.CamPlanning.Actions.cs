using System.Text.Json;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Chặng B (<c>STEP-3D-U4 + CAM-U5</c>) Manual Override actions (<c>Horizontal Mirror *1/*2</c>,
/// <c>Station Override</c>), DXF/JSON Tool Profile Import, and Offline Gooseneck Fallback.
/// </summary>
public sealed partial class DelemShellViewModel
{
    public void ToggleStepHorizontalMirror(int stepIndex)
    {
        if (Bends.Count == 0) return;
        int idx = Math.Clamp(stepIndex, 0, Bends.Count - 1);
        ManualOverrideMode = true;
        SelectedBendIndex = idx;
        var row = Bends[idx];
        row.FlipPart = !row.FlipPart;
        row.X1Mm = Math.Round(Math.Max(10.0, row.X1Mm + (row.FlipPart ? 14.5 : -14.5)), 2);
        row.X2Mm = row.X1Mm;
        RecalculateSequenceCollisionsAndAxes();
        UpdateManualOverrideStatusBanner();
        _ = SendReorderSequenceIpcAsync("FLIP_PART", row.Step, 0);
        RaiseChanged();
    }

    public void CycleStepStation(int stepIndex)
    {
        if (Bends.Count == 0) return;
        int idx = Math.Clamp(stepIndex, 0, Bends.Count - 1);
        ManualOverrideMode = true;
        SelectedBendIndex = idx;
        var avail = PlannedStations.Count > 0
            ? PlannedStations.Select(s => s.StationNumber).Distinct().OrderBy(n => n).ToArray()
            : Stations.Where(s => s.Role == "Punch").Select(s => s.Station).Distinct().OrderBy(n => n).ToArray();
        if (avail.Length == 0) return;
        int curPos = Array.IndexOf(avail, Bends[idx].Station);
        int nextSt = avail[(curPos + 1) % avail.Length];
        Bends[idx].Station = nextSt;
        var pst = PlannedStations.FirstOrDefault(s => s.StationNumber == nextSt);
        if (pst is not null)
        {
            Bends[idx].PunchLabel = pst.PunchName;
            Bends[idx].DieLabel = pst.DieName;
            Bends[idx].PosMm = pst.ZCenterMm;
        }
        SyncActiveSetupFilterToCurrentBend();
        RecalculateSequenceCollisionsAndAxes();
        UpdateManualOverrideStatusBanner();
        _ = SendReorderSequenceIpcAsync("ASSIGN_STATION", Bends[idx].Step, 0, nextSt);
        RaiseChanged();
    }

    internal void UpdateManualOverrideStatusBanner()
    {
        if (!ManualOverrideMode || Bends.Count == 0) return;
        var firstCol = Bends.FirstOrDefault(b => b.HasCollision);
        if (firstCol is not null)
        {
            CamPlanIsError = true;
            string detail = string.IsNullOrWhiteSpace(firstCol.CollisionDetail)
                ? $"Step {firstCol.Step} (B{firstCol.OrigCrease}) collision"
                : firstCol.CollisionDetail;
            CamPlanStatusMessage = Localizer.IsVi
                ? $"Chỉnh tay: VA CHẠM bước {firstCol.Step} — {detail}"
                : $"Manual Override: COLLISION Step {firstCol.Step} — {detail}";
        }
        else
        {
            CamPlanIsError = false;
            CamPlanStatusMessage = Localizer.IsVi
                ? $"Chỉnh tay: {Bends.Count}/{Bends.Count} hợp lệ ✓"
                : $"Manual Override: {Bends.Count}/{Bends.Count} CLEAR ✓";
        }
    }

    public async Task ImportToolProfileAsync(string format, string content, string toolId, string name, string kind = "PUNCH")
    {
        string fmt = (format ?? "JSON").Trim().ToUpperInvariant();
        if (_ipc is { IsConnected: true })
        {
            try
            {
                string payload = JsonSerializer.Serialize(new
                {
                    format = fmt,
                    jsonContent = fmt == "JSON" ? content : null,
                    dxfContent = fmt == "DXF" ? content : null,
                    stlBase64 = fmt == "STL" ? content : null,
                    toolId, name, vendor = "CUSTOM", kind, maxLoadKnPerM = 520.0, hasHornEndSegments = true, hornLengthMm = 100.0
                }, ContractJson.DefaultOptions);
                var res = await _ipc.SendCommandAsync("ImportToolProfile", payload);
                string? data = res.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal));
                if (res.Receipt.Outcome == OperationOutcome.Committed && data is not null)
                {
                    var items = JsonSerializer.Deserialize<ToolCatalogEntryDto[]>(data[5..], ContractJson.DefaultOptions) ?? [];
                    await RefreshToolingCatalogFromCoreAsync().ConfigureAwait(false);
                    Dispatcher.UIThread.Post(() =>
                    {
                        ToolImportIsError = false;
                        int cfCnt = items.Sum(i => i.CFeatures.Count);
                        ToolImportStatus = $"✓ Imported {items.Length} tool(s) ({fmt}) — {cfCnt} C-Feature(s) extracted & saved to SQLite!";
                        RaiseChanged();
                    });
                    return;
                }
                Dispatcher.UIThread.Post(() =>
                {
                    ToolImportIsError = true;
                    ToolImportStatus = $"Error: {res.ValidationErrors.FirstOrDefault() ?? "IMPORT_FAILED"}";
                    RaiseChanged();
                });
                return;
            }
            catch (Exception ex)
            {
                Dispatcher.UIThread.Post(() => { ToolImportIsError = true; ToolImportStatus = ex.Message; RaiseChanged(); });
                return;
            }
        }
        // Offline UI preview fallback
        var added = DelemToolingOfflineSeed.CreateNewTemplateTool(kind, ToolCatalog.Count + 1) with { ToolId = toolId, Name = name };
        ToolCatalog.RemoveAll(x => x.ToolId == toolId);
        ToolCatalog.Add(added);
        ApplyToolingCatalogBundle(new ToolCatalogBundleDto([.. ToolCatalog], [.. ToolHolders], [.. DieRisers]));
        ToolImportIsError = false;
        ToolImportStatus = $"✓ Loaded {name} ({fmt}, offline preview)";
        RaiseChanged();
    }

    private void ApplyOfflineStepCamFallback()
    {
        if (FoilSim.ActiveFoilTree is not { Hinges.Count: > 0 } ft) return;
        var gooseCf = new PunchCFeatureDto(-1, 4.8, 20.0, 128.0);
        double maxLen = ft.Hinges.Max(h => h.BendLengthMm);
        double stLen = Math.Ceiling((maxLen + 20.0) / 10.0) * 10.0;
        var st = new PlannedStationDto(
            "ST-1", 1, "PUNCH-GOOSE-H170", "DIE-V16-85", "Wila BIU-013 Gooseneck H170", "Wila OZU-013 V16", "GOOSENECK",
            Math.Round(1250.0 - 0.5 * stLen, 1), 1250.0, stLen, 45.0, 45.0, false, 25.0,
            170.0, 60.0, 230.0, 133.0, 550.0, true, true, [gooseCf],
            [new("LEFT_HORN", 100, 1100, false), new("STD", Math.Max(40, stLen - 200), 1200, false), new("RIGHT_HORN", 100, 1200 + Math.Max(40, stLen - 200), false)]);
        PlannedStations.Clear();
        PlannedStations.Add(st);
        FoilSim.SetPlannedStations(PlannedStations);
        if (Bends.Count == 3 && Bends.Any(b => b.HasCollision))
        {
            var reordered = new List<DelemBendRow> { Bends[2], Bends[0], Bends[1] };
            Bends.Clear(); Bends.AddRange(reordered);
        }
        foreach (var b in Bends) { b.Station = 1; b.PunchLabel = st.PunchName; b.DieLabel = st.DieName; }
        ReevaluateActiveFoilSequenceCollisions();
        CamPlanIsError = AnyStepCollision;
        CamPlanStatusMessage = AnyStepCollision
            ? "Manual/Offline check: collision remains — connect Core IPC for full B&B search."
            : $"Offline Gooseneck C-Feature: {Bends.Count}/{Bends.Count} CLEAR ✓";
        RaiseChanged();
    }
}
