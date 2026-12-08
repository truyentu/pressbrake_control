using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Application;

/// <summary>
/// Optional non-blocking hook on transport decorators to sync committed
/// machine drive and calibration configs to the loopback 3D simulation sidecar.
/// </summary>
public interface ISimVariantSyncTransport
{
    void TrySyncMachineVariant(MachineDriveConfigDto drive, MachineCalibrationLimitsDto calibration);
}

/// <summary>
/// Non-intrusive ITransport decorator layered above FlightRecordingTransport
/// so every telemetry snapshot is mirrored to MachineSim Studio at up to 60 Hz
/// without blocking the control loop.
/// </summary>
public sealed class SimPublishingTransport
    : ITransport, IProfileSwitchableTransport, ISimVariantSyncTransport, IAsyncDisposable
{
    private readonly ITransport _inner;
    private readonly bool _ownsPublisher;
    private int _disposed;

    public SimPublishingTransport(
        ITransport inner,
        MachineSimStudioPublisher publisher,
        bool ownsPublisher = true)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        Publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        _ownsPublisher = ownsPublisher;
    }

    public MachineSimStudioPublisher Publisher { get; }

    public void SetActiveProfile(MachineProfileKind profile)
    {
        if (_inner is IProfileSwitchableTransport switchable)
            switchable.SetActiveProfile(profile);
    }

    public void TrySyncMachineVariant(MachineDriveConfigDto drive, MachineCalibrationLimitsDto calibration)
        => Publisher.TrySyncMachineVariant(drive, calibration);

    public async Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
    {
        TelemetryFrame frame = await _inner.ReadTelemetryAsync(ct).ConfigureAwait(false);
        Publisher.TryEnqueueTelemetry(frame);
        return frame;
    }

    public Task<TransportReceipt> SendCommandAsync(TransportCommand command, CancellationToken ct)
        => _inner.SendCommandAsync(command, ct);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        if (_ownsPublisher)
            await Publisher.DisposeAsync().ConfigureAwait(false);
        if (_inner is IAsyncDisposable asyncInner)
            await asyncInner.DisposeAsync().ConfigureAwait(false);
    }
}
