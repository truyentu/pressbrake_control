using System.Net;
using System.Net.Http;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Features.MachineSettings;
using Pressbrake.Hmi.Avalonia.Features.Simulation;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class MachineSettingsSimConfigTests
{
    private sealed class RecordingHttpHandler(Func<HttpRequestMessage, string?, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public List<(HttpMethod Method, string PathAndQuery, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            string? text = req.Content is null ? null : await req.Content.ReadAsStringAsync(ct);
            Calls.Add((req.Method, req.RequestUri!.PathAndQuery, text ?? string.Empty));
            return responder(req, text);
        }
    }

    private static void Click(Control root, string name)
    {
        var btn = Assert.IsType<Button>(root.FindControl<Button>(name));
        btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task Presets_3_5_7_8_12Axis_SyncDraftDrive_AndPostWaveAVariantGenerateSchema()
    {
        long nowMs = 1_000; string pipe = $"ms-sim-pre-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-SIM-PRE", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-sim-pre", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));

        var handler = new RecordingHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent("""{"ok":true}""", Encoding.UTF8, "application/json") });
        var cfg = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:18090"));
        using var api = new MachineSettingsSimApiClient(() => cfg, handler);
        var msVm = new MachineSettingsViewModel(new ParametersQuitViewModel(shell, "PARAMETERS"), api);

        Assert.True(msVm.SimConfig.ApplyPreset("3T"));
        Assert.Equal(RamTopologyKind.SingleScrewY, msVm.DraftDrive.RamTopology);
        Assert.Equal(1250.0, msVm.DraftDrive.BendingLengthMm);
        Assert.True(msVm.DraftDrive.Axes.Single(a => a.AxisId == "R").Enabled);
        Assert.False(msVm.DraftDrive.Axes.Single(a => a.AxisId == "CROWN").Enabled);

        Assert.True(msVm.SimConfig.ApplyPreset("5T"));
        Assert.Equal(RamTopologyKind.DualScrewY1Y2, msVm.DraftDrive.RamTopology);
        Assert.True(msVm.DraftDrive.Axes.Single(a => a.AxisId == "CROWN").Enabled);

        Assert.True(msVm.SimConfig.ApplyPreset("7T"));
        Assert.True(msVm.DraftDrive.AopdLaserGuardInstalled);

        Assert.True(msVm.SimConfig.ApplyPreset("8T"));
        Assert.Equal(3200.0, msVm.DraftDrive.BendingLengthMm);
        Assert.Equal(420.0, msVm.SimConfig.ThroatDepthMm);

        Assert.True(msVm.SimConfig.ApplyPreset("12T"));
        Assert.Equal(4000.0, msVm.DraftDrive.BendingLengthMm);
        Assert.True(msVm.SimConfig.Sf1Installed && msVm.SimConfig.Sf2Installed);

        Assert.True(await msVm.SimConfig.Generate3DVariantAsync());
        var call = Assert.Single(handler.Calls);
        Assert.Equal("/api/pressbrake/variants/generate", call.PathAndQuery);
        Assert.Contains("\"preset\":\"12axis\"", call.Body, StringComparison.Ordinal);
        Assert.Contains("\"ramTopology\":\"DualScrewY1Y2\"", call.Body, StringComparison.Ordinal);
        Assert.Contains("\"yFeedbackMode\":\"WithLinearScale\"", call.Body, StringComparison.Ordinal);
        Assert.Contains("\"axisId\":\"X2\"", call.Body, StringComparison.Ordinal);
        Assert.Contains("\"axisId\":\"R2\"", call.Body, StringComparison.Ordinal);
        Assert.Contains("\"axisId\":\"SF1\"", call.Body, StringComparison.Ordinal);
        Assert.Contains("\"axisId\":\"SF2\"", call.Body, StringComparison.Ordinal);
        Assert.Contains("\"throat_depth_mm\":450", call.Body, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task CadJointLookupPivotOnly_WaveAToolingIds_Msim_AndHilReplayDisconnect_MatchWaveA()
    {
        long nowMs = 2_000; string pipe = $"ms-sim-api-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-SIM-API", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-sim-api", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));

        byte[] fakeMsim = [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00];
        var handler = new RecordingHttpHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/package/export", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(fakeMsim) };
            if (req.RequestUri.AbsolutePath.EndsWith("/cad-assets", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"link_id":"E14_upper_punch","joint_id":null,"manifest":{"joints":[{"id":"J_E14_PUNCH","child":"E14_upper_punch"}]}}""",
                        Encoding.UTF8, "application/json")
                };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"ok":true}""", Encoding.UTF8, "application/json") };
        });
        var cfg = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:18090"));
        using var api = new MachineSettingsSimApiClient(() => cfg, handler);
        var sim = new MachineSettingsViewModel(new ParametersQuitViewModel(shell, "PARAMETERS"), api).SimConfig;

        Assert.Contains("E18_bg_x_carriage", MachineSettingsSimConfigViewModel.CanonicalCadLinks);
        Assert.Contains("E27_sf1_arm", MachineSettingsSimConfigViewModel.CanonicalCadLinks);
        Assert.Contains("E28_sf2_arm", MachineSettingsSimConfigViewModel.CanonicalCadLinks);
        Assert.Equal("BIU-013", sim.UpperToolId);
        Assert.Equal("OZU-013", sim.LowerToolId);

        sim.CadFilePath = "../escape.stl";
        Assert.False(await sim.UploadCadAndPivotAsync([1, 2, 3]));
        Assert.Equal("INVALID_CAD_FILENAME", sim.LastErrorCode);

        sim.SelectedCadLinkId = "E14_upper_punch";
        sim.CadFilePath = "gooseneck_86.step";
        sim.XrayGhostEnabled = true;
        sim.PivotXMm = 10.5; sim.PivotYMm = -2.0; sim.PivotZMm = 5.0;
        Assert.True(await sim.UploadCadAndPivotAsync(Encoding.ASCII.GetBytes("ISO-10303-21;")));
        Assert.Contains(handler.Calls, c => c.PathAndQuery.Contains(
            "filename=gooseneck_86.step&link_id=E14_upper_punch&replace_existing=true&persist=false&default_visibility=XRAY_GHOST"));
        Assert.Contains(handler.Calls, c => c.PathAndQuery.EndsWith("/assembly/op")
            && c.Body.Contains("\"joint_id\":\"J_E14_PUNCH\"")
            && c.Body.Contains("\"keep_world_pose\":true"));

        sim.SegmentZStartMm = 150.0; sim.SegmentLengthMm = 415.0; sim.SegmentFlipped180Z = true;
        sim.AddToolSegment();
        Assert.True(await sim.ApplySegmentedToolingAsync());
        Assert.Contains(handler.Calls, c => c.Method == HttpMethod.Put && c.PathAndQuery.EndsWith("/tooling")
            && c.Body.Contains("\"tool_id\":\"BIU-013\"") && c.Body.Contains("\"tool_id\":\"OZU-013\""));

        Assert.True(await sim.ExportMsimAsync());
        Assert.Equal(fakeMsim, sim.LastExportedMsimBytes);
        Assert.True(await sim.ImportMsimAsync());

        // HIL connect includes machine_id, and leaving HIL calls /hil/disconnect
        Assert.True(await sim.SetMotionSourceModeAsync(MachineSettingsSimConfigViewModel.ModeVirtualPlcHil));
        Assert.Contains(handler.Calls, c => c.PathAndQuery == "/api/pressbrake/hil/connect" && c.Body.Contains("\"machine_id\""));
        Assert.True(await sim.SetMotionSourceModeAsync(MachineSettingsSimConfigViewModel.ModeLiveSmc606Ro));
        Assert.Contains(handler.Calls, c => c.PathAndQuery == "/api/pressbrake/hil/disconnect");

        // Replay load uses file_path + machine_id; control uses index + machine_id
        Assert.True(await sim.SetMotionSourceModeAsync(MachineSettingsSimConfigViewModel.ModeBlackboxReplay));
        sim.ReplayFilePath = "flight_2026.jsonl";
        Assert.True(await sim.LoadReplayAsync());
        Assert.Contains(handler.Calls, c => c.PathAndQuery == "/api/pressbrake/replay/load"
            && c.Body.Contains("\"file_path\":\"flight_2026.jsonl\"") && c.Body.Contains("\"machine_id\""));
        Assert.True(await sim.ControlReplayAsync("seek", index: 12));
        Assert.Contains(handler.Calls, c => c.PathAndQuery == "/api/pressbrake/replay/control"
            && c.Body.Contains("\"index\":12") && c.Body.Contains("\"machine_id\""));

        var badHil = await api.SetHilConnectionAsync(sim.MachineVariantId, true, "192.168.1.50", 502);
        Assert.False(badHil.Ok);
        Assert.Equal("HARDWARE_TRANSPORT_FORBIDDEN", badHil.Code);
    }

    [AvaloniaFact]
    public async Task SubTab5_ViEnUi_SwitchesPresetsCleanly_AndLeavesParametersQuitOverviewUntouched()
    {
        long nowMs = 3_000; string pipe = $"ms-sim-ui-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-SIM-UI", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-sim-ui", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        var loc = new HmiLocalizer();
        using var shell = new KioskShellViewModel(client, loc, () => nowMs);
        Assert.True(shell.NavigateTo("PB01", pushReturnTicket: false));
        var win = new KioskShellWindow(shell); win.Show(); Dispatcher.UIThread.RunJobs();

        Assert.True(shell.NavigateTo("NAV-MENU"));
        var nav = Assert.IsType<NavMenuViewModel>(shell.CurrentPageViewModel);
        Assert.True(nav.SelectItem("NM02")); Assert.True(nav.SelectItem("NM05")); Assert.True(nav.SelectItem("NM07"));
        Dispatcher.UIThread.RunJobs();

        var vm = Assert.IsType<ParametersQuitViewModel>(shell.CurrentPageViewModel);
        var view = Assert.IsType<ParametersQuitView>(win.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
        Assert.Equal("OVERVIEW", vm.MachineSettings.ActiveSection);
        Assert.False(view.FindControl<Border>("Ms_EditorHost")!.IsVisible);

        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Dispatcher.UIThread.RunJobs();
        Click(view, "Ms_OpenDriveBtn");
        for (int i = 0; i < 60 && shell.IsIpcBusy; i++) { Dispatcher.UIThread.RunJobs(); await Task.Delay(10); }
        Dispatcher.UIThread.RunJobs();

        var tab5Btn = Assert.IsType<Button>(view.FindControl<Button>("Ms_DriveTab_4"));
        Assert.Equal("5. 3D & Mô phỏng", tab5Btn.Content);
        Click(view, "Ms_DriveTab_4");
        Assert.Equal(4, vm.MachineSettings.DriveSubTab);
        Assert.True(view.FindControl<Button>("Ms_Sim_GenerateBtn")!.IsEffectivelyVisible);
        Assert.Contains("/ 128.0 MB", view.FindControl<TextBlock>("Ms_Sim_VramText")!.Text!);

        Click(view, "Ms_Sim_Preset_12T");
        Assert.Equal(4000.0, vm.MachineSettings.DraftDrive.BendingLengthMm);
        Assert.True(vm.MachineSettings.SimConfig.Sf1Installed);

        loc.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
        Assert.Equal("5. 3D & Simulation", tab5Btn.Content);
        Assert.Equal("Generate 3D Variant", view.FindControl<Button>("Ms_Sim_GenerateBtn")!.Content);
        win.Close();
    }
}
