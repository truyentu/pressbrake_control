using System.Net;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Transport.Smc606Modbus;

public sealed record Smc606ModbusOptions(
    IPEndPoint Endpoint,
    string MachineId = "M01",
    MachineProfileKind Profile = MachineProfileKind.DualY1Y2,
    byte UnitId = (byte)Smc606ContractConstants.ModbusStationId,
    bool HardwareAuthorized = false,
    int ConnectTimeoutMs = 1000,
    int IoTimeoutMs = 1000,
    int AtomicReadMaxAttempts = 5)
{
    public IPEndPoint Endpoint { get; init; } = Endpoint ?? throw new ArgumentNullException(nameof(Endpoint));

    public string MachineId { get; init; } = !string.IsNullOrWhiteSpace(MachineId)
        ? MachineId
        : throw new ArgumentException("MachineId must be non-empty.", nameof(MachineId));

    public MachineProfileKind Profile { get; init; } = Profile is MachineProfileKind.SingleY or MachineProfileKind.DualY1Y2
        ? Profile
        : throw new ArgumentOutOfRangeException(nameof(Profile), Profile, "Profile must be SingleY or DualY1Y2.");

    public int ConnectTimeoutMs { get; init; } = ConnectTimeoutMs >= 10
        ? ConnectTimeoutMs
        : throw new ArgumentOutOfRangeException(nameof(ConnectTimeoutMs), ConnectTimeoutMs, "Must be >= 10 ms.");

    public int IoTimeoutMs { get; init; } = IoTimeoutMs >= 10
        ? IoTimeoutMs
        : throw new ArgumentOutOfRangeException(nameof(IoTimeoutMs), IoTimeoutMs, "Must be >= 10 ms.");

    public int AtomicReadMaxAttempts { get; init; } = AtomicReadMaxAttempts >= 1
        ? AtomicReadMaxAttempts
        : throw new ArgumentOutOfRangeException(nameof(AtomicReadMaxAttempts), AtomicReadMaxAttempts, "Must be >= 1.");

    public void EnsureAuthorizedEndpoint()
    {
        if (!HardwareAuthorized && !ModbusTcpClient.IsLoopbackEndpoint(Endpoint))
        {
            throw new ModbusTcpException(
                ModbusTcpException.HardwareNotAuthorized,
                $"Non-loopback endpoint '{Endpoint}' forbidden while hardware_authorized=false.");
        }
    }

    public ModbusTcpClientOptions ToClientOptions()
        => new(Endpoint, UnitId, HardwareAuthorized, ConnectTimeoutMs, IoTimeoutMs);
}
