using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class Pb03AndPb04HeadlessTests
{
    private static PartProgramDto MakeThreeBendDto(string id = "PART-3B", string name = "Channel 3B") => new(id, name, 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 90.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(3, 120.0, 500.0, 110.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    [AvaloniaFact]
    public async Task Pb02DeleteActivePartAndConfigStore_ClearsStaleReturnTicket_AndEnforcesLc01ToLc06Quarantine()
    {
        long nowMs = 1_000; string pipeName = $"pb02-pol-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
        await using var client = new LocalIpcClient("hmi-pol", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        shell.LoadWorkingPart(WorkingPartState.FromDto(MakeThreeBendDto("PART-DEL", "Delete Me")), "B-1");
        Assert.True(shell.IncrementBendCounter("bc-01")); Assert.False(shell.IncrementBendCounter("bc-01")); Assert.Equal(1L, shell.BendCounter);
        using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(await pb01.SavePartAsync());
        Assert.True(pb01.RequestLoadPart()); var pb02 = Assert.IsType<Pb02ProgramsViewModel>(shell.CurrentPageViewModel);
        pb02.SelectEntry(pb02.VisibleEntries.Single(e => e.PartId == "PART-DEL").EntryId);
        Assert.False(pb02.RequestDeleteSelected(false)); Assert.True(pb02.RequestDeleteSelected(true));
        Assert.True(await pb02.ConfirmDeleteSelectedAsync()); Assert.Null(shell.WorkingPart); Assert.Equal(1L, shell.BendCounter);
        Assert.True(pb02.CancelAndReturn()); Assert.Equal("PB01", shell.CurrentScreenId); Assert.Null(shell.WorkingPart);

        var store = shell.ConfigStore; long cRev0 = store.ConfigRevision;
        Assert.Equal(3, store.GetColumnViews("Y").Count); Assert.Equal(3, store.GetColumnViews("Y1Y2").Count);
        Assert.Contains("Y", store.GetActiveColumnView("Y").Columns); Assert.DoesNotContain("Y1", store.GetActiveColumnView("Y").Columns);
        Assert.Contains("Y1", store.GetActiveColumnView("Y1Y2").Columns); Assert.Contains("Y2", store.GetActiveColumnView("Y1Y2").Columns);
        Assert.False(store.TrySaveColumnView("Y", null, "Fourth", ["Index", "Angle", "Y"], out _, out string? maxErr)); Assert.Equal("MAX_VIEWS_REACHED", maxErr);
        Assert.False(store.TrySaveColumnView("Y", store.GetColumnViews("Y")[1].ViewId, "BadFirst", ["Angle", "Index"], out _, out _));
        Assert.False(store.TrySaveColumnView("Y", store.GetColumnViews("Y")[1].ViewId, "DupCol", ["Index", "Angle", "Angle"], out _, out _));
        Assert.False(store.TryLoadExternalPayload("Y", new(2, "Y", "CrossLeak", ["Index", "Y1", "Y2"]), out _));
        Assert.False(store.TryLoadExternalPayload("Y1Y2", new(1, "Y1Y2", "OldSchema", ["Index", "Angle"]), out _)); Assert.Equal(2, store.QuarantinedCount);
        string delVid = store.GetColumnViews("Y")[2].ViewId; store.TrySelectActiveView("Y", "P1", delVid, out _); store.SetViewScrollOffset("Y", "P1", delVid, 80, 10);
        Assert.True(store.TryRemoveColumnView("Y", delVid, out _)); Assert.True(store.ConfigRevision > cRev0); Assert.Equal((0, 0), store.GetViewScrollOffset("Y", "P1", delVid));
        Assert.True(store.TryRemoveColumnView("Y", store.GetColumnViews("Y")[1].ViewId, out _));
        Assert.False(store.TryRemoveColumnView("Y", store.GetColumnViews("Y")[0].ViewId, out string? lastErr)); Assert.Equal("CANNOT_DELETE_LAST_VIEW", lastErr);
        Assert.False(store.TrySaveShortcutSet("Y1Y2", store.GetShortcutSets("Y1Y2")[0].SetId, "BadAnchor", ["List", "Next"], out _, out _));
        Assert.False(store.TrySaveShortcutSet("Y1Y2", store.GetShortcutSets("Y1Y2")[0].SetId, "TooMany", ["Previous", "Next", "Insert", "Delete", "MoveUp", "MoveDown", "Undo"], out _, out _));
    }

    [AvaloniaFact]
    public async Task Pb03BendList_EnforcesConfigViews_ScrollMemory_ReadOnlyCells_PreviewTx_SafeUndo_CompStrip_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 3_000; string pipeName = $"pb03-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb03", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakeThreeBendDto()), "B-1");
            using var pb01Init = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01Init, pushReturnTicket: false)); Assert.True(await pb01Init.SavePartAsync());
            shell.WorkingPart!.Bends[0].CxTicks = -40; shell.WorkingPart.Bends[0].LastMeasuredAngleDeg = 91.5; shell.WorkingPart.Bends[0].DepthCorrectionMm = 0.08;
            shell.WorkingPart.Bends[0].ManualForceOverrideKn = 115.0; shell.WorkingPart.CounterCurrent = 4; shell.SyncWorkflowPartCommit();

            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child).FindControl<Button>("ListPb03Button")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            var pb03 = Assert.IsType<Pb03BendListViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb03BendListView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.Equal(profile == MachineProfileKind.SingleY, pb03.ActiveColumnView.Columns.Contains("Y")); Assert.Equal(profile == MachineProfileKind.DualY1Y2, pb03.ActiveColumnView.Columns.Contains("Y2"));
            Assert.Equal("91.5°", pb03.CompDetailMeasuredAngleText); Assert.Contains(profile == MachineProfileKind.SingleY ? "Y:" : "Y2:", pb03.CompDetailDepthCalcActualText);
            Assert.True(pb03.SwitchColumnView(pb03.AvailableColumnViews[2].ViewId));
            Assert.Contains("kN (MANUAL)", pb03.Rows[0].Cells["Force"]); Assert.Contains($"kN ({ForceAdvisoryDto.RequiredBadge})", pb03.Rows[1].Cells["Force"]);

            long revBeforeView = shell.WorkingPart.InputRevision; string v2Id = pb03.AvailableColumnViews[1].ViewId;
            Assert.True(pb03.SwitchColumnView(v2Id)); pb03.SetScrollOffset(240, 60); Dispatcher.UIThread.RunJobs();
            Assert.False(shell.IsPartDirty); Assert.Equal(revBeforeView, shell.WorkingPart.InputRevision);

            ((Button)view.FindControl<StackPanel>("Pb03_RowsPanel")!.Children.First(c => ((Button)c).Name == "BendRowBtn_B-2")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(shell.Keypad.IsOpen); Assert.Equal("B-2", shell.ActiveBendId); Assert.Equal("—", pb03.CompDetailMeasuredAngleText);
            view.FindControl<Button>("Pb03_BackToCallerBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal("B-2", shell.ActiveBendId);

            Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenBendList()); Dispatcher.UIThread.RunJobs();
            pb03 = Assert.IsType<Pb03BendListViewModel>(shell.CurrentPageViewModel);
            Assert.Equal(v2Id, pb03.ActiveColumnView.ViewId); Assert.Equal(240, pb03.ScrollTop); Assert.Equal(60, pb03.ScrollLeft);
            Assert.True(pb03.SelectBend("B-1")); Assert.False(pb03.PreviousBend());
            Assert.True(pb03.SelectBend("B-3")); Assert.True(pb03.NextOrPreviewInsert()); Assert.NotNull(pb03.ActiveMutationTicket); Assert.False(pb03.SelectBend("B-1")); pb03.CancelMutationPreview();

            Assert.True(pb03.SelectBend("B-1")); shell.WorkingPart.Bends[0].OffsetTicks = 250; shell.WorkingPart.Bends[0].RearRetractEnabled = false; shell.SyncWorkflowPartCommit();
            Assert.True(pb03.PreviewInsertAfterSelected()); Assert.True(pb03.ConfirmInsert()); Assert.Equal(4, shell.WorkingPart.Bends.Count);
            var ins = shell.WorkingPart.Bends[1]; Assert.Equal(250L, ins.OffsetTicks); Assert.False(ins.RearRetractEnabled); Assert.Equal(0L, ins.CxTicks); Assert.Null(ins.LastMeasuredAngleDeg); Assert.Null(ins.ManualForceOverrideKn);

            Assert.True(pb03.MoveSelectedDown()); Assert.Equal(ins.BendId, shell.WorkingPart.Bends[2].BendId);
            Assert.True(pb03.SwitchColumnView(pb03.AvailableColumnViews[0].ViewId)); Assert.True(pb03.CanUndo);
            Assert.True(pb03.OpenBendingAttributes()); Assert.True(Assert.IsType<Pb04AttributesViewModel>(shell.CurrentPageViewModel).ReturnToCaller());
            pb03 = Assert.IsType<Pb03BendListViewModel>(shell.CurrentPageViewModel); Assert.True(pb03.CanUndo);
            long revBeforeUndo = shell.WorkingPart.InputRevision; Assert.True(pb03.UndoLastListMutation());
            Assert.Equal(revBeforeUndo + 1, shell.WorkingPart.InputRevision); Assert.True(shell.IsPartDirty); Assert.Equal(ins.BendId, shell.WorkingPart.Bends[1].BendId); Assert.Equal(4, shell.WorkingPart.CounterCurrent);
            Assert.All(shell.WorkingPart.Bends, b => Assert.Equal(CalculationStatus.Stale, b.CalculationStatus));
            Assert.Equal(-40L, shell.WorkingPart.Bends[0].CxTicks); Assert.Equal(91.5, shell.WorkingPart.Bends[0].LastMeasuredAngleDeg); Assert.Equal(115.0, shell.WorkingPart.Bends[0].ManualForceOverrideKn);

            Assert.True(pb03.PreviewDeleteSelected()); Assert.True(pb03.ConfirmDelete()); Assert.Equal("B-2", shell.ActiveBendId);
            shell.WorkingPart.InputRevision++; shell.SyncWorkflowPartCommit(); Assert.False(pb03.UndoLastListMutation()); Assert.Equal("UNDO_BLOCKED_BY_SUBSEQUENT_EDIT", pb03.LastErrorCode);
            Assert.True(pb03.PreviewDeleteSelected()); Assert.True(pb03.ConfirmDelete()); Assert.True(pb03.PreviewDeleteSelected()); Assert.True(pb03.ConfirmDelete()); Assert.Single(shell.WorkingPart.Bends);
            Assert.False(pb03.PreviewDeleteSelected()); Assert.Equal("LAST_BEND_DELETE_BLOCKED", pb03.LastErrorCode);
            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("Bend List", ((Pb03BendListView)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!).FindControl<TextBlock>("Pb03_TitleText")!.Text);
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Pb04Attributes_EnforcesPartAndBendParams_Gf10_Gf11_ForceCopy_Counter_ChordStepExpand99_AndCollapseGuards()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 6_000; string pipeName = $"pb04-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb04", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SaveMaterial", JsonSerializer.Serialize(new MaterialDto("MAT-SS304-3MM", "SS304 3mm", 1, 620.0, 193.0, 0.45, true, "DEMO"), Pressbrake.Contracts.Protocol.ContractJson.DefaultOptions))).Receipt.Outcome);

            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakeThreeBendDto()), "B-1");
            using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false)); Assert.True(await pb01.SavePartAsync());
            shell.WorkingPart!.Bends[0].CxTicks = -35; shell.WorkingPart.Bends[0].LastMeasuredAngleDeg = 92.0; shell.SyncWorkflowPartCommit();

            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.True(pb01.OpenBendList()); Assert.True(Assert.IsType<Pb03BendListViewModel>(shell.CurrentPageViewModel).OpenBendingAttributes()); Dispatcher.UIThread.RunJobs();
            var pb04 = Assert.IsType<Pb04AttributesViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb04AttributesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            Assert.Equal(ForceAdvisoryDto.RequiredBadge, pb04.ForceAdvisoryBadge); Assert.Equal("NOT_APPLICABLE", pb04.CrowningStatusCode);
            Assert.False(pb04.CopyManualForceOverride(["B-2"])); Assert.Equal("FORCE_OVERRIDE_REQUIRED", pb04.LastErrorCode);
            view.FindControl<Button>("Pb04_ForceOverrideBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(shell.Keypad.CanCopy); shell.Keypad.SetRawBuffer("128.50"); Assert.True(shell.Keypad.Confirm()); Assert.True(pb04.IsForceOverridden); Assert.Contains("128.5", pb04.ForceDisplayText);
            shell.WorkingPart.Bends[2].BendLengthEnabled = false;
            Assert.False(pb04.CopyManualForceOverride(["B-2", "B-3"])); Assert.Equal("TARGET_BEND_LENGTH_DISABLED", pb04.LastErrorCode); Assert.Null(shell.WorkingPart.Bends[1].ManualForceOverrideKn);
            shell.WorkingPart.Bends[2].BendLengthEnabled = true; Assert.True(pb04.CopyManualForceOverride(["B-2"])); Assert.Equal(128.5, shell.WorkingPart.Bends[1].ManualForceOverrideKn);
            view.FindControl<Button>("Pb04_ReturnAutoForceBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.False(pb04.IsForceOverridden);

            Assert.True(pb04.SetRearRetractEnabled(false)); Assert.True(pb04.SetOpeningEnabled(false)); Assert.True(pb04.SetDwellEnabled(false)); Dispatcher.UIThread.RunJobs();
            Assert.Equal(500L, pb04.ActiveBend!.RearRetractTicks); Assert.Equal("—", view.FindControl<Button>("Pb04_EditRearRetractBtn")!.Content); Assert.Equal("—", view.FindControl<Button>("Pb04_EditOpeningBtn")!.Content); Assert.Equal("—", view.FindControl<Button>("Pb04_EditDwellBtn")!.Content);
            Assert.False(pb04.EditRearRetractKeypad()); Assert.Equal("FIELD_DISABLED", pb04.LastErrorCode); Assert.False(pb04.EditOpeningKeypad()); Assert.False(pb04.EditDwellKeypad());
            Assert.False(pb04.TryToggleLateralZRetract()); Assert.Equal("LATERAL_Z_CAPABILITY_GATED", pb04.LastGateNoticeCode);

            Assert.True(pb04.SetBendLengthEnabled(false)); Dispatcher.UIThread.RunJobs();
            Assert.Equal(50_000L, pb04.ActiveBend.BendLengthTicks); Assert.Equal("—", pb04.ForceDisplayText); Assert.Equal("—", view.FindControl<Button>("Pb04_EditBendLengthBtn")!.Content);
            Assert.False(pb04.EditBendLengthKeypad()); Assert.Equal("FIELD_DISABLED", pb04.LastErrorCode); Assert.False(pb04.EditForceOverrideKeypad());
            Assert.Equal(-35L, pb04.ActiveBend.CxTicks); Assert.Equal(92.0, pb04.ActiveBend.ArchivedMeasuredAngleDeg); Assert.Null(pb04.ActiveBend.LastMeasuredAngleDeg);
            Assert.Equal(CalculationStatus.CalculatedSim, shell.WorkingPart.Bends[2].CalculationStatus); Assert.True(pb04.SetBendLengthEnabled(true));

            view.FindControl<Button>("Pb04_EditBendLengthBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(shell.Keypad.CanCopy); shell.Keypad.SetRawBuffer("620,00"); Assert.True(shell.Keypad.OpenCopyPreview());
            Assert.Single(shell.Keypad.CopyCandidateRows); shell.Keypad.SelectCopyTargets(["B-2"]);
            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
            Assert.Contains("B-2", shell.Keypad.SelectedTargetBendIds); Assert.Equal("620,00", shell.Keypad.RawBuffer); Assert.True(shell.Keypad.ConfirmCopy());
            Assert.Equal(62_000L, shell.WorkingPart!.Bends[0].BendLengthTicks); Assert.Equal(62_000L, shell.WorkingPart.Bends[1].BendLengthTicks);
            Assert.Equal(-35L, shell.WorkingPart.Bends[0].CxTicks); Assert.Equal(CalculationStatus.CalculatedSim, shell.WorkingPart.Bends[2].CalculationStatus);

            Assert.True(pb04.CycleMaterial()); Assert.Equal("MAT-SS304-3MM", shell.WorkingPart.MaterialId);
            Assert.All(shell.WorkingPart.Bends, b => Assert.Equal(CalculationStatus.Stale, b.CalculationStatus)); Assert.True(pb04.SelectThicknessPreset(3.0));
            Assert.True(pb04.EditSigmaKeypad()); Assert.False(shell.Keypad.CanCopy); shell.Keypad.SetRawBuffer("450.0"); Assert.True(shell.Keypad.Confirm()); Assert.Equal(4_500L, shell.WorkingPart!.SigmaTicks);

            shell.WorkingPart.CounterCurrent = 99; long revBeforeCounter = shell.WorkingPart.InputRevision;
            Assert.True(pb04.PreviewCounterConfig("BATCH_TARGET", 2, autoReload: true)); Assert.True(pb04.ConfirmCounterConfig()); Assert.Equal(0, shell.WorkingPart.CounterCurrent); Assert.Equal(revBeforeCounter, shell.WorkingPart.InputRevision);
            Assert.True(pb04.RecordCompletedPartCycle("ev-01")); Assert.False(pb04.RecordCompletedPartCycle("ev-01")); Assert.Equal(1, shell.WorkingPart.CounterCurrent);
            Assert.True(pb04.RecordCompletedPartCycle("ev-02")); Assert.True(pb04.IsBatchTargetReached); Assert.True(pb04.IsQuantityReachedPendingAck);
            Assert.True(pb04.AckQuantityReached()); Assert.Equal(0, shell.WorkingPart.CounterCurrent); Assert.True(pb04.ResetCounter()); Assert.False(pb04.RecordCompletedPartCycle("ev-01"));

            shell.SelectWorkflowBend("B-3");
            Assert.False(pb04.PreviewStepExpand(100.0, 100.0, 1, "50/100")); Assert.Equal("MODEL_MISSING", pb04.LastErrorCode);
            Assert.True(pb04.PreviewStepExpand(100.0, 100.0, 1)); Assert.Equal(100.0, pb04.ActiveStepTicket!.PitchMm);
            Assert.False(pb04.ReturnToCaller()); view.FindControl<Button>("Pb04_CancelStepBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            shell.WorkingPart.Bends[2].AngleTicks = 200; Assert.False(pb04.PreviewStepExpand(10.0, 100.0, 1)); Assert.Equal("STEP_ANGLE_OUT_OF_DOMAIN", pb04.LastErrorCode);
            shell.WorkingPart.Bends[2].AngleTicks = 1_200; shell.SelectWorkflowBend("B-1");

            Assert.True(pb04.PreviewStepExpand(25.0, 10.0, 99)); Assert.Equal(4, pb04.ActiveStepTicket!.ResolvedStepCount); Assert.Equal(9.755, pb04.ActiveStepTicket.PitchMm);
            Assert.True(pb04.EditOffsetKeypad()); shell.Keypad.SetRawBuffer("1.50"); Assert.True(shell.Keypad.Confirm());
            Assert.False(pb04.ConfirmStepExpand()); Assert.Equal("STEP_TICKET_STALE", pb04.LastErrorCode);
            long srvRevBeforeStep = shell.LatestSnapshot!.SnapshotRevision;
            Assert.True(pb04.PreviewStepExpand(25.0, 10.0, 99)); Assert.True(pb04.ConfirmStepExpand());
            Assert.Equal(srvRevBeforeStep, shell.LatestSnapshot!.SnapshotRevision); Assert.Equal(6, shell.WorkingPart.Bends.Count); Assert.Equal("STEP-1", shell.WorkingPart.Bends[0].StepGroupId);

            Assert.True(pb04.ReturnToCaller()); Assert.True(((Pb03BendListViewModel)shell.CurrentPageViewModel!).ReturnToCaller());
            var pb01AfterStep = Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel);
            Assert.False(pb01AfterStep.InsertBendAfterCurrent()); Assert.Equal("STEP_GROUP_EDIT_LOCKED", pb01AfterStep.LastErrorCode);
            Assert.False(pb01AfterStep.DeleteCurrentBend()); Assert.False(pb01AfterStep.ToggleSkipCurrentBend());
            Assert.True(await pb01AfterStep.SavePartAsync());
            Assert.Equal(4_500L, shell.WorkingPart.SigmaTicks); Assert.Equal("BATCH_TARGET", shell.WorkingPart.CounterMode); Assert.Contains("STEP-1", shell.WorkingPart.ArchivedStepParents.Keys);

            Assert.True(pb01AfterStep.EditBendField(KeypadFieldSpecs.X)); shell.Keypad.SetRawBuffer("52.00"); Assert.True(shell.Keypad.Confirm());
            Assert.True(pb01AfterStep.OpenBendingAttributes()); Dispatcher.UIThread.RunJobs();
            pb04 = Assert.IsType<Pb04AttributesViewModel>(shell.CurrentPageViewModel);
            var viewStep = Assert.IsType<Pb04AttributesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            viewStep.FindControl<Button>("Pb04_CollapseStepBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("STEP_GROUP_MODIFIED_CONFIRM_REQUIRED", pb04.LastErrorCode); Assert.Equal(6, shell.WorkingPart.Bends.Count);
            viewStep.FindControl<Button>("Pb04_ConfirmCollapseDiscardBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(3, shell.WorkingPart.Bends.Count); Assert.Equal("B-1", shell.WorkingPart.Bends[0].BendId); Assert.Null(shell.WorkingPart.Bends[0].StepGroupId);
            window.Close();
        }
    }
}
