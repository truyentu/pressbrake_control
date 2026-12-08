using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class Pb09AndPb10HeadlessTests
{
    private static PartProgramDto MakeDemoDto(string id = "PART-MAN-01") => new(id, "Manual Status Demo", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 100.0, 20.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    private static SimStatusFrame BuildFrame(MachineProfileKind profile, string epoch, long seq, long sampledMs, long recvMs, double y1 = 95.50, double y2 = 95.50, double? xCmd = 105.00, double? xEnc = 100.01, bool xMoving = false, bool xBusy = false, string xQual = "VALID_SIM", string phase = "IDLE", bool stopped = true, bool stopEv = false, string? stopId = null, IReadOnlyList<SimIoSample>? disOverride = null, IReadOnlyList<SimAnalogSample>? aisOverride = null)
    {
        var axes = profile == MachineProfileKind.SingleY
            ? new SimAxisSample[] { new("Y", y1, y1), new("X", xCmd, xEnc, xQual, true, xMoving, xBusy), new("R", 20.0, 20.0), new("Z1", 150.0, 150.0, Active: false), new("Z2", 350.0, 350.10) }
            : new SimAxisSample[] { new("Y1", y1, y1), new("Y2", y2, y2), new("X", xCmd, xEnc, xQual, true, xMoving, xBusy), new("R", 20.0, 20.0), new("Z1", 150.0, 150.0, Active: false), new("Z2", 350.0, 350.10) };
        var dis = disOverride ?? [new("DI.SIM1", "Safety Loop", true), new("DI.SIM2", "Foot Switch", false), new("DI.SIM3", "Unmapped Sensor", null, "UNKNOWN")];
        var dos = new SimIoSample[] { new("DO.SIM1", "Brake", true), new("DO.SIM2", "Aux", false, "UNKNOWN") };
        var ais = aisOverride ?? [new("AI.SIM1", "Ref V", 4.85, "V", Configured: false)];
        var aos = new SimAnalogSample[] { new("AO.SIM1", "Drive Set", 2.10, "V", Configured: false) };
        return new(epoch, seq, sampledMs, recvMs, SequencerPhase: phase, StoppedEvidence: stopped, Axes: axes, DigitalInputs: dis, DigitalOutputs: dos, AnalogInputs: ais, AnalogOutputs: aos, IsCorrelatedStopEvidence: stopEv, CorrelatedStopId: stopId);
    }

    [AvaloniaFact]
    public async Task Pb09Manual_EnforcesP13BeamScope_DistinctY1Y2_GatedControls_SinglePhasePointerHold_ScreenCleaningAbort_3ItemMenu_AndCorrelatedStop_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 5_000; string pipeName = $"pb09-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb09", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakeDemoDto()), "B-1");
            using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false));
            Assert.True(await pb01.SavePartAsync());
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child).FindControl<Button>("ManualPb09Button")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            var pb09 = Assert.IsType<Pb09ManualViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb09ManualView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            Assert.Null(view.FindControl<Control>("Pb09_BeamDownBtn"));
            Assert.False(pb09.BeginHold(1, "BEAM", "DOWN")); Assert.Equal("HOLD_PHYSICAL_PEDAL_CONTRACT", pb09.LastNoticeCode);
            Assert.False(pb09.TapBrandMark()); Assert.Equal("NO_MACHINE_COMMAND", pb09.LastNoticeCode);
            Assert.False(pb09.TapBeamActual()); Assert.Equal("READONLY_FEEDBACK", pb09.LastNoticeCode);
            Assert.Equal("—", pb09.ManualForceDisplay); Assert.False(pb09.TryEditManualForce()); Assert.Equal("HOLD_FORCE_MODEL_UNIT_LIMITS", pb09.LastNoticeCode);
            Assert.False(view.FindControl<Button>("Pb09_UpperClampBtn")!.IsEnabled); Assert.False(pb09.TryOperateUpperClamp()); Assert.Equal("HOLD_CLAMP_CAPABILITY", pb09.LastNoticeCode);
            Assert.False(view.FindControl<Button>("Pb09_LowerClampBtn")!.IsEnabled); Assert.False(pb09.TryOperateLowerClamp());
            Assert.False(view.FindControl<Button>("Pb09_CrowningBtn")!.IsEnabled); Assert.False(pb09.TryOperateCrowning()); Assert.Equal("HOLD_CROWNING_CAPABILITY", pb09.LastNoticeCode);
            Assert.False(view.FindControl<Button>("Pb09_RightTabBtn")!.IsEnabled); Assert.False(pb09.TryTapRightTab()); Assert.Equal("HOLD_UNRESOLVED_PART", pb09.LastNoticeCode);

            using (var pb10Seed = new Pb10StatusViewModel(shell))
                Assert.True(pb10Seed.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, shell.LastAcceptedSimSeq + 1, nowMs, nowMs, y1: 345.07, y2: 345.20)));
            Dispatcher.UIThread.RunJobs();

            if (profile == MachineProfileKind.SingleY) { Assert.Equal("Y", pb09.BeamScope); Assert.Equal("345.07", pb09.BeamYDisplay); Assert.False(view.FindControl<Button>("Pb09_BeamScopeY1OnlyBtn")!.IsVisible); }
            else
            {
                Assert.Equal("Y1_Y2_LINKED", pb09.BeamScope); Assert.Equal("345.07", pb09.BeamY1Display); Assert.Equal("345.20", pb09.BeamY2Display);
                Assert.False(view.FindControl<Button>("Pb09_BeamScopeY1OnlyBtn")!.IsEnabled); Assert.False(view.FindControl<Button>("Pb09_BeamScopeY2OnlyBtn")!.IsEnabled);
                Assert.False(pb09.SelectBeamScope("Y1_ONLY")); Assert.Equal("HOLD_DEFERRED_INDEPENDENT_BEAM", pb09.DisabledReasonCode);
                Assert.False(pb09.SelectBeamScope("Y2_ONLY")); Assert.Equal("HOLD_DEFERRED_INDEPENDENT_BEAM", pb09.DisabledReasonCode);
                Assert.Equal("345.07", pb09.BeamY1Display); Assert.Equal("345.20", pb09.BeamY2Display);
            }

            var heldUpBtn = view.FindControl<Button>("Pb09_BeamUpHoldBtn")!;
            var ptr = new global::Avalonia.Input.Pointer(77, PointerType.Touch, true);
            heldUpBtn.RaiseEvent(new PointerPressedEventArgs(heldUpBtn, ptr, window, default, 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
            Assert.NotNull(pb09.ActiveHold); Assert.Equal(77, pb09.ActiveHold!.PointerId); Assert.NotEqual("HOLD_ALREADY_ACTIVE", pb09.LastNoticeCode);
            Assert.False(pb09.BeginHold(22, "BEAM", "UP")); Assert.Equal(77, pb09.ActiveHold.PointerId);
            Assert.False(pb09.ReleaseHold(22, "FOREIGN_RELEASE")); Assert.NotNull(pb09.ActiveHold);
            localizer.SetLanguage("EN"); view.Refresh(); Dispatcher.UIThread.RunJobs();
            Assert.Same(heldUpBtn, view.FindControl<Button>("Pb09_BeamUpHoldBtn")); Assert.NotNull(pb09.ActiveHold);
            heldUpBtn.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent));
            Assert.Null(pb09.ActiveHold); Assert.Equal("FOCUS_LOST", pb09.LastHoldEndReason);

            Assert.True(pb09.SelectBackgaugeAxis("R")); Assert.Equal("▶R", view.FindControl<Button>("Pb09_Axis_R")!.Content); Assert.Equal("20.00", pb09.SelectedAxisActualDisplay);
            Assert.True(pb09.BeginHold(12, "R", "MINUS"));
            nowMs += 1_250; Assert.True(await client.SendHeartbeatTickAsync(nowMs));
            Assert.False(pb09.CheckHoldLease(nowMs)); Assert.Null(pb09.ActiveHold); Assert.Equal("HOLD_LEASE_EXPIRED", pb09.LastHoldEndReason);

            using (var pb10Fresh = new Pb10StatusViewModel(shell))
                Assert.True(pb10Fresh.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, shell.LastAcceptedSimSeq + 1, nowMs, nowMs, y1: 345.07, y2: 345.20)));
            Assert.True(pb09.BeginHold(13, "R", "PLUS"));
            Assert.True(shell.ScreenCleaning.TryStart()); Dispatcher.UIThread.RunJobs();
            Assert.Null(pb09.ActiveHold); Assert.Equal("STOP_REQUESTED", pb09.StopState); Assert.Equal("SCREEN_CLEANING_ACTIVE", pb09.DisabledReasonCode);
            for (int k = 0; k < 4; k++) { nowMs += 2_600; Assert.True(await client.SendHeartbeatTickAsync(nowMs)); }
            shell.ScreenCleaning.Tick(); Assert.False(shell.ScreenCleaning.IsActive); Assert.Equal("UNKNOWN_TIMEOUT", pb09.StopState);

            using (var pb10Ref = new Pb10StatusViewModel(shell))
                Assert.True(pb10Ref.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, shell.LastAcceptedSimSeq + 1, nowMs, nowMs)));
            Assert.True(await pb09.RequestStopAsync()); Assert.Equal("STOP_REQUESTED", pb09.StopState);
            string reqStopId = pb09.PendingStop!.StopId;
            nowMs += 400; Assert.True(await client.SendHeartbeatTickAsync(nowMs));
            _ = await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}");
            Assert.Equal("STOP_REQUESTED", pb09.StopState);
            Assert.False(pb09.ConfirmCorrelatedStopEvidence(pb09.PendingStop.MinSeq + 5, shell.SessionEpoch, true, false, stopId: "WRONG-STOP"));
            Assert.True(pb09.ConfirmCorrelatedStopEvidence(pb09.PendingStop.MinSeq + 5, shell.SessionEpoch, true, false, stopId: reqStopId, scope: pb09.PendingStop.Scope));
            Assert.Equal("STOPPED", pb09.StopState);

            using (var pb10Ref2 = new Pb10StatusViewModel(shell))
                Assert.True(pb10Ref2.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, shell.LastAcceptedSimSeq + 1, nowMs, nowMs)));
            Assert.True(pb09.BeginHold(15, "R", "PLUS"));
            pb09.SetSimulatedFault(true); Assert.Null(pb09.ActiveHold); Assert.Equal("STOP_REQUESTED", pb09.StopState); Assert.Equal("FAULT_ACTIVE", pb09.DisabledReasonCode);
            pb09.SetSimulatedFault(false);
            Assert.True(pb09.ConfirmCorrelatedStopEvidence(pb09.PendingStop!.MinSeq + 1, shell.SessionEpoch, true, false));

            Assert.True(pb09.BeginHold(16, "R", "PLUS"));
            view.FindControl<Button>("Pb09_MenuBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.True(pb09.IsManualMenuOpen); Assert.Null(pb09.ActiveHold);
            Assert.Equal(3, view.FindControl<StackPanel>("Pb09_ManualMenuButtonsPanel")!.Children.OfType<Button>().Count());
            shell.SetRoleForSession(UserRole.Operator);
            var stopBtn = view.FindControl<Button>("Pb09_StopBtn")!; Assert.True(stopBtn.IsEnabled);
            stopBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("STOP_REQUESTED", pb09.StopState); Assert.True(pb09.IsManualMenuOpen);
            Assert.True(pb09.ConfirmCorrelatedStopEvidence(pb09.PendingStop!.MinSeq + 1, shell.SessionEpoch, true, false));
            shell.SetRoleForSession(UserRole.Setup);

            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape }); Dispatcher.UIThread.RunJobs();
            Assert.False(pb09.IsManualMenuOpen); Assert.Null(pb09.ActiveHold);
            Assert.False(pb09.HoldStatusZone()); Assert.Equal("MANUAL_STATUS_HOLD_DISABLED", pb09.LastNoticeCode);
            pb09.OpenManualMenu(); view.FindControl<Button>("Pb09_MenuReturnBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB01", shell.CurrentScreenId); window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Pb10Status_EnforcesDefaultUnknownIo_AtomicValidation_C18Palette_IoInspect_DiagnosticsSkew_ReadOnlyDetail_StopAbovePopup_AndEpochReset_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 10_000; string pipeName = $"pb10-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-02", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb10", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakeDemoDto("PART-ST-01")), "B-1");
            using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false));
            Assert.True(await pb01.SavePartAsync());
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            using (var pb10Init = new Pb10StatusViewModel(shell)) { Assert.All(pb10Init.DigitalInputs, d => Assert.Equal("?", d.StateText)); Assert.All(pb10Init.DigitalOutputs, d => Assert.Equal("?", d.StateText)); }

            Assert.True(pb01.NavigateManualMovement()); Dispatcher.UIThread.RunJobs();
            var pb09 = Assert.IsType<Pb09ManualViewModel>(shell.CurrentPageViewModel);
            using (var seed = new Pb10StatusViewModel(shell)) Assert.True(seed.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, shell.LastAcceptedSimSeq + 1, nowMs, nowMs, y1: 345.07, y2: 345.20)));
            Assert.True(pb09.SelectBackgaugeAxis("Z2")); Assert.True(pb09.BeginHold(5, "Z2", "PLUS"));
            Assert.True(pb09.TapStatusZone()); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB10", shell.CurrentScreenId);
            var pb10 = Assert.IsType<Pb10StatusViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb10StatusView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            long baseSeq = shell.LastAcceptedSimSeq;
            Assert.True(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, ++baseSeq, nowMs, nowMs, y1: 345.07, y2: 345.20, xCmd: 112.50, xEnc: 100.01, xMoving: false, xBusy: true, phase: "POSITIONING")));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(profile == MachineProfileKind.SingleY ? 5 : 6, pb10.AxisRows.Count);
            Assert.Contains(profile == MachineProfileKind.DualY1Y2 ? "SKEW:0.13 mm" : "SKEW:—", pb10.DiagnosticsSummaryText);

            var xRow = pb10.AxisRows.Single(r => r.AxisId == "X");
            Assert.Equal("100.00", xRow.SetText); Assert.Equal("100.01", xRow.ActualText); Assert.Equal("TOL", xRow.TagCode); Assert.Equal("ĐẠT", xRow.TagDisplayText);
            Assert.Same(Brushes.LimeGreen, view.FindControl<Button>("Pb10_AxisRow_X")!.Foreground);
            Assert.Same(Brushes.IndianRed, view.FindControl<Button>("Pb10_AxisRow_Z1")!.Foreground);

            Assert.True(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, ++baseSeq, nowMs, nowMs, xCmd: 112.50, xEnc: 100.01, xMoving: true, phase: "BEND")));
            Dispatcher.UIThread.RunJobs();
            Assert.Same(Brushes.DodgerBlue, view.FindControl<Button>("Pb10_AxisRow_X")!.Foreground);
            localizer.SetLanguage("EN"); view.Refresh(); Dispatcher.UIThread.RunJobs();
            Assert.Equal("MOVING", pb10.AxisRows.Single(r => r.AxisId == "X").TagDisplayText); Assert.Equal("BEND", pb10.SequencerPhaseDisplay);

            Assert.False(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, baseSeq, nowMs, nowMs, xEnc: 77.77))); Assert.Equal("FRAME_REPLAY_OR_OUT_OF_ORDER", pb10.LastErrorCode);
            Assert.False(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, baseSeq + 10, nowMs + 50, nowMs + 50, xEnc: 77.77))); Assert.Equal("FRAME_FUTURE_OR_INVALID_TIME", pb10.LastErrorCode);
            Assert.False(pb10.TryIngestSimFrame(BuildFrame(profile, "FOREIGN-EPOCH", baseSeq + 10, nowMs, nowMs, xEnc: 77.77))); Assert.Equal("SESSION_EPOCH_MISMATCH", pb10.LastErrorCode);
            Assert.False(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, baseSeq + 10, nowMs, nowMs, disOverride: [new("DI.SIM1", "A", true), new("DI.SIM1", "Dup", false)]))); Assert.Equal("FRAME_MALFORMED_FIELD", pb10.LastErrorCode);
            Assert.False(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, baseSeq + 10, nowMs, nowMs, aisOverride: [new("AI.SIM1", "BadUnit", 1.0, "")]))); Assert.Equal("FRAME_MALFORMED_FIELD", pb10.LastErrorCode);
            Assert.Equal("100.01", pb10.AxisRows.Single(r => r.AxisId == "X").ActualText);

            Assert.True(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, ++baseSeq, nowMs, nowMs, xCmd: 112.50, xEnc: null, xQual: "UNKNOWN", phase: "UNKNOWN_CTRL")));
            Assert.Equal("—", pb10.AxisRows.Single(r => r.AxisId == "X").ActualText); Assert.Equal("?", pb10.AxisRows.Single(r => r.AxisId == "X").TagCode);
            Assert.Equal("UNMAPPED_PHASE", pb10.SequencerPhaseCode); Assert.Equal("—", pb10.SequencerPhaseDisplay);

            Assert.True(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, ++baseSeq, nowMs, nowMs, xCmd: 112.50, xEnc: 100.01, phase: "IDLE")));
            Dispatcher.UIThread.RunJobs();
            view.FindControl<Button>("Pb10_Io_DI.SIM1")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Contains("DI.SIM1 (Safety Loop) = ON", pb10.InspectedIoSummaryText);
            Assert.Equal("ON", pb10.DigitalInputs.Single(i => i.ChannelId == "DI.SIM1").StateText);

            Assert.True(pb10.SelectAxisRow("X")); Dispatcher.UIThread.RunJobs();
            Assert.Equal("112.50", pb10.SelectedAxisDetail!.CommandText); Assert.Equal("100.01", pb10.SelectedAxisDetail.ActualFeedbackText);
            Assert.False(pb10.TryEditOrTeachAxis("X")); Assert.Equal("AXIS_STATUS_READONLY", pb10.LastNoticeCode);

            var pb10Stop = view.FindControl<Button>("Pb10_StopBtn")!; Assert.True(pb10Stop.IsEnabled);
            pb10Stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("STOP_REQUESTED", pb10.StopState); Assert.NotNull(pb10.SelectedAxisDetail);
            Assert.True(pb10.TryIngestSimFrame(BuildFrame(profile, shell.SessionEpoch, ++baseSeq, nowMs, nowMs, stopped: true, stopEv: true, stopId: pb10.PendingStop!.StopId)));
            Assert.Equal("STOPPED", pb10.StopState);
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape }); Dispatcher.UIThread.RunJobs();
            Assert.Null(pb10.SelectedAxisDetail);

            Assert.False(pb10.TryForceDigitalOutput("DO.SIM1")); Assert.Equal("OUTPUT_FORCE_FORBIDDEN", pb10.LastNoticeCode);
            Assert.False(view.FindControl<Button>("Pb10_ScopeTracerBtn")!.IsEnabled); Assert.False(pb10.TryOpenScopeTracer()); Assert.Equal("DEFERRED_SCOPE_RECORDER", pb10.LastNoticeCode);
            Assert.False(view.FindControl<Button>("Pb10_BeamTraceBtn")!.IsEnabled); Assert.False(pb10.TryOpenBeamTrace()); Assert.Equal("DEFERRED_BEAM_TRACE", pb10.LastNoticeCode);
            Assert.Equal("—", pb10.Supply24VDisplay); Assert.Equal("—", pb10.IoOverloadDisplay);
            Assert.Equal("—", pb10.AnalogInputs.Single().ValueText); Assert.Equal("—", pb10.AnalogOutputs.Single().ValueText);

            nowMs += 1_050; Assert.True(await client.SendHeartbeatTickAsync(nowMs)); view.Refresh();
            Assert.Equal("—", pb10.AxisRows.Single(r => r.AxisId == "X").ActualText); Assert.Equal("?", pb10.AxisRows.Single(r => r.AxisId == "X").TagCode);
            Assert.Equal(0L, shell.BendCounter);

            Assert.True(pb10.NavigateBack()); Dispatcher.UIThread.RunJobs();
            var pb09Returned = Assert.IsType<Pb09ManualViewModel>(shell.CurrentPageViewModel);
            Assert.Equal("Z2", pb09Returned.SelectedBackgaugeAxis); Assert.Null(pb09Returned.ActiveHold);

            Assert.True(pb09Returned.TapStatusZone()); Dispatcher.UIThread.RunJobs();
            pb10 = Assert.IsType<Pb10StatusViewModel>(shell.CurrentPageViewModel);
            shell.WorkingPart!.InputRevision++;
            Assert.False(pb10.NavigateBack()); Assert.Equal("RETURN_CONTEXT_INVALIDATED", pb10.LastNoticeCode);
            string oldEpoch = shell.SessionEpoch; client.MarkDisconnected();
            Assert.NotEqual(oldEpoch, shell.SessionEpoch); Assert.Equal("NONE", pb10.StopState);
            Assert.True(await pb10.RequestStopAsync()); Assert.Equal("STOP_REQUESTED", pb10.StopState); window.Close();
        }
    }
}
