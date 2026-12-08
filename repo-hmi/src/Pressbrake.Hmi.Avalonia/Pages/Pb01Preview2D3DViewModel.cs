using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed class Pb01Preview2D3DViewModel(
    KioskShellViewModel shell,
    GpuResourceBudget? budget = null,
    RenderSceneDto? overrideScene = null) : IDisposable
{
    private RenderSceneDto? _overrideScene = overrideScene;
    private int _disposed;

    public KioskShellViewModel Shell { get; } = shell ?? throw new ArgumentNullException(nameof(shell));
    public GpuResourceBudget Budget { get; } = budget ?? shell.GpuBudget;

    public RenderSceneDto? Scene
    {
        get => ResolveValidScene();
        set
        {
            _overrideScene = value;
            ReconcileBudgetFallback();
            Shell.RaiseShellChanged();
        }
    }

    public string SceneStatusCode => Scene is not null ? "VALID_SCENE" : "STALE_OR_UNSAVED_SCENE";
    public string RequestedMode { get; private set; } = "2D";
    public bool IsFallback2DActive { get; private set; }
    public string EffectiveMode => IsFallback2DActive ? "2D" : RequestedMode;
    public string? FallbackReasonCode { get; private set; }
    public string? LastErrorCode { get; private set; }
    public SceneCameraState Camera { get; private set; } = SceneCameraState.Default;
    public bool SimulateGlUnavailable { get; set; }
    public long GpuAllocatedBytes => Budget.AllocatedGpuBytes;

    public bool AnyAxisMoving
        => Shell.LatestSimFrame?.Axes?.Any(a => a.Moving) == true ||
           Shell.LatestSnapshot?.LatestTelemetry?.CyclePhase is "Preparing" or "Positioning" or "Bending" or "Returning";

    public string CollisionBadgeText => Scene?.CollisionBadge ?? RenderSceneDto.RequiredCollisionBadge;

    public string CollisionSummaryText
    {
        get
        {
            if (Scene is not { } s) return "—";
            if (s.CollisionMarkers.Count == 0) return "0";
            string sevs = string.Join(", ", s.CollisionMarkers.Select(m => m.Severity).Distinct(StringComparer.Ordinal));
            return FormattableString.Invariant($"{s.CollisionMarkers.Count}: {sevs}");
        }
    }

    internal event Action? Disposed;

    private RenderSceneDto? ResolveValidScene()
    {
        if (_overrideScene is not null) return _overrideScene;
        if (Shell.IsCoreDisconnected ||
            Shell.LatestSnapshot is not { CurrentScene: { } sc } snap ||
            Shell.WorkingPart is not { IsUnnamed: false } wp ||
            Shell.IsPartDirty ||
            snap.ActivePartId != wp.PartId)
            return null;
        string snapProfile = snap.Profile.Kind == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
        return snapProfile == Shell.CurrentProfileCode ? sc : null;
    }

    public bool SelectMode(string mode)
    {
        if (mode is not ("2D" or "3D")) return false;
        RequestedMode = mode;
        if (mode == "2D")
        {
            if (FallbackReasonCode == "GPU_MEMORY_BUDGET_EXCEEDED")
            {
                IsFallback2DActive = false;
                FallbackReasonCode = null;
            }
        }
        else if (SimulateGlUnavailable || FallbackReasonCode == "GL_CONTEXT_UNAVAILABLE")
        {
            ActivateFallback2D("GL_CONTEXT_UNAVAILABLE");
        }
        else
        {
            ReconcileBudgetFallback();
        }
        Shell.RaiseShellChanged();
        return true;
    }

    public void Toggle2D3D() => SelectMode(RequestedMode == "2D" ? "3D" : "2D");

    public void ActivateFallback2D(string reasonCode)
    {
        if (IsFallback2DActive && FallbackReasonCode == reasonCode) return;
        IsFallback2DActive = true;
        FallbackReasonCode = reasonCode;
        Shell.RaiseShellChanged();
    }

    public void Orbit(double dYawDeg, double dPitchDeg)
    {
        if (!double.IsFinite(dYawDeg) || !double.IsFinite(dPitchDeg)) return;
        Camera = Camera with
        {
            YawDeg = (Camera.YawDeg + dYawDeg) % 360.0,
            PitchDeg = Math.Clamp(Camera.PitchDeg + dPitchDeg, -85.0, 85.0)
        };
        Shell.RaiseShellChanged();
    }

    public void ZoomBy(double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0) return;
        Camera = Camera with { Zoom = Math.Clamp(Camera.Zoom * factor, 0.25, 8.0) };
        Shell.RaiseShellChanged();
    }

    public void Pan(double dxMm, double dyMm)
    {
        if (!double.IsFinite(dxMm) || !double.IsFinite(dyMm)) return;
        Camera = Camera with
        {
            PanX = Math.Clamp(Camera.PanX + dxMm, -1_000_000.0, 1_000_000.0),
            PanY = Math.Clamp(Camera.PanY + dyMm, -1_000_000.0, 1_000_000.0)
        };
        Shell.RaiseShellChanged();
    }

    public void ResetCamera()
    {
        Camera = SceneCameraState.Default;
        Shell.RaiseShellChanged();
    }

    public bool HandleEscape()
        => Shell.Messages.ActivePopup is not null ? Shell.Messages.DismissPopupHeadEscape() : CloseOverlay();

    public bool CloseOverlay()
    {
        if (Shell.ReturnToCaller(Shell.CreatePageViewModel))
        {
            LastErrorCode = null;
            return true;
        }
        LastErrorCode = Shell.NavigationRejectionCode ?? "RETURN_CONTEXT_INVALIDATED";
        Shell.RaiseShellChanged();
        return false;
    }

    public Task<bool> RequestStopAsync(CancellationToken ct = default)
        => Shell.RequestCorrelatedStopAsync("PB01-PREVIEW-2D3D", ct);

    private void ReconcileBudgetFallback()
    {
        if (RequestedMode != "3D" || FallbackReasonCode == "GL_CONTEXT_UNAVAILABLE") return;
        if (Mesh3DBufferBuilder.BuildTriangulatedBuffers(Scene, Budget.EffectiveBudgetCapBytes).BudgetExceeded)
            ActivateFallback2D("GPU_MEMORY_BUDGET_EXCEEDED");
        else if (FallbackReasonCode == "GPU_MEMORY_BUDGET_EXCEEDED")
        {
            IsFallback2DActive = false;
            FallbackReasonCode = null;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
            Disposed?.Invoke();
    }
}
