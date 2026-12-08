using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Pages;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed partial class KioskShellViewModel
{
    internal double? GetLastRawAxisMm(string axisId) { lock (_sync) return _lastRawAxis.GetValueOrDefault(axisId); }

    internal PendingStopRecord RecordLocalStopRequest(string scope = "ALL_AXES")
    {
        PendingStopRecord r;
        lock (_sync)
        {
            r = new($"STOP-{++_stopSeq:D4}", _sessionEpoch, scope, _simSeq, NowMonoMs);
            _pendingStop = r;
            _stopState = "STOP_REQUESTED";
        }
        RaiseShellChanged();
        return r;
    }

    public bool ConfirmCorrelatedStopEvidence(
        long seq, string sessionEpoch, bool stopped, bool anyMoving, string? stopId = null, string? scope = null)
    {
        bool ok = false;
        lock (_sync)
        {
            CheckStopTimeoutNoLock();
            if (!IsCoreDisconnected && _stopState == "STOP_REQUESTED" && _pendingStop is { } ps &&
                sessionEpoch == _sessionEpoch && ps.SessionEpoch == _sessionEpoch &&
                seq > ps.MinSeq && stopped && !anyMoving &&
                (stopId is null || stopId == ps.StopId) &&
                (scope is null || scope == ps.Scope || scope == "ALL"))
            {
                _simSeq = Math.Max(_simSeq, seq);
                _pendingStop = null;
                _stopState = "STOPPED";
                ok = true;
            }
        }
        if (ok) RaiseShellChanged();
        return ok;
    }

    public async Task<bool> RequestCorrelatedStopAsync(string scope = "ALL_AXES", CancellationToken ct = default)
    {
        var rec = RecordLocalStopRequest(scope);
        if (!IsCoreDisconnected && !HasPendingUnknown && TryBeginIpcBusy())
        {
            try
            {
                _ = await IpcClient.SendCommandAsync(
                    "TransportCommand", "{\"operation\":\"RequestStop\",\"parametersJson\":\"{}\"}", ct: ct);
                lock (_sync)
                {
                    if (_pendingStop?.StopId == rec.StopId)
                        _pendingStop = _pendingStop with { MinSeq = Math.Max(_pendingStop.MinSeq, _simSeq) };
                }
            }
            finally { EndIpcBusy(); }
        }
        return true;
    }

    public bool TryIngestSimFrame(SimStatusFrame? frame, out string? errorCode)
    {
        if (frame is null || IsCoreDisconnected) { errorCode = IpcProtocolV1.CoreDisconnectedCode; return false; }
        long now = NowMonoMs;
        lock (_sync)
        {
            CheckStopTimeoutNoLock();
            if (frame.SessionEpoch != _sessionEpoch) { errorCode = "SESSION_EPOCH_MISMATCH"; return false; }
            if (frame.ClockDomain != "SIM_MONOTONIC" || frame.Source != "SIM-MAP-1")
            { errorCode = "FRAME_SOURCE_OR_CLOCK_INVALID"; return false; }
            if (frame.SampledAtMs <= 0 || frame.ReceivedAtMs <= 0 || frame.SampledAtMs > now ||
                frame.ReceivedAtMs > now || frame.SampledAtMs > frame.ReceivedAtMs)
            { errorCode = "FRAME_FUTURE_OR_INVALID_TIME"; return false; }
            if (frame.Sequence <= _simSeq) { errorCode = "FRAME_REPLAY_OR_OUT_OF_ORDER"; return false; }
            if (frame.Axes is null || IsMalformedSimFrame(frame)) { errorCode = "FRAME_MALFORMED_FIELD"; return false; }

            bool sy = _profileCode == "Y";
            var normAxes = new List<SimAxisSample>(6);
            foreach (var a in frame.Axes)
            {
                if (sy && a.AxisId == "Y2")
                {
                    if (a.Quality != "UNMAPPED") { errorCode = "PROFILE_AXIS_SET_MISMATCH"; return false; }
                    continue;
                }
                normAxes.Add(sy && a.AxisId == "Y1" && frame.Axes.All(x => x.AxisId != "Y")
                    ? a with { AxisId = "Y" } : a);
            }
            var reqSet = sy ? SingleAxes : DualAxes;
            if (normAxes.Count != reqSet.Length || reqSet.Any(r => normAxes.All(a => a.AxisId != r)))
            { errorCode = "PROFILE_AXIS_SET_MISMATCH"; return false; }

            foreach (var a in normAxes) if (a.EncoderMm is double enc) _lastRawAxis[a.AxisId] = enc;
            _simFrame = frame with
            {
                Axes = normAxes,
                DigitalInputs = frame.DigitalInputs ?? DefDi,
                DigitalOutputs = frame.DigitalOutputs ?? DefDo,
                AnalogInputs = frame.AnalogInputs ?? DefAi,
                AnalogOutputs = frame.AnalogOutputs ?? DefAo
            };
            _simSeq = frame.Sequence;
            errorCode = null;
            if (frame.IsCorrelatedStopEvidence && _stopState == "STOP_REQUESTED" && _pendingStop is { } ps &&
                ps.SessionEpoch == _sessionEpoch && now - frame.SampledAtMs <= 1_000 &&
                frame.Sequence > ps.MinSeq && frame.StoppedEvidence && !normAxes.Any(a => a.Moving) &&
                (frame.CorrelatedStopId is null || frame.CorrelatedStopId == ps.StopId) &&
                (frame.StopScope is null || frame.StopScope == ps.Scope || frame.StopScope == "ALL"))
            { _pendingStop = null; _stopState = "STOPPED"; }
        }
        RaiseShellChanged();
        return true;
    }

    private static bool IsMalformedSimFrame(SimStatusFrame frame)
        => string.IsNullOrWhiteSpace(frame.SequencerPhase) || frame.Axes is null ||
           frame.Axes.Any(a => a is null || string.IsNullOrWhiteSpace(a.AxisId) ||
               string.IsNullOrWhiteSpace(a.Source) || string.IsNullOrWhiteSpace(a.Unit) ||
               !ValidQuals.Contains(a.Quality, StringComparer.Ordinal) ||
               (a.CommandMm is double c && !double.IsFinite(c)) ||
               (a.EncoderMm is double e && !double.IsFinite(e)) ||
               (a.ToleranceMm is double t && !double.IsFinite(t))) ||
           frame.Axes.Select(a => a.AxisId).Distinct(StringComparer.Ordinal).Count() != frame.Axes.Count ||
           BadIo(frame.DigitalInputs) || BadIo(frame.DigitalOutputs) ||
           BadAn(frame.AnalogInputs) || BadAn(frame.AnalogOutputs);

    private static bool BadIo(IReadOnlyList<SimIoSample>? l)
        => l is not null && (l.Any(d => d is null || string.IsNullOrWhiteSpace(d.ChannelId) ||
            string.IsNullOrWhiteSpace(d.Source) || !ValidQuals.Contains(d.Quality, StringComparer.Ordinal)) ||
            l.Select(d => d.ChannelId).Distinct(StringComparer.Ordinal).Count() != l.Count);

    private static bool BadAn(IReadOnlyList<SimAnalogSample>? l)
        => l is not null && (l.Any(a => a is null || string.IsNullOrWhiteSpace(a.ChannelId) ||
            string.IsNullOrWhiteSpace(a.Source) || string.IsNullOrWhiteSpace(a.Unit) ||
            !ValidQuals.Contains(a.Quality, StringComparer.Ordinal) || (a.Value is double v && !double.IsFinite(v))) ||
            l.Select(a => a.ChannelId).Distinct(StringComparer.Ordinal).Count() != l.Count);

    private void CheckStopTimeoutNoLock()
    {
        if (_stopState == "STOP_REQUESTED" && _pendingStop is { } ps && NowMonoMs - ps.RequestedAtMs > 2_000)
        { _stopState = "UNKNOWN_TIMEOUT"; _pendingStop = null; }
    }

    private void ResetEpochStopAndRawNoLock()
    {
        _lastRawAxis.Clear();
        if (_stopState == "STOPPED") _stopState = "NONE";
        else if (_stopState == "STOP_REQUESTED") { _stopState = "UNKNOWN_TIMEOUT"; _pendingStop = null; }
    }

    private void UpdateEpochNoLock(bool disc, string? boot)
    {
        if (disc != _lastDisc || (!disc && boot is not null && boot != _lastBoot))
        {
            _lastDisc = disc;
            if (!disc) { _lastBoot = boot; _simSeq = 0; _simFrame = null; }
            ResetEpochStopAndRawNoLock();
            _sessionEpoch = $"SIM-EPOCH-{++_epochSeq}";
        }
    }

    private static string MapSnapPhase(string p) => p switch
    {
        "Idle" or "Stopped" => "IDLE", "Preparing" => "APPROACH", "Positioning" => "POSITIONING",
        "Bending" => "BEND", "Dwell" => "DWELL", "Returning" => "RETURN",
        "Completed" => "COMPLETE", "Faulted" => "FAULT", _ => "UNMAPPED_PHASE"
    };

    private void OnIpcStateChanged()
    {
        lock (_sync) UpdateEpochNoLock(IsCoreDisconnected, LatestSnapshot?.CurrentBootId);
        SyncFromSnapshot();
        RaiseShellChanged();
    }

    private void SyncFromSnapshot()
    {
        if (LatestSnapshot is not { } s) return;
        lock (_sync)
        {
            UpdateEpochNoLock(IsCoreDisconnected, s.CurrentBootId);
            var key = (s.CurrentBootId, s.SnapshotRevision);
            if (_lastSyncedSnap == key) return;
            string nextProf = s.Profile.Kind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
            if (_profileCode != nextProf)
            {
                _profileCode = nextProf;
                _sessionEpoch = $"SIM-EPOCH-{++_epochSeq}";
                _simSeq = 0;
                _simFrame = null;
                ResetEpochStopAndRawNoLock();
            }
            _lastSyncedSnap = key;
            _operatingMode = s.OperatingMode;
            if (!IsCoreDisconnected && s.LatestTelemetry is { } tf && tf.Sequence > _simSeq)
            {
                bool sy = _profileCode == "Y";
                bool moving = tf.CyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning";
                var axes = tf.Axes.Where(a => !(sy && a.AxisId == "Y2"))
                    .Select(a => new SimAxisSample(sy && a.AxisId == "Y1" ? "Y" : a.AxisId, a.CommandMm, a.EncoderMm, a.Quality, true, moving))
                    .ToArray();
                foreach (var a in axes) if (a.EncoderMm is double enc) _lastRawAxis[a.AxisId] = enc;
                _simFrame = new(
                    _sessionEpoch, tf.Sequence, tf.SourceMonoMs, tf.ReceiveMonoMs, "SIM-MAP-1",
                    tf.ClockQuality == "VALID_SIM" ? "SIM_MONOTONIC" : tf.ClockQuality,
                    MapSnapPhase(tf.CyclePhase), tf.StoppedEvidence, axes, DefDi, DefDo, DefAi, DefAo);
                _simSeq = tf.Sequence;
            }
        }
        if (s.ParametersQuit is { } pq) SyncDemoParamsFromSnapshot(pq);
        if (CurrentRole != UserRole.Service && MachineSettingsState is { IsDirty: true } ms)
        { ms.DiscardAll(); ms.ActiveSection = "OVERVIEW"; }
        Catalog.SyncFromSnapshot(s, CurrentProfileCode);
        Tools.SyncFromSnapshot(s); Materials.SyncFromSnapshot(s); Messages.SyncFromSnapshot(s);
        (CurrentPageViewModel as Pb11CustomizationViewModel)?.SyncProfileIfClean();
    }

    private void SyncDemoParamsFromSnapshot(ParametersQuitStateDto pq)
    {
        var curRt = GetOrInitRuntimeDemo();
        var curSt = GetOrInitStoredDemo();
        if ((pq.DemoLabel, pq.DemoTimeoutMs, pq.DemoModeEnum) == (curRt.DemoLabel, curRt.DemoTimeoutMs, curRt.DemoModeEnum))
            return;
        long nextRev = (pq.DemoLabel, pq.DemoTimeoutMs, pq.DemoModeEnum) == (curSt.DemoLabel, curSt.DemoTimeoutMs, curSt.DemoModeEnum)
            ? curSt.DemoRevision : Math.Max(curRt.DemoRevision, curSt.DemoRevision) + 1;
        KnownRuntimeDemo = new(pq.DemoLabel, pq.DemoTimeoutMs, pq.DemoModeEnum, nextRev);
        if ((pq.DemoLabel, pq.DemoTimeoutMs, pq.DemoModeEnum) != (curSt.DemoLabel, curSt.DemoTimeoutMs, curSt.DemoModeEnum))
            KnownStoredDemo = KnownRuntimeDemo;
        else if (!pq.RestartRequired && KnownDemoStage is "VERIFY_REQUIRED" or "RESTART_REQUIRED")
            KnownDemoStage = "VERIFIED_SIM";
    }
}
