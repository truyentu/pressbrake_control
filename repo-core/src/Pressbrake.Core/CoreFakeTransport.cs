using System.Text.Json;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Core;

public sealed class CoreFakeTransport : ITransport, IProfileSwitchableTransport
{
    private const int MaxReplayEntries = 512;
    private static readonly string[] AxisIds = ["Y1", "Y2", "X", "R", "Z1", "Z2"];
    private sealed record CachedCommand(long Seq, string Op, string ParamsJson, TransportReceipt Receipt);

    private readonly object _sync = new();
    private readonly string _machineId;
    private MachineProfileKind _profile;
    private readonly Dictionary<string, CachedCommand> _replay = new(StringComparer.Ordinal);
    private readonly Queue<string> _replayOrder = new();
    private readonly double[] _axisMm = [100.0, 100.0, 50.0, 0.0, 150.0, 350.0];
    private readonly long _bootCounter;
    private long _lastCmdSeq, _telemetrySeq = 1, _monoMs = 100;
    private string _cyclePhase = "Idle";
    private bool _pedalPressed, _faulted, _isHomed = true;

    public CoreFakeTransport(
        string machineId = "PB-OFFLINE-01",
        MachineProfileKind profile = MachineProfileKind.DualY1Y2,
        long initialBootCounter = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(machineId);
        if (profile is not (MachineProfileKind.SingleY or MachineProfileKind.DualY1Y2))
            throw new ArgumentOutOfRangeException(nameof(profile));
        if (initialBootCounter < 1) throw new ArgumentOutOfRangeException(nameof(initialBootCounter));
        _machineId = machineId;
        _profile = profile;
        _bootCounter = initialBootCounter;
    }

    public void SetActiveProfile(MachineProfileKind profile)
    {
        if (profile is not (MachineProfileKind.SingleY or MachineProfileKind.DualY1Y2))
            throw new ArgumentOutOfRangeException(nameof(profile));
        lock (_sync)
        {
            _profile = profile;
            if (profile == MachineProfileKind.DualY1Y2) _axisMm[1] = _axisMm[0];
            _telemetrySeq++;
        }
    }

    public Task<TransportReceipt> SendCommandAsync(TransportCommand command, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(command);
        lock (_sync)
        {
            _monoMs += 10;
            string expectedProf = _profile == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
            if (command.Binding is null || !string.Equals(command.Binding.MachineId, _machineId, StringComparison.Ordinal))
                return Task.FromResult(RejectNoCache(command, "SMC606_MACHINE_ID_MISMATCH"));
            if (!string.Equals(command.Binding.Profile, expectedProf, StringComparison.Ordinal))
                return Task.FromResult(RejectNoCache(command, "SMC606_PROFILE_MISMATCH"));
            if (!string.Equals(command.Binding.BootId, $"BOOT-{_bootCounter}", StringComparison.Ordinal))
                return Task.FromResult(RejectNoCache(command, "STALE_BOOT_ID"));
            if (string.IsNullOrWhiteSpace(command.Binding.SessionId) || string.IsNullOrWhiteSpace(command.Token))
                return Task.FromResult(RejectNoCache(command, "INVALID_TOKEN"));

            string normParams = command.ParametersJson ?? string.Empty;
            if (_replay.TryGetValue(command.Token, out var cached))
            {
                bool same = cached.Seq == command.CommandSequence &&
                    string.Equals(cached.Op, command.Operation, StringComparison.Ordinal) &&
                    string.Equals(cached.ParamsJson, normParams, StringComparison.Ordinal);
                return Task.FromResult(same ? cached.Receipt : RejectNoCache(command, "TOKEN_MISMATCH"));
            }
            if (command.CommandSequence <= 0 || command.CommandSequence <= _lastCmdSeq)
                return Task.FromResult(Remember(command, normParams, RejectNoCache(command, "NON_MONOTONIC_SEQUENCE")));
            if (!TryParseObject(normParams, out var doc))
                return Task.FromResult(Remember(command, normParams, RejectNoCache(command, "SMC606_INVALID_PARAMETERS")));

            using (doc)
                if (DispatchOp(command.Operation, doc!.RootElement) is { } err)
                    return Task.FromResult(Remember(command, normParams, RejectNoCache(command, err)));
            _lastCmdSeq = command.CommandSequence;
            _telemetrySeq++;
            var ok = new TransportReceipt(command.CommandSequence, command.Token, true, null, _bootCounter);
            return Task.FromResult(Remember(command, normParams, ok));
        }
    }

    public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_sync)
        {
            bool stopped = _cyclePhase is "Idle" or "Completed" or "Stopped" or "Faulted";
            var axes = new AxisFeedbackDto[AxisIds.Length];
            for (int i = 0; i < AxisIds.Length; i++)
                axes[i] = i == 1 && _profile == MachineProfileKind.SingleY
                    ? new("Y2", null, null, "UNMAPPED")
                    : new(AxisIds[i], _axisMm[i], _axisMm[i], "VALID_SIM");
            return Task.FromResult(new TelemetryFrame(
                _bootCounter, _telemetrySeq, _monoMs, _monoMs, "VALID_SIM", _cyclePhase, stopped, axes));
        }
    }

    private string? DispatchOp(string op, JsonElement root)
    {
        switch (op)
        {
            case "Heartbeat":
                _cyclePhase = _cyclePhase switch
                {
                    "Preparing" => "Positioning",
                    "Positioning" => SetBeamY("Bending", 90.9),
                    "Bending" => "Returning",
                    "Returning" => SetBeamY("Completed", 100.0),
                    "StopRequested" => "Stopped",
                    _ => _cyclePhase
                };
                return null;
            case "SetPedal": return HandleSetPedal(root);
            case "StartCycle":
                if (_faulted) return "SMC606_FAULT_ACTIVE";
                if (!_isHomed) return "SMC606_AXES_NOT_HOMED";
                if (!_pedalPressed) return "SMC606_PEDAL_NOT_ENGAGED";
                if (_cyclePhase is not ("Idle" or "Completed" or "Stopped")) return "SMC606_CYCLE_BUSY";
                _cyclePhase = "Preparing";
                return null;
            case "JogAxis": return HandleJogAxis(root);
            case "RequestStop":
                _cyclePhase = _cyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning"
                    ? "StopRequested" : (_faulted ? "Faulted" : "Stopped");
                return null;
            case "ResetFaults":
                if (_cyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning" or "StopRequested")
                    return "SMC606_NOT_STOPPED";
                _faulted = false; _cyclePhase = "Idle"; SetBeamY("Idle", 100.0);
                return null;
            case "HomeAllAxes":
                if (_faulted) return "SMC606_FAULT_ACTIVE";
                if (_cyclePhase is not ("Idle" or "Completed" or "Stopped")) return "SMC606_AXIS_MOVING";
                _isHomed = true;
                return null;
            case "SyncMachineSettings": return HandleSyncMachineSettings(root);
            default: return "UNSUPPORTED_OPERATION";
        }
    }

    private string? HandleSetPedal(JsonElement root)
    {
        if (root.TryGetProperty("pedal", out var ped))
        {
            if (ped.ValueKind != JsonValueKind.String) return "SMC606_INVALID_PARAMETERS";
            switch (ped.GetString())
            {
                case "DownBend": _pedalPressed = true; return null;
                case "Released" or "ReadyMid": _pedalPressed = false; return null;
                case "EmergencyStop": _faulted = true; _pedalPressed = false; _cyclePhase = "Faulted"; return null;
                default: return "SMC606_INVALID_PARAMETERS";
            }
        }
        if (root.TryGetProperty("pressed", out var pr) && pr.ValueKind is JsonValueKind.True or JsonValueKind.False)
        { _pedalPressed = pr.GetBoolean(); return null; }
        return "SMC606_INVALID_PARAMETERS";
    }

    private string? HandleJogAxis(JsonElement root)
    {
        if (_faulted) return "SMC606_FAULT_ACTIVE";
        if (_cyclePhase is not ("Idle" or "Completed" or "Stopped")) return "SMC606_NOT_STOPPED";
        if (!root.TryGetProperty("axis", out var ax) || ax.ValueKind != JsonValueKind.String ||
            !root.TryGetProperty("targetMm", out var tg) || tg.ValueKind != JsonValueKind.Number ||
            !tg.TryGetDouble(out double mm) || !double.IsFinite(mm))
            return "SMC606_INVALID_PARAMETERS";
        string? axis = ax.GetString();
        if (axis is "Y1" or "Y2") return "SMC606_INDEPENDENT_Y_JOG_FORBIDDEN";
        switch (axis)
        {
            case "Y": SetBeamY(_cyclePhase, mm); break;
            case "X": _axisMm[2] = mm; break;
            case "R": _axisMm[3] = mm; break;
            case "Z1": _axisMm[4] = mm; break;
            case "Z2": _axisMm[5] = mm; break;
            default: return "SMC606_INVALID_PARAMETERS";
        }
        _cyclePhase = "Idle";
        return null;
    }

    private string? HandleSyncMachineSettings(JsonElement root)
    {
        if (_cyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning" or "StopRequested")
            return "SMC606_AXIS_MOVING";
        Smc606PlcConfigEnvelopeDto? cfg;
        try { cfg = JsonSerializer.Deserialize<Smc606PlcConfigEnvelopeDto>(root.GetRawText(), ContractJson.DefaultOptions); }
        catch { return "SMC606_CFG_PAYLOAD_INVALID"; }
        if (cfg is null || cfg.DintStagingRegisters.Count is < 1 or > 160) return "SMC606_CFG_LEN_INVALID";
        if (Pressbrake.Calculation.MachineKinematicsCalculator.ComputeStagingCrc32(cfg.DintStagingRegisters) != cfg.ExpectedCrc32)
            return "SMC606_CFG_CRC32_MISMATCH";
        if (cfg.RehomeRequired) _isHomed = false;
        return null;
    }

    private string SetBeamY(string phase, double yMm)
    {
        _axisMm[0] = yMm;
        if (_profile == MachineProfileKind.DualY1Y2) _axisMm[1] = yMm;
        return phase;
    }

    private TransportReceipt RejectNoCache(TransportCommand cmd, string code)
        => new(cmd.CommandSequence, cmd.Token ?? string.Empty, false, code, _bootCounter);

    private TransportReceipt Remember(TransportCommand cmd, string normParams, TransportReceipt receipt)
    {
        while (_replay.Count >= MaxReplayEntries && _replayOrder.Count > 0) _replay.Remove(_replayOrder.Dequeue());
        _replayOrder.Enqueue(cmd.Token);
        _replay[cmd.Token] = new CachedCommand(cmd.CommandSequence, cmd.Operation, normParams, receipt);
        return receipt;
    }

    private static bool TryParseObject(string json, out JsonDocument? doc)
    {
        doc = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            var d = JsonDocument.Parse(json);
            if (d.RootElement.ValueKind == JsonValueKind.Object) { doc = d; return true; }
            d.Dispose();
        }
        catch { }
        return false;
    }
}
