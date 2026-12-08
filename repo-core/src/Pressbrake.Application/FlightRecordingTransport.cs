using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Application;

public sealed class FlightRecordingTransport : ITransport, IProfileSwitchableTransport, IAsyncDisposable
{
    private readonly ITransport _inner;
    private readonly Action<MachineProfileKind>? _profileSwitchFallback;

    public FlightRecordingTransport(
        ITransport inner,
        BlackboxFlightRecorder recorder,
        Action<MachineProfileKind>? profileSwitchFallback = null)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        Recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
        _profileSwitchFallback = profileSwitchFallback;
    }

    public BlackboxFlightRecorder Recorder { get; }

    public void SetActiveProfile(MachineProfileKind profile)
    {
        if (_inner is IProfileSwitchableTransport switchable) switchable.SetActiveProfile(profile);
        else _profileSwitchFallback?.Invoke(profile);
    }

    public async Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct)
    {
        try
        {
            TelemetryFrame frame = await _inner.ReadTelemetryAsync(ct).ConfigureAwait(false);
            Recorder.Record(frame);
            return frame;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Recorder.FlushOnDisconnect(ExtractDisconnectCode(ex));
            throw;
        }
    }

    public async Task<TransportReceipt> SendCommandAsync(TransportCommand command, CancellationToken ct)
    {
        try
        {
            return await _inner.SendCommandAsync(command, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Recorder.FlushOnDisconnect(ExtractDisconnectCode(ex));
            throw;
        }
    }

    public ValueTask DisposeAsync()
        => _inner is IAsyncDisposable asyncDisposable ? asyncDisposable.DisposeAsync() : ValueTask.CompletedTask;

    private static string ExtractDisconnectCode(Exception ex)
        => string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message;
}
