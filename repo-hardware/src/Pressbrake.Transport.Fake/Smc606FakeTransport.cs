using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Transport.Fake;

public sealed class Smc606FakeTransport : ITransport
{
    private const int MaxCachedTokens = 4096;
    private const double PrepDurationMs = 20.0, PosEps = 1e-9;
    private static readonly string[] CanonicalAxes = ["Y1", "Y2", "X", "R", "Z1", "Z2"];
    private static readonly int[] BackgaugeIndices = [2, 3, 4, 5];

    private enum MotionKind { None, Cycle, Jog }
    private sealed record CachedEntry(long Seq, string SessionId, string Op, string ParamsJson, TransportReceipt Receipt);

    private readonly object _gate = new();
    private readonly bool[] _mapped = new bool[Smc606ContractConstants.EncoderChannelCount];
    private readonly double[] _commandMm = new double[Smc606ContractConstants.EncoderChannelCount];
    private readonly double[] _baseEncoderMm = new double[Smc606ContractConstants.EncoderChannelCount];
    private readonly double[] _encoderOffsetMm = new double[Smc606ContractConstants.EncoderChannelCount];
    private readonly double[] _cycleBackgaugeTargets = new double[Smc606ContractConstants.EncoderChannelCount];
    private readonly Dictionary<string, CachedEntry> _tokenCache = new(StringComparer.Ordinal);
    private readonly Queue<string> _tokenOrder = new();
    private readonly List<string> _activeFaultCodes = [];
    private readonly Smc606ConfigStagingSimulator _cfgSim = new();

    private long _currentMonoMs, _bootCounter, _lastCmdSeq, _lastAckSeq, _telemetrySeq, _lastHeartbeatMonoMs;
    private bool _heartbeatHealthy = true, _safetyStoLatched, _stoppedEvidence = true, _linkDisconnected;
    private PedalState _pedal = PedalState.Released;
    private string _cyclePhase = "Idle";
    private MotionKind _motionKind = MotionKind.None;
    private double _prepRemainingMs, _decelRemainingMs, _cycleTargetDepthMm, _cycleReturnMm;

    public Smc606FakeTransport(Smc606FakeOptions? options = null)
    {
        Options = options ?? new Smc606FakeOptions();
        _bootCounter = Options.InitialBootCounter;
        _mapped[0] = true;
        _mapped[1] = Options.Profile == MachineProfileKind.DualY1Y2;
        for (var i = 2; i < CanonicalAxes.Length; i++)
            _mapped[i] = Options.MappedOptionalAxes.Contains(CanonicalAxes[i], StringComparer.Ordinal);
    }

    public Smc606FakeOptions Options { get; }
    public long CurrentMonoMs { get { lock (_gate) return _currentMonoMs; } }

    public Smc606StateSnapshotDto GetControllerSnapshot()
    {
        lock (_gate) return new(_bootCounter, _lastCmdSeq, _lastAckSeq, _heartbeatHealthy, _safetyStoLatched, _pedal, ComputeSkewMm(), _activeFaultCodes.ToArray());
    }

    public Smc606PlcConfigReadbackDto GetPlcConfigReadback() { lock (_gate) return _cfgSim.Readback(); }

    public void SimulateControllerReboot()
    {
        lock (_gate)
        {
            _bootCounter++; _stoppedEvidence = true; _prepRemainingMs = _decelRemainingMs = 0.0;
            _lastCmdSeq = _lastAckSeq = 0L; _tokenCache.Clear(); _tokenOrder.Clear(); _pedal = PedalState.Released;
            ClearLatchedFaultsAndSetIdle(); SnapCommandsToBaseEncoder(); CheckDualYSkew();
        }
    }

    public void SimulateLinkDrop(bool disconnected) { lock (_gate) _linkDisconnected = disconnected; }

    public void InjectEncoderOffset(string axisId, double offsetMm)
    {
        if (!double.IsFinite(offsetMm)) throw new ArgumentOutOfRangeException(nameof(offsetMm), offsetMm, "Encoder offset must be finite.");
        ArgumentNullException.ThrowIfNull(axisId);
        lock (_gate)
        {
            var idx = Array.IndexOf(CanonicalAxes, axisId);
            if (idx < 0 || !_mapped[idx]) throw new ArgumentException($"Axis '{axisId}' is unknown or unmapped.", nameof(axisId));
            _encoderOffsetMm[idx] = offsetMm;
            CheckDualYSkew();
        }
    }

    public void AdvanceTime(long deltaMs)
    {
        if (deltaMs < 0) throw new ArgumentOutOfRangeException(nameof(deltaMs), deltaMs, "Delta time must be >= 0.");
        lock (_gate)
        {
            if (deltaMs > long.MaxValue - _currentMonoMs)
                throw new ArgumentOutOfRangeException(nameof(deltaMs), deltaMs, "Monotonic clock overflow.");

            if (_heartbeatHealthy && IsActiveMotionOrCycle())
            {
                var elapsed = _currentMonoMs - _lastHeartbeatMonoMs;
                var allowedMs = elapsed >= Options.WatchdogTimeoutMs ? 0L : Options.WatchdogTimeoutMs - elapsed;
                var preMs = Math.Min(deltaMs, allowedMs);
                StepSimulationCore(preMs);
                var postMs = deltaMs - preMs;
                if (postMs > 0 || (_currentMonoMs - _lastHeartbeatMonoMs) > Options.WatchdogTimeoutMs)
                {
                    if (!IsActiveMotionOrCycle()) _currentMonoMs += postMs;
                    else { _heartbeatHealthy = false; LatchFaultStop("SMC606_HEARTBEAT_TIMEOUT"); StepSimulationCore(postMs); }
                }
                CheckDualYSkew();
                return;
            }

            StepSimulationCore(deltaMs);
            CheckDualYSkew();
        }
    }

    private void StepSimulationCore(long stepMs)
    {
        if (stepMs <= 0) return;
        _currentMonoMs += stepMs;
        if (_cyclePhase == "FaultStopped")
        {
            if (!_stoppedEvidence && (_decelRemainingMs -= stepMs) <= PosEps) { _decelRemainingMs = 0.0; _stoppedEvidence = true; }
        }
        else if (_cyclePhase == "StopRequested")
        {
            var dt = Math.Min(stepMs, _decelRemainingMs);
            StepAxes(AllMappedIndices(), dt, 0.5 * Options.AxisSpeedMmPerSec);
            if ((_decelRemainingMs -= dt) <= PosEps) { _decelRemainingMs = 0.0; SnapCommandsToBaseEncoder(); CompleteMotion("Stopped"); }
        }
        else
        {
            AdvanceMotionPhases(stepMs);
        }
    }

    public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            EnsureLinkConnected();
            var axes = new AxisFeedbackDto[CanonicalAxes.Length];
            for (var i = 0; i < CanonicalAxes.Length; i++)
                axes[i] = _mapped[i]
                    ? new(CanonicalAxes[i], _commandMm[i], _baseEncoderMm[i] + _encoderOffsetMm[i], "VALID_SIM")
                    : new(CanonicalAxes[i], null, null, "UNMAPPED");
            return Task.FromResult(new TelemetryFrame(_bootCounter, ++_telemetrySeq, _currentMonoMs, _currentMonoMs, "VALID_SIM", _cyclePhase, _stoppedEvidence, axes));
        }
    }

    public Task<TransportReceipt> SendCommandAsync(TransportCommand command, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(command);
        lock (_gate)
        {
            EnsureLinkConnected();
            if (command.Binding is null || !string.Equals(command.Binding.MachineId, Options.MachineId, StringComparison.Ordinal))
                return Task.FromResult(MakeReceipt(command, false, "SMC606_MACHINE_ID_MISMATCH"));
            if (!string.Equals(command.Binding.BootId, $"BOOT-{_bootCounter}", StringComparison.Ordinal))
                return Task.FromResult(MakeReceipt(command, false, "SMC606_BOOT_COUNTER_MISMATCH"));
            var expectedProfile = _mapped[1] ? "Y1Y2" : "Y";
            var profileOk = command.Operation == "SyncMachineSettings" ? command.Binding.Profile is "Y" or "Y1Y2" : string.Equals(command.Binding.Profile, expectedProfile, StringComparison.Ordinal);
            if (!profileOk)
                return Task.FromResult(MakeReceipt(command, false, "SMC606_PROFILE_MISMATCH"));
            if (string.IsNullOrWhiteSpace(command.Binding.SessionId))
                return Task.FromResult(MakeReceipt(command, false, "SMC606_SESSION_INVALID"));
            if (string.IsNullOrWhiteSpace(command.Token))
                return Task.FromResult(MakeReceipt(command, false, "SMC606_INVALID_TOKEN"));

            var normParams = command.ParametersJson ?? string.Empty;
            if (_tokenCache.TryGetValue(command.Token, out var cached))
            {
                var same = cached.Seq == command.CommandSequence
                    && string.Equals(cached.SessionId, command.Binding.SessionId, StringComparison.Ordinal)
                    && string.Equals(cached.Op, command.Operation, StringComparison.Ordinal)
                    && string.Equals(cached.ParamsJson, normParams, StringComparison.Ordinal);
                return Task.FromResult(same ? cached.Receipt : MakeReceipt(command, false, "SMC606_TOKEN_MISMATCH"));
            }
            if (command.CommandSequence <= 0 || command.CommandSequence <= _lastCmdSeq)
                return Task.FromResult(CacheAndReturn(command, normParams, MakeReceipt(command, false, "SMC606_SEQUENCE_REJECTED")));

            return Task.FromResult(CacheAndReturn(command, normParams, DispatchOperation(command, normParams)));
        }
    }

    private TransportReceipt DispatchOperation(TransportCommand cmd, string rawJson)
    {
        if (cmd.Operation == "SyncMachineSettings") return HandleSyncMachineSettings(cmd, rawJson);
        if (!TryParseJsonObject(rawJson, out var doc)) return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS");
        using (doc)
        {
            var root = doc?.RootElement;
            return cmd.Operation switch
            {
                "Heartbeat" => HandleHeartbeat(cmd),
                "SetPedal" => HandleSetPedal(cmd, root),
                "StartCycle" => HandleStartCycle(cmd, root),
                "JogAxis" => HandleJogAxis(cmd, root),
                "RequestStop" => HandleRequestStop(cmd),
                "ResetFaults" => HandleResetFaults(cmd),
                "HomeAllAxes" => HandleHomeAllAxes(cmd),
                _ => MakeReceipt(cmd, false, "SMC606_UNKNOWN_OPERATION")
            };
        }
    }

    private TransportReceipt HandleHeartbeat(TransportCommand cmd)
    {
        if (!_safetyStoLatched && _heartbeatHealthy) { _lastHeartbeatMonoMs = _currentMonoMs; _heartbeatHealthy = true; }
        _lastCmdSeq = cmd.CommandSequence;
        if (_stoppedEvidence && !_safetyStoLatched) _lastAckSeq = cmd.CommandSequence;
        return MakeReceipt(cmd, true, null);
    }

    private TransportReceipt HandleSetPedal(TransportCommand cmd, JsonElement? root)
    {
        if (root is not { } r || !r.TryGetProperty("pedal", out var pEl) || pEl.ValueKind != JsonValueKind.String)
            return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS");
        var nextPedal = pEl.GetString() switch
        {
            "Released" => PedalState.Released, "ReadyMid" => PedalState.ReadyMid,
            "DownBend" => PedalState.DownBend, "EmergencyStop" => PedalState.EmergencyStop,
            _ => PedalState.Unknown
        };
        if (nextPedal == PedalState.Unknown) return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS");

        _lastCmdSeq = cmd.CommandSequence;
        _pedal = nextPedal;
        if (nextPedal == PedalState.EmergencyStop) LatchFaultStop("SMC606_PEDAL_EMERGENCY_STOP");
        else if (nextPedal == PedalState.Released && _cyclePhase is "Preparing" or "Positioning" or "Bending") EnterStopRequested();
        else if (_stoppedEvidence && !_safetyStoLatched) _lastAckSeq = cmd.CommandSequence;
        return MakeReceipt(cmd, true, null);
    }

    private TransportReceipt HandleStartCycle(TransportCommand cmd, JsonElement? root)
    {
        if (CheckMotionReady() is { } err) return MakeReceipt(cmd, false, err);
        if (!_cfgSim.IsHomed) return MakeReceipt(cmd, false, "SMC606_AXES_NOT_HOMED");
        if (_pedal is not (PedalState.ReadyMid or PedalState.DownBend)) return MakeReceipt(cmd, false, "SMC606_PEDAL_NOT_READY");
        if (root is not { } r
            || !TryGetRequiredFinite(r, "targetDepthMm", out var targetDepth)
            || !TryGetOptionalFinite(r, "returnMm", 0.0, out var returnMm)
            || !TryGetOptionalFinite(r, "backgaugeXMm", _baseEncoderMm[2], out var xMm)
            || !TryGetOptionalFinite(r, "backgaugeRMm", _baseEncoderMm[3], out var rMm)
            || !TryGetOptionalFinite(r, "z1Mm", _baseEncoderMm[4], out var z1Mm)
            || !TryGetOptionalFinite(r, "z2Mm", _baseEncoderMm[5], out var z2Mm))
            return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS");
        if (HasExplicitUnmappedBackgauge(r, _mapped))
            return MakeReceipt(cmd, false, "SMC606_AXIS_UNMAPPED");

        (_cycleTargetDepthMm, _cycleReturnMm) = (targetDepth, returnMm);
        (_cycleBackgaugeTargets[2], _cycleBackgaugeTargets[3], _cycleBackgaugeTargets[4], _cycleBackgaugeTargets[5]) = (xMm, rMm, z1Mm, z2Mm);
        _prepRemainingMs = PrepDurationMs;
        BeginMotion(cmd.CommandSequence, MotionKind.Cycle, "Preparing");
        return MakeReceipt(cmd, true, null);
    }

    private TransportReceipt HandleJogAxis(TransportCommand cmd, JsonElement? root)
    {
        if (root is not { } r || !r.TryGetProperty("axis", out var axEl) || axEl.ValueKind != JsonValueKind.String
            || !TryGetRequiredFinite(r, "targetMm", out var targetMm))
            return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS");

        var axis = axEl.GetString()!;
        if (axis is "Y1" or "Y2") return MakeReceipt(cmd, false, "SMC606_INDEPENDENT_Y_JOG_FORBIDDEN");
        if (CheckMotionReady() is { } err) return MakeReceipt(cmd, false, err);

        if (axis == "Y_GROUP") { _commandMm[0] = targetMm; if (_mapped[1]) _commandMm[1] = targetMm; }
        else
        {
            var idx = Array.IndexOf(CanonicalAxes, axis);
            if (idx < 2) return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS");
            if (!_mapped[idx]) return MakeReceipt(cmd, false, "SMC606_AXIS_UNMAPPED");
            _commandMm[idx] = targetMm;
        }
        BeginMotion(cmd.CommandSequence, MotionKind.Jog, "Positioning");
        return MakeReceipt(cmd, true, null);
    }

    private TransportReceipt HandleRequestStop(TransportCommand cmd)
    {
        _lastCmdSeq = cmd.CommandSequence;
        if (!_safetyStoLatched) { if (!_stoppedEvidence) EnterStopRequested(); else CompleteMotion("Stopped"); }
        return MakeReceipt(cmd, true, null);
    }

    private TransportReceipt HandleResetFaults(TransportCommand cmd)
    {
        if (!_stoppedEvidence || _pedal != PedalState.Released || ComputeSkewMm() > EffectiveMaxSkewMm)
            return MakeReceipt(cmd, false, "SMC606_RESET_PRECONDITION_FAILED");
        ClearLatchedFaultsAndSetIdle();
        _lastCmdSeq = _lastAckSeq = cmd.CommandSequence;
        return MakeReceipt(cmd, true, null);
    }

    private TransportReceipt HandleSyncMachineSettings(TransportCommand cmd, string rawJson)
    {
        if (_cfgSim.TryApplyJson(rawJson, _stoppedEvidence, out var env) is { } err) return MakeReceipt(cmd, false, err);
        bool wasDual = _mapped[1], isDual = env!.RamTopology == RamTopologyKind.DualScrewY1Y2;
        if (!wasDual && isDual) { _baseEncoderMm[1] = _baseEncoderMm[0]; _commandMm[1] = _commandMm[0]; }
        _lastCmdSeq = _lastAckSeq = cmd.CommandSequence; _mapped[1] = isDual;
        CheckDualYSkew(); return MakeReceipt(cmd, true, null);
    }

    private TransportReceipt HandleHomeAllAxes(TransportCommand cmd)
    {
        if (!_stoppedEvidence || CheckMotionReady() is not null) return MakeReceipt(cmd, false, !_stoppedEvidence ? "SMC606_AXIS_MOVING" : CheckMotionReady()!);
        _cfgSim.MarkHomed(); _lastCmdSeq = _lastAckSeq = cmd.CommandSequence; return MakeReceipt(cmd, true, null);
    }

    private void ClearLatchedFaultsAndSetIdle()
    {
        _safetyStoLatched = false; _heartbeatHealthy = true; _activeFaultCodes.Clear();
        _cyclePhase = "Idle"; _motionKind = MotionKind.None; _lastHeartbeatMonoMs = _currentMonoMs;
    }

    private bool IsActiveMotionOrCycle() => !_stoppedEvidence || _cyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning";

    private string? CheckMotionReady()
        => _safetyStoLatched ? "SMC606_STO_LATCHED"
        : !_heartbeatHealthy ? "SMC606_HEARTBEAT_FAULT"
        : _cyclePhase is "Idle" or "Completed" or "Stopped" ? null : "SMC606_CYCLE_BUSY";

    private void AdvanceMotionPhases(double remMs)
    {
        var speed = Options.AxisSpeedMmPerSec;
        int[] yIndices = _mapped[1] ? [0, 1] : [0];
        while (remMs > PosEps)
        {
            if (_cyclePhase == "Preparing")
            {
                var dt = Math.Min(remMs, _prepRemainingMs);
                _prepRemainingMs -= dt; remMs -= dt;
                if (_prepRemainingMs <= PosEps)
                {
                    _prepRemainingMs = 0.0;
                    foreach (var idx in BackgaugeIndices) if (_mapped[idx]) _commandMm[idx] = _cycleBackgaugeTargets[idx];
                    _cyclePhase = "Positioning";
                }
            }
            else if (_cyclePhase == "Positioning" && _motionKind == MotionKind.Jog)
            {
                if (MoveSpanToTarget(AllMappedIndices(), ref remMs, speed)) CompleteMotion("Stopped");
                return;
            }
            else if (_cyclePhase == "Positioning" && _motionKind == MotionKind.Cycle)
            {
                if (!MoveSpanToTarget(BackgaugeIndices, ref remMs, speed) || _pedal != PedalState.DownBend) return;
                foreach (var y in yIndices) _commandMm[y] = _cycleTargetDepthMm;
                _cyclePhase = "Bending";
            }
            else if (_cyclePhase == "Bending")
            {
                if (!MoveSpanToTarget(yIndices, ref remMs, speed)) return;
                foreach (var y in yIndices) _commandMm[y] = _cycleReturnMm;
                _cyclePhase = "Returning";
            }
            else if (_cyclePhase == "Returning")
            {
                if (MoveSpanToTarget(yIndices, ref remMs, speed)) CompleteMotion("Completed");
                return;
            }
            else return;
        }
    }

    private void BeginMotion(long seq, MotionKind kind, string phase) { _lastCmdSeq = seq; _motionKind = kind; _cyclePhase = phase; _stoppedEvidence = false; }
    private void CompleteMotion(string phase) { _cyclePhase = phase; _stoppedEvidence = true; _motionKind = MotionKind.None; _lastAckSeq = _lastCmdSeq; }

    private bool MoveSpanToTarget(ReadOnlySpan<int> indices, ref double remMs, double speedMmPerSec)
    {
        var maxDist = 0.0;
        foreach (var i in indices) if (_mapped[i]) maxDist = Math.Max(maxDist, Math.Abs(_commandMm[i] - _baseEncoderMm[i]));
        var dt = Math.Min(remMs, (maxDist / speedMmPerSec) * 1000.0);
        StepAxes(indices, dt, speedMmPerSec);
        remMs -= dt;
        foreach (var i in indices) if (_mapped[i] && Math.Abs(_commandMm[i] - _baseEncoderMm[i]) > PosEps) return false;
        return true;
    }

    private void StepAxes(ReadOnlySpan<int> indices, double dtMs, double speedMmPerSec)
    {
        if (dtMs <= 0.0) return;
        var maxStep = speedMmPerSec * (dtMs / 1000.0);
        foreach (var i in indices)
        {
            if (!_mapped[i]) continue;
            var diff = _commandMm[i] - _baseEncoderMm[i];
            _baseEncoderMm[i] = Math.Abs(diff) <= maxStep + PosEps ? _commandMm[i] : _baseEncoderMm[i] + Math.CopySign(maxStep, diff);
        }
    }

    private int[] AllMappedIndices() => _mapped[1] ? [0, 1, 2, 3, 4, 5] : [0, 2, 3, 4, 5];
    private void SnapCommandsToBaseEncoder() { for (var i = 0; i < CanonicalAxes.Length; i++) if (_mapped[i]) _commandMm[i] = _baseEncoderMm[i]; }
    private double ComputeSkewMm() => _mapped[1] ? Math.Abs((_baseEncoderMm[0] + _encoderOffsetMm[0]) - (_baseEncoderMm[1] + _encoderOffsetMm[1])) : 0.0;
    private void EnsureLinkConnected() { if (_linkDisconnected) throw new InvalidOperationException("SMC606_FAKE_LINK_DISCONNECTED"); }
    private TransportReceipt MakeReceipt(TransportCommand cmd, bool accepted, string? code) => new(cmd.CommandSequence, cmd.Token, accepted, code, _bootCounter);
    private double EffectiveMaxSkewMm => _cfgSim.ConfiguredCriticalSkewTripMm ?? Options.MaxY1Y2SkewMm;
    private void CheckDualYSkew() { if (_mapped[1] && ComputeSkewMm() > EffectiveMaxSkewMm) LatchFaultStop("SMC606_Y1_Y2_SKEW_FAULT"); }

    private void EnterStopRequested()
    {
        if (_cyclePhase != "StopRequested") _decelRemainingMs = Options.StopDecelMs;
        _cyclePhase = "StopRequested"; _stoppedEvidence = false; _motionKind = MotionKind.None;
    }

    private void LatchFaultStop(string faultCode)
    {
        _safetyStoLatched = true;
        if (!_activeFaultCodes.Contains(faultCode, StringComparer.Ordinal)) _activeFaultCodes.Add(faultCode);
        SnapCommandsToBaseEncoder();
        _cyclePhase = "FaultStopped"; _motionKind = MotionKind.None;
        if (!_stoppedEvidence && _decelRemainingMs <= PosEps) _decelRemainingMs = Options.StopDecelMs;
    }

    private TransportReceipt CacheAndReturn(TransportCommand cmd, string normParams, TransportReceipt receipt)
    {
        if (!_tokenCache.ContainsKey(cmd.Token))
        {
            while (_tokenOrder.Count >= MaxCachedTokens) _tokenCache.Remove(_tokenOrder.Dequeue());
            _tokenOrder.Enqueue(cmd.Token);
        }
        _tokenCache[cmd.Token] = new CachedEntry(cmd.CommandSequence, cmd.Binding.SessionId, cmd.Operation, normParams, receipt);
        return receipt;
    }

    private static bool HasExplicitUnmappedBackgauge(JsonElement r, ReadOnlySpan<bool> mapped)
        => (!mapped[2] && HasNonNullProp(r, "backgaugeXMm")) || (!mapped[3] && HasNonNullProp(r, "backgaugeRMm"))
        || (!mapped[4] && HasNonNullProp(r, "z1Mm")) || (!mapped[5] && HasNonNullProp(r, "z2Mm"));

    private static bool HasNonNullProp(JsonElement obj, string name)
        => obj.TryGetProperty(name, out var el) && el.ValueKind != JsonValueKind.Null;

    private static bool TryParseJsonObject(string raw, out JsonDocument? doc)
    {
        doc = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        try { doc = JsonDocument.Parse(raw); if (doc.RootElement.ValueKind == JsonValueKind.Object) return true; doc.Dispose(); doc = null; return false; }
        catch (JsonException) { return false; }
    }

    private static bool TryGetRequiredFinite(JsonElement obj, string name, out double value)
    {
        value = 0.0;
        return obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out value) && double.IsFinite(value);
    }

    private static bool TryGetOptionalFinite(JsonElement obj, string name, double fallback, out double value)
    {
        value = fallback;
        if (!obj.TryGetProperty(name, out var el) || el.ValueKind == JsonValueKind.Null) return true;
        return el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out value) && double.IsFinite(value);
    }
}
