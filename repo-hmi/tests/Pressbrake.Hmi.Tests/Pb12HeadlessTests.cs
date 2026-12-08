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

public sealed class Pb12HeadlessTests
{
    private static PartProgramDto MakePartDto(string id = "PART-MSG-01") => new(id, "Messages Demo", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 100.0, 20.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    [AvaloniaFact]
    public async Task Pb12Messages_EnforcesMs01ToMs42_BannerNav_Controller13VsBeam13_Pb08Groups_FifoBatchTimer_AckVsSourceClearVsTwoPhaseReset_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 4_000; string pipeName = $"pb12-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-12", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb12", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakePartDto()), "B-1");
            using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false));
            Assert.True(await pb01.SavePartAsync()); shell.WorkingPart!.MachineReady = false;
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            string sess = shell.SessionEpoch; long seq = 1;
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-C13", "SIM-CONTROL", Family: "CONTROLLER:13", SourceSession: sess, SourceSequence: seq++, SourceTimeIso: null), out var c13, out _));
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-B13", "SIM-PINCH", Family: "BEAM:13", SourceSession: sess, SourceSequence: seq++, SourceTimeIso: "2026-11-23T12:00:00Z"), out var b13, out _));
            Assert.NotEqual(c13!.EventId, b13!.EventId); Assert.Null(c13.SourceTimeIso); Assert.Equal("UNVERIFIED", c13.HardwareMapping);

            Assert.True(shell.Messages.TryIngestEvent(new("RCP-C13", "SIM-CONTROL", Family: "CONTROLLER:13", SourceSession: sess, SourceSequence: 1, SourceTimeIso: null), out var c13Dup, out _));
            Assert.Equal(c13.EventId, c13Dup!.EventId);
            Assert.False(shell.Messages.TryIngestEvent(new("RCP-C13", "SIM-CONTROL", Family: "CONTROLLER:13", DetailVi: "Chi tiết khác", SourceSession: sess, SourceSequence: 1, SourceTimeIso: null), out _, out string? conflictErr));
            Assert.Equal("RECEIPT_PAYLOAD_CONFLICT", conflictErr);
            var savedPart = shell.WorkingPart; shell.LoadWorkingPart(WorkingPartState.FromDto(MakePartDto("PART-OTHER")), "B-1", clearDirty: false);
            Assert.False(shell.Messages.TryIngestEvent(new("RCP-C13", "SIM-CONTROL", Family: "CONTROLLER:13", SourceSession: sess, SourceSequence: 1, SourceTimeIso: null), out _, out conflictErr));
            Assert.Equal("RECEIPT_PAYLOAD_CONFLICT", conflictErr); shell.LoadWorkingPart(savedPart, "B-1", clearDirty: false);

            var pb01View = Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.True(shell.Messages.ApplyNoAxisMode("NO_AXIS", sess, ++seq, nowMs)); pb01View.Refresh(); Dispatcher.UIThread.RunJobs();
            Assert.Equal(0.45, pb01View.FindControl<Button>("Bg_X")!.Opacity); Assert.True(pb01View.FindControl<TextBlock>("Pb01_NoAxisTriangleMark")!.IsVisible);
            Assert.Contains("100.00", pb01View.FindControl<Button>("Bg_X")!.Content!.ToString());
            Assert.True(shell.Messages.ApplyNoAxisMode("NORMAL", sess, ++seq, nowMs)); pb01View.Refresh(); Assert.Equal(1.0, pb01View.FindControl<Button>("Bg_X")!.Opacity);

            Assert.True(shell.Messages.TryIngestEvent(new("RCP-SH-IDX", "SIM-INDEX", PopupKind: "INDEXATION", SourceSession: sess, SourceSequence: seq++), out var shIdx, out _));
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-SH-QTY", "APP-QTY", PopupKind: "QUANTITY", BatchCount: 12, SourceSession: sess, SourceSequence: seq++), out var shQty, out _));
            Dispatcher.UIThread.RunJobs();
            var shBanner = window.FindControl<Border>("ShellPopupBanner")!; Assert.True(shBanner.IsVisible);
            Assert.Equal(Color.FromRgb(245, 234, 88), Assert.IsType<SolidColorBrush>(shBanner.Background).Color);
            Assert.Contains("\n", window.FindControl<TextBlock>("ShellPopupText")!.Text);
            window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape }); Dispatcher.UIThread.RunJobs();
            Assert.False(shIdx!.IsRead); Assert.Equal(shQty!.EventId, shell.Messages.ActivePopup!.EventId); Assert.Contains("PART-MSG-01", window.FindControl<TextBlock>("ShellPopupText")!.Text);
            window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Dispatcher.UIThread.RunJobs();
            Assert.True(shQty.IsRead); Assert.False(shBanner.IsVisible);
            Assert.True(shell.Messages.TryClearSourceCondition("SIM_SOURCE", sess, ++seq, shIdx.Code, shIdx.Family, out _));

            Assert.True(shell.Messages.TryIngestEvent(new("RCP-UNMAP", "RAW-OEM-9999", OemReference: "OEM/9999", SourceSession: sess, SourceSequence: seq++, IsMappedCatalogue: false, IsLatched: true), out var unmap, out _));
            Assert.Equal("UNCLASSIFIED", unmap!.Severity); Assert.Equal("UNVERIFIED_LOCKED", unmap.RecoveryRequirement);
            foreach (string code in new[] { "CALC-LENGTH", "APP-INPUT", "CALC-MODEL", "APP-REV", "APP-ACCESS" }) Assert.True(shell.Messages.TryIngestEvent(new($"RCP-{code}", code, SourceSession: sess, SourceSequence: seq++), out _, out _));
            bool syncOk = shell.Messages.TryIngestEvent(new("RCP-SYNC", "CALC-SYNC", AxisScope: "DUAL", SourceSession: sess, SourceSequence: seq++), out _, out string? syncErr);
            if (profile == MachineProfileKind.SingleY) { Assert.False(syncOk); Assert.Equal("PROFILE_SINGLE_Y_SYNC_LOCKED", syncErr); } else Assert.True(syncOk);

            Assert.True(pb01.TapStatusZone()); Dispatcher.UIThread.RunJobs();
            Assert.False(shell.OpenMessagesFromBanner()); Assert.Equal("PB10", shell.CurrentScreenId);
            Assert.True(Assert.IsType<Pb10StatusViewModel>(shell.CurrentPageViewModel).NavigateBack()); Dispatcher.UIThread.RunJobs();
            Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).NavigateManualMovement()); Assert.True(Assert.IsType<Pb09ManualViewModel>(shell.CurrentPageViewModel).SelectBackgaugeAxis("R"));
            Assert.True(shell.OpenMessagesFromBanner()); Assert.True(Assert.IsType<Pb12MessagesViewModel>(shell.CurrentPageViewModel).NavigateBack());
            Assert.Equal("PB09", shell.CurrentScreenId); Assert.Equal("R", shell.ManualSelectedBackgaugeAxis);
            Assert.True(Assert.IsType<Pb09ManualViewModel>(shell.CurrentPageViewModel).ReturnFromManual()); Dispatcher.UIThread.RunJobs();

            window.FindControl<Button>("Pb12BannerButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            var pb12 = Assert.IsType<Pb12MessagesViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb12MessagesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            Assert.True(shell.Messages.TryIngestEvent(new("RCP-B0", "APP-BATCH-QTY", PopupKind: "BATCH", BatchCount: 0, SourceSession: sess, SourceSequence: seq++), out _, out _));
            Assert.Null(shell.Messages.ActivePopup);
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-Q1", "APP-QTY", PopupKind: "QUANTITY", BatchCount: 5, SourceSession: sess, SourceSequence: seq++), out var qPop, out _));
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-BT1", "APP-BATCH", PopupKind: "BATCH", BatchCount: 20, SourceSession: sess, SourceSequence: seq++), out var btPop, out _));
            nowMs += 2_000; Assert.True(await client.SendHeartbeatTickAsync(nowMs));
            Assert.False(shell.Messages.TickPopupTimer(nowMs)); Assert.Equal(qPop!.EventId, shell.Messages.ActivePopup!.EventId);
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Dispatcher.UIThread.RunJobs();
            Assert.True(qPop.IsRead); Assert.Equal(btPop!.EventId, shell.Messages.ActivePopup!.EventId);
            long shownAt = shell.Messages.PopupHeadShownAtMonoMs;
            nowMs += 1_200; Assert.True(await client.SendHeartbeatTickAsync(nowMs));
            localizer.SetLanguage("EN"); view.Refresh(); Dispatcher.UIThread.RunJobs();
            Assert.Equal(shownAt, shell.Messages.PopupHeadShownAtMonoMs); Assert.False(shell.Messages.TickPopupTimer(nowMs + 2_000, expectedHeadEventId: "OLD-HEAD"));
            nowMs += 1_900; Assert.True(await client.SendHeartbeatTickAsync(nowMs));
            Assert.True(shell.Messages.TickPopupTimer(nowMs, btPop.EventId)); Assert.Null(shell.Messages.ActivePopup); Assert.False(btPop.IsRead);

            Assert.True(shell.Messages.TryIngestEvent(new("RCP-FLT", "SIM-INTERLOCK", SourceSession: sess, SourceSequence: seq++), out var flt, out _));
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-FAT", "SIM-FATAL", SourceSession: sess, SourceSequence: seq++), out var fat, out _));
            Assert.True(pb12.SelectEvent(flt!.EventId)); Assert.True(await pb12.AcknowledgeAsync(flt.EventId)); view.Refresh();
            Assert.Contains("Recov:SIM_VERIFIED", view.FindControl<TextBlock>("Pb12_DetailText")!.Text);
            Assert.True(flt.IsRead); Assert.True(flt.IsActiveCondition); Assert.True(flt.IsLatched); Assert.False(shell.WorkingPart.MachineReady);

            Assert.False(pb12.RequestReset(flt.EventId)); Assert.Equal("ACTIVE_FAULT_PRESENT", pb12.LastErrorCode);
            Assert.False(shell.Messages.TryClearSourceCondition("SIM_SOURCE", sess, flt.SourceSequence, flt.Code, flt.Family, out string? staleClr));
            Assert.Equal("STALE_SOURCE_SEQUENCE", staleClr);
            Assert.True(shell.Messages.TryClearSourceCondition("SIM_SOURCE", sess, ++seq, flt.Code, flt.Family, out _));
            Assert.False(pb12.RequestReset(flt.EventId)); Assert.Equal("ACTIVE_FAULT_PRESENT", pb12.LastErrorCode);
            Assert.True(shell.Messages.TryClearSourceCondition("SIM_SOURCE", sess, ++seq, fat!.Code, fat.Family, out _));
            Assert.True(shell.Messages.TryClearSourceCondition("SIM_SOURCE", sess, ++seq, unmap.Code, unmap.Family, out _));
            Assert.False(pb12.RequestReset(fat.EventId)); Assert.Equal("RECOVERY_UNVERIFIED_LOCKED", pb12.LastErrorCode);
            Assert.False(pb12.RequestReset(unmap.EventId)); Assert.Equal("RECOVERY_UNVERIFIED_LOCKED", pb12.LastErrorCode);

            Assert.False(pb12.RequestReset(flt.EventId)); Assert.Equal("VERIFIED_RECOVERY_MISSING_OR_STALE", pb12.LastErrorCode);
            shell.Messages.RecordVerifiedRecovery("SIM_SOURCE", sess, ++seq, nowMs);
            Assert.True(pb12.RequestReset(flt.EventId)); string tRole = pb12.ActiveResetTicket!.TicketId;
            shell.SetRoleForSession(UserRole.Operator);
            Assert.False(pb12.CompleteReset(tRole, ++seq)); Assert.Equal("RESET_TICKET_STALE_OR_EXPIRED", pb12.LastErrorCode);
            Assert.True(pb12.RequestReset(flt.EventId)); string tTtl = pb12.ActiveResetTicket!.TicketId;
            for (int k = 0; k < 2; k++) { nowMs += 2_600; Assert.True(await client.SendHeartbeatTickAsync(nowMs)); }
            Assert.False(pb12.CompleteReset(tTtl, ++seq)); Assert.Equal("RESET_TICKET_STALE_OR_EXPIRED", pb12.LastErrorCode);

            shell.Messages.RecordVerifiedRecovery("SIM_SOURCE", sess, ++seq, nowMs);
            Assert.True(pb12.RequestReset(flt.EventId)); string rstTicketId = pb12.ActiveResetTicket!.TicketId;
            Assert.False(pb12.CompleteReset(rstTicketId, flt.SourceSequence)); Assert.Equal("STALE_COMPLETION_RECEIPT", pb12.LastErrorCode);
            Assert.True(pb12.CompleteReset(rstTicketId, ++seq)); Assert.False(flt.IsLatched); Assert.False(shell.WorkingPart.MachineReady);

            Assert.False(shell.Messages.TryIngestEvent(new("RCP-FLT-OLD", "SIM-INTERLOCK", SourceSession: sess, SourceSequence: seq - 2), out _, out string? recOldErr));
            Assert.Equal("STALE_RECURRENCE_SEQUENCE", recOldErr);
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-FLT-NEW", "SIM-INTERLOCK", SourceSession: sess, SourceSequence: ++seq), out var fltNew, out _));
            Assert.NotEqual(flt.EventId, fltNew!.EventId);
            Assert.True(pb12.NavigateBack()); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal("PART-MSG-01", shell.WorkingPart.PartId); Assert.Equal("B-1", shell.ActiveBendId); window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Pb12WizardNoAxisRetentionDeleteExportStorageAndStop_EnforcesMs15Ms25ToMs41_AcrossProfilesAndRoles()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 9_000; string pipeName = $"pb12b-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-12B", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb12b", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakePartDto("PART-WIZ-01")), "B-1"); shell.WorkingPart!.MachineReady = false;
            using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.True(pb01.OpenMessagesPage()); Dispatcher.UIThread.RunJobs();
            var pb12 = Assert.IsType<Pb12MessagesViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb12MessagesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            string sess = shell.SessionEpoch; long seq = 10;
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-IDX", "SIM-INDEX", PopupKind: "NONE", SourceSession: sess, SourceSequence: seq++), out var idxEvt, out _));
            Assert.False(pb12.OpenIndexationWizard(idxEvt!.EventId)); Assert.Equal("INDEXATION_AIDS_NOT_ON", pb12.LastErrorCode);
            shell.Messages.SetIndexationAidsState("ON");
            Assert.True(pb12.OpenIndexationWizard(idxEvt.EventId)); Assert.Equal("WAIT_SOURCE", pb12.ActiveWizard!.Phase);
            Assert.False(pb12.OpenExportPreview()); Assert.Equal("MODAL_OPEN", pb12.LastErrorCode);
            Assert.False(pb12.NavigateBack()); Assert.Equal("MODAL_OPEN", pb12.LastErrorCode);

            var stopBtn = view.FindControl<Button>("Pb12_StopBtn")!; Assert.True(stopBtn.IsEnabled);
            stopBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("STOP_REQUESTED", shell.StopState); Assert.NotNull(pb12.ActiveWizard);
            pb12.CancelWizard(); shell.SetRoleForSession(UserRole.Service);
            Assert.False(pb12.RequestReset(idxEvt.EventId)); Assert.Equal("STOPPED_STATE_REQUIRED", pb12.LastErrorCode);
            Assert.False(pb12.OpenPolicyModal()); Assert.Equal("STOPPED_STATE_REQUIRED", pb12.LastErrorCode);
            Assert.True(shell.ConfirmCorrelatedStopEvidence(shell.PendingStop!.MinSeq + 1, sess, true, false));

            Assert.True(pb12.OpenIndexationWizard(idxEvt.EventId));
            shell.Messages.SetIndexationAidsState("OFF"); Assert.Equal("UNAVAILABLE", pb12.ActiveWizard!.Phase); Assert.True(idxEvt.IsActiveCondition);
            pb12.CancelWizard(); shell.Messages.SetIndexationAidsState("ON");
            string wizAxis = profile == MachineProfileKind.SingleY ? "Y" : "Y1";
            Assert.True(pb12.OpenIndexationWizard(idxEvt.EventId)); shell.WorkingPart.InputRevision++;
            Assert.False(pb12.ApplyWizardFeedback("SOURCE_READY", "SIM_SOURCE", sess, ++seq, wizAxis, nowMs));
            Assert.Equal("WIZARD_CONTEXT_CHANGED", pb12.LastErrorCode); Assert.Equal("STALE", pb12.ActiveWizard.Phase);
            pb12.CancelWizard(); shell.WorkingPart.InputRevision--;

            Assert.True(pb12.OpenIndexationWizard(idxEvt.EventId));
            Assert.False(pb12.ApplyWizardFeedback("SOURCE_READY", "SIM_SOURCE", sess, seq++, profile == MachineProfileKind.SingleY ? "Y1" : "Y", nowMs));
            Assert.True(pb12.ApplyWizardFeedback("SOURCE_READY", "SIM_SOURCE", sess, ++seq, wizAxis, nowMs)); Assert.Equal("WAIT_REFERENCE", pb12.ActiveWizard.Phase);
            Assert.True(pb12.ApplyWizardFeedback("REFERENCE_CONFIRMED", "SIM_SOURCE", sess, ++seq, wizAxis, nowMs)); Assert.Equal("WAIT_STOP", pb12.ActiveWizard.Phase);
            Assert.True(pb12.ApplyWizardFeedback("STOP_CONFIRMED", "SIM_SOURCE", sess, ++seq, wizAxis, nowMs));
            Assert.Equal("COMPLETE", pb12.ActiveWizard.Phase); Assert.False(idxEvt.IsActiveCondition); Assert.False(shell.WorkingPart.MachineReady);
            pb12.CancelWizard();

            Assert.True(shell.Messages.ApplyNoAxisMode("NO_AXIS", sess, ++seq, nowMs)); view.Refresh();
            Assert.True(shell.Messages.IsNoAxisBackgaugeDimmed); Assert.True(view.FindControl<TextBlock>("Pb12_NoAxisTriangleMark")!.IsVisible);
            Assert.True(shell.Messages.ApplyNoAxisMode("NORMAL", sess, ++seq, nowMs));
            Assert.False(shell.Messages.IsNoAxisBackgaugeDimmed); Assert.False(shell.Messages.IsBackgaugePositioningLocked);
            for (int k = 0; k < 2; k++) { nowMs += 2_600; Assert.True(await client.SendHeartbeatTickAsync(nowMs)); }
            Assert.True(shell.Messages.IsBackgaugePositioningLocked);

            shell.Messages.IsViewerReadOnly = true;
            Assert.False(await pb12.AcknowledgeAsync(idxEvt.EventId)); Assert.Equal("ROLE_FORBIDDEN", pb12.LastErrorCode);
            Assert.False(pb12.OpenExportPreview()); Assert.Equal("ROLE_FORBIDDEN", pb12.LastErrorCode);
            shell.Messages.IsViewerReadOnly = false;

            shell.SetRoleForSession(UserRole.Operator);
            Assert.True(pb12.OpenExportPreview());
            string snapJson = pb12.ExportPreviewJson!; Assert.Contains("RECEIVE_UTC_AND_MONOTONIC_AGE", snapJson); Assert.Contains("\"notBackup\":true", snapJson.Replace(" ", ""));
            Assert.True(await pb12.AcknowledgeAsync(idxEvt.EventId)); Assert.Equal(snapJson, pb12.ExportPreviewJson); pb12.CloseExportPreview();
            Assert.False(pb12.OpenPolicyModal()); Assert.Equal("ROLE_FORBIDDEN", pb12.LastErrorCode);
            Assert.False(pb12.PreviewDeleteHistory()); Assert.Equal("ROLE_FORBIDDEN", pb12.LastErrorCode);

            shell.SetRoleForSession(UserRole.Service);
            Assert.True(pb12.OpenPolicyModal());
            pb12.SetPolicyBuffers("0", "50"); Assert.False(pb12.SavePolicy()); view.Refresh();
            Assert.Equal("INVALID_RETENTION_POLICY", view.FindControl<TextBlock>("Pb12_PolicyErrorText")!.Text);
            Assert.Equal("0", pb12.PolicyDaysBuffer); Assert.Equal("50", pb12.PolicyMaxBuffer);
            pb12.SetPolicyBuffers("15", "100");
            shell.Messages.SimulateStorageFailure = true;
            Assert.False(pb12.SavePolicy()); Assert.Equal(30, shell.Messages.RetentionDays);
            Assert.True(shell.Messages.TryIngestEvent(new("RCP-VOL", "APP-GRAPHIC", IsCondition: false, SourceSession: sess, SourceSequence: ++seq), out var volEvt, out _));
            Assert.Equal("ERROR_VOLATILE", volEvt!.StorageStatus); Assert.False(volEvt.IsDurable);
            Assert.True(await pb12.AcknowledgeAsync(volEvt.EventId)); pb12.CancelPolicyModal();
            Assert.True(pb12.PreviewDeleteHistory()); Assert.False(pb12.ConfirmDeleteHistory());
            Assert.Contains(shell.Messages.AllEvents, e => e.EventId == volEvt.EventId);

            shell.Messages.SimulateStorageFailure = false;
            Assert.True(shell.Messages.RetryVolatileSync(out _)); Assert.Equal("RAM_ONLY", volEvt.StorageStatus); Assert.False(volEvt.IsDurable);
            Assert.True(pb12.PreviewDeleteHistory()); Assert.Contains(volEvt.EventId, pb12.ActiveDeletePreview!.EligibleEventIds);
            Assert.True(pb12.ConfirmDeleteHistory()); Assert.DoesNotContain(shell.Messages.AllEvents, e => e.EventId == volEvt.EventId);
            Assert.False(shell.Messages.TryIngestEvent(new("RCP-VOL", "APP-GRAPHIC", IsCondition: false, SourceSession: sess, SourceSequence: 999), out _, out string? tombErr));
            Assert.Equal("TOMBSTONE_REPLAY_SUPPRESSED", tombErr);

            Assert.True(pb12.OpenPolicyModal()); pb12.SetPolicyBuffers("15", "100"); Assert.True(pb12.SavePolicy()); Assert.Equal(15, shell.Messages.RetentionDays);
            for (int k = 0; k < 102; k++) Assert.True(shell.Messages.TryIngestEvent(new($"RCP-PROT-{k}", "APP-SEQUENCE", SourceId: $"S-{k}", SourceSession: sess, SourceSequence: ++seq), out _, out _));
            Assert.True(shell.Messages.IsCapacityOverflow); Assert.True(shell.Messages.AllEvents.Count > 100); window.Close();
        }
    }
}
