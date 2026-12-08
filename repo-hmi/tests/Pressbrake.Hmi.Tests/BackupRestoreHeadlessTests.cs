using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class BackupRestoreHeadlessTests
{
    private sealed record CanonDigest(string BackupId, string Name, string Comment, string CreatedUtc, string SchemaVersion, long SizeBytes, string PayloadSha256Hex);
    private sealed record EnvWire(string BackupId, string Name, string Comment, string CreatedUtc, string SchemaVersion, long SizeBytes, string PayloadSha256Hex, string Sha256Hex, BackupConfigPayloadRow Payload);

    private static PartProgramDto MakePartDto(string id = "PART-01", string name = "SysBracket") => new(
        id, name, 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 120.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    private static void Click(Control view, string name) => (view.FindControl<Button>(name) ?? throw new InvalidOperationException($"Missing button {name}")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void PressEsc(Window w) => w.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
    private static string ShaUtf8(string s) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static string BuildForeignMachineEnvelopeJson(string origJson, string foreignMachineId)
    {
        var orig = JsonSerializer.Deserialize<EnvWire>(origJson, ContractJson.DefaultOptions)!;
        var nextPayload = orig.Payload with { MachineDefinition = orig.Payload.MachineDefinition with { MachineId = foreignMachineId } };
        string payJson = JsonSerializer.Serialize(nextPayload, ContractJson.DefaultOptions), paySha = ShaUtf8(payJson);
        long payBytes = Encoding.UTF8.GetByteCount(payJson);
        string envSha = ShaUtf8(JsonSerializer.Serialize(new CanonDigest(orig.BackupId, orig.Name, orig.Comment, orig.CreatedUtc, orig.SchemaVersion, payBytes, paySha), ContractJson.DefaultOptions));
        return JsonSerializer.Serialize(new EnvWire(orig.BackupId, orig.Name, orig.Comment, orig.CreatedUtc, orig.SchemaVersion, payBytes, paySha, envSha, nextPayload), ContractJson.DefaultOptions);
    }

    private static async Task WaitIdleAsync(KioskShellViewModel shell, int timeoutMs = 3_000)
    {
        var sw = Stopwatch.StartNew();
        while (shell.IsIpcBusy) { if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("IPC busy timeout."); await Task.Yield(); Dispatcher.UIThread.RunJobs(); }
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task BackupRestore_EnforcesUiControls_NavReturn_RoleGates_FilterClear_NoOp_TamperShaAndBinding_RoleRevoke_PreimageProtection_ConfirmBuffers_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        foreach (string lang in new[] { "VI", "EN" })
        {
            long nowMs = 10_000; string runId = $"{profile}-{lang}-{Guid.NewGuid():N}";
            string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-bkp-ui", runId)).FullName;
            string persistPath = Path.Combine(runDir, "mock-state.json"), zonesDir = Directory.CreateDirectory(Path.Combine(runDir, "zones")).FullName;
            string pipe1 = $"bkp-u4b-{runId}-1", pipe2 = $"bkp-u4b-{runId}-2", activePipe = pipe1;

            await using var server1 = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipe1, monoClockMs: () => nowMs, persistenceFilePath: persistPath, zonesBaseDir: zonesDir);
            server1.Start();
            await using var client = new LocalIpcClient("hmi-u4b", pipeName: pipe1, monoClockMs: () => nowMs,
                customConnector: async ct => { var p = new NamedPipeClientStream(".", activePipe, PipeDirection.InOut, PipeOptions.Asynchronous); try { await p.ConnectAsync(ct); return p; } catch { await p.DisposeAsync(); throw; } });
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(MakePartDto(), ContractJson.DefaultOptions))).Receipt.Outcome);

            var localizer = new HmiLocalizer(); localizer.SetLanguage(lang);
            using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-01")), "B-2");
            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.Equal((1280, 800), (window.Bounds.Width, window.Bounds.Height));

            // 1) Navigate PB01 -> NAV-MENU -> MORE -> SERVICE -> BACKUP-RESTORE while part is dirty (BR01, BR04, BR26)
            var pb01 = Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel);
            Assert.True(pb01.EditThickness()); shell.Keypad.SetRawBuffer("3.20"); Assert.True(shell.Keypad.Confirm()); Assert.True(shell.IsPartDirty);

            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb01_SystemMenuBtn"); Dispatcher.UIThread.RunJobs();
            var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            Assert.True(nav.SelectItem("NM02")); Assert.True(nav.SelectItem("NM05")); Assert.True(nav.SelectItem("NM11")); Dispatcher.UIThread.RunJobs();
            Assert.Equal("BACKUP-RESTORE", shell.CurrentScreenId);

            var br = Assert.IsType<BackupRestoreViewModel>(shell.CurrentPageViewModel);
            var brView = Assert.IsType<BackupRestoreView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.Contains("PB_CONFIG_BACKUP_FIXTURE/1", brView.FindControl<TextBlock>("Backup_BoundaryBannerText")!.Text!);
            Assert.Contains("NO PARTS/TOOLS", brView.FindControl<TextBlock>("Backup_BoundaryBannerText")!.Text!);

            brView.FindControl<TextBox>("Backup_NameBox")!.Text = "DirtyAttempt"; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_CreateBtn"); await WaitIdleAsync(shell);
            Assert.Equal("DIRTY_OWNER_BLOCKED", br.LastErrorCode);

            // Return to PB01 preserving WorkingPart & ActiveBendId, save clean, then re-enter BACKUP-RESTORE
            Click(brView, "Backup_BackBtn"); Dispatcher.UIThread.RunJobs();
            nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("SERVICE", nav.CurrentTier);
            Assert.True(nav.BackOrClose()); Assert.True(nav.BackOrClose()); Assert.True(nav.BackOrClose()); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("PB01", "PART-01", "B-2", 320L), (shell.CurrentScreenId, shell.WorkingPart!.PartId, shell.ActiveBendId, shell.WorkingPart.ThicknessTicks));
            Assert.True(await Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).SavePartAsync()); Assert.False(shell.IsPartDirty);

            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb01_SystemMenuBtn"); Dispatcher.UIThread.RunJobs();
            nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            Assert.True(nav.SelectItem("NM02")); Assert.True(nav.SelectItem("NM05")); Assert.True(nav.SelectItem("NM11")); Dispatcher.UIThread.RunJobs();
            br = Assert.IsType<BackupRestoreViewModel>(shell.CurrentPageViewModel);
            brView = Assert.IsType<BackupRestoreView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            // 2) Operator role: read-only catalog allowed; Create/DryRun/Restore/Delete disabled & forbidden (BR05)
            Assert.True(await shell.LockToOperatorAsync()); Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.Null(br.LastErrorCode);
            Assert.False(brView.FindControl<Button>("Backup_CreateBtn")!.IsEnabled);
            Assert.False(brView.FindControl<Button>("Backup_DryRunBtn")!.IsEnabled);
            Assert.False(brView.FindControl<Button>("Backup_DeleteBtn")!.IsEnabled);
            Assert.False(await br.CreateBackupAsync()); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, br.LastErrorCode);

            // 3) Setup role: Create allowed; DryRun/Delete still locked (BR05, BR11)
            Assert.True(await shell.UnlockSetupAsync("2468")); Dispatcher.UIThread.RunJobs();
            Assert.True(brView.FindControl<Button>("Backup_CreateBtn")!.IsEnabled);
            Assert.False(brView.FindControl<Button>("Backup_DryRunBtn")!.IsEnabled);
            Assert.False(brView.FindControl<Button>("Backup_DeleteBtn")!.IsEnabled);

            brView.FindControl<TextBox>("Backup_NameBox")!.Text = "CON"; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_CreateBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("INVALID_BACKUP_NAME", "CON"), (br.LastErrorCode, brView.FindControl<TextBox>("Backup_NameBox")!.Text));

            brView.FindControl<TextBox>("Backup_NameBox")!.Text = "ShiftBaseline";
            brView.FindControl<TextBox>("Backup_CommentBox")!.Text = "Initial AUTO config"; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_CreateBtn"); await WaitIdleAsync(shell);
            Assert.Null(br.LastErrorCode);
            Assert.Equal("BKP-0001", br.LastBackupId);
            string localDir = server1.GetZoneDirectory(TransferZoneKind.Local);
            string bkp1Path = Path.Combine(localDir, "BKP-0001.pbcfg.json");
            Assert.True(File.Exists(bkp1Path));

            // Duplicate name rejected preserving buffer
            Click(brView, "Backup_CreateBtn"); await WaitIdleAsync(shell);
            Assert.Equal("DUPLICATE_BACKUP_NAME", br.LastErrorCode);

            // Second backup for filter & delete tests
            brView.FindControl<TextBox>("Backup_NameBox")!.Text = "DisposableCopy";
            brView.FindControl<TextBox>("Backup_CommentBox")!.Text = "Temp"; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_CreateBtn"); await WaitIdleAsync(shell);
            Assert.Equal("BKP-0002", br.LastBackupId);
            Assert.Equal(2, br.VisibleEntries.Count);

            // 4) Filter clears hidden selection without auto-selecting another item (BR10) + VI/EN preserves raw buffers (BR31)
            Click(brView, "Backup_SelectBtn_BKP_0001"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("BKP-0001", br.SelectedBackupId);
            brView.FindControl<TextBox>("Backup_FilterBox")!.Text = "Disposable"; Dispatcher.UIThread.RunJobs();
            Assert.Null(br.SelectedBackupId);
            Assert.Single(br.VisibleEntries, e => e.BackupId == "BKP-0002");

            brView.FindControl<TextBox>("Backup_MachineIdConfirmBox")!.Text = "RAW-MACH";
            brView.FindControl<TextBox>("Backup_DeleteConfirmBox")!.Text = "RAW-DEL"; Dispatcher.UIThread.RunJobs();
            string prevTitle = brView.FindControl<TextBlock>("Backup_PageTitleText")!.Text!;
            localizer.SetLanguage(lang == "VI" ? "EN" : "VI"); Dispatcher.UIThread.RunJobs();
            Assert.NotEqual(prevTitle, brView.FindControl<TextBlock>("Backup_PageTitleText")!.Text);
            Assert.Equal(("DisposableCopy", "Temp", "RAW-MACH", "RAW-DEL", "Disposable"),
                (br.BackupNameRaw, br.BackupCommentRaw, br.MachineIdConfirmRaw, br.DeleteNameConfirmRaw, br.FilterText));
            localizer.SetLanguage(lang); Dispatcher.UIThread.RunJobs();
            brView.FindControl<TextBox>("Backup_FilterBox")!.Text = string.Empty; Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, br.VisibleEntries.Count);

            // 5) Unlock Service: RESTORE_NO_OP when config unchanged, then SHA256_MISMATCH & MACHINE_BINDING_MISMATCH (BR07, BR08, BR13)
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_SelectBtn_BKP_0001"); Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_DryRunBtn"); await WaitIdleAsync(shell);
            Assert.Equal("RESTORE_NO_OP", br.LastErrorCode);

            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SetOperatingMode", "{\"mode\":\"SEMI\"}")).Receipt.Outcome);
            string origBkp1Json = File.ReadAllText(bkp1Path, Encoding.UTF8);

            File.WriteAllText(bkp1Path, origBkp1Json.Replace("Initial AUTO config", "Tampered!", StringComparison.Ordinal), Encoding.UTF8);
            Click(brView, "Backup_DryRunBtn"); await WaitIdleAsync(shell);
            Assert.Equal("SHA256_MISMATCH", br.LastErrorCode);

            File.WriteAllText(bkp1Path, BuildForeignMachineEnvelopeJson(origBkp1Json, "PB-FOREIGN-99"), Encoding.UTF8);
            Click(brView, "Backup_DryRunBtn"); await WaitIdleAsync(shell);
            Assert.Equal("MACHINE_BINDING_MISMATCH", br.LastErrorCode);

            File.WriteAllText(bkp1Path, origBkp1Json, Encoding.UTF8);

            // 6) DryRun diff + Shell guards + Service role revocation mid-preview (BR13, BR15, BR27)
            Click(brView, "Backup_DryRunBtn"); await WaitIdleAsync(shell);
            Assert.NotNull(br.DryRunPreview);
            Assert.Contains("Preferences.OperatingMode:SEMI->AUTO", br.DryRunPreview!.ChangedTokens);
            Assert.Contains("Preferences.OperatingMode:SEMI->AUTO", brView.FindControl<TextBlock>("Backup_DiffSummaryText")!.Text!);
            Assert.True(brView.FindControl<Button>("Backup_SavePreimageBtn")!.IsEnabled);
            Assert.False(brView.FindControl<Button>("Backup_ApplyRestoreBtn")!.IsEnabled);
            Assert.False(shell.OpenMessagesFromBanner());
            Assert.False(shell.ScreenCleaning.TryStart());
            Assert.False(await shell.SwitchMachineProfileAsync(profile == MachineProfileKind.SingleY ? "Y1Y2" : "Y"));

            Assert.True(await shell.LockToOperatorAsync()); Dispatcher.UIThread.RunJobs();
            Assert.Null(br.DryRunPreview); Assert.Null(br.ActiveTicket);
            Assert.False(brView.FindControl<Button>("Backup_SavePreimageBtn")!.IsEnabled);
            Assert.False(brView.FindControl<Button>("Backup_ApplyRestoreBtn")!.IsEnabled);
            Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, br.LastErrorCode);

            // 7) Re-unlock Service -> DryRun -> SavePreimage -> Escape cancels staging without deleting recovery copy -> Protected copy blocks Delete (BR12, BR16, BR17)
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_SelectBtn_BKP_0001"); Click(brView, "Backup_DryRunBtn"); await WaitIdleAsync(shell);
            Click(brView, "Backup_SavePreimageBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("PREPARED", "BKP-0003"), (br.RestoreStage, br.PreimageBackupId));
            Assert.True(brView.FindControl<Button>("Backup_ApplyRestoreBtn")!.IsEnabled);

            PressEsc(window); Dispatcher.UIThread.RunJobs();
            Assert.Equal("BACKUP-RESTORE", shell.CurrentScreenId);
            Assert.Null(br.DryRunPreview); Assert.Null(br.ActiveTicket);
            Assert.Contains(br.Entries, e => e.BackupId == "BKP-0003" && e.ProtectedCopy);

            Click(brView, "Backup_SelectBtn_BKP_0003");
            brView.FindControl<TextBox>("Backup_DeleteConfirmBox")!.Text = "Preimage_BKP-0001"; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_DeleteBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("PROTECTED_BACKUP_CANNOT_DELETE", "Preimage_BKP-0001"), (br.LastErrorCode, br.DeleteNameConfirmRaw));

            // Delete BKP-0002: wrong confirmation preserves raw buffer, exact name deletes (BR12)
            Click(brView, "Backup_SelectBtn_BKP_0002");
            brView.FindControl<TextBox>("Backup_DeleteConfirmBox")!.Text = "WrongConfirm"; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_DeleteBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("CONFIRMATION_MISMATCH", "WrongConfirm"), (br.LastErrorCode, brView.FindControl<TextBox>("Backup_DeleteConfirmBox")!.Text));

            brView.FindControl<TextBox>("Backup_DeleteConfirmBox")!.Text = "DisposableCopy"; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_DeleteBtn"); await WaitIdleAsync(shell);
            Assert.DoesNotContain(br.Entries, e => e.BackupId == "BKP-0002");

            // 8) Full Restore -> Confirmation checks -> PENDING_RESTART -> Reboot activation -> VERIFY_REQUIRED -> PostVerify -> VERIFIED_SIM (BR14, BR18-BR25)
            Click(brView, "Backup_SelectBtn_BKP_0001"); Click(brView, "Backup_DryRunBtn"); await WaitIdleAsync(shell);
            Click(brView, "Backup_SavePreimageBtn"); await WaitIdleAsync(shell);
            Assert.Equal("PREPARED", br.RestoreStage);

            brView.FindControl<TextBox>("Backup_MachineIdConfirmBox")!.Text = "WRONG-MACHINE";
            brView.FindControl<CheckBox>("Backup_ScopeAckCheck")!.IsChecked = true; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_ApplyRestoreBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("CONFIRMATION_MISMATCH", "WRONG-MACHINE"), (br.LastErrorCode, brView.FindControl<TextBox>("Backup_MachineIdConfirmBox")!.Text));

            brView.FindControl<TextBox>("Backup_MachineIdConfirmBox")!.Text = "PB-MOCK-01";
            brView.FindControl<CheckBox>("Backup_ScopeAckCheck")!.IsChecked = false; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_ApplyRestoreBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("SCOPE_ACK_REQUIRED", "PB-MOCK-01"), (br.LastErrorCode, br.MachineIdConfirmRaw));

            brView.FindControl<CheckBox>("Backup_ScopeAckCheck")!.IsChecked = true; Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_ApplyRestoreBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("PENDING_RESTART", true, "SEMI", false), (br.RestoreStage, br.RestartRequired, shell.LatestSnapshot!.OperatingMode, shell.LatestSnapshot.MachineReady));
            Assert.Contains("PENDING_RESTART / UNVERIFIED", brView.FindControl<TextBlock>("Backup_StageQualityText")!.Text!);
            Assert.All(shell.LatestSnapshot.Parts, p => Assert.True(p.ValidationRequired));

            Click(brView, "Backup_PostVerifyBtn"); await WaitIdleAsync(shell);
            Assert.Equal("RESTART_REQUIRED_BEFORE_VERIFY", br.LastErrorCode);

            // Simulate reboot to server2 on new BootId -> activates AUTO mode, enters VERIFY_REQUIRED, keeps MachineReady == false
            await server1.DisposeAsync();
            activePipe = pipe2;
            await using var server2 = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipe2, monoClockMs: () => nowMs, persistenceFilePath: persistPath, zonesBaseDir: zonesDir);
            server2.Start();
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            Click(brView, "Backup_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("VERIFY_REQUIRED", false, "AUTO", false), (br.RestoreStage, br.RestartRequired, shell.LatestSnapshot!.OperatingMode, shell.LatestSnapshot.MachineReady));

            Click(brView, "Backup_PostVerifyBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("VERIFIED_SIM", false, false), (br.RestoreStage, br.RestartRequired, shell.LatestSnapshot!.MachineReady));
            Assert.All(shell.LatestSnapshot.Parts, p => Assert.True(p.ValidationRequired));

            // Back via MenuBtn returns cleanly to PB01 keeping WorkingPart & ActiveBendId (BR26)
            Click(brView, "Backup_MenuBtn"); Dispatcher.UIThread.RunJobs();
            var navEnd = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("SERVICE", navEnd.CurrentTier);
            Assert.True(navEnd.BackOrClose()); Assert.True(navEnd.BackOrClose()); Assert.True(navEnd.BackOrClose()); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("PB01", "PART-01", "B-2"), (shell.CurrentScreenId, shell.WorkingPart!.PartId, shell.ActiveBendId));
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task BackupRestore_InFlightRefreshEscape_And_UnknownReconciliation_And_RollbackLifecycle_KeepPipeHealthy()
    {
        long nowMs = 8_000; string runId = Guid.NewGuid().ToString("N");
        string pipe = $"bkp-race-{runId}";
        await using var server = new MockIpcServer("PB-MOCK-RACE", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-bkp-race", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
        Assert.True(shell.NavigateTo("BACKUP-RESTORE")); Dispatcher.UIThread.RunJobs();
        var br = Assert.IsType<BackupRestoreViewModel>(shell.CurrentPageViewModel);

        // 0) In-flight RefreshAsync interrupted by Escape back-navigation keeps IPC healthy without PendingUnknownTokens
        Task<bool> inFlightRead = br.RefreshAsync();
        PressEsc(window); Dispatcher.UIThread.RunJobs();
        _ = await inFlightRead; await WaitIdleAsync(shell);
        Assert.False(shell.IsCoreDisconnected); Assert.Empty(client.PendingUnknownTokens);
        if (shell.CurrentScreenId != "BACKUP-RESTORE") { Assert.True(shell.NavigateTo("BACKUP-RESTORE")); Dispatcher.UIThread.RunJobs(); br = Assert.IsType<BackupRestoreViewModel>(shell.CurrentPageViewModel); }

        // 1) UNKNOWN outcome locks mutations until reconciled (BR20-BR21)
        br.BackupNameRaw = "UnkBackup";
        server.SimulateUnknownNextCommand = true;
        Assert.False(await br.CreateBackupAsync());
        Assert.Equal(("UNKNOWN", "OPERATION_OUTCOME_UNKNOWN", true), (br.UiPhase, br.LastErrorCode, shell.HasPendingUnknown));
        Assert.False(await br.CreateBackupAsync());
        Assert.Equal("PENDING_UNKNOWN_OPERATION", br.LastErrorCode);
        foreach (string tok in client.PendingUnknownTokens.ToArray()) _ = await client.InspectOperationAsync(tok);
        Assert.False(shell.HasPendingUnknown);

        // 2) Create -> change language -> DryRun -> SavePreimage -> ApplyRestore -> Rollback (BR22)
        br.BackupNameRaw = "BeforeLang";
        Assert.True(await br.CreateBackupAsync());
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SetLanguage", "{\"languageCode\":\"EN\"}")).Receipt.Outcome);
        Assert.True(br.SelectBackup("BKP-0001"));
        Assert.True(await br.DryRunAsync());
        Assert.True(await br.SavePreimageAsync());
        string preId = br.PreimageBackupId!;
        br.MachineIdConfirmRaw = "PB-MOCK-RACE"; br.ScopeAckChecked = true;
        Assert.True(await br.ApplyRestoreAsync());
        Assert.Equal(("PENDING_RESTART", "BKP-0001"), (br.RestoreStage, br.ActiveRestoredBackupId));

        Assert.True(await br.RollbackAsync());
        Assert.Equal(("PENDING_RESTART", true, preId), (br.RestoreStage, br.RestartRequired, br.ActiveRestoredBackupId));

        PressEsc(window); Dispatcher.UIThread.RunJobs();
        Assert.Equal("PB01", shell.CurrentScreenId);
        Assert.False(shell.IsCoreDisconnected);
        window.Close();
    }
}
