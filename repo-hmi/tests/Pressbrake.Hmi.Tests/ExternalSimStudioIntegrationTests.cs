using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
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

public sealed class ExternalSimStudioIntegrationTests
{
    private sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> fn)
        : HttpMessageHandler
    {
        public List<Uri> SeenUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            SeenUris.Add(request.RequestUri!);
            return fn(request, ct);
        }
    }

    private sealed class FakeSimHost(bool shouldLaunch) : IExternalSimViewportHost
    {
        public bool IsOpen { get; private set; }
        public Uri? ActiveEmbedUri { get; private set; }
        public int LaunchCalls { get; private set; }
        public int CloseCalls { get; private set; }

        public Task<ExternalSimLaunchResult> LaunchAsync(Uri embedUri, TopLevel? topLevel = null, CancellationToken ct = default)
        {
            LaunchCalls++;
            if (!shouldLaunch)
                return Task.FromResult(new ExternalSimLaunchResult(false, "UNAVAILABLE", "COMPANION_BROWSER_UNAVAILABLE"));
            IsOpen = true;
            ActiveEmbedUri = embedUri;
            return Task.FromResult(new ExternalSimLaunchResult(true, "FAKE_HOST"));
        }

        public void Close()
        {
            CloseCalls++;
            IsOpen = false;
            ActiveEmbedUri = null;
        }

        public void Dispose() => Close();
    }

    private sealed class FixedProbe(SimStudioProbeResult result) : ISimStudioHealthProbe
    {
        public Task<SimStudioProbeResult> ProbeAsync(ExternalSimStudioConfig config, CancellationToken ct = default)
            => Task.FromResult(result);
    }

    private static RenderSceneDto MakeSimpleScene(long rev) => new(
        rev,
        [new("SHEET", [new(-40, 0), new(40, 0), new(40, 5), new(-40, 5)])],
        [new("SHEET", 0, 200, [new(-40, 0), new(40, 0), new(40, 5), new(-40, 5)])],
        RenderSceneDto.RequiredCollisionBadge,
        []);

    [Fact]
    public void Config_EnforcesLoopback_SanitizesMachineId_AndBuildsEmbedUrl()
    {
        Assert.True(ExternalSimStudioConfig.TryFromArgsAndEnvironment(
            [], _ => null, out var offCfg, out var offErr));
        Assert.False(offCfg.Enabled);
        Assert.Null(offErr);

        Assert.False(ExternalSimStudioConfig.TryFromArgsAndEnvironment(
            ["--sim-studio-url=http://192.168.1.3:8090"], _ => null, out _, out var nonLoopErr));
        Assert.Equal("HARDWARE_TRANSPORT_FORBIDDEN", nonLoopErr);

        Assert.False(ExternalSimStudioConfig.TryFromArgsAndEnvironment(
            ["--sim-studio-url=http://127.0.0.1:8090", "--sim-variant=../escape"], _ => null, out _, out var badIdErr));
        Assert.Equal("INVALID_SIM_MACHINE_ID", badIdErr);

        Assert.True(ExternalSimStudioConfig.TryFromArgsAndEnvironment(
            [], k => k == ExternalSimStudioConfig.EnvUrlKey ? "http://127.0.0.1:8090" : null,
            out var envCfg, out var envErr));
        Assert.True(envCfg.Enabled);
        Assert.Null(envErr);
        Assert.Equal(
            "http://127.0.0.1:8090/?embed=true&machine=electric_servo_pressbrake_7axis" +
            "&camera=ISO_FRONT_RIGHT&frameMode=XRAY_GHOST&hud=minimal",
            envCfg.BuildEmbedUri().ToString());
    }

    [Fact]
    public async Task HealthProbe_SupportsHealthFallbackAnd400MsHardTimeout()
    {
        var cfg = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:18091"));

        var fallbackHandler = new StubHttpHandler((req, _) =>
        {
            var code = req.RequestUri!.AbsolutePath == "/api/pressbrake/health"
                ? HttpStatusCode.NotFound : HttpStatusCode.OK;
            return Task.FromResult(new HttpResponseMessage(code)
            {
                Content = new StringContent("[]", Encoding.UTF8, "application/json"),
            });
        });
        using (var probe = new SimStudioHealthProbe(fallbackHandler, timeoutMs: 400))
        {
            var res = await probe.ProbeAsync(cfg);
            Assert.True(res.IsReachable);
            Assert.Equal("SIM_STUDIO_ONLINE_LEGACY", res.StatusCode);
            Assert.Equal(2, fallbackHandler.SeenUris.Count);
        }

        var slowHandler = new StubHttpHandler(async (_, ct) =>
        {
            await Task.Delay(5_000, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using (var probeSlow = new SimStudioHealthProbe(slowHandler, timeoutMs: 120))
        {
            var sw = Stopwatch.StartNew();
            var res = await probeSlow.ProbeAsync(cfg);
            sw.Stop();
            Assert.False(res.IsReachable);
            Assert.Equal("SIM_STUDIO_TIMEOUT", res.StatusCode);
            Assert.True(sw.ElapsedMilliseconds < 1_000);
        }
    }

    [Fact]
    public async Task CompanionHost_RejectsNonLoopback_AndFormatsLowMemoryBrowserArgs()
    {
        using var host = new CompanionBrowserSimHost(browserResolver: () => null);
        var rej = await host.LaunchAsync(new Uri("http://192.168.1.3:8090/?embed=true"));
        Assert.False(rej.Launched);
        Assert.Equal("HARDWARE_TRANSPORT_FORBIDDEN", rej.ErrorCode);

        string chromiumArgs = CompanionBrowserSimHost.BuildBrowserArguments(
            "/usr/bin/chromium", new Uri("http://127.0.0.1:8090/?embed=true"));
        Assert.Contains("--app=", chromiumArgs, StringComparison.Ordinal);
        Assert.Contains("--js-flags=--max-old-space-size=256", chromiumArgs, StringComparison.Ordinal);
        Assert.Contains("--disable-gpu-shader-disk-cache", chromiumArgs, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Pb01Preview_Enforces3TierFallback_AndZeroHmiGpuBytesWhenExternalTwinActive()
    {
        long nowMs = 3_000;
        string pipe = $"pb-twin-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-TWIN-01", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-twin", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);

        var budget = new GpuResourceBudget();
        Assert.Equal(128L * 1024 * 1024, budget.EffectiveBudgetCapBytes);
        var scene = MakeSimpleScene(1);
        using var vm = new Pb01Preview2D3DViewModel(shell, budget, scene);
        var simCfg = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:8090"));

        // Tier 1: External 3D TWIN active -> releases BOTH 2D & 3D GPU reservations (AllocatedGpuBytes == 0)
        using var hostOk = new FakeSimHost(shouldLaunch: true);
        using (var view = new Pb01Preview2D3DSurfaceView(
            vm, externalSimConfig: simCfg,
            healthProbe: new FixedProbe(new(true, "SIM_STUDIO_ONLINE", 4)),
            externalSimHost: hostOk))
        {
            Assert.True(budget.AllocatedGpuBytes > 0);
            Assert.True(budget.AllocatedGpuBytes <= GpuResourceBudget.MaxGpuResourceSizeBytes);

            SimRenderTier tier = await view.ExternalTwinBar.ActivateExternalTwinAsync();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(SimRenderTier.ExternalTwin, tier);
            Assert.True(view.ExternalTwinBar.IsExternalTwinActive);
            Assert.Equal(0L, budget.AllocatedGpuBytes);
            Assert.Equal(1, hostOk.LaunchCalls);
        }
        Assert.True(hostOk.CloseCalls >= 1);

        // Tier 2 -> Tier 3 fallback: Studio offline -> OpenGL 3D (<=128 MB) -> Skia 2D when GL unavailable
        using var vmFallback = new Pb01Preview2D3DViewModel(shell, budget, scene);
        using var hostOff = new FakeSimHost(shouldLaunch: true);
        using var viewFallback = new Pb01Preview2D3DSurfaceView(
            vmFallback, externalSimConfig: simCfg,
            healthProbe: new FixedProbe(new(false, "SIM_STUDIO_OFFLINE", 12)),
            externalSimHost: hostOff);
        SimRenderTier tier2 = await viewFallback.ExternalTwinBar.ActivateExternalTwinAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(SimRenderTier.InternalOpenGl3D, tier2);
        Assert.Equal("3D", vmFallback.EffectiveMode);
        Assert.True(budget.AllocatedGpuBytes <= GpuResourceBudget.MaxGpuResourceSizeBytes);

        vmFallback.SimulateGlUnavailable = true;
        SimRenderTier tier3 = await viewFallback.ExternalTwinBar.ActivateExternalTwinAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(SimRenderTier.InternalSkia2D, tier3);
        Assert.Equal("2D", vmFallback.EffectiveMode);
        Assert.Equal("GL_CONTEXT_UNAVAILABLE", vmFallback.FallbackReasonCode);
    }

    [AvaloniaFact]
    public async Task Pb09Manual_HidesExternalTwinWhenUnconfigured_AndLaunchesCleanlyWhenConfigured()
    {
        long nowMs = 4_000;
        string pipe = $"pb-pb09-twin-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-TWIN-09", MachineProfileKind.DualY1Y2, pipeName: pipe, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-twin-09", pipeName: pipe, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        var vm = new Pb09ManualViewModel(shell);

        // Default unconfigured state: hidden & NOT added to canvas (preserves 100% 56/56 PNG parity)
        var viewOff = new Pb09ManualSurfaceView(vm, externalSimConfig: ExternalSimStudioConfig.Disabled);
        Assert.False(viewOff.ExternalTwinBar.IsVisible);
        Assert.Null(viewOff.ExternalTwinBar.Parent);

        // Configured loopback URL: visible & launches out-of-process companion host
        var cfgOn = ExternalSimStudioConfig.CreateLoopback(new Uri("http://127.0.0.1:8090"));
        using var fakeHost = new FakeSimHost(shouldLaunch: true);
        var viewOn = new Pb09ManualSurfaceView(
            vm, externalSimConfig: cfgOn,
            healthProbe: new FixedProbe(new(true, "SIM_STUDIO_ONLINE", 3)),
            externalSimHost: fakeHost);
        Assert.True(viewOn.ExternalTwinBar.IsVisible);
        Assert.NotNull(viewOn.ExternalTwinBar.Parent);
        var tier = await viewOn.ExternalTwinBar.ActivateExternalTwinAsync();
        Assert.Equal(SimRenderTier.ExternalTwin, tier);
        Assert.True(fakeHost.IsOpen);
        viewOn.ExternalTwinBar.Dispose();
        Assert.False(fakeHost.IsOpen);
    }
}
