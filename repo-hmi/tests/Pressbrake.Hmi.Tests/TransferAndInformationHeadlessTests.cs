using System.Diagnostics;
using System.IO.Pipes;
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

public sealed class TransferAndInformationHeadlessTests
{
    private const string ClosedRectDxf = "0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n0\nLWPOLYLINE\n90\n4\n70\n1\n10\n0\n20\n0\n10\n20\n20\n0\n10\n20\n20\n100\n10\n0\n20\n100\n0\nENDSEC\n0\nEOF\n";
    private const string OpenLineDxf = "0\nSECTION\n2\nENTITIES\n0\nLINE\n10\n0\n20\n0\n11\n10\n21\n0\n0\nENDSEC\n0\nEOF\n";

    private static PartProgramDto MakePartDto(string id = "PART-01", string name = "SysBracket") => new(
        id, name, 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 120.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    private static void Click(Control view, string name) => (view.FindControl<Button>(name) ?? throw new InvalidOperationException($"Missing button {name}")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void PressEsc(Window w) => w.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });

    private static async Task WaitIdleAsync(KioskShellViewModel shell, int timeoutMs = 3_000)
    {
        var sw = Stopwatch.StartNew();
        while (shell.IsIpcBusy) { if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("IPC busy timeout."); await Task.Yield(); Dispatcher.UIThread.RunJobs(); }
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task Transfer_And_Information_EnforceUiControls_Pb05Pb06Entry_Escape_Zones_Consent_Sha256_Conflicts_OperatorImport_ClosedDxf_AndAllInfoFields_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        foreach (string lang in new[] { "VI", "EN" })
        {
            long nowMs = 10_000; string pipe = $"svc-u4a-{profile}-{lang}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipe, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-u4a", pipeName: pipe, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(MakePartDto(), ContractJson.DefaultOptions))).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePunch", JsonSerializer.Serialize(new PunchDto("PUNCH-FREE", "FreePunch", 1, 110.0, 1.2, 86.0, 40.0, true, "DEMO"), ContractJson.DefaultOptions))).Receipt.Outcome);

            var localizer = new HmiLocalizer(); localizer.SetLanguage(lang);
            using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-01")), "B-2");
            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.Equal((1280, 800), (window.Bounds.Width, window.Bounds.Height));

            // Entry from PB05 (dirty blocked -> save -> enter -> Menu back) AND PB06 (enter -> Escape back)
            var pb01 = Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel);
            Assert.True(pb01.EditThickness()); shell.Keypad.SetRawBuffer("3.50"); Assert.True(shell.Keypad.Confirm()); Assert.True(shell.IsPartDirty);
            Assert.True(pb01.OpenPunches()); Dispatcher.UIThread.RunJobs();
            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb05_PkgTransferBtn");
            Assert.Equal("DIRTY_OWNER_BLOCKED", Assert.IsType<Pb05PunchesViewModel>(shell.CurrentPageViewModel).LastErrorCode);
            Assert.True(Assert.IsType<Pb05PunchesViewModel>(shell.CurrentPageViewModel).NavigateBack());
            Assert.True(await Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).SavePartAsync()); Assert.False(shell.IsPartDirty);

            Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenPunches()); Dispatcher.UIThread.RunJobs();
            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb05_PkgTransferBtn"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("TRANSFER", shell.CurrentScreenId);
            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Transfer_MenuBtn"); Dispatcher.UIThread.RunJobs();
            Assert.True(Assert.IsType<Pb05PunchesViewModel>(shell.CurrentPageViewModel).NavigateBack()); Dispatcher.UIThread.RunJobs();

            Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenDies()); Dispatcher.UIThread.RunJobs();
            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb06_PkgTransferBtn"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("TRANSFER", shell.CurrentScreenId);
            PressEsc(window); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB06", shell.CurrentScreenId);
            Assert.True(Assert.IsType<Pb06DiesViewModel>(shell.CurrentPageViewModel).NavigateBack()); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB01", shell.CurrentScreenId);

            // Enter TRANSFER via NavMenu NM02 -> NM06
            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb01_SystemMenuBtn"); Dispatcher.UIThread.RunJobs();
            var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.True(nav.SelectItem("NM02")); Assert.True(nav.SelectItem("NM06")); Dispatcher.UIThread.RunJobs();
            var tr = Assert.IsType<TransferViewModel>(shell.CurrentPageViewModel); var trView = Assert.IsType<TransferView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            // Restricted groups & SMB role gating + role drop clearing SMB state
            foreach (string rb in new[] { "Transfer_RestrictedParamsBtn", "Transfer_RestrictedBtn_backups", "Transfer_RestrictedBtn_logs", "Transfer_RestrictedBtn_traces", "Transfer_RestrictedBtn_offline_full" })
            {
                Click(trView, rb); Assert.Equal("RESTRICTED_GROUP_FORBIDDEN", tr.LastErrorCode);
            }
            Assert.True(await shell.LockToOperatorAsync()); Click(trView, "Transfer_ZoneSmbBtn");
            Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, tr.LastErrorCode); Assert.Equal(TransferZoneKind.Local, tr.SelectedZone);
            Assert.True(await shell.UnlockSetupAsync("2468")); Click(trView, "Transfer_ZoneSmbBtn"); Dispatcher.UIThread.RunJobs();
            Assert.Equal(TransferZoneKind.SmbLan2, tr.SelectedZone); Assert.DoesNotContain(":", trView.FindControl<TextBlock>("Transfer_ZoneLabelText")!.Text!);
            Assert.True(await shell.LockToOperatorAsync()); Dispatcher.UIThread.RunJobs();
            Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, tr.LastErrorCode); Assert.Empty(tr.ZoneFiles);
            Assert.True(await shell.UnlockSetupAsync("2468")); Click(trView, "Transfer_ZoneLocalBtn"); Dispatcher.UIThread.RunJobs();

            // UI checkbox Export selection + DOS reserved check + .pbpart.json exact suffix + Escape from STAGING
            trView.FindControl<CheckBox>("Transfer_ExpCheck_PART_PART_01")!.IsChecked = true; Dispatcher.UIThread.RunJobs();
            Assert.Contains("PART_PART-01", tr.SelectedExportKeys);
            trView.FindControl<TextBox>("Transfer_PackageNameBox")!.Text = "CON"; Click(trView, "Transfer_StageBtn"); Assert.Equal("INVALID_PACKAGE_NAME", tr.LastErrorCode);
            trView.FindControl<TextBox>("Transfer_PackageNameBox")!.Text = "PkgPart01.pbpart.json"; trView.FindControl<TextBox>("Transfer_CommentBox")!.Text = "Shift A"; Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_StageBtn"); Assert.Equal("MISSING_DEPENDENCY_CONSENT", tr.LastErrorCode);
            trView.FindControl<CheckBox>("Transfer_DepConsentCheck")!.IsChecked = true; Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_StageBtn"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("STAGING", tr.Phase); Assert.True(trView.FindControl<Border>("Transfer_StagingModal")!.IsVisible);
            Assert.Contains("Consent:True", trView.FindControl<TextBlock>("Transfer_StagingDetailText")!.Text!);
            localizer.SetLanguage(lang == "VI" ? "EN" : "VI"); Dispatcher.UIThread.RunJobs(); localizer.SetLanguage(lang); Dispatcher.UIThread.RunJobs();
            Assert.False(shell.OpenMessagesFromBanner()); Assert.False(shell.ScreenCleaning.TryStart()); Assert.False(await shell.SwitchMachineProfileAsync("Y"));
            PressEsc(window); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("TRANSFER", "IDLE", "PkgPart01.pbpart.json", "Shift A"), (shell.CurrentScreenId, tr.Phase, tr.PackageNameRaw, tr.CommentRaw));

            Click(trView, "Transfer_StageBtn"); Click(trView, "Transfer_StageConfirmBtn"); await WaitIdleAsync(shell);
            Assert.NotNull(tr.LastExportManifest); Assert.Contains(tr.LastExportManifest!.Sha256Hex, trView.FindControl<TextBlock>("Transfer_Sha256BadgeText")!.Text!);
            string localDir = server.GetZoneDirectory(TransferZoneKind.Local);
            Assert.True(File.Exists(Path.Combine(localDir, "PkgPart01.pbpart.json")));
            Assert.False(File.Exists(Path.Combine(localDir, "PkgPart01.pbpart.json.pbpart.json")));

            // Bare stem export -> .pblib.json
            Click(trView, "Transfer_DirExportBtn"); Dispatcher.UIThread.RunJobs();
            trView.FindControl<CheckBox>("Transfer_ExpCheck_PUNCH_PUNCH_FREE")!.IsChecked = true;
            trView.FindControl<CheckBox>("Transfer_ExpCheck_PUNCH_PUNCH_STD_86")!.IsChecked = true;
            trView.FindControl<TextBox>("Transfer_PackageNameBox")!.Text = "PkgTools"; Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_StageBtn"); Click(trView, "Transfer_StageConfirmBtn"); await WaitIdleAsync(shell);
            Assert.True(File.Exists(Path.Combine(localDir, "PkgTools.pblib.json")));

            // Seed tampered / restricted / closed & open DXF fixtures
            File.WriteAllText(Path.Combine(localDir, "restricted.pbcfg.json"), "{\"purpose\":\"parameters\"}", Encoding.UTF8);
            File.WriteAllText(Path.Combine(localDir, "Tampered.pbpart.json"), File.ReadAllText(Path.Combine(localDir, "PkgPart01.pbpart.json"), Encoding.UTF8).Replace("SysBracket", "Tampered!!", StringComparison.Ordinal), Encoding.UTF8);
            File.WriteAllText(Path.Combine(localDir, "OpenLine.dxf"), OpenLineDxf, Encoding.UTF8);
            File.WriteAllText(Path.Combine(localDir, "ProfileTool.dxf"), ClosedRectDxf, Encoding.UTF8);

            // Switch direction clears SelectedFileName; UI file buttons & Inspect
            Click(trView, "Transfer_DirImportBtn"); Dispatcher.UIThread.RunJobs();
            Assert.Null(tr.SelectedFileName); Assert.Empty(tr.SelectedExportKeys);
            Click(trView, "Transfer_RefreshZoneBtn"); await WaitIdleAsync(shell);
            Click(trView, "Transfer_FileBtn_restricted_pbcfg_json"); Click(trView, "Transfer_InspectBtn"); await WaitIdleAsync(shell);
            Assert.Equal("RESTRICTED_GROUP_FORBIDDEN", tr.LastErrorCode);
            Click(trView, "Transfer_FileBtn_Tampered_pbpart_json"); Click(trView, "Transfer_InspectBtn"); await WaitIdleAsync(shell);
            Assert.Equal("SHA256_MISMATCH", tr.LastErrorCode);

            Click(trView, "Transfer_FileBtn_PkgPart01_pbpart_json"); Click(trView, "Transfer_InspectBtn"); await WaitIdleAsync(shell);
            Assert.Equal("[Shift A]", trView.FindControl<TextBlock>("Transfer_InspectedCommentText")!.Text);
            Assert.Null(tr.InspectedItems.Single(i => i.Kind == "punch").Profile);
            // Exact local match allows unchecking & rechecking dependency
            trView.FindControl<CheckBox>("Transfer_ImpCheck_PUNCH_PUNCH_STD_86")!.IsChecked = false; Dispatcher.UIThread.RunJobs();
            Assert.DoesNotContain("PUNCH_PUNCH-STD-86", tr.SelectedImportKeys);
            trView.FindControl<CheckBox>("Transfer_ImpCheck_PUNCH_PUNCH_STD_86")!.IsChecked = true; Dispatcher.UIThread.RunJobs();
            Assert.Contains("PUNCH_PUNCH-STD-86", tr.SelectedImportKeys);

            // UI Rename raw text preserved across Rename -> Skip -> Rename + active overwrite block
            Click(trView, "Transfer_StageBtn"); Assert.Equal("CONFLICT_UNRESOLVED", tr.LastErrorCode);
            Click(trView, "Transfer_ActRename_PART_PART_01"); Dispatcher.UIThread.RunJobs();
            trView.FindControl<TextBox>("Transfer_RenameBox_PART_PART_01")!.Text = "SysBracket_Copy"; Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_ActSkip_PART_PART_01"); Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_ActRename_PART_PART_01"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("SysBracket_Copy", trView.FindControl<TextBox>("Transfer_RenameBox_PART_PART_01")!.Text);

            Click(trView, "Transfer_ActOverwrite_PART_PART_01");
            Click(trView, "Transfer_ActRename_PUNCH_PUNCH_STD_86"); trView.FindControl<TextBox>("Transfer_RenameBox_PUNCH_PUNCH_STD_86")!.Text = "StdPunch_Imp";
            Click(trView, "Transfer_ActRename_DIE_DIE_V24_88"); trView.FindControl<TextBox>("Transfer_RenameBox_DIE_DIE_V24_88")!.Text = "StdDie_Imp";
            Click(trView, "Transfer_ActRename_MATERIAL_MAT_S235_3MM"); trView.FindControl<TextBox>("Transfer_RenameBox_MATERIAL_MAT_S235_3MM")!.Text = "S235_Imp";
            Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_StageBtn"); Assert.Equal("TARGET_IN_USE_OR_REFERENCED", tr.LastErrorCode);

            Click(trView, "Transfer_ActRename_PART_PART_01"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("SysBracket_Copy", trView.FindControl<TextBox>("Transfer_RenameBox_PART_PART_01")!.Text);
            Click(trView, "Transfer_StageBtn"); Click(trView, "Transfer_StageConfirmBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("PART-01", "B-2"), (shell.WorkingPart!.PartId, shell.ActiveBendId));
            var impPart = Assert.Single(shell.LatestSnapshot!.Parts, p => p.Name == "SysBracket_Copy");
            Assert.True(impPart.ValidationRequired); Assert.NotEqual(impPart.PartId, shell.LatestSnapshot.ActivePartId);
            Assert.False(shell.LatestSnapshot.Punches.Single(p => p.Name == "StdPunch_Imp").GeometryUsable);
            Assert.Contains("-> PART-IMP-", trView.FindControl<TextBlock>("Transfer_ReceiptsText")!.Text!);

            // Operator program-only import (selectedKeys has only PART_PART-01, exact local dep match)
            Assert.True(await shell.LockToOperatorAsync());
            Click(trView, "Transfer_FileBtn_PkgPart01_pbpart_json"); Click(trView, "Transfer_InspectBtn"); await WaitIdleAsync(shell);
            Assert.Equal(["PART_PART-01"], tr.SelectedImportKeys);
            Click(trView, "Transfer_ActRename_PART_PART_01"); Dispatcher.UIThread.RunJobs();
            trView.FindControl<TextBox>("Transfer_RenameBox_PART_PART_01")!.Text = "OpBracket"; Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_StageBtn"); Click(trView, "Transfer_StageConfirmBtn"); await WaitIdleAsync(shell);
            Assert.Contains(shell.LatestSnapshot.Parts, p => p.Name == "OpBracket");

            // Setup Skip + Overwrite receipts (SKIPPED has LocalId == null -> "—")
            Assert.True(await shell.UnlockSetupAsync("2468"));
            Click(trView, "Transfer_FileBtn_PkgTools_pblib_json"); Click(trView, "Transfer_InspectBtn"); await WaitIdleAsync(shell);
            Click(trView, "Transfer_ActSkip_PUNCH_PUNCH_STD_86"); Click(trView, "Transfer_ActOverwrite_PUNCH_PUNCH_FREE"); Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_StageBtn"); Click(trView, "Transfer_StageConfirmBtn"); await WaitIdleAsync(shell);
            Assert.Contains(tr.LastReceipts, r => r.SourceKey == "PUNCH_PUNCH-STD-86" && r.LocalId is null && r.Action == "SKIPPED");
            Assert.Contains("PUNCH_PUNCH-STD-86 -> — (SKIPPED)", trView.FindControl<TextBlock>("Transfer_ReceiptsText")!.Text!);

            // Snapshot mismatch & non-name exact dep enforcement when PUNCH-STD-86 revision advances
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePunch", JsonSerializer.Serialize(new PunchDto("PUNCH-STD-86", "Standard Punch 86 DEMO", 2, 121.0, 1.0, 86.0, 50.0, true, "DEMO"), ContractJson.DefaultOptions))).Receipt.Outcome);
            Click(trView, "Transfer_DirExportBtn"); Dispatcher.UIThread.RunJobs();
            trView.FindControl<CheckBox>("Transfer_ExpCheck_PART_PART_01")!.IsChecked = true;
            trView.FindControl<CheckBox>("Transfer_DepConsentCheck")!.IsChecked = true;
            trView.FindControl<TextBox>("Transfer_PackageNameBox")!.Text = "DriftExport"; Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_StageBtn"); Click(trView, "Transfer_StageConfirmBtn"); await WaitIdleAsync(shell);
            Assert.Equal("DEPENDENCY_SNAPSHOT_MISMATCH", tr.LastErrorCode);

            Click(trView, "Transfer_DirImportBtn"); Click(trView, "Transfer_RefreshZoneBtn"); await WaitIdleAsync(shell);
            Click(trView, "Transfer_FileBtn_PkgPart01_pbpart_json"); Click(trView, "Transfer_InspectBtn"); await WaitIdleAsync(shell);
            Assert.False(tr.IsExactLocalMatch("PUNCH_PUNCH-STD-86"));
            Assert.False(tr.ToggleImportKey("PUNCH_PUNCH-STD-86")); Assert.Equal("MISSING_PART_DEPENDENCY", tr.LastErrorCode);

            // Closed vs Open DXF & UI Radius/Angle boxes
            Click(trView, "Transfer_FileBtn_OpenLine_dxf");
            trView.FindControl<TextBox>("Transfer_DxfIdBox")!.Text = $"DXF-BAD-{lang}"; trView.FindControl<TextBox>("Transfer_DxfNameBox")!.Text = $"BadDxf_{lang}"; Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_DxfImportBtn"); await WaitIdleAsync(shell);
            Assert.Equal("DXF_OPEN_CONTOUR", tr.LastErrorCode);

            Click(trView, "Transfer_FileBtn_ProfileTool_dxf");
            trView.FindControl<TextBox>("Transfer_DxfIdBox")!.Text = $"DXF-P-{lang}"; trView.FindControl<TextBox>("Transfer_DxfNameBox")!.Text = $"DxfPunch_{lang}";
            trView.FindControl<TextBox>("Transfer_DxfRadiusBox")!.Text = "1.5"; trView.FindControl<TextBox>("Transfer_DxfAngleBox")!.Text = "85.0"; Dispatcher.UIThread.RunJobs();
            Click(trView, "Transfer_DxfImportBtn"); await WaitIdleAsync(shell);
            var dxfTool = Assert.Single(shell.LatestSnapshot!.Punches, p => p.PunchId == $"DXF-P-{lang}");
            Assert.Equal((100.0, 1.5, 85.0, false, "DXF_IMPORT_UNVERIFIED"), (dxfTool.HeightMm, dxfTool.RadiusMm, dxfTool.AngleDeg, dxfTool.GeometryUsable, dxfTool.Provenance));

            // UNKNOWN outcome during export + recovery after InspectOperationAsync
            Click(trView, "Transfer_DirExportBtn"); Dispatcher.UIThread.RunJobs();
            trView.FindControl<CheckBox>("Transfer_ExpCheck_PUNCH_PUNCH_FREE")!.IsChecked = true;
            trView.FindControl<TextBox>("Transfer_PackageNameBox")!.Text = "PkgAfterUnk"; Dispatcher.UIThread.RunJobs();
            server.SimulateUnknownNextCommand = true;
            Click(trView, "Transfer_StageBtn"); Click(trView, "Transfer_StageConfirmBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("UNKNOWN", true), (tr.Phase, shell.HasPendingUnknown));
            Assert.False(tr.BeginStageExport()); Assert.Equal("PENDING_UNKNOWN_OPERATION", tr.LastErrorCode);
            foreach (string unkTok in client.PendingUnknownTokens.ToArray()) _ = await client.InspectOperationAsync(unkTok);
            Assert.False(shell.HasPendingUnknown);
            Assert.True(tr.BeginStageExport()); tr.CancelStaging();

            // Navigate to INFORMATION and exercise all 20 fields + detail buttons + Escape + MenuBtn
            Click(trView, "Transfer_BackBtn"); Dispatcher.UIThread.RunJobs();
            nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("MORE", nav.CurrentTier); Assert.True(nav.SelectItem("NM05")); Assert.True(nav.SelectItem("NM08")); Dispatcher.UIThread.RunJobs();
            var info = Assert.IsType<InformationViewModel>(shell.CurrentPageViewModel); var infoView = Assert.IsType<InformationView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.Equal(19, infoView.FindControl<StackPanel>("Information_FieldsPanel")!.Children.Count);
            Assert.False(infoView.FindControl<Border>("Info_DataAliasRow")!.IsVisible);

            Click(infoView, "Info_RefreshBtn"); await WaitIdleAsync(shell);
            string expAxes = profile == MachineProfileKind.SingleY ? "Y·X" : "Y1·Y2·X";
            Assert.Equal((1L, "CURRENT", expAxes, expAxes, "OK"), (info.ReadGeneration, info.GetField("application")!.Quality, info.GetField("axesDeclared")!.Value, info.GetField("axesReported")!.Value, info.GetField("axesReported")!.Reason));
            Assert.Equal(("SIM_ONLY", "ESTIMATED_ADVISORY", "SIM_2D_COLLISION_ADVISORY", "NO_SCHEMA", "false", "UNAVAILABLE"),
                (info.GetField("capMode")!.Value, info.GetField("capForce")!.Value, info.GetField("capCollision")!.Value, info.GetField("capParams")!.Value, info.GetField("cap3d")!.Value, info.GetField("diskProtection")!.Quality));

            Click(infoView, "Info_DetailBtn_capMode"); Dispatcher.UIThread.RunJobs();
            Assert.True(info.IsDetailOpen); Assert.Contains("SIM_ONLY", infoView.FindControl<TextBlock>("Info_DetailBodyText")!.Text!);
            PressEsc(window); Dispatcher.UIThread.RunJobs(); Assert.False(info.IsDetailOpen); Assert.Equal("INFORMATION", shell.CurrentScreenId);

            nowMs += 1_500; Assert.True(await client.SendHeartbeatTickAsync(nowMs)); infoView.Refresh();
            Assert.Equal(("STALE", "CURRENT"), (info.GetField("controllerMode")!.Quality, info.GetField("application")!.Quality));
            for (int t = 0; t < 5; t++) { nowMs += 2_000; Assert.True(await client.SendHeartbeatTickAsync(nowMs)); }
            infoView.Refresh(); Assert.Equal("STALE", info.GetField("application")!.Quality);

            client.MarkDisconnected(); Dispatcher.UIThread.RunJobs();
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted); Dispatcher.UIThread.RunJobs();
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            Assert.Equal("UNKNOWN", info.GetField("application")!.Quality);
            Click(infoView, "Info_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.True(infoView.FindControl<Border>("Info_DataAliasRow")!.IsVisible);
            Click(infoView, "Info_DataAliasDetailBtn"); Dispatcher.UIThread.RunJobs(); Assert.True(info.IsDetailOpen);
            Assert.True(await shell.LockToOperatorAsync()); Dispatcher.UIThread.RunJobs();
            Assert.False(info.IsDetailOpen); Assert.False(infoView.FindControl<Border>("Info_DataAliasRow")!.IsVisible);

            Click(infoView, "Info_MenuBtn"); Dispatcher.UIThread.RunJobs();
            var navBack = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("SERVICE", navBack.CurrentTier);
            Assert.True(navBack.BackOrClose()); Assert.True(navBack.BackOrClose()); Assert.True(navBack.BackOrClose()); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("PB01", "PART-01", "B-2"), (shell.CurrentScreenId, shell.WorkingPart.PartId, shell.ActiveBendId));
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Information_InFlightRefresh_SurvivesBackNavigation_RoleExpiryToOperator_NullTelemetry_AndAxisMismatch_WithoutDisconnectingIpc()
    {
        long nowMs = 5_000; string pipe = $"info-race-{Guid.NewGuid():N}";
        TaskCompletionSource? gate = null; TelemetryFrame? customTelemetry = null; bool overrideTelemetry = false;
        using var cts = new CancellationTokenSource();
        var serverLoop = Task.Run(async () =>
        {
            long seq = 1, rev = 1; var role = UserRole.Service;
            while (!cts.IsCancellationRequested)
            {
                await using var srv = new NamedPipeServerStream(pipe, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                try { await srv.WaitForConnectionAsync(cts.Token); } catch { break; }
                while (!cts.IsCancellationRequested)
                {
                    IpcFrameEnvelope? f; try { f = await MockIpcServer.ReadFrameAsync(srv, cts.Token); } catch { break; }
                    if (f is null) break;
                    string Snap() => JsonSerializer.Serialize(new FullStateSnapshotDto("PB-RACE-01", rev, "boot-r1", new("PB-RACE-01", MachineProfileKind.SingleY, 1, 6.0, 1000.0, ["Y1", "X"], 100.0, 0.0, -1, null, null, null), new("s1", role, false, null, role == UserRole.Service), "VI", "AUTO", false, null, [], [], [], [], [], null, overrideTelemetry ? customTelemetry : new(1, 1, nowMs, nowMs, "VALID_SIM", "Idle", true, [new("Y1", 100, 100, "VALID_SIM"), new("X", 50, 50, "VALID_SIM")]), new(0, 0, 0, 0, 0, 0, false), new("NO_SCHEMA", "DEMO", 1000, "A", false, "OPEN", [])), ContractJson.DefaultOptions);
                    if (f.Kind == IpcFrameKind.HandshakeRequest) await MockIpcServer.WriteFrameAsync(srv, new(IpcFrameKind.HandshakeResponse, seq++, JsonSerializer.Serialize(new HandshakeResponse(true, null, ProtocolVersion.Current, "lease-1", "boot-r1", rev, Snap(), []), ContractJson.DefaultOptions)), cts.Token);
                    else if (f.Kind == IpcFrameKind.HeartbeatPing) await MockIpcServer.WriteFrameAsync(srv, new(IpcFrameKind.HeartbeatPong, seq++, JsonSerializer.Serialize(new HeartbeatPong("lease-1", nowMs, "boot-r1"), ContractJson.DefaultOptions)), cts.Token);
                    else if (f.Kind == IpcFrameKind.CommandEnvelope)
                    {
                        var cmd = JsonSerializer.Deserialize<CommandEnvelope>(f.PayloadJson, ContractJson.DefaultOptions)!;
                        if (cmd.Action == "SystemGetInfo" && gate is { } g) await g.Task;
                        if (cmd.Action == "AuthLock") { role = UserRole.Operator; rev++; }
                        string sysJson = "DATA:" + JsonSerializer.Serialize(new SystemInfoDto("1.1.0", IpcProtocolV1.PackageSemVer, "SMC606_SIM", "win-x64", false, "DEMO_CALIBRATION"), ContractJson.DefaultOptions);
                        await MockIpcServer.WriteFrameAsync(srv, new(IpcFrameKind.CommandResult, seq++, JsonSerializer.Serialize(new CommandResult(new(cmd.Token, OperationOutcome.Committed, cmd.ExpectedRevision, rev, "sha256:ok"), rev, Snap(), cmd.Action == "SystemGetInfo" ? [sysJson] : []), ContractJson.DefaultOptions)), cts.Token);
                    }
                }
            }
        });

        try
        {
            await using var client = new LocalIpcClient("hmi-race", pipeName: pipe, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            // 1) NavigateBack via Escape while SystemGetInfo is in flight -> NO disconnect, NO PendingUnknownTokens!
            Assert.True(shell.NavigateTo("INFORMATION")); Dispatcher.UIThread.RunJobs();
            var info1 = Assert.IsType<InformationViewModel>(shell.CurrentPageViewModel);
            gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool> pendingNavRead = info1.RefreshAsync();
            Assert.True(info1.IsPendingRead);
            PressEsc(window); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB01", shell.CurrentScreenId);
            gate.SetResult();
            Assert.False(await pendingNavRead);
            await WaitIdleAsync(shell);
            Assert.False(shell.IsCoreDisconnected); Assert.Empty(client.PendingUnknownTokens);

            // 2) Role expires Service -> Operator mid-read -> valid SystemGetInfo kept, dataAlias hidden
            Assert.True(shell.NavigateTo("INFORMATION")); Dispatcher.UIThread.RunJobs();
            var info2 = Assert.IsType<InformationViewModel>(shell.CurrentPageViewModel);
            gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool> pendingExpiryRead = info2.RefreshAsync();
            Assert.True(info2.IsPendingRead);
            shell.SetRoleForSession(UserRole.Operator); Dispatcher.UIThread.RunJobs();
            gate.SetResult();
            Assert.True(await pendingExpiryRead);
            Assert.Equal("CURRENT", info2.GetField("application")!.Quality);
            Assert.Null(info2.GetField("dataAlias"));

            // 3) LatestTelemetry == null -> axesReported is "—" & UNKNOWN (IF05)
            gate = null; overrideTelemetry = true; customTelemetry = null;
            Assert.True(await info2.RefreshAsync());
            Assert.Equal(("—", "UNKNOWN"), (info2.GetField("axesReported")!.Value, info2.GetField("axesReported")!.Quality));

            // 4) SingleY declared "Y·X" vs controller reported "Y1·Y2·X" -> AXIS_CAPABILITY_MISMATCH without auto-switching profile (IF06)
            customTelemetry = new(1, 2, nowMs, nowMs, "VALID_SIM", "Idle", true, [new("Y1", 100, 100, "VALID_SIM"), new("Y2", 100, 100, "VALID_SIM"), new("X", 50, 50, "VALID_SIM")]);
            Assert.True(await info2.RefreshAsync());
            Assert.Equal(("Y", "Y·X", "Y1·Y2·X", "AXIS_CAPABILITY_MISMATCH"), (shell.CurrentProfileCode, info2.GetField("axesDeclared")!.Value, info2.GetField("axesReported")!.Value, info2.GetField("axesReported")!.Reason));
            window.Close();
        }
        finally { cts.Cancel(); try { await serverLoop; } catch { } }
    }
}
