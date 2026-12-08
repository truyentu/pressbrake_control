using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Features.Numerical;
using Pressbrake.Hmi.Avalonia.Features.Simulation;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class UiV2G2RuntimeHudAndVramTests
{
    private static byte[] MakeQuadSheetBytes(float w, float z, float yOffset) =>
        SimMeshBinaryCodec.Encode(
        [
            0f, yOffset, 0f, 0f, 1f, 0f,
            w, yOffset, 0f, 0f, 1f, 0f,
            w, yOffset, z, 0f, 1f, 0f,
            0f, yOffset, z, 0f, 1f, 0f,
        ],
        [0u, 1u, 2u, 0u, 2u, 3u]);

    private static string BundleJson() => JsonSerializer.Serialize(new
    {
        machineId = "electric_servo_pressbrake_7axis",
        schemaVersion = "1.3.0",
        workpieceLinkId = "E22_sheet_metal",
        runtimeOptions = new { defaultCameraPreset = "ISO_FRONT_RIGHT" },
        envelope = new { bendingLengthMm = 2500.0, maxDaylightMm = 420.0, throatDepthMm = 400.0, screwCenterDistanceMm = 2150.0, maxStrokeMm = 200.0 },
        links = new object[]
        {
            new { linkId = "E09_upper_ram", elementCode = "E09", visibilityGroup = "RAM", defaultVisibility = "SOLID", xrayAlpha = 1.0, baseColorRgb = new[] { 0.4, 0.5,
                0.6 }, initialMatrix4x4 = new double[] { 1,0,0,0, 0,1,0,0, 0,0,1,0, 0,1200,0,1 }, meshUrl = "/api/pressbrake/machines/m/links/E09_upper_ram/mesh.bin" },
            new { linkId = "E14_upper_punch", elementCode = "E14", visibilityGroup = "TOOLING", defaultVisibility = "SOLID", xrayAlpha = 1.0, baseColorRgb = new[] { 0.3, 0.4,
                0.5 }, initialMatrix4x4 = new double[] { 1,0,0,0, 0,1,0,0, 0,0,1,0, 0,1050,0,1 }, meshUrl = "/api/pressbrake/machines/m/links/E14_upper_punch/mesh.bin" },
            new { linkId = "E22_sheet_metal", elementCode = "E22", visibilityGroup = "WORKPIECE", defaultVisibility = "SOLID", xrayAlpha = 1.0, baseColorRgb = new[] { 0.7,
                0.7, 0.75 }, initialMatrix4x4 = new double[] { 1,0,0,0, 0,1,0,0, 0,0,1,0, 0,905,0,1 },
                    meshUrl = "/api/pressbrake/machines/m/links/E22_sheet_metal/mesh.bin" },
        },
    });

    [AvaloniaFact]
    public async Task Gb04_HudNeverStuckAtNone_CommittedBendsIncrement_200DynamicE22UpdatesZeroVramCliff_AndGhostToolWorks()
    {
        var store = new NativePressbrakeSceneStore();
        using (var doc = JsonDocument.Parse(BundleJson())) store.ApplySceneBundle(doc.RootElement);
        store.SetLinkMesh("E09_upper_ram", SimMeshBinaryCodec.TryDecode(MakeQuadSheetBytes(200f, 800f, 0f)).Mesh!);
        store.SetLinkMesh("E14_upper_punch", SimMeshBinaryCodec.TryDecode(MakeQuadSheetBytes(40f, 800f, 0f)).Mesh!);
        store.SetLinkMesh("E22_sheet_metal", SimMeshBinaryCodec.TryDecode(MakeQuadSheetBytes(300f, 600f, 0f)).Mesh!);

        // 1. Verify one-shot PLAY completion frame where sub_phase="None" falls back to cycle_phase="Completed", H3, and >=1 committed bend
        const string playCompletedFrame = """
        {
          "cycle_phase": "Completed",
          "pressbrake_state": {
            "sub_phase": "None",
            "active_bend_index": 1,
            "committed_bends": [],
            "automation_handshake": null
          }
        }
        """;
        using (var doc = JsonDocument.Parse(playCompletedFrame)) store.ApplySimStateFrame(doc.RootElement);
        var snapDone = store.GetSnapshot();
        Assert.Equal("Completed", snapDone.State.SubPhase);
        Assert.Equal("H3", snapDone.State.AutomationHandshake);
        Assert.Equal(1, snapDone.State.CommittedBends);

        var tbScope = new NameScope();
        var toolbar = new NativeSimViewportToolbar(tbScope, enabled: true);
        toolbar.SyncFromSnapshot(snapDone, 3_200_000L);
        Assert.DoesNotContain("None", toolbar.HudPhaseDisplay);
        Assert.Contains("(1 done)", toolbar.HudPhaseDisplay);

        // 2. UP-03 Ghost Upper Tool & Tooling Focus preset
        Assert.True(store.ToggleGhostUpperTool(true));
        Assert.True(store.ToggleCreaseHighlight(true));
        var focusCam = store.SetCameraPreset("TOOLING_FOCUS");
        Assert.Equal(1.85, focusCam.Zoom);
        var ghostSnap = store.GetSnapshot();
        var punchItem = ghostSnap.Links.Single(l => l.LinkId == "E14_upper_punch");
        Assert.True(punchItem.IsTranslucent);
        Assert.InRange(punchItem.Alpha, 0.30f, 0.35f);

        // 3. GB-04 VRAM stability: switching 2D -> 3D + 200 consecutive dynamic E22 mesh frames has zero 2.9->0.2 MB cliff and delta <= 1.0 MB
        long nowMs = 8_000; string pipe = $"gb04-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-GB04", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs); server.Start();
        await using var client = new LocalIpcClient("hmi-gb04", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);

        var scene = new RenderSceneDto(1, [], [new("SHEET", 0, 50, [new(0, 0), new(10, 0), new(0, 10)])], RenderSceneDto.RequiredCollisionBadge, []);
        var cfgOn = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:18080"));
        using var vm = new Pb01Preview2D3DViewModel(shell, new GpuResourceBudget(), scene);
        using var surface = new Pb01Preview2D3DSurfaceView(vm, externalSimConfig: cfgOn, nativeStore: store);

        // Start in 2D (allocates ~1 MB WriteableBitmap), then switch to 3D and apply 200 E22 updates
        surface.Refresh();
        Assert.True(vm.SelectMode("3D"));
        surface.Refresh();
        long initialHudBytes = surface.Viewport3D.EstimateHudGpuBytes();
        Assert.True(initialHudBytes >= 2_000_000L);

        long minBytes = initialHudBytes, maxBytes = initialHudBytes;
        for (int i = 0; i < 200; i++)
        {
            var mesh = SimMeshBinaryCodec.TryDecode(MakeQuadSheetBytes(300f + (i % 5), 600f, i * 0.1f)).Mesh!;
            Assert.True(store.UpdateWorkpieceMesh(mesh));
            surface.Refresh();
            long cur = surface.Viewport3D.EstimateHudGpuBytes();
            if (cur < minBytes) minBytes = cur;
            if (cur > maxBytes) maxBytes = cur;
            if ((i + 1) % 50 == 0) await Task.Yield();
        }
        double deltaMb = (maxBytes - minBytes) / (1024.0 * 1024.0);
        Assert.InRange(deltaMb, 0.0, 1.0);
        Assert.DoesNotContain("VRAM 0.2 / 128 MB", surface.NativeToolbar.HudVramDisplay);
    }
}
