using System.Text;
using System.Text.Json;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Real OS <c>.STEP</c> file import (<c>STEP-3D-U1..U2</c>) and 60 fps Foil Hinge Tree simulation
/// controls (<c>STEP-3D-U3</c>) on <see cref="DelemShellViewModel"/>.
/// </summary>
public sealed partial class DelemShellViewModel
{
    private int _selectedStepFileIndex = 2;
    private string? _pickedStepRawText;
    private string? _coreSyncedPartId;
    private string? _coreSyncedProductId;
    private Task? _pendingImportStepTask;

    public DelemFoilSimulationController FoilSim { get; private set; } = null!;
    public string? PickedStepFilePath { get; private set; }
    public string? PickedStepFileName { get; private set; }
    public StepUnfoldResultDto? PickedStepPreview { get; private set; }
    public bool UseDin6935KFactor { get; set; }

    public int SelectedStepFileIndex
    {
        get => _selectedStepFileIndex;
        set
        {
            _selectedStepFileIndex = value;
            PickedStepFilePath = null;
            PickedStepFileName = null;
            PickedStepPreview = null;
            _pickedStepRawText = null;
        }
    }

    private void InitializeFoilSubsystem()
    {
        FoilSim = new DelemFoilSimulationController(SceneStore);
        FoilSim.FrameUpdated += RaiseTelemetryUpdated; FoilSim.AnimationStateChanged += RaiseChanged;
        SyncFoilFrameToCurrentBend(snapToTarget: true);
    }

    public StepUnfoldResultDto GetActiveStepModalPreview() =>
        PickedStepPreview ?? PreviewSelectedStepFile();

    public async Task<StepUnfoldResultDto> LoadExternalStepFileAsync(string filePath, bool commitImmediately = false)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            var err = new StepUnfoldResultDto(
                false, DelemStepBrepClientEngine.InvalidStepErrorCode,
                Path.GetFileNameWithoutExtension(filePath ?? "STEP_PART"), 0, 0, 0, 0.44, [], [], null);
            PickedStepPreview = err;
            SetStepSummary($"{err.ErrorCode}: File not found ({filePath})", isErr: true);
            return err;
        }
        byte[] rawBytes = await File.ReadAllBytesAsync(filePath).ConfigureAwait(false);
        return await LoadExternalStepBytesAsync(Path.GetFileName(filePath), rawBytes, filePath, commitImmediately)
            .ConfigureAwait(false);
    }

    public async Task<StepUnfoldResultDto> LoadExternalStepBytesAsync(
        string fileName, byte[] rawBytes, string? sourcePath = null, bool commitImmediately = false)
    {
        var res = await DelemStepSidecarClient.TryUnfoldViaSidecarAsync(
            SimConfig, rawBytes, fileName, 0.44, UseDin6935KFactor).ConfigureAwait(false);
        string rawText = Encoding.UTF8.GetString(rawBytes);
        res ??= DelemStepBrepClientEngine.UnfoldStepContent(rawText, fileName, 0.44);

        PickedStepFilePath = sourcePath;
        PickedStepFileName = fileName;
        PickedStepPreview = res;
        _pickedStepRawText = rawText;

        if (commitImmediately)
        {
            ApplyStepUnfoldResult(res, commitToWorkspace: true);
            if (res.Ok && res.FlatPattern2D?.HasSelfOverlap != true)
                _pendingImportStepTask = SendImportStepIpcAsync(rawText, fileName, res);
        }
        else if (!res.Ok)
        {
            string code = res.ErrorCode ?? StepUnfoldResultDto.NonSheetMetalErrorCode;
            SetStepSummary($"{code}: {fileName} ({res.Classification ?? "REJECTED"})", isErr: true);
        }
        else
        {
            int holes = res.FlatPattern2D?.InnerHoleLoops2D.Count ?? 0;
            bool ov = res.FlatPattern2D?.HasSelfOverlap == true;
            string msg = Localizer.IsVi
                ? $"✓ {fileName}: t={res.ThicknessMm:F2}mm, {res.DetectedBends.Count} đường chấn, {holes} lỗ khoét{(ov ? " [CẢNH BÁO TỰ CHỒNG LẤN 2D]" : "")}"
                : $"✓ {fileName}: t={res.ThicknessMm:F2}mm, {res.DetectedBends.Count} bends, {holes} cutouts{(ov ? " [2D SELF-OVERLAP]" : "")}";
            SetStepSummary(msg, isErr: ov);
        }
        return res;
    }

    public void ConvertActiveStepSelection()
    {
        if (PickedStepPreview is { } extRes)
        {
            ApplyStepUnfoldResult(extRes, commitToWorkspace: true);
            if (extRes.Ok && extRes.FlatPattern2D?.HasSelfOverlap != true
                && !string.IsNullOrWhiteSpace(_pickedStepRawText) && PickedStepFileName is { } fn)
                _pendingImportStepTask = SendImportStepIpcAsync(_pickedStepRawText, fn, extRes);
            return;
        }
        ConvertSelectedStepFile();
    }

    public void SyncFoilFrameToCurrentBend(bool snapToTarget = true)
    {
        if (FoilSim is null || Bends.Count == 0) return;
        double.TryParse(CurrentProduct.ThickMm, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double tMm);
        FoilSim.EnsureLoadedFromCatalog(CurrentProduct.Id, Bends, tMm > 0.2 ? tMm : 2.0);
        FoilSim.SyncToSelectedStep(Bends, SelectedBendIndex, PartFlipped, snapToTarget);
    }

    public void TriggerFoilBendStep()
    {
        if (Bends.Count == 0) return;
        int next = SelectedBendIndex < Bends.Count - 1 && FoilSim.ActiveAngleThetaDeg >= FoilSim.TargetAngleThetaDeg - 2.0
            ? SelectedBendIndex + 1
            : SelectedBendIndex;
        SelectedBendIndex = Math.Clamp(next, 0, Bends.Count - 1);
        FoilSim.AnimateSingleStep(Bends, SelectedBendIndex, PartFlipped, toBent: true);
        RaiseChanged();
    }

    public void TriggerFoilUnbendStep()
    {
        if (Bends.Count == 0) return;
        int prev = SelectedBendIndex > 0 && FoilSim.ActiveAngleThetaDeg <= 2.0
            ? SelectedBendIndex - 1
            : SelectedBendIndex;
        SelectedBendIndex = Math.Clamp(prev, 0, Bends.Count - 1);
        FoilSim.AnimateSingleStep(Bends, SelectedBendIndex, PartFlipped, toBent: false);
        RaiseChanged();
    }

    public void TriggerFoilPlayAllSequence(bool useTimer = true)
    {
        if (Bends.Count == 0) return;
        FoilSim.StartPlayAllSequence(Bends, PartFlipped, stepIdx =>
        {
            SelectedBendIndex = Math.Clamp(stepIdx, 0, Bends.Count - 1);
            RaiseChanged();
        }, useTimer);
        RaiseChanged();
    }

    public void CommitUnfoldResult(StepUnfoldResultDto res) => ApplyStepUnfoldResult(res, commitToWorkspace: true);

    internal void OnStepUnfoldCommittedToFoil(StepUnfoldResultDto res)
    {
        if (FoilSim.HasImportedRealStep && FoilSim.ActiveUnfold is { } cur
            && string.Equals(cur.PartName, res.PartName, StringComparison.OrdinalIgnoreCase)
            && ((cur.FlatPattern2D?.InnerHoleLoops2D.Count ?? 0) > (res.FlatPattern2D?.InnerHoleLoops2D.Count ?? 0)
                || (cur.FoilTree is { AllBendsParallel: false } && res.FoilTree is { AllBendsParallel: true })))
            res = res with { FlatPattern2D = cur.FlatPattern2D, FoilTree = cur.FoilTree };
        FoilSim.LoadFromUnfold(res, markAsImportedRealStep: true); ResetPartCycleProgress();
        ReevaluateActiveFoilSequenceCollisions();
    }

    internal void ReevaluateActiveFoilSequenceCollisions()
    {
        FoilSim.ClearCoreDiagnostics();
        if (FoilSim.ActiveFoilTree is { } ft)
        {
            var prev = new Dictionary<string, double>(StringComparer.Ordinal);
            for (int i = 0; i < Bends.Count; i++)
            {
                Bends[i].Step = i + 1;
                string bid = $"B{Bends[i].OrigCrease}";
                if (!ft.Hinges.Any(x => x.BendId == bid))
                    bid = i < ft.Hinges.Count ? ft.Hinges[i].BendId : $"B{i + 1}";
                var stInfo = PlannedStations.FirstOrDefault(s => s.StationNumber == Bends[i].Station);
                var diag = DelemFoilCollisionEvaluator.EvaluateSweptCollision(
                    ft, bid, i + 1, prev, Bends[i].FlipPart ^ PartFlipped, Bends[i].X1Mm, Bends[i].R1Mm, false,
                    stInfo?.CFeatures, stInfo?.FlippedOrientation ?? false, stInfo?.WorkingHeightMm ?? 170.0,
                    stInfo, Bends[i].RetractEnabled, Bends[i].RetractMm);
                Bends[i].HasCollision = diag.HasCollision;
                Bends[i].CollisionDetail = diag.HasCollision ? diag.DiagnosticMessage : null;
                var h = ft.Hinges.FirstOrDefault(x => x.BendId == bid);
                prev[bid] = h?.TargetDeflectionThetaDeg ?? Math.Clamp(180.0 - Bends[i].AngleDeg, 5.0, 180.0);
            }
            CollisionResolved = !Bends.Any(b => b.HasCollision);
            Alarms[0].SourceCleared = CollisionResolved;
        }
        FoilSim.SyncToSelectedStep(Bends, SelectedBendIndex, PartFlipped, snapToTargetAngle: true);
    }

    public void ApplyCoreSequenceEvaluation(BendSequenceEvaluationDto eval)
    {
        if (eval.Steps.Count == 0 || Bends.Count == 0) return;
        FoilSim.SetCoreDiagnostics(eval.Steps);
        for (int i = 0; i < Math.Min(Bends.Count, eval.Steps.Count); i++)
        {
            var es = eval.Steps[i];
            Bends[i].Station = es.StationNumber; Bends[i].HasCollision = es.HasCollision;
            Bends[i].X1Mm = es.BackgaugeX1Mm; Bends[i].X2Mm = es.BackgaugeX2Mm;
            Bends[i].R1Mm = es.BackgaugeRMm; Bends[i].Z1Mm = es.FingerZ1Mm; Bends[i].Z2Mm = es.FingerZ2Mm;
            Bends[i].RetractEnabled = es.RetractEnabled; Bends[i].RetractMm = es.RetractDistanceMm;
            Bends[i].CollisionDetail = es.HasCollision ? (es.Diagnostic?.DiagnosticMessage ?? es.CollisionCode) : null;
        }
        CollisionResolved = eval.AllStepsClear;
        Alarms[0].SourceCleared = CollisionResolved;
        UpdateManualOverrideStatusBanner();
        FoilSim.SyncToSelectedStep(Bends, SelectedBendIndex, PartFlipped, snapToTargetAngle: true);
        RaiseChanged();
    }

    private async Task SendImportStepIpcAsync(string stepContent, string fileName, StepUnfoldResultDto? sidecarUnfold = null)
    {
        if (_ipc is not { IsConnected: true }) return;
        try
        {
            _coreSyncedPartId = null; _coreSyncedProductId = null;
            var (mat, punch, die) = ResolveIpcCatalogIds();
            string payload = JsonSerializer.Serialize(new { stepContent, fileName, kFactor = 0.44, materialId = mat, punchId = punch, dieId = die, commitPart = true, sidecarUnfold }, ContractJson.DefaultOptions);
            var cmdRes = await _ipc.SendCommandAsync("ImportStepPart", payload);
            string? dataErr = cmdRes.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal));
            bool ipcOk = false;
            if (dataErr is not null && JsonSerializer.Deserialize<StepUnfoldResultDto>(dataErr[5..], ContractJson.DefaultOptions) is { Ok: true } ipcDto)
            {
                if (sidecarUnfold is null) Dispatcher.UIThread.Post(() => ApplyStepUnfoldResult(ipcDto, commitToWorkspace: true));
                _coreSyncedPartId = ipcDto.GeneratedPart?.PartId ?? ResolveCorePartId(); _coreSyncedProductId = CurrentProduct.Id;
                TryApplyEvalFromCommandResult(await _ipc.SendCommandAsync("EvaluateBendSequence", JsonSerializer.Serialize(new { partId = _coreSyncedPartId }, ContractJson.DefaultOptions)));
                ipcOk = true;
            }
            await RefreshCncPhysicsFromCoreAsync(forceSavePart: !ipcOk);
        } catch { }
    }

    private async Task SendReorderSequenceIpcAsync(string op, int stepA, int stepB, int? stationNumber = null)
    {
        if (_ipc is not { IsConnected: true }) return;
        try
        {
            await EnsureCurrentPartRegisteredInCoreAsync();
            string payload = JsonSerializer.Serialize(new { partId = ResolveCorePartId(), operation = op, stepA, stepB, stationNumber }, ContractJson.DefaultOptions);
            TryApplyEvalFromCommandResult(await _ipc.SendCommandAsync("ReorderBendSequence", payload));
            await RefreshCncPhysicsFromCoreAsync();
        } catch { }
    }

    private async Task SendConfigureToolStationsIpcAsync()
    {
        if (_ipc is not { IsConnected: true }) return;
        try
        {
            await EnsureCurrentPartRegisteredInCoreAsync();
            var (_, punchId, dieId) = ResolveIpcCatalogIds();
            var stDtos = PlannedStations.Count > 0
                ? PlannedStations.Select(s => s.ToLegacySegmentDto()).ToArray()
                : Stations.Where(s => s.Role == "Punch").Select(s =>
                {
                    double zStart = Math.Round(Math.Clamp(s.PosMm * (2400.0 / 3000.0), 0.0, 2500.0 - s.LenMm), 1);
                    double[] segs = s.Station == 2 ? Segments.Select(g => g.LenMm).ToArray() : [s.LenMm];
                    return new ToolStationSegmentDto($"ST-{s.Station}", s.Station, punchId, dieId, zStart, s.LenMm, s.Orient == "reversed", 15.0, segs);
                }).ToArray();
            string payload = JsonSerializer.Serialize(new { partId = ResolveCorePartId(), stations = stDtos }, ContractJson.DefaultOptions);
            TryApplyEvalFromCommandResult(await _ipc.SendCommandAsync("ConfigureToolStations", payload));
            await RefreshCncPhysicsFromCoreAsync();
        } catch { }
    }

    private void TryApplyEvalFromCommandResult(CommandResult res)
    {
        string? d = res.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal));
        if (d is not null && JsonSerializer.Deserialize<BendSequenceEvaluationDto>(d[5..], ContractJson.DefaultOptions) is { } ev)
            Dispatcher.UIThread.Post(() => ApplyCoreSequenceEvaluation(ev));
    }
}
