using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Live G2 ↔ G3 CAD/CAM workflows on <see cref="DelemShellViewModel"/>:
/// ISO-10303-21 <c>.STEP</c> B-Rep import &amp; product/bend loading (<c>UP-01</c>),
/// arbitrary step swap/move &amp; part flip with IPC <c>ReorderBendSequence</c> (<c>UP-02</c>),
/// and per-station <c>FlipSelectedTool</c> with IPC <c>ConfigureToolStations</c> (<c>DM03</c>).
/// </summary>
public sealed partial class DelemShellViewModel
{
    public void SelectProduct(int index)
    {
        int clamped = Math.Clamp(index, 0, Products.Count - 1);
        SelectedProductIndex = clamped;
        if (Products[clamped].Id == "6000_Cage" && (Bends.Count != 11 || FoilSim.HasImportedRealStep))
        {
            Bends.Clear();
            Bends.AddRange(DelemV2DemoCatalog.CreateDefaultBends());
            SelectedBendIndex = 6;
            CycleDoneCount = 6;
            SyncFoilFrameToCurrentBend(snapToTarget: true);
            RecalculateSequenceCollisionsAndAxes();
        }
        else if (Products[clamped].TypeCode != "STEP")
            SyncFoilFrameToCurrentBend(snapToTarget: true);
        ClearTrialHistory();
        _ = RefreshCncPhysicsFromCoreAsync();
        RaiseChanged();
    }

    public StepUnfoldResultDto PreviewSelectedStepFile()
    {
        int idx = Math.Clamp(SelectedStepFileIndex, 0, DelemKeypadEvaluator.StepSampleFiles.Length - 1);
        string file = DelemKeypadEvaluator.StepSampleFiles[idx];
        string stepContent = DelemStepBrepClientEngine.BuildSampleStepContent(idx);
        return DelemStepBrepClientEngine.UnfoldStepContent(stepContent, file, 0.44);
    }

    public void ConvertSelectedStepFile()
    {
        int idx = Math.Clamp(SelectedStepFileIndex, 0, DelemKeypadEvaluator.StepSampleFiles.Length - 1);
        string fileName = DelemKeypadEvaluator.StepSampleFiles[idx];
        string stepContent = DelemStepBrepClientEngine.BuildSampleStepContent(idx);
        var localRes = DelemStepBrepClientEngine.UnfoldStepContent(stepContent, fileName, 0.44);
        ApplyStepUnfoldResult(localRes, commitToWorkspace: true);
        _ = SendImportStepIpcAsync(stepContent, fileName);
    }

    private void ApplyStepUnfoldResult(StepUnfoldResultDto res, bool commitToWorkspace)
    {
        bool isVi = Localizer.IsVi;
        if (!res.Ok || res.GeneratedPart is null)
        {
            string code = res.ErrorCode ?? StepUnfoldResultDto.NonSheetMetalErrorCode;
            string err = isVi
                ? $"{code}: Từ chối khối không phải tấm kim loại đồng nhất — Giữ nguyên {CurrentProduct.Id}!"
                : $"{code}: Non-sheet-metal block rejected — Active product {CurrentProduct.Id} preserved!";
            SetStepSummary(err, isErr: true);
            return;
        }
        if (commitToWorkspace && res.FlatPattern2D is { HasSelfOverlap: true } ovFlat)
        {
            string pairs = string.Join(", ", ovFlat.OverlapPairs);
            string err = isVi
                ? $"ERR_FLAT_SELF_OVERLAP: Phôi trải phẳng tự chồng lấn 2D ({pairs}) — Chặn sinh chương trình chấn!"
                : $"ERR_FLAT_SELF_OVERLAP: 2D flat pattern self-overlaps ({pairs}) — Bend program blocked!";
            SetStepSummary(err, isErr: true);
            return;
        }

        if (commitToWorkspace)
        {
            string prodId = res.PartName;
            string thickStr = res.ThicknessMm.ToString("F2", CultureInfo.InvariantCulture);
            string lenStr = res.FlatLengthMm.ToString("F1", CultureInfo.InvariantCulture);
            var newItem = new DelemProductItem(
                prodId, $"Imported 3D .STEP ({res.DetectedBends.Count} bends)",
                res.DetectedBends.Count, "STEP", thickStr, lenStr,
                DateTime.Now.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), "step");

            int existing = Products.FindIndex(p => string.Equals(p.Id, prodId, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0) { Products[existing] = newItem; SelectedProductIndex = existing; }
            else { Products.Add(newItem); SelectedProductIndex = Products.Count - 1; }

            Bends.Clear();
            for (int i = 0; i < res.DetectedBends.Count; i++)
            {
                var fb = res.DetectedBends[i];
                var gs = i < res.GeneratedPart.Bends.Count ? res.GeneratedPart.Bends[i] : null;
                double xMm = gs?.BackgaugeXMm ?? Math.Round(Math.Max(20.0, fb.BendPositionMm * 0.45), 2);
                double lenMm = fb.BendLengthMm;
                int forceKn = Math.Max(2, (int)Math.Round(0.088 * lenMm * (180.0 - fb.BendAngleDeg) / 90.0));
                Bends.Add(new DelemBendRow
                {
                    Step = i + 1, OrigCrease = i + 1, LenMm = lenMm, PosMm = fb.BendPositionMm,
                    AngleDeg = fb.BendAngleDeg, YMm = Math.Round(880.0 + (fb.BendAngleDeg - 90.0) * 0.072, 2),
                    X1Mm = xMm, X2Mm = xMm, R1Mm = 10.0, Z1Mm = Math.Round(lenMm * 0.2, 0),
                    Z2Mm = Math.Round(lenMm * 0.8, 0), ForceKn = forceKn, OpeningMm = 95.0,
                    CorrA1Deg = 0.0, CorrA2Deg = 0.0, CorrXMm = 0.0, RetractMm = 2.0,
                    Station = 1, FlipPart = fb.Direction == "DOWN", HasCollision = false,
                });
            }
            SelectedBendIndex = 0;
            CycleDoneCount = 0;
            CollisionResolved = true;
            Alarms[0].SourceCleared = true;
            DrawingFlangeLenMm = res.FlatLengthMm;
            DrawingBendAngleDeg = res.DetectedBends.Count > 0 ? res.DetectedBends[0].BendAngleDeg : 90.0;
            OnStepUnfoldCommittedToFoil(res);
            ClearTrialHistory();
        }

        string dims = $"{res.PartName} ({res.FlatLengthMm:F1} × {res.FlatWidthMm:F1} mm)";
        string ok = isVi
            ? $"✓ Đã trải phẳng B-Rep {res.DetectedBends.Count} đường chấn (t={res.ThicknessMm:F2} mm, K={res.KFactor:F2}) — Đã nạp {dims}"
            : $"✓ Unfolded {res.DetectedBends.Count} B-Rep bendlines (t={res.ThicknessMm:F2} mm, K={res.KFactor:F2}) — Loaded {dims}";
        if (commitToWorkspace && string.Equals(ActiveModal, "step", StringComparison.Ordinal))
        { StepUnfoldSummary = ok; StepUnfoldIsError = false; ApplyModeSwitch("DM02-DRAWING"); return; }
        SetStepSummary(ok, isErr: false);
    }

    public bool IsSelectedStationFlipped
    {
        get
        {
            if (ToolSegmentsView)
                return Segments[Math.Clamp(SelectedToolRow, 0, Segments.Count - 1)].Orient == "reversed";
            return Stations[Math.Clamp(SelectedToolRow, 0, Stations.Count - 1)].Orient == "reversed";
        }
    }

    public void FlipSelectedTool()
    {
        if (ToolSegmentsView)
        {
            int idx = Math.Clamp(SelectedToolRow, 0, Segments.Count - 1);
            var seg = Segments[idx];
            Segments[idx] = seg with { Orient = seg.Orient == "reversed" ? "normal" : "reversed" };
        }
        else
        {
            int idx = Math.Clamp(SelectedToolRow, 0, Stations.Count - 1);
            var st = Stations[idx];
            string nextOrient = st.Orient == "reversed" ? "normal" : "reversed";
            Stations[idx] = st with { Orient = nextOrient };
            if (st.Station == 3 && st.Role == "Punch") ToolS3Flipped = nextOrient == "normal";
            int pIdx = PlannedStations.FindIndex(p => p.StationNumber == st.Station);
            if (pIdx >= 0 && st.Role == "Punch")
            {
                PlannedStations[pIdx] = PlannedStations[pIdx] with { FlippedOrientation = nextOrient == "reversed" };
                FoilSim.SetPlannedStations(PlannedStations);
                RecalculateSequenceCollisionsAndAxes();
                _ = UpdateSelectedStationFlipViaCoreAsync(st.Station, nextOrient == "reversed");
                RaiseChanged(); return;
            }
        }
        _ = SendConfigureToolStationsIpcAsync(); RaiseChanged();
    }

    public void ToggleMosaicCardSwap(int cardIndex)
    {
        int clamped = Math.Clamp(cardIndex, 0, Bends.Count - 1);
        SelectedBendIndex = clamped;
        if (MosaicSwapSourceIndex is int src && src != clamped)
        {
            MosaicSwapSourceIndex = null;
            SwapBendSteps(src + 1, clamped + 1);
            return;
        }
        MosaicSwapSourceIndex = MosaicSwapSourceIndex == clamped ? null : clamped;
        RaiseChanged();
    }

    public void ResolveSequenceViaSwap56() => SwapBendSteps(5, 6);

    public void SwapBendSteps(int stepA, int stepB)
    {
        if (stepA < 1 || stepA > Bends.Count || stepB < 1 || stepB > Bends.Count || stepA == stepB) return;
        ManualOverrideMode = true;
        (Bends[stepA - 1], Bends[stepB - 1]) = (Bends[stepB - 1], Bends[stepA - 1]);
        MosaicSwapSourceIndex = null;
        RecalculateSequenceCollisionsAndAxes();
        UpdateManualOverrideStatusBanner();
        _ = SendReorderSequenceIpcAsync("SWAP", stepA, stepB);
        RaiseChanged();
    }

    public void MoveBendStep(int fromStep, int toStep)
    {
        if (fromStep < 1 || fromStep > Bends.Count || toStep < 1 || toStep > Bends.Count || fromStep == toStep) return;
        ManualOverrideMode = true;
        var item = Bends[fromStep - 1];
        Bends.RemoveAt(fromStep - 1);
        Bends.Insert(toStep - 1, item);
        SelectedBendIndex = toStep - 1;
        MosaicSwapSourceIndex = null;
        RecalculateSequenceCollisionsAndAxes();
        UpdateManualOverrideStatusBanner();
        _ = SendReorderSequenceIpcAsync("MOVE", fromStep, toStep);
        RaiseChanged();
    }

    public void ToggleFlipPart()
    {
        if (FoilSim.HasImportedRealStep)
        {
            ToggleStepHorizontalMirror(SelectedBendIndex);
            return;
        }
        PartFlipped = !PartFlipped;
        var cur = CurrentBend;
        cur.FlipPart = !cur.FlipPart;
        cur.X1Mm = Math.Round(cur.X1Mm + (cur.FlipPart ? 14.5 : -14.5), 2);
        cur.X2Mm = cur.X1Mm;
        cur.R1Mm = Math.Round(Math.Max(0.0, cur.R1Mm + (cur.FlipPart ? 4.0 : -4.0)), 1);
        RecalculateSequenceCollisionsAndAxes();
        _ = SendReorderSequenceIpcAsync("FLIP_PART", cur.Step, 0);
        RaiseChanged();
    }

    private void RecalculateSequenceCollisionsAndAxes()
    {
        if (FoilSim.HasImportedRealStep) { ReevaluateActiveFoilSequenceCollisions(); return; }
        bool tallRearCrease5Folded = false;
        for (int i = 0; i < Bends.Count; i++)
        {
            var b = Bends[i];
            b.Step = i + 1;
            bool effFlip = b.FlipPart ^ PartFlipped;
            b.HasCollision = b.OrigCrease == 6 && tallRearCrease5Folded && !effFlip;
            if (b.OrigCrease == 5) tallRearCrease5Folded = true;
        }
        CollisionResolved = !Bends.Any(b => b.HasCollision);
        Alarms[0].SourceCleared = CollisionResolved;
        SyncFoilFrameToCurrentBend();
    }

    private (string MatId, string PunchId, string DieId) ResolveIpcCatalogIds()
    {
        var snap = _ipc?.LatestSnapshot;
        string mat = snap?.Materials.FirstOrDefault()?.MaterialId ?? "MAT-S235-3MM";
        string punch = snap?.Punches.FirstOrDefault()?.PunchId ?? "PUNCH-STD-86";
        string die = snap?.Dies.FirstOrDefault()?.DieId ?? "DIE-V24-88";
        return (mat, punch, die);
    }

    private string ResolveCorePartId()
    {
        if (!string.IsNullOrWhiteSpace(_coreSyncedPartId)
            && string.Equals(_coreSyncedProductId, CurrentProduct.Id, StringComparison.Ordinal))
            return _coreSyncedPartId!;
        var clean = CurrentProduct.Id.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').Take(28).ToArray();
        return clean.Length == 0 ? "STEP-IMPORT" : new string(clean);
    }

    private async Task EnsureCurrentPartRegisteredInCoreAsync(bool forceSave = false)
    {
        if (_ipc is not { IsConnected: true }) return;
        if (!forceSave && FoilSim.HasImportedRealStep && PickedStepPreview is { Ok: true, FoilTree: not null }
            && !string.Equals(_coreSyncedProductId, CurrentProduct.Id, StringComparison.Ordinal))
        {
            await SendImportStepIpcAsync(_pickedStepRawText ?? string.Empty, PickedStepFileName ?? $"{CurrentProduct.Id}.step", PickedStepPreview);
            if (string.Equals(_coreSyncedProductId, CurrentProduct.Id, StringComparison.Ordinal)) return;
        }
        string pid = ResolveCorePartId();
        if (!forceSave && _ipc.LatestSnapshot?.Parts.Any(p => string.Equals(p.PartId, pid, StringComparison.Ordinal)) == true) return;
        var (mat, punch, die) = ResolveIpcCatalogIds();
        var steps = Bends.Select((b, i) => new BendStepDto(
            i + 1, b.AngleDeg, b.LenMm, b.X1Mm, b.R1Mm, b.Z1Mm, b.Z2Mm, 35.0, 10.0, 200,
            b.CorrA1Deg, 0.0, null, null, 1,
            $"C={b.OrigCrease};DIR=UP;FLIP={(b.FlipPart ? 1 : 0)};ST={b.Station};LEG={b.X1Mm:F2}", null)).ToArray();
        var dto = new PartProgramDto(pid, CurrentProduct.Desc, 1, mat, ResolveActiveThicknessMm(), punch, die, Localizer.Language, false, steps);
        try { _ = await _ipc.SendCommandAsync("SavePart", JsonSerializer.Serialize(dto, ContractJson.DefaultOptions)); } catch { }
    }
}
