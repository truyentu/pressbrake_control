using System.Globalization;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Features.MachineSettings;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class MachineSettingsStage2ReviewTests
{
    private static readonly JsonSerializerOptions WireJson = new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };
    private static T ParseData<T>(CommandResult r) =>
        JsonSerializer.Deserialize<T>(r.ValidationErrors.First(e => e.StartsWith("DATA:", StringComparison.Ordinal))[5..], WireJson)!;

    [AvaloniaFact]
    public async Task SyncNum_PreservesUpTo6DecimalPrecision_AcrossFreshViewAndRefresh()
    {
        long nowMs = 5_000; string pipe = $"ms-s2-num-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-S2-01", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-s2-01", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        var vm = new ParametersQuitViewModel(shell, "PARAMETERS");
        Assert.True(shell.NavigateTo("PARAMETERS-QUIT", vm, pushReturnTicket: false));
        Assert.True(await vm.MachineSettings.OpenSectionAsync("CALIB"));
        vm.MachineSettings.MutateState(s => s.DraftCalib = s.DraftCalib with { NoScaleComplianceMmPerTon = 0.0125, InPositionWindowMm = 0.0025 });

        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
        var view = Assert.IsType<ParametersQuitView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
        view.Refresh();
        Assert.Equal("0.0125", view.FindControl<TextBox>("Ms_Calib_ComplianceBox")!.Text);
        Assert.Equal("0.0025", view.FindControl<TextBox>("Ms_Calib_InPosWinBox")!.Text);
        window.Close();
    }

    [AvaloniaFact]
    public async Task OpenSection_And_PreviewDiff_EnforcePendingRead_Unknown_Disposed_And_PreviewPinBinding()
    {
        long nowMs = 6_000; string pipe = $"ms-s2-pin-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-S2-02", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-s2-02", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        var vm = new ParametersQuitViewModel(shell, "PARAMETERS");
        Assert.True(shell.NavigateTo("PARAMETERS-QUIT", vm, pushReturnTicket: false));

        // 1. OpenSectionAsync Unknown leaves ActiveSection == OVERVIEW & sets UiPhase == UNKNOWN
        server.SimulateUnknownNextCommand = true;
        Assert.False(await vm.MachineSettings.OpenSectionAsync("DRIVE"));
        Assert.Equal("OVERVIEW", vm.MachineSettings.ActiveSection);
        Assert.Equal(("UNKNOWN", "OPERATION_OUTCOME_UNKNOWN"), (vm.UiPhase, vm.LastErrorCode));
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));

        // 2. OpenSectionAsync tracks IsPendingRead & blocks concurrent OpenSectionAsync without mutating ActiveSection
        server.SimulatedCommandDelayMs = 80;
        var openTask = vm.MachineSettings.OpenSectionAsync("DRIVE");
        Assert.True(vm.IsPendingRead && vm.MachineSettings.IsPendingRead && vm.HasActiveModalOrDirty);
        Assert.Equal("OVERVIEW", vm.MachineSettings.ActiveSection);
        Assert.False(await vm.MachineSettings.OpenSectionAsync("CALIB"));
        Assert.Equal(("IO_BUSY", "OVERVIEW"), (vm.LastErrorCode, vm.MachineSettings.ActiveSection));
        Assert.True(await openTask);
        Assert.Equal(("DRIVE", false), (vm.MachineSettings.ActiveSection, vm.IsPendingRead));
        server.SimulatedCommandDelayMs = 0;

        // 3. Disposed owner during OpenSectionAsync aborts without mutating ActiveSection
        vm.MachineSettings.BackToOverview();
        var tempVm = new ParametersQuitViewModel(shell, "PARAMETERS");
        server.SimulatedCommandDelayMs = 60;
        var dispOpen = tempVm.MachineSettings.OpenSectionAsync("CALIB");
        tempVm.Dispose();
        Assert.False(await dispOpen);
        Assert.Equal("OVERVIEW", tempVm.MachineSettings.State.ActiveSection);
        server.SimulatedCommandDelayMs = 0;

        // 4. PreviewDiffAsync Unknown sets UiPhase == UNKNOWN without opening preview
        Assert.True(await vm.MachineSettings.OpenSectionAsync("DRIVE"));
        vm.MachineSettings.MutateState(s => s.DraftDrive = s.DraftDrive with { BendingLengthMm = 2600 });
        server.SimulateUnknownNextCommand = true;
        Assert.False(await vm.MachineSettings.PreviewDiffAsync());
        Assert.False(vm.MachineSettings.IsDiffPreviewOpen);
        Assert.Equal(("UNKNOWN", "OPERATION_OUTCOME_UNKNOWN"), (vm.UiPhase, vm.LastErrorCode));
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Assert.True(await vm.MachineSettings.OpenSectionAsync("DRIVE"));
        vm.MachineSettings.MutateState(s => s.DraftDrive = s.DraftDrive with { BendingLengthMm = 2600 });

        // 5. Draft mutation while in-flight PreviewDiffAsync fails with PREVIEW_BINDING_CHANGED
        server.SimulatedCommandDelayMs = 80;
        var pvInFlight = vm.MachineSettings.PreviewDiffAsync();
        Assert.True(vm.IsPendingRead);
        vm.MachineSettings.MutateState(s => s.DraftDrive = s.DraftDrive with { BendingLengthMm = 2650 });
        Assert.False(await pvInFlight);
        Assert.Equal((false, "PREVIEW_BINDING_CHANGED"), (vm.MachineSettings.IsDiffPreviewOpen, vm.LastErrorCode));
        server.SimulatedCommandDelayMs = 0;

        // 6. Underlying draft or session binding change after PreviewDiffAsync invalidates with PREVIEW_BINDING_CHANGED
        Assert.True(await vm.MachineSettings.PreviewDiffAsync());
        vm.MachineSettings.State.DraftDrive = vm.MachineSettings.DraftDrive with { BendingLengthMm = 2700 };
        Assert.False(await vm.MachineSettings.ApplyAsync());
        Assert.Equal((false, "PREVIEW_BINDING_CHANGED"), (vm.MachineSettings.IsDiffPreviewOpen, vm.LastErrorCode));

        Assert.True(await vm.MachineSettings.PreviewDiffAsync());
        client.MarkDisconnected();
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal((false, "PREVIEW_BINDING_CHANGED"), (vm.MachineSettings.IsDiffPreviewOpen, vm.LastErrorCode));
    }

    [Fact]
    public async Task ChannelLookup_SectionScopedDerived_InvariantCalibDiffs_And_PersistedProfileSync()
    {
        var st = new MachineSettingsSessionState(MachineProfileKind.DualY1Y2);
        st.ToggleAuxAxis("CROWN", false);
        st.ToggleAuxAxis("Z1", false); // Z2 still holds Db25Axis5
        st.ToggleAuxAxis("CROWN", true);
        Assert.Equal(AxisChannelKind.EtherCatEm02DpCh0, st.DraftDrive.Axes[6].Channel);
        st.ToggleAuxAxis("CROWN", false);
        st.ToggleAuxAxis("Z2", false); // Db25Axis5 is now free
        st.ToggleAuxAxis("CROWN", true);
        Assert.Equal(AxisChannelKind.Db25Axis5, st.DraftDrive.Axes[6].Channel);

        st.ActiveSection = "DRIVE";
        st.DraftCalib = st.DraftCalib with { FastApproachSpeedMmS = 200.0 };
        var k = st.ComputeLiveDerived("Y1");
        Assert.Equal(st.Bundle.StoredCalib.FastApproachSpeedMmS * k.PulsesPerMm, k.PeakPulseFreqAtApproachHz, 3);

        string tmpFile = Path.Combine(Path.GetTempPath(), $"ms-s2-persist-{Guid.NewGuid():N}.json");
        string p1 = $"ms-s2-m1-{Guid.NewGuid():N}", p2 = $"ms-s2-m2-{Guid.NewGuid():N}";
        var origCulture = CultureInfo.CurrentCulture;
        try
        {
            await using (var s1 = new MockIpcServer("PB-S2-03", MachineProfileKind.SingleY, pipeName: p1, persistenceFilePath: tmpFile))
            {
                s1.Start();
                await using var c1 = new LocalIpcClient("hmi-s2-03", pipeName: p1);
                Assert.True((await c1.ConnectAndHandshakeAsync()).Accepted);
                Assert.Equal(OperationOutcome.Committed, (await c1.SendCommandAsync("AuthUnlockService", "{\"pin\":\"975310\",\"serviceKeyToken\":\"DEV-SVC-KEY-01\"}")).Receipt.Outcome);

                var b0 = ParseData<MachineSettingsBundleDto>(await c1.SendCommandAsync("MachineSettingsGet", "{}"));
                var axes = b0.StoredDrive.Axes.ToArray();
                axes[3] = axes[3] with { Enabled = false, Channel = AxisChannelKind.Unassigned };
                axes[5] = axes[5] with { Channel = AxisChannelKind.Db25Axis5 };
                axes[6] = axes[6] with { Enabled = false, Channel = AxisChannelKind.Unassigned };
                Assert.Equal(OperationOutcome.Committed, (await c1.SendCommandAsync("MachineSettingsApplyDrive",
                    JsonSerializer.Serialize(new { ExpectedRevision = b0.StoredDrive.Revision, Drive = b0.StoredDrive with { Axes = axes } }, ContractJson.DefaultOptions))).Receipt.Outcome);
                Assert.Equal(OperationOutcome.Committed, (await c1.SendCommandAsync("SwitchMachineProfile", "{\"targetProfile\":\"Y1Y2\"}")).Receipt.Outcome);

                var b1 = ParseData<MachineSettingsBundleDto>(await c1.SendCommandAsync("MachineSettingsGet", "{}"));
                Assert.Equal(AxisChannelKind.Db25Axis2, b1.StoredDrive.Axes[2].Channel);

                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                var cAxes = b1.StoredCalib.AxisCalibrations.ToArray();
                cAxes[4] = cAxes[4] with { BacklashCompMm = 0.045 };
                var pv = ParseData<MachineSettingsPreviewDto>(await c1.SendCommandAsync("MachineSettingsPreviewCalib",
                    JsonSerializer.Serialize(new { ExpectedRevision = b1.StoredCalib.Revision, Calib = b1.StoredCalib with { AxisCalibrations = cAxes } }, ContractJson.DefaultOptions)));
                Assert.Contains(pv.Diffs, d => d.AfterValue == "0.045" && !d.AfterValue.Contains("AxisCalibrationItemDto", StringComparison.Ordinal));
                CultureInfo.CurrentCulture = origCulture;

                Assert.Equal(OperationOutcome.Committed, (await c1.SendCommandAsync("SwitchMachineProfile", "{\"targetProfile\":\"Y\"}")).Receipt.Outcome);
            }

            await using var s2 = new MockIpcServer("PB-S2-03", MachineProfileKind.DualY1Y2, pipeName: p2, persistenceFilePath: tmpFile);
            s2.Start();
            await using var c2 = new LocalIpcClient("hmi-s2-04", pipeName: p2);
            Assert.True((await c2.ConnectAndHandshakeAsync()).Accepted);
            var bRestored = ParseData<MachineSettingsBundleDto>(await c2.SendCommandAsync("MachineSettingsGet", "{}"));
            Assert.Equal(RamTopologyKind.SingleScrewY, bRestored.StoredDrive.RamTopology);
        }
        finally { CultureInfo.CurrentCulture = origCulture; }
    }
}
