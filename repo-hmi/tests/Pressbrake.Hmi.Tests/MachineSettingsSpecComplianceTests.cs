using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Features.MachineSettings;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class MachineSettingsSpecComplianceTests
{
    private static PartProgramDto MakePart() => new(
        "PART-MS-01", "SpecPart", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    private static void Click(Control root, string name)
    {
        Assert.IsType<Button>(root.FindControl<Button>(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitIdleAsync(KioskShellViewModel shell)
    {
        for (int i = 0; i < 80 && shell.IsIpcBusy; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(10); }
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void BoundToDint_ContinuedFraction_PreservesAccurateRatioWhenCoprimeTermsExceed2e9()
    {
        var state = new MachineSettingsSessionState(MachineProfileKind.DualY1Y2);
        state.UpdateDriveAxis("Y1", a => a with
        {
            MotorPulsesPerRev = 8_388_608, GearboxNum = 997, GearboxDenom = 991,
            PulleyTeethMotor = 97, PulleyTeethScrew = 101, ScrewLeadUm = 10_007,
        });
        var d = state.ComputeLiveDerived("Y1");
        Assert.InRange(d.PlcRatioNumerator, 1, 2_000_000_000);
        Assert.InRange(d.PlcRatioDenominator, 1, 2_000_000_000);
        double approx = (double)d.PlcRatioNumerator / d.PlcRatioDenominator;
        Assert.True(Math.Abs(approx - d.PulsesPerMm) / d.PulsesPerMm < 1e-6, $"approx={approx} vs exact={d.PulsesPerMm}");
    }

    [AvaloniaFact]
    public async Task AllMissingFields_CrownFilter_BilingualSidebar_CrossTabBanners_CommittingAndUnknownGuards_AndRehomeLifecycle()
    {
        long nowMs = 8_000; string pipe = $"ms-spec-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-SPEC-01", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-spec-01", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        var localizer = new HmiLocalizer();
        using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync(
            "SavePart", JsonSerializer.Serialize(MakePart(), ContractJson.DefaultOptions))).Receipt.Outcome);
        Assert.True(shell.LatestSnapshot!.MachineReady);

        var vm = new ParametersQuitViewModel(shell, "PARAMETERS");
        Assert.True(shell.NavigateTo("PARAMETERS-QUIT", vm, pushReturnTicket: false));
        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
        var view = Assert.IsType<ParametersQuitView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

        // A1: ScaleCenterDistanceMm + CROWN channel filter excludes Db25Axis5 when Dual + all 4 aux enabled
        Click(view, "Ms_OpenDriveBtn"); await WaitIdleAsync(shell);
        var scaleDistBox = Assert.IsType<TextBox>(view.FindControl<TextBox>("Ms_Drive_ScaleDistBox"));
        Assert.True(scaleDistBox.IsEnabled);
        scaleDistBox.Text = "2080"; Dispatcher.UIThread.RunJobs();
        Assert.Equal(2080.0, vm.MachineSettings.DraftDrive.ScaleCenterDistanceMm);

        var crownCombo = view.FindControl<ComboBox>("Ms_Drive_CrownChannelCombo")!;
        Assert.DoesNotContain(AxisChannelKind.Db25Axis5, crownCombo.ItemsSource!.Cast<AxisChannelKind>());
        view.FindControl<CheckBox>("Ms_Drive_AxisCheck_Z2")!.IsChecked = false; Dispatcher.UIThread.RunJobs();
        Assert.Contains(AxisChannelKind.Db25Axis5, crownCombo.ItemsSource!.Cast<AxisChannelKind>());
        view.FindControl<CheckBox>("Ms_Drive_AxisCheck_Z2")!.IsChecked = true; Dispatcher.UIThread.RunJobs();

        // Sidebar V_max + Vietnamese labels
        Assert.Contains("80.0 mm/s", view.FindControl<TextBlock>("Ms_Derived_MaxSpeedText")!.Text!);
        var allTextsVi = view.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? string.Empty).ToArray();
        Assert.Contains(allTextsVi, s => s.Contains("Bước hiệu dụng", StringComparison.Ordinal));
        Assert.Contains(allTextsVi, s => s.Contains("Đỉnh 1 vitme / Tổng", StringComparison.Ordinal));

        // A2: All 6 PulseOutputModeKind + Channel ComboBox + cross-tab >1.8 MHz banner on axis X
        Click(view, "Ms_DriveTab_1");
        var pulseCombo = view.FindControl<ComboBox>("Ms_Drive_PulseModeCombo")!;
        Assert.Equal(6, pulseCombo.ItemsSource!.Cast<PulseOutputModeKind>().Count());
        pulseCombo.SelectedItem = PulseOutputModeKind.PulseDirMode3;
        Assert.Equal(AxisChannelKind.Db25Axis0, view.FindControl<ComboBox>("Ms_Drive_AxisChannelCombo")!.SelectedItem);
        Click(view, "Ms_AxisBtn_X");
        view.FindControl<TextBox>("Ms_Drive_MotorPprBox")!.Text = "100000"; Dispatcher.UIThread.RunJobs();
        Click(view, "Ms_DriveTab_0");
        Assert.True(view.FindControl<Border>("Ms_PulseFreqBanner")!.IsEffectivelyVisible, "PulseFreqBanner_X");
        Click(view, "Ms_DriveTab_1");
        view.FindControl<TextBox>("Ms_Drive_MotorPprBox")!.Text = "10000"; Dispatcher.UIThread.RunJobs();

        // A3: Per-axis InvertEncoderDir, HomingMethod & SpecialIoLowActiveMask + localized AOPD label
        Click(view, "Ms_DriveTab_2");
        Assert.Contains("AOPD", view.FindControl<CheckBox>("Ms_Drive_AopdCheck")!.Content!.ToString()!);
        Assert.Contains("Có lắp", view.FindControl<CheckBox>("Ms_Drive_AopdCheck")!.Content!.ToString()!);
        Click(view, "Ms_FbAxisBtn_X");
        view.FindControl<CheckBox>("Ms_Drive_InvertEncCheck")!.IsChecked = true;
        view.FindControl<ComboBox>("Ms_Drive_HomingCombo")!.SelectedItem = HomingMethodKind.OrgSwitchOnly;
        view.FindControl<TextBox>("Ms_Drive_SpecialIoMaskBox")!.Text = "31"; Dispatcher.UIThread.RunJobs();
        Assert.Equal(HomingMethodKind.OrgAndEzLatch, vm.MachineSettings.DraftDrive.Axes[0].HomingMethod);
        Assert.Equal((true, HomingMethodKind.OrgSwitchOnly, 31),
            (vm.MachineSettings.DraftDrive.Axes[2].InvertEncoderDir, vm.MachineSettings.DraftDrive.Axes[2].HomingMethod, vm.MachineSettings.DraftDrive.Axes[2].SpecialIoLowActiveMask));

        // A4: DualTorqueDoPin on Tier1DriveFixed
        Click(view, "Ms_DriveTab_3");
        view.FindControl<ComboBox>("Ms_Drive_ForceTierCombo")!.SelectedItem = ForceControlTierKind.Tier1DriveFixed;
        Dispatcher.UIThread.RunJobs();
        var doPinBox = Assert.IsType<TextBox>(view.FindControl<TextBox>("Ms_Drive_DualTorquePinBox"));
        Assert.True(doPinBox.IsEffectivelyVisible);
        doPinBox.Text = "5"; Dispatcher.UIThread.RunJobs();
        Assert.Equal(5, vm.MachineSettings.DraftDrive.DualTorqueDoPin);

        // Domain validation parity on MockIpcServer (BendingLengthMm)
        Click(view, "Ms_DriveTab_0");
        scaleDistBox.Text = "2050";
        view.FindControl<TextBox>("Ms_Drive_BendingLenBox")!.Text = "100"; Dispatcher.UIThread.RunJobs();
        Click(view, "Ms_PreviewDiffBtn"); await WaitIdleAsync(shell);
        Assert.Equal("INVALID_BENDING_LENGTH", vm.LastErrorCode);
        view.FindControl<TextBox>("Ms_Drive_BendingLenBox")!.Text = "2600"; Dispatcher.UIThread.RunJobs();

        // Preview modal title localization + in-flight IsCommitting guard + RehomeNeeded lifecycle
        Click(view, "Ms_PreviewDiffBtn"); await WaitIdleAsync(shell);
        Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? string.Empty),
            s => s.Contains("Đối chiếu Thay đổi Trước Khi Nạp", StringComparison.Ordinal));
        server.SimulatedCommandDelayMs = 120;
        var applyTask = vm.MachineSettings.ApplyAsync();
        Assert.True(vm.IsCommitting);
        Assert.False(vm.DiscardOwnDraft());
        Assert.False(vm.NavigateBack());
        Assert.True(await applyTask);
        server.SimulatedCommandDelayMs = 0;

        // RehomeNeeded forces MachineReady=false & blocks StartCycle until HomeAllAxes
        Assert.False(shell.LatestSnapshot!.MachineReady);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pressed\\\":true}\"}")).Receipt.Outcome);
        var startBlocked = await client.SendCommandAsync("TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}");
        Assert.Contains("SMC606_AXES_NOT_HOMED", startBlocked.ValidationErrors);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"HomeAllAxes\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.True(shell.LatestSnapshot!.MachineReady);

        // B1, B2, B4: Per-axis Ref/Backlash/SoftLimits + independent Acc/Dec/EStopDec + cross-tab ISO12622 + Unknown outcome
        Click(view, "Ms_BackOverviewBtn"); Click(view, "Ms_OpenCalibBtn"); await WaitIdleAsync(shell);
        Click(view, "Ms_CalibAxisBtn_Z1");
        view.FindControl<TextBox>("Ms_Calib_AxisRefBox")!.Text = "215.5";
        view.FindControl<TextBox>("Ms_Calib_AxisBacklashBox")!.Text = "0.045"; Dispatcher.UIThread.RunJobs();
        Assert.Equal((215.5, 0.045), (vm.MachineSettings.DraftCalib.AxisCalibrations[4].ReferencePositionMm, vm.MachineSettings.DraftCalib.AxisCalibrations[4].BacklashCompMm));

        Click(view, "Ms_CalibTab_1");
        view.FindControl<TextBox>("Ms_Calib_RamAccBox")!.Text = "750";
        view.FindControl<TextBox>("Ms_Calib_RamDecBox")!.Text = "850";
        view.FindControl<TextBox>("Ms_Calib_EStopDecBox")!.Text = "2200";
        view.FindControl<TextBox>("Ms_Calib_WorkingSpeedBox")!.Text = "12.5"; Dispatcher.UIThread.RunJobs();
        Assert.Equal((750.0, 850.0, 2200.0), (vm.MachineSettings.DraftCalib.RamAccMmS2, vm.MachineSettings.DraftCalib.RamDecMmS2, vm.MachineSettings.DraftCalib.EStopDecMmS2));
        Click(view, "Ms_CalibTab_3");
        Assert.True(view.FindControl<Border>("Ms_Iso12622Banner")!.IsEffectivelyVisible);
        Click(view, "Ms_SyncAxisBtn_CROWN");
        view.FindControl<TextBox>("Ms_Calib_AxisSwMinBox")!.Text = "0.2";
        view.FindControl<TextBox>("Ms_Calib_AxisSwMaxBox")!.Text = "4.8"; Dispatcher.UIThread.RunJobs();
        Assert.Equal((0.2, 4.8), (vm.MachineSettings.DraftCalib.AxisCalibrations[6].SoftLimitMinMm, vm.MachineSettings.DraftCalib.AxisCalibrations[6].SoftLimitMaxMm));

        Click(view, "Ms_CalibTab_1");
        view.FindControl<TextBox>("Ms_Calib_WorkingSpeedBox")!.Text = "9.5"; Dispatcher.UIThread.RunJobs();
        Click(view, "Ms_PreviewDiffBtn"); await WaitIdleAsync(shell);
        server.SimulateUnknownNextCommand = true;
        Assert.False(await vm.MachineSettings.ApplyAsync());
        Assert.False(vm.MachineSettings.IsDiffPreviewOpen);
        Assert.Equal(("UNKNOWN", "OPERATION_OUTCOME_UNKNOWN"), (vm.UiPhase, vm.LastErrorCode));

        window.Close();
    }
}
