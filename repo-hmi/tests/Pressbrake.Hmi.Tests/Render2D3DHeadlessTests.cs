using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using SkiaSharp;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class Render2D3DHeadlessTests
{
    private static Polygon2DDto RectPoly(string role, double x0, double y0, double x1, double y1) => new(role, [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)]);

    private static RenderSceneDto BuildRichScene(long rev, bool withMarkers)
    {
        var polys = new[] { RectPoly("UPPER_BEAM", -40, 55, 40, 80), RectPoly("PUNCH", -12, 22, 12, 54), RectPoly("SHEET", -45, 14, 45, 20), RectPoly("DIE", -22, -18, 22, 12), RectPoly("LOWER_BED", -45, -45, 45, -20), RectPoly("BACKGAUGE_FINGER", 50, 10, 72, 24) };
        var concave = new Point2DDto[] { new(-15, 0), new(15, 0), new(15, 25), new(4, 25), new(4, 10), new(-15, 10) };
        var meshes = polys.Select(p => new ExtrudedMesh3DDto(p.Role, 0, 500, p.Points)).Append(new ExtrudedMesh3DDto("PUNCH", 0, 500, concave)).ToArray();
        var markers = withMarkers ? new CollisionMarkerDto[] { new("SHEET", "PUNCH", new(0, 38), "COLLISION_CRITICAL"), new("SHEET", "DIE", new(-10, -2), "COLLISION_ADVISORY"), new("PUNCH", "BACKGAUGE_FINGER", new(60, 17), "UNVERIFIED_GEOMETRY") } : [];
        return new(rev, polys, meshes, RenderSceneDto.RequiredCollisionBadge, markers);
    }

    private static PartProgramDto MakeTwoBendPartDto() => new("PART-RND-01", "Render 2D3D Part", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 100.0, 20.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 120.0, 500.0, 140.0, 20.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    [Fact]
    public void Skia2DRenderer_RendersAllSixRoles_AllThreeMarkerSeverities_ExtremeFiniteBounds_AndMandatoryBadge()
    {
        var baseScene = BuildRichScene(1, withMarkers: false); var cam = SceneCameraState.Default;
        using var bmpClean = SkiaScene2DRenderer.RenderToBitmap(baseScene, 640, 400, cam);
        Assert.Equal(640, bmpClean.Width); Assert.Equal(400, bmpClean.Height); Assert.Equal(SkiaScene2DRenderer.BackgroundColor, bmpClean.GetPixel(635, 395));
        foreach (var pt in new Point2DDto[] { new(0, 67.5), new(0, 38), new(0, 17), new(0, -3), new(0, -32.5), new(61, 17) })
        {
            var (sx, sy) = SkiaScene2DRenderer.ProjectPoint(baseScene, pt, 640, 400, cam);
            Assert.NotEqual(SkiaScene2DRenderer.BackgroundColor, bmpClean.GetPixel((int)Math.Round(sx), (int)Math.Round(sy)));
        }
        var markerScene = BuildRichScene(2, withMarkers: true);
        using var bmpMarked = SkiaScene2DRenderer.RenderToBitmap(markerScene, 640, 400, cam);
        var (cx, cy) = SkiaScene2DRenderer.ProjectPoint(markerScene, new(0, 38), 640, 400, cam);
        var critPx = bmpMarked.GetPixel((int)Math.Round(cx), (int)Math.Round(cy));
        Assert.True(critPx.Red > 210 && critPx.Green < 80 && critPx.Blue < 80);
        var (ax, ay) = SkiaScene2DRenderer.ProjectPoint(markerScene, new(-10, -2), 640, 400, cam);
        var advPx = bmpMarked.GetPixel((int)Math.Round(ax), (int)Math.Round(ay));
        Assert.True(advPx.Red > 210 && advPx.Green is > 110 and < 185 && advPx.Blue < 70);
        var (ux, uy) = SkiaScene2DRenderer.ProjectPoint(markerScene, new(60, 17), 640, 400, cam);
        var unvPx = bmpMarked.GetPixel((int)Math.Round(ux), (int)Math.Round(uy));
        Assert.True(unvPx.Red > 210 && unvPx.Green > 190 && unvPx.Blue < 100);

        using var bmpNull = SkiaScene2DRenderer.RenderToBitmap(null, 640, 400, new(0, 0, 1.0, 1e200, double.NaN));
        bool nullBadgeInk = false, noSceneInk = false;
        for (int y = 6; y < 24 && !nullBadgeInk; y++) for (int x = 10; x < 220 && !nullBadgeInk; x++) if (bmpNull.GetPixel(x, y) != SkiaScene2DRenderer.BackgroundColor) nullBadgeInk = true;
        for (int y = 28; y < 48 && !noSceneInk; y++) for (int x = 10; x < 160 && !noSceneInk; x++) if (bmpNull.GetPixel(x, y) != SkiaScene2DRenderer.BackgroundColor) noSceneInk = true;
        Assert.True(nullBadgeInk); Assert.True(noSceneInk);

        var extremeScene = new RenderSceneDto(9, [new("SHEET", [new(0, 0), new(1e200, 0), new(10, 10)])], [new("SHEET", 0, 1e200, [new(0, 0), new(20, 0), new(20, 10)])], RenderSceneDto.RequiredCollisionBadge, []);
        using var _ = SkiaScene2DRenderer.RenderToBitmap(extremeScene, 320, 200, cam);
        var extMesh = Mesh3DBufferBuilder.BuildTriangulatedBuffers(extremeScene);
        Assert.Empty(extMesh.Vertices); Assert.False(extMesh.BudgetExceeded);
    }

    [AvaloniaFact]
    public async Task Mesh3DBufferBuilder_GpuBudget_Cache_ReserveRecovery_AndContextLostIdempotency()
    {
        Assert.Equal(128L * 1024 * 1024, GpuResourceBudget.MaxGpuResourceSizeBytes);
        Assert.Equal(HmiAppBuilder.MaxGpuCacheBytes, GpuResourceBudget.MaxGpuResourceSizeBytes);
        var scene = BuildRichScene(10, withMarkers: true);
        var built = Mesh3DBufferBuilder.BuildTriangulatedBuffers(scene);
        var cached = Mesh3DBufferBuilder.BuildTriangulatedBuffers(scene);
        Assert.Same(built.Vertices, cached.Vertices); Assert.Same(built.Indices, cached.Indices);
        Assert.False(built.BudgetExceeded); Assert.True(built.TriangleCount >= 80); Assert.All(built.Vertices, v => Assert.True(float.IsFinite(v)));

        var tightBudget = new GpuResourceBudget { EffectiveBudgetCapBytes = 512 };
        var over = Mesh3DBufferBuilder.BuildTriangulatedBuffers(scene, tightBudget.EffectiveBudgetCapBytes);
        Assert.True(over.BudgetExceeded); Assert.Empty(over.Vertices);

        long nowMs = 2_000; string pipeName = $"rnd-cap-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-RND-CAP", MachineProfileKind.SingleY, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
        await using var client = new LocalIpcClient("hmi-rnd-cap", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        using var vmTight = new Pb01Preview2D3DViewModel(shell, tightBudget, scene);
        Assert.True(vmTight.SelectMode("3D")); Assert.True(vmTight.IsFallback2DActive); Assert.Equal("GPU_MEMORY_BUDGET_EXCEEDED", vmTight.FallbackReasonCode);
        Assert.True(vmTight.SelectMode("2D")); Assert.False(vmTight.IsFallback2DActive); Assert.Null(vmTight.FallbackReasonCode);
        Assert.True(vmTight.SelectMode("3D")); Assert.True(vmTight.IsFallback2DActive);
        tightBudget.EffectiveBudgetCapBytes = 4_096;
        vmTight.Scene = new RenderSceneDto(11, [], [new("SHEET", 0, 50, [new(0, 0), new(10, 0), new(0, 10)])], RenderSceneDto.RequiredCollisionBadge, []);
        Assert.False(vmTight.IsFallback2DActive); Assert.Equal("3D", vmTight.EffectiveMode);

        var ctrlBudget = new GpuResourceBudget { EffectiveBudgetCapBytes = 1_024 };
        var ctrl2d = new SkiaScene2DControl(ctrlBudget);
        Assert.False(ctrl2d.RefreshScene(scene, SceneCameraState.Default, false, nowMs, 320, 200));
        ctrlBudget.EffectiveBudgetCapBytes = GpuResourceBudget.MaxGpuResourceSizeBytes;
        Assert.True(ctrl2d.RefreshScene(scene, SceneCameraState.Default, false, nowMs, 320, 200)); Assert.True(ctrlBudget.AllocatedGpuBytes > 0);
        var glCtrl = new OpenGlScene3DControl(ctrlBudget);
        glCtrl.HandleContextLost(); glCtrl.Dispose(); glCtrl.Dispose();
        Assert.Equal("GL_CONTEXT_UNAVAILABLE", glCtrl.FallbackReasonCode);
        ctrl2d.Dispose(); Assert.Equal(0, ctrlBudget.AllocatedGpuBytes);
    }

    [Fact]
    public void OnDemandRenderGate_EnforcesZeroIdleRedraw_AndExact30HzMovingThrottle()
    {
        var gate = new OnDemandRenderGate(); var cam = SceneCameraState.Default;
        Assert.True(gate.TryShouldRender(1, cam, 640, 400, "2D", false, 1_000)); Assert.Equal(1, gate.RenderCount);
        for (int i = 0; i < 10; i++) Assert.False(gate.TryShouldRender(1, cam, 640, 400, "2D", false, 1_000 + i * 50));
        Assert.Equal(1, gate.RenderCount);
        Assert.True(gate.TryShouldRender(2, cam, 640, 400, "2D", false, 1_600));
        Assert.True(gate.TryShouldRender(2, cam with { YawDeg = 15.0 }, 640, 400, "2D", false, 1_610));
        Assert.Equal(3, gate.RenderCount);

        Assert.True(gate.TryShouldRender(2, cam with { YawDeg = 15.0 }, 640, 400, "2D", true, 2_000));
        Assert.False(gate.TryShouldRender(2, cam with { YawDeg = 15.0 }, 640, 400, "2D", true, 2_033));
        Assert.True(gate.TryShouldRender(2, cam with { YawDeg = 15.0 }, 640, 400, "2D", true, 2_034));
        var hzGate = new OnDemandRenderGate(); int framesIn1Sec = 0;
        for (long ms = 0; ms < 1_000; ms++) if (hzGate.TryShouldRender(1, cam, 640, 400, "2D", true, 5_000 + ms)) framesIn1Sec++;
        Assert.True(framesIn1Sec <= 30);
    }

    [AvaloniaFact]
    public async Task Pb01Preview2D3DOverlay_AcrossProfilesAndLanguages_EnforcesDirtySceneParity_ModalGuard_EscapePopupPriority_StopAndReturn()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 5_000; string pipeName = $"rnd-ui-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-RND-UI", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-rnd-ui", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakeTwoBendPartDto()), "B-1");
            using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false));
            Assert.True(pb01.ToggleSkipCurrentBend()); Assert.True(shell.IsPartDirty);
            using (var dirtyPreview = new Pb01Preview2D3DViewModel(shell))
            {
                Assert.Null(dirtyPreview.Scene); Assert.Equal("STALE_OR_UNSAVED_SCENE", dirtyPreview.SceneStatusCode);
                Assert.Equal(RenderSceneDto.RequiredCollisionBadge, dirtyPreview.CollisionBadgeText);
            }
            Assert.True(pb01.ToggleSkipCurrentBend());
            Assert.True(await pb01.SavePartAsync()); Assert.True(pb01.NextOrAddBend()); Assert.Equal("B-2", shell.ActiveBendId);
            long pinnedRev = shell.WorkingPart!.InputRevision; string pinnedProf = shell.CurrentProfileCode;
            pb01.OpenStepActionPopup(); Assert.False(pb01.OpenSimulationPreview2D3D()); Assert.Equal("MODAL_OPEN", pb01.LastErrorCode); pb01.CloseStepActionPopup();

            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            var pb01View = Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            pb01View.FindControl<Button>("Pb01_Preview2D3DBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB01-PREVIEW-2D3D", shell.CurrentScreenId);
            var previewVm = Assert.IsType<Pb01Preview2D3DViewModel>(shell.CurrentPageViewModel);
            var previewView = Assert.IsType<Pb01Preview2D3DView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.Equal("VALID_SCENE", previewVm.SceneStatusCode); Assert.Equal(RenderSceneDto.RequiredCollisionBadge, previewVm.CollisionBadgeText);

            previewView.FindControl<Button>("Pb01Preview_ToggleModeBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.True(previewVm.IsFallback2DActive); Assert.Equal("2D", previewVm.EffectiveMode);
            Assert.Equal("GL_CONTEXT_UNAVAILABLE", previewVm.FallbackReasonCode); Assert.True(previewView.FindControl<TextBlock>("Pb01Preview_FallbackBannerText")!.IsVisible);

            localizer.SetLanguage("EN"); previewView.Refresh(); Dispatcher.UIThread.RunJobs();
            Assert.Contains("2D", previewView.FindControl<TextBlock>("Pb01Preview_TitleText")!.Text);
            localizer.SetLanguage("VI"); previewView.Refresh(); Dispatcher.UIThread.RunJobs();

            previewVm.Orbit(45.0, 200.0); Assert.Equal(85.0, previewVm.Camera.PitchDeg);
            previewVm.ZoomBy(100.0); Assert.Equal(8.0, previewVm.Camera.Zoom);
            previewVm.Pan(12.5, -8.0); Assert.Equal(12.5, previewVm.Camera.PanX);
            previewView.FindControl<Button>("Pb01Preview_ResetCamBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(SceneCameraState.Default, previewVm.Camera);

            var stopBtn = previewView.FindControl<Button>("Pb01Preview_StopBtn")!; Assert.True(stopBtn.IsEnabled);
            stopBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("STOP_REQUESTED", shell.StopState); Assert.True(shell.ConfirmCorrelatedStopEvidence(shell.PendingStop!.MinSeq + 1, shell.SessionEpoch, true, false));

            Assert.True(shell.Messages.TryIngestEvent(new("RCP-PV-POP", "APP-QTY", PopupKind: "QUANTITY", BatchCount: 5, SourceSession: shell.SessionEpoch, SourceSequence: 1), out _, out _));
            Dispatcher.UIThread.RunJobs(); Assert.NotNull(shell.Messages.ActivePopup);
            previewView.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape }); Dispatcher.UIThread.RunJobs();
            Assert.Null(shell.Messages.ActivePopup); Assert.Equal("PB01-PREVIEW-2D3D", shell.CurrentScreenId);

            previewView.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape }); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal("Pb01_Preview2D3DBtn", shell.LastRestoredTicket?.FocusElementId);
            Assert.Equal("PART-RND-01", shell.WorkingPart.PartId); Assert.Equal("B-2", shell.ActiveBendId);
            Assert.Equal(pinnedRev, shell.WorkingPart.InputRevision); Assert.Equal(pinnedProf, shell.CurrentProfileCode);
            Assert.Equal(0, shell.GpuBudget.AllocatedGpuBytes); window.Close();
        }
    }
}
