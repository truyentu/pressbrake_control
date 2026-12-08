using System.Globalization;
using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Application;

public sealed class BlackboxFlightRecorder
{
    public const int DefaultCapacity = 512;
    public const string DefaultOutputDirectory = "debug_output/flight-recorder";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly object _gate = new();
    private readonly TelemetryFrame?[] _ring;
    private readonly Func<DateTimeOffset> _utcNow;
    private int _head;
    private int _count;
    private int _flushSeq;
    private bool _wasFaulted;
    private bool _wasStoLatched;
    private bool _wasEmergencyStopReq;
    private string? _lastFlushedFilePath;

    public BlackboxFlightRecorder(
        string? outputDirectory = null,
        int capacity = DefaultCapacity,
        Func<DateTimeOffset>? utcNow = null)
    {
        if (capacity < 1)
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Capacity must be >= 1.");
        OutputDirectory = string.IsNullOrWhiteSpace(outputDirectory) ? DefaultOutputDirectory : outputDirectory;
        _ring = new TelemetryFrame?[capacity];
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public string OutputDirectory { get; }
    public int Capacity => _ring.Length;
    public int Count { get { lock (_gate) return _count; } }
    public int FlushCount { get { lock (_gate) return _flushSeq; } }
    public string? LastFlushedFilePath { get { lock (_gate) return _lastFlushedFilePath; } }

    public string? Record(TelemetryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        string? triggerReason = null;
        TelemetryFrame[]? snapshot = null;

        lock (_gate)
        {
            _ring[_head] = frame;
            _head = (_head + 1) % _ring.Length;
            if (_count < _ring.Length) _count++;

            bool isFaulted = string.Equals(frame.CyclePhase, "FaultStopped", StringComparison.Ordinal)
                || string.Equals(frame.CyclePhase, "Faulted", StringComparison.Ordinal);
            bool isSto = frame.SafetyStoLatched;
            bool isEmergencyStopReq = string.Equals(frame.CyclePhase, "StopRequested", StringComparison.Ordinal)
                && (isSto || string.Equals(frame.Pedal, "EmergencyStop", StringComparison.Ordinal)
                    || (frame.ActiveFaultCodes is { Count: > 0 }));

            if (isFaulted && !_wasFaulted) triggerReason = "FAULT_STOPPED";
            else if (isSto && !_wasStoLatched) triggerReason = "SAFETY_STO_LATCHED";
            else if (isEmergencyStopReq && !_wasEmergencyStopReq) triggerReason = "EMERGENCY_STOP_REQUESTED";

            _wasFaulted = isFaulted;
            _wasStoLatched = isSto;
            _wasEmergencyStopReq = isEmergencyStopReq;

            if (triggerReason is not null) snapshot = CaptureOrderedNoLock();
        }

        return triggerReason is not null ? WriteJsonlFile(triggerReason, snapshot!) : null;
    }

    public string FlushOnDisconnect(string? errorCode)
    {
        string reason = string.IsNullOrWhiteSpace(errorCode)
            ? "DISCONNECT"
            : $"DISCONNECT_{SanitizeReason(errorCode)}";
        return Flush(reason);
    }

    public string Flush(string reason)
    {
        TelemetryFrame[] snapshot;
        lock (_gate) snapshot = CaptureOrderedNoLock();
        return WriteJsonlFile(SanitizeReason(reason), snapshot);
    }

    public IReadOnlyList<TelemetryFrame> SnapshotChronological()
    {
        lock (_gate) return CaptureOrderedNoLock();
    }

    private TelemetryFrame[] CaptureOrderedNoLock()
    {
        if (_count == 0) return [];
        var ordered = new TelemetryFrame[_count];
        int start = (_head - _count + _ring.Length) % _ring.Length;
        for (int i = 0; i < _count; i++)
            ordered[i] = _ring[(start + i) % _ring.Length]!;
        return ordered;
    }

    private string WriteJsonlFile(string sanitizedReason, TelemetryFrame[] frames)
    {
        Directory.CreateDirectory(OutputDirectory);
        DateTimeOffset now = _utcNow().ToUniversalTime();
        string stamp = now.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);
        int seq;
        lock (_gate) seq = ++_flushSeq;

        string baseName = $"blackbox-{stamp}-{sanitizedReason}";
        string path = Path.Combine(OutputDirectory, $"{baseName}.jsonl");
        if (File.Exists(path)) path = Path.Combine(OutputDirectory, $"{baseName}-{seq}.jsonl");

        using (var writer = new StreamWriter(path, append: false, Utf8NoBom))
        {
            if (frames.Length == 0)
            {
                string meta = JsonSerializer.Serialize(
                    new { eventKind = sanitizedReason, utc = now.ToString("O", CultureInfo.InvariantCulture), frameCount = 0 },
                    ContractJson.DefaultOptions);
                writer.WriteLine(meta);
            }
            else
            {
                for (int i = 0; i < frames.Length; i++)
                    writer.WriteLine(JsonSerializer.Serialize(frames[i], ContractJson.DefaultOptions));
            }
        }

        lock (_gate) _lastFlushedFilePath = path;
        return path;
    }

    private static string SanitizeReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return "EVENT";
        Span<char> buf = stackalloc char[Math.Min(reason.Length, 64)];
        int len = 0;
        for (int i = 0; i < reason.Length && len < buf.Length; i++)
        {
            char c = reason[i];
            buf[len++] = char.IsLetterOrDigit(c) || c is '-' or '_' ? char.ToUpperInvariant(c) : '_';
        }
        return len == 0 ? "EVENT" : new string(buf[..len]);
    }
}
