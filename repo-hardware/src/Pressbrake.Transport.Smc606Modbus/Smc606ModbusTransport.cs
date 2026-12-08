using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using static Pressbrake.Contracts.Transport.Smc606RegisterMap;

namespace Pressbrake.Transport.Smc606Modbus;

public sealed class Smc606ModbusTransport : ITransport, IAsyncDisposable
{
    private const int MaxCachedTokens = 4096;
    private sealed record CachedEntry(long Seq, string SessionId, string Op, string ParamsJson, TransportReceipt Receipt);

    private readonly SemaphoreSlim _opLock = new(1, 1);
    private readonly ModbusTcpClient _client;
    private readonly Func<long> _monoClockMs;
    private readonly Dictionary<string, CachedEntry> _tokenCache = new(StringComparer.Ordinal);
    private readonly Queue<string> _tokenOrder = new();
    private MachineProfileKind _activeProfile;
    private long _lastSeenBootCounter, _lastCmdSeq;
    private int _plcHostCmdSeq, _plcRecipeCommitSeq, _plcConfigCommitSeq;
    private bool _disposed;

    public Smc606ModbusTransport(Smc606ModbusOptions options, Func<long>? monoClockMs = null)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
        Options.EnsureAuthorizedEndpoint();
        _activeProfile = Options.Profile;
        _monoClockMs = monoClockMs ?? (() => Environment.TickCount64);
        _client = new ModbusTcpClient(Options.ToClientOptions());
    }

    public Smc606ModbusOptions Options { get; }
    public MachineProfileKind ActiveProfile => _activeProfile;

    public void SetActiveProfile(MachineProfileKind profile)
    {
        if (profile is not (MachineProfileKind.SingleY or MachineProfileKind.DualY1Y2))
            throw new ArgumentOutOfRangeException(nameof(profile), profile, "Profile must be SingleY or DualY1Y2.");
        _activeProfile = profile;
    }

    public async Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
    {
        ThrowIfDisposed();
        await _opLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            await EnsureConnectedNoLockAsync(ct).ConfigureAwait(false);
            var snap = await _client.ReadAtomicSnapshotAsync(Options.AtomicReadMaxAttempts, ct).ConfigureAwait(false);
            SyncBootCounterNoLock(snap.SystemHeaderDints[DdsBootCounter]);
            return Smc606ModbusMapper.MapTelemetryFrame(snap, _monoClockMs(), _activeProfile, Options.HardwareAuthorized);
        }
        catch (ModbusTcpException ex) when (ex.ErrorCode != ModbusTcpException.HardwareNotAuthorized)
        { throw new InvalidOperationException(ex.ErrorCode, ex); }
        finally { _opLock.Release(); }
    }

    public async Task<TransportReceipt> SendCommandAsync(TransportCommand command, CancellationToken ct)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(command);
        await _opLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            await EnsureConnectedNoLockAsync(ct).ConfigureAwait(false);
            long remoteBoot = (await _client.ReadDintsAsync(DdsBootCounter, 1, ct).ConfigureAwait(false))[0];
            SyncBootCounterNoLock(remoteBoot);

            if (ValidateBinding(command, remoteBoot) is { } bindErr) return MakeReceipt(command, false, bindErr, remoteBoot);
            string normParams = command.ParametersJson ?? string.Empty;
            if (_tokenCache.TryGetValue(command.Token, out var cached))
            {
                bool same = cached.Seq == command.CommandSequence
                    && string.Equals(cached.SessionId, command.Binding.SessionId, StringComparison.Ordinal)
                    && string.Equals(cached.Op, command.Operation, StringComparison.Ordinal)
                    && string.Equals(cached.ParamsJson, normParams, StringComparison.Ordinal);
                return same ? cached.Receipt : MakeReceipt(command, false, "SMC606_TOKEN_MISMATCH", remoteBoot);
            }
            if (command.CommandSequence <= 0 || command.CommandSequence <= _lastCmdSeq)
                return CacheReceipt(command, normParams, MakeReceipt(command, false, "SMC606_SEQUENCE_REJECTED", remoteBoot));

            _lastCmdSeq = command.CommandSequence;
            var receipt = await DispatchNoLockAsync(command, normParams, remoteBoot, ct).ConfigureAwait(false);
            return CacheReceipt(command, normParams, receipt);
        }
        catch (ModbusTcpException ex) when (ex.ErrorCode != ModbusTcpException.HardwareNotAuthorized)
        { throw new InvalidOperationException(ex.ErrorCode, ex); }
        finally { _opLock.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await _client.DisposeAsync().ConfigureAwait(false);
        _opLock.Dispose();
    }

    private async Task EnsureConnectedNoLockAsync(CancellationToken ct)
    {
        Options.EnsureAuthorizedEndpoint();
        if (!_client.IsConnected) await _client.ConnectAsync(ct).ConfigureAwait(false);
    }

    private void SyncBootCounterNoLock(long remoteBoot)
    {
        if (_lastSeenBootCounter == 0) { _lastSeenBootCounter = remoteBoot; return; }
        if (remoteBoot == _lastSeenBootCounter) return;
        _lastSeenBootCounter = remoteBoot;
        _lastCmdSeq = 0; _plcHostCmdSeq = _plcRecipeCommitSeq = _plcConfigCommitSeq = 0;
        _tokenCache.Clear(); _tokenOrder.Clear();
    }

    private string? ValidateBinding(TransportCommand cmd, long remoteBoot)
    {
        if (cmd.Binding is null || !string.Equals(cmd.Binding.MachineId, Options.MachineId, StringComparison.Ordinal))
            return "SMC606_MACHINE_ID_MISMATCH";
        if (!string.Equals(cmd.Binding.BootId, $"BOOT-{remoteBoot}", StringComparison.Ordinal))
            return "SMC606_BOOT_COUNTER_MISMATCH";
        string expectedProf = _activeProfile == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
        bool profOk = cmd.Operation == "SyncMachineSettings"
            ? cmd.Binding.Profile is "Y" or "Y1Y2"
            : string.Equals(cmd.Binding.Profile, expectedProf, StringComparison.Ordinal);
        if (!profOk) return "SMC606_PROFILE_MISMATCH";
        if (string.IsNullOrWhiteSpace(cmd.Binding.SessionId)) return "SMC606_SESSION_INVALID";
        return string.IsNullOrWhiteSpace(cmd.Token) ? "SMC606_INVALID_TOKEN" : null;
    }

    private async Task<TransportReceipt> DispatchNoLockAsync(TransportCommand cmd, string rawJson, long boot, CancellationToken ct)
    {
        if (cmd.Operation == "SyncMachineSettings") return await HandleSyncMachineSettingsAsync(cmd, rawJson, boot, ct).ConfigureAwait(false);
        if (cmd.Operation == "StageStepRecipe") return await HandleStageStepRecipeAsync(cmd, rawJson, boot, ct).ConfigureAwait(false);
        if (!TryParseJsonObject(rawJson, out var doc)) return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS", boot);
        using (doc)
        {
            JsonElement? root = doc?.RootElement;
            switch (cmd.Operation)
            {
                case "Heartbeat":
                    await _client.WriteDintsAsync(DdsCoreHeartbeatSeq, new[] { unchecked((int)cmd.CommandSequence) }, ct).ConfigureAwait(false);
                    return await SendHostCmdNoLockAsync(cmd, HostCmd.Heartbeat, 0, 0, boot, ct).ConfigureAwait(false);
                case "SetPedal":
                    if (!Smc606ModbusMapper.TryParsePedalCode(root, out int pedal)) return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS", boot);
                    await _client.WriteDintsAsync(DdsHostSimPedalCode, new[] { pedal }, ct).ConfigureAwait(false);
                    return MakeReceipt(cmd, true, null, boot);
                case "SetRobotSignals":
                    if (!Smc606ModbusMapper.TryParseRobotBits(root, out uint bits)) return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS", boot);
                    await _client.WriteDintsAsync(DdsHostSimRobotBits, new[] { unchecked((int)bits) }, ct).ConfigureAwait(false);
                    return MakeReceipt(cmd, true, null, boot);
                case "StartCycle":
                    if (Smc606ModbusMapper.TryBuildFallbackStartCycleRecipe(root, ++_plcRecipeCommitSeq) is { } fb)
                    {
                        await _client.WriteDintsAsync(DdsRecipeSeqId, fb, ct).ConfigureAwait(false);
                        await _client.WriteDintsAsync(DdsRecipeCommitCmdSeq, new[] { _plcRecipeCommitSeq }, ct).ConfigureAwait(false);
                        int stRes = (await _client.ReadDintsAsync(DdsHostCmdResultCode, 1, ct).ConfigureAwait(false))[0];
                        if (stRes != HostCmdResult.Ok) return MakeReceipt(cmd, false, Smc606ModbusMapper.MapHostCmdResult(stRes), boot);
                    }
                    return await SendHostCmdNoLockAsync(cmd, HostCmd.StartCycle, 0, 0, boot, ct).ConfigureAwait(false);
                case "JogAxis":
                    if (!Smc606ModbusMapper.TryParseJog(root, out int slot, out int um, out string? err)) return MakeReceipt(cmd, false, err, boot);
                    return await SendHostCmdNoLockAsync(cmd, HostCmd.JogAxis, slot, um, boot, ct).ConfigureAwait(false);
                case "RequestStop": return await SendHostCmdNoLockAsync(cmd, HostCmd.RequestStop, 0, 0, boot, ct).ConfigureAwait(false);
                case "ResetFaults": return await SendHostCmdNoLockAsync(cmd, HostCmd.ResetFaults, 0, 0, boot, ct).ConfigureAwait(false);
                case "HomeAllAxes": return await SendHostCmdNoLockAsync(cmd, HostCmd.HomeAllAxes, 0, 0, boot, ct).ConfigureAwait(false);
                default: return MakeReceipt(cmd, false, "SMC606_UNKNOWN_OPERATION", boot);
            }
        }
    }

    private async Task<TransportReceipt> HandleStageStepRecipeAsync(TransportCommand cmd, string rawJson, long boot, CancellationToken ct)
    {
        Smc606StepRecipeDto? recipe;
        try { recipe = JsonSerializer.Deserialize<Smc606StepRecipeDto>(rawJson, ContractJson.DefaultOptions); }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException)
        { return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS", boot); }
        if (recipe is null) return MakeReceipt(cmd, false, "SMC606_INVALID_PARAMETERS", boot);
        await _client.WriteDintsAsync(DdsRecipeSeqId, Smc606ModbusMapper.PackStepRecipe(recipe), ct).ConfigureAwait(false);
        await _client.WriteDintsAsync(DdsRecipeCommitCmdSeq, new[] { ++_plcRecipeCommitSeq }, ct).ConfigureAwait(false);
        int res = (await _client.ReadDintsAsync(DdsHostCmdResultCode, 1, ct).ConfigureAwait(false))[0];
        return MakeReceipt(cmd, res == HostCmdResult.Ok, Smc606ModbusMapper.MapHostCmdResult(res), boot);
    }

    private async Task<TransportReceipt> HandleSyncMachineSettingsAsync(TransportCommand cmd, string rawJson, long boot, CancellationToken ct)
    {
        Smc606PlcConfigEnvelopeDto? env;
        try { env = JsonSerializer.Deserialize<Smc606PlcConfigEnvelopeDto>(rawJson, ContractJson.DefaultOptions); }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException)
        { return MakeReceipt(cmd, false, "SMC606_CFG_PAYLOAD_INVALID", boot); }
        if (env is null || env.ConfigRevision < 1) return MakeReceipt(cmd, false, "SMC606_CFG_PAYLOAD_INVALID", boot);
        if (env.DintStagingRegisters.Count is < 1 or > ConfigPayloadMaxDints) return MakeReceipt(cmd, false, "SMC606_CFG_LEN_INVALID", boot);

        int[] payload = [.. env.DintStagingRegisters];
        int[] hdr = [checked((int)env.ConfigRevision), unchecked((int)env.ExpectedCrc32), env.RehomeRequired ? 1 : 0, payload.Length];
        await _client.WriteDintsAsync(DdsConfigRevision, hdr, ct).ConfigureAwait(false);
        await _client.WriteDintsAsync(DdsConfigPayloadDintsBase, payload, ct).ConfigureAwait(false);
        await _client.WriteDintsAsync(DdsConfigCommitCmdSeq, new[] { ++_plcConfigCommitSeq }, ct).ConfigureAwait(false);
        int res = (await _client.ReadDintsAsync(DdsHostCmdResultCode, 1, ct).ConfigureAwait(false))[0];
        if (res != HostCmdResult.Ok) return MakeReceipt(cmd, false, Smc606ModbusMapper.MapHostCmdResult(res), boot);
        int[] rb = await _client.ReadDintsAsync(DdsConfigReadbackActiveRevision, 3, ct).ConfigureAwait(false);
        if (unchecked((uint)rb[1]) != env.ExpectedCrc32) return MakeReceipt(cmd, false, "SMC606_CFG_CRC32_MISMATCH", boot);
        _activeProfile = env.RamTopology == RamTopologyKind.SingleScrewY ? MachineProfileKind.SingleY : MachineProfileKind.DualY1Y2;
        return MakeReceipt(cmd, true, null, boot);
    }

    private async Task<TransportReceipt> SendHostCmdNoLockAsync(TransportCommand cmd, int code, int p0, int p1, long boot, CancellationToken ct)
    {
        await _client.WriteDintsAsync(DdsHostCmdCode, new[] { code, ++_plcHostCmdSeq, p0, p1 }, ct).ConfigureAwait(false);
        int res = (await _client.ReadDintsAsync(DdsHostCmdResultCode, 1, ct).ConfigureAwait(false))[0];
        return MakeReceipt(cmd, res == HostCmdResult.Ok, Smc606ModbusMapper.MapHostCmdResult(res), boot);
    }

    private TransportReceipt CacheReceipt(TransportCommand cmd, string normParams, TransportReceipt receipt)
    {
        if (!_tokenCache.ContainsKey(cmd.Token))
        {
            while (_tokenOrder.Count >= MaxCachedTokens) _tokenCache.Remove(_tokenOrder.Dequeue());
            _tokenOrder.Enqueue(cmd.Token);
        }
        _tokenCache[cmd.Token] = new CachedEntry(cmd.CommandSequence, cmd.Binding.SessionId, cmd.Operation, normParams, receipt);
        return receipt;
    }

    private static TransportReceipt MakeReceipt(TransportCommand cmd, bool accepted, string? code, long boot)
        => new(cmd.CommandSequence, cmd.Token, accepted, code, boot);

    private static bool TryParseJsonObject(string raw, out JsonDocument? doc)
    {
        doc = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        try { doc = JsonDocument.Parse(raw); if (doc.RootElement.ValueKind == JsonValueKind.Object) return true; doc.Dispose(); doc = null; return false; }
        catch (JsonException) { return false; }
    }

    private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(nameof(Smc606ModbusTransport)); }
}
