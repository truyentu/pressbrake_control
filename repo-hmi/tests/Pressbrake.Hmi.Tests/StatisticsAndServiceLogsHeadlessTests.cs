using System.Diagnostics;
using System.IO.Pipes;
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

public sealed class StatisticsAndServiceLogsHeadlessTests
{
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
    public async Task Statistics_EnforcesTruncation_PumpNA_UnpopulatedDash_PartialAndStaleQuality_ResetGates_ConfirmBuffer_RoleDowngrade_AndPb04Isolation_AcrossProfilesAndLanguages()
    {
        Assert.Equal("1.01 h", StatisticsViewModel.FormatHoursTruncated(3_659_999L));
        Assert.Equal("0.00 h", StatisticsViewModel.FormatHoursTruncated(35_999L));
        Assert.Equal("2562047788015.21 h", StatisticsViewModel.FormatHoursTruncated(long.MaxValue));

        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        foreach (string lang in new[] { "VI", "EN" })
        {
            long nowMs = 10_000; string pipe = $"stats-{profile}-{lang}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipe, monoClockMs: () => nowMs);
            server.SeedStatisticsForTest(
                lifetimeBends: 120, periodBaseBends: 95, sessionBends: 7,
                lifetimePowerMs: 3_659_999L, lifetimeRunningMs: 7_259_999L, periodBaseRunningMs: 3_600_000L,
                lifetimeAlarmMs: 180_000L, periodBaseAlarmMs: 0L, incompletePowerLossFlag: true);
            server.Start();

            await using var client = new LocalIpcClient("hmi-stats", pipeName: pipe, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(MakePartDto(), ContractJson.DefaultOptions))).Receipt.Outcome);
            // Raise an active unacknowledged PB12 message via EmergencyStop + ResetFaults to verify PB12 isolation
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"EmergencyStop\\\"}\"}")).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"ResetFaults\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);

            var localizer = new HmiLocalizer(); localizer.SetLanguage(lang);
            using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            var wp = WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-01"));
            wp.CounterMode = "UP"; wp.CounterCurrent = 9; wp.CounterTarget = 25;
            shell.LoadWorkingPart(wp, "B-2");
            Assert.True(shell.IncrementBendCounter("PB04-LOCAL-EVT-1"));
            Assert.Equal(1L, shell.BendCounter);
            Assert.Contains(shell.Messages.AllEvents, m => !m.IsRead);

            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            Assert.Equal((1280, 800), (window.Bounds.Width, window.Bounds.Height));

            // Dirty part on PB01 -> navigate PB01 -> NAV-MENU -> MORE -> SERVICE -> STATISTICS via real UI buttons -> DIRTY_OWNER_BLOCKED -> return preserves dirty part (ST02, ST24, ST30)
            var pb01Dirty = Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel);
            Assert.True(pb01Dirty.EditThickness()); shell.Keypad.SetRawBuffer("3.10"); Assert.True(shell.Keypad.Confirm()); Assert.True(shell.IsPartDirty);

            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb01_SystemMenuBtn"); Dispatcher.UIThread.RunJobs();
            var navView = Assert.IsType<NavMenuView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Click(navView, "NavMenu_Item_NM02"); Dispatcher.UIThread.RunJobs();
            Click(navView, "NavMenu_Item_NM05"); Dispatcher.UIThread.RunJobs();
            Click(navView, "NavMenu_Item_NM09"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("STATISTICS", shell.CurrentScreenId);

            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            var stDirty = Assert.IsType<StatisticsViewModel>(shell.CurrentPageViewModel);
            Assert.False(stDirty.CanResetPeriod); Assert.False(stDirty.BeginResetPreview()); Assert.Equal("DIRTY_OWNER_BLOCKED", stDirty.LastErrorCode);

            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Stats_BackBtn"); Dispatcher.UIThread.RunJobs();
            var navDirtyBack = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            Assert.True(navDirtyBack.BackOrClose()); Assert.True(navDirtyBack.BackOrClose()); Assert.True(navDirtyBack.BackOrClose()); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("PB01", true, 310L, 1L, 9), (shell.CurrentScreenId, shell.IsPartDirty, shell.WorkingPart!.ThicknessTicks, shell.BendCounter, shell.WorkingPart.CounterCurrent));
            Assert.True(await Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel).SavePartAsync()); Assert.False(shell.IsPartDirty);
            Assert.True(await shell.UnlockSetupAsync("2468")); Dispatcher.UIThread.RunJobs();

            // Re-enter STATISTICS cleanly via UI buttons
            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb01_SystemMenuBtn"); Dispatcher.UIThread.RunJobs();
            navView = Assert.IsType<NavMenuView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Click(navView, "NavMenu_Item_NM02"); Dispatcher.UIThread.RunJobs();
            Click(navView, "NavMenu_Item_NM05"); Dispatcher.UIThread.RunJobs();
            Click(navView, "NavMenu_Item_NM09"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("STATISTICS", shell.CurrentScreenId);

            var st = Assert.IsType<StatisticsViewModel>(shell.CurrentPageViewModel);
            var stView = Assert.IsType<StatisticsView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            // Verify 8 metric rows, truncated hours, Pump = N/A, unpopulated = "—" (never "0.00 h"), PARTIAL warning
            Assert.Equal(8, st.Metrics.Count);
            Assert.Equal(("PARTIAL", true), (st.OverallQuality, st.HasIncompleteWarning));
            Assert.Contains("PARTIAL", stView.FindControl<TextBlock>("Stats_QualityBadge")!.Text!);
            Assert.NotNull(stView.FindControl<Control>("Stats_ProvenanceBanner"));
            Assert.NotNull(stView.FindControl<Control>("Stats_MetricsPanel"));
            Assert.NotNull(stView.FindControl<Control>("Stats_Row_bends"));
            Assert.NotNull(stView.FindControl<Control>("Stats_Row_pumpMs"));

            var bendsRow = st.GetMetric("bends")!;
            Assert.Equal(("120", "25", "7"), (bendsRow.LifetimeText, bendsRow.PeriodText, bendsRow.SessionText));
            var powerRow = st.GetMetric("poweredMs")!;
            Assert.Equal(("1.01 h", "—", "—"), (powerRow.LifetimeText, powerRow.PeriodText, powerRow.SessionText));
            var pumpRow = st.GetMetric("pumpMs")!;
            Assert.Equal(("N/A", "N/A", "N/A", "N/A", false), (pumpRow.LifetimeText, pumpRow.PeriodText, pumpRow.SessionText, pumpRow.Quality, pumpRow.ResettablePeriod));
            var runRow = st.GetMetric("runningMs")!;
            Assert.Equal(("—", "1.01 h", "—"), (runRow.LifetimeText, runRow.PeriodText, runRow.SessionText));
            var alarmRow = st.GetMetric("alarmMs")!;
            Assert.Equal(("—", "0.05 h", "—"), (alarmRow.LifetimeText, alarmRow.PeriodText, alarmRow.SessionText));
            foreach (string unpop in new[] { "manualMs", "programMs", "autoMs" })
            {
                var r = st.GetMetric(unpop)!;
                Assert.Equal(("—", "—", "—", "UNKNOWN"), (r.LifetimeText, r.PeriodText, r.SessionText, r.Quality));
            }

            // Detail modal for pumpMs shows servo-electric adaptation note; Close button & Escape close modal without leaving page
            Click(stView, "Stats_DetailBtn_pumpMs"); Dispatcher.UIThread.RunJobs();
            Assert.True(stView.FindControl<Border>("Stats_DetailModal")!.IsVisible);
            Assert.Contains("N/A", stView.FindControl<TextBlock>("Stats_DetailBodyText")!.Text!);
            Assert.False(shell.OpenMessagesFromBanner());
            Click(stView, "Stats_CloseDetailBtn"); Dispatcher.UIThread.RunJobs();
            Assert.False(st.IsDetailOpen);
            Assert.True(st.SelectMetric("bends")); Dispatcher.UIThread.RunJobs();
            PressEsc(window); Dispatcher.UIThread.RunJobs();
            Assert.False(st.IsDetailOpen); Assert.Equal("STATISTICS", shell.CurrentScreenId);

            // Operator & Setup gated from Reset Period (ST24)
            Assert.False(st.CanResetPeriod);
            Assert.False(stView.FindControl<Button>("Stats_OpenResetPreviewBtn")!.IsEnabled);
            Assert.False(st.BeginResetPreview()); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, st.LastErrorCode);
            Assert.True(await shell.LockToOperatorAsync()); Dispatcher.UIThread.RunJobs();
            Assert.False(st.CanResetPeriod); Assert.False(st.BeginResetPreview()); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, st.LastErrorCode);

            // Disconnect & > 3,000 ms staleness -> STALE quality & reset locked (ST15)
            client.MarkDisconnected(); Dispatcher.UIThread.RunJobs();
            Assert.Equal("STALE", st.OverallQuality); Assert.False(st.CanResetPeriod);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted); Dispatcher.UIThread.RunJobs();

            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            nowMs += 3_500; stView.Refresh();
            Assert.Equal((true, "STALE", false), (st.IsStale, st.OverallQuality, st.CanResetPeriod));
            Assert.False(st.BeginResetPreview()); Assert.Equal("STATISTICS_STALE", st.LastErrorCode);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            Assert.False(st.IsStale); Assert.True(st.CanResetPeriod);

            // Preview -> SnapshotRevision advance invalidates preview with PREVIEW_SCOPE_CHANGED (ST25)
            Click(stView, "Stats_OpenResetPreviewBtn"); Dispatcher.UIThread.RunJobs();
            Assert.True(st.IsResetPreviewOpen);
            Assert.Contains(shell.SessionEpoch, st.PreviewSummaryText);
            Assert.DoesNotContain("pumpMs", st.PreviewSummaryText);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, "PREVIEW_SCOPE_CHANGED"), (st.IsResetPreviewOpen, st.LastErrorCode));

            // Re-open Preview -> wrong confirmation "reset" preserves raw buffer & CONFIRMATION_MISMATCH (ST25)
            Click(stView, "Stats_OpenResetPreviewBtn"); Dispatcher.UIThread.RunJobs();
            Assert.True(st.IsResetPreviewOpen);
            Assert.True(stView.FindControl<Border>("Stats_ResetPreviewModal")!.IsVisible);
            Assert.False(shell.OpenMessagesFromBanner());
            Assert.False(await shell.SwitchMachineProfileAsync(profile == MachineProfileKind.SingleY ? "Y1Y2" : "Y"));

            stView.FindControl<TextBox>("Stats_ConfirmInputBox")!.Text = "reset"; Dispatcher.UIThread.RunJobs();
            Click(stView, "Stats_ConfirmResetBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("CONFIRMATION_MISMATCH", "reset", true), (st.LastErrorCode, stView.FindControl<TextBox>("Stats_ConfirmInputBox")!.Text, st.IsResetPreviewOpen));
            Assert.Equal("25", st.GetMetric("bends")!.PeriodText);

            // VI/EN toggle preserves raw confirmation buffer & preview modal (ST31)
            localizer.SetLanguage(lang == "VI" ? "EN" : "VI"); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("reset", true), (st.ConfirmationInput, st.IsResetPreviewOpen));
            localizer.SetLanguage(lang); Dispatcher.UIThread.RunJobs();

            // Role downgrade during preview cancels preview (ST28)
            Assert.True(await shell.LockToOperatorAsync()); Dispatcher.UIThread.RunJobs();
            Assert.False(st.IsResetPreviewOpen);
            Assert.False(stView.FindControl<Border>("Stats_ResetPreviewModal")!.IsVisible);

            // Re-unlock Service -> Running machine & UNKNOWN outcome gates block reset -> Stopped -> "RESET" commits & zeroes Period while preserving Lifetime, Session, IncompleteFlag, PB04 & PB12 (ST23-ST27)
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            shell.SetMachineStoppedForSession(false); Dispatcher.UIThread.RunJobs();
            Assert.False(st.CanResetPeriod); Assert.False(st.BeginResetPreview()); Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, st.LastErrorCode);
            shell.SetMachineStoppedForSession(true); Dispatcher.UIThread.RunJobs();

            Click(stView, "Stats_OpenResetPreviewBtn"); Dispatcher.UIThread.RunJobs();
            Click(stView, "Stats_CancelResetBtn"); Dispatcher.UIThread.RunJobs();
            Assert.False(st.IsResetPreviewOpen); Assert.Equal("25", st.GetMetric("bends")!.PeriodText);

            server.SimulateUnknownNextCommand = true;
            Click(stView, "Stats_OpenResetPreviewBtn"); Dispatcher.UIThread.RunJobs();
            stView.FindControl<TextBox>("Stats_ConfirmInputBox")!.Text = "RESET"; Dispatcher.UIThread.RunJobs();
            Click(stView, "Stats_ConfirmResetBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("UNKNOWN", true, false, "25"), (st.UiPhase, shell.HasPendingUnknown, st.CanResetPeriod, st.GetMetric("bends")!.PeriodText));
            foreach (string ut in client.PendingUnknownTokens.ToArray()) _ = await client.InspectOperationAsync(ut);
            Dispatcher.UIThread.RunJobs();
            Assert.False(shell.HasPendingUnknown);

            Click(stView, "Stats_OpenResetPreviewBtn"); Dispatcher.UIThread.RunJobs();
            stView.FindControl<TextBox>("Stats_ConfirmInputBox")!.Text = "RESET"; Dispatcher.UIThread.RunJobs();
            Click(stView, "Stats_ConfirmResetBtn"); await WaitIdleAsync(shell);
            Assert.False(st.IsResetPreviewOpen); Assert.Null(st.LastErrorCode);
            Assert.Equal(("120", "0", "7"), (st.GetMetric("bends")!.LifetimeText, st.GetMetric("bends")!.PeriodText, st.GetMetric("bends")!.SessionText));
            Assert.Equal(("1.01 h", "0.00 h", "0.00 h", true),
                (st.GetMetric("poweredMs")!.LifetimeText, st.GetMetric("runningMs")!.PeriodText, st.GetMetric("alarmMs")!.PeriodText, st.HasIncompleteWarning));
            Assert.Equal((1L, 9, false), (shell.BendCounter, shell.WorkingPart!.CounterCurrent, shell.IsPartDirty));
            Assert.Contains(shell.Messages.AllEvents, m => !m.IsRead);

            // Simulated reboot resets SessionBends to 0 while preserving LifetimeBends (ST21); long.MaxValue overflow sets IncompletePowerLossFlag without wrapping (ST13, ST22)
            server.SimulateReboot();
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("120", "0", "0"), (st.GetMetric("bends")!.LifetimeText, st.GetMetric("bends")!.PeriodText, st.GetMetric("bends")!.SessionText));

            server.SeedStatisticsForTest(long.MaxValue, long.MaxValue - 1, 0, 1_000L, incompletePowerLossFlag: false);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"DownBend\\\"}\"}")).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
            for (int t = 0; t < 4; t++) Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((long.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture), true), (st.GetMetric("bends")!.LifetimeText, st.HasIncompleteWarning));

            // Back button returns cleanly to caller preserving WorkingPart, ActiveBendId, Shell.BendCounter, and PB12 unread state (ST30)
            Click(stView, "Stats_BackBtn"); Dispatcher.UIThread.RunJobs();
            var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("SERVICE", nav.CurrentTier);
            Assert.True(nav.BackOrClose()); Assert.True(nav.BackOrClose()); Assert.True(nav.BackOrClose()); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("PB01", "PART-01", "B-2", 1L, 9), (shell.CurrentScreenId, shell.WorkingPart.PartId, shell.ActiveBendId, shell.BendCounter, shell.WorkingPart.CounterCurrent));
            Assert.Contains(shell.Messages.AllEvents, m => !m.IsRead);
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ServiceLogs_EnforcesRestrictedGate_Paging_Filters_InvalidUtcRange_SelectionClear_Detail_Pb12ReadOnlyProxy_ProtectedDelete_Rotate_RamExport_RoleRevoke_AndInFlightEscape_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        foreach (string lang in new[] { "VI", "EN" })
        {
            long nowMs = 20_000; string pipe = $"logs-{profile}-{lang}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipe, monoClockMs: () => nowMs);
            for (int b = 0; b < 60; b++) _ = server.AppendDiagnosticLogForTest($"BULK_{b:D2}", "INFO", "BULK", $"Bulk telemetry #{b}", "2026-11-20T08:45:00Z", isProtected: false);
            long secretSeq = server.AppendDiagnosticLogForTest("CUSTOM_DIAG", "WARN", "COLLECTOR", @"Raw setupPin=2468 C:/secret \\server\share C:\Users\Admin\secret.txt token:DEV-SVC-KEY-01 <tag>", "2026-11-20T09:00:00Z", isProtected: false);
            Assert.True(secretSeq > 0);
            server.Start();

            await using var client = new LocalIpcClient("hmi-logs", pipeName: pipe, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(MakePartDto(), ContractJson.DefaultOptions))).Receipt.Outcome);
            // Trigger an active unacknowledged PB12 server message ("MSG-0001") then clear fault
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"EmergencyStop\\\"}\"}")).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"ResetFaults\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
            string activeMsgId = client.LatestSnapshot!.Messages[0].MessageId;

            var localizer = new HmiLocalizer(); localizer.SetLanguage(lang);
            using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-01")), "B-2");
            Assert.True(shell.IncrementBendCounter("PB04-LOGS-EVT-1"));
            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));

            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            // Navigate PB01 -> NAV-MENU -> NM02 (MORE) -> NM05 (SERVICE) -> NM10 (SERVICE-LOGS)
            Click((Control)window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child!, "Pb01_SystemMenuBtn"); Dispatcher.UIThread.RunJobs();
            var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
            Assert.True(nav.SelectItem("NM02")); Assert.True(nav.SelectItem("NM05")); Assert.True(nav.SelectItem("NM10")); Dispatcher.UIThread.RunJobs();
            Assert.Equal("SERVICE-LOGS", shell.CurrentScreenId);

            var sl = Assert.IsType<ServiceLogsViewModel>(shell.CurrentPageViewModel);
            var slView = Assert.IsType<ServiceLogsView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            // 1) Restricted panel for Setup & Operator (SL03)
            Assert.True(sl.IsRestricted);
            Assert.True(slView.FindControl<Border>("ServiceLogs_RestrictedPanel")!.IsVisible);
            Assert.False(slView.FindControl<Border>("ServiceLogs_WorkspacePanel")!.IsVisible);
            Assert.False(await sl.RefreshAsync()); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, sl.LastErrorCode);

            Assert.True(await shell.LockToOperatorAsync()); Dispatcher.UIThread.RunJobs();
            Assert.True(sl.IsRestricted);
            Assert.True(slView.FindControl<Border>("ServiceLogs_RestrictedPanel")!.IsVisible);
            Assert.False(await sl.ExportFilteredAsync()); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, sl.LastErrorCode);

            // 2) Unlock Service -> Workspace visible -> 6-row paging + ingress redaction verified (SL07-SL10)
            Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01")); Dispatcher.UIThread.RunJobs();
            Assert.False(sl.IsRestricted);
            Assert.False(slView.FindControl<Border>("ServiceLogs_RestrictedPanel")!.IsVisible);
            Assert.True(slView.FindControl<Border>("ServiceLogs_WorkspacePanel")!.IsVisible);

            Click(slView, "ServiceLogs_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.Equal(6, sl.VisibleItems.Count);
            Assert.True(sl.TotalMatched >= 70);
            Assert.Equal(0, sl.PageIndex);
            var redactedRow = Assert.Single(sl.VisibleItems, r => r.SequenceId == secretSeq);
            Assert.DoesNotContain(@"C:\Users", redactedRow.RedactedSummary);
            Assert.DoesNotContain("C:/secret", redactedRow.RedactedSummary);
            Assert.DoesNotContain(@"\\server\share", redactedRow.RedactedSummary);
            Assert.DoesNotContain("2468", redactedRow.RedactedSummary);
            Assert.DoesNotContain("DEV-SVC-KEY-01", redactedRow.RedactedSummary);
            Assert.DoesNotContain("<tag>", redactedRow.RedactedSummary);

            // int.MaxValue pageIndex safety on MockIpcServer (no integer overflow)
            var maxPageRes = await client.SendCommandAsync("ServiceLogsQuery", "{\"pageIndex\":2147483647,\"pageSize\":6}");
            Assert.Equal(OperationOutcome.Committed, maxPageRes.Receipt.Outcome);
            var maxPageWire = JsonSerializer.Deserialize<ServiceLogQueryWire>(maxPageRes.ValidationErrors.Single(e => e.StartsWith("DATA:", StringComparison.Ordinal))[5..], new JsonSerializerOptions(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true })!;
            Assert.Empty(maxPageWire.Items);

            // Collector / snapshot activity indicator & stable >64-row paging without late append sliding into pages or export (SL08, SL10, SL29)
            _ = server.AppendDiagnosticLogForTest("LATE_EVENT", "INFO", "IPC", "Appended after snapshot read", "2026-11-20T09:05:00Z");
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
            Dispatcher.UIThread.RunJobs();
            Assert.True(sl.HasNewerCollectorActivity);
            Assert.DoesNotContain(sl.VisibleItems, r => r.Code == "LATE_EVENT");

            for (int p = 0; p < 11; p++) { Click(slView, "ServiceLogs_NextPageBtn"); Dispatcher.UIThread.RunJobs(); }
            Assert.Equal(11, sl.PageIndex); Assert.NotEmpty(sl.VisibleItems); Assert.True(sl.HasNewerCollectorActivity);
            Assert.DoesNotContain(sl.VisibleItems, r => r.Code == "LATE_EVENT");

            Click(slView, "ServiceLogs_ExportBtn"); await WaitIdleAsync(shell);
            Assert.DoesNotContain("LATE_EVENT", sl.ExportedJsonPreview!);

            // Filter change while on page > 0 resets PageIndex to 0 (never -1) without extra IPC call
            slView.FindControl<TextBox>("ServiceLogs_SearchBox")!.Text = "BULK_"; Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, sl.PageIndex);
            slView.FindControl<TextBox>("ServiceLogs_SearchBox")!.Text = string.Empty; Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, sl.PageIndex); Assert.Equal(6, sl.VisibleItems.Count);

            // 3) Selection by SequenceId via row button + Detail modal + UNKNOWN clock display + Selection clear when hidden by filter (SL05, SL11, SL13, SL14)
            Click(slView, $"ServiceLogs_Row_{secretSeq}"); Dispatcher.UIThread.RunJobs();
            Assert.Equal(secretSeq, sl.SelectedSequenceId);
            Click(slView, "ServiceLogs_DetailBtn"); Dispatcher.UIThread.RunJobs();
            Assert.True(sl.IsDetailOpen);
            Assert.Contains($"DEMO:COLLECTOR:", sl.FormatRecordId(sl.SelectedRecord!));
            PressEsc(window); Dispatcher.UIThread.RunJobs();
            Assert.False(sl.IsDetailOpen); Assert.Equal("SERVICE-LOGS", shell.CurrentScreenId);

            slView.FindControl<TextBox>("ServiceLogs_SearchBox")!.Text = "CLOCK_UNVERIFIED"; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.Null(sl.SelectedSequenceId); // cleared because secretSeq is hidden!
            var unkTimeRow = Assert.Single(sl.VisibleItems);
            Assert.Equal(("UNKNOWN", "— (UNKNOWN)", "UNKNOWN"), (unkTimeRow.RecordedUtc, ServiceLogsViewModel.FormatRecordedUtc(unkTimeRow), ServiceLogsViewModel.GetClockQuality(unkTimeRow)));

            // 4) Valid UTC range excludes UNKNOWN-time records; Invalid/reversed UTC range retains raw inputs & previous snapshot (SL09, SL12)
            slView.FindControl<TextBox>("ServiceLogs_SearchBox")!.Text = string.Empty;
            slView.FindControl<TextBox>("ServiceLogs_FromUtcBox")!.Text = "2026-11-20T08:00:00Z";
            slView.FindControl<TextBox>("ServiceLogs_ToUtcBox")!.Text = "2026-11-20T09:10:00Z"; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.Null(sl.LastErrorCode);
            Assert.True(sl.ExcludedUnknownUtcCount >= 1);
            Assert.Contains("UnkExcluded:", slView.FindControl<TextBlock>("ServiceLogs_MetaText")!.Text!);
            Assert.All(sl.VisibleItems, r => Assert.NotEqual("UNKNOWN", r.RecordedUtc));
            int countBeforeBadRange = sl.VisibleItems.Count;

            slView.FindControl<TextBox>("ServiceLogs_FromUtcBox")!.Text = "2026-11-20T10:00:00Z";
            slView.FindControl<TextBox>("ServiceLogs_ToUtcBox")!.Text = "2026-11-20T08:00:00Z"; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("INVALID_UTC_RANGE", "STALE_INVALID_FILTER", countBeforeBadRange), (sl.LastErrorCode, sl.SnapshotQuality, sl.VisibleItems.Count));
            Assert.Equal(("2026-11-20T10:00:00Z", "2026-11-20T08:00:00Z"),
                (slView.FindControl<TextBox>("ServiceLogs_FromUtcBox")!.Text, slView.FindControl<TextBox>("ServiceLogs_ToUtcBox")!.Text));

            // VI/EN toggle preserves raw filter/UTC buffers & cached snapshot (SL33)
            localizer.SetLanguage(lang == "VI" ? "EN" : "VI"); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("2026-11-20T10:00:00Z", "2026-11-20T08:00:00Z", countBeforeBadRange), (sl.FromUtcInput, sl.ToUtcInput, sl.VisibleItems.Count));
            localizer.SetLanguage(lang); Dispatcher.UIThread.RunJobs();

            slView.FindControl<TextBox>("ServiceLogs_FromUtcBox")!.Text = string.Empty;
            slView.FindControl<TextBox>("ServiceLogs_ToUtcBox")!.Text = string.Empty; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_RefreshBtn"); await WaitIdleAsync(shell);

            // SourceFilter UI control ("ServiceLogs_SourceBox") preserved across VI/EN & wiped on role revoke
            slView.FindControl<TextBox>("ServiceLogs_SourceBox")!.Text = "SAFETY"; Dispatcher.UIThread.RunJobs();
            var protectedRow = Assert.Single(sl.VisibleItems, r => r.Code == "SAFETY_LATCH");
            localizer.SetLanguage(lang == "VI" ? "EN" : "VI"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("SAFETY", slView.FindControl<TextBox>("ServiceLogs_SourceBox")!.Text);
            localizer.SetLanguage(lang); Dispatcher.UIThread.RunJobs();
            slView.FindControl<TextBox>("ServiceLogs_SourceBox")!.Text = string.Empty; Dispatcher.UIThread.RunJobs();

            // 5) Read-only PB12 Context Proxy: NONE, UNRESOLVED, RESOLVED_READONLY leaving PB12 unread/untouched (SL02, SL15-SL16)
            Assert.True(sl.OpenPb12ContextProxy(null)); Assert.Equal("NONE", sl.Pb12ProxyStatus); sl.ClosePb12ContextProxy();
            Assert.True(sl.OpenPb12ContextProxy("MSG-MISSING-999")); Assert.Equal("UNRESOLVED", sl.Pb12ProxyStatus); sl.ClosePb12ContextProxy();
            slView.FindControl<TextBox>("ServiceLogs_Pb12RefBox")!.Text = activeMsgId; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_Pb12ProxyBtn"); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("RESOLVED_READONLY", activeMsgId), (sl.Pb12ProxyStatus, sl.Pb12ProxyRecord!.MessageId));
            PressEsc(window); Dispatcher.UIThread.RunJobs();
            Assert.False(sl.IsPb12ProxyOpen);
            Assert.False(shell.LatestSnapshot!.Messages.Single(m => m.MessageId == activeMsgId).Acknowledged);
            Assert.Contains(shell.Messages.AllEvents, m => !m.IsRead);

            // 6) Protected entry delete rejected (LOG_ENTRY_PROTECTED SL22); Unprotected entry delete with "DELETE" (SL23-SL25)
            slView.FindControl<ComboBox>("ServiceLogs_SeverityCombo")!.SelectedItem = "FATAL"; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.True(sl.SelectRecord(protectedRow.SequenceId));
            Click(slView, "ServiceLogs_DeletePreviewBtn"); Dispatcher.UIThread.RunJobs();
            slView.FindControl<TextBox>("ServiceLogs_DeleteConfirmBox")!.Text = "delete"; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_ConfirmDeleteBtn"); await WaitIdleAsync(shell);
            Assert.Equal(("CONFIRMATION_MISMATCH", "delete"), (sl.LastErrorCode, slView.FindControl<TextBox>("ServiceLogs_DeleteConfirmBox")!.Text));

            slView.FindControl<TextBox>("ServiceLogs_DeleteConfirmBox")!.Text = "DELETE"; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_ConfirmDeleteBtn"); await WaitIdleAsync(shell);
            Assert.Equal("LOG_ENTRY_PROTECTED", sl.LastErrorCode);
            Assert.Contains(sl.VisibleItems, r => r.SequenceId == protectedRow.SequenceId);
            sl.CancelDeletePreview();

            slView.FindControl<ComboBox>("ServiceLogs_SeverityCombo")!.SelectedItem = string.Empty; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.True(sl.SelectRecord(secretSeq));
            Click(slView, "ServiceLogs_DeletePreviewBtn"); Dispatcher.UIThread.RunJobs();
            slView.FindControl<TextBox>("ServiceLogs_DeleteConfirmBox")!.Text = "DELETE"; Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_ConfirmDeleteBtn"); await WaitIdleAsync(shell);
            Assert.Null(sl.LastErrorCode);
            Assert.DoesNotContain(sl.VisibleItems, r => r.SequenceId == secretSeq);

            // 7) Rotate keeping newest 2 unprotected explicit-UTC entries while preserving protected & UNKNOWN-UTC entries (SL21-SL22)
            Assert.True(sl.BeginRotatePreview(2)); Dispatcher.UIThread.RunJobs();
            Click(slView, "ServiceLogs_ConfirmRotateBtn"); await WaitIdleAsync(shell);
            Assert.True(sl.LastPurgedCount > 0);

            // 8) RAM JSON Export DEMO_SERVICE_LOGS/1 with redacted == true & 0 host files written (SL29-SL30)
            Click(slView, "ServiceLogs_ExportBtn"); await WaitIdleAsync(shell);
            Assert.Equal(ServiceLogsViewModel.ExportAliasUri, sl.ExportAlias);
            Assert.Contains("DEMO_SERVICE_LOGS/1", slView.FindControl<TextBlock>("ServiceLogs_ExportPreviewText")!.Text!);
            var exported = JsonSerializer.Deserialize<ServiceLogExportWire>(sl.ExportedJsonPreview!, new JsonSerializerOptions(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true })!;
            Assert.Equal(("DEMO_SERVICE_LOGS/1", true, "PB-MOCK-01"), (exported.Schema, exported.Redacted, exported.MachineId));
            Assert.Contains(exported.Items, r => r.Code == "BOOT_INIT"); // protected oldest survived rotate!
            Assert.Contains(exported.Items, r => r.Code == "SAFETY_LATCH"); // protected survived rotate!
            Assert.Contains(exported.Items, r => r.RecordedUtc == "UNKNOWN"); // UNKNOWN-UTC survived rotate!
            Assert.Empty(Directory.GetFiles(server.GetZoneDirectory(TransferZoneKind.Local)));

            // 8b) Capacity 256 overflow tracks DroppedCount & FULL_LOSS_WARNING, blocks Delete (LOG_STORAGE_FULL) while allowing Rotate (SL19, SL28)
            while (server.AppendDiagnosticLogForTest("FILL_CAP", "INFO", "COLLECTOR", "Capacity fill", "2026-11-20T10:00:00Z") > 0) { }
            Assert.Equal(-1L, server.AppendDiagnosticLogForTest("OVERFLOW_1", "WARN", "COLLECTOR", "Dropped 1", "2026-11-20T10:01:00Z"));
            Click(slView, "ServiceLogs_RefreshBtn"); await WaitIdleAsync(shell);
            Assert.Equal((true, 2L, "FULL_LOSS_WARNING"), (sl.IsBufferFull, sl.DroppedCount, sl.SnapshotQuality));
            Assert.True(sl.SelectRecord(sl.VisibleItems[0].SequenceId));
            Assert.False(sl.BeginDeleteSelected()); Assert.Equal("LOG_STORAGE_FULL", sl.LastErrorCode);
            Assert.True(sl.BeginRotatePreview(3)); sl.CancelRotatePreview();
            slView.FindControl<TextBox>("ServiceLogs_SourceBox")!.Text = "IPC"; Dispatcher.UIThread.RunJobs();

            // 9) Role revoke wipes cached records, selection, filters (including SourceBox), and export JSON immediately (SL31)
            Assert.True(await shell.LockToOperatorAsync()); Dispatcher.UIThread.RunJobs();
            Assert.True(sl.IsRestricted);
            Assert.Empty(sl.VisibleItems); Assert.Null(sl.SelectedSequenceId); Assert.Null(sl.ExportedJsonPreview); Assert.Null(sl.ExportAlias);
            Assert.Equal(string.Empty, slView.FindControl<TextBox>("ServiceLogs_SourceBox")!.Text);

            // 10) Return to PB01 preserving WorkingPart, ActiveBendId, Shell.BendCounter & PB12 state (SL32)
            Click(slView, "ServiceLogs_BackBtn"); Dispatcher.UIThread.RunJobs();
            nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel); Assert.Equal("SERVICE", nav.CurrentTier);
            Assert.True(nav.BackOrClose()); Assert.True(nav.BackOrClose()); Assert.True(nav.BackOrClose()); Dispatcher.UIThread.RunJobs();
            Assert.Equal(("PB01", "PART-01", "B-2", 1L), (shell.CurrentScreenId, shell.WorkingPart!.PartId, shell.ActiveBendId, shell.BendCounter));
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ServiceLogs_InFlightRead_SurvivesEscapeBackAndRoleRevoke_WithoutCancellingSharedIpcStream()
    {
        long nowMs = 5_000; string pipe = $"logs-race-{Guid.NewGuid():N}";
        TaskCompletionSource? gate = null;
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
                    string Snap() => JsonSerializer.Serialize(new FullStateSnapshotDto("PB-LOG-RACE", rev, "boot-lr1", new("PB-LOG-RACE", MachineProfileKind.SingleY, 1, 6.0, 1000.0, ["Y1", "X"], 100.0, 0.0, -1, null, null, null), new("s1", role, false, null, role == UserRole.Service), "VI", "AUTO", false, null, [], [], [], [], [], null, new(1, 1, nowMs, nowMs, "VALID_SIM", "Idle", true, [new("Y1", 100, 100, "VALID_SIM"), new("X", 50, 50, "VALID_SIM")]), new(0, 0, 0, 0, 0, 0, false), new("NO_SCHEMA", "DEMO", 1000, "A", false, "OPEN", [])), ContractJson.DefaultOptions);
                    if (f.Kind == IpcFrameKind.HandshakeRequest) await MockIpcServer.WriteFrameAsync(srv, new(IpcFrameKind.HandshakeResponse, seq++, JsonSerializer.Serialize(new HandshakeResponse(true, null, ProtocolVersion.Current, "lease-1", "boot-lr1", rev, Snap(), []), ContractJson.DefaultOptions)), cts.Token);
                    else if (f.Kind == IpcFrameKind.HeartbeatPing) await MockIpcServer.WriteFrameAsync(srv, new(IpcFrameKind.HeartbeatPong, seq++, JsonSerializer.Serialize(new HeartbeatPong("lease-1", nowMs, "boot-lr1"), ContractJson.DefaultOptions)), cts.Token);
                    else if (f.Kind == IpcFrameKind.CommandEnvelope)
                    {
                        var cmd = JsonSerializer.Deserialize<CommandEnvelope>(f.PayloadJson, ContractJson.DefaultOptions)!;
                        if (cmd.Action == "ServiceLogsQuery" && gate is { } g) await g.Task;
                        string qJson = "DATA:" + JsonSerializer.Serialize(new ServiceLogQueryWire([new(1, "2026-11-20T08:00:00Z", "BOOT_INIT", "INFO", "BOOT", "Boot ok")], 1, 0, 6, false, 0), ContractJson.DefaultOptions);
                        await MockIpcServer.WriteFrameAsync(srv, new(IpcFrameKind.CommandResult, seq++, JsonSerializer.Serialize(new CommandResult(new(cmd.Token, OperationOutcome.Committed, cmd.ExpectedRevision, rev, "sha256:ok"), rev, Snap(), cmd.Action == "ServiceLogsQuery" ? [qJson] : []), ContractJson.DefaultOptions)), cts.Token);
                    }
                }
            }
        });

        try
        {
            await using var client = new LocalIpcClient("hmi-logs-race", pipeName: pipe, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
            Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            Assert.True(shell.NavigateTo("SERVICE-LOGS")); Dispatcher.UIThread.RunJobs();
            var sl1 = Assert.IsType<ServiceLogsViewModel>(shell.CurrentPageViewModel);
            gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool> pendingRead = sl1.RefreshAsync();
            Assert.True(sl1.IsPendingRead);
            PressEsc(window); Dispatcher.UIThread.RunJobs();
            Assert.Equal("PB01", shell.CurrentScreenId);
            gate.SetResult();
            Assert.False(await pendingRead);
            await WaitIdleAsync(shell);
            Assert.False(shell.IsCoreDisconnected); Assert.Empty(client.PendingUnknownTokens);

            Assert.True(shell.NavigateTo("SERVICE-LOGS")); Dispatcher.UIThread.RunJobs();
            var sl2 = Assert.IsType<ServiceLogsViewModel>(shell.CurrentPageViewModel);
            gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool> pendingRevokeRead = sl2.RefreshAsync();
            shell.SetRoleForSession(UserRole.Operator); Dispatcher.UIThread.RunJobs();
            gate.SetResult();
            Assert.False(await pendingRevokeRead);
            await WaitIdleAsync(shell);
            Assert.Empty(sl2.VisibleItems);
            Assert.False(shell.IsCoreDisconnected);
            window.Close();
        }
        finally { cts.Cancel(); try { await serverLoop; } catch { } }
    }
}
