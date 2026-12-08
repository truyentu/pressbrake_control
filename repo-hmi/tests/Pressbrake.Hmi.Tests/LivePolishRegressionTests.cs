using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

[Collection("UiV2HeavyHeadless")]
public sealed class LivePolishRegressionTests
{
    private static async Task YieldUiAsync()
    {
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
    }

    private static string FindGoldenStepPath(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string p = Path.Combine(dir.FullName, "sidecar-g2-overlay", "backend", "tests", "golden_step", "parts", fileName);
            if (File.Exists(p)) return p;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(fileName);
    }

    [AvaloniaFact]
    public async Task Dm01_StepConvert_AutoClosesModalToDm02OnSuccess_AndStaysOpenOnError()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        try
        {
            vm.RequestNavigateMode("DM01-PRODUCTS");
            vm.OpenModal("step");
            await YieldUiAsync();

            // 1. Invalid solid cube (ERR_NON_SHEET_METAL) MUST keep modal open with error text
            vm.SelectedStepFileIndex = 3;
            await YieldUiAsync();
            win.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_StepConvertBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.Equal("step", vm.ActiveModal);
            Assert.Equal("DM01-PRODUCTS", vm.ActiveMode);
            Assert.True(vm.StepUnfoldIsError);

            // 2. Valid Golden STEP L4_05 auto-closes modal and navigates straight to DM02-DRAWING
            var loaded = await vm.LoadExternalStepFileAsync(
                FindGoldenStepPath("L4_05_Trap_MidStroke_PunchBack_Collision_2mm.step"), commitImmediately: false);
            Assert.True(loaded.Ok);
            await YieldUiAsync();
            win.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_StepConvertBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();

            Assert.Null(vm.ActiveModal);
            Assert.Equal("DM02-DRAWING", vm.ActiveMode);
            Assert.False(vm.StepUnfoldIsError);
            Assert.Equal(3, vm.Bends.Count);
        }
        finally
        {
            win.Close();
            await YieldUiAsync();
        }
    }

    [AvaloniaFact]
    public async Task Dm04_MosaicOn3BendStep_RendersProgressive3DFoilPreviews_AndReplacesHardcodedSwap56()
    {
        using var vm = new DelemShellViewModel();
        var win = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1600, initialHeight: 900);
        win.Show();
        await YieldUiAsync();

        try
        {
            // 1. Built-in 11-bend 6000_Cage keeps legacy Swap 5 <-> 6 button
            vm.RequestNavigateMode("DM04-BEND-SEQ");
            vm.OpenModal("mosaic");
            await YieldUiAsync();
            Assert.Contains(win.GetVisualDescendants().OfType<Button>(), b => b.Name == "DelemV2_MosaicSwap56Btn");
            Assert.DoesNotContain(win.GetVisualDescendants().OfType<Button>(), b => b.Name == "DelemV2_MosaicAutoSeqBtn");
            vm.OpenModal(null);

            // 2. Imported 3-bend STEP L4_05 renders real progressive 3D Foil previews & dynamic CAM Auto button
            var loaded = await vm.LoadExternalStepFileAsync(
                FindGoldenStepPath("L4_05_Trap_MidStroke_PunchBack_Collision_2mm.step"), commitImmediately: true);
            Assert.True(loaded.Ok);
            vm.RequestNavigateMode("DM04-BEND-SEQ");
            vm.OpenModal("mosaic");
            await YieldUiAsync();

            Assert.DoesNotContain(win.GetVisualDescendants().OfType<Button>(), b => b.Name == "DelemV2_MosaicSwap56Btn");
            Assert.Contains(win.GetVisualDescendants().OfType<Button>(), b => b.Name == "DelemV2_MosaicAutoSeqBtn");
            Assert.Contains(win.GetVisualDescendants().OfType<Border>(), b => b.Name == "DelemV2_MosaicFoilPreview_1");
            Assert.Contains(win.GetVisualDescendants().OfType<Border>(), b => b.Name == "DelemV2_MosaicFoilPreview_2");
            Assert.Contains(win.GetVisualDescendants().OfType<Border>(), b => b.Name == "DelemV2_MosaicFoilPreview_3");

            var grid = win.GetVisualDescendants().OfType<UniformGrid>().Single(g => g.Name == "DelemV2_MosaicCardGrid");
            Assert.Equal(3, grid.Columns);
            Assert.Equal(VerticalAlignment.Top, grid.VerticalAlignment);
        }
        finally
        {
            win.Close();
            await YieldUiAsync();
        }
    }
}
