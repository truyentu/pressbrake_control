using static Pressbrake.Contracts.Transport.Smc606RegisterMap;

namespace Pressbrake.Transport.Smc606Modbus;

public sealed class VirtualPlcStateEngine
{
    private const int FastApproachUmS = 100_000, FastReturnUmS = 110_000, AuxSpeedUmS = 250_000;
    private readonly VirtualPlcVariantConfig _variant;
    private readonly object _gate = new();
    private readonly int[] _dds = new int[DdsMaxIndex + 1];
    private readonly int[] _cmdPosUm = new int[SlotCount], _actPosUm = new int[SlotCount], _recipe = new int[32];
    private int[] _retainPayload = [];
    private int _bootCounter = 1, _plcMonoMs, _frameSeq = 1, _plcAckSeq, _lastHostCmdSeq;
    private int _lastRecipeCommitSeq, _lastConfigCommitSeq, _hostCmdResult = HostCmdResult.Ok;
    private int _hostSimPedal = PedalCode.Released, _triggerMode = TriggerMode.OperatorPedal;
    private int _phase = CyclePhase.Idle, _subPhase = SubPhase.None, _resumeSubPhase = SubPhase.None;
    private int _retainRev = 1, _retainSyncState = ConfigSyncState.DefaultBoot, _prepMs, _dwellMs, _decompTargetYUm;
    private uint _hostSimRobotBits, _handshakeOut, _faultMask, _retainCrc32;
    private bool _stoppedEvidence = true, _stoLatched, _isHomed = true, _hasRecipe, _retractApplied, _pinchReleased;

    public VirtualPlcStateEngine(
        PlcFaultInjector? faultInjector = null,
        VirtualPlcVariantConfig? variantConfig = null)
    {
        _variant = variantConfig ?? VirtualPlcVariantConfig.Default7Axis;
        Faults = faultInjector ?? new PlcFaultInjector();
        Faults.AttachWarmRebootHandler(SimulateWarmReboot);
        int[] initPos = [200_000, 200_000, 100_000, 20_000, 300_000, 2_100_000, 0, 100_000, 20_000];
        for (int s = 0; s < initPos.Length; s++)
            if (_variant.IsSlotEnabled(s)) _cmdPosUm[s] = _actPosUm[s] = initPos[s];
        RefreshRegistersNoLock(Faults.Capture(), bumpFrameSeq: false);
    }

    public PlcFaultInjector Faults { get; }
    public VirtualPlcVariantConfig VariantConfig => _variant;

    public int[] ReadDdsRange(int startDds, int count)
    {
        lock (_gate) {
            int[] result = new int[count]; Array.Copy(_dds, startDds, result, 0, count);
            if (DdsTelemetryFrameSeqTail >= startDds && DdsTelemetryFrameSeqTail < startDds + count && Faults.ConsumeTornRead())
                result[DdsTelemetryFrameSeqTail - startDds] = _dds[DdsTelemetryFrameSeqHead] + 1;
            return result;
        }
    }

    public void WriteDdsRange(int startDds, ReadOnlySpan<int> values)
    {
        lock (_gate) {
            for (int i = 0; i < values.Length; i++) {
                int idx = startDds + i;
                if (idx == DdsCoreHeartbeatSeq || idx is >= 15 and <= 20 || idx is >= 300 and <= 459 || idx is >= 500 and <= 744) _dds[idx] = values[i];
            }
            var inj = Faults.Capture();
            if (_dds[DdsHostSimPedalCode] is >= 1 and <= 4) _hostSimPedal = _dds[DdsHostSimPedalCode];
            _hostSimRobotBits = unchecked((uint)_dds[DdsHostSimRobotBits]);
            ProcessCommitsAndCommandsNoLock(inj); EvaluateSafetyNoLock(inj, ResolvePedal(inj)); RefreshRegistersNoLock(inj, bumpFrameSeq: true);
        }
    }

    public void SimulateWarmReboot()
    {
        lock (_gate) {
            _bootCounter++; _phase = CyclePhase.Idle; _subPhase = _resumeSubPhase = SubPhase.None;
            _stoppedEvidence = true; _stoLatched = false; _faultMask = _handshakeOut = 0u;
            _lastHostCmdSeq = _lastRecipeCommitSeq = _lastConfigCommitSeq = _plcAckSeq = 0; _hostCmdResult = HostCmdResult.Ok;
            Array.Clear(_dds, DdsHostCmdCode, 7); _dds[DdsRecipeCommitCmdSeq] = _dds[DdsConfigCommitCmdSeq] = 0;
            RefreshRegistersNoLock(Faults.Capture(), bumpFrameSeq: true);
        }
    }

    public void StepTick(int dtMs = 2)
    {
        if (dtMs <= 0) throw new ArgumentOutOfRangeException(nameof(dtMs), "dtMs must be > 0.");
        lock (_gate) {
            _plcMonoMs = unchecked(_plcMonoMs + dtMs); var inj = Faults.Capture();
            ProcessCommitsAndCommandsNoLock(inj); int pedal = ResolvePedal(inj); EvaluateSafetyNoLock(inj, pedal);
            if (_phase != CyclePhase.FaultStopped) AdvanceCycleFsmNoLock(dtMs, pedal, inj.RobotInputBits | _hostSimRobotBits);
            RefreshRegistersNoLock(inj, bumpFrameSeq: true);
        }
    }

    private void ProcessCommitsAndCommandsNoLock(PlcInjectorSnapshot inj)
    {
        int recSeq = _dds[DdsRecipeCommitCmdSeq], cfgSeq = _dds[DdsConfigCommitCmdSeq], cmdSeq = _dds[DdsHostCmdSeq];
        if (recSeq != 0 && recSeq != _lastRecipeCommitSeq) { _lastRecipeCommitSeq = recSeq; CommitRecipeNoLock(recSeq); }
        if (cfgSeq != 0 && cfgSeq != _lastConfigCommitSeq) { _lastConfigCommitSeq = cfgSeq; CommitConfigNoLock(cfgSeq); }
        if (cmdSeq == 0 || cmdSeq == _lastHostCmdSeq) return;
        _lastHostCmdSeq = cmdSeq;
        _hostCmdResult = RunHostCmdNoLock(_dds[DdsHostCmdCode], _dds[DdsHostCmdParam0], _dds[DdsHostCmdParam1], inj);
        if (_hostCmdResult == HostCmdResult.Ok) _plcAckSeq = cmdSeq;
    }

    private void CommitRecipeNoLock(int seq)
    {
        if (!_stoppedEvidence) { _hostCmdResult = HostCmdResult.AxisMoving; return; }
        int[] buf = new int[31]; buf[0] = _dds[DdsRecipeSeqId];
        Array.Copy(_dds, DdsRecipeTriggerMode, buf, 1, 30);
        uint crc = DintRegisterCodec.ComputeDintCrc32(buf) ^ (Faults.ConsumeCorruptNextStagedCrc() ? 0xFFu : 0u);
        if (crc != unchecked((uint)_dds[DdsRecipeExpectedCrc32]))
        { _faultMask |= FaultBits.RecipeCrcFault; _hostCmdResult = HostCmdResult.RecipeCrcMismatch; return; }
        Array.Copy(_dds, DdsRecipeSeqId, _recipe, 0, 32);
        _triggerMode = _recipe[2]; _hasRecipe = true; _faultMask &= ~FaultBits.RecipeCrcFault;
        _hostCmdResult = HostCmdResult.Ok; _plcAckSeq = seq;
    }

    private void CommitConfigNoLock(int seq)
    {
        if (!_stoppedEvidence) { _retainSyncState = ConfigSyncState.RejectedMoving; _hostCmdResult = HostCmdResult.AxisMoving; return; }
        int rev = _dds[DdsConfigRevision], cnt = _dds[DdsConfigPayloadDintCount];
        if (rev < 1 || cnt is < 1 or > ConfigPayloadMaxDints)
        { _retainSyncState = ConfigSyncState.RejectedInvalid; _hostCmdResult = HostCmdResult.ConfigLengthInvalid; return; }
        uint crc = DintRegisterCodec.ComputeDintCrc32(_dds.AsSpan(DdsConfigPayloadDintsBase, cnt)) ^ (Faults.ConsumeCorruptNextStagedCrc() ? 0xFFu : 0u);
        if (crc != unchecked((uint)_dds[DdsConfigExpectedCrc32]))
        { _retainSyncState = ConfigSyncState.RejectedCrc; _faultMask |= FaultBits.ConfigCrcFault; _hostCmdResult = HostCmdResult.ConfigCrcMismatch; return; }
        _retainPayload = _dds[DdsConfigPayloadDintsBase..(DdsConfigPayloadDintsBase + cnt)];
        _retainRev = rev; _retainCrc32 = crc;
        if (_dds[DdsConfigRehomeRequired] != 0) _isHomed = false;
        _retainSyncState = _isHomed ? ConfigSyncState.RetainVerified : ConfigSyncState.RehomePending;
        _faultMask &= ~FaultBits.ConfigCrcFault; _hostCmdResult = HostCmdResult.Ok; _plcAckSeq = seq;
    }

    private int RunHostCmdNoLock(int cmd, int p0, int p1, PlcInjectorSnapshot inj)
    {
        if (cmd == HostCmd.Heartbeat) return HostCmdResult.Ok;
        if (cmd == HostCmd.StartCycle) {
            if (_stoLatched) return HostCmdResult.StoLatched;
            if (!_isHomed) return HostCmdResult.AxesNotHomed;
            if (!_hasRecipe) return HostCmdResult.InvalidParameters;
            if (_phase is not (CyclePhase.Idle or CyclePhase.Completed or CyclePhase.Stopped)) return HostCmdResult.CycleBusy;
            _phase = CyclePhase.Preparing; _subPhase = _resumeSubPhase = SubPhase.None;
            _stoppedEvidence = _retractApplied = _pinchReleased = false; _prepMs = 0; _handshakeOut = 0u; return HostCmdResult.Ok;
        }
        if (cmd == HostCmd.RequestStop) {
            if (!_stoLatched) { _phase = CyclePhase.Stopped; _stoppedEvidence = true; _resumeSubPhase = 0; _handshakeOut = 0u; }
            return HostCmdResult.Ok;
        }
        if (cmd == HostCmd.ResetFaults) {
            int pedal = ResolvePedal(inj);
            if (!_stoppedEvidence || pedal != PedalCode.Released || inj.EvaluateSafetyFaults(pedal, checkAopd: true) != 0u) return HostCmdResult.ResetPreconditionFailed;
            _stoLatched = false; _faultMask = _handshakeOut = 0u; _phase = CyclePhase.Idle; _subPhase = _resumeSubPhase = SubPhase.None; return HostCmdResult.Ok;
        }
        if (cmd == HostCmd.HomeAllAxes) {
            if (!_stoppedEvidence) return HostCmdResult.AxisMoving;
            if (_stoLatched) return HostCmdResult.StoLatched;
            _isHomed = true; if (_retainSyncState == ConfigSyncState.RehomePending) _retainSyncState = ConfigSyncState.RetainVerified; return HostCmdResult.Ok;
        }
        if (cmd != HostCmd.JogAxis) return HostCmdResult.UnknownCommand;
        if (!_stoppedEvidence) return HostCmdResult.AxisMoving;
        if (p0 is 0 or 1) return HostCmdResult.IndependentYJogForbidden;
        if (p0 == -1)
        {
            _cmdPosUm[0] = _actPosUm[0] = p1;
            if (_variant.DualScrewMode) _cmdPosUm[1] = _actPosUm[1] = p1;
            return HostCmdResult.Ok;
        }
        if (p0 is < 0 or >= SlotCount || !_variant.IsSlotEnabled(p0)) return HostCmdResult.InvalidParameters;
        _cmdPosUm[p0] = _actPosUm[p0] = p1; return HostCmdResult.Ok;
    }

    private void EvaluateSafetyNoLock(PlcInjectorSnapshot inj, int pedal)
    {
        uint f = inj.EvaluateSafetyFaults(pedal, _phase == CyclePhase.Bending && _subPhase is SubPhase.FastApproach or SubPhase.MuteTransition);
        if (f == 0u) return;
        _faultMask |= f; _stoLatched = _stoppedEvidence = true; _phase = CyclePhase.FaultStopped; _subPhase = SubPhase.None; _handshakeOut = 0u;
    }

    private void AdvanceCycleFsmNoLock(int dtMs, int pedal, uint robotIn)
    {
        bool robot = _triggerMode == TriggerMode.RobotAutoCell;
        if (_phase == CyclePhase.Completed) { _phase = CyclePhase.Idle; return; }
        if (_phase == CyclePhase.StopRequested) { _phase = CyclePhase.Stopped; _stoppedEvidence = true; return; }
        if (_phase == CyclePhase.Stopped && _resumeSubPhase != SubPhase.None) {
            if (robot ? (robotIn & HandshakeBits.RobotPermitApproach) != 0 : pedal == PedalCode.DownBend)
            { _phase = CyclePhase.Bending; _subPhase = _resumeSubPhase; _stoppedEvidence = false; }
            return;
        }
        if (_phase == CyclePhase.Preparing) {
            if ((_prepMs += dtMs) < 10) return;
            for (int s = 2; s < SlotCount; s++) if (_variant.IsSlotEnabled(s)) _cmdPosUm[s] = _recipe[16 + s];
            _phase = CyclePhase.Positioning; return;
        }
        if (_phase == CyclePhase.Positioning) {
            bool ready = true;
            for (int s = 2; s < SlotCount; s++) if (_variant.IsSlotEnabled(s)) ready &= MoveAxisToward(s, _cmdPosUm[s], AuxSpeedUmS, dtMs);
            if (ready) { _phase = CyclePhase.Bending; _subPhase = SubPhase.WaitLoadAndTrigger; _handshakeOut = HandshakeBits.ReadyToLoad; }
            return;
        }
        if (_phase == CyclePhase.Returning) {
            if (MoveRamToward(_recipe[11], _recipe[11], FastReturnUmS, dtMs))
            { _phase = CyclePhase.Completed; _subPhase = _resumeSubPhase = SubPhase.None; _stoppedEvidence = true; }
            return;
        }
        if (_phase != CyclePhase.Bending) return;
        bool activeDown = _subPhase is SubPhase.FastApproach or SubPhase.MuteTransition or SubPhase.BendingPress;
        if (activeDown && ((!robot && pedal != PedalCode.DownBend)
            || (robot && _subPhase != SubPhase.BendingPress && (robotIn & HandshakeBits.RobotPermitApproach) == 0)))
        { _resumeSubPhase = _subPhase; _phase = CyclePhase.StopRequested; return; }
        AdvanceBendingSubPhaseNoLock(dtMs, pedal, robotIn, robot);
    }

    private void AdvanceBendingSubPhaseNoLock(int dtMs, int pedal, uint robotIn, bool robot)
    {
        int pressUmS = Math.Max(1, _recipe[7]), decompUmS = Math.Max(1, _recipe[10]);
        uint h1 = HandshakeBits.PartSeated | HandshakeBits.RobotPermitApproach;
        if (_subPhase == SubPhase.WaitLoadAndTrigger && (robot ? (robotIn & h1) == h1 : pedal == PedalCode.DownBend))
        { _handshakeOut = 0u; _subPhase = SubPhase.FastApproach; }
        else if (_subPhase == SubPhase.FastApproach && MoveRamToward(_recipe[3], _recipe[3], FastApproachUmS, dtMs)) _subPhase = SubPhase.MuteTransition;
        else if (_subPhase == SubPhase.MuteTransition && MoveRamToward(_recipe[4], _recipe[4], pressUmS, dtMs))
        { _subPhase = SubPhase.PinchPointClamp; _handshakeOut = HandshakeBits.AtPinchPoint; }
        else if (_subPhase == SubPhase.PinchPointClamp)
        {
            if (!_retractApplied && _recipe[6] > 0) { _cmdPosUm[2] += _recipe[6]; _actPosUm[2] = _cmdPosUm[2]; _retractApplied = true; }
            if (robot) { if ((robotIn & HandshakeBits.RobotReadyToBend) != 0) { _handshakeOut = 0u; _subPhase = SubPhase.BendingPress; } }
            else if (_recipe[5] == 0 || (_pinchReleased && pedal == PedalCode.DownBend)) { _handshakeOut = 0u; _subPhase = SubPhase.BendingPress; }
            else if (pedal != PedalCode.DownBend) _pinchReleased = true;
        }
        else if (_subPhase == SubPhase.BendingPress && MoveRamToward(_recipe[16], _recipe[17], pressUmS, dtMs)) { _dwellMs = 0; _subPhase = SubPhase.Dwell; }
        else if (_subPhase == SubPhase.Dwell && (_dwellMs += dtMs) >= Math.Max(0, _recipe[8]))
        { _subPhase = SubPhase.WaitUnloadHold; _handshakeOut = HandshakeBits.AtBdcWaitGrip; }
        else if (_subPhase == SubPhase.WaitUnloadHold && (!robot || (robotIn & HandshakeBits.RobotHoldingPart) != 0))
        { _handshakeOut = 0u; _decompTargetYUm = _actPosUm[0] + Math.Max(0, _recipe[9]); _subPhase = SubPhase.Decompression; }
        else if (_subPhase == SubPhase.Decompression && MoveRamToward(_decompTargetYUm, _decompTargetYUm, decompUmS, dtMs))
        { _phase = CyclePhase.Returning; _subPhase = SubPhase.FastReturn; }
    }

    private bool MoveRamToward(int y1, int y2, int speedUmS, int dtMs)
        => _variant.DualScrewMode
            ? MoveAxisToward(0, y1, speedUmS, dtMs) & MoveAxisToward(1, y2, speedUmS, dtMs)
            : MoveAxisToward(0, y1, speedUmS, dtMs);
    private int ResolvePedal(PlcInjectorSnapshot inj) => inj.PedalEmergencyStop ? PedalCode.EmergencyStop : (inj.OverridePedalCode ?? _hostSimPedal);

    private bool MoveAxisToward(int slot, int targetUm, int speedUmS, int dtMs)
    {
        _cmdPosUm[slot] = targetUm;
        int step = Math.Max(1, (int)Math.Round(speedUmS * (dtMs / 1000.0))), diff = targetUm - _actPosUm[slot];
        if (Math.Abs(diff) <= step) { _actPosUm[slot] = targetUm; return true; }
        _actPosUm[slot] += Math.Sign(diff) * step; return false;
    }

    private void RefreshRegistersNoLock(PlcInjectorSnapshot inj, bool bumpFrameSeq)
    {
        if (bumpFrameSeq) _frameSeq = unchecked(_frameSeq + 1);
        _dds[DdsMagicHeader] = MagicHeaderValue; _dds[DdsMapSchemaVersion] = MapSchemaVersion;
        _dds[DdsBootCounter] = _bootCounter; _dds[DdsPlcAckSeq] = _plcAckSeq;
        _dds[DdsCyclePhaseCode] = _phase; _dds[DdsSubPhaseCode] = _subPhase;
        _dds[DdsTriggerModeCode] = _triggerMode; _dds[DdsPedalStateCode] = ResolvePedal(inj);
        uint safe = (_stoppedEvidence ? SafetyFlags.StoppedEvidence : 0u) | (_isHomed ? SafetyFlags.AllAxesHomed : 0u)
            | SafetyFlags.HeartbeatHealthy
            | (_variant.LinearScaleActive ? SafetyFlags.LinearScaleActive : 0u)
            | (_variant.DualScrewMode ? SafetyFlags.DualScrewMode : 0u)
            | (_stoLatched ? SafetyFlags.SafetyStoLatched : 0u) | (inj.EStopActive ? SafetyFlags.EStopActive : 0u)
            | (inj.AopdBeamBlocked ? SafetyFlags.AopdBeamBlocked : 0u);
        _dds[DdsSafetyFlags] = unchecked((int)safe); _dds[DdsActiveFaultBitmask] = unchecked((int)_faultMask);
        _dds[DdsAutomationHandshakeBits] = unchecked((int)(_handshakeOut | inj.RobotInputBits | _hostSimRobotBits));
        _dds[DdsY1Y2SkewNm] = inj.InjectedSkewNm; _dds[DdsTelemetryFrameSeqHead] = _frameSeq;
        _dds[DdsSchemaFingerprintCrc32] = unchecked((int)SchemaFingerprintCrc32);
        _dds[DdsHostCmdResultCode] = _hostCmdResult; _dds[DdsPlcMonoMs] = _plcMonoMs;
        for (int s = 0; s < SlotCount; s++)
        {
            int b = AxisTelemetryDdsIndex(s, 0);
            bool enabled = _variant.IsSlotEnabled(s);
            _dds[b + AxisOffsetCmdPosUm] = enabled ? _cmdPosUm[s] : 0;
            _dds[b + AxisOffsetActPosUm] = enabled ? _actPosUm[s] : 0;
            _dds[b + AxisOffsetMotorEquivUm] = enabled ? _actPosUm[s] + (s == 0 ? inj.InjectedBeltSlipUm : 0) : 0;
            _dds[b + AxisOffsetAxisStateCode] = !enabled ? AxisState.Disabled
                : (_stoLatched ? AxisState.ErrorStop : (_stoppedEvidence ? AxisState.Standstill : AxisState.DiscreteMotion));
            _dds[b + AxisOffsetSlotFlags] = enabled
                ? unchecked((int)(SlotFlags.Enabled | SlotFlags.Mapped | SlotFlags.ServoOn | (_isHomed ? SlotFlags.Homed : 0u))) : 0;
        }
        _dds[DdsTelemetryFrameSeqTail] = _frameSeq; _dds[DdsConfigReadbackActiveRevision] = _retainRev;
        _dds[DdsConfigReadbackActiveCrc32] = unchecked((int)_retainCrc32); _dds[DdsConfigReadbackSyncState] = _retainSyncState;
    }
}
