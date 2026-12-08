namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Delem DA-69S multi-bend 6-phase auto-execution &amp; automatic Re-index state machine
/// for <c>DM06-AUTO</c> (<c>START</c> continuous <c>1 → N</c> &amp; single-bend Foot-Pedal <c>▶ Chạy 6 Pha</c>)
/// and <c>DM07-MANUAL</c> (<c>hardware_authorized=false</c>).
/// </summary>
public sealed partial class DelemShellViewModel
{
    private bool _autoRunAllBends;
    private bool _autoRunUseTimer = true;
    private bool _partCycleCompleted;
    private BendCyclePhase _lastNotifiedPhase = BendCyclePhase.Idle;

    public bool IsAutoCycleAllBendsRunning => _autoRunAllBends && SixPhase.IsRunning;

    public void AttachAnimationFrameScheduler(Action<Action<TimeSpan>>? scheduler)
    {
        SixPhase.AttachAnimationFrameScheduler(scheduler);
        FoilSim.AttachAnimationFrameScheduler(scheduler);
    }

    public void TriggerSixPhaseCycle(bool useTimer = true)
    {
        if (!IsStartPermitted) return;
        PrepareNextPartIfCompleted();
        _autoRunAllBends = false;
        _autoRunUseTimer = useTimer;
        StartSixPhaseForCurrentBend(useTimer);
    }

    public void StartAutoAllBendsSixPhase(bool useTimer = true)
    {
        if (!IsStartPermitted) return;
        PrepareNextPartIfCompleted();
        _autoRunAllBends = true;
        _autoRunUseTimer = useTimer;
        StartSixPhaseForCurrentBend(useTimer);
    }

    public void StepSixPhaseCycle()
    {
        _autoRunAllBends = false;
        var b = CurrentBend;
        double sb = CurrentStepPhysics?.PredictedSpringbackDeg ?? 2.6;
        FoilSim.SyncToSelectedStep(Bends, SelectedBendIndex, PartFlipped, snapToTargetAngle: false);
        var t = SixPhase.StepNextPhase(Math.Clamp(180.0 - b.AngleDeg, 5.0, 175.0), b.OpeningMm, 6.0, b.RetractEnabled || b.RetractMm > 0.1, b.RetractMm, sb);
        _lastNotifiedPhase = t.Phase;
        CycleStatusText = t.Phase == BendCyclePhase.Idle ? "COMPLETED" : t.Code;
        RaiseChanged();
    }

    internal void StopSixPhaseAndFoil()
    {
        _autoRunAllBends = false;
        _lastNotifiedPhase = BendCyclePhase.Idle;
        SixPhase.Stop();
        FoilSim.StopAnimation();
    }

    internal void ResetPartCycleProgress()
    {
        _autoRunAllBends = false;
        _partCycleCompleted = false;
        _lastNotifiedPhase = BendCyclePhase.Idle;
    }

    private void PrepareNextPartIfCompleted()
    {
        if (Bends.Count == 0) return;
        if (_partCycleCompleted || (SelectedBendIndex >= Bends.Count - 1 && CycleDoneCount >= Bends.Count))
        {
            SelectedBendIndex = 0;
            CycleDoneCount = 0;
            _partCycleCompleted = false;
            CustomTrialMeasuredAngleDeg = null;
            SyncActiveSetupFilterToCurrentBend();
        }
    }

    private void StartSixPhaseForCurrentBend(bool useTimer)
    {
        var b = CurrentBend;
        double sb = CurrentStepPhysics?.PredictedSpringbackDeg ?? 2.6;
        FoilSim.SyncToSelectedStep(Bends, SelectedBendIndex, PartFlipped, snapToTargetAngle: false);
        _lastNotifiedPhase = BendCyclePhase.FastApproach;
        CycleStatusText = _autoRunAllBends ? "RUNNING_AUTO_SEQ" : "RUNNING_6PHASE";
        SixPhase.Start(Math.Clamp(180.0 - b.AngleDeg, 5.0, 175.0), b.OpeningMm, 6.0, b.RetractEnabled || b.RetractMm > 0.1, b.RetractMm, sb, useTimer);
        RaiseChanged();
    }

    private void OnSixPhaseTelemetry(SixPhaseBendCycleController.PhaseTelemetry t)
    {
        var b = CurrentBend;
        FoilSim.PushSixPhaseFrame(b, b.FlipPart ^ PartFlipped, t.FoldAngleThetaDeg, t.RamOffsetAbovePinchMm, t.BackgaugeRetractOffsetMm);
        _lastNotifiedPhase = t.Phase;
        RaiseTelemetryUpdated();
    }

    private void OnSixPhaseCompleted()
    {
        _lastNotifiedPhase = BendCyclePhase.Idle;
        if (Bends.Count == 0)
        {
            _autoRunAllBends = false;
            CycleStatusText = "COMPLETED";
            RaiseChanged();
            return;
        }

        int completedIdx = Math.Clamp(SelectedBendIndex, 0, Bends.Count - 1);
        CycleDoneCount = completedIdx + 1;

        if (completedIdx + 1 < Bends.Count)
        {
            SelectedBendIndex = completedIdx + 1;
            CustomTrialMeasuredAngleDeg = null;
            SyncActiveSetupFilterToCurrentBend();
            FoilSim.SyncToSelectedStep(Bends, SelectedBendIndex, PartFlipped, snapToTargetAngle: false);
            if (_autoRunAllBends && IsStartPermitted)
            {
                StartSixPhaseForCurrentBend(_autoRunUseTimer);
                return;
            }
            _autoRunAllBends = false;
            CycleStatusText = "COMPLETED";
            RaiseChanged();
            return;
        }

        // Completed final bend (N/N): keep finished 3D part visible and decrement stock counter once
        _autoRunAllBends = false;
        _partCycleCompleted = true;
        CycleDoneCount = Bends.Count;
        StockCount = Math.Max(0, StockCount - 1);
        CycleStatusText = "COMPLETED";
        FoilSim.SyncToSelectedStep(Bends, completedIdx, PartFlipped, snapToTargetAngle: true);
        RaiseChanged();
    }
}
