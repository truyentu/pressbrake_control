using Avalonia.Controls;

namespace Pressbrake.Hmi.Avalonia.Features.Simulation;

public sealed record ExternalSimLaunchResult(bool Launched, string Strategy, string? ErrorCode = null);

/// <summary>
/// Out-of-process viewport host contract keeping WebGL GPU allocations strictly
/// outside the Pressbrake.Hmi.Avalonia process (preserving the 128 MB GPU budget).
/// </summary>
public interface IExternalSimViewportHost : IDisposable
{
    bool IsOpen { get; }
    Uri? ActiveEmbedUri { get; }
    Task<ExternalSimLaunchResult> LaunchAsync(Uri embedUri, TopLevel? topLevel = null, CancellationToken ct = default);
    void Close();
}
