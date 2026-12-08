using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class MachineSettingsHmiTests
{
    private static void Click(Control root, string name)
    {
        var btn = Assert.IsType<Button>(root.FindControl<Button>(name));
        btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitIdleAsync(KioskShellViewModel shell)
    {
        for (int i = 0; i < 80 && shell.IsIpcBusy; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(10); }
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task MachineSettings_DriveAndCalib8Subtabs_KinematicsPreviewApply_NoScaleVisibility_Iso12622Gate_ViEn_AndDirtyQuitGuard()
    {
        long nowMs = 5_000; string pipe = $"ms-hmi-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MS-01", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-ms-01", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        var localizer = new HmiLocalizer();
        using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
        Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

        Assert.True(shell.NavigateTo("NAV-MENU"));
        var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
        Assert.True(nav.SelectItem("NM02")); Assert.True(nav.SelectItem("NM05")); Assert.True(nav.SelectItem("NM07"));
        Dispatcher.UIThread.RunJobs();

        var vm = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel);
        var view = Assert.IsType<ParametersQuitView>(
            window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

        // Operator/Setup initial state hides Service Machine Settings buttons
        Assert.Equal("OVERVIEW", vm.MachineSettings.ActiveSection);
        Assert.False(view.FindControl<Button>("Ms_OpenDriveBtn")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<Button>("Ms_OpenCalibBtn")!.IsEffectivelyVisible);

        // Service unlock reveals Ms_OpenDriveBtn & Ms_OpenCalibBtn
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.FindControl<Button>("Ms_OpenDriveBtn")!.IsEffectivelyVisible);
        Assert.True(view.FindControl<Button>("Ms_OpenCalibBtn")!.IsEffectivelyVisible);

        // Open Controller / Drive (4 sub-tabs)
        Click(view, "Ms_OpenDriveBtn");
        await WaitIdleAsync(shell);
        Assert.Equal("DRIVE", vm.MachineSettings.ActiveSection);
        Assert.True(view.FindControl<Border>("Ms_EditorHost")!.IsEffectivelyVisible);

        // Tab 0: Switch to SingleScrewY -> disables Y2 and sets CROWN channel to Db25Axis5
        var topoCombo = view.FindControl<ComboBox>("Ms_Drive_RamTopologyCombo")!;
        topoCombo.SelectedItem = RamTopologyKind.SingleScrewY;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(AxisChannelKind.Db25Axis5, view.FindControl<ComboBox>("Ms_Drive_CrownChannelCombo")!.SelectedItem);

        // Tab 1: Odd ratio 7:1 gearbox + 24:38 pulley -> verify derived math & Y2 pill hidden
        Click(view, "Ms_DriveTab_1");
        Assert.False(view.FindControl<Button>("Ms_AxisBtn_Y2")!.IsEffectivelyVisible);
        Assert.True(view.FindControl<Button>("Ms_AxisBtn_CROWN")!.IsEffectivelyVisible);
        view.FindControl<TextBox>("Ms_Drive_GearNumBox")!.Text = "7";
        view.FindControl<TextBox>("Ms_Drive_GearDenomBox")!.Text = "1";
        view.FindControl<TextBox>("Ms_Drive_PulleyMotorBox")!.Text = "24";
        view.FindControl<TextBox>("Ms_Drive_PulleyScrewBox")!.Text = "38";
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("11.0833", view.FindControl<TextBlock>("Ms_Derived_RatioText")!.Text!);
        Assert.Contains("83125 / 12", view.FindControl<TextBlock>("Ms_Derived_PlcRatioText")!.Text!);
        Assert.Contains("692.7", view.FindControl<TextBlock>("Ms_Derived_FreqText")!.Text!);

        // Over-frequency (> 1.8 MHz) triggers banner and server rejection
        view.FindControl<TextBox>("Ms_Drive_MotorPprBox")!.Text = "50000";
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.FindControl<Border>("Ms_PulseFreqBanner")!.IsEffectivelyVisible);
        Click(view, "Ms_PreviewDiffBtn");
        await WaitIdleAsync(shell);
        Assert.Equal("SMC606_PULSE_FREQ_EXCEEDS_1_8MHZ", vm.LastErrorCode);
        view.FindControl<TextBox>("Ms_Drive_MotorPprBox")!.Text = "10000";
        Dispatcher.UIThread.RunJobs();

        // Preview & Apply Drive -> revision 2, SingleScrewY, RehomeNeeded
        Click(view, "Ms_PreviewDiffBtn");
        await WaitIdleAsync(shell);
        Assert.True(vm.MachineSettings.IsDiffPreviewOpen);
        Assert.True(view.FindControl<Border>("Ms_DiffModal")!.IsEffectivelyVisible);
        Assert.Equal(ActivationImpactKind.RehomeRequired, vm.MachineSettings.ActivePreview!.OverallImpact);
        Assert.Equal((83125, 12), (vm.MachineSettings.ActivePreview.DerivedAxes[0].PlcRatioNumerator,
            vm.MachineSettings.ActivePreview.DerivedAxes[0].PlcRatioDenominator));

        Click(view, "Ms_ApplyConfirmBtn");
        await WaitIdleAsync(shell);
        Assert.False(vm.MachineSettings.IsDiffPreviewOpen);
        Assert.Equal(2L, vm.MachineSettings.StoredDrive.Revision);
        Assert.Equal(RamTopologyKind.SingleScrewY, vm.MachineSettings.StoredDrive.RamTopology);
        Assert.Equal("Y", shell.CurrentProfileCode);
        Assert.True(vm.MachineSettings.RehomeNeeded);

        // Verify PLC readback button works
        Click(view, "Ms_VerifyPlcBtn");
        await WaitIdleAsync(shell);
        Assert.NotNull(vm.MachineSettings.PlcVerifiedCrc32);

        // Open Calibration / Limits -> Tab 0 WithLinearScale visibility
        Click(view, "Ms_BackOverviewBtn");
        Click(view, "Ms_OpenCalibBtn");
        await WaitIdleAsync(shell);
        Assert.Equal("CALIB", vm.MachineSettings.ActiveSection);
        Assert.True(view.FindControl<TextBox>("Ms_Calib_BeltSlipBox")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<TextBox>("Ms_Calib_ComplianceBox")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<TextBox>("Ms_Calib_CompCapBox")!.IsEffectivelyVisible);

        // Switch feedback mode in Drive Tab 2 to WithoutLinearScaleServoOaOb & Apply
        Click(view, "Ms_BackOverviewBtn");
        Click(view, "Ms_OpenDriveBtn");
        await WaitIdleAsync(shell);
        Click(view, "Ms_DriveTab_2");
        view.FindControl<ComboBox>("Ms_Drive_YFeedbackCombo")!.SelectedItem = YFeedbackModeKind.WithoutLinearScaleServoOaOb;
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.FindControl<TextBox>("Ms_Drive_ServoPprBox")!.IsEffectivelyVisible);
        Click(view, "Ms_PreviewDiffBtn");
        await WaitIdleAsync(shell);
        Click(view, "Ms_ApplyConfirmBtn");
        await WaitIdleAsync(shell);

        // Re-open Calib Tab 0 -> WithoutLinearScale shows Compliance & CompCap, hides BeltSlip
        Click(view, "Ms_BackOverviewBtn");
        Click(view, "Ms_OpenCalibBtn");
        await WaitIdleAsync(shell);
        Assert.False(view.FindControl<TextBox>("Ms_Calib_BeltSlipBox")!.IsEffectivelyVisible);
        Assert.True(view.FindControl<TextBox>("Ms_Calib_ComplianceBox")!.IsEffectivelyVisible);
        Assert.True(view.FindControl<TextBox>("Ms_Calib_CompCapBox")!.IsEffectivelyVisible);

        // Calib Tab 1: ISO 12622 rejection when MaxWorkingSpeedMmS = 14.0 without AOPD + VI/EN toggle
        Click(view, "Ms_CalibTab_1");
        view.FindControl<TextBox>("Ms_Calib_WorkingSpeedBox")!.Text = "14.0";
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.FindControl<Border>("Ms_Iso12622Banner")!.IsEffectivelyVisible);

        string viTab1 = view.FindControl<Button>("Ms_CalibTab_1")!.Content!.ToString()!;
        localizer.SetLanguage("EN");
        Dispatcher.UIThread.RunJobs();
        string enTab1 = view.FindControl<Button>("Ms_CalibTab_1")!.Content!.ToString()!;
        Assert.NotEqual(viTab1, enTab1);
        Assert.Equal("14.0", view.FindControl<TextBox>("Ms_Calib_WorkingSpeedBox")!.Text);

        Click(view, "Ms_PreviewDiffBtn");
        await WaitIdleAsync(shell);
        Assert.False(vm.MachineSettings.IsDiffPreviewOpen);
        Assert.Equal("ISO12622_WORKING_SPEED_EXCEEDS_10MMS_WITHOUT_AOPD", vm.LastErrorCode);

        // Back dirty guard + Quit dirty-owner block (PARAMETERS_MACHINE)
        Assert.True(vm.IsDirty);
        Assert.False(vm.NavigateBack());
        Assert.True(vm.IsBackDirtyGuardOpen);
        vm.KeepEditing();
        Assert.False(vm.IsBackDirtyGuardOpen);

        var qVm = new ParametersQuitViewModel(shell, "QUIT");
        Assert.True(shell.NavigateTo("PARAMETERS-QUIT", qVm));
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("PARAMETERS_MACHINE", qVm.ActiveDirtyOwners);
        Assert.False(await qVm.PrepareQuitAsync());
        Assert.Equal("DIRTY_OWNER_BLOCKED", qVm.LastErrorCode);

        Assert.True(qVm.NavigateToDirtyOwner("PARAMETERS_MACHINE"));
        Dispatcher.UIThread.RunJobs();
        var restoredVm = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel);
        Assert.Equal(("PARAMETERS", "CALIB", true),
            (restoredVm.EntryMode, restoredVm.MachineSettings.ActiveSection, restoredVm.IsDirty));

        Assert.False(restoredVm.NavigateBack());
        Assert.True(restoredVm.DiscardOwnAndBack());
        Dispatcher.UIThread.RunJobs();
        var backQuit = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel);
        Assert.Equal("QUIT", backQuit.EntryMode);
        Assert.Empty(backQuit.ActiveDirtyOwners);
        Assert.True(backQuit.NavigateBack());
        Assert.True(Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel).NavigateBack());
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("NAV-MENU", shell.CurrentScreenId);

        window.Close();
    }
}
