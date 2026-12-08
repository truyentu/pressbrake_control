using System.Text.Json;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Chặng B (<c>STEP-3D-U4 + CAM-U5</c>) live CAM Sequence Planning, Commercial Tooling Catalog,
/// Multi-Station <c>z_i</c> + <c>Horn</c> Setup, DXF/JSON Tool Profile Import, and Manual Override
/// (<c>Swap</c> / <c>Horizontal Mirror *1/*2</c> / <c>Station Override</c>) on <see cref="DelemShellViewModel"/>.
/// </summary>
public sealed partial class DelemShellViewModel
{
    public CamSequencePlanResultDto? ActiveCamPlan { get; private set; }
    public List<PlannedStationDto> PlannedStations { get; } = [];
    public List<ToolCatalogEntryDto> ToolCatalog { get; } = [];
    public string? CamPlanStatusMessage { get; private set; }
    public bool CamPlanIsError { get; private set; }
    public bool ManualOverrideMode { get; set; }
    public string ToolImportFormat { get; set; } = "DXF";
    public string? ToolImportStatus { get; private set; }
    public bool ToolImportIsError { get; private set; }

    public string ActiveDrawingElementLabel
    {
        get
        {
            if (FoilSim.HasImportedRealStep && FoilSim.ActiveFoilTree is { Hinges.Count: > 0 } ft)
            {
                var h = ft.Hinges.FirstOrDefault(x => string.Equals(x.BendId, FoilSim.ActiveBendId, StringComparison.Ordinal))
                    ?? ft.Hinges[Math.Clamp(SelectedBendIndex, 0, ft.Hinges.Count - 1)];
                return $"{h.BendId} (F{h.ParentFlangeId}→F{h.ChildFlangeId}) · {h.BendKind} · {h.IncludedAngleBetaDeg:F1}°";
            }
            var b = CurrentBend;
            return $"Bend B{b.OrigCrease} (Step {b.Step}/{Bends.Count}) · {CurrentProduct.Id}";
        }
    }

    public double ActiveDrawingInnerRadiusMm
    {
        get
        {
            if (FoilSim.HasImportedRealStep && FoilSim.ActiveFoilTree is { Hinges.Count: > 0 } ft)
            {
                var h = ft.Hinges.FirstOrDefault(x => string.Equals(x.BendId, FoilSim.ActiveBendId, StringComparison.Ordinal))
                    ?? ft.Hinges[0];
                return h.InnerRadiusMm;
            }
            return 2.0;
        }
    }

    public void TriggerComputeCamSequence()
    {
        ManualOverrideMode = false;
        if (_ipc is { IsConnected: true })
        {
            _ = ComputeCamSequenceViaCoreIpcAsync();
            return;
        }

        if (!FoilSim.HasImportedRealStep)
        {
            ResolveSequenceViaSwap56();
            return;
        }
        ApplyOfflineStepCamFallback();
    }

    public async Task<CamSequencePlanResultDto?> ComputeCamSequenceViaCoreIpcAsync()
    {
        if (_ipc is not { IsConnected: true })
        {
            TriggerComputeCamSequence();
            return ActiveCamPlan;
        }
        try
        {
            if (_pendingImportStepTask is { } impTask) { try { await impTask; } catch { } }
            await EnsureCurrentPartRegisteredInCoreAsync();
            string pid = ResolveCorePartId();
            string payload = JsonSerializer.Serialize(
                new { partId = pid, timeBudgetMs = 1800, commitResult = true },
                ContractJson.DefaultOptions);
            var cmdRes = await _ipc.SendCommandAsync("ComputeCamSequence", payload);
            string? dataErr = cmdRes.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal));
            if (dataErr is not null
                && JsonSerializer.Deserialize<CamSequencePlanResultDto>(dataErr[5..], ContractJson.DefaultOptions) is { } plan)
            {
                await Dispatcher.UIThread.InvokeAsync(() => ApplyCamSequencePlan(plan));
                await RefreshCncPhysicsFromCoreAsync().ConfigureAwait(false);
                return plan;
            }
            string rej = cmdRes.ValidationErrors.FirstOrDefault() ?? cmdRes.Receipt.Outcome.ToString();
            Dispatcher.UIThread.Post(() =>
            {
                CamPlanStatusMessage = $"CAM IPC Rejected ({pid}): {rej}";
                CamPlanIsError = true;
                RaiseChanged();
            });
        }
        catch (Exception ex)
        {
            Dispatcher.UIThread.Post(() =>
            {
                CamPlanStatusMessage = $"CAM IPC Error: {ex.Message}";
                CamPlanIsError = true;
                RaiseChanged();
            });
        }
        return ActiveCamPlan;
    }

    public void ApplyCamSequencePlan(CamSequencePlanResultDto plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ClearTrialHistory();
        ActiveCamPlan = plan;
        PlannedStations.Clear();
        PlannedStations.AddRange(plan.Stations);
        if (plan.Stations.Select(s => s.SetupNumber).Distinct().Count() <= 1) SyncActiveSetupFilterForPlan(null);
        FoilSim.SetCoreCamPlan(plan);

        // Synchronize DM03 multi-station & segment tables with real z_i + Left/Right Horn plan
        if (plan.Stations.Count > 0)
        {
            Stations.Clear();
            Segments.Clear();
            foreach (var st in plan.Stations)
            {
                string orient = st.FlippedOrientation ? "reversed" : "normal";
                string heel = (st.HasLeftHorn, st.HasRightHorn) switch
                {
                    (true, true) => "both (L+R Horn)",
                    (true, false) => "left Horn",
                    (false, true) => "right Horn",
                    _ => "none",
                };
                var pCat = FindCatalogTool(st.PunchId); var dCat = FindCatalogTool(st.DieId);
                double pAng = pCat?.TipAngleDeg ?? (st.PunchShape == "ACUTE" ? 30.0 : 86.0), pRad = pCat?.TipRadiusMm ?? 1.0;
                Stations.Add(new DelemToolStationItem(
                    st.StationNumber, "Punch", st.PunchName, st.LengthMm, st.ZCenterMm, orient, heel,
                    st.WorkingHeightMm, pAng, pRad));
                Stations.Add(new DelemToolStationItem(
                    st.StationNumber, "Die", st.DieName, st.LengthMm, st.ZCenterMm, "normal", st.RiserId ?? "—",
                    st.DieHeightMm + st.RiserHeightMm, dCat?.TipAngleDeg ?? 85.0, dCat?.TipRadiusMm ?? 2.0));
                for (int k = 0; k < st.Segments.Count; k++)
                {
                    var seg = st.Segments[k];
                    string tag = seg.Kind switch
                    {
                        "LEFT_HORN" => $"S{st.StationNumber}-{k + 1} (Horn L)",
                        "RIGHT_HORN" => $"S{st.StationNumber}-{k + 1} (Horn R)",
                        _ => $"S{st.StationNumber}-{k + 1}",
                    };
                    string segHeel = seg.Kind == "LEFT_HORN" ? "left" : (seg.Kind == "RIGHT_HORN" ? "right" : "none");
                    Segments.Add(new DelemSegmentItem(
                        tag, st.PunchName, seg.LengthMm, seg.ZStartMm, orient, segHeel,
                        st.WorkingHeightMm, pAng, pRad));
                }
            }
            SelectedToolRow = 0;
        }

        // Synchronize DM04 & DM05 bend rows (order, mirror *1/*2, X1/X2, R, Z1/Z2, X-Retract, Punch/Die, diagnostics)
        if (plan.Steps.Count > 0)
        {
            var stByNum = plan.Stations.ToDictionary(s => s.StationNumber);
            Bends.Clear();
            foreach (var s in plan.Steps)
            {
                stByNum.TryGetValue(s.StationNumber, out var st);
                Bends.Add(new DelemBendRow
                {
                    Step = s.StepNumber, OrigCrease = s.BendOrder, LenMm = s.BendLengthMm,
                    PosMm = st?.ZCenterMm ?? 1250.0, AngleDeg = s.IncludedAngleBetaDeg,
                    YMm = Math.Round(880.0 + (s.IncludedAngleBetaDeg - 90.0) * 0.072, 2),
                    X1Mm = s.Backgauge.X1Mm, X2Mm = s.Backgauge.X2Mm, R1Mm = s.Backgauge.RMm,
                    Z1Mm = s.Backgauge.Z1Mm, Z2Mm = s.Backgauge.Z2Mm,
                    ForceKn = Math.Max(1, (int)Math.Round(s.ForceKn)), OpeningMm = 95.0,
                    RetractEnabled = s.Backgauge.RetractEnabled, RetractMm = s.Backgauge.RetractDistanceMm,
                    Station = s.StationNumber, FlipPart = s.FlippedPart,
                    HasCollision = s.Diagnostic.HasCollision,
                    CpfStopKind = s.Backgauge.StopKind,
                    PunchLabel = st?.PunchName ?? s.PunchId,
                    DieLabel = st?.DieName ?? s.DieId,
                    CollisionDetail = s.Diagnostic.HasCollision ? s.Diagnostic.DiagnosticMessage : null,
                });
            }
            PartFlipped = false;
            SelectedBendIndex = Math.Clamp(SelectedBendIndex, 0, Bends.Count - 1);
        }

        CollisionResolved = plan.AllStepsClear;
        Alarms[0].SourceCleared = plan.AllStepsClear;
        CamPlanIsError = !plan.AllStepsClear;
        CamPlanStatusMessage = plan.AllStepsClear
            ? (Localizer.IsVi
                ? $"CAM {plan.SolverMode}: {plan.Steps.Count}/{plan.Steps.Count} hợp lệ ✓ ({plan.ElapsedMs:F0} ms · D_walk={plan.TotalOperatorWalkMm:F0} mm · ShutH={plan.CommonShutHeightMm:F0} mm)"
                : $"CAM {plan.SolverMode}: {plan.Steps.Count}/{plan.Steps.Count} CLEAR ✓ ({plan.ElapsedMs:F0} ms · D_walk={plan.TotalOperatorWalkMm:F0} mm · ShutH={plan.CommonShutHeightMm:F0} mm)")
            : $"{plan.InfeasibilityReason ?? "CAM_INFEASIBLE"}{(plan.InfeasibilityAngleDeg is { } a ? $" @{a:F1}°" : "")} — {plan.InfeasibilityActionHint}";

        FoilSim.SyncToSelectedStep(Bends, SelectedBendIndex, PartFlipped, snapToTargetAngle: true);
        RaiseChanged();
    }
}
