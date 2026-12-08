using System.Diagnostics;
using System.Text.Json;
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

public sealed class NavMenuAndPb11P1ToP4HeadlessTests
{
    private static PartProgramDto MakeSampleDto(string id = "PART-01") => new(
        id, "SysBracket", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
         new(2, 120.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    private static async Task WaitUntilAsync(Func<bool> cond, int timeoutMs = 2_000)
    {
        var sw = Stopwatch.StartNew();
        while (!cond()) { if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("Condition timed out."); await Task.Yield(); Dispatcher.UIThread.RunJobs(); }
    }

    [AvaloniaFact]
    public async Task NavMenu_EnforcesThreeTiers_Pb01SystemMenuBtn_NullTargetGuard_Gates_AndCallerReturn_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 1_000; string pipe = $"nav-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipe, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-nav", pipeName: pipe, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakeSampleDto()), "B-2"); Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.Equal(1280, window.Bounds.Width); Assert.Equal(800, window.Bounds.Height);

            var pb01View = Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            pb01View.FindControl<Button>("Pb01_SystemMenuBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("NAV-MENU", shell.CurrentScreenId);
            var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            foreach (string lang in new[] { "VI", "EN" })
            {
                localizer.SetLanguage(lang); Dispatcher.UIThread.RunJobs(); Assert.Equal("ROOT", nav.CurrentTier); Assert.Equal(["NM01", "NM02", "NM03"], nav.VisibleItems.Select(x => x.Id).ToArray());
                Assert.True(shell.NavigateTo("PB11-P1")); Dispatcher.UIThread.RunJobs(); Assert.IsType<Pb11PreferencesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
                Assert.True(Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel).ExitToMenu()); Dispatcher.UIThread.RunJobs(); nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            }
            Assert.Equal("OPEN_QUIT_SEMANTICS", nav.GetItemGateStatus("NM03")); Assert.Equal("OPEN_PARAMETER_SCHEMA_AND_ACCESS", nav.GetItemGateStatus("NM07"));
            Assert.Equal("OPEN_LOGS_DESTINATION", nav.GetItemGateStatus("NM10")); Assert.Equal("OPEN_OPTIONAL_CUSTOMIZATION_SCOPE", nav.GetItemGateStatus("NM18"));
            Assert.Equal("OPEN_OPTIONAL_CUSTOMIZATION_SCOPE", nav.GetItemGateStatus("NM19")); Assert.Equal("APPROVED_NAVIGATION_POLICY", nav.GetItemGateStatus("NM20"));

            Assert.True(nav.SelectItem("NM03")); Dispatcher.UIThread.RunJobs(); Assert.Equal("PARAMETERS-QUIT", shell.CurrentScreenId); Assert.Equal("OPEN_QUIT_SEMANTICS", nav.LastGateCode); Assert.Equal("NONE", shell.StopState);
            var quitVm = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel); Assert.Equal("QUIT", quitVm.EntryMode);
            Assert.True(quitVm.NavigateBack()); Dispatcher.UIThread.RunJobs(); nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("ROOT", nav.CurrentTier);
            Assert.True(nav.SelectItem("NM01")); Dispatcher.UIThread.RunJobs(); Assert.Equal("PB09", shell.CurrentScreenId);
            Assert.True(Assert.IsType<Pb09ManualViewModel>(shell.CurrentPageViewModel).ReturnFromManual()); Dispatcher.UIThread.RunJobs();
            nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("ROOT", nav.CurrentTier);

            Assert.True(nav.SelectItem("NM02")); Dispatcher.UIThread.RunJobs(); Assert.Equal("MORE", nav.CurrentTier); Assert.Equal(["NM04", "NM05", "NM06"], nav.VisibleItems.Select(x => x.Id).ToArray());
            Assert.True(nav.SelectItem("NM06")); Dispatcher.UIThread.RunJobs(); Assert.Equal("TRANSFER", shell.CurrentScreenId); Assert.True(Assert.IsType<TransferViewModel>(shell.CurrentPageViewModel).NavigateBack()); Dispatcher.UIThread.RunJobs(); nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("MORE", nav.CurrentTier);
            Assert.True(nav.SelectItem("NM05")); Dispatcher.UIThread.RunJobs(); Assert.Equal("SERVICE", nav.CurrentTier); Assert.Equal(["NM07", "NM08", "NM09", "NM10", "NM11"], nav.VisibleItems.Select(x => x.Id).ToArray());
            Assert.True(nav.SelectItem("NM07")); Dispatcher.UIThread.RunJobs(); Assert.Equal("PARAMETERS-QUIT", shell.CurrentScreenId); Assert.Equal("OPEN_PARAMETER_SCHEMA_AND_ACCESS", nav.LastGateCode);
            var paramsVm = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel); Assert.Equal("PARAMETERS", paramsVm.EntryMode);
            Assert.True(paramsVm.NavigateBack()); Dispatcher.UIThread.RunJobs(); nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("SERVICE", nav.CurrentTier); Assert.NotNull(window.FindControl<ContentControl>("MainPageHost")!.Content);

            var view = Assert.IsType<NavMenuView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            view.FindControl<Button>("NavMenu_BackCloseBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.Equal("MORE", nav.CurrentTier);
            view.FindControl<Button>("NavMenu_BackCloseBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.Equal("ROOT", nav.CurrentTier);
            view.FindControl<Button>("NavMenu_BackCloseBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal("PART-01", shell.WorkingPart!.PartId); Assert.Equal("B-2", shell.ActiveBendId);
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Pb11P1ToP4_Clock_AndScreenCleaning_EnforceUiControls_DirtyGuards_RuntimeSeeds_Whitelist_NoWrapCalendar_AndEmergencyStop()
    {
        DateTimeOffset fakeUtc = new(2026, 11, 23, 8, 30, 0, TimeSpan.Zero);
        long nowMs = 5_000; string pipe = $"pb11-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs); server.Start();
        await using var client = new LocalIpcClient("hmi-pb11", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        var prefs = new PreferencesStateStore(() => fakeUtc); var localizer = new HmiLocalizer();
        using var shell = new KioskShellViewModel(client, localizer, () => nowMs, prefs);
        var wp = WorkingPartState.FromDto(MakeSampleDto()); wp.CounterMode = "BATCH_TARGET"; wp.CounterCurrent = 4; wp.CounterTarget = 10; wp.Bends[0].RearRetractTicks = 200;
        shell.LoadWorkingPart(wp, "B-2"); Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
        Assert.True(shell.NavigateTo("NAV-MENU")); Assert.True(((NavMenuViewModel)shell.CurrentPageViewModel!).SelectItem("NM02")); Assert.True(((NavMenuViewModel)shell.CurrentPageViewModel!).SelectItem("NM04"));

        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
        var p1 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        var view = Assert.IsType<Pb11PreferencesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
        Assert.False(p1.IsPreviousVisible); Assert.True(p1.IsNextVisible); Assert.Contains("SIM · DEMO PREFERENCES", p1.ProvenanceBannerText);
        Assert.False(p1.TapLengthUnit()); Assert.Equal("FIXED_CONFIRMED_MM", p1.LastGateNoticeCode);
        Assert.False(p1.TapBentPartDisplay()); Assert.Equal("DEFERRED_GRAPHICAL_PART", p1.LastGateNoticeCode);
        Assert.False(p1.TapGlobalBdc()); Assert.Equal("BDC_PROVENANCE_UNVERIFIED", p1.LastGateNoticeCode);

        Assert.True(await p1.ToggleLanguageAsync()); Assert.Equal("EN", localizer.CurrentLanguage); Assert.Equal("EN", shell.LatestSnapshot!.LanguageCode);
        double? punchLoadBefore = shell.Tools.GetPunch("PUNCH-STD-86")!.MaxLoadTonPerMeter;
        Assert.True(p1.SelectForceUnitPair("UNSET")); Assert.True(p1.IsDirty);
        Assert.False(shell.OpenMessagesFromBanner()); Assert.Equal("BANNER_NAV_BLOCKED_ON_SCREEN", shell.NavigationRejectionCode);
        Assert.False(p1.StartScreenCleaning()); Assert.Equal("DIRTY_BUFFER_OPEN", p1.LastErrorCode);
        Assert.False(p1.NextPage()); Assert.True(p1.IsDirtyGuardOpen);
        view.FindControl<Button>("Pb11_DirtySaveBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        Assert.Equal("—", prefs.ForceUnit); Assert.Equal("—", prefs.ForcePerLengthUnit); Assert.Equal(punchLoadBefore, shell.Tools.GetPunch("PUNCH-STD-86")!.MaxLoadTonPerMeter);
        Assert.Equal("PB11-P2", shell.CurrentScreenId);

        Assert.True(Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel).PreviousPage()); Dispatcher.UIThread.RunJobs();
        p1 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        Assert.True(p1.OpenMaterials()); Assert.Equal("PB07", shell.CurrentScreenId);
        Assert.True(Assert.IsType<Pb07MaterialsViewModel>(shell.CurrentPageViewModel).NavigateBack()); Assert.Equal("PB11-P1", shell.CurrentScreenId);
        p1 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        Assert.False(p1.HoldStatusZone()); Assert.True(p1.TapStatusZone()); Assert.Equal("PB10", shell.CurrentScreenId);
        Assert.True(Assert.IsType<Pb10StatusViewModel>(shell.CurrentPageViewModel).NavigateBack()); Assert.Equal("PB11-P1", shell.CurrentScreenId);

        p1 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        Assert.True(p1.StartScreenCleaning()); Dispatcher.UIThread.RunJobs();
        Assert.True(shell.ScreenCleaning.IsActive); Assert.Equal(10, shell.ScreenCleaning.RemainingSeconds); Assert.False(window.FindControl<Grid>("ShellBodyGrid")!.IsEnabled);
        var cleanStopBtn = window.FindControl<Button>("CleaningEmergencyStopBtn")!; Assert.True(cleanStopBtn.IsEnabled);
        cleanStopBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await WaitUntilAsync(() => !shell.IsIpcBusy);
        Assert.Equal("STOP_REQUESTED", shell.StopState);
        nowMs += 10_000; Assert.False(shell.ScreenCleaning.IsActive); Dispatcher.UIThread.RunJobs();
        Assert.True(window.FindControl<Grid>("ShellBodyGrid")!.IsEnabled); Assert.False(window.FindControl<Border>("ScreenCleaningOverlay")!.IsVisible);

        Assert.True(p1.NextPage()); Dispatcher.UIThread.RunJobs();
        var p2 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        view = Assert.IsType<Pb11PreferencesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
        Assert.False(p2.TapClearIndexation()); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, p2.LastErrorCode);
        shell.SetRoleForSession(UserRole.Service);
        Assert.False(p2.TapClearIndexation()); Assert.Equal("INDEX_PROCEDURE_UNVERIFIED", p2.LastGateNoticeCode);
        Assert.False(p2.TapUsbBrowser()); Assert.Equal("USB_ADAPTER_UNAVAILABLE", p2.LastGateNoticeCode);
        Assert.False(p2.TapTrace()); Assert.Equal("DEFERRED_C18", p2.LastGateNoticeCode);
        Assert.False(p2.TapTouchCalibration()); Assert.Equal("TOUCH_PANEL_UNVERIFIED", p2.LastGateNoticeCode);
        view.FindControl<Button>("Pb11_UpModeNextBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Assert.Equal("UP_MODE_MOTION_UNVERIFIED", p2.LastGateNoticeCode);
        var retractBox = view.FindControl<TextBox>("Pb11_RearRetractBox")!;
        retractBox.Text = "-1"; Dispatcher.UIThread.RunJobs(); Assert.False(p2.SavePage()); Assert.Equal("INVALID_RETRACT_DEFAULT", p2.LastErrorCode);
        retractBox.Text = "3,5"; Dispatcher.UIThread.RunJobs(); Assert.True(p2.SavePage());
        Assert.Equal(3.5, prefs.DefaultRearRetractMm); Assert.Equal(200L, shell.WorkingPart!.Bends[0].RearRetractTicks);

        Assert.True(p2.OpenSetClock()); Dispatcher.UIThread.RunJobs(); Assert.Equal("PB11-CLOCK", shell.CurrentScreenId);
        var clk = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        Assert.True(clk.SelectClockField("Hour")); for (int i = 0; i < 30; i++) clk.ClockUp(); Assert.Equal(23, clk.ClockHour);
        for (int i = 0; i < 30; i++) clk.ClockDown(); Assert.Equal(0, clk.ClockHour);
        Assert.True(clk.SelectClockField("Year")); while (clk.ClockYear > 2025) clk.ClockDown();
        Assert.True(clk.SelectClockField("Month")); while (clk.ClockMonth > 1) clk.ClockDown();
        Assert.True(clk.SelectClockField("Day")); while (clk.ClockDay < 29) clk.ClockUp();
        Assert.True(clk.SelectClockField("Month")); clk.ClockUp();
        Assert.Equal(29, clk.ClockDay); Assert.Equal(2, clk.ClockMonth); Assert.Equal("INVALID_CALENDAR_DATE", clk.LastErrorCode);
        Assert.False(clk.SavePage()); Assert.Equal(TimeSpan.Zero, prefs.DisplayClockDelta);
        Assert.True(clk.SelectClockField("Day")); clk.ClockDown(); Assert.Null(clk.LastErrorCode);
        Assert.False(clk.ClockBack()); Assert.True(clk.IsDirtyGuardOpen); clk.DismissDirtyGuard();
        Assert.True(clk.SavePage()); Assert.NotEqual(TimeSpan.Zero, prefs.DisplayClockDelta);
        Assert.True(clk.ClockBack()); Assert.Equal("PB11-P2", shell.CurrentScreenId);

        Assert.True(Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel).NextPage());
        var p3 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        long revBeforeP3 = prefs.SettingsRevision;
        Assert.True(p3.SelectCounterDirection("DOWN")); Assert.True(p3.SelectCounterRestart("AUTORELOAD"));
        Assert.False(p3.TapShowLFirst()); Assert.False(p3.TapSkipRecalculation()); Assert.Equal("STALE_NO_TARGET", p3.LastGateNoticeCode);
        Assert.True(p3.SavePage()); Assert.Equal(revBeforeP3 + 1, prefs.SettingsRevision);
        Assert.Equal("BATCH_TARGET", shell.WorkingPart.CounterMode); Assert.Equal(4, shell.WorkingPart.CounterCurrent);

        Assert.True(p3.NextPage()); var p4 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        Assert.False(p4.SelectPartsDirectoryAlias(@"C:\Users\parts")); Assert.Equal("INVALID_DIRECTORY_ALIAS", p4.LastErrorCode);
        Assert.False(p4.SelectToolsDirectoryAlias("../tools")); Assert.Equal("INVALID_DIRECTORY_ALIAS", p4.LastErrorCode);
        Assert.True(p4.SelectPartsDirectoryAlias("PARTS_TRAINING")); Assert.True(p4.SelectToolsDirectoryAlias("TOOLS_TRAINING"));
        Assert.False(p4.TapAllowNewSlot()); Assert.Equal("HOLD_UNRESOLVED_PART", p4.LastGateNoticeCode);
        Assert.False(p4.TapAllowDefaultSlot()); Assert.Equal("HOLD_UNRESOLVED_PART", p4.LastGateNoticeCode);
        Assert.True(p4.SavePage()); Assert.Equal("PARTS_TRAINING", prefs.PartsDirectoryAlias); Assert.Equal("TOOLS_TRAINING", prefs.ToolsDirectoryAlias);
        Assert.True(p4.NextPage()); Assert.Equal("PB11-P5", shell.CurrentScreenId); Assert.True(Assert.IsType<Pb11CustomizationViewModel>(shell.CurrentPageViewModel).PreviousPage()); Assert.Equal("PB11-P4", shell.CurrentScreenId); p4 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        Assert.True(p4.ExitToMenu()); Assert.Equal("NAV-MENU", shell.CurrentScreenId); Assert.Equal("MORE", ((NavMenuViewModel)shell.CurrentPageViewModel!).CurrentTier);
        Assert.True(((NavMenuViewModel)shell.CurrentPageViewModel!).BackOrClose()); Assert.True(((NavMenuViewModel)shell.CurrentPageViewModel!).BackOrClose());
        Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal("PART-01", shell.WorkingPart.PartId); Assert.Equal("B-2", shell.ActiveBendId);

        var pb01 = Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel);
        Assert.True(pb01.RequestNewPart()); Assert.True(pb01.SelectNewPartType("NUMERICAL"));
        Assert.Equal("DOWN", shell.WorkingPart.CounterMode); Assert.True(shell.WorkingPart.CounterAutoReload); Assert.True(shell.WorkingPart.Bends[0].RearRetractEnabled); Assert.Equal(350L, shell.WorkingPart.Bends[0].RearRetractTicks);
        using (var pb02 = new Pb02ProgramsViewModel(shell)) { Assert.False(pb02.NewNumericalPart()); Assert.True(pb02.DirtyGuardDiscardAndLoad()); Assert.Equal("DOWN", shell.WorkingPart.CounterMode); Assert.Equal(350L, shell.WorkingPart.Bends[0].RearRetractTicks); }
        shell.WorkingPart.Bends[0].RearRetractEnabled = false; shell.WorkingPart.Bends[0].RearRetractTicks = 0;
        using var pb04 = new Pb04AttributesViewModel(shell); Assert.True(pb04.SetRearRetractEnabled(true)); Assert.Equal(350L, shell.WorkingPart.Bends[0].RearRetractTicks);
        window.Close();
    }

    [AvaloniaFact]
    public async Task AuthUiBoxes_PinRotation_AndProfileSwitchFromPb11_ScrubsTrimsAndPreservesReturnStackBackToPb01()
    {
        long nowMs = 1_000; string pipe = $"auth-prof-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs, requireFirstBootPin: true); server.Start();
        await using var client = new LocalIpcClient("hmi-auth-01", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(MakeSampleDto(), ContractJson.DefaultOptions))).Receipt.Outcome);
        var loaded = WorkingPartState.FromDto(shell.LatestSnapshot!.Parts[0]);
        loaded.Bends[0].BeamCorrectionMode = "INDEP_Y1_Y2"; loaded.Bends[0].ManualY1TrimMm = 0.25; loaded.Bends[0].ManualY2TrimMm = -0.15; loaded.Bends[0].ManualCrowningTrimMm = 0.05; loaded.Bends[0].ManualForceOverrideKn = 80.0;
        shell.LoadWorkingPart(loaded, "B-2"); Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));

        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
        Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child).FindControl<Button>("Pb01_SystemMenuBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        Assert.True(((NavMenuViewModel)shell.CurrentPageViewModel!).SelectItem("NM02")); Assert.True(((NavMenuViewModel)shell.CurrentPageViewModel!).SelectItem("NM04")); Dispatcher.UIThread.RunJobs();
        var p1 = Assert.IsType<Pb11PreferencesViewModel>(shell.CurrentPageViewModel);
        var view = Assert.IsType<Pb11PreferencesView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
        Assert.Contains("FirstBoot:True", view.FindControl<TextBlock>("Pb11_FirstBootStatusText")!.Text);

        view.FindControl<TextBox>("Pb11_SetupPinBox")!.Text = "2468"; Dispatcher.UIThread.RunJobs();
        Assert.False(await p1.UnlockSetupAsync()); Assert.Equal(IpcProtocolV1.FirstBootPinRequiredCode, p1.LastErrorCode);
        view.FindControl<TextBox>("Pb11_SetupPinBox")!.Text = "2468"; view.FindControl<TextBox>("Pb11_ServicePinBox")!.Text = "975310"; view.FindControl<TextBox>("Pb11_ServiceKeyBox")!.Text = "SVC-TOKEN-01"; Dispatcher.UIThread.RunJobs();
        Assert.True(await p1.ProvisionFirstBootAsync()); Dispatcher.UIThread.RunJobs();
        Assert.Contains("FirstBoot:False", view.FindControl<TextBlock>("Pb11_FirstBootStatusText")!.Text);

        for (int i = 0; i < 5; i++) { p1.SetupPinInput = "0000"; Assert.False(await p1.UnlockSetupAsync()); }
        p1.SetupPinInput = "2468"; Assert.False(await p1.UnlockSetupAsync()); Assert.Equal("AUTH_COOLDOWN_ACTIVE", p1.LastErrorCode);
        for (int t = 0; t < 15; t++) { nowMs += 2_000; Assert.True(await client.SendHeartbeatTickAsync(nowMs)); }
        view.FindControl<TextBox>("Pb11_SetupPinBox")!.Text = "2468"; Dispatcher.UIThread.RunJobs();
        Assert.True(await p1.UnlockSetupAsync()); Assert.Equal(UserRole.Setup, shell.CurrentRole);

        view.FindControl<TextBox>("Pb11_SetupPinBox")!.Text = "2468"; view.FindControl<TextBox>("Pb11_NewPinBox")!.Text = "1357"; Dispatcher.UIThread.RunJobs();
        view.FindControl<Button>("Pb11_ChangeSetupPinBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await WaitUntilAsync(() => !shell.IsIpcBusy);
        Assert.Null(p1.LastErrorCode);

        Assert.False(await p1.SwitchProfileAsync("Y")); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, p1.LastErrorCode);
        view.FindControl<TextBox>("Pb11_ServicePinBox")!.Text = "975310"; view.FindControl<TextBox>("Pb11_ServiceKeyBox")!.Text = "SVC-TOKEN-01"; Dispatcher.UIThread.RunJobs();
        Assert.True(await p1.UnlockServiceAsync()); Assert.Equal(UserRole.Service, shell.CurrentRole);

        view.FindControl<TextBox>("Pb11_SetupPinBox")!.Text = "0000"; view.FindControl<TextBox>("Pb11_ServicePinBox")!.Text = "975310"; view.FindControl<TextBox>("Pb11_NewPinBox")!.Text = "864209"; Dispatcher.UIThread.RunJobs();
        view.FindControl<Button>("Pb11_ChangeServicePinBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await WaitUntilAsync(() => !shell.IsIpcBusy);
        Assert.Null(p1.LastErrorCode);

        Assert.True(await p1.SwitchProfileAsync("Y")); Dispatcher.UIThread.RunJobs();
        Assert.Equal("Y", shell.CurrentProfileCode); Assert.Equal(2L, shell.LatestSnapshot!.Profile.ProfileRevision);
        Assert.False(shell.WorkingPart!.MachineReady); Assert.Equal("COMMON_Y", shell.WorkingPart.Bends[0].BeamCorrectionMode);
        Assert.Equal(0.0, shell.WorkingPart.Bends[0].ManualY1TrimMm); Assert.Equal(0.0, shell.WorkingPart.Bends[0].ManualY2TrimMm);
        Assert.Equal(0.0, shell.WorkingPart.Bends[0].ManualCrowningTrimMm); Assert.Null(shell.WorkingPart.Bends[0].ManualForceOverrideKn);

        view.FindControl<Button>("Pb11_MenuBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        Assert.Equal("NAV-MENU", shell.CurrentScreenId); Assert.Equal("MORE", ((NavMenuViewModel)shell.CurrentPageViewModel!).CurrentTier);
        var navView = Assert.IsType<NavMenuView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
        navView.FindControl<Button>("NavMenu_BackCloseBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        navView.FindControl<Button>("NavMenu_BackCloseBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal("PART-01", shell.WorkingPart.PartId); Assert.Equal("B-2", shell.ActiveBendId);
        Assert.True(await shell.LockToOperatorAsync()); Assert.Equal(UserRole.Operator, shell.CurrentRole);
        window.Close();
    }
}
