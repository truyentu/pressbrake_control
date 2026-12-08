using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Features.Numerical;
using Pressbrake.Hmi.Avalonia.Features.Operations;
using Pressbrake.Hmi.Avalonia.Features.Simulation;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class NativePressbrakeSimRendererTests
{
    private sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> fn) : HttpMessageHandler
    {
        public List<string> SeenPaths { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        { SeenPaths.Add(req.RequestUri!.PathAndQuery); return fn(req, ct); }
    }

    private sealed class CapturingWebSocket : WebSocket
    {
        private readonly TaskCompletionSource _closeTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<string> SentTexts { get; } = [];
        public override WebSocketCloseStatus? CloseStatus => null;
        public override string? CloseStatusDescription => null;
        public override string? SubProtocol => null;
        public override WebSocketState State => _closeTcs.Task.IsCompleted ? WebSocketState.Closed : WebSocketState.Open;
        public override void Abort() => _closeTcs.TrySetResult();
        public override Task CloseAsync(WebSocketCloseStatus s, string? d, CancellationToken ct) { _closeTcs.TrySetResult(); return Task.CompletedTask; }
        public override Task CloseOutputAsync(WebSocketCloseStatus s, string? d, CancellationToken ct) { _closeTcs.TrySetResult(); return Task.CompletedTask; }
        public override void Dispose() => _closeTcs.TrySetResult();
        public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buf, CancellationToken ct)
        { await _closeTcs.Task.WaitAsync(ct); return new(0, WebSocketMessageType.Close, true); }
        public override Task SendAsync(ArraySegment<byte> buf, WebSocketMessageType t, bool eom, CancellationToken ct)
        { SentTexts.Add(Encoding.UTF8.GetString(buf.Array!, buf.Offset, buf.Count)); return Task.CompletedTask; }
    }

    private sealed class SequenceProbe(Queue<SimStudioProbeResult> results) : ISimStudioHealthProbe
    {
        public Task<SimStudioProbeResult> ProbeAsync(ExternalSimStudioConfig config, CancellationToken ct = default) =>
            Task.FromResult(results.Count > 1 ? results.Dequeue() : results.Peek());
    }

    private sealed class FakeManagedProcess : IManagedSidecarProcess
    {
        public int Pid => 4242;
        public bool HasExited { get; private set; }
        public int StopCalls { get; private set; }
        public void StopCleanly() { StopCalls++; HasExited = true; }
        public void Dispose() => StopCleanly();
    }

    private static byte[] MakeTriBytes(float s = 100f) =>
        SimMeshBinaryCodec.Encode([0, 0, 0, 0, 1, 0, s, 0, 0, 0, 1, 0, 0, s, 0, 0, 1, 0], [0u, 1u, 2u]);

    private static object MakeLinkObj(string id, string code, string grp, string vis, double a, double y) => new
    {
        linkId = id, elementCode = code, visibilityGroup = grp, defaultVisibility = vis, xrayAlpha = a,
        baseColorRgb = new[] { 0.4, 0.5, 0.6 },
        initialMatrix4x4 = new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, y, 0, 1 },
        meshUrl = $"/api/pressbrake/machines/electric_servo_pressbrake_7axis/links/{id}/mesh.bin",
    };

    private static string SampleBundleJson() => JsonSerializer.Serialize(new
    {
        machineId = "electric_servo_pressbrake_7axis", schemaVersion = "1.3.0", workpieceLinkId = "E22_sheet_metal",
        runtimeOptions = new { defaultCameraPreset = "ISO_FRONT_RIGHT" },
        envelope = new { bendingLengthMm = 2500.0, maxDaylightMm = 420.0, throatDepthMm = 400.0, screwCenterDistanceMm = 2150.0, maxStrokeMm = 200.0 },
        links = new[]
        {
            MakeLinkObj("E01_side_frame_L", "E01", "STRUCTURE", "SOLID", 1.0, 0),
            MakeLinkObj("E09_upper_ram", "E09", "RAM", "SOLID", 1.0, 1200),
            MakeLinkObj("E12_aopd_laser_guard", "E12", "SAFETY", "SOLID", 0.25, 900),
            MakeLinkObj("E14_upper_punch", "E14", "TOOLING", "SOLID", 1.0, 1050),
            MakeLinkObj("E16_lower_vdie", "E16", "TOOLING", "SOLID", 1.0, 850),
            MakeLinkObj("E22_sheet_metal", "E22", "WORKPIECE", "SOLID", 1.0, 905),
            MakeLinkObj("E24_top_hood", "E24", "ENCLOSURE", "XRAY_GHOST", 0.18, 1800),
        },
    });

    [Fact]
    public void SimMeshBinaryCodec_Decodes12ByteHeader_AndRejectsInvalidInputs()
    {
        byte[] valid = MakeTriBytes();
        Assert.Equal(96, valid.Length);
        Assert.Equal(0x01, valid[0]);
        var ok = SimMeshBinaryCodec.TryDecode(valid);
        Assert.True(ok.Ok && ok.Mesh is { VertexCount: 3, IndexCount: 3, EstimatedGpuBytes: 84L });

        byte[] badMagic = (byte[])valid.Clone(); badMagic[0] = 0x02;
        Assert.Equal("MESH_BAD_FRAME_TYPE", SimMeshBinaryCodec.TryDecode(badMagic).ErrorCode);
        byte[] badPad = (byte[])valid.Clone(); badPad[2] = 0xFF;
        Assert.Equal("MESH_NONZERO_PAD", SimMeshBinaryCodec.TryDecode(badPad).ErrorCode);
        byte[] badIdx = (byte[])valid.Clone(); BinaryPrimitives.WriteUInt32LittleEndian(badIdx.AsSpan(valid.Length - 4, 4), 99u);
        Assert.Equal("MESH_INDEX_OUT_OF_RANGE", SimMeshBinaryCodec.TryDecode(badIdx).ErrorCode);
        byte[] nanV = (byte[])valid.Clone(); BinaryPrimitives.WriteSingleLittleEndian(nanV.AsSpan(12, 4), float.NaN);
        Assert.Equal("MESH_NON_FINITE_VERTEX", SimMeshBinaryCodec.TryDecode(nanV).ErrorCode);
        byte[] huge = new byte[12]; huge[0] = 0x01; BinaryPrimitives.WriteUInt32LittleEndian(huge.AsSpan(4, 4), 0xFFFF_FFFFu);
        Assert.Equal("MESH_COUNT_LIMIT_EXCEEDED", SimMeshBinaryCodec.TryDecode(huge).ErrorCode);
        Assert.Equal("GPU_MEMORY_BUDGET_EXCEEDED", SimMeshBinaryCodec.TryDecode(valid, maxGpuBytes: 32).ErrorCode);
    }

    [Fact]
    public async Task NativeSceneStream_MatchesWaveAWireProtocol_WsCmdEventsAndCameraWorldCenter()
    {
        var meshBytes = MakeTriBytes();
        var handler = new StubHttpHandler((req, _) => Task.FromResult(
            req.RequestUri!.AbsolutePath.EndsWith("/scene-bundle", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(SampleBundleJson(), Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(meshBytes) }));

        var cfg = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:18080"));
        var store = new NativePressbrakeSceneStore();
        Uri? seenWsUri = null;
        var capWs = new CapturingWebSocket();
        using var stream = new NativeSimStreamClient(cfg, store, handler, (u, _) => { seenWsUri = u; return Task.FromResult<WebSocket>(capWs); });

        Assert.Equal("ws://127.0.0.1:18080/ws/sim?machine_id=electric_servo_pressbrake_7axis", stream.BuildSimWebSocketUri().ToString());
        Assert.True(await stream.LoadSceneBundleAsync());
        Assert.Equal(8, handler.SeenPaths.Count);

        stream.StartStreaming();
        for (int i = 0; i < 40 && !stream.IsConnected; i++) await Task.Delay(15);
        Assert.True(stream.IsConnected);
        Assert.Equal("ws://127.0.0.1:18080/ws/sim?machine_id=electric_servo_pressbrake_7axis", seenWsUri?.ToString());
        Assert.True(await stream.SendCommandAsync("step"));
        await stream.StopStreamingAsync();
        Assert.Contains(capWs.SentTexts, t => t.Contains("\"cmd\":\"select_machine\"") && !t.Contains("\"action\""));
        Assert.Contains(capWs.SentTexts, t => t == "{\"cmd\":\"step\"}");

        // Exact Wave A SimStateFrame: top-level events (PROCESS ignored, ADVISORY->Warning, GUARD_TRIP->Critical+GuardTripped)
        const string waveAFrame = """
        {
          "link_matrices": { "E09_upper_ram": [1,0,0,0, 0,1,0,0, 0,0,1,0, 0,940,0,1] },
          "events": [
            { "a": "E14_upper_punch", "b": "E22_sheet_metal", "level": "PROCESS" },
            { "a": "E16_lower_vdie", "b": "E22_sheet_metal", "level": "ADVISORY" },
            { "a": "E12_aopd_laser_guard", "b": "E22_sheet_metal", "level": "GUARD_TRIP" }
          ],
          "pressbrake_state": {
            "sub_phase": "Approach", "aopd_blocked": true, "motion_source_mode": "HIL_LOOPBACK",
            "active_bend_index": 2, "committed_bends": [{"bend_index":0},{"bend_index":1}],
            "automation_handshake": { "atPinchPointClamped": true }
          }
        }
        """;
        using (var doc = JsonDocument.Parse(waveAFrame)) store.ApplySimStateFrame(doc.RootElement);
        var s1 = store.GetSnapshot();
        Assert.Equal(940f, s1.Links.Single(l => l.LinkId == "E09_upper_ram").WorldMatrix.M42);
        Assert.Equal(CollisionSeverityKind.None, s1.Links.Single(l => l.LinkId == "E14_upper_punch").Collision);
        Assert.Equal(CollisionSeverityKind.Warning, s1.Links.Single(l => l.LinkId == "E16_lower_vdie").Collision);
        Assert.Equal(CollisionSeverityKind.Critical, s1.Links.Single(l => l.LinkId == "E12_aopd_laser_guard").Collision);
        Assert.True(s1.State.GuardTripped);
        Assert.Equal(2, s1.State.CommittedBends);
        Assert.Equal("H2", s1.State.AutomationHandshake);
        Assert.Equal("HIL_LOOPBACK", s1.State.MotionSourceMode);

        // Camera presets & Pressbrake world center (150, 280, L/2) with front at -X
        var frontCam = NativePressbrakeSceneStore.GetCameraForPreset("FRONT");
        Assert.Equal(-90.0, frontCam.YawDeg);
        Assert.Equal(0.0, NativePressbrakeSceneStore.GetCameraForPreset("SIDE").YawDeg);
        Assert.Equal(90.0, NativePressbrakeSceneStore.GetCameraForPreset("REAR").YawDeg);
        Assert.Equal(-50.0, NativePressbrakeSceneStore.GetCameraForPreset("ISO_FRONT_RIGHT").YawDeg);
        PressbrakeGlMeshRenderer.BuildCameraMatrices(s1.Envelope, frontCam, 1280, 800, out var view, out var proj);
        var centerClip = Vector4.Transform(new Vector4(150f, 280f, 1250f, 1f), view * proj);
        Assert.InRange(centerClip.X / centerClip.W, -0.02f, 0.02f);
        Assert.InRange(centerClip.Y / centerClip.W, -0.02f, 0.02f);
    }

    [Fact]
    public async Task SidecarSupervisor_ProbesFirst_SpawnsAndStopsCleanly_AndRejectsUnsafeCommands()
    {
        var cfg = ExternalSimStudioConfig.CreateLoopback(
            new Uri("http://127.0.0.1:18088"), sidecarCommand: "python -m uvicorn machine_sim.pressbrake_sidecar_app:app");
        int spawns = 0;
        var probeOn = new SequenceProbe(new([new(true, "SIM_STUDIO_ONLINE", 2)]));
        using (var sup = new PressbrakeSimSidecarSupervisor(cfg, probeOn, (_, _) => { spawns++; return new FakeManagedProcess(); }))
        {
            var r = await sup.EnsureStartedAsync();
            Assert.True(r.Ready && !r.SpawnedBySupervisor && r.StatusCode == "SIDECAR_ALREADY_RUNNING" && spawns == 0);
        }
        var proc = new FakeManagedProcess();
        var probeBoot = new SequenceProbe(new([new(false, "OFF", 3), new(true, "ON", 4)]));
        using (var sup = new PressbrakeSimSidecarSupervisor(cfg, probeBoot, (_, _) => proc, 1000, 25))
        {
            var r = await sup.EnsureStartedAsync();
            Assert.True(r.Ready && r.SpawnedBySupervisor && r.StatusCode == "SIDECAR_STARTED");
        }
        Assert.True(proc.StopCalls >= 1);

        var bad = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:18088"), sidecarCommand: "uvicorn; whoami");
        using var badSup = new PressbrakeSimSidecarSupervisor(bad, new SequenceProbe(new([new(false, "OFF", 1)])));
        Assert.Equal("SIDECAR_INVALID_COMMAND", (await badSup.EnsureStartedAsync()).StatusCode);
    }

    [AvaloniaFact]
    public async Task OpenGl3TierFallback_ToolbarStepCmd_AndPb01Pb09Parity()
    {
        var store = new NativePressbrakeSceneStore();
        using (var doc = JsonDocument.Parse(SampleBundleJson())) store.ApplySceneBundle(doc.RootElement);
        store.SetLinkMesh("E22_sheet_metal", SimMeshBinaryCodec.TryDecode(MakeTriBytes()).Mesh!);
        Assert.True(PressbrakeGlMeshRenderer.TryValidateBudgetForSnapshot(store.GetSnapshot(), GpuResourceBudget.MaxGpuResourceSizeBytes, out _));
        Assert.False(PressbrakeGlMeshRenderer.TryValidateBudgetForSnapshot(store.GetSnapshot(), 512, out _));

        var budget = new GpuResourceBudget();
        using var glCtrl = new OpenGlScene3DControl(budget);
        glCtrl.AttachNativeStore(store);
        var tiny = new RenderSceneDto(1, [], [new("SHEET", 0, 50, [new(0, 0), new(10, 0), new(0, 10)])], RenderSceneDto.RequiredCollisionBadge, []);
        glCtrl.SyncScene(tiny, SceneCameraState.Default, false, 1000);
        Assert.Equal("NATIVE_SIDECAR_3D", glCtrl.ActiveTierCode);

        // MAJOR-R2-1: ReleaseReservation() (3D -> 2D -> 3D) frees GPU budget without deleting GL program outside context
        var nrField = typeof(OpenGlScene3DControl).GetField("_nativeRenderer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var nr = Assert.IsType<PressbrakeGlMeshRenderer>(nrField.GetValue(glCtrl));
        Assert.True(budget.TryReserve(4096));
        typeof(PressbrakeGlMeshRenderer).GetField("_program", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(nr, 77u);
        typeof(PressbrakeGlMeshRenderer).GetField("_gridReserved", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(nr, 4096L);
        glCtrl.ReleaseReservation();
        Assert.Equal(0L, budget.AllocatedGpuBytes);
        Assert.True(glCtrl.IsNativeRendererInitialized);
        Assert.True(glCtrl.HasPendingNativeBufferReset);
        glCtrl.ReleaseReservation(); // idempotent
        glCtrl.SyncScene(tiny, SceneCameraState.Default, false, 1020);
        Assert.Equal("NATIVE_SIDECAR_3D", glCtrl.ActiveTierCode);

        budget.EffectiveBudgetCapBytes = 2048;
        glCtrl.SyncScene(tiny, SceneCameraState.Default, false, 1050);
        Assert.Equal("ANALYTICAL_INTERNAL_3D", glCtrl.ActiveTierCode);
        glCtrl.HandleContextLost();
        Assert.Equal("FALLBACK_2D", glCtrl.ActiveTierCode);
        Assert.Equal(0L, budget.AllocatedGpuBytes);

        string? lastCmd = null;
        var tbScope = new NameScope();
        var tb = new NativeSimViewportToolbar(tbScope, enabled: true);
        tb.CommandRequested += c => lastCmd = c;
        Assert.IsType<Button>(tbScope.Find("NativeSim_StepBtn")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("step", lastCmd);

        long nowMs = 6_000; string pipe = $"nat-sim-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-NAT-01", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs); server.Start();
        await using var client = new LocalIpcClient("hmi-nat-01", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);

        using var vmOff = new Pb01Preview2D3DViewModel(shell, new GpuResourceBudget(), tiny);
        using var pb01Off = new Pb01Preview2D3DSurfaceView(vmOff, externalSimConfig: ExternalSimStudioConfig.Disabled);
        Assert.Null(pb01Off.NativeToolbar.Parent);
        Assert.Null(new Pb09ManualSurfaceView(new Pb09ManualViewModel(shell), externalSimConfig: ExternalSimStudioConfig.Disabled).Live3DToggleButton.Parent);

        var cfgOn = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:18080"));
        using var vmOn = new Pb01Preview2D3DViewModel(shell, new GpuResourceBudget(), tiny);
        using var pb01On = new Pb01Preview2D3DSurfaceView(vmOn, externalSimConfig: cfgOn, nativeStore: store);
        Assert.Equal("Pb01Preview_StopBtn", Assert.IsType<Grid>(pb01On.NativeToolbar.Parent).Children[^1].Name);
        Assert.True(vmOn.SelectMode("3D")); pb01On.Refresh();
        Assert.True(pb01On.NativeToolbar.IsVisible);

        var pb09On = new Pb09ManualSurfaceView(new Pb09ManualViewModel(shell), externalSimConfig: cfgOn, nativeStore: store);
        Assert.NotNull(pb09On.Live3DToggleButton.Parent);
        pb09On.ToggleLive3D(true); Assert.True(pb09On.IsLive3DOpen);
        pb09On.ToggleLive3D(false); Assert.False(pb09On.IsLive3DOpen);
    }
}
