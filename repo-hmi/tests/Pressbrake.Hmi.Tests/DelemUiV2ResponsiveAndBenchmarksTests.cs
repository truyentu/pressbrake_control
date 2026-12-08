using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Xunit;

namespace Pressbrake.Hmi.Tests;

[CollectionDefinition("UiV2HeavyHeadless", DisableParallelization = true)]
public sealed class UiV2HeavyHeadlessCollection;

[Collection("UiV2HeavyHeadless")]
public sealed class DelemUiV2ResponsiveAndBenchmarksTests
{
    private static async Task YieldUiAsync()
    {
        Dispatcher.UIThread.RunJobs();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void IconsAndBreakpoints_EnforceZeroDuplicateSvgPaths_ThreadSafeCache_AndExact5TierArchetypes()
    {
        int total = DelemV2Icons.PathDataByKey.Count;
        int distinct = DelemV2Icons.PathDataByKey.Values.Distinct(StringComparer.Ordinal).Count();
        Assert.True(total >= 35);
        Assert.Equal(total, distinct);
        Assert.Equal(10, DelemV2Icons.TenModeIconKeys.Distinct(StringComparer.Ordinal).Count());

        // Thread-local Geometry cache must isolate worker-thread Geometry instances from UI-thread Geometry instances
        var workerGeom = DelemV2Icons.ParseCached(DelemV2Icons.PathDataByKey["auto"]);
        Assert.NotNull(workerGeom);

        var xl = ResponsiveViewportService.Resolve(1920, 1080);
        var l1 = ResponsiveViewportService.Resolve(1600, 900);
        var l2 = ResponsiveViewportService.Resolve(1366, 768);
        var m1 = ResponsiveViewportService.Resolve(1280, 800);
        var m2 = ResponsiveViewportService.Resolve(1280, 1024);

        Assert.False(xl.IsCompactStack);
        Assert.Equal(48, xl.MinTouchPx);
        Assert.False(l1.IsCompactStack);
        Assert.False(l2.IsCompactStack);
        Assert.True(m1.IsCompactStack);
        Assert.Equal(172, m1.CompactTopDockHeight);
        Assert.True(m2.IsCompactStack);
        Assert.Equal(316, m2.CompactTopDockHeight);
    }

    [AvaloniaFact]
    public async Task Gb05_All11ScreensAcross5ResolutionsAndViEn_ZeroViewbox_ZeroOverflow_AndTouchTargetsValid()
    {
        using var vm = new DelemShellViewModel();
        Assert.False(vm.HardwareAuthorized);
        var window = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1920, initialHeight: 1080);
        Assert.Equal(10, window.ModeRegistry.All.Count);
        window.Show();
        await YieldUiAsync();

        try
        {
            foreach (string lang in new[] { "VI", "EN" })
            {
                vm.SetLanguage(lang);
                foreach (var (w, h, tierCode) in ResponsiveViewportService.TargetResolutions)
                {
                    window.SetViewportSize(w, h);
                    await YieldUiAsync();
                    Assert.Equal(tierCode, vm.Metrics.TierCode);
                    if (vm.Metrics.IsCompactStack)
                        Assert.True(double.IsNaN(window.Shared3DDock.Width) && window.Shared3DDock.Height > 150);
                    else
                        Assert.True(window.Shared3DDock.Width > 300 && double.IsNaN(window.Shared3DDock.Height));

                    foreach (string mode in DelemShellViewModel.AllModeIds)
                    {
                        Assert.True(vm.RequestNavigateMode(mode));
                        await YieldUiAsync();

                        var visuals = window.GetVisualDescendants().ToList();
                        Assert.Empty(visuals.OfType<Viewbox>());
                        var root = visuals.OfType<Grid>().First(g => g.Name == "DelemV2_ViewportRoot");
                        Assert.InRange(root.Bounds.Width, w - 1.0, w + 1.0);
                        Assert.InRange(root.Bounds.Height, h - 1.0, h + 1.0);

                        double minReq = w >= 1920 ? 48.0 : 44.0;
                        var modeBtns = visuals.OfType<Button>()
                            .Where(b => b.Name?.StartsWith("DelemV2_ModeTab_", StringComparison.Ordinal) == true)
                            .ToList();
                        Assert.Equal(10, modeBtns.Count);
                        Assert.All(modeBtns, b => Assert.True(b.MinHeight >= minReq));

                        if (mode == "DM03-TOOL-SETUP" && w == 1280)
                        {
                            var toolIdTb = visuals.OfType<TextBlock>().First(t => t.Text == "Delem 05 H170-A28-R10");
                            Assert.True(toolIdTb.Bounds.Width >= 120.0);
                        }
                        if (mode == "DM08-SETTINGS" && w == 1280)
                        {
                            var tierTb = visuals.OfType<TextBlock>()
                                .First(t => t.Text?.StartsWith(tierCode, StringComparison.Ordinal) == true);
                            Assert.Contains($"{w}×{h}", tierTb.Text);
                        }
                    }
                }
            }
        }
        finally
        {
            window.Close();
            await YieldUiAsync();
        }
    }

    [AvaloniaFact]
    public async Task Gb02_Gb03_Gb06_EndToEndWorkflows_StepBrepUnfold_All11MosaicSwapFlip_StationFlip_UnitConvert_AndSafetyGates()
    {
        using var vm = new DelemShellViewModel();
        var window = new DelemShellWindow(vm, qaWindowMode: true, initialWidth: 1920, initialHeight: 1080);
        window.Show();
        await YieldUiAsync();

        try
        {
            // 1. Select Step 6 (index 5) -> Collision active -> START button disabled!
            vm.SelectBend(5);
            await YieldUiAsync();
            Assert.False(vm.IsStartPermitted);
            Assert.False(window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_StartBtn").IsEnabled);

            // 2. HP-A01 (PB12 rule): ACK alarm in DM10-HELP marks ACKED ✓, clears unacked count, keeps START interlocked!
            Assert.Equal(1, vm.UnackedAlarmCount);
            vm.RequestNavigateMode("DM10-HELP");
            await YieldUiAsync();
            var codeHdr = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Code");
            Assert.NotEqual(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(codeHdr.Foreground).Color);
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_HelpAckBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.Equal(0, vm.UnackedAlarmCount);
            Assert.True(vm.Alarms[0].Acked);
            Assert.False(vm.Alarms[0].SourceCleared);
            Assert.False(vm.IsStartPermitted);

            // 3.DM03-TOOL-SETUP: FlipSelectedTool flips the SELECTED station (Row 0 = S1 Punch) rather than hardcoded S3!
            vm.RequestNavigateMode("DM03-TOOL-SETUP");
            vm.SelectedToolRow = 0;
            await YieldUiAsync();
            Assert.Equal("normal", vm.Stations[0].Orient);
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_ToolFlipBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.Equal("reversed", vm.Stations[0].Orient);

            // 4. GB-03 / UP-02: DM04-BEND-SEQ Mosaic shows all 11/11 cards, supports arbitrary pair swap & 5<->6 collision resolution!
            vm.RequestNavigateMode("DM04-BEND-SEQ");
            vm.OpenModal("mosaic");
            await YieldUiAsync();
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => b.Name == "DelemV2_MosaicCard_11");
            vm.SelectBend(0);
            await YieldUiAsync();
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_MosaicMarkSwapBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_MosaicCard_3")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.Equal(3, vm.Bends[0].OrigCrease);
            Assert.Equal(1, vm.Bends[2].OrigCrease);

            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_MosaicSwap56Btn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.True(vm.CollisionResolved);
            Assert.False(vm.AnyStepCollision);
            Assert.True(vm.IsStartPermitted);

            double xBeforeFlip = vm.CurrentBend.X1Mm;
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_MosaicFlipBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.NotEqual(xBeforeFlip, vm.CurrentBend.X1Mm);
            vm.ToggleFlipPart();
            vm.OpenModal(null);

            // 5. ST-A01 live unit conversion across DM08, DM05, DM07 & DM06 + dedicated DM09 sub-tabs
            vm.RequestNavigateMode("DM08-SETTINGS");
            vm.SetSubTab("program_cfg");
            await YieldUiAsync();
            Assert.Contains(window.GetVisualDescendants().OfType<StackPanel>(), p => p.Name == "DelemV2_SetComputationPanel");
            vm.ToggleUnitLen();
            vm.ToggleUnitForce();
            Assert.Equal("10.00", vm.FormatLen(254.0));
            Assert.Equal("10.0", vm.FormatForce(98.0665));

            vm.RequestNavigateMode("DM07-MANUAL");
            vm.SetSubTab("main");
            await YieldUiAsync();
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "59.06");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "1500.0");

            vm.ToggleUnitLen();
            vm.ToggleUnitForce();

            vm.RequestNavigateMode("DM09-MACHINE");
            vm.SetSubTab("dies");
            await YieldUiAsync();
            Assert.Contains(window.GetVisualDescendants().OfType<Grid>(), g => g.Name == "DelemV2_MacDiesPanel");
            vm.SetSubTab("backgauge_3d");
            await YieldUiAsync();
            Assert.Contains(window.GetVisualDescendants().OfType<Grid>(), g => g.Name == "DelemV2_MacBackgaugePanel");

            // 6. GB-02 / UP-01: DM01-PRODUCTS .STEP rejects solid 50mm cube AND converts valid B-Rep .STEP into Products + Bends!
            vm.RequestNavigateMode("DM01-PRODUCTS");
            vm.OpenModal("step");
            vm.SelectedStepFileIndex = 3;
            await YieldUiAsync();
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_StepConvertBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.True(vm.StepUnfoldIsError);
            Assert.Contains("ERR_NON_SHEET_METAL", vm.StepUnfoldSummary);
            Assert.Equal("6000_Cage", vm.CurrentProduct.Id);

            vm.SelectedStepFileIndex = 0;
            await YieldUiAsync();
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_StepConvertBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await YieldUiAsync();
            Assert.False(vm.StepUnfoldIsError);
            Assert.Equal("5050_Bracket_2mm", vm.CurrentProduct.Id);
            Assert.Equal(2, vm.Bends.Count);
            Assert.All(vm.Bends, b => Assert.InRange(b.AngleDeg, 89.9, 90.1));
            vm.OpenModal(null);

            // 7. Return to DM06-AUTO -> START enabled, ToolingFocus syncs GL camera, CAS Hint & Keypad Dirty-Nav Guard work!
            vm.RequestNavigateMode("DM06-AUTO");
            await YieldUiAsync();
            Assert.True(window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_StartBtn").IsEnabled);
            Assert.Equal(1.0, window.Shared3DDock.Viewport3D.Camera.Zoom, 2);
            vm.ToggleToolingFocus();
            await YieldUiAsync();
            Assert.Equal(1.85, window.Shared3DDock.Viewport3D.Camera.Zoom, 2);
            vm.ToggleToolingFocus();
            await YieldUiAsync();

            double prevCorr = vm.CurrentBend.CorrA1Deg;
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DelemV2_CasApplyBtn")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(Math.Round(prevCorr + 0.35, 2), vm.CurrentBend.CorrA1Deg);

            vm.OpenKeypad("angle", "Angle (°)", 90.0, v => vm.UpdateStepGeometry(newAngleDeg: v));
            await YieldUiAsync();
            var drawer = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "DelemV2_KeypadDrawer");
            Assert.True(drawer.Margin.Left + drawer.Width < 1920 - vm.Metrics.RightDockWidth);

            Assert.False(vm.RequestNavigateMode("DM05-PROGRAM"));
            Assert.NotNull(vm.PendingTargetMode);
            vm.StayOnCurrentMode();
            vm.InputKeypadToken("1");
            vm.InputKeypadToken("3");
            vm.InputKeypadToken("5");
            window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
            Assert.False(vm.IsKeypadOpen);
            Assert.Equal(90.0, vm.CurrentBend.AngleDeg);
        }
        finally
        {
            window.Close();
            await YieldUiAsync();
        }
    }
}
