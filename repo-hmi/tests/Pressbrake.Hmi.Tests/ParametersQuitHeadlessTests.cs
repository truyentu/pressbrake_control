using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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

public sealed class ParametersQuitHeadlessTests
{
    private static PartProgramDto MakePart(string id = "PART-PQ-01") => new(
        id, "ParamsQuitPart", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 120.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    [AvaloniaFact]
    public async Task ParametersMode_EnforcesQt16EntrySeparation_Cp03NoSchema_Cp04Cp18RoleRestriction_Cp06ToCp10RawValidationAndDirtyGuards_AndCp19ToCp22StoredRuntimeSeparation_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 1_000;
            string pipe = $"pq-params-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer($"PB-PQ-{profile}", profile, pipeName: pipe, monoClockMs: () => nowMs);
            server.Start();
            await using var client = new LocalIpcClient($"hmi-pq-{profile}", pipeName: pipe, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

            var localizer = new HmiLocalizer();
            using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            var wp = WorkingPartState.FromDto(MakePart());
            shell.LoadWorkingPart(wp, "B-2");
            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));

            var window = new KioskShellWindow(shell);
            window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.Equal((1280.0, 800.0), (window.Bounds.Width, window.Bounds.Height));
            Assert.Equal(global::Avalonia.Styling.ThemeVariant.Dark, global::Avalonia.Application.Current!.RequestedThemeVariant);

            // Navigate via NAV-MENU -> MORE -> SERVICE -> NM07 (PARAMETERS)
            Assert.True(shell.NavigateTo("NAV-MENU"));
            var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            Assert.True(nav.SelectItem("NM02")); Assert.True(nav.SelectItem("NM05"));
            Assert.True(nav.SelectItem("NM07")); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("PARAMETERS-QUIT", "OPEN_PARAMETER_SCHEMA_AND_ACCESS"), (shell.CurrentScreenId, nav.LastGateCode));

            var vm = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel);
            var view = Assert.IsType<ParametersQuitView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            // QT16: Parameters workspace visible, Quit workspace hidden (no root Quit button exposed on Parameters screen)
            Assert.Equal("PARAMETERS", vm.EntryMode);
            Assert.True(view.FindControl<Border>("Params_WorkspacePanel")!.IsVisible);
            Assert.False(view.FindControl<Border>("Quit_WorkspacePanel")!.IsVisible);
            Assert.False(view.FindControl<Button>("Quit_PrepareBtn")!.IsEffectivelyVisible);

            // CP03: Locked real groups (NO_SCHEMA) & ParametersWriteReal rejected
            Assert.Equal("NO_SCHEMA", vm.SchemaStatus);
            Assert.Equal(["CONTROLLER_DRIVE", "CALIBRATION_LIMITS", "SAFETY_GAINS"], vm.LockedRealGroups);
            Assert.False(await vm.TryWriteRealParametersAsync());
            Assert.Equal("REAL_PARAMETERS_NO_SCHEMA_LOCKED", vm.LastErrorCode);

            // CP04: Operator/Setup restriction hides DEMO_EDITOR/1
            Assert.True(vm.IsDemoEditorRestricted);
            Assert.True(view.FindControl<Border>("Params_RestrictedNotice")!.IsVisible);
            Assert.False(view.FindControl<Border>("Params_DemoEditorPanel")!.IsVisible);
            Assert.False(await vm.PreviewDiffAsync());
            Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, vm.LastErrorCode);

            // Unlock Service
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
            Dispatcher.UIThread.RunJobs();
            Assert.False(vm.IsDemoEditorRestricted);
            Assert.False(view.FindControl<Border>("Params_RestrictedNotice")!.IsVisible);
            Assert.True(view.FindControl<Border>("Params_DemoEditorPanel")!.IsVisible);

            // CP06-CP07: Strict validation preserves raw buffers on invalid inputs
            foreach (string badTimeout in new[] { "0500", "-1", "1e3", "99", "5001", "1,000" })
            {
                vm.RawDemoLabel = "SHIFT-1";
                vm.RawDemoTimeoutMs = badTimeout;
                vm.RawDemoModeEnum = "A";
                Assert.False(await vm.PreviewDiffAsync());
                Assert.Equal("INVALID_DEMO_TIMEOUT", vm.LastErrorCode);
                Assert.Equal(badTimeout, vm.RawDemoTimeoutMs);
                Assert.False(vm.IsDiffPreviewOpen);
            }

            foreach (string badLabel in new[] { "", " DEMO ", "\tSHIFT-1\n", $"   {new string('A', 22)}   " })
            {
                vm.RawDemoLabel = badLabel;
                vm.RawDemoTimeoutMs = "1200";
                Assert.False(await vm.PreviewDiffAsync());
                Assert.Equal("INVALID_DEMO_LABEL", vm.LastErrorCode);
                Assert.Equal(badLabel, vm.RawDemoLabel);
                Assert.False(vm.IsDiffPreviewOpen);
            }

            // CP09: DiscardOwn resets ONLY DEMO_EDITOR/1 draft without touching WorkingPart or Preferences
            long prefsRevBefore = shell.Preferences.SettingsRevision;
            using (var pb01Helper = new Pb01NumericalViewModel(shell)) Assert.True(pb01Helper.ToggleSkipCurrentBend());
            Assert.True(shell.IsPartDirty);
            vm.RawDemoLabel = "DRAFT-ONLY";
            vm.RawDemoTimeoutMs = "1500";
            Assert.True(vm.IsDirty);
            Assert.True(vm.DiscardOwnDraft());
            Assert.False(vm.IsDirty);
            Assert.Equal(("DEMO", "1000", "A"), (vm.RawDemoLabel, vm.RawDemoTimeoutMs, vm.RawDemoModeEnum));
            Assert.True(shell.IsPartDirty);
            Assert.Equal(prefsRevBefore, shell.Preferences.SettingsRevision);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakePart()), "B-2", clearDirty: true);
            shell.SyncWorkflowPartCommit();

            // CP10: Back dirty guard (KeepEditing vs DiscardOwnAndBack)
            vm.RawDemoLabel = "GUARD-EDIT";
            Assert.True(vm.IsDirty);
            Assert.False(vm.NavigateBack());
            Assert.True(vm.IsBackDirtyGuardOpen);
            vm.KeepEditing();
            Assert.False(vm.IsBackDirtyGuardOpen);
            Assert.Equal("GUARD-EDIT", vm.RawDemoLabel);
            Assert.Equal("PARAMETERS-QUIT", shell.CurrentScreenId);

            Assert.False(vm.NavigateBack());
            Assert.True(vm.IsBackDirtyGuardOpen, "BackDirty2");
            Assert.True(vm.DiscardOwnAndBack(), $"DiscardOwnAndBack:{vm.LastErrorCode}:{shell.NavigationRejectionCode}"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("NAV-MENU", shell.CurrentScreenId);
            nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            Assert.Equal("SERVICE", nav.CurrentTier);

            // Re-enter NM07 and verify VI/EN toggle + CP08 Diff Preview + CP18 Role revoke wipes preview
            Assert.True(nav.SelectItem("NM07"), "ReEnterNM07"); Dispatcher.UIThread.RunJobs();
            vm = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel);
            view = Assert.IsType<ParametersQuitView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            vm.RawDemoLabel = "SHIFT-B";
            vm.RawDemoTimeoutMs = "2400";
            vm.RawDemoModeEnum = "B";
            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("SHIFT-B", "2400", "B"), (vm.RawDemoLabel, vm.RawDemoTimeoutMs, vm.RawDemoModeEnum));
            localizer.SetLanguage("VI"); Dispatcher.UIThread.RunJobs();

            Assert.True(await vm.PreviewDiffAsync(), $"Preview1:{vm.LastErrorCode}");
            Assert.True(vm.IsDiffPreviewOpen, "DiffOpen1");
            Assert.True(vm.ActiveDiffPreview!.WillRequireRestart, "WillReqRestart");
            Assert.Equal(("DEMO", 1000, "A", 1L), (vm.ActiveDiffPreview.Before.DemoLabel, vm.ActiveDiffPreview.Before.DemoTimeoutMs, vm.ActiveDiffPreview.Before.DemoModeEnum, vm.ActiveDiffPreview.Before.DemoRevision));
            Assert.Equal(("SHIFT-B", 2400, "B", 2L), (vm.ActiveDiffPreview.After.DemoLabel, vm.ActiveDiffPreview.After.DemoTimeoutMs, vm.ActiveDiffPreview.After.DemoModeEnum, vm.ActiveDiffPreview.After.DemoRevision));

            // CP09: CancelDiffPreview keeps draft; DEMO_EDIT_NO_OP rejected; CP13 PREVIEW_BINDING_CHANGED enforced
            vm.CancelDiffPreview();
            Assert.False(vm.IsDiffPreviewOpen);
            Assert.Equal(("SHIFT-B", "2400", "B"), (vm.RawDemoLabel, vm.RawDemoTimeoutMs, vm.RawDemoModeEnum));

            Assert.True(vm.DiscardOwnDraft());
            Assert.False(await vm.PreviewDiffAsync());
            Assert.Equal("DEMO_EDIT_NO_OP", vm.LastErrorCode);

            vm.RawDemoLabel = "SHIFT-B"; vm.RawDemoTimeoutMs = "2400"; vm.RawDemoModeEnum = "B";
            Assert.True(await vm.PreviewDiffAsync());
            client.MarkDisconnected();
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.False(vm.IsDiffPreviewOpen);
            Assert.Equal("PREVIEW_BINDING_CHANGED", vm.LastErrorCode);

            // CP18: Role loss immediately invalidates diff preview & hides private draft/diff
            Assert.True(await vm.PreviewDiffAsync(), $"Preview2:{vm.LastErrorCode}");
            Assert.True(vm.IsDiffPreviewOpen, "DiffOpen2");
            Assert.True(await shell.LockToOperatorAsync(), $"LockOp:{shell.LastAuthOrProfileError}"); Dispatcher.UIThread.RunJobs();
            Assert.True(vm.IsDemoEditorRestricted);
            Assert.False(vm.IsDiffPreviewOpen);
            Assert.Null(vm.ActiveDiffPreview);
            Assert.Equal(string.Empty, vm.RawDemoLabel);
            Assert.False(view.FindControl<Border>("Params_DemoEditorPanel")!.IsVisible);

            // Re-unlock Service -> CP11 stale telemetry check -> refresh -> CP19-CP22 Apply & Reboot VerifyReadback
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"), $"Unlock2:{shell.LastAuthOrProfileError}"); Dispatcher.UIThread.RunJobs();
            nowMs += 3_500;
            vm.RawDemoLabel = "SHIFT-B"; vm.RawDemoTimeoutMs = "2400"; vm.RawDemoModeEnum = "B";
            Assert.False(await vm.PreviewDiffAsync());
            Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, vm.LastErrorCode);

            // Re-handshake at fresh clock
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted, "ReHs1");
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"), $"Unlock3:{shell.LastAuthOrProfileError}"); Dispatcher.UIThread.RunJobs();
            vm.RawDemoLabel = "SHIFT-B"; vm.RawDemoTimeoutMs = "2400"; vm.RawDemoModeEnum = "B";
            Assert.True(await vm.PreviewDiffAsync(), $"Preview3:{vm.LastErrorCode}");
            Assert.True(await vm.ApplyDemoAsync(), $"Apply1:{vm.LastErrorCode}");

            // CP15, CP19, CP20, CP22: Stored != Runtime, Preimage captured, RestartRequired = true, BackupRecommended = true
            Assert.NotNull(vm.LastRecoveryPreimage);
            Assert.Equal(("DEMO", 1000, "A", 1L), (vm.LastRecoveryPreimage!.DemoLabel, vm.LastRecoveryPreimage.DemoTimeoutMs, vm.LastRecoveryPreimage.DemoModeEnum, vm.LastRecoveryPreimage.DemoRevision));
            Assert.Equal(("SHIFT-B", 2400, "B", 2L), (vm.StoredDemo.DemoLabel, vm.StoredDemo.DemoTimeoutMs, vm.StoredDemo.DemoModeEnum, vm.StoredDemo.DemoRevision));
            Assert.Equal(("DEMO", 1000, "A"), (vm.RuntimeDemo.DemoLabel, vm.RuntimeDemo.DemoTimeoutMs, vm.RuntimeDemo.DemoModeEnum));
            Assert.False(vm.IsStoredMatchingRuntime);
            Assert.True(vm.RestartRequired, "RestartReqAfterApply");
            Assert.True(vm.IsBackupRecommended, "BackupRecAfterApply");
            Assert.Equal("RESTART_REQUIRED", vm.DemoStage);

            // CP19: Navigating away to PB01 and back preserves Stored != Runtime separation
            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
            Assert.True(shell.NavigateTo("PARAMETERS-QUIT", new ParametersQuitViewModel(shell, "PARAMETERS"), pushReturnTicket: false));
            vm = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel);
            Assert.Equal(("SHIFT-B", 2400, "B", 2L), (vm.StoredDemo.DemoLabel, vm.StoredDemo.DemoTimeoutMs, vm.StoredDemo.DemoModeEnum, vm.StoredDemo.DemoRevision));
            Assert.Equal(("DEMO", 1000, "A"), (vm.RuntimeDemo.DemoLabel, vm.RuntimeDemo.DemoTimeoutMs, vm.RuntimeDemo.DemoModeEnum));
            Assert.False(vm.IsStoredMatchingRuntime);

            // CP21: Same-boot VerifyRuntimeReadback rejected with RESTART_REQUIRED_BEFORE_VERIFY
            Assert.False(await vm.VerifyRuntimeReadbackAsync());
            Assert.Equal("RESTART_REQUIRED_BEFORE_VERIFY", vm.LastErrorCode);

            // SimulateReboot -> Re-handshake -> Stored persisted, Runtime verified via VerifyRuntimeReadbackAsync, MachineReady == false
            server.SimulateReboot();
            nowMs += 500;
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted, "ReHs2");
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"), $"Unlock4:{shell.LastAuthOrProfileError}"); Dispatcher.UIThread.RunJobs();
            Assert.False(vm.IsStoredMatchingRuntime);
            Assert.True(await vm.VerifyRuntimeReadbackAsync(), $"VerifyReadback:{vm.LastErrorCode}");
            Assert.True(vm.IsStoredMatchingRuntime, "StoredMatchesRuntimeAfterVerify");
            Assert.Equal(("SHIFT-B", 2400, "B", 2L), (vm.RuntimeDemo.DemoLabel, vm.RuntimeDemo.DemoTimeoutMs, vm.RuntimeDemo.DemoModeEnum, vm.RuntimeDemo.DemoRevision));
            Assert.False(vm.RestartRequired);
            Assert.False(shell.LatestSnapshot!.MachineReady);
            Assert.Equal("VERIFIED_SIM", vm.DemoStage);

            // Non-restart edit (Mode B -> B) preserves MachineReady == true across VerifyRuntimeReadbackAsync
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", System.Text.Json.JsonSerializer.Serialize(MakePart(), ContractJson.DefaultOptions))).Receipt.Outcome);
            Assert.True(shell.LatestSnapshot!.MachineReady);
            vm.RawDemoLabel = "SHIFT-B2"; vm.RawDemoTimeoutMs = "2600"; vm.RawDemoModeEnum = "B";
            Assert.True(await vm.PreviewDiffAsync());
            Assert.False(vm.ActiveDiffPreview!.WillRequireRestart);
            Assert.True(await vm.ApplyDemoAsync());
            Assert.Equal("VERIFY_REQUIRED", vm.DemoStage);
            Assert.True(shell.LatestSnapshot.MachineReady);
            Assert.True(await vm.VerifyRuntimeReadbackAsync());
            Assert.True(shell.LatestSnapshot.MachineReady);

            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task QuitMode_EnforcesQt03ToQt16DirtyOwnerNavigationWithoutSaveAll_PrepareCancelConfirm_OwnershipReleaseWithoutStopOrWindowClose_AndReconnect_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 2_000;
            string pipe = $"pq-quit-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer($"PB-QT-{profile}", profile, pipeName: pipe, monoClockMs: () => nowMs);
            server.Start();
            await using var client = new LocalIpcClient($"hmi-qt-{profile}", pipeName: pipe, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

            var localizer = new HmiLocalizer();
            using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            var wp = WorkingPartState.FromDto(MakePart());
            long origRev = wp.InputRevision;
            shell.LoadWorkingPart(wp, "B-2");
            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));

            var window = new KioskShellWindow(shell);
            window.Show(); Dispatcher.UIThread.RunJobs();

            // Create dirty demo draft on PARAMETERS + dirty PART + Core dirty owner
            var pVm = new ParametersQuitViewModel(shell, "PARAMETERS");
            Assert.True(shell.NavigateTo("PARAMETERS-QUIT", pVm));
            pVm.RawDemoLabel = "UNSAVED-DEMO";
            using (var pb01Dirty = new Pb01NumericalViewModel(shell)) Assert.True(pb01Dirty.ToggleSkipCurrentBend());
            server.SetDirtyOwnersForTest("PB05_PUNCH", "PARAMETERS");
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);

            // Open NM03 Quit workspace
            var qVm = new ParametersQuitViewModel(shell, "QUIT");
            Assert.True(shell.NavigateTo("PARAMETERS-QUIT", qVm)); Dispatcher.UIThread.RunJobs();
            var view = Assert.IsType<ParametersQuitView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            // QT16: Only Quit workspace visible
            Assert.True(view.FindControl<Border>("Quit_WorkspacePanel")!.IsVisible);
            Assert.False(view.FindControl<Border>("Params_WorkspacePanel")!.IsVisible);

            // QT03: ActiveDirtyOwners contains Core + HMI-local dirty owners with PARAMETERS deduplicated into PARAMETERS_DEMO; PrepareQuit blocked
            Assert.True(qVm.IsOwnerRegistryKnown);
            Assert.Contains("PB05_PUNCH", qVm.ActiveDirtyOwners);
            Assert.Contains("PART", qVm.ActiveDirtyOwners);
            Assert.Single(qVm.ActiveDirtyOwners, o => o is "PARAMETERS" or "PARAMETERS_DEMO");
            Assert.Contains("PARAMETERS_DEMO", qVm.ActiveDirtyOwners);
            Assert.False(await qVm.PrepareQuitAsync());
            Assert.Equal("DIRTY_OWNER_BLOCKED", qVm.LastErrorCode);

            // QT04: NavigateToDirtyOwner navigates without SaveAll or auto-discard, preserving raw draft & part state
            Assert.True(qVm.NavigateToDirtyOwner("PARAMETERS_DEMO")); Dispatcher.UIThread.RunJobs();
            var restoredParams = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel);
            Assert.Equal(("PARAMETERS", "UNSAVED-DEMO", true), (restoredParams.EntryMode, restoredParams.RawDemoLabel, shell.IsPartDirty));
            Assert.True(restoredParams.DiscardOwnDraft());

            qVm = new ParametersQuitViewModel(shell, "QUIT");
            Assert.True(shell.NavigateTo("PARAMETERS-QUIT", qVm));
            Assert.True(qVm.NavigateToDirtyOwner("PART"));
            Assert.Equal(("PB01", true, "B-2"), (shell.CurrentScreenId, shell.IsPartDirty, shell.ActiveBendId));

            foreach (var (ownerId, expectedScreen) in new[] { ("PB05_PUNCH", "PB05"), ("PB06_DIE", "PB06"), ("PB07_MATERIAL", "PB07-CUSTOM"), ("PB11_PREFERENCES", "PB11-P1") })
            {
                qVm = new ParametersQuitViewModel(shell, "QUIT");
                Assert.True(shell.NavigateTo("PARAMETERS-QUIT", qVm));
                Assert.True(qVm.NavigateToDirtyOwner(ownerId));
                Assert.Equal(expectedScreen, shell.CurrentScreenId);
            }

            // Clear remaining dirty owners
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakePart()), "B-2", clearDirty: true);
            server.SetDirtyOwnersForTest();
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
            qVm = new ParametersQuitViewModel(shell, "QUIT");
            Assert.True(shell.NavigateTo("PARAMETERS-QUIT", qVm)); Dispatcher.UIThread.RunJobs();
            view = Assert.IsType<ParametersQuitView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.Empty(qVm.ActiveDirtyOwners);
            Assert.True(qVm.IsOwnerRegistryKnown);
            Assert.True(view.FindControl<TextBlock>("Quit_CleanOwnersText")!.IsVisible);

            // Disconnected state sets IsOwnerRegistryKnown == false and hides Quit_CleanOwnersText
            client.MarkDisconnected(); Dispatcher.UIThread.RunJobs();
            Assert.False(qVm.IsOwnerRegistryKnown);
            Assert.False(view.FindControl<TextBlock>("Quit_CleanOwnersText")!.IsVisible);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            Assert.True(qVm.IsOwnerRegistryKnown);
            Assert.True(view.FindControl<TextBlock>("Quit_CleanOwnersText")!.IsVisible);

            // QT13: PrepareQuit -> CancelQuit (Escape / CancelQuitAsync) keeps caller, part, ownership, and StopState == NONE
            foreach (string lang in new[] { "VI", "EN" })
            {
                localizer.SetLanguage(lang); Dispatcher.UIThread.RunJobs();
                Assert.True(await qVm.PrepareQuitAsync());
                Assert.Equal("PREPARING_QUIT", qVm.QuitStage);
                Assert.False(string.IsNullOrWhiteSpace(qVm.QuitTicketId));
                Assert.Equal("NONE", shell.StopState);

                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Dispatcher.UIThread.RunJobs();
            }
            Assert.True(await qVm.CancelQuitAsync());
            Assert.Equal("OPEN", qVm.QuitStage);
            Assert.False(qVm.IsOwnershipReleased);
            Assert.Equal("NONE", shell.StopState);

            // QT07-QT12, QT15: PrepareQuit -> ConfirmQuit -> CLOSED_SIM + lease released, NO Stop, window still open, part/bend/rev intact
            string oldLease = client.LeaseId!;
            Assert.True(await qVm.PrepareQuitAsync());
            Assert.True(await qVm.ConfirmQuitAsync()); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("CLOSED_SIM", true, false, "NONE"), (qVm.QuitStage, qVm.IsOwnershipReleased, qVm.IsOwnerRegistryKnown, shell.StopState));
            Assert.False(view.FindControl<TextBlock>("Quit_CleanOwnersText")!.IsVisible);
            Assert.True(window.IsVisible);
            Assert.Equal(("PART-PQ-01", "B-2", origRev), (shell.WorkingPart!.PartId, shell.ActiveBendId, shell.WorkingPart.InputRevision));

            // Subsequent command on old lease rejected with INVALID_OR_EXPIRED_LEASE
            var oldLeaseCmd = await client.SendCommandAsync("SetLanguage", "{\"languageCode\":\"EN\"}");
            Assert.Contains(IpcProtocolV1.InvalidLeaseCode, oldLeaseCmd.ValidationErrors);
            Assert.True(shell.IsCoreDisconnected);

            // ReconnectSessionAsync re-acquires new lease and resets QuitStage to OPEN
            Assert.True(await qVm.ReconnectSessionAsync());
            Assert.False(shell.IsCoreDisconnected);
            Assert.NotEqual(oldLease, client.LeaseId);
            Assert.Equal(("OPEN", false), (qVm.QuitStage, qVm.IsOwnershipReleased));

            window.Close();
        }
    }
}
