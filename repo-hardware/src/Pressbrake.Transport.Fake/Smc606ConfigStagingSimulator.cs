using System.Buffers.Binary;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Transport.Fake;

/// <summary>Simulates SMC606-IEC DINT config staging and PERSISTENT RETAIN; thread-safe via internal lock and Smc606FakeTransport._gate.</summary>
public sealed class Smc606ConfigStagingSimulator
{
    public const int MaxStagingRegisters = Smc606RegisterMap.ConfigPayloadMaxDints;
    private const uint Crc32Polynomial = 0xEDB8_8320u;

    private readonly object _sync = new();
    private long _activeRev = 1;
    private uint _activeCrc32;
    private bool _isHomed = true;
    private bool _hasCommittedRetain;
    private double? _criticalSkewTripMm;
    private IReadOnlyList<int> _retainDints = Array.Empty<int>();

    public double? ConfiguredCriticalSkewTripMm { get { lock (_sync) return _criticalSkewTripMm; } }
    public bool IsHomed { get { lock (_sync) return _isHomed; } }
    public IReadOnlyList<int> RetainRegisters { get { lock (_sync) return _retainDints; } }

    public static uint ComputeCrc32(IReadOnlyList<int> registers)
    {
        ArgumentNullException.ThrowIfNull(registers);
        uint crc = 0xFFFF_FFFFu;
        Span<byte> buf = stackalloc byte[4];
        for (int i = 0; i < registers.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buf, registers[i]);
            for (int b = 0; b < 4; b++)
            {
                crc ^= buf[b];
                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1u) != 0u ? (crc >> 1) ^ Crc32Polynomial : crc >> 1;
                }
            }
        }
        return ~crc;
    }

    public string? TryApplyStaging(Smc606PlcConfigEnvelopeDto? env, bool stoppedEvidence)
    {
        if (env is null
            || env.ConfigRevision < 1
            || !Enum.IsDefined(env.RamTopology)
            || !Enum.IsDefined(env.YFeedbackMode))
        {
            return "SMC606_CFG_PAYLOAD_INVALID";
        }
        if (!stoppedEvidence)
        {
            return "SMC606_AXIS_MOVING";
        }
        if (env.DintStagingRegisters.Count is < 1 or > MaxStagingRegisters)
        {
            return "SMC606_CFG_LEN_INVALID";
        }
        if (!double.IsFinite(env.CriticalSkewTripMm) || env.CriticalSkewTripMm <= 0.0)
        {
            return "SMC606_CFG_SKEW_INVALID";
        }
        uint actual = ComputeCrc32(env.DintStagingRegisters);
        if (actual != env.ExpectedCrc32)
        {
            return "SMC606_CFG_CRC32_MISMATCH";
        }

        var snapshot = Array.AsReadOnly(env.DintStagingRegisters.ToArray());
        lock (_sync)
        {
            _retainDints = snapshot;
            _activeRev = env.ConfigRevision;
            _activeCrc32 = actual;
            _criticalSkewTripMm = env.CriticalSkewTripMm;
            _hasCommittedRetain = true;
            if (env.RehomeRequired)
            {
                _isHomed = false;
            }
        }
        return null;
    }

    internal string? TryApplyJson(
        string rawJson,
        bool stoppedEvidence,
        out Smc606PlcConfigEnvelopeDto? applied)
    {
        applied = null;
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return "SMC606_CFG_PAYLOAD_INVALID";
        }
        Smc606PlcConfigEnvelopeDto? env;
        try
        {
            env = JsonSerializer.Deserialize<Smc606PlcConfigEnvelopeDto>(
                rawJson,
                ContractJson.DefaultOptions);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException)
        {
            return "SMC606_CFG_PAYLOAD_INVALID";
        }
        if (TryApplyStaging(env, stoppedEvidence) is { } err)
        {
            return err;
        }
        applied = env;
        return null;
    }

    public void MarkHomed()
    {
        lock (_sync)
        {
            _isHomed = true;
        }
    }

    public Smc606PlcConfigReadbackDto Readback()
    {
        lock (_sync)
        {
            return new(
                _activeRev,
                _activeCrc32,
                _isHomed,
                _hasCommittedRetain ? "RETAIN_VERIFIED" : "DEFAULT_BOOT");
        }
    }
}
