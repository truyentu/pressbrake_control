using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class Pb05AndPb06HeadlessTests
{
    private static PartProgramDto MakeThreeBendDto(string id = "PART-T1", string name = "Tool Bracket") => new(id, name, 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 90.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(3, 120.0, 600.0, 110.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    [AvaloniaFact]
    public async Task Pb05Punches_EnforcesCandidateIsolation_GooseneckCache_DirtyGuard_SaveAsRefBlock_OperatorReplace_AndDxfDraft_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 1_000; string pipeName = $"pb05-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb05", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            var wp = WorkingPartState.FromDto(MakeThreeBendDto()); wp.Bends[0].PunchId = "PUNCH-GONE"; wp.Bends[0].CxTicks = -25; wp.Bends[0].LastMeasuredAngleDeg = 91.2;
            shell.LoadWorkingPart(wp, "B-1");
            var idxP2 = WorkingPartState.FromDto(MakeThreeBendDto("P2", "Indexed Two")); shell.Tools.RegisterIndexedPart(idxP2);

            using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child).FindControl<Button>("PunchPb05Button")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            var pb05 = Assert.IsType<Pb05PunchesViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb05PunchesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            Assert.Equal("MISSING", pb05.HeaderTitleText); Assert.False(view.FindControl<Button>("Pb05_BottomingBtn")!.IsEnabled); Assert.False(view.FindControl<Button>("Pb05_UseBtn")!.IsEnabled);
            Assert.True(pb05.BrowseNext()); Assert.Equal("PUNCH-STD-86", pb05.CandidateId); Assert.Equal("PUNCH-GONE", shell.WorkingPart!.Bends[0].PunchId); Assert.Null(shell.Tools.LastUsedPunchId);
            Assert.True(pb05.NavigateBack()); Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal("PUNCH-GONE", shell.WorkingPart.Bends[0].PunchId);

            Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenPunches()); Dispatcher.UIThread.RunJobs();
            pb05 = Assert.IsType<Pb05PunchesViewModel>(shell.CurrentPageViewModel);
            Assert.True(pb05.BrowseNext()); Assert.True(pb05.RequestUseForBend()); Assert.False(pb05.NavigateBack()); Assert.Equal("MODAL_OPEN", pb05.LastErrorCode); Assert.True(pb05.ConfirmUseForBend());
            Assert.Equal("PUNCH-STD-86", shell.WorkingPart.Bends[0].PunchId); Assert.Equal("PUNCH-STD-86", shell.Tools.LastUsedPunchId);
            Assert.Equal(-25L, shell.WorkingPart.Bends[0].CxTicks); Assert.Equal(91.2, shell.WorkingPart.Bends[0].ArchivedMeasuredAngleDeg); Assert.Null(shell.WorkingPart.Bends[0].LastMeasuredAngleDeg);
            Assert.False(pb05.OpenToolFileManagement()); Assert.Equal("CALLER_PART_DIRTY", pb05.LastErrorCode);
            Assert.False(pb05.PreviewImportDxfDraft("DirtyBlocked", true, true)); Assert.Equal("CALLER_PART_DIRTY", pb05.LastErrorCode);
            Assert.True(pb05.NavigateBack()); Assert.True(await Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).SavePartAsync());
            Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenPunches()); Dispatcher.UIThread.RunJobs();
            pb05 = Assert.IsType<Pb05PunchesViewModel>(shell.CurrentPageViewModel); view = Assert.IsType<Pb05PunchesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            Assert.True(pb05.BeginEdit()); Assert.True(pb05.SetPunchReference("H1")); Assert.Null(pb05.Buffer.H1ShoulderMm); Assert.Null(pb05.Buffer.SafetyXsMm);
            Assert.True(pb05.SetPunchType("GOOSENECK")); Assert.True(pb05.SetRawGooseneckL(1, -12.5)); Assert.True(pb05.SetPunchType("STRAIGHT")); Assert.False(pb05.SetRawGooseneckL(1, 5.0));
            Assert.True(pb05.SetPunchType("GOOSENECK")); Assert.Equal(-12.5, pb05.Buffer.RawGooseneckL[0]);
            pb05.Buffer.MaxLoadTonPerMeter = null; pb05.Buffer.ToolXCorrMm = -0.35;
            Assert.False(pb05.OpenToolFileManagement()); Assert.True(pb05.IsDirtyGuardOpen); pb05.DirtyGuardCancel();
            Assert.False(pb05.CreateNewPunchDraft()); Assert.True(pb05.IsDirtyGuardOpen); pb05.DirtyGuardCancel();
            Assert.False(pb05.RequestRoleChange(UserRole.Operator)); Assert.True(pb05.IsDirtyGuardOpen); pb05.DirtyGuardCancel();

            long partPunchRevBeforeSave = shell.WorkingPart!.Bends[0].PunchToolRevision;
            Assert.True(await pb05.SaveAsync()); Assert.Equal("TOOL_LIMIT_UNKNOWN", pb05.MaxLoadDisplayText);
            Assert.Equal(5_000L, shell.WorkingPart.Bends[0].XTicks); Assert.Equal(-25L, shell.WorkingPart.Bends[0].CxTicks);
            Assert.Equal(partPunchRevBeforeSave, shell.WorkingPart.Bends[0].PunchToolRevision); Assert.Equal("OPERATOR_INPUT_UNVERIFIED", pb05.Candidate!.Provenance);
            var saveHist = shell.Tools.History.Last(); Assert.Equal(1L, saveHist.BeforeRevision); Assert.Equal(2L, saveHist.AfterRevision); Assert.True(saveHist.BeforeRevision < saveHist.AfterRevision);

            Assert.True(pb05.BeginEdit()); Assert.False(await pb05.SaveAsAsync("\u0007Bad")); Assert.True(pb05.IsSaveAsDialogOpen); Assert.Equal("\u0007Bad", pb05.StagedSaveAsName);
            Assert.False(pb05.NavigateBack()); Assert.Equal("MODAL_OPEN", pb05.LastErrorCode);
            view.FindControl<Button>("SubModalCancelBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); Assert.False(pb05.HasActiveSubModal);
            pb05.Buffer.RadiusMm = 1.6; pb05.Buffer.MaxLoadTonPerMeter = 95.0;
            Assert.True(await pb05.SaveAsAsync("Gooseneck Ép 86")); string gnId = pb05.CandidateId!;
            Assert.True(pb05.BeginEdit()); Assert.True(await pb05.SaveAsAsync("Gooseneck Ep 86")); string epId = pb05.CandidateId!;
            Assert.True(pb05.BeginEdit()); Assert.False(await pb05.SaveAsAsync("gooseneck ép 86")); Assert.True(pb05.IsOverwriteConfirmOpen);
            pb05.CancelSaveAsOverwrite(); Assert.True(pb05.IsSaveAsDialogOpen); Assert.Equal("gooseneck ép 86", pb05.StagedSaveAsName);
            Assert.False(await pb05.SaveAsAsync("standard punch 86 demo")); Assert.Equal("REFERENCED_TOOL_OVERWRITE_BLOCKED", pb05.LastErrorCode);
            pb05.CancelSaveAsDialog(); Assert.True(pb05.DirtyGuardDiscard());
            Assert.True(pb05.OpenPicker()); Assert.True(pb05.SelectPickerRow(epId)); Assert.True(pb05.ConfirmPickerLoad());
            Assert.True(pb05.RequestDeleteCandidate()); Assert.True(pb05.ConfirmDeleteCandidate()); Assert.Equal("PUNCH-STD-86", pb05.CandidateId);

            Assert.True(pb05.OpenPicker()); pb05.SetPickerFilter("Standard"); Assert.True(pb05.SelectPickerRow("PUNCH-STD-86"));
            pb05.SetPickerFilter("ZZZ-NONE"); Assert.Null(pb05.SelectedPickerToolId); pb05.CancelPicker();
            Assert.False(pb05.RequestDeleteCandidate()); Assert.Equal("TOOL_IN_USE_DELETE_BLOCKED", pb05.LastErrorCode); Assert.Contains("P2", pb05.BlockedReferenceSummary!);
            Assert.True(pb05.PreviewImportDxfDraft("DraftPunch_01", true, true)); Assert.True(pb05.ConfirmImportDxfDraft());
            string dxfPunchId = shell.Tools.GetPunches().Single(p => p.Name == "DraftPunch_01").PunchId;
            Assert.True(pb05.OpenPicker()); Assert.True(pb05.SelectPickerRow(dxfPunchId)); Assert.True(pb05.ConfirmPickerLoad()); Dispatcher.UIThread.RunJobs();
            Assert.Equal("TOOL_LIMIT_UNKNOWN", pb05.MaxLoadDisplayText); Assert.False(view.FindControl<Button>("Pb05_UseBtn")!.IsEnabled); Assert.False(pb05.RequestUseForBend()); Assert.Equal("TOOL_GEOMETRY_NOT_USABLE", pb05.LastErrorCode);
            Assert.True(pb05.OpenToolFileManagement()); Assert.Equal("PUNCH", pb05.ToolFileManagementSourceKind); Assert.False(pb05.NavigateBack());
            view.FindControl<Button>("SubModalCancelBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); Assert.False(pb05.IsToolFileManagementOpen);
            Assert.True(pb05.OpenPicker()); Assert.True(pb05.SelectPickerRow("PUNCH-STD-86")); Assert.True(pb05.ConfirmPickerLoad());
            shell.SetRoleForSession(UserRole.Operator);
            Assert.False(pb05.BeginEdit()); Assert.False(pb05.PreviewReplace(dxfPunchId, filterAngleTicks: 900));
            Assert.False(pb05.PreviewReplace(gnId, filterAngleTicks: 999)); Assert.Contains("P2", shell.Tools.LastPreviewScopedPartIds);
            Assert.True(pb05.PreviewReplace(gnId, filterAngleTicks: 900, filterPunchId: "PUNCH-STD-86", filterLengthTicks: 50_000)); Assert.Equal(4, pb05.ActiveReplaceTicket!.Matches.Count);
            shell.Tools.SetReferenceIndexComplete(false); Assert.False(await pb05.ConfirmReplaceAsync());
            shell.Tools.SetReferenceIndexComplete(true); Assert.False(await pb05.ConfirmReplaceAsync());
            Assert.True(pb05.PreviewReplace(gnId, filterAngleTicks: 900, filterPunchId: "PUNCH-STD-86", filterLengthTicks: 50_000)); Assert.True(await pb05.ConfirmReplaceAsync());
            Assert.Equal(gnId, shell.WorkingPart.Bends[0].PunchId); Assert.Equal(gnId, shell.WorkingPart.Bends[1].PunchId); Assert.Equal("PUNCH-STD-86", shell.WorkingPart.Bends[2].PunchId);
            Assert.Equal(gnId, idxP2.Bends[0].PunchId); Assert.Equal("PUNCH-STD-86", idxP2.Bends[2].PunchId);
            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs(); Assert.Equal("Punches", view.FindControl<TextBlock>("Pb05_PageTitleText")!.Text); window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Pb06Dies_EnforcesMissingDie_EmptyLibrary_MoreNoBrowse_FourOpeningFields_ExactRawLoadGraph_BackConfirm_AndReplace_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 4_000; string pipeName = $"pb06-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb06", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            using var pb06EmptyCheck = new Pb06DiesViewModel(shell); Assert.True(shell.NavigateTo("PB06", pb06EmptyCheck, pushReturnTicket: false));
            Assert.True(pb06EmptyCheck.RequestDeleteCandidate()); Assert.True(pb06EmptyCheck.ConfirmDeleteCandidate());
            Assert.Equal("???", pb06EmptyCheck.HeaderTitleText); Assert.False(pb06EmptyCheck.BrowseNext()); Assert.False(pb06EmptyCheck.OpenMorePage());
            Assert.True(pb06EmptyCheck.BeginEdit()); pb06EmptyCheck.Buffer.VOpeningMm = 24.0; pb06EmptyCheck.Buffer.VeOemMm = 26.4; pb06EmptyCheck.Buffer.BracketRawMm = 25.2;
            pb06EmptyCheck.Buffer.HeightMm = 55.0; pb06EmptyCheck.Buffer.RadiusMm = 2.5; pb06EmptyCheck.Buffer.AngleDeg = 80.0;
            pb06EmptyCheck.Buffer.Angle1Deg = 60.0; pb06EmptyCheck.Buffer.Load1TonPerMeter = 70.0; pb06EmptyCheck.Buffer.Angle2Deg = 90.0; pb06EmptyCheck.Buffer.Load2TonPerMeter = 100.0;
            Assert.False(await pb06EmptyCheck.SaveAsync()); pb06EmptyCheck.CancelSaveAsDialog(); Assert.True(await pb06EmptyCheck.SaveAsAsync("DIE-OZU-24")); string ozuId = pb06EmptyCheck.CandidateId!;
            Assert.Null(shell.Tools.GetDie(ozuId)!.MaxLoadTonPerMeter); Assert.Equal("TOOL_LIMIT_UNKNOWN", pb06EmptyCheck.MaxLoadDisplayText);

            Assert.True(pb06EmptyCheck.BeginEdit()); Assert.True(pb06EmptyCheck.SetOpeningConvention("OEM_VE"));
            Assert.Equal(24.0, pb06EmptyCheck.Buffer.VOpeningMm); Assert.Equal(26.4, pb06EmptyCheck.Buffer.VeOemMm); Assert.Equal(25.2, pb06EmptyCheck.Buffer.BracketRawMm); Assert.False(pb06EmptyCheck.Buffer.OpeningMappingConfirmed);
            pb06EmptyCheck.Buffer.Load1TonPerMeter = null; Assert.Equal(("INCOMPLETE_DATA", null, null), (pb06EmptyCheck.QueryCandidateRawLoad(60.0).Status, pb06EmptyCheck.QueryCandidateRawLoad(60.0).RawTonPerMeter, pb06EmptyCheck.QueryCandidateRawLoad(60.0).CalculatedLimit));
            pb06EmptyCheck.Buffer.VOpeningMm = 16.0; pb06EmptyCheck.Buffer.Angle1Deg = null; pb06EmptyCheck.Buffer.Load1TonPerMeter = 85.0; pb06EmptyCheck.Buffer.Angle2Deg = null; pb06EmptyCheck.Buffer.Load2TonPerMeter = null;
            Assert.True(await pb06EmptyCheck.SaveAsAsync("DIE-V16-SINGLE")); string v16Id = pb06EmptyCheck.CandidateId!;
            Assert.True(pb06EmptyCheck.BeginEdit()); pb06EmptyCheck.Buffer.Load1TonPerMeter = null; Assert.True(await pb06EmptyCheck.SaveAsync());
            Assert.Equal("TOOL_LIMIT_UNKNOWN", pb06EmptyCheck.MaxLoadDisplayText); Assert.Equal("NO_DATA", shell.Tools.QueryDieRawLoad(v16Id, 88.0).Status);
            Assert.True(pb06EmptyCheck.BeginEdit()); pb06EmptyCheck.Buffer.Load1TonPerMeter = 85.0; Assert.True(await pb06EmptyCheck.SaveAsync());

            Assert.Equal(("INVALID_ANGLE", null, null), (pb06EmptyCheck.QueryCandidateRawLoad(0.0).Status, pb06EmptyCheck.QueryCandidateRawLoad(0.0).RawTonPerMeter, pb06EmptyCheck.QueryCandidateRawLoad(0.0).CalculatedLimit));
            var singleRes = shell.Tools.QueryDieRawLoad(v16Id, 88.0); Assert.Equal("SINGLE_LIMIT_METADATA", singleRes.Status); Assert.Equal(85.0, singleRes.RawTonPerMeter); Assert.Null(singleRes.CalculatedLimit);
            var exactRes = shell.Tools.QueryDieRawLoad(ozuId, 60.0); Assert.Equal("EXACT_DATA_ONLY", exactRes.Status); Assert.Equal(70.0, exactRes.RawTonPerMeter); Assert.Null(exactRes.CalculatedLimit);
            var midRes = shell.Tools.QueryDieRawLoad(ozuId, 75.0); Assert.Equal("NO_MODEL", midRes.Status); Assert.Null(midRes.RawTonPerMeter); Assert.Null(midRes.CalculatedLimit);
            var outRes = shell.Tools.QueryDieRawLoad(ozuId, 110.0); Assert.Equal("OUTSIDE_DATA", outRes.Status); Assert.Null(outRes.CalculatedLimit);

            var wp = WorkingPartState.FromDto(MakeThreeBendDto("P-DIE", "Die Part")); wp.Bends[0].DieId = "DIE-MISSING-99"; wp.Bends[1].DieId = ozuId; wp.Bends[2].DieId = ozuId;
            shell.LoadWorkingPart(wp, "B-1");
            using var pb01 = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false));
            Assert.True(pb01.OpenDies()); Dispatcher.UIThread.RunJobs();
            var pb06 = Assert.IsType<Pb06DiesViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb06DiesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            Assert.Equal("MISSING-DIE", pb06.HeaderTitleText); Assert.Equal("— mm", pb06.HemmingOpeningText); Assert.Equal(4, pb06.OutMDie1To4ReadOnly.Count);
            Assert.True(pb06.OpenPicker()); Assert.True(pb06.SelectPickerRow(v16Id)); Assert.True(pb06.ConfirmPickerLoad());
            Assert.True(pb06.BeginEdit()); Assert.True(pb06.OpenMorePage()); Dispatcher.UIThread.RunJobs();
            Assert.False(view.FindControl<Button>("Pb06_NextBtn")!.IsVisible); Assert.False(view.FindControl<Button>("Pb06_FlipOrientBtn")!.IsVisible);
            Assert.False(pb06.BrowseNext()); Assert.False(pb06.FlipOrientationInEditor()); Assert.True(pb06.SetRawDieL(7, -14.0));
            Assert.True(pb06.NavigateBack()); Assert.False(pb06.IsMorePage); Assert.True(pb06.IsEditorDirty); Assert.Equal(-14.0, pb06.Buffer.RawDieL[6]);
            Assert.True(pb06.DirtyGuardDiscard());

            Assert.False(pb06.NavigateBack()); Assert.True(pb06.IsUseConfirmOpen); Assert.False(pb06.NavigateBack()); Assert.Equal("MODAL_OPEN", pb06.LastErrorCode);
            pb06.CancelUseModal(); Assert.Equal("PB06", shell.CurrentScreenId); Assert.Equal("DIE-MISSING-99", shell.WorkingPart!.Bends[0].DieId);
            Assert.False(pb06.NavigateBack()); Assert.True(pb06.ConfirmUseAndReturn());
            Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal(v16Id, shell.WorkingPart.Bends[0].DieId); Assert.Equal(v16Id, shell.Tools.LastUsedDieId);
            Assert.True(await Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).SavePartAsync());
            Assert.Equal(v16Id, shell.LatestSnapshot!.Parts.Single(p => p.PartId == "P-DIE").DieId);
            Assert.Equal(CalculationStatus.CalculatedSim, shell.WorkingPart.Bends[0].CalculationStatus);
            Assert.Equal(CalculationStatus.NeedsData, shell.WorkingPart.Bends[1].CalculationStatus); Assert.Null(shell.WorkingPart.Bends[1].Calculation); Assert.False(shell.WorkingPart.MachineReady);

            Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenDies()); Dispatcher.UIThread.RunJobs();
            pb06 = Assert.IsType<Pb06DiesViewModel>(shell.CurrentPageViewModel); view = Assert.IsType<Pb06DiesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.True(pb06.PreviewImportDxfDraft("DieDraft_01", true, true)); Assert.True(pb06.ConfirmImportDxfDraft());
            string dxfDieId = shell.Tools.GetDies().Single(d => d.Name == "DieDraft_01").DieId;
            Assert.Equal("NO_DATA", shell.Tools.QueryDieRawLoad(dxfDieId, 90.0).Status);
            Assert.True(pb06.OpenToolFileManagement()); Assert.Equal("DIE", pb06.ToolFileManagementSourceKind);
            view.FindControl<Button>("SubModalCancelBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); Assert.False(pb06.IsToolFileManagementOpen);

            Assert.True(pb06.OpenPicker()); Assert.True(pb06.SelectPickerRow(ozuId)); Assert.True(pb06.ConfirmPickerLoad());
            shell.SetRoleForSession(UserRole.Operator);
            Assert.True(pb06.PreviewReplace(v16Id, filterDieId: ozuId, filterLengthTicks: 50_000));
            Assert.Single(pb06.ActiveReplaceTicket!.Matches); Assert.True(await pb06.ConfirmReplaceAsync());
            Assert.Equal(CalculationStatus.CalculatedSim, shell.WorkingPart.Bends[0].CalculationStatus);
            Assert.Equal(v16Id, shell.WorkingPart.Bends[1].DieId); Assert.Equal(ozuId, shell.WorkingPart.Bends[2].DieId);

            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("Dies", view.FindControl<TextBlock>("Pb06_PageTitleText")!.Text);
            window.Close();
        }
    }
}
