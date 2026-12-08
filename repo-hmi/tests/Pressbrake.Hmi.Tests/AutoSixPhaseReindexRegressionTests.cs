using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class AutoSixPhaseReindexRegressionTests
{
    private static DelemShellViewModel CreateThreeBendClearVm()
    {
        var vm = new DelemShellViewModel();
        vm.Bends.Clear();
        vm.Bends.Add(new DelemBendRow { Step = 1, OrigCrease = 1, LenMm = 240, PosMm = 625, AngleDeg = 90, YMm = 92.94, X1Mm = 171.3, X2Mm = 171.3, R1Mm = 3, Z1Mm = 539, Z2Mm = 711, ForceKn = 38, OpeningMm = 95, Station = 1 });
        vm.Bends.Add(new DelemBendRow { Step = 2, OrigCrease = 3, LenMm = 240, PosMm = 625, AngleDeg = 90, YMm = 92.94, X1Mm = 120.0, X2Mm = 120.0, R1Mm = 3, Z1Mm = 539, Z2Mm = 711, ForceKn = 38, OpeningMm = 95, Station = 1 });
        vm.Bends.Add(new DelemBendRow { Step = 3, OrigCrease = 2, LenMm = 240, PosMm = 625, AngleDeg = 90, YMm = 92.94, X1Mm = 63.5, X2Mm = 63.5, R1Mm = 3, Z1Mm = 539, Z2Mm = 711, ForceKn = 38, OpeningMm = 95, Station = 1 });
        foreach (var al in vm.Alarms) al.SourceCleared = true;
        vm.SelectBend(0);
        vm.SetStockCount(20);
        vm.RequestNavigateMode("DM06-AUTO");
        return vm;
    }

    private static void TickUntilIdle(SixPhaseBendCycleController six, int maxTicks = 80)
    {
        for (int i = 0; i < maxTicks && six.IsRunning; i++)
            six.AdvanceTick(0.15);
    }

    [AvaloniaFact]
    public void Dm06_SixPhaseCycle_AutoAdvancesStep1ToStep2ToStep3_AndDecrementsStockOnLastBend()
    {
        using var vm = CreateThreeBendClearVm();
        Assert.Equal(0, vm.SelectedBendIndex);

        // Bend 1 -> completes -> automatically Re-indexes to Bend 2 (index 1) with Bend 1 committed
        vm.TriggerSixPhaseCycle(useTimer: false);
        Assert.True(vm.SixPhase.IsRunning);
        TickUntilIdle(vm.SixPhase);
        Assert.Equal(1, vm.SelectedBendIndex);
        Assert.Equal(1, vm.CycleDoneCount);
        Assert.Equal(20, vm.StockCount);
        Assert.Single(vm.FoilSim.CommittedAnglesThetaDeg);

        // Bend 2 -> completes -> automatically Re-indexes to Bend 3 (index 2) with Bends 1 & 2 committed
        vm.TriggerSixPhaseCycle(useTimer: false);
        TickUntilIdle(vm.SixPhase);
        Assert.Equal(2, vm.SelectedBendIndex);
        Assert.Equal(2, vm.CycleDoneCount);
        Assert.Equal(20, vm.StockCount);
        Assert.Equal(2, vm.FoilSim.CommittedAnglesThetaDeg.Count);

        // Bend 3 (final) -> keeps finished 3-bend part visible, decrements StockCount once
        vm.TriggerSixPhaseCycle(useTimer: false);
        TickUntilIdle(vm.SixPhase);
        Assert.Equal(2, vm.SelectedBendIndex);
        Assert.Equal(3, vm.CycleDoneCount);
        Assert.Equal(19, vm.StockCount);
        Assert.Equal("COMPLETED", vm.CycleStatusText);

        // 4th press starts next blank automatically from Step 1 (index 0)
        vm.TriggerSixPhaseCycle(useTimer: false);
        Assert.Equal(0, vm.SelectedBendIndex);
        Assert.True(vm.SixPhase.IsRunning);
    }

    [AvaloniaFact]
    public void Dm06_StartCycle_RunsAllThreeBendsContinuously_AndStopHaltsImmediately()
    {
        using var vm = CreateThreeBendClearVm();
        var visitedSteps = new HashSet<int>();
        vm.Changed += () => visitedSteps.Add(vm.SelectedBendIndex);

        vm.TriggerStartCycle(useTimer: false);
        Assert.True(vm.SixPhase.IsRunning);
        visitedSteps.Add(vm.SelectedBendIndex);

        // Drive ticks across all 3 bends (3 * ~4.2s = ~12.6s -> 140 ticks * 0.15s = 21s budget)
        for (int i = 0; i < 160 && vm.SixPhase.IsRunning; i++)
        {
            vm.SixPhase.AdvanceTick(0.15);
            visitedSteps.Add(vm.SelectedBendIndex);
        }

        Assert.False(vm.SixPhase.IsRunning);
        Assert.Contains(0, visitedSteps);
        Assert.Contains(1, visitedSteps);
        Assert.Contains(2, visitedSteps);
        Assert.Equal(3, vm.CycleDoneCount);
        Assert.Equal(19, vm.StockCount);
        Assert.Equal("COMPLETED", vm.CycleStatusText);

        // Start next sheet and immediately hit STOP -> must halt SixPhase and stop auto-advance
        vm.TriggerStartCycle(useTimer: false);
        Assert.Equal(0, vm.SelectedBendIndex);
        Assert.True(vm.SixPhase.IsRunning);
        vm.SixPhase.AdvanceTick(0.15);
        vm.TriggerStop();
        Assert.False(vm.SixPhase.IsRunning);
        Assert.Equal("STOPPED", vm.CycleStatusText);
        Assert.Equal(0, vm.SelectedBendIndex);
    }

    [AvaloniaFact]
    public async Task Dm04_PlayAllSequence_CompletionRestoresSoftkeyLabelFromStopToPlayAll()
    {
        using var vm = CreateThreeBendClearVm();
        vm.RequestNavigateMode("DM04-BEND-SEQ");

        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();

        try
        {
            vm.TriggerFoilPlayAllSequence(useTimer: false);
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();

            var playBtnDuring = win.GetVisualDescendants().OfType<Button>().First(b => b.Name == "DelemV2_SeqPlayAllBtn");
            string duringTxt = string.Join(" ", playBtnDuring.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""));
            Assert.Contains("Dừng", duringTxt);

            for (int f = 0; f < 220 && vm.FoilSim.IsAnimating; f++)
                vm.FoilSim.AdvanceAnimationTick(0.05);
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();

            Assert.False(vm.FoilSim.IsAnimating);
            Assert.Equal(2, vm.SelectedBendIndex);
            var playBtnAfter = win.GetVisualDescendants().OfType<Button>().First(b => b.Name == "DelemV2_SeqPlayAllBtn");
            string afterTxt = string.Join(" ", playBtnAfter.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""));
            Assert.Contains("Chạy 1→N", afterTxt);
        }
        finally
        {
            win.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
