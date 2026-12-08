using System.Collections.ObjectModel;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Transport.Fake;

public sealed record Smc606FakeOptions
{
    private static readonly IReadOnlyList<string> DefaultOptionalAxes = Array.AsReadOnly(["X", "R", "Z1", "Z2"]);

    public Smc606FakeOptions(
        string machineId = "M01", MachineProfileKind profile = MachineProfileKind.DualY1Y2,
        long initialBootCounter = 1L, int watchdogTimeoutMs = Smc606ContractConstants.DefaultWatchdogTimeoutMs,
        double maxY1Y2SkewMm = Smc606ContractConstants.DefaultMaxY1Y2SkewMm, double axisSpeedMmPerSec = 50.0,
        int stopDecelMs = 120, IReadOnlyList<string>? mappedOptionalAxes = null)
    {
        MachineId = machineId; Profile = profile; InitialBootCounter = initialBootCounter;
        WatchdogTimeoutMs = watchdogTimeoutMs; MaxY1Y2SkewMm = maxY1Y2SkewMm;
        AxisSpeedMmPerSec = axisSpeedMmPerSec; StopDecelMs = stopDecelMs;
        MappedOptionalAxes = mappedOptionalAxes ?? DefaultOptionalAxes;
    }

    public string MachineId { get; init => field = !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("MachineId must be non-empty.", nameof(MachineId)); } = "M01";
    public MachineProfileKind Profile { get; init => field = value is MachineProfileKind.SingleY or MachineProfileKind.DualY1Y2 ? value : throw new ArgumentOutOfRangeException(nameof(Profile), value, "Profile must be SingleY or DualY1Y2."); } = MachineProfileKind.DualY1Y2;
    public long InitialBootCounter { get; init => field = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(InitialBootCounter), value, "InitialBootCounter must be >= 1."); } = 1L;
    public int WatchdogTimeoutMs { get; init => field = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(WatchdogTimeoutMs), value, "WatchdogTimeoutMs must be > 0."); } = Smc606ContractConstants.DefaultWatchdogTimeoutMs;
    public double MaxY1Y2SkewMm { get; init => field = RequirePositiveFinite(value, nameof(MaxY1Y2SkewMm)); } = Smc606ContractConstants.DefaultMaxY1Y2SkewMm;
    public double AxisSpeedMmPerSec { get; init => field = RequirePositiveFinite(value, nameof(AxisSpeedMmPerSec)); } = 50.0;
    public int StopDecelMs { get; init => field = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(StopDecelMs), value, "StopDecelMs must be > 0."); } = 120;
    public IReadOnlyList<string> MappedOptionalAxes { get; init => field = SnapshotOptionalAxes(value); } = DefaultOptionalAxes;

    public bool Equals(Smc606FakeOptions? other)
        => other is not null && string.Equals(MachineId, other.MachineId, StringComparison.Ordinal)
        && Profile == other.Profile && InitialBootCounter == other.InitialBootCounter && WatchdogTimeoutMs == other.WatchdogTimeoutMs
        && MaxY1Y2SkewMm == other.MaxY1Y2SkewMm && AxisSpeedMmPerSec == other.AxisSpeedMmPerSec && StopDecelMs == other.StopDecelMs
        && MappedOptionalAxes.SequenceEqual(other.MappedOptionalAxes, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(MachineId, StringComparer.Ordinal); hash.Add(Profile); hash.Add(InitialBootCounter);
        hash.Add(WatchdogTimeoutMs); hash.Add(MaxY1Y2SkewMm); hash.Add(AxisSpeedMmPerSec); hash.Add(StopDecelMs);
        foreach (var ax in MappedOptionalAxes) hash.Add(ax, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    private static double RequirePositiveFinite(double v, string n)
        => double.IsFinite(v) && v > 0.0 ? v : throw new ArgumentOutOfRangeException(n, v, $"{n} must be finite and > 0.");

    private static IReadOnlyList<string> SnapshotOptionalAxes(IReadOnlyList<string> axes)
    {
        ArgumentNullException.ThrowIfNull(axes, nameof(MappedOptionalAxes));
        if (axes.Count == 0) return Array.Empty<string>();
        var list = new List<string>(axes.Count);
        foreach (var ax in axes)
        {
            if (ax is not ("X" or "R" or "Z1" or "Z2"))
                throw new ArgumentOutOfRangeException(nameof(MappedOptionalAxes), ax, "Optional axis must be X, R, Z1, or Z2.");
            if (!list.Contains(ax, StringComparer.Ordinal)) list.Add(ax);
        }
        return new ReadOnlyCollection<string>(list);
    }
}
