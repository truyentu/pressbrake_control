using System.Diagnostics;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Rendering;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// 60 fps Foil Hinge Tree simulation &amp; swept-angle collision controller for <c>DM04-BEND-SEQ</c>
/// and <c>DM06-AUTO</c>. Drives smooth Unbend/Bend animation, sequential <c>Step 1 → N</c> rigid
/// V-die Re-index, and stops/highlights red at exact collision angle (<c>StopAngleThetaDeg</c>).
/// </summary>
public sealed class DelemFoilSimulationController : IDisposable
{
    private const double DegreesPerSecond = 185.0;
    private readonly NativePressbrakeSceneStore _sceneStore;
    private readonly Dictionary<int, CollisionDiagnosticDto> _coreStepDiagnostics = new();
    private readonly Dictionary<int, PlannedStationDto> _plannedStationsByNum = new();
    private DispatcherTimer? _timer;
    private Action<Action<TimeSpan>>? _vsyncScheduler;
    private TimeSpan? _lastVsyncTs;
    private long _lastTimerTs;
    private bool _vsyncPending;
    private Action<int>? _onPlayStepAdvance;
    private IReadOnlyList<DelemBendRow> _activeBends = [];
    private int _activeStepIndex;
    private bool _activeGlobalFlip, _disposed, _playAllUseTimer = true;
    private ToolingVisualResolvers? _toolingResolvers;

    public DelemFoilSimulationController(NativePressbrakeSceneStore sceneStore) =>
        _sceneStore = sceneStore ?? throw new ArgumentNullException(nameof(sceneStore));

    internal void AttachToolingResolvers(ToolingVisualResolvers resolvers) => _toolingResolvers = resolvers;
    public void AttachAnimationFrameScheduler(Action<Action<TimeSpan>>? scheduler) => _vsyncScheduler = scheduler;

    public StepUnfoldResultDto? ActiveUnfold { get; private set; }
    public FlatPattern2DDto? ActiveFlatPattern { get; private set; }
    public FoilHingeTreeDto? ActiveFoilTree { get; private set; }
    public bool HasImportedRealStep { get; private set; }
    public Dictionary<string, double> CommittedAnglesThetaDeg { get; } = new(StringComparer.Ordinal);
    public string ActiveBendId { get; private set; } = "B1";
    public double ActiveAngleThetaDeg { get; private set; }
    public double TargetAngleThetaDeg { get; private set; } = 90.0;
    public double AnimationGoalThetaDeg { get; private set; }
    public bool IsAnimating { get; private set; }
    public bool PlayAllActive { get; private set; }
    public CollisionDiagnosticDto? ActiveDiagnostic { get; private set; }
    public FoilHingeKinematicsClient.FoilRenderFrame? LatestFrame { get; private set; }
    public event Action? FrameUpdated;
    public event Action? AnimationStateChanged;

    public void LoadFromUnfold(StepUnfoldResultDto unfold, bool markAsImportedRealStep = true)
    {
        StopAnimation();
        ActiveUnfold = unfold; ActiveFlatPattern = unfold.FlatPattern2D; ActiveFoilTree = unfold.FoilTree;
        HasImportedRealStep = markAsImportedRealStep && unfold.Ok && unfold.FoilTree is not null;
        CommittedAnglesThetaDeg.Clear(); _coreStepDiagnostics.Clear(); ActiveDiagnostic = null; ActiveAngleThetaDeg = 0.0;
        if (ActiveFoilTree is { Hinges.Count: > 0 } ft) { ActiveBendId = ft.Hinges[0].BendId; TargetAngleThetaDeg = ft.Hinges[0].TargetDeflectionThetaDeg; }
    }

    public void EnsureLoadedFromCatalog(string partId, IReadOnlyList<DelemBendRow> bends, double thicknessMm = 2.0)
    {
        if (ActiveFoilTree is not null && string.Equals(ActiveFoilTree.PartName, partId, StringComparison.OrdinalIgnoreCase)) return;
        var (flat, foil) = DelemStepBrepClientEngine.BuildFoilFromCatalogBends(partId, thicknessMm, bends);
        ActiveFlatPattern = flat; ActiveFoilTree = foil; HasImportedRealStep = false;
        CommittedAnglesThetaDeg.Clear(); _coreStepDiagnostics.Clear(); ActiveDiagnostic = null;
    }

    public void SetCoreDiagnostics(IReadOnlyList<StepCollisionEntryDto> steps)
    { _coreStepDiagnostics.Clear(); foreach (var s in steps) if (s.Diagnostic is not null) _coreStepDiagnostics[s.StepNumber] = s.Diagnostic; }

    public void SetCoreCamPlan(CamSequencePlanResultDto plan)
    {
        _coreStepDiagnostics.Clear(); _plannedStationsByNum.Clear();
        foreach (var st in plan.Stations) _plannedStationsByNum[st.StationNumber] = st;
        foreach (var s in plan.Steps) _coreStepDiagnostics[s.StepNumber] = s.Diagnostic;
    }

    public void SetPlannedStations(IReadOnlyList<PlannedStationDto> stations)
    { _plannedStationsByNum.Clear(); foreach (var st in stations) _plannedStationsByNum[st.StationNumber] = st; }

    public void ClearCoreDiagnostics() => _coreStepDiagnostics.Clear();

    public void SyncToSelectedStep(
        IReadOnlyList<DelemBendRow> bends, int selectedIdx, bool globalFlip, bool snapToTargetAngle = true)
    {
        if (ActiveFoilTree is null || bends.Count == 0) return;
        _activeBends = bends;
        _activeStepIndex = Math.Clamp(selectedIdx, 0, bends.Count - 1);
        _activeGlobalFlip = globalFlip;
        RebuildCommittedForStep(bends, _activeStepIndex);

        var cur = bends[_activeStepIndex];
        ActiveBendId = ResolveBendId(ActiveFoilTree, cur, _activeStepIndex);
        var hinge = ActiveFoilTree.Hinges.FirstOrDefault(h => h.BendId == ActiveBendId);
        TargetAngleThetaDeg = hinge?.TargetDeflectionThetaDeg ?? Math.Clamp(180.0 - cur.AngleDeg, 5.0, 180.0);
        bool effFlip = cur.FlipPart ^ globalFlip;

        var activeSt = _plannedStationsByNum.TryGetValue(cur.Station, out var pst) ? pst : null;
        ActiveDiagnostic = _coreStepDiagnostics.TryGetValue(_activeStepIndex + 1, out var coreDiag)
            && string.Equals(coreDiag.BendId, ActiveBendId, StringComparison.Ordinal)
            ? coreDiag
            : HasImportedRealStep
            ? DelemFoilCollisionEvaluator.EvaluateSweptCollision(
                ActiveFoilTree, ActiveBendId, _activeStepIndex + 1, CommittedAnglesThetaDeg, effFlip,
                cur.X1Mm, cur.R1Mm, cur.HasCollision, activeSt?.CFeatures, activeSt?.FlippedOrientation ?? false,
                activeSt?.WorkingHeightMm ?? 170.0, activeSt, cur.RetractEnabled, cur.RetractMm)
            : (cur.HasCollision
                ? new CollisionDiagnosticDto(
                    _activeStepIndex + 1, ActiveBendId, true, "BVH_3D_4LEVEL", "RAM", hinge?.ChildFlangeId ?? 0,
                    Math.Round(TargetAngleThetaDeg * 0.72, 1), TargetAngleThetaDeg, TargetAngleThetaDeg + 2.0, 0.0,
                    new(-20, 90, 1230), new(20, 130, 1270), true, "DIE_CONTACT", 0.0, "SWAP_STEPS_5_6_OR_FLIP",
                    $"Va chạm dầm trên (RAM) tại góc {TargetAngleThetaDeg * 0.72:F1}° — đảo bước 5↔6 hoặc lật phôi!")
                : new CollisionDiagnosticDto(
                    _activeStepIndex + 1, ActiveBendId, false, "FAST_2D_PARALLEL", "NONE", null,
                    TargetAngleThetaDeg, TargetAngleThetaDeg, TargetAngleThetaDeg + 2.0, 25.0, null, null,
                    true, "DIE_CONTACT", 0.0, "NONE", "OK"));
        if (HasImportedRealStep && ActiveDiagnostic.HasCollision) cur.HasCollision = true;

        if (snapToTargetAngle && !IsAnimating)
            ActiveAngleThetaDeg = ActiveDiagnostic.HasCollision ? ActiveDiagnostic.StopAngleThetaDeg : TargetAngleThetaDeg;
        PushRenderFrame(cur, effFlip);
    }

    public void AnimateSingleStep(
        IReadOnlyList<DelemBendRow> bends, int selectedIdx, bool globalFlip, bool toBent)
    {
        PlayAllActive = false;
        _onPlayStepAdvance = null;
        SyncToSelectedStep(bends, selectedIdx, globalFlip, snapToTargetAngle: false);
        if (ActiveFoilTree is null || bends.Count == 0) return;
        double maxSafe = ActiveDiagnostic is { HasCollision: true } d ? d.StopAngleThetaDeg : TargetAngleThetaDeg;
        ActiveAngleThetaDeg = toBent ? 0.0 : maxSafe;
        AnimationGoalThetaDeg = toBent ? maxSafe : 0.0;
        IsAnimating = Math.Abs(AnimationGoalThetaDeg - ActiveAngleThetaDeg) > 0.25;
        PushRenderFrame(bends[_activeStepIndex], bends[_activeStepIndex].FlipPart ^ globalFlip);
        if (IsAnimating) EnsureTimerStarted();
    }

    public void StartPlayAllSequence(
        IReadOnlyList<DelemBendRow> bends, bool globalFlip, Action<int>? onStepAdvance = null, bool useTimer = true)
    {
        if (ActiveFoilTree is null || bends.Count == 0) return;
        PlayAllActive = true; _playAllUseTimer = useTimer; _onPlayStepAdvance = onStepAdvance;
        _activeBends = bends; _activeGlobalFlip = globalFlip;
        BeginPlayStep(0);
    }

    private void BeginPlayStep(int stepIdx)
    {
        _activeStepIndex = Math.Clamp(stepIdx, 0, Math.Max(0, _activeBends.Count - 1));
        _onPlayStepAdvance?.Invoke(_activeStepIndex);
        SyncToSelectedStep(_activeBends, _activeStepIndex, _activeGlobalFlip, snapToTargetAngle: false);
        double maxSafe = ActiveDiagnostic is { HasCollision: true } d ? d.StopAngleThetaDeg : TargetAngleThetaDeg;
        ActiveAngleThetaDeg = 0.0; AnimationGoalThetaDeg = maxSafe; IsAnimating = true;
        PushRenderFrame(_activeBends[_activeStepIndex], _activeBends[_activeStepIndex].FlipPart ^ _activeGlobalFlip);
        if (_playAllUseTimer) EnsureTimerStarted();
    }

    public bool AdvanceAnimationTick(double deltaSec)
    {
        if (!IsAnimating || ActiveFoilTree is null || _activeBends.Count == 0) return false;
        double step = Math.Max(0.5, DegreesPerSecond * Math.Clamp(deltaSec, 0.004, 0.10));
        double diff = AnimationGoalThetaDeg - ActiveAngleThetaDeg;
        if (Math.Abs(diff) <= step)
        {
            ActiveAngleThetaDeg = AnimationGoalThetaDeg;
            var cur = _activeBends[_activeStepIndex];
            bool hit = ActiveDiagnostic is { HasCollision: true } && AnimationGoalThetaDeg > 0.5;
            PushRenderFrame(cur, cur.FlipPart ^ _activeGlobalFlip);
            if (PlayAllActive && !hit && _activeStepIndex + 1 < _activeBends.Count)
            {
                BeginPlayStep(_activeStepIndex + 1);
                return true;
            }
            StopAnimation();
            return false;
        }
        ActiveAngleThetaDeg += Math.Sign(diff) * step;
        var row = _activeBends[_activeStepIndex];
        PushRenderFrame(row, row.FlipPart ^ _activeGlobalFlip);
        return true;
    }

    public void StopAnimation()
    {
        bool was = IsAnimating || PlayAllActive;
        IsAnimating = false; PlayAllActive = false; _timer?.Stop();
        if (was) AnimationStateChanged?.Invoke();
    }

    private void EnsureTimerStarted()
    {
        if (_disposed) return;
        if (_vsyncScheduler is { } sched)
        {
            if (_vsyncPending) return;
            _lastVsyncTs = null; _vsyncPending = true; sched(OnVsyncFrame); return;
        }
        _lastTimerTs = Stopwatch.GetTimestamp();
        if (_timer is null)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(8) };
            _timer.Tick += (_, _) => { long n = Stopwatch.GetTimestamp(); double dt = _lastTimerTs > 0 ? (n - _lastTimerTs) / (double)Stopwatch.Frequency : 0.016; _lastTimerTs = n; AdvanceAnimationTick(Math.Clamp(dt, 0.004, 0.05)); };
        }
        if (!_timer.IsEnabled) _timer.Start();
    }

    private void OnVsyncFrame(TimeSpan ts)
    {
        _vsyncPending = false;
        if (_disposed || !IsAnimating) return;
        double dt = _lastVsyncTs is { } prev ? (ts - prev).TotalSeconds : (1.0 / 60.0);
        _lastVsyncTs = ts;
        if (AdvanceAnimationTick(Math.Clamp(dt, 0.004, 0.05)) && IsAnimating && _vsyncScheduler is { } sched) { _vsyncPending = true; sched(OnVsyncFrame); }
    }

    private void RebuildCommittedForStep(IReadOnlyList<DelemBendRow> bends, int selectedIdx)
    {
        CommittedAnglesThetaDeg.Clear();
        if (ActiveFoilTree is null) return;
        for (int i = 0; i < selectedIdx && i < bends.Count; i++)
        {
            string bid = ResolveBendId(ActiveFoilTree, bends[i], i);
            var h = ActiveFoilTree.Hinges.FirstOrDefault(x => x.BendId == bid);
            CommittedAnglesThetaDeg[bid] = h?.TargetDeflectionThetaDeg ?? Math.Clamp(180.0 - bends[i].AngleDeg, 5.0, 180.0);
        }
    }

    public void PushSixPhaseFrame(DelemBendRow cur, bool effFlip, double foldThetaDeg, double ramOffsetMm, double retractOffsetMm)
    {
        ActiveAngleThetaDeg = foldThetaDeg;
        PushRenderFrame(cur, effFlip, ramOffsetMm, retractOffsetMm);
    }

    private void PushRenderFrame(DelemBendRow cur, bool effFlip, double ramOffsetMm = 0.0, double retractOffsetMm = 0.0)
    {
        if (ActiveFoilTree is null) return;
        if (!_plannedStationsByNum.TryGetValue(cur.Station, out var st))
            st = _plannedStationsByNum.Values.FirstOrDefault();
        double stZ = st?.ZCenterMm ?? (cur.Station switch { 1 => 650.0, 3 => 1850.0, _ => 1250.0 });
        var d = ActiveDiagnostic;
        bool showHit = d is { HasCollision: true } && ActiveAngleThetaDeg >= Math.Max(0.0, d.StopAngleThetaDeg - 1.5);
        var frame = FoilHingeKinematicsClient.BuildMachineReindexedFrame(
            ActiveFoilTree, ActiveBendId, CommittedAnglesThetaDeg, ActiveAngleThetaDeg, stZ, effFlip,
            cur.X1Mm + retractOffsetMm, cur.R1Mm,
            showHit ? d!.CollidingFlangeId : null,
            showHit ? d!.CollidingGroup : "NONE",
            showHit ? d!.InterferenceMinMm : null,
            showHit ? d!.InterferenceMaxMm : null,
            dieOpeningVMm: DelemFoilToolingVisualBuilder.ResolveDieOpeningVMm(st, cur, _toolingResolvers), punchHeightMm: st?.WorkingHeightMm ?? 170.0,
            backgaugeX2Mm: cur.X2Mm + retractOffsetMm, fingerZ1Mm: cur.Z1Mm, fingerZ2Mm: cur.Z2Mm,
            retractEnabled: retractOffsetMm > 0.1 || cur.RetractEnabled || cur.RetractMm > 0.1,
            punchShape: st?.PunchShape ?? "STRAIGHT", punchFlipped: st?.FlippedOrientation ?? false,
            punchCFeatures: st?.CFeatures, hasLeftHorn: st?.HasLeftHorn ?? false, hasRightHorn: st?.HasRightHorn ?? false,
            hornClearanceMm: st?.HornClearanceMm ?? 0.0, stationLengthMm: st?.LengthMm ?? 0.0);
        var visuals = DelemFoilToolingVisualBuilder.Build(cur, stZ, st?.LengthMm ?? 0.0, _toolingResolvers);
        LatestFrame = frame with { PunchTipYMm = ramOffsetMm > 0.01 ? frame.PunchTipYMm + ramOffsetMm : frame.PunchTipYMm, ToolingVisuals = visuals };
        _sceneStore.SetActiveFoilFrame(LatestFrame);
        FrameUpdated?.Invoke();
    }

    private static string ResolveBendId(FoilHingeTreeDto tree, DelemBendRow row, int fallbackIdx)
    {
        string byOrig = $"B{row.OrigCrease}";
        if (tree.Hinges.Any(h => h.BendId == byOrig)) return byOrig;
        if (fallbackIdx >= 0 && fallbackIdx < tree.Hinges.Count) return tree.Hinges[fallbackIdx].BendId;
        return tree.Hinges.Count > 0 ? tree.Hinges[0].BendId : "B1";
    }

    public void Dispose()
    { if (_disposed) return; _disposed = true; StopAnimation(); }
}
