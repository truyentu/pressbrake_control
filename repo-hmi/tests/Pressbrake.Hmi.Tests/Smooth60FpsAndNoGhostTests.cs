using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class Smooth60FpsAndNoGhostTests
{
    private static DelemShellViewModel CreateThreeBendVm()
    {
        var vm = new DelemShellViewModel();
        vm.Bends.Clear();
        vm.Bends.Add(new DelemBendRow { Step = 1, OrigCrease = 1, LenMm = 240, PosMm = 625, AngleDeg = 90, YMm = 92.94, X1Mm = 171.3, X2Mm = 171.3, R1Mm = 3, Z1Mm = 539, Z2Mm = 711, ForceKn = 38, OpeningMm = 95, Station = 1 });
        vm.Bends.Add(new DelemBendRow { Step = 2, OrigCrease = 2, LenMm = 240, PosMm = 625, AngleDeg = 90, YMm = 92.94, X1Mm = 120.0, X2Mm = 120.0, R1Mm = 3, Z1Mm = 539, Z2Mm = 711, ForceKn = 38, OpeningMm = 95, Station = 1 });
        vm.Bends.Add(new DelemBendRow { Step = 3, OrigCrease = 3, LenMm = 240, PosMm = 625, AngleDeg = 90, YMm = 92.94, X1Mm = 63.5, X2Mm = 63.5, R1Mm = 3, Z1Mm = 539, Z2Mm = 711, ForceKn = 38, OpeningMm = 95, Station = 1 });
        foreach (var al in vm.Alarms) al.SourceCleared = true;
        vm.SelectBend(0);
        vm.RequestNavigateMode("DM06-AUTO");
        return vm;
    }

    [Fact]
    public void FoilCameraSpan_RemainsStrictlyLocked_AcrossEntireBendStroke0To93Deg()
    {
        using var vm = CreateThreeBendVm();
        var tree = vm.FoilSim.ActiveFoilTree!;
        var committed = new Dictionary<string, double>();
        var f0 = FoilHingeKinematicsClient.BuildMachineReindexedFrame(tree, "B1", committed, 0.0, 625.0, false, 64.0, 3.0, stationLengthMm: 250.0);
        var f45 = FoilHingeKinematicsClient.BuildMachineReindexedFrame(tree, "B1", committed, 45.0, 625.0, false, 64.0, 3.0, stationLengthMm: 250.0);
        var f93 = FoilHingeKinematicsClient.BuildMachineReindexedFrame(tree, "B1", committed, 93.0, 625.0, false, 64.0, 3.0, stationLengthMm: 250.0);

        Assert.True(f0.CameraSpanMm >= 160.0);
        Assert.Equal(f0.CameraSpanMm, f45.CameraSpanMm, 6);
        Assert.Equal(f0.CameraSpanMm, f93.CameraSpanMm, 6);
    }

    [Fact]
    public void FoilToolingMeshCache_ReusesSameExtrudedBuffersAcrossFrames_ZeroReTriangulation()
    {
        Point2DDto[] contour = [new(0, 0), new(13, 14), new(13, 100), new(6.5, 100), new(6.5, 120), new(-6.5, 120), new(-6.5, 100), new(-13, 100), new(-13, 14)];
        var m1 = FoilToolingMeshCache.GetOrBuildExtrudedContour(contour, 500f, 750f, flipX: false);
        var m2 = FoilToolingMeshCache.GetOrBuildExtrudedContour(contour, 500f, 750f, flipX: false);
        Assert.NotNull(m1);
        Assert.Same(m1, m2);
        Assert.True(m1!.Indices.Length >= (contour.Length * 4 - 4) * 3);
    }

    [AvaloniaFact]
    public void Right3DDock_OpenGlViewport_IsFullyOpaque_Zero2DGhostBleedThrough()
    {
        using var vm = CreateThreeBendVm();
        var dock = new DelemRight3DAndToolDock(vm);
        Assert.Equal(1.0, dock.Viewport3D.Opacity, 6);
    }

    [AvaloniaFact]
    public async Task SixPhaseAnimation_UpdatesStripInPlace_WithoutFullWindowRefreshAllStuttersMidBend()
    {
        using var vm = CreateThreeBendVm();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();

        try
        {
            vm.TriggerSixPhaseCycle(useTimer: false);
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();

            int midBendFullRefreshes = 0;
            vm.Changed += () => { if (vm.SixPhase.IsRunning) midBendFullRefreshes++; };

            // Drive across phases 1.Fast -> 2.Mute -> 3.Pinch -> 4.Bend (theta > 45 deg) -> 5.Decomp -> 6.TDC
            for (int i = 0; i < 20 && vm.SixPhase.IsRunning; i++)
                vm.SixPhase.AdvanceTick(0.16);
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();

            Assert.Equal(0, midBendFullRefreshes);
            var statusTb = win.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "DelemV2_SixPhaseStatusText");
            Assert.NotNull(statusTb);
            Assert.DoesNotContain("θ=0.0°", statusTb!.Text ?? "");
        }
        finally
        {
            win.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public void SixPhase_VsyncScheduler_DrivesExactRealTime60FpsFrames()
    {
        using var vm = CreateThreeBendVm();
        Action<TimeSpan>? pending = null;
        int scheduledCount = 0;
        vm.AttachAnimationFrameScheduler(cb => { pending = cb; scheduledCount++; });

        vm.TriggerSixPhaseCycle(useTimer: true);
        Assert.True(scheduledCount >= 1);
        Assert.NotNull(pending);

        TimeSpan clock = TimeSpan.Zero;
        int frames = 0;
        while (vm.SixPhase.IsRunning && pending is not null && frames < 400)
        {
            var cb = pending;
            pending = null;
            clock += TimeSpan.FromMilliseconds(16.6667);
            cb(clock);
            frames++;
        }

        Assert.False(vm.SixPhase.IsRunning);
        // 4.20s cycle @ 60 Hz = ~252 frames (allow 245..265)
        Assert.InRange(frames, 245, 265);
        Assert.Equal(1, vm.SelectedBendIndex);
    }
}
