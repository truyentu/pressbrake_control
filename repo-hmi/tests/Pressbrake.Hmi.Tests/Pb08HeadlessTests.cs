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

public sealed class Pb08HeadlessTests
{
    private static PartProgramDto MakeFourBendDto(string id = "PART-CORR-01") => new(id, "Correction Demo", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 100.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 90.0, 500.0, 100.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(3, 90.0, 650.0, 100.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(4, 120.0, 500.0, 100.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    [AvaloniaFact]
    public async Task Pb08Corrections_EnforcesCr01ToCr20_ZeroLocalPhysics_SampleTable_Exclusivity_CopyTechCompat_SavePartMeasuredPreservation_AndToolRevInvalidation_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 3_000; string pipeName = $"pb08-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb08", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakeFourBendDto()), "B-1");
            using (var unsavedPb08 = new Pb08CorrectionsViewModel(shell))
            {
                Assert.False(unsavedPb08.PreviewCommonAngle("92.0")); Assert.Equal("SAVED_CALCULATION_REQUIRED", unsavedPb08.LastErrorCode);
            }
            using var pb01Init = new Pb01NumericalViewModel(shell); Assert.True(shell.NavigateTo("PB01", pb01Init, pushReturnTicket: false));
            Assert.True(await pb01Init.SavePartAsync());
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child).FindControl<Button>("CorrectionsPb08Button")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            var pb08 = Assert.IsType<Pb08CorrectionsViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<Pb08CorrectionsView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            Assert.False(pb08.HasSessionChanges); Assert.Equal("—", pb08.CommonAngleCorrDisplay); Assert.Equal("—", pb08.MeasuredAngleDisplay);
            Assert.Equal("—", pb08.ToolGuidanceDegPerMmDisplay); Assert.Equal("—", pb08.MachineTargetYDisplay); Assert.Equal("161.00", pb08.PinchPointBaseDisplay);
            Assert.False(view.FindControl<Button>("Pb08_EditCrowningBtn")!.IsEnabled); Assert.True(view.FindControl<Button>("Pb08_EditPinchBtn")!.IsEnabled);
            Assert.False(pb08.TrySetThicknessCompensation("0.10")); Assert.Equal("THICKNESS_COMP_LOCKED", pb08.LastErrorCode); Assert.Equal(300L, shell.WorkingPart!.ThicknessTicks);
            Assert.Equal("—", pb08.CrowningTrimDisplay); Assert.False(pb08.SetCrowningTrim(0.05)); Assert.Equal("CROWNING_CAPABILITY_MISSING", pb08.LastErrorCode);

            shell.WorkingPart.Bends[0].BendLengthEnabled = false; view.Refresh(); Dispatcher.UIThread.RunJobs();
            Assert.False(pb08.IsBendLengthValid); Assert.Equal("CONFIGURE_BEND_LENGTH_IN_PB04", pb08.PreconditionHintCode); Assert.False(view.FindControl<Button>("Pb08_EditPinchBtn")!.IsEnabled);
            Assert.False(pb08.PreviewCommonAngle("92.0")); Assert.Equal("BEND_LENGTH_REQUIRED", pb08.LastErrorCode);
            Assert.False(pb08.SetBackgaugeTrim("CX", -0.40)); Assert.Equal("BEND_LENGTH_REQUIRED", pb08.LastErrorCode);
            Assert.Equal("—", pb08.PinchPointBaseDisplay); Assert.False(pb08.SetPinchPointTrim(0.20)); Assert.Equal("BEND_LENGTH_REQUIRED", pb08.LastErrorCode);
            shell.WorkingPart.Bends[0].BendLengthEnabled = true; view.Refresh(); Dispatcher.UIThread.RunJobs();

            Assert.True(pb08.BeginFieldEdit("MeasuredAngle"));
            pb08.SetFieldBuffer("92--", imeComposing: false); Assert.False(pb08.BeginFieldEdit("CX")); Assert.Equal("BUFFER_DIRTY_LOCK", pb08.LastErrorCode);
            Assert.False(await pb08.TryConfirmFieldAsync()); Assert.Equal("92--", pb08.FieldBufferText);
            pb08.SetFieldBuffer("1e2", imeComposing: false); Assert.False(await pb08.TryConfirmFieldAsync());
            pb08.SetFieldBuffer("180.0", imeComposing: false); Assert.False(await pb08.TryConfirmFieldAsync()); Assert.Equal("MEASURED_ANGLE_OUT_OF_DOMAIN", pb08.LastErrorCode);
            pb08.HasSyncFault = true; pb08.SetFieldBuffer("92.0", imeComposing: false); Assert.False(await pb08.TryConfirmFieldAsync()); Assert.Equal("SYNC_FAULT_ACTIVE", pb08.LastErrorCode); Assert.Equal("92.0", pb08.FieldBufferText); pb08.HasSyncFault = false;
            pb08.SetFieldBuffer("90.0", imeComposing: true); Assert.False(await pb08.TryConfirmFieldAsync());
            pb08.SetFieldBuffer("90.0", imeComposing: false); Assert.True(await pb08.TryConfirmFieldAsync());
            Assert.Null(pb08.ActiveFieldId); Assert.Null(pb08.ActivePreview!.ProposedCorrMm); Assert.Equal("—", pb08.MeasuredAngleDisplay); Assert.Equal(900L, shell.WorkingPart.Bends[0].AngleTicks);
            Assert.False(pb08.NavigateBack()); Assert.Equal("MODAL_OPEN", pb08.LastErrorCode);
            Assert.False(pb08.OpenResetConfirm()); Assert.False(pb08.OpenCopyDialog()); Assert.Equal("MODAL_OPEN", pb08.LastErrorCode);

            shell.SetRoleForSession(UserRole.Operator); Assert.False(await pb08.ApplyPreviewAsync()); shell.SetRoleForSession(UserRole.Setup);
            shell.SetMachineStoppedForSession(false); Assert.False(await pb08.ApplyPreviewAsync()); shell.SetMachineStoppedForSession(true);

            int fwBefore = server.FlywheelRecords.Count;
            Assert.True(await pb08.ApplyPreviewAsync());
            Assert.Equal("0.00 mm", pb08.CommonAngleCorrDisplay); Assert.Equal("90.0°", pb08.MeasuredAngleDisplay); Assert.True(pb08.HasSessionChanges);
            using (var pb03Check = new Pb03BendListViewModel(shell)) Assert.Equal("0.00 mm", pb03Check.CompDetailAngleDerivedCorrMmText);
            Assert.Equal(fwBefore + 1, server.FlywheelRecords.Count);
            Assert.False(await pb08.ApplyPreviewAsync()); Assert.Equal("OBSERVATION_ALREADY_APPLIED", pb08.LastErrorCode);

            pb08.UseSampleTableOnly = true;
            Assert.False(pb08.PreviewCommonAngle("180.0")); Assert.Equal("SAMPLE_RESPONSE_MISSING", pb08.LastErrorCode);
            Assert.True(pb08.PreviewCommonAngle("92.0")); Assert.Equal(0.12, pb08.ActivePreview!.ProposedCorrMm);
            view.FindControl<Button>("SubModalCancelBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); Assert.Null(pb08.ActivePreview);
            Assert.True(pb08.SelectBend("B-3")); Assert.True(pb08.PreviewCommonAngle("92.0")); Assert.Equal(0.09, pb08.ActivePreview!.ProposedCorrMm); pb08.CancelPreview();
            Assert.True(pb08.SelectBend("B-4")); Assert.False(pb08.PreviewCommonAngle("92.0")); Assert.Equal("SAMPLE_RESPONSE_MISSING", pb08.LastErrorCode);
            Assert.True(pb08.SelectBend("B-1")); pb08.UseSampleTableOnly = false;
            shell.WorkingPart.Bends[0].BendLengthTicks = 52_000; Assert.False(pb08.PreviewCommonAngle("92.0")); Assert.Equal("SAVED_CALCULATION_REQUIRED", pb08.LastErrorCode); shell.WorkingPart.Bends[0].BendLengthTicks = 50_000;

            Assert.True(pb08.PreviewCommonAngle("92.0")); Assert.True(await pb08.ApplyPreviewAsync());
            Assert.Equal("+0.10 mm", pb08.CommonAngleCorrDisplay); Assert.Equal(pb08.LeftAngleCorrDisplay, pb08.RightAngleCorrDisplay); Assert.Equal("—", pb08.MachineTargetYDisplay);

            Assert.True(pb08.BeginFieldEdit("CX")); pb08.SetFieldBuffer("-0,40"); Assert.True(await pb08.TryConfirmFieldAsync());
            Assert.Equal(-40L, shell.WorkingPart.Bends[0].CxTicks); Assert.Equal(10_000L, shell.WorkingPart.Bends[0].XTicks);
            pb08.IsZMappingAvailable = false; Dispatcher.UIThread.RunJobs();
            Assert.False(view.FindControl<Button>("Pb08_EditCz1Btn")!.IsEnabled);
            Assert.False(pb08.SetBackgaugeTrim("CZ1", 0.25)); Assert.Equal("Z_MAPPING_UNAVAILABLE", pb08.LastErrorCode);
            Assert.True(pb08.SetBackgaugeTrim("CR", -0.15)); pb08.IsZMappingAvailable = true; Assert.True(pb08.SetBackgaugeTrim("CZ1", 0.25));
            Assert.True(pb08.SetManualBeamTrim("Y", 0.08)); Assert.True(pb08.SetPinchPointTrim(-0.05));

            Assert.True(pb08.BeginFieldEdit("MeasuredAngle")); pb08.SetFieldBuffer("91.5");
            Assert.False(pb08.OpenResetConfirm()); Assert.Equal("BUFFER_DIRTY_LOCK", pb08.LastErrorCode);
            Assert.False(pb08.OpenCopyDialog()); Assert.Equal("BUFFER_DIRTY_LOCK", pb08.LastErrorCode);
            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("Bend Corrections", view.FindControl<TextBlock>("Pb08_PageTitleText")!.Text); Assert.Equal("91.5", pb08.FieldBufferText);
            pb08.CancelFieldEdit(); Assert.Equal(900L, shell.WorkingPart.Bends[0].AngleTicks);

            Assert.True(pb08.BeginFieldEdit("CX")); Assert.False(pb08.IsBufferDirty);
            Assert.True(pb08.OpenCopyDialog(filterAngle: false, filterPunch: false, filterDie: false, filterLength: true)); Assert.Null(pb08.ActiveFieldId);
            Assert.Single(pb08.ActiveCopyTicket!.Candidates, c => c.Included);
            Assert.Equal("B-2", pb08.ActiveCopyTicket.Candidates.Single(c => c.Included).BendId);
            Assert.Equal("DIFF_LENGTH", pb08.ActiveCopyTicket.Candidates.Single(c => c.BendId == "B-3").ExcludeReason);
            Assert.Equal("TECH_INCOMPATIBLE_ANGLE", pb08.ActiveCopyTicket.Candidates.Single(c => c.BendId == "B-4").ExcludeReason);
            view.FindControl<Button>("Pb08_FilterLenBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, pb08.ActiveCopyTicket!.Candidates.Count(c => c.Included));

            shell.WorkingPart.Bends[1].ManualYTrimMm = 0.33;
            Assert.False(await pb08.ConfirmCopyAsync()); Assert.Equal("COPY_CONFLICT_ABORTED", pb08.LastErrorCode);
            Assert.False(shell.WorkingPart.Bends[1].HasAngleCorrectionApplied); pb08.CancelCopy();

            shell.WorkingPart.Bends[3].DieId = "DIE-V16-88";
            Assert.True(pb08.OpenCopyDialog(filterAngle: false, filterPunch: true, filterDie: true, filterLength: false));
            Assert.Equal(2, pb08.ActiveCopyTicket!.Candidates.Count(c => c.Included));
            Assert.True(await pb08.ConfirmCopyAsync());
            Assert.Equal("DIE-V16-88", shell.WorkingPart.Bends[3].DieId); shell.WorkingPart.Bends[3].DieId = "DIE-V24-88"; shell.SyncWorkflowPartCommit();
            Assert.True(shell.WorkingPart.Bends[1].HasAngleCorrectionApplied); Assert.Equal("B-1", shell.WorkingPart.Bends[1].CopiedFromBendId);
            Assert.Null(shell.WorkingPart.Bends[1].LastMeasuredAngleDeg); Assert.Equal(0L, shell.WorkingPart.Bends[1].CxTicks); Assert.Equal(0.33, shell.WorkingPart.Bends[1].ManualYTrimMm);

            Assert.True(pb08.NavigateBack()); Assert.Equal("PB01", shell.CurrentScreenId);
            Assert.True(await Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).SavePartAsync());
            Assert.Null(shell.WorkingPart.Bends[1].LastMeasuredAngleDeg); Assert.Equal("B-1", shell.WorkingPart.Bends[1].CopiedFromBendId);
            Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenBendCorrections()); Dispatcher.UIThread.RunJobs();
            pb08 = Assert.IsType<Pb08CorrectionsViewModel>(shell.CurrentPageViewModel); view = Assert.IsType<Pb08CorrectionsView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            view.FindControl<StackPanel>("Pb08_BendSelectorPanel")!.Children.OfType<Button>().Single(b => b.Name == "Bend_B-2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("—", pb08.MeasuredAngleDisplay); Assert.Equal("+0.10 mm", pb08.CommonAngleCorrDisplay);
            Assert.True(pb08.SelectBend("B-1")); Assert.Equal("92.0°", pb08.MeasuredAngleDisplay);

            Assert.True(pb08.OpenResetConfirm()); Assert.True(await pb08.ConfirmResetAsync());
            Assert.Equal("—", pb08.CommonAngleCorrDisplay); Assert.Equal(0.08, shell.WorkingPart.Bends[0].ManualYTrimMm); Assert.Equal(-40L, shell.WorkingPart.Bends[0].CxTicks);
            Assert.True(shell.WorkingPart.Bends[1].HasAngleCorrectionApplied); Assert.NotEmpty(pb08.CorrectionHistory);

            Assert.True(pb08.SelectBend("B-2")); Assert.True(pb08.PreviewCommonAngle("91.0")); Assert.NotNull(pb08.ActivePreview);
            using (var pb05 = new Pb05PunchesViewModel(shell)) { Assert.True(pb05.BeginEdit()); pb05.Buffer.RadiusMm = 1.2; Assert.True(await pb05.SaveAsync()); }
            Dispatcher.UIThread.RunJobs(); pb08.RefreshOrArchiveStaleSetup();
            Assert.False(shell.WorkingPart.Bends[1].HasAngleCorrectionApplied); Assert.Equal("—", pb08.PinchPointBaseDisplay);
            Assert.False(await pb08.ApplyPreviewAsync()); Assert.Equal("PREVIEW_STALE", pb08.LastErrorCode); pb08.CancelPreview();

            Assert.True(pb08.NavigateBack()); Assert.Equal("PB01", shell.CurrentScreenId); window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Pb08ProfileModes_EnforcesSingleYVsDualY1Y2_ModelMissingOnIndepPreview_DualIpcApply_CrowningGate_AndModeSwitchHistory()
    {
        long nowMs = 8_000; string singlePipe = $"pb08-sy-{Guid.NewGuid():N}";
        await using (var sServer = new MockIpcServer("PB-SY", MachineProfileKind.SingleY, pipeName: singlePipe, monoClockMs: () => nowMs))
        {
            sServer.Start();
            await using var sClient = new LocalIpcClient("hmi-sy", pipeName: singlePipe, monoClockMs: () => nowMs); Assert.True((await sClient.ConnectAndHandshakeAsync()).Accepted);
            using var sShell = new KioskShellViewModel(sClient, new HmiLocalizer(), () => nowMs);
            sShell.LoadWorkingPart(WorkingPartState.FromDto(MakeFourBendDto("P-SY")), "B-1");
            using var sPb08 = new Pb08CorrectionsViewModel(sShell);
            Assert.False(sPb08.SetBeamCorrectionMode("INDEP_Y1_Y2")); Assert.Equal("MODE_NOT_SUPPORTED_ON_PROFILE", sPb08.LastErrorCode);
            Assert.False(await sPb08.ApplyDualMeasuredAnglesAsync("OBS-SY-1", 91.0, 92.0)); Assert.Equal("INDEPENDENT_Y1Y2_CORRECTION_FORBIDDEN", sPb08.LastErrorCode);
        }

        string dualPipe = $"pb08-dy-{Guid.NewGuid():N}";
        await using var dServer = new MockIpcServer("PB-DY", MachineProfileKind.DualY1Y2, pipeName: dualPipe, monoClockMs: () => nowMs); dServer.Start();
        await using var dClient = new LocalIpcClient("hmi-dy", pipeName: dualPipe, monoClockMs: () => nowMs); Assert.True((await dClient.ConnectAndHandshakeAsync()).Accepted);
        using var dShell = new KioskShellViewModel(dClient, new HmiLocalizer(), () => nowMs);
        dShell.LoadWorkingPart(WorkingPartState.FromDto(MakeFourBendDto("P-DY")), "B-1");
        using (var dPb01 = new Pb01NumericalViewModel(dShell)) Assert.True(await dPb01.SavePartAsync());
        using var pb08 = new Pb08CorrectionsViewModel(dShell);
        Assert.True(pb08.PreviewCommonAngle("92.0")); Assert.True(await pb08.ApplyPreviewAsync());
        Assert.True(pb08.SetManualBeamTrim("Y", 0.14));
        int histBeforeSwitch = pb08.CorrectionHistory.Count;
        Assert.True(pb08.SetBeamCorrectionMode("INDEP_Y1_Y2"));
        Assert.False(pb08.IsCopyVisible); Assert.Equal("—", pb08.LeftAngleCorrDisplay); Assert.Equal(histBeforeSwitch + 1, pb08.CorrectionHistory.Count);
        Assert.Equal(0.14, dShell.WorkingPart!.Bends[0].ManualYTrimMm);
        Assert.False(pb08.PreviewCommonAngle("92.0")); Assert.Equal("MODEL_MISSING", pb08.LastErrorCode);
        Assert.True(pb08.SetManualBeamTrim("Y1", -0.06)); Assert.True(pb08.SetManualBeamTrim("Y2", 0.09));
        Assert.True(await pb08.ApplyDualMeasuredAnglesAsync("OBS-DUAL-01", 91.0, 93.0));
        Assert.Equal("+0.05 mm", pb08.LeftAngleCorrDisplay); Assert.Equal("+0.15 mm", pb08.RightAngleCorrDisplay);
        Assert.True(await pb08.ApplyDualMeasuredAnglesAsync("OBS-DUAL-02", 90.0, 90.0));
        Assert.Equal(histBeforeSwitch + 2, pb08.CorrectionHistory.Count);

        Assert.False(pb08.SetBeamCorrectionMode("INDEP_Y1_Y2_CROWNING")); Assert.Equal("CROWNING_CAPABILITY_MISSING", pb08.LastErrorCode);
        pb08.HasCrowningCapability = true; Assert.True(pb08.SetBeamCorrectionMode("INDEP_Y1_Y2_CROWNING"));
        Assert.True(pb08.SetCrowningTrim(0.18)); Assert.Equal("+0.18 mm", pb08.CrowningTrimDisplay);
    }
}
