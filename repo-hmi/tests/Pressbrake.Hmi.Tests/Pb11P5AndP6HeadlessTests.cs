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

public sealed class Pb11P5AndP6HeadlessTests
{
    private static PartProgramDto MakeSampleDto() => new(
        "PART-P56", "CustBracket", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 120.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    private static void Click(Button b) { b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }

    [AvaloniaFact]
    public async Task Pb11P5AndP6_EnforcesTreeNav_SharedDirtyBuffer_Lc01ToLc06_PreviewReceipt_AndPb03Projection_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            foreach (string lang in new[] { "VI", "EN" })
            {
                long nowMs = 2_000; string pipe = $"p56-{profile}-{lang}-{Guid.NewGuid():N}";
                string profCode = profile == MachineProfileKind.SingleY ? "Y" : "Y1Y2";
                await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipe, monoClockMs: () => nowMs); server.Start();
                await using var client = new LocalIpcClient("hmi-p56", pipeName: pipe, monoClockMs: () => nowMs);
                Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
                var localizer = new HmiLocalizer(); localizer.SetLanguage(lang);
                using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
                shell.LoadWorkingPart(WorkingPartState.FromDto(MakeSampleDto()), "B-1");
                long initPartRev = shell.WorkingPart!.InputRevision;
                Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
                Assert.True(shell.NavigateTo("NAV-MENU"));
                var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
                Assert.Equal("OPEN_OPTIONAL_CUSTOMIZATION_SCOPE", nav.GetItemGateStatus("NM18"));
                Assert.Equal("OPEN_OPTIONAL_CUSTOMIZATION_SCOPE", nav.GetItemGateStatus("NM19"));
                Assert.True(nav.SelectItem("NM02")); Assert.True(nav.SelectItem("NM04"));
                Assert.True(shell.NavigateTo("PB11-P4", pushReturnTicket: false));

                var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
                Assert.Equal(1280, window.Bounds.Width); Assert.Equal(800, window.Bounds.Height);

                var p4View = Assert.IsType<Pb11PreferencesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
                Click(p4View.FindControl<Button>("Pb11_NextBtn")!);
                Assert.Equal("PB11-P5", shell.CurrentScreenId);
                var p5 = Assert.IsType<Pb11CustomizationViewModel>(shell.CurrentPageViewModel);
                var view = Assert.IsType<Pb11CustomizationView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
                Assert.True(view.FindControl<Button>("Pb11Cust_PrevBtn")!.IsVisible);
                Assert.True(view.FindControl<Button>("Pb11Cust_NextBtn")!.IsVisible);

                if (profile == MachineProfileKind.SingleY)
                {
                    Assert.Contains("Y", p5.SelectedColumns.Concat(p5.AvailableColumns));
                    Assert.DoesNotContain("Y1", p5.SelectedColumns.Concat(p5.AvailableColumns));
                    Assert.DoesNotContain("Y2", p5.SelectedColumns.Concat(p5.AvailableColumns));
                }
                else
                {
                    Assert.Contains("Y1", p5.SelectedColumns.Concat(p5.AvailableColumns));
                    Assert.Contains("Y2", p5.SelectedColumns.Concat(p5.AvailableColumns));
                    Assert.DoesNotContain("Y", p5.SelectedColumns.Concat(p5.AvailableColumns));
                }
                foreach (string banned in new[] { "H", "AP", "ProfileNumber" })
                    Assert.DoesNotContain(banned, p5.SelectedColumns.Concat(p5.AvailableColumns));

                Click(view.FindControl<Button>("Pb11Cust_CleanScreenBtn")!);
                Assert.True(shell.ScreenCleaning.IsActive); nowMs += 10_000; Assert.False(shell.ScreenCleaning.IsActive); Dispatcher.UIThread.RunJobs();

                shell.SetRoleForSession(UserRole.Operator);
                Assert.False(p5.StartScreenCleaning()); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, p5.LastErrorCode);
                shell.SetMachineStoppedForSession(false);
                Assert.False(p5.AddColumnToSelected("Z1")); Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, p5.LastErrorCode);
                shell.SetMachineStoppedForSession(true);

                var availList = view.FindControl<ListBox>("Pb11Cust_P5AvailableList")!;
                availList.SelectedItem = "Z1"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P5MoveLeftBtn")!);
                Assert.Contains("Z1", p5.SelectedColumns); Assert.True(p5.IsDirty);
                Assert.DoesNotContain("Z1", shell.ConfigStore.GetActiveColumnView(profCode).Columns);
                shell.SetRoleForSession(UserRole.Setup);

                int prevQ = shell.ConfigStore.QuarantinedCount;
                Assert.False(p5.TryImportExternalPayload(new(1, profCode, "BadVer", ["Index", "Angle"])));
                Assert.False(p5.TryImportExternalPayload(new(2, profCode, "CrossProf", ["Index", profile == MachineProfileKind.SingleY ? "Y1" : "Y"])));
                Assert.Equal(prevQ + 2, shell.ConfigStore.QuarantinedCount);
                Assert.False(p5.TryImportExternalPayload(new(2, profCode, "Standard", ["Index", "Angle", "Offset"])));
                Assert.Equal("DIRTY_BUFFER_PROTECTED", p5.LastErrorCode); Assert.Equal(prevQ + 2, shell.ConfigStore.QuarantinedCount);
                Assert.False(p5.RestoreFactoryLayout(confirmDiscardDirty: false)); Assert.Equal("DIRTY_BUFFER_PROTECTED", p5.LastErrorCode);
                Assert.Contains("Z1", p5.SelectedColumns); Assert.True(p5.IsDirty);

                shell.SetRoleForSession(UserRole.Service);
                string altProf = profCode == "Y" ? "Y1Y2" : "Y";
                Assert.False(shell.TrySwitchProfile(altProf));
                Assert.False(await shell.SwitchMachineProfileAsync(altProf)); Assert.Equal("DIRTY_OWNER_BLOCKED", shell.LastAuthOrProfileError);
                shell.SetRoleForSession(UserRole.Setup);

                Assert.False(shell.OpenMessagesFromBanner()); Assert.Equal("BANNER_NAV_BLOCKED_ON_SCREEN", shell.NavigationRejectionCode);
                Assert.False(p5.StartScreenCleaning()); Assert.Equal("DIRTY_BUFFER_OPEN", p5.LastErrorCode);

                Click(view.FindControl<Button>("Pb11Cust_NextBtn")!);
                Assert.Equal("PB11-P6", shell.CurrentScreenId);
                var p6 = Assert.IsType<Pb11CustomizationViewModel>(shell.CurrentPageViewModel);
                view = Assert.IsType<Pb11CustomizationView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
                Assert.True(p6.IsDirty);
                Assert.True(view.FindControl<Button>("Pb11Cust_PrevBtn")!.IsVisible);
                Assert.False(view.FindControl<Button>("Pb11Cust_NextBtn")!.IsVisible);

                Assert.Equal(["NUMERICAL", "GRAPH_NUMERICAL", "2D_3D", "VIEWER"], Pb11CustomizationViewModel.ContextGroups);
                foreach (string gCtx in new[] { "GRAPH_NUMERICAL", "2D_3D", "VIEWER" })
                {
                    Click(view.FindControl<Button>($"Pb11Cust_Ctx_{gCtx}")!);
                    Assert.Equal("READONLY_DEFERRED", p6.LastGateNoticeCode);
                    Assert.False(p6.AddShortcutToSelected("Corrections", gCtx));
                }

                Assert.False(p6.AddShortcutToSelected("Corrections")); Assert.Equal("SHORTCUT_LIMIT_EXCEEDED", p6.LastErrorCode);
                Assert.False(p6.RemoveShortcutFromSelected("Start")); Assert.Equal("IMMUTABLE_ANCHOR_PROTECTED", p6.LastErrorCode);
                Assert.False(p6.MoveShortcutUp("List")); Assert.Equal("IMMUTABLE_ANCHOR_PROTECTED", p6.LastErrorCode);

                var p6Sel = view.FindControl<ListBox>("Pb11Cust_P6SelectedList")!;
                p6Sel.SelectedItem = "Undo"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P6MoveRightBtn")!);
                var p6Avail = view.FindControl<ListBox>("Pb11Cust_P6AvailableList")!;
                p6Avail.SelectedItem = "Corrections"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P6MoveLeftBtn")!);
                p6Sel.SelectedItem = "Corrections"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P6MoveUpBtn")!);
                Assert.Equal("Corrections", p6.SelectedShortcuts[4]);

                var previewPanel = view.FindControl<Panel>("Pb11Cust_PreviewStripPanel")!;
                var corrPreviewBtn = previewPanel.Children.OfType<Button>().Single(b => b.Name == "Pb11Cust_PreviewBtn_Corrections");
                Click(corrPreviewBtn);
                Assert.Equal("PREVIEW_UNCOMMITTED_BUFFER:Corrections", p6.LastPreviewReceipt);
                Assert.Equal("PB11-P6", shell.CurrentScreenId);

                Click(view.FindControl<Button>("Pb11Cust_PrevBtn")!);
                Assert.Equal("PB11-P5", shell.CurrentScreenId);
                p5 = Assert.IsType<Pb11CustomizationViewModel>(shell.CurrentPageViewModel);
                view = Assert.IsType<Pb11CustomizationView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
                Assert.Contains("Z1", p5.SelectedColumns); Assert.True(p5.IsDirty);

                Click(view.FindControl<Button>("Pb11Cust_PrevBtn")!);
                Assert.Equal("PB11-P5", shell.CurrentScreenId); Assert.True(p5.IsDirtyGuardOpen);
                Click(view.FindControl<Button>("Pb11Cust_DirtyStayBtn")!); Assert.False(p5.IsDirtyGuardOpen);
                Click(view.FindControl<Button>("Pb11Cust_MenuBtn")!);
                Assert.True(p5.IsDirtyGuardOpen); Click(view.FindControl<Button>("Pb11Cust_DirtyStayBtn")!);

                var p5Sel = view.FindControl<ListBox>("Pb11Cust_P5SelectedList")!;
                p5Sel.SelectedItem = "Index"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P5MoveRightBtn")!); Assert.Equal("MANDATORY_INDEX_COLUMN", p5.LastErrorCode);
                p5Sel.SelectedItem = "Angle"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P5MoveUpBtn")!); Assert.Equal("INDEX_COLUMN_PINNED_FIRST", p5.LastErrorCode);
                Click(view.FindControl<Button>("Pb11Cust_P5MoveDownBtn")!);
                Assert.Equal("Index", p5.SelectedColumns[0]); Assert.Equal("BendLength", p5.SelectedColumns[1]); Assert.Equal("Angle", p5.SelectedColumns[2]);

                while (p5.SelectedColumns.Count < 12) Assert.True(p5.AddColumnToSelected(p5.AvailableColumns[0]));
                Assert.False(p5.AddColumnToSelected(p5.AvailableColumns[0])); Assert.Equal("MAX_COLUMNS_REACHED", p5.LastErrorCode);
                while (p5.SelectedColumns.Count > 2) Assert.True(p5.RemoveColumnFromSelected(p5.SelectedColumns[^1]));
                Assert.False(p5.RemoveColumnFromSelected(p5.SelectedColumns[^1])); Assert.Equal("MIN_COLUMNS_REACHED", p5.LastErrorCode);

                Click(view.FindControl<Button>("Pb11_FactoryRestoreBtn")!);
                Assert.NotNull(p5.ActiveTicket);
                Assert.False(p5.StartScreenCleaning()); Assert.Equal("MODAL_OPEN", p5.LastErrorCode);
                Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Assert.False(p5.IsDirty);
                Assert.True(p5.TryImportExternalPayload(new(2, profCode, "Standard", ["Index", "Angle", "Offset"])));
                Assert.False(p5.IsDirty); Assert.Equal(["Index", "Angle", "Offset"], p5.SelectedColumns);
                Assert.Equal(initPartRev, shell.WorkingPart.InputRevision);
                shell.SetRoleForSession(UserRole.Service);
                Assert.True(shell.TrySwitchProfile(altProf)); Assert.Equal(altProf, p5.ProfileCode);
                Assert.True(shell.TrySwitchProfile(profCode)); Assert.Equal(profCode, p5.ProfileCode);
                shell.SetRoleForSession(UserRole.Setup);
                initPartRev = shell.WorkingPart.InputRevision;
                Click(view.FindControl<Button>("Pb11_FactoryRestoreBtn")!); Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Assert.True(p5.AddColumnToSelected("Z1"));
                Click(view.FindControl<Button>("Pb11Cust_P5ResetBtn")!);
                Assert.NotNull(p5.ActiveTicket);
                Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Assert.DoesNotContain("Z1", p5.SelectedColumns);
                Assert.True(p5.AddColumnToSelected("Z1"));

                Assert.False(p5.AddColumnView("Fourth")); Assert.Equal("MAX_VIEWS_REACHED", p5.LastErrorCode);
                string oldV1 = $"V-{profCode}-1", oldV3 = $"V-{profCode}-3";
                Assert.True(p5.SelectColumnView($"V-{profCode}-2")); Click(view.FindControl<Button>("Pb11Cust_P5SetDefaultBtn")!);
                Assert.True(shell.ConfigStore.TrySelectActiveView(profCode, "PART-P56", oldV3, out _));
                Assert.True(p5.SelectColumnView(oldV3));
                Click(view.FindControl<Button>("Pb11Cust_P5RemoveBtn")!);
                Assert.True(p5.SelectColumnView($"V-{profCode}-2"));
                Assert.False(p5.ConfirmTicket()); Assert.Equal("CONFIRM_TICKET_STALE", p5.LastErrorCode);

                Assert.True(p5.SelectColumnView(oldV3));
                Click(view.FindControl<Button>("Pb11Cust_P5RemoveBtn")!);
                Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Assert.Equal(2, p5.BufferViews.Count);
                Click(view.FindControl<Button>("Pb11Cust_ApplyBtn")!);
                Assert.Equal($"V-{profCode}-2", shell.ConfigStore.GetActiveColumnView(profCode, "PART-P56").ViewId);

                Assert.True(p5.SelectColumnView(oldV1));
                view.FindControl<TextBox>("Pb11Cust_P5NameBox")!.Text = "  Tu\u0300y chi\u0309nh  "; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P5AddBtn")!);
                Assert.Equal(3, p5.BufferViews.Count);
                string newViewId = p5.SelectedViewId;
                Assert.NotEqual(oldV3, newViewId);
                Assert.Equal("Tùy chỉnh", p5.SelectedView.Name);
                view.FindControl<TextBox>("Pb11Cust_P5NameBox")!.Text = "Tùy Chỉnh VIP"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P5RenameBtn")!);
                Assert.Equal(newViewId, p5.SelectedViewId); Assert.Equal("Tùy Chỉnh VIP", p5.SelectedView.Name);

                Assert.True(p5.SelectColumnView(oldV1));
                view.FindControl<TextBox>("Pb11Cust_P5NameBox")!.Text = "Backgauge"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11_OverwriteViewBtn")!);
                Assert.Contains("Z1", p5.BufferViews.Single(v => v.ViewId == $"V-{profCode}-2").Columns);
                Assert.Equal("Backgauge", p5.BufferViews.Single(v => v.ViewId == $"V-{profCode}-2").Name);
                Assert.True(shell.ConfigStore.TrySelectActiveView(profCode, "PART-P56", oldV1, out _));
                Click(view.FindControl<Button>("Pb11Cust_P5RemoveBtn")!); Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Click(view.FindControl<Button>("Pb11Cust_P5RemoveBtn")!); Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Assert.Single(p5.BufferViews);
                Assert.False(p5.RequestRemoveColumnView()); Assert.Equal("CANNOT_DELETE_LAST_VIEW", p5.LastErrorCode);
                Assert.True(p5.BufferViews[0].IsDefault);

                Click(view.FindControl<Button>("Pb11Cust_NextBtn")!);
                p6 = Assert.IsType<Pb11CustomizationViewModel>(shell.CurrentPageViewModel);
                view = Assert.IsType<Pb11CustomizationView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
                view.FindControl<TextBox>("Pb11Cust_P6NameBox")!.Text = "FastSet"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P6AddBtn")!);
                Assert.Equal(3, p6.BufferShortcutSets.Count);
                Assert.False(p6.AddShortcutSet("FourthSet")); Assert.Equal("MAX_SHORTCUT_SETS_REACHED", p6.LastErrorCode);
                string fastSetId = p6.SelectedSetId;
                view.FindControl<TextBox>("Pb11Cust_P6NameBox")!.Text = "FastSetV2"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11Cust_P6RenameBtn")!);
                Assert.Equal(fastSetId, p6.SelectedSetId); Assert.Equal("FastSetV2", p6.SelectedSet.Name);
                Click(view.FindControl<Button>("Pb11Cust_P6ResetBtn")!); Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Assert.DoesNotContain("Corrections", p6.SelectedShortcuts);
                Assert.True(p6.RemoveShortcutFromSelected("Undo")); Assert.True(p6.AddShortcutToSelected("Corrections"));
                view.FindControl<TextBox>("Pb11Cust_P6NameBox")!.Text = "Reorder"; Dispatcher.UIThread.RunJobs();
                Click(view.FindControl<Button>("Pb11_OverwriteSetBtn")!);
                Click(view.FindControl<Button>("Pb11Cust_P6SetDefaultBtn")!);
                Assert.True(p6.SelectShortcutSet($"S-{profCode}-1"));
                Click(view.FindControl<Button>("Pb11Cust_P6RemoveBtn")!); Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Click(view.FindControl<Button>("Pb11Cust_P6RemoveBtn")!); Click(view.FindControl<Button>("Pb11Cust_TicketConfirmBtn")!);
                Assert.Single(p6.BufferShortcutSets);
                Assert.False(p6.RequestRemoveShortcutSet()); Assert.Equal("CANNOT_DELETE_LAST_SET", p6.LastErrorCode);

                Click(view.FindControl<Button>("Pb11Cust_ApplyBtn")!);
                Assert.False(p6.IsDirty);
                Assert.Equal(initPartRev, shell.WorkingPart.InputRevision);

                previewPanel = view.FindControl<Panel>("Pb11Cust_PreviewStripPanel")!;
                Click(previewPanel.Children.OfType<Button>().Single(b => b.Name == "Pb11Cust_PreviewBtn_Corrections"));
                Assert.StartsWith("COMMITTED_PREVIEW_RECEIPT:", p6.LastPreviewReceipt);
                Click(previewPanel.Children.OfType<Button>().Single(b => b.Name == "Pb11Cust_PreviewBtn_Start"));
                Assert.Equal("ANCHOR_LOCKED_NO_DISPATCH:Start", p6.LastPreviewReceipt);
                Assert.Equal("Idle", shell.LatestSnapshot!.LatestTelemetry!.CyclePhase);

                Assert.True(p6.AddShortcutSet("TempRevert")); Assert.True(p6.IsDirty);
                Click(view.FindControl<Button>("Pb11Cust_MenuBtn")!); Assert.True(p6.IsDirtyGuardOpen);
                Click(view.FindControl<Button>("Pb11Cust_DirtyRevertBtn")!);
                Assert.Equal("NAV-MENU", shell.CurrentScreenId);
                nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
                Assert.True(nav.SelectItem("NM18")); Assert.Equal("OPEN_OPTIONAL_CUSTOMIZATION_SCOPE", nav.LastGateCode);
                Assert.Equal("PB11-P5", shell.CurrentScreenId);
                Assert.True(Assert.IsType<Pb11CustomizationViewModel>(shell.CurrentPageViewModel).ExitToMenu());
                nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
                Assert.True(nav.BackOrClose()); Assert.True(nav.BackOrClose());
                Assert.Equal("PB01", shell.CurrentScreenId);
                Assert.True(Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).OpenBendList()); Dispatcher.UIThread.RunJobs();
                var pb03View = Assert.IsType<Pb03BendListView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
                var pb03Vm = Assert.IsType<Pb03BendListViewModel>(shell.CurrentPageViewModel);
                Assert.Equal(newViewId, pb03Vm.ActiveColumnView.ViewId);
                Assert.Contains("Z1", pb03Vm.ActiveColumnView.Columns);
                var rowBtn = pb03View.FindControl<StackPanel>("Pb03_RowsPanel")!.Children.OfType<Button>().First();
                Assert.Contains("Z1:", rowBtn.Content?.ToString());
                Assert.Contains("Corrections", pb03Vm.ActiveShortcutSet.OptionalShortcuts);

                window.Close(); Dispatcher.UIThread.RunJobs();
            }
        }
    }
}
