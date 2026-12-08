using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class EnduranceSoakTests
{
    public sealed record SoakMetricSample(
        [property: JsonPropertyName("minute")] int Minute,
        [property: JsonPropertyName("elapsedSec")] double ElapsedSec,
        [property: JsonPropertyName("utc")] string Utc,
        [property: JsonPropertyName("iterations")] long Iterations,
        [property: JsonPropertyName("screenRenders")] long ScreenRenders,
        [property: JsonPropertyName("bendCycles")] long BendCycles,
        [property: JsonPropertyName("flywheelWrites")] long FlywheelWrites,
        [property: JsonPropertyName("coreWorkingSetMb")] double CoreWorkingSetMb,
        [property: JsonPropertyName("hmiWorkingSetMb")] double HmiWorkingSetMb,
        [property: JsonPropertyName("hmiGcHeapMb")] double HmiGcHeapMb,
        [property: JsonPropertyName("gpuCacheBytes")] long GpuCacheBytes,
        [property: JsonPropertyName("coreHandles")] int CoreHandles,
        [property: JsonPropertyName("hmiHandles")] int HmiHandles,
        [property: JsonPropertyName("errors")] long Errors);

    private static readonly string[] BaselineIds =
    [
        "PB01", "NAV-MENU", "PB02", "PB02-PART-MENU", "PB03", "PB04", "PB05", "PB06",
        "PB07", "PB07-CUSTOM", "PB08", "PB09", "PB10", "PB11", "PB11-P1", "PB11-P2",
        "PB11-P3", "PB11-P4", "PB11-P5", "PB11-P6", "PB11-CLOCK", "PB12", "TRANSFER",
        "BACKUP-RESTORE", "INFORMATION", "STATISTICS", "SERVICE-LOGS", "PARAMETERS-QUIT"
    ];

    private sealed class SoakDaemonHost : IAsyncDisposable
    {
        private readonly Task _outDrain;
        private readonly Task _errDrain;
        private int _stopped;

        private SoakDaemonHost(Process? proc, MockIpcServer? mock, Task outDrain, Task errDrain)
        {
            Process = proc;
            Mock = mock;
            _outDrain = outDrain;
            _errDrain = errDrain;
        }

        public Process? Process { get; }
        public MockIpcServer? Mock { get; }

        private static async Task DrainSafeAsync(StreamReader reader)
        {
            try { while (await reader.ReadLineAsync().ConfigureAwait(false) is not null) { } }
            catch { }
        }

        public static async Task<SoakDaemonHost> StartAsync(string machineId, string pipeName, string unixSocketPath, string dbPath, string zonesRoot, CancellationToken ct = default)
        {
            string? bin = E2EDaemonInstance.GetConfiguredBinaryPath();
            if (bin is null)
            {
                var mock = new MockIpcServer(machineId, MachineProfileKind.DualY1Y2, pipeName: pipeName, unixSocketPath: unixSocketPath,
                    persistenceFilePath: $"{dbPath}.mock.json", zonesBaseDir: zonesRoot);
                mock.Start(ct);
                return new SoakDaemonHost(null, mock, Task.CompletedTask, Task.CompletedTask);
            }

            if (!File.Exists(bin))
                throw new FileNotFoundException($"Configured daemon binary not found: {bin}", bin);

            bool isDll = bin.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
            var psi = new ProcessStartInfo(isDll ? "dotnet" : bin)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            if (isDll) psi.ArgumentList.Add(bin);
            psi.ArgumentList.Add("--transport=fake");
            psi.ArgumentList.Add($"--pipe={pipeName}");
            psi.ArgumentList.Add($"--socket={unixSocketPath}");
            psi.ArgumentList.Add($"--db={dbPath}");
            psi.ArgumentList.Add($"--machine-id={machineId}");
            psi.ArgumentList.Add("--profile=Y1Y2");
            psi.ArgumentList.Add($"--zones-root={zonesRoot}");
            psi.ArgumentList.Add("--dev-seed=DEV_SEED_ONLY");

            var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch external daemon for soak.");
            Task errDrain = DrainSafeAsync(proc.StandardError);
            try
            {
                using var rCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                rCts.CancelAfter(TimeSpan.FromSeconds(15));
                while (true)
                {
                    string? line = await proc.StandardOutput.ReadLineAsync(rCts.Token).ConfigureAwait(false);
                    if (line is null)
                    {
                        await errDrain.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false);
                        throw new InvalidOperationException($"Soak daemon exited before ready banner (exitCode={proc.ExitCode}).");
                    }
                    if (string.Equals(line.Trim(), E2EDaemonInstance.ReadyLine, StringComparison.Ordinal))
                        break;
                }
                return new SoakDaemonHost(proc, null, DrainSafeAsync(proc.StandardOutput), errDrain);
            }
            catch
            {
                try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
                using (var killCts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                {
                    try { await proc.WaitForExitAsync(killCts.Token).ConfigureAwait(false); } catch { }
                }
                proc.Dispose();
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _stopped, 1) != 0) return;
            if (Process is { } proc)
            {
                try
                {
                    try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
                    using var exitCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    try { await proc.WaitForExitAsync(exitCts.Token).ConfigureAwait(false); } catch { }
                    try { await Task.WhenAll(_outDrain, _errDrain).WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false); } catch { }
                }
                finally
                {
                    proc.Dispose();
                }
            }
            if (Mock is not null)
                await Mock.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task<Stream> OpenOsEndpointAsync(string pipeName, string sockPath, CancellationToken ct)
    {
        if (OperatingSystem.IsWindows())
        {
            var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { await pipe.ConnectAsync(ct).ConfigureAwait(false); return pipe; }
            catch { await pipe.DisposeAsync().ConfigureAwait(false); throw; }
        }
        if (OperatingSystem.IsLinux())
        {
            var sock = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try { await sock.ConnectAsync(new UnixDomainSocketEndPoint(sockPath), ct).ConfigureAwait(false); return new NetworkStream(sock, true); }
            catch { sock.Dispose(); throw; }
        }
        throw new PlatformNotSupportedException("Requires Windows or Linux OS IPC.");
    }

    private static (double WorkingSetMb, int Handles) ReadProcessTelemetry(Process? proc)
    {
        if (proc is null) return (0.0, 0);
        try
        {
            proc.Refresh();
            if (proc.HasExited) return (0.0, 0);
            double wsMb = Math.Round(proc.WorkingSet64 / 1048576.0, 3);
            int handles = 0;
            try { handles = proc.HandleCount; } catch { }
            return (wsMb, handles);
        }
        catch
        {
            return (0.0, 0);
        }
    }

    private static async Task WriteMetricLineAsync(string? metricsPath, SoakMetricSample sample, bool createNew)
    {
        if (string.IsNullOrWhiteSpace(metricsPath)) return;
        string full = Path.GetFullPath(metricsPath.Trim());
        if (Path.GetDirectoryName(full) is { Length: > 0 } dir)
            Directory.CreateDirectory(dir);
        byte[] lineBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(sample, ContractJson.DefaultOptions) + "\n");
        using var fs = File.Open(full, createNew ? FileMode.Create : FileMode.Append, FileAccess.Write, FileShare.Read);
        await fs.WriteAsync(lineBytes);
    }

    [AvaloniaFact]
    public async Task EnduranceSoak_CyclesAll28Screens_2D3DRender_FakeTransport_AndFlywheel_WithBoundedMemory()
    {
        int durationSec = int.TryParse(Environment.GetEnvironmentVariable("PRESSBRAKE_RUN_SOAK_SECONDS"), out int s) && s > 0 ? s : 2;
        string? metricsPath = Environment.GetEnvironmentVariable("PRESSBRAKE_SOAK_METRICS_OUT");

        string runId = Guid.NewGuid().ToString("N");
        string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-soak", runId)).FullName;
        string dbPath = Path.Combine(runDir, "soak.db");
        string zonesDir = Directory.CreateDirectory(Path.Combine(runDir, "zones")).FullName;
        string pipe = $"pb-soak-{runId}";
        string sock = Path.Combine(runDir, "soak.sock");

        await using var host = await SoakDaemonHost.StartAsync("PB-SOAK-01", pipe, sock, dbPath, zonesDir);
        Process? coreProc = host.Process;
        if (durationSec >= 3600 || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PRESSBRAKE_CORE_BINARY")))
            Assert.NotNull(coreProc);
        using var hmiProc = Process.GetCurrentProcess();

        // Pass monoClockMs: null so real Environment.TickCount64 governs heartbeats and Service session over real wall-clock time
        await using var client = new LocalIpcClient($"hmi-soak-{runId}", pipeName: pipe, unixSocketPath: sock,
            customConnector: ct => OpenOsEndpointAsync(pipe, sock, ct), requestTimeoutMs: 10_000, monoClockMs: null);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted, "SoakHandshake");
        client.StartHeartbeatLoop(800);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);

        var localizer = new HmiLocalizer();
        using var shell = new KioskShellViewModel(client, localizer, monoClockMs: null);
        if (shell.FirstBootPinRequired)
            Assert.True(await shell.ProvisionFirstBootAsync("2468", "975310", "DEV-SVC-KEY-01"), $"SoakProvision:{shell.LastAuthOrProfileError}");
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"), $"SoakUnlockSvc:{shell.LastAuthOrProfileError}");

        var nominalPart = new PartProgramDto("PART-SOAK-01", "SoakPart3mm", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [
            new(1, 90.0, 500.0, 60.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null),
            new(2, 135.0, 500.0, 110.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)
        ]);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(nominalPart, ContractJson.DefaultOptions))).Receipt.Outcome);
        shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-SOAK-01")), "B-1");

        // Seed one backup & one transfer package for populated list rendering
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("BackupCreate",
            JsonSerializer.Serialize(new { name = "SoakBaseline", comment = "Endurance seed" }, ContractJson.DefaultOptions))).Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransferExportPackage",
            JsonSerializer.Serialize(new { zone = TransferZoneKind.Local, packageName = "SoakSeedPkg.pbpart.json", selectedKeys = new[] { "PART_PART-SOAK-01" }, includeDependenciesConsent = true, comment = "Soak" }, ContractJson.DefaultOptions))).Receipt.Outcome);

        long iterations = 0, screenRenders = 0, bendCycles = 0, flywheelWrites = 0, obsSeq = 0, errors = 0;
        var seenProfiles = new HashSet<string>(StringComparer.Ordinal);
        string? firstErrorDetail = null;
        void RecordErr(string detail) { errors++; firstErrorDetail ??= detail; }
        var sw = Stopwatch.StartNew();
        double lastServiceUnlockSec = 0.0;
        int nextMinuteToLog = 1;
        SoakMetricSample? warmupBaseline = null;

        SoakMetricSample CaptureSample(int minuteValue)
        {
            var (coreWsMb, coreHandles) = ReadProcessTelemetry(coreProc);
            var (hmiWsMb, hmiHandles) = ReadProcessTelemetry(hmiProc);
            double gcHeapMb = Math.Round(GC.GetTotalMemory(forceFullCollection: false) / 1048576.0, 3);
            return new SoakMetricSample(
                Minute: minuteValue,
                ElapsedSec: Math.Round(sw.Elapsed.TotalSeconds, 2),
                Utc: DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                Iterations: iterations,
                ScreenRenders: screenRenders,
                BendCycles: bendCycles,
                FlywheelWrites: flywheelWrites,
                CoreWorkingSetMb: coreWsMb,
                HmiWorkingSetMb: hmiWsMb,
                HmiGcHeapMb: gcHeapMb,
                GpuCacheBytes: shell.GpuBudget.AllocatedGpuBytes,
                CoreHandles: coreHandles,
                HmiHandles: hmiHandles,
                Errors: errors);
        }

        var window = new KioskShellWindow(shell);
        using var scene2DControl = new SkiaScene2DControl(shell.GpuBudget);
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((1280.0, 800.0), (window.Bounds.Width, window.Bounds.Height));

            // Initial minute == 0 sample (FileMode.Create)
            await WriteMetricLineAsync(metricsPath, CaptureSample(0), createNew: true);

            while (sw.Elapsed.TotalSeconds < durationSec || (durationSec >= 4 && iterations < 2 && errors == 0))
            {
                try
                {
                    string lang = (iterations % 2 == 0) ? "VI" : "EN";
                    localizer.SetLanguage(lang);
                    var langRes = await client.SendCommandAsync("SetLanguage", JsonSerializer.Serialize(new { languageCode = lang }, ContractJson.DefaultOptions));
                    if (langRes.Receipt.Outcome != OperationOutcome.Committed)
                        RecordErr($"SetLanguage:{string.Join(',', langRes.ValidationErrors)}");

                    // Re-unlock Service every 5 minutes, and alternate SingleY <-> DualY1Y2 on initial iterations (1, 2) + every 5-minute window
                    bool maintenanceDue = sw.Elapsed.TotalSeconds - lastServiceUnlockSec >= 300.0;
                    if (maintenanceDue)
                    {
                        if (!await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"))
                            RecordErr($"UnlockService:{shell.LastAuthOrProfileError}");
                        lastServiceUnlockSec = sw.Elapsed.TotalSeconds;
                    }

                    if (iterations is 1 or 2 || maintenanceDue)
                    {
                        string nextProfile = shell.CurrentProfileCode == "Y1Y2" ? "Y" : "Y1Y2";
                        shell.LoadWorkingPart(null);
                        if (!shell.NavigateTo("PB01", pushReturnTicket: false))
                            RecordErr($"PreSwitchNav:{shell.NavigationRejectionCode}");
                        if (!shell.IsMachineStopped)
                            _ = await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}");
                        if (!await shell.SwitchMachineProfileAsync(nextProfile))
                            RecordErr($"SwitchProfile({nextProfile}):{shell.LastAuthOrProfileError}");

                        var reseedDto = new PartProgramDto("PART-SOAK-01", "SoakPart3mm", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", lang, false, nominalPart.Bends);
                        var reseedRes = await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(reseedDto, ContractJson.DefaultOptions));
                        if (reseedRes.Receipt.Outcome != OperationOutcome.Committed)
                            RecordErr($"PostSwitchSavePart:{string.Join(',', reseedRes.ValidationErrors)}");
                        shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-SOAK-01")), "B-1");
                    }

                    seenProfiles.Add(shell.CurrentProfileCode);

                    // Rotate through all 28 baseline screens and capture rendered frames
                    foreach (string id in BaselineIds)
                    {
                        bool navOk = id switch
                        {
                            "PB02-PART-MENU" => shell.NavigateTo("PB01", pushReturnTicket: false) && OpenPartMenuInline(shell),
                            "PARAMETERS-QUIT" => shell.NavigateTo("PARAMETERS-QUIT", new ParametersQuitViewModel(shell, "PARAMETERS"), pushReturnTicket: false),
                            _ => shell.NavigateTo(id, pushReturnTicket: false)
                        };
                        if (!navOk) RecordErr($"Nav:{id}:{shell.NavigationRejectionCode}");

                        Dispatcher.UIThread.RunJobs();
                        window.UpdateLayout();
                        Dispatcher.UIThread.RunJobs();

                        using var frame = window.CaptureRenderedFrame();
                        Assert.NotNull(frame);
                        screenRenders++;
                    }

                    // Exercise 2D Skia and 3D Mesh triangulation + GPU budget guard
                    var scene = shell.LatestSnapshot?.CurrentScene;
                    Assert.NotNull(scene);
                    var cam = new SceneCameraState(-32.0 + (iterations % 8) * 5.0, 22.0, 1.0, 0.0, 0.0);
                    using (var bmp = SkiaScene2DRenderer.RenderToBitmap(scene, 320, 200, cam))
                    {
                        Assert.Equal((320, 200), (bmp.Width, bmp.Height));
                    }
                    _ = scene2DControl.RefreshScene(scene, cam, false, Math.Max(1L, Environment.TickCount64), 320, 200);
                    var mesh = Mesh3DBufferBuilder.BuildTriangulatedBuffers(scene);
                    Assert.False(mesh.BudgetExceeded);
                    Assert.True(mesh.TriangleCount > 0);
                    Assert.True(shell.GpuBudget.AllocatedGpuBytes <= HmiAppBuilder.MaxGpuCacheBytes);

                    // SavePart (nominal 0.0 correction so depth never drifts out of domain over 60m)
                    var savePartDto = new PartProgramDto("PART-SOAK-01", "SoakPart3mm", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", lang, false, nominalPart.Bends);
                    var spRes = await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(savePartDto, ContractJson.DefaultOptions));
                    if (spRes.Receipt.Outcome != OperationOutcome.Committed)
                        RecordErr($"SavePart:{string.Join(',', spRes.ValidationErrors)}");

                    // FakeTransport full cycle: SetPedal(DownBend) -> StartCycle -> 4x Heartbeat -> Completed
                    var pedRes = await client.SendCommandAsync("TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"DownBend\\\"}\"}");
                    if (pedRes.Receipt.Outcome != OperationOutcome.Committed)
                        RecordErr($"SetPedal:{string.Join(',', pedRes.ValidationErrors)}");
                    var scRes = await client.SendCommandAsync("TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}");
                    if (scRes.Receipt.Outcome != OperationOutcome.Committed)
                        RecordErr($"StartCycle:{string.Join(',', scRes.ValidationErrors)}");
                    for (int t = 0; t < 4; t++)
                    {
                        var hbRes = await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}");
                        if (hbRes.Receipt.Outcome != OperationOutcome.Committed)
                            RecordErr($"Heartbeat:{string.Join(',', hbRes.ValidationErrors)}");
                    }
                    if (shell.LatestSnapshot?.LatestTelemetry?.CyclePhase == "Completed")
                        bendCycles++;
                    else
                        RecordErr($"CyclePhase:{shell.LatestSnapshot?.LatestTelemetry?.CyclePhase}");

                    // ApplyAngleCorrection -> SQLite bend_observations Flywheel row + ResetAngleCorrection
                    double curPen = shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-SOAK-01").Bends[0].Calculation!.PenetrationDepthMm!.Value;
                    var corrRes = await client.SendCommandAsync("ApplyAngleCorrection", JsonSerializer.Serialize(new
                    {
                        partId = "PART-SOAK-01",
                        bendIndex = 1,
                        observationId = $"OBS-SOAK-{runId}-{++obsSeq:D6}",
                        measuredAngleDeg = 91.0,
                        measuredLocation = "CENTER",
                        observedAppliedDepthMm = curPen
                    }, ContractJson.DefaultOptions));
                    if (corrRes.Receipt.Outcome == OperationOutcome.Committed)
                        flywheelWrites++;
                    else
                        RecordErr($"ApplyAngleCorr:{string.Join(',', corrRes.ValidationErrors)}");

                    // SystemGetInfo, ServiceLogsQuery, ServiceLogsRotate (keep <= 50 unprotected so log count stays <= 100), TransferListZone, BackupList
                    var infoRes = await client.SendCommandAsync("SystemGetInfo", "{}");
                    if (infoRes.Receipt.Outcome != OperationOutcome.Committed) RecordErr($"SysInfo:{string.Join(',', infoRes.ValidationErrors)}");
                    var slqRes = await client.SendCommandAsync("ServiceLogsQuery", "{\"pageIndex\":0,\"pageSize\":10}");
                    if (slqRes.Receipt.Outcome != OperationOutcome.Committed) RecordErr($"LogsQuery:{string.Join(',', slqRes.ValidationErrors)}");
                    var slrRes = await client.SendCommandAsync("ServiceLogsRotate", "{\"keepLatestUnprotectedCount\":50}");
                    if (slrRes.Receipt.Outcome != OperationOutcome.Committed) RecordErr($"LogsRotate:{string.Join(',', slrRes.ValidationErrors)}");
                    var tlzRes = await client.SendCommandAsync("TransferListZone", JsonSerializer.Serialize(new { zone = TransferZoneKind.Local }, ContractJson.DefaultOptions));
                    if (tlzRes.Receipt.Outcome != OperationOutcome.Committed) RecordErr($"TransferList:{string.Join(',', tlzRes.ValidationErrors)}");
                    var blRes = await client.SendCommandAsync("BackupList", "{}");
                    if (blRes.Receipt.Outcome != OperationOutcome.Committed) RecordErr($"BackupList:{string.Join(',', blRes.ValidationErrors)}");

                    shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-SOAK-01")), "B-1");
                    iterations++;
                }
                catch (Exception ex)
                {
                    RecordErr($"Ex:{ex.GetType().Name}:{ex.Message}");
                    if (client.IsCoreDisconnected || (coreProc is not null && coreProc.HasExited))
                        break;
                }

                while (sw.Elapsed.TotalSeconds >= nextMinuteToLog * 60.0)
                {
                    var minSample = CaptureSample(nextMinuteToLog);
                    await WriteMetricLineAsync(metricsPath, minSample, createNew: false);
                    if (nextMinuteToLog >= 10 && warmupBaseline is null)
                        warmupBaseline = minSample;
                    nextMinuteToLog++;
                }

                if (sw.Elapsed.TotalSeconds < durationSec)
                    await Task.Delay(50);
            }

            // Force full GC compaction & finalizer drain before final post-GC telemetry snapshot
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            int finalMinute = (int)Math.Floor(sw.Elapsed.TotalSeconds / 60.0);
            var finalSample = CaptureSample(finalMinute);
            await WriteMetricLineAsync(metricsPath, finalSample, createNew: false);

            Assert.True(errors == 0L, $"Expected 0 errors during soak, got {errors} (first={firstErrorDetail}).");
            Assert.False(client.IsCoreDisconnected, $"CoreDisconnected:{client.BannerCode}");
            Assert.True(coreProc is null || !coreProc.HasExited, "CoreProcessExited");
            Assert.True(iterations >= 1, $"Iterations={iterations}");
            Assert.True(screenRenders >= 28, $"ScreenRenders={screenRenders}");
            Assert.True(bendCycles >= 1, $"BendCycles={bendCycles}");
            Assert.True(flywheelWrites >= 1, $"FlywheelWrites={flywheelWrites}");
            if (durationSec >= 4)
            {
                Assert.Contains("Y1Y2", seenProfiles);
                Assert.Contains("Y", seenProfiles);
            }

            if (durationSec >= 3600)
            {
                Assert.True(sw.Elapsed.TotalSeconds >= 3600.0, $"Expected >= 3600s elapsed, got {sw.Elapsed.TotalSeconds:F2}s.");
                Assert.NotNull(warmupBaseline);
                double hmiGcGrowthMb = finalSample.HmiGcHeapMb - warmupBaseline!.HmiGcHeapMb;
                double coreWsGrowthMb = finalSample.CoreWorkingSetMb - warmupBaseline.CoreWorkingSetMb;
                Assert.True(hmiGcGrowthMb < 64.0, $"Expected post-warmup HMI GC heap growth < 64.0 MB, got {hmiGcGrowthMb:F3} MB.");
                Assert.True(coreWsGrowthMb < 128.0, $"Expected post-warmup Core working set growth < 128.0 MB, got {coreWsGrowthMb:F3} MB.");
            }
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
            await client.StopHeartbeatLoopAsync();
        }
    }

    private static bool OpenPartMenuInline(KioskShellViewModel shell)
    {
        if (shell.CurrentPageViewModel is not Pb01NumericalViewModel p1) return false;
        p1.OpenPartMenu();
        return p1.IsPartMenuOpen;
    }
}
