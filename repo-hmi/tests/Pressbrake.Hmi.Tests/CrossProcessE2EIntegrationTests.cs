using System.Diagnostics;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class E2EDaemonInstance : IAsyncDisposable
{
    public const string BinaryEnvVar = "PRESSBRAKE_CORE_BINARY";
    public const string ReadyLine = "PRESSBRAKE_CORE_READY";
    private readonly Process? _proc;
    private readonly MockIpcServer? _mock;
    private readonly Task<string> _outDrain, _errDrain;
    private int _stopped;

    private E2EDaemonInstance(Process? proc, MockIpcServer? mock, Task<string> outDrain, Task<string> errDrain)
    {
        _proc = proc; _mock = mock; _outDrain = outDrain; _errDrain = errDrain; IsUsingExternalBinary = proc is not null;
    }

    public bool IsUsingExternalBinary { get; }
    public IReadOnlyList<FlywheelExportRecordDto>? MockFlywheelRecords => _mock?.FlywheelRecords;

    private static async Task<string> DrainSafeAsync(StreamReader reader) { try { return await reader.ReadToEndAsync(CancellationToken.None).ConfigureAwait(false); } catch { return string.Empty; } }
    public static bool ResolveIsUsingExternalBinary(string? candidateValue) => !string.IsNullOrWhiteSpace(candidateValue);

    public static string? GetConfiguredBinaryPath(string? explicitOverride = null)
    {
        string? raw = explicitOverride ?? Environment.GetEnvironmentVariable(BinaryEnvVar);
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
    }

    public static async Task<E2EDaemonInstance> StartAsync(string machineId, MachineProfileKind profile, string pipeName, string unixSocketPath, string dbFilePath, string? binaryOverride = null, bool requireFirstBootPin = false, string? zonesRoot = null, CancellationToken ct = default)
    {
        string? bin = GetConfiguredBinaryPath(binaryOverride);
        if (bin is null)
        {
            var mock = new MockIpcServer(machineId, profile, pipeName: pipeName, unixSocketPath: unixSocketPath, persistenceFilePath: $"{dbFilePath}.mock.json", requireFirstBootPin: requireFirstBootPin, zonesBaseDir: zonesRoot);
            mock.Start(ct);
            return new E2EDaemonInstance(null, mock, Task.FromResult(string.Empty), Task.FromResult(string.Empty));
        }

        if (!File.Exists(bin)) throw new FileNotFoundException($"Configured daemon binary not found: {bin}", bin);
        bool isDll = bin.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
        var psi = new ProcessStartInfo(isDll ? "dotnet" : bin) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        if (isDll) psi.ArgumentList.Add(bin);
        psi.ArgumentList.Add("--transport=fake");
        psi.ArgumentList.Add($"--pipe={pipeName}");
        psi.ArgumentList.Add($"--socket={unixSocketPath}");
        psi.ArgumentList.Add($"--db={dbFilePath}");
        psi.ArgumentList.Add($"--machine-id={machineId}");
        psi.ArgumentList.Add($"--profile={(profile == MachineProfileKind.SingleY ? "Y" : "Y1Y2")}");
        if (!string.IsNullOrWhiteSpace(zonesRoot)) psi.ArgumentList.Add($"--zones-root={zonesRoot}");
        if (!requireFirstBootPin) psi.ArgumentList.Add("--dev-seed=DEV_SEED_ONLY");

        var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch external daemon process.");
        Task<string> errDrain = DrainSafeAsync(proc.StandardError);
        try
        {
            using var rCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            rCts.CancelAfter(TimeSpan.FromSeconds(15));
            while (true)
            {
                string? line = await proc.StandardOutput.ReadLineAsync(rCts.Token).ConfigureAwait(false);
                if (line is null)
                {
                    string errText = await errDrain.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false);
                    throw new InvalidOperationException($"External daemon exited before ready banner: {errText.Trim()}");
                }
                if (string.Equals(line.Trim(), ReadyLine, StringComparison.Ordinal)) break;
            }
            return new E2EDaemonInstance(proc, null, DrainSafeAsync(proc.StandardOutput), errDrain);
        }
        catch
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
            using (var killCts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                try { await proc.WaitForExitAsync(killCts.Token).ConfigureAwait(false); } catch { }
            }
            try { _ = await errDrain.WaitAsync(TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(false); } catch { }
            proc.Dispose();
            throw;
        }
    }

    public async Task StopAndWaitAsync()
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0) return;
        if (_proc is not null)
        {
            try
            {
                try { if (!_proc.HasExited) _proc.Kill(entireProcessTree: true); } catch { }
                using var exitCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try { await _proc.WaitForExitAsync(exitCts.Token).ConfigureAwait(false); }
                catch (OperationCanceledException ex) { throw new TimeoutException("External daemon process did not exit within 10s.", ex); }
                try { await Task.WhenAll(_outDrain, _errDrain).WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false); } catch { }
            }
            finally { _proc.Dispose(); }
        }
        if (_mock is not null) await _mock.DisposeAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync() => await StopAndWaitAsync().ConfigureAwait(false);
}

public sealed class CrossProcessE2EIntegrationTests
{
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

    private static bool SqliteFilesContainUtf8(string dbPath, string token)
    {
        byte[] needle = Encoding.UTF8.GetBytes(token);
        foreach (string p in new[] { dbPath, $"{dbPath}-wal" })
        {
            if (!File.Exists(p)) continue;
            using var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            byte[] data = new byte[fs.Length];
            int read = 0;
            while (read < data.Length) { int n = fs.Read(data, read, data.Length - read); if (n == 0) break; read += n; }
            if (data.AsSpan(0, read).IndexOf(needle) >= 0) return true;
        }
        return false;
    }

    [Fact]
    public async Task DaemonHostHelper_RespectsExplicitBinaryEnv_AndFailsFastOnMissingPath()
    {
        Assert.False(E2EDaemonInstance.ResolveIsUsingExternalBinary(null));
        Assert.False(E2EDaemonInstance.ResolveIsUsingExternalBinary("   "));
        Assert.True(E2EDaemonInstance.ResolveIsUsingExternalBinary("daemon-bin.exe"));

        string id = Guid.NewGuid().ToString("N");
        // Temp directory cleanup is intentionally omitted per delete_files = false policy.
        string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-e2e", $"chk-{id}")).FullName;
        string missBin = Path.Combine(runDir, "missing-daemon.exe");
        await Assert.ThrowsAsync<FileNotFoundException>(() => E2EDaemonInstance.StartAsync(
            "PB-MISS", MachineProfileKind.SingleY, $"pb-miss-{id}", Path.Combine(runDir, "miss.sock"), Path.Combine(runDir, "miss.db"), binaryOverride: missBin));

        if (E2EDaemonInstance.GetConfiguredBinaryPath() is not null)
        {
            await using var live = await E2EDaemonInstance.StartAsync(
                "PB-EXT-CHK", MachineProfileKind.SingleY, $"pb-chk-{id}", Path.Combine(runDir, "chk.sock"), Path.Combine(runDir, "chk.db"));
            Assert.True(live.IsUsingExternalBinary);
        }
    }

    [AvaloniaFact]
    public async Task FullWorkflow_Handshake_CreateSavePart_Render2D3D_BendCycle_AngleCorrectionFlywheel_AndDaemonRestartPersistence_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            string runId = $"{(profile == MachineProfileKind.SingleY ? "y" : "y1y2")}-{Guid.NewGuid():N}";
            // Temp directory cleanup is intentionally omitted per delete_files = false policy.
            string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-e2e", runId)).FullName;
            string dbPath = Path.Combine(runDir, "state.db");
            string pipe1 = $"pb-e2e-{runId}-b1", sock1 = Path.Combine(runDir, "ipc-b1.sock");
            string pipe2 = $"pb-e2e-{runId}-b2", sock2 = Path.Combine(runDir, "ipc-b2.sock");
            string machineId = profile == MachineProfileKind.SingleY ? "PB-E2E-Y" : "PB-E2E-Y1Y2";
            string expectedProfile = profile == MachineProfileKind.SingleY ? "Y" : "Y1Y2";

            await using var daemon1 = await E2EDaemonInstance.StartAsync(machineId, profile, pipe1, sock1, dbPath);
            if (E2EDaemonInstance.GetConfiguredBinaryPath() is not null) Assert.True(daemon1.IsUsingExternalBinary);

            (string Pipe, string Sock) activeEndpoint = (pipe1, sock1);
            await using var client = new LocalIpcClient($"hmi-e2e-{runId}", pipeName: pipe1, unixSocketPath: sock1,
                customConnector: ct => { var ep = activeEndpoint; return OpenOsEndpointAsync(ep.Pipe, ep.Sock, ct); });
            var hs1 = await client.ConnectAndHandshakeAsync();
            Assert.True(hs1.Accepted); Assert.False(string.IsNullOrWhiteSpace(hs1.LeaseId));
            string oldBootId = hs1.CurrentBootId!;
            client.StartHeartbeatLoop(400);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);

            var localizer = new HmiLocalizer();
            using var shell = new KioskShellViewModel(client, localizer);
            var window = new KioskShellWindow(shell);
            try
            {
                window.Show(); Dispatcher.UIThread.RunJobs();
                Assert.False(shell.IsCoreDisconnected);
                Assert.Equal(machineId, client.MachineId); Assert.Equal(expectedProfile, shell.CurrentProfileCode);

                using var pb01Init = new Pb01NumericalViewModel(shell);
                Assert.True(shell.NavigateTo("PB01", pb01Init, pushReturnTicket: false));
                Pb01NumericalViewModel CurPb01() => Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel);

                Assert.True(CurPb01().RequestNewPart()); Assert.True(CurPb01().SelectNewPartType("NUMERICAL"));

                Assert.True(CurPb01().OpenPunches());
                var pb05 = Assert.IsType<Pb05PunchesViewModel>(shell.CurrentPageViewModel);
                Assert.True(pb05.OpenPicker()); Assert.True(pb05.SelectPickerRow("PUNCH-STD-86")); Assert.True(pb05.ConfirmPickerLoad());
                Assert.True(pb05.RequestUseForBend()); Assert.True(pb05.ConfirmUseForBend()); Assert.True(pb05.NavigateBack());

                Assert.True(CurPb01().OpenDies());
                var pb06 = Assert.IsType<Pb06DiesViewModel>(shell.CurrentPageViewModel);
                Assert.True(pb06.OpenPicker()); Assert.True(pb06.SelectPickerRow("DIE-V24-88")); Assert.True(pb06.ConfirmPickerLoad());
                Assert.True(pb06.NavigateBack());

                Assert.True(shell.NavigateTo("PB07", new Pb07MaterialsViewModel(shell)));
                var pb07 = Assert.IsType<Pb07MaterialsViewModel>(shell.CurrentPageViewModel);
                Assert.True(pb07.SelectMaterial("MAT-S235-3MM")); Assert.True(pb07.NavigateBack());

                Assert.True(CurPb01().EditThickness()); shell.Keypad.SetRawBuffer("3.00"); Assert.True(shell.Keypad.Confirm());
                Assert.True(CurPb01().EditBendField(KeypadFieldSpecs.X)); shell.Keypad.SetRawBuffer("100.00"); Assert.True(shell.Keypad.Confirm());
                Assert.Equal(300, shell.WorkingPart!.ThicknessTicks);
                Assert.Equal(900, shell.WorkingPart.Bends[0].AngleTicks);
                Assert.Equal(50_000, shell.WorkingPart.Bends[0].BendLengthTicks);
                Assert.Equal(10_000, shell.WorkingPart.Bends[0].XTicks);

                var p1Save = CurPb01();
                Assert.True(p1Save.OpenSavePartAs()); shell.Keypad.SetRawBuffer("E2E-PART-01");
                Assert.True(shell.Keypad.Confirm()); Assert.True(await p1Save.LastSaveAsTask!);

                var savedPart = Assert.Single(shell.LatestSnapshot!.Parts, p => p.Name == "E2E-PART-01");
                var calc = savedPart.Bends[0].Calculation!;
                Assert.Equal(CalculationStatus.CalculatedSim, calc.Status);
                Assert.True(calc.PenetrationDepthMm > 0); Assert.True(calc.TargetYLeftMm < 100.0);
                if (profile == MachineProfileKind.SingleY) Assert.Null(calc.TargetYRightMm);
                else Assert.True(calc.TargetYRightMm < 100.0);
                Assert.Null(calc.CrowningMm);
                Assert.Equal(ForceAdvisoryDto.RequiredBadge, calc.ForceAdvisory!.Badge);
                Assert.Equal(RenderSceneDto.RequiredCollisionBadge, shell.LatestSnapshot.CurrentScene!.CollisionBadge);

                Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SetLanguage", "{\"languageCode\":\"EN\"}")).Receipt.Outcome);
                localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
                localizer.SetLanguage("VI"); Dispatcher.UIThread.RunJobs();

                Assert.True(CurPb01().OpenSimulationPreview2D3D()); Dispatcher.UIThread.RunJobs();
                var pv = Assert.IsType<Pb01Preview2D3DViewModel>(shell.CurrentPageViewModel);
                Assert.NotNull(pv.Scene);
                using (var bmp = SkiaScene2DRenderer.RenderToBitmap(pv.Scene, 320, 200, pv.Camera))
                {
                    bool hasScenePixels = false;
                    for (int y = 50; y < 190 && !hasScenePixels; y += 2)
                        for (int x = 20; x < 300 && !hasScenePixels; x += 2)
                            if (bmp.GetPixel(x, y) != SkiaScene2DRenderer.BackgroundColor) hasScenePixels = true;
                    Assert.True(hasScenePixels);
                }
                var mesh = Mesh3DBufferBuilder.BuildTriangulatedBuffers(pv.Scene);
                Assert.False(mesh.BudgetExceeded); Assert.True(mesh.TriangleCount > 0);
                Assert.True(pv.CloseOverlay()); Dispatcher.UIThread.RunJobs(); Assert.Equal("PB01", shell.CurrentScreenId);

                Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"DownBend\\\"}\"}")).Receipt.Outcome);
                Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
                for (int tick = 0; tick < 4; tick++)
                    Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);

                Assert.Equal("Completed", shell.LatestSnapshot.LatestTelemetry!.CyclePhase);
                Assert.True(shell.LatestSnapshot.LatestTelemetry.StoppedEvidence);
                Assert.Equal(1, shell.LatestSnapshot.Statistics!.LifetimeBends);
                Assert.Equal(1, shell.LatestSnapshot.Statistics.SessionBends);

                double prePen = shell.LatestSnapshot.Parts.Single(p => p.PartId == shell.WorkingPart.PartId).Bends[0].Calculation!.PenetrationDepthMm!.Value;
                Assert.True(CurPb01().OpenBendCorrections()); Dispatcher.UIThread.RunJobs();
                var pb08 = Assert.IsType<Pb08CorrectionsViewModel>(shell.CurrentPageViewModel);
                Assert.True(pb08.PreviewCommonAngle("92.0"));
                string obsId = pb08.ActivePreview!.ObservationId;
                Assert.True(await pb08.ApplyPreviewAsync());
                Assert.True(pb08.ActiveBend!.HasAngleCorrectionApplied);
                Assert.True(pb08.ActiveBend.DepthCorrectionMm > 0);
                Assert.Equal(-2.0, pb08.ActiveBend.AngleCorrectionDeg);

                double postPen = shell.LatestSnapshot.Parts.Single(p => p.PartId == shell.WorkingPart.PartId).Bends[0].Calculation!.PenetrationDepthMm!.Value;
                Assert.True(postPen > prePen);

                var dupRes = await client.SendCommandAsync("ApplyAngleCorrection", JsonSerializer.Serialize(new
                {
                    partId = shell.WorkingPart.PartId, bendIndex = 1, observationId = obsId,
                    measuredAngleDeg = 92.0, measuredLocation = "CENTER", observedAppliedDepthMm = postPen
                }, ContractJson.DefaultOptions));
                Assert.Equal(OperationOutcome.NotCommitted, dupRes.Receipt.Outcome);
                Assert.Contains("DUPLICATE_OBSERVATION_ID", dupRes.ValidationErrors);

                await client.StopHeartbeatLoopAsync();
                await daemon1.StopAndWaitAsync();
                Assert.False(await client.SendHeartbeatTickAsync(Environment.TickCount64));
                Assert.True(shell.IsCoreDisconnected);
                Assert.Equal(IpcProtocolV1.CoreDisconnectedCode, shell.BannerCode);

                activeEndpoint = (pipe2, sock2);
                await using var daemon2 = await E2EDaemonInstance.StartAsync(machineId, profile, pipe2, sock2, dbPath);
                var hs2 = await client.ConnectAndHandshakeAsync();
                Assert.True(hs2.Accepted);
                Assert.NotEqual(oldBootId, hs2.CurrentBootId);
                Assert.False(shell.IsCoreDisconnected);

                Assert.Equal("EN", shell.LatestSnapshot.LanguageCode);
                Assert.NotNull(shell.LatestSnapshot.CurrentScene);
                Assert.Equal(RenderSceneDto.RequiredCollisionBadge, shell.LatestSnapshot.CurrentScene!.CollisionBadge);

                var restored = Assert.Single(shell.LatestSnapshot.Parts, p => p.Name == "E2E-PART-01");
                Assert.True(restored.Bends[0].DepthCorrectionMm > 0);
                Assert.Equal(-2.0, restored.Bends[0].AngleCorrectionDeg);
                Assert.Equal(1, shell.LatestSnapshot.Statistics!.LifetimeBends);

                if (!daemon2.IsUsingExternalBinary)
                {
                    var fw = Assert.Single(daemon2.MockFlywheelRecords!, r => r.ObservationId == obsId);
                    Assert.Equal("SIM_DEMO", fw.Origin);
                    Assert.Equal(FlywheelExportRecordDto.RequiredExportSchema, fw.ExportSchema);
                    Assert.Equal("APPLIED", fw.OutcomeStatus);
                }
                else
                {
                    Assert.True(SqliteFilesContainUtf8(dbPath, obsId));
                    Assert.True(SqliteFilesContainUtf8(dbPath, "SIM_DEMO"));
                    Assert.True(SqliteFilesContainUtf8(dbPath, "APPLIED"));
                }

                var rebootDup = await client.SendCommandAsync("ApplyAngleCorrection", JsonSerializer.Serialize(new
                {
                    partId = restored.PartId, bendIndex = 1, observationId = obsId,
                    measuredAngleDeg = 92.0, measuredLocation = "CENTER", observedAppliedDepthMm = restored.Bends[0].Calculation!.PenetrationDepthMm!.Value
                }, ContractJson.DefaultOptions));
                Assert.Equal(OperationOutcome.NotCommitted, rebootDup.Receipt.Outcome);
                Assert.Contains("DUPLICATE_OBSERVATION_ID", rebootDup.ValidationErrors);
            }
            finally
            {
                window.Close(); Dispatcher.UIThread.RunJobs();
            }
        }
    }

    [AvaloniaFact]
    public async Task BlankDatabase_FirstBootProvision_UnlockService_SwitchMachineProfile_AndDaemonRestart_PersistsPinAndProfile()
    {
        string runId = $"fb-{Guid.NewGuid():N}";
        string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-e2e", runId)).FullName;
        string dbPath = Path.Combine(runDir, "blank.db");
        string pipe1 = $"pb-fb-{runId}-b1", sock1 = Path.Combine(runDir, "fb-b1.sock");
        string pipe2 = $"pb-fb-{runId}-b2", sock2 = Path.Combine(runDir, "fb-b2.sock");
        (string Pipe, string Sock) activeEp = (pipe1, sock1);

        await using var daemon1 = await E2EDaemonInstance.StartAsync("PB-E2E-AUTH", MachineProfileKind.SingleY, pipe1, sock1, dbPath, requireFirstBootPin: true);
        await using var client = new LocalIpcClient($"hmi-fb-{runId}", pipeName: pipe1, unixSocketPath: sock1,
            customConnector: ct => { var ep = activeEp; return OpenOsEndpointAsync(ep.Pipe, ep.Sock, ct); });
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer());
        Assert.True(shell.FirstBootPinRequired);
        Assert.Equal(UserRole.Operator, shell.CurrentRole);
        Assert.Equal("Y", shell.CurrentProfileCode);

        Assert.False(await shell.UnlockServiceAsync("975310", "SVC-E2E-KEY-01"));
        Assert.Equal(IpcProtocolV1.FirstBootPinRequiredCode, shell.LastAuthOrProfileError);
        Assert.True(await shell.ProvisionFirstBootAsync("2468", "975310", "SVC-E2E-KEY-01"));
        Assert.False(shell.FirstBootPinRequired);
        Assert.True(await shell.UnlockServiceAsync("975310", "SVC-E2E-KEY-01"));
        Assert.Equal(UserRole.Service, shell.CurrentRole);
        Assert.True(await shell.SwitchMachineProfileAsync("Y1Y2"));
        Assert.Equal("Y1Y2", shell.CurrentProfileCode);
        Assert.Equal(2L, shell.LatestSnapshot!.Profile.ProfileRevision);

        await daemon1.StopAndWaitAsync();
        activeEp = (pipe2, sock2);
        await using var daemon2 = await E2EDaemonInstance.StartAsync("PB-E2E-AUTH", MachineProfileKind.SingleY, pipe2, sock2, dbPath, requireFirstBootPin: true);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.False(shell.FirstBootPinRequired);
        Assert.Equal(UserRole.Operator, shell.CurrentRole);
        Assert.Equal("Y1Y2", shell.CurrentProfileCode);
        Assert.Equal(2L, shell.LatestSnapshot.Profile.ProfileRevision);
        Assert.False(await shell.UnlockServiceAsync("000000", "SVC-E2E-KEY-01"));
        Assert.True(await shell.UnlockServiceAsync("975310", "SVC-E2E-KEY-01"));
        Assert.Equal(UserRole.Service, shell.CurrentRole);
    }

    [AvaloniaFact]
    public async Task TransferAndInformation_Export_Inspect_SkipRenameOverwrite_OperatorProgramOnly_ClosedDxf_AndSystemInfo_RoundTripAcrossDaemon()
    {
        string runId = $"u4a-{Guid.NewGuid():N}";
        string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-e2e", runId)).FullName;
        string dbPath = Path.Combine(runDir, "u4a.db"), zonesDir = Directory.CreateDirectory(Path.Combine(runDir, "zones")).FullName;
        string pipe = $"pb-u4a-{runId}", sock = Path.Combine(runDir, "u4a.sock");

        await using var daemon = await E2EDaemonInstance.StartAsync("PB-E2E-U4A", MachineProfileKind.DualY1Y2, pipe, sock, dbPath, zonesRoot: zonesDir);
        await using var client = new LocalIpcClient($"hmi-u4a-{runId}", pipeName: pipe, unixSocketPath: sock, customConnector: ct => OpenOsEndpointAsync(pipe, sock, ct));
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        var partDto = new PartProgramDto("PART-E2E-1", "E2EBracket", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
            [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(partDto, ContractJson.DefaultOptions))).Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePunch", JsonSerializer.Serialize(new PunchDto("PUNCH-E2E-FREE", "FreePunchE2E", 1, 115.0, 1.0, 86.0, 45.0, true, "DEMO"), ContractJson.DefaultOptions))).Receipt.Outcome);

        using var shell = new KioskShellViewModel(client, new HmiLocalizer());
        shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-E2E-1")));
        Assert.True(shell.NavigateTo("TRANSFER", pushReturnTicket: false));
        var tr = Assert.IsType<TransferViewModel>(shell.CurrentPageViewModel);

        // 1) Export .pbpart.json with dependency closure + .pblib.json bare stem
        Assert.True(tr.ToggleExportKey("PART_PART-E2E-1"));
        tr.PackageNameRaw = "PkgE2EPart.pbpart.json"; tr.CommentRaw = "E2E Shift"; tr.IncludeDependenciesConsent = true;
        Assert.True(tr.BeginStageExport()); Assert.True(await tr.ExecuteExportAsync());
        Assert.NotNull(tr.LastExportManifest);

        Assert.True(tr.SetDirection("EXPORT"));
        Assert.True(tr.ToggleExportKey("PUNCH_PUNCH-STD-86")); Assert.True(tr.ToggleExportKey("PUNCH_PUNCH-E2E-FREE"));
        tr.PackageNameRaw = "PkgE2ETools";
        Assert.True(tr.BeginStageExport()); Assert.True(await tr.ExecuteExportAsync());

        // 2) Inspect & Rename import as Setup
        Assert.True(tr.SetDirection("IMPORT"));
        Assert.True(await tr.RefreshZoneAsync());
        Assert.Contains(tr.ZoneFiles, f => f.FileName == "PkgE2EPart.pbpart.json");
        Assert.Contains(tr.ZoneFiles, f => f.FileName == "PkgE2ETools.pblib.json");

        Assert.True(await tr.InspectPackageAsync("PkgE2EPart.pbpart.json"));
        Assert.Equal("E2E Shift", tr.InspectedComment);
        Assert.Null(tr.InspectedItems.Single(i => i.Kind == "punch").Profile);
        Assert.True(tr.SetConflictDecision("PART_PART-E2E-1", 2, "E2EBracket_Copy"));
        Assert.True(tr.SetConflictDecision("PUNCH_PUNCH-STD-86", 2, "StdPunch_E2E"));
        Assert.True(tr.SetConflictDecision("DIE_DIE-V24-88", 2, "StdDie_E2E"));
        Assert.True(tr.SetConflictDecision("MATERIAL_MAT-S235-3MM", 2, "S235_E2E"));
        Assert.True(tr.BeginStageImport()); Assert.True(await tr.ExecuteImportAsync());
        Assert.Contains(shell.LatestSnapshot!.Parts, p => p.Name == "E2EBracket_Copy" && p.ValidationRequired);
        Assert.False(shell.LatestSnapshot.Punches.Single(p => p.Name == "StdPunch_E2E").GeometryUsable);

        // 3) Operator program-only import (selectedKeys contains only PART_*, exact local dep match)
        Assert.True(await shell.LockToOperatorAsync());
        Assert.True(await tr.InspectPackageAsync("PkgE2EPart.pbpart.json"));
        Assert.Equal(["PART_PART-E2E-1"], tr.SelectedImportKeys);
        Assert.True(tr.SetConflictDecision("PART_PART-E2E-1", 2, "E2EBracket_Op"));
        Assert.True(tr.BeginStageImport()); Assert.True(await tr.ExecuteImportAsync());
        Assert.Contains(shell.LatestSnapshot.Parts, p => p.Name == "E2EBracket_Op");

        // 4) Setup Skip + Overwrite receipts (SKIPPED has LocalId == null)
        Assert.True(await shell.UnlockSetupAsync("2468"));
        Assert.True(await tr.InspectPackageAsync("PkgE2ETools.pblib.json"));
        Assert.True(tr.SetConflictDecision("PUNCH_PUNCH-STD-86", 1));
        Assert.True(tr.SetConflictDecision("PUNCH_PUNCH-E2E-FREE", 3));
        Assert.True(tr.BeginStageImport()); Assert.True(await tr.ExecuteImportAsync());
        Assert.Contains(tr.LastReceipts, r => r.SourceKey == "PUNCH_PUNCH-STD-86" && r.LocalId is null && r.Action == "SKIPPED");
        Assert.Contains(tr.LastReceipts, r => r.SourceKey == "PUNCH_PUNCH-E2E-FREE" && r.Action == "OVERWRITTEN");

        // 5) Closed LWPOLYLINE DXF draft tool import
        string localZoneDir = Directory.CreateDirectory(Path.Combine(zonesDir, "local")).FullName;
        const string closedDxf = "0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n0\nLWPOLYLINE\n90\n4\n70\n1\n10\n0\n20\n0\n10\n20\n20\n0\n10\n20\n20\n100\n10\n0\n20\n100\n0\nENDSEC\n0\nEOF\n";
        File.WriteAllText(Path.Combine(localZoneDir, "ClosedTool.dxf"), closedDxf, Encoding.UTF8);
        Assert.True(await tr.RefreshZoneAsync());
        Assert.True(tr.SelectZoneFile("ClosedTool.dxf"));
        tr.DxfToolKind = "PUNCH"; tr.DxfToolIdRaw = "DXF-E2E-P1"; tr.DxfToolNameRaw = "DxfE2EPunch"; tr.DxfRadiusRaw = "1.5"; tr.DxfAngleRaw = "85.0";
        Assert.True(await tr.ImportDxfToolAsync());
        var dxfPunch = Assert.Single(shell.LatestSnapshot!.Punches, p => p.PunchId == "DXF-E2E-P1");
        Assert.Equal((100.0, 1.5, 85.0, false, "DXF_IMPORT_UNVERIFIED"), (dxfPunch.HeightMm, dxfPunch.RadiusMm, dxfPunch.AngleDeg, dxfPunch.GeometryUsable, dxfPunch.Provenance));

        // 6) InformationViewModel SystemGetInfo + Service dataAlias
        Assert.True(shell.NavigateTo("INFORMATION"));
        var info = Assert.IsType<InformationViewModel>(shell.CurrentPageViewModel);
        Assert.True(await info.RefreshAsync());
        Assert.Contains("1.1.0", info.GetField("application")!.Value);
        Assert.Equal(("SMC606_SIM", "Y1·Y2·X", "Y1·Y2·X", "SIM_ONLY", "false", "UNAVAILABLE"),
            (info.GetField("controllerMode")!.Value, info.GetField("axesDeclared")!.Value, info.GetField("axesReported")!.Value, info.GetField("capMode")!.Value, info.GetField("cap3d")!.Value, info.GetField("diskProtection")!.Quality));
        Assert.Null(info.GetField("dataAlias"));

        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Assert.True(await info.RefreshAsync());
        Assert.Equal("machine-data://DEMO/config", info.GetField("dataAlias")!.Value);
    }

    [AvaloniaFact]
    public async Task BackupRestore_FullLifecycle_Create_DryRun_Preimage_ApplyRestore_DaemonRebootActivation_PostVerify_AndRollback_AcrossDaemonRestarts()
    {
        string runId = $"u4b-{Guid.NewGuid():N}";
        string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-e2e", runId)).FullName;
        string dbPath = Path.Combine(runDir, "u4b.db"), zonesDir = Directory.CreateDirectory(Path.Combine(runDir, "zones")).FullName;
        string pipe1 = $"pb-u4b-{runId}-b1", sock1 = Path.Combine(runDir, "u4b-b1.sock");
        string pipe2 = $"pb-u4b-{runId}-b2", sock2 = Path.Combine(runDir, "u4b-b2.sock");
        string pipe3 = $"pb-u4b-{runId}-b3", sock3 = Path.Combine(runDir, "u4b-b3.sock");
        (string Pipe, string Sock) activeEp = (pipe1, sock1);

        await using var daemon1 = await E2EDaemonInstance.StartAsync("PB-E2E-BKP", MachineProfileKind.DualY1Y2, pipe1, sock1, dbPath, zonesRoot: zonesDir);
        await using var client = new LocalIpcClient($"hmi-u4b-{runId}", pipeName: pipe1, unixSocketPath: sock1,
            customConnector: ct => { var ep = activeEp; return OpenOsEndpointAsync(ep.Pipe, ep.Sock, ct); });
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);

        var partDto = new PartProgramDto("PART-BKP-1", "BkpPart", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
            [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(partDto, ContractJson.DefaultOptions))).Receipt.Outcome);
        Assert.True(client.LatestSnapshot!.MachineReady);

        using var shell = new KioskShellViewModel(client, new HmiLocalizer());
        Assert.True(await shell.UnlockSetupAsync("2468"));
        Assert.True(shell.NavigateTo("BACKUP-RESTORE", pushReturnTicket: false));
        var br = Assert.IsType<BackupRestoreViewModel>(shell.CurrentPageViewModel);

        // 1) Create baseline backup (VI / AUTO) + disposable backup
        br.BackupNameRaw = "BaselineViAuto"; br.BackupCommentRaw = "E2E Baseline";
        Assert.True(await br.CreateBackupAsync());
        Assert.Equal("BKP-0001", br.LastBackupId);
        Assert.True(File.Exists(Path.Combine(zonesDir, "local", "BKP-0001.pbcfg.json")));

        br.BackupNameRaw = "TempToDelete"; br.BackupCommentRaw = "Disposable";
        Assert.True(await br.CreateBackupAsync());
        Assert.Equal("BKP-0002", br.LastBackupId);

        // 2) Mutate committed runtime config to EN / SEMI
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SetLanguage", "{\"languageCode\":\"EN\"}")).Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SetOperatingMode", "{\"mode\":\"SEMI\"}")).Receipt.Outcome);
        Assert.Equal(("EN", "SEMI"), (shell.LatestSnapshot!.LanguageCode, shell.LatestSnapshot.OperatingMode));

        // 3) Unlock Service -> Delete disposable backup -> DryRun -> SavePreimage -> ApplyRestore
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Assert.True(br.SelectBackup("BKP-0002"));
        br.DeleteNameConfirmRaw = "WrongName";
        Assert.False(await br.DeleteBackupAsync()); Assert.Equal("CONFIRMATION_MISMATCH", br.LastErrorCode);
        br.DeleteNameConfirmRaw = "TempToDelete";
        Assert.True(await br.DeleteBackupAsync());
        Assert.DoesNotContain(br.Entries, e => e.BackupId == "BKP-0002");

        Assert.True(br.SelectBackup("BKP-0001"));
        Assert.True(await br.DryRunAsync());
        Assert.Contains("Preferences.LanguageCode:EN->VI", br.DryRunPreview!.ChangedTokens);
        Assert.Contains("Preferences.OperatingMode:SEMI->AUTO", br.DryRunPreview.ChangedTokens);

        Assert.True(await br.SavePreimageAsync());
        string preimage1 = br.PreimageBackupId!;
        Assert.Equal("PREPARED", br.RestoreStage);

        // Protected preimage cannot be deleted
        br.DeleteNameConfirmRaw = $"Preimage_BKP-0001";
        Assert.False(await br.DeleteBackupAsync(preimage1));
        Assert.Equal("PROTECTED_BACKUP_CANNOT_DELETE", br.LastErrorCode);

        br.MachineIdConfirmRaw = "PB-E2E-BKP"; br.ScopeAckChecked = true;
        Assert.True(await br.ApplyRestoreAsync());
        Assert.Equal(("PENDING_RESTART", true, "EN", "SEMI", false),
            (br.RestoreStage, br.RestartRequired, shell.LatestSnapshot.LanguageCode, shell.LatestSnapshot.OperatingMode, shell.LatestSnapshot.MachineReady));
        Assert.True(shell.LatestSnapshot.ParametersQuit!.RestartRequired);
        Assert.All(shell.LatestSnapshot.Parts, p => Assert.True(p.ValidationRequired));

        Assert.False(await br.PostVerifyAsync());
        Assert.Equal("RESTART_REQUIRED_BEFORE_VERIFY", br.LastErrorCode);

        // 4) Reboot daemon1 -> daemon2: VI / AUTO activates, VERIFY_REQUIRED, MachineReady == false -> PostVerify -> VERIFIED_SIM
        await daemon1.StopAndWaitAsync();
        activeEp = (pipe2, sock2);
        await using var daemon2 = await E2EDaemonInstance.StartAsync("PB-E2E-BKP", MachineProfileKind.DualY1Y2, pipe2, sock2, dbPath, zonesRoot: zonesDir);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Assert.True(await br.RefreshAsync());

        Assert.Equal(("VERIFY_REQUIRED", false, "VI", "AUTO", false),
            (br.RestoreStage, br.RestartRequired, shell.LatestSnapshot.LanguageCode, shell.LatestSnapshot.OperatingMode, shell.LatestSnapshot.MachineReady));
        Assert.True(await br.PostVerifyAsync());
        Assert.Equal(("VERIFIED_SIM", false, false), (br.RestoreStage, br.RestartRequired, shell.LatestSnapshot.MachineReady));
        Assert.All(shell.LatestSnapshot.Parts, p => Assert.True(p.ValidationRequired));

        // 5) Rollback branch: set EN -> DryRun BKP-0001 -> SavePreimage (captures EN) -> ApplyRestore -> Rollback -> Reboot daemon3 -> EN restored -> PostVerify -> VERIFIED_SIM
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SetLanguage", "{\"languageCode\":\"EN\"}")).Receipt.Outcome);
        Assert.True(br.SelectBackup("BKP-0001"));
        Assert.True(await br.DryRunAsync());
        Assert.True(await br.SavePreimageAsync());
        string preimage2 = br.PreimageBackupId!;
        br.MachineIdConfirmRaw = "PB-E2E-BKP"; br.ScopeAckChecked = true;
        Assert.True(await br.ApplyRestoreAsync());
        Assert.Equal("PENDING_RESTART", br.RestoreStage);

        Assert.True(await br.RollbackAsync());
        Assert.Equal(("PENDING_RESTART", true, preimage2), (br.RestoreStage, br.RestartRequired, br.ActiveRestoredBackupId));
        Assert.False(await br.DeleteBackupAsync(preimage2));
        Assert.Equal("RESTART_REQUIRED_PENDING", br.LastErrorCode);

        await daemon2.StopAndWaitAsync();
        activeEp = (pipe3, sock3);
        await using var daemon3 = await E2EDaemonInstance.StartAsync("PB-E2E-BKP", MachineProfileKind.DualY1Y2, pipe3, sock3, dbPath, zonesRoot: zonesDir);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));
        Assert.True(await br.RefreshAsync());
        Assert.Equal(("VERIFY_REQUIRED", "EN", "AUTO", false),
            (br.RestoreStage, shell.LatestSnapshot.LanguageCode, shell.LatestSnapshot.OperatingMode, shell.LatestSnapshot.MachineReady));
        Assert.True(await br.PostVerifyAsync());
        Assert.Equal(("VERIFIED_SIM", false, false), (br.RestoreStage, br.RestartRequired, shell.LatestSnapshot.MachineReady));
        br.DeleteNameConfirmRaw = "Preimage_BKP-0001";
        Assert.False(await br.DeleteBackupAsync(preimage2));
        Assert.Equal("PROTECTED_BACKUP_CANNOT_DELETE", br.LastErrorCode);
    }

    [AvaloniaFact]
    public async Task StatisticsAndServiceLogs_ResetPeriod_Query_Export_Rotate_Delete_AndRebootSessionZero_AcrossDaemonRestarts()
    {
        string runId = $"u5a-{Guid.NewGuid():N}";
        string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-e2e", runId)).FullName;
        string dbPath = Path.Combine(runDir, "u5a.db"), zonesDir = Directory.CreateDirectory(Path.Combine(runDir, "zones")).FullName;
        string pipe1 = $"pb-u5a-{runId}-b1", sock1 = Path.Combine(runDir, "u5a-b1.sock");
        string pipe2 = $"pb-u5a-{runId}-b2", sock2 = Path.Combine(runDir, "u5a-b2.sock");
        (string Pipe, string Sock) activeEp = (pipe1, sock1);

        await using var daemon1 = await E2EDaemonInstance.StartAsync("PB-E2E-U5A", MachineProfileKind.DualY1Y2, pipe1, sock1, dbPath, zonesRoot: zonesDir);
        await using var client = new LocalIpcClient($"hmi-u5a-{runId}", pipeName: pipe1, unixSocketPath: sock1,
            customConnector: ct => { var ep = activeEp; return OpenOsEndpointAsync(ep.Pipe, ep.Sock, ct); });
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);

        var partDto = new PartProgramDto("PART-U5A-1", "StatsPart", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
            [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(partDto, ContractJson.DefaultOptions))).Receipt.Outcome);

        // Run 2 completed bend cycles -> LifetimeBends = 2, PeriodBends = 2, SessionBends = 2
        for (int c = 0; c < 2; c++)
        {
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"DownBend\\\"}\"}")).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
            for (int tick = 0; tick < 4; tick++)
                Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
        }

        using var shell = new KioskShellViewModel(client, new HmiLocalizer());
        Assert.True(shell.NavigateTo("STATISTICS", pushReturnTicket: false));
        var st = Assert.IsType<StatisticsViewModel>(shell.CurrentPageViewModel);
        Assert.Equal(("2", "2", "2", "N/A"),
            (st.GetMetric("bends")!.LifetimeText, st.GetMetric("bends")!.PeriodText, st.GetMetric("bends")!.SessionText, st.GetMetric("pumpMs")!.LifetimeText));

        // Setup role rejected on StatisticsResetPeriod
        Assert.True(await shell.UnlockSetupAsync("2468"));
        Assert.False(st.BeginResetPreview()); Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, st.LastErrorCode);

        // Unlock Service -> wrong confirmation rejected -> exact "RESET" zeroes Period while keeping Lifetime & Session
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"), $"UnlockSvc:{shell.LastAuthOrProfileError}");
        Assert.True(st.BeginResetPreview(), $"BeginReset1:{st.LastErrorCode}");
        st.ConfirmationInput = "reset";
        Assert.False(await st.ConfirmResetPeriodAsync()); Assert.Equal(("CONFIRMATION_MISMATCH", "reset"), (st.LastErrorCode, st.ConfirmationInput));
        st.ConfirmationInput = "RESET";
        Assert.True(await st.ConfirmResetPeriodAsync(), $"ConfirmReset1:{st.LastErrorCode}");
        Assert.Equal(("2", "0", "2"), (st.GetMetric("bends")!.LifetimeText, st.GetMetric("bends")!.PeriodText, st.GetMetric("bends")!.SessionText));

        // Complete 1 more cycle so PeriodBends = 1, LifetimeBends = 3, SessionBends = 3, then reset again to generate >= 2 STATS_PERIOD_RESET logs
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"SetPedal\",\"parametersJson\":\"{\\\"pedal\\\":\\\"DownBend\\\"}\"}")).Receipt.Outcome);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"StartCycle\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
        for (int tick = 0; tick < 4; tick++)
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.Equal(("3", "1", "3"), (st.GetMetric("bends")!.LifetimeText, st.GetMetric("bends")!.PeriodText, st.GetMetric("bends")!.SessionText));

        Assert.True(st.BeginResetPreview(), $"BeginReset2:{st.LastErrorCode}"); st.ConfirmationInput = "RESET"; Assert.True(await st.ConfirmResetPeriodAsync(), $"ConfirmReset2:{st.LastErrorCode}");
        Assert.Equal(("3", "0", "3"), (st.GetMetric("bends")!.LifetimeText, st.GetMetric("bends")!.PeriodText, st.GetMetric("bends")!.SessionText));

        // Navigate to SERVICE-LOGS: Query + Invalid UTC + Export + Rotate + Delete
        Assert.True(shell.NavigateTo("SERVICE-LOGS"), "NavLogs");
        var sl = Assert.IsType<ServiceLogsViewModel>(shell.CurrentPageViewModel);
        Assert.True(await sl.RefreshAsync(), $"LogsRefresh1:{sl.LastErrorCode}");
        Assert.Contains(sl.VisibleItems, r => r.Code == "STATS_PERIOD_RESET" && r.Source == "STATS");
        var resetAuditRow = sl.VisibleItems.First(r => r.Code == "STATS_PERIOD_RESET" && r.Source == "STATS");

        sl.FromUtcInput = "invalid-utc";
        Assert.False(await sl.RefreshAsync());
        Assert.Equal(("INVALID_UTC_RANGE", "invalid-utc"), (sl.LastErrorCode, sl.FromUtcInput));
        Assert.NotEmpty(sl.VisibleItems);
        sl.FromUtcInput = string.Empty;
        Assert.True(await sl.RefreshAsync(), $"LogsRefresh2:{sl.LastErrorCode}");

        Assert.True(await sl.ExportFilteredAsync(), $"LogsExport:{sl.LastErrorCode}");
        Assert.Equal(ServiceLogsViewModel.ExportAliasUri, sl.ExportAlias);
        var exp = JsonSerializer.Deserialize<ServiceLogExportWire>(sl.ExportedJsonPreview!, new JsonSerializerOptions(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true })!;
        Assert.Equal(("DEMO_SERVICE_LOGS/1", true, "PB-E2E-U5A"), (exp.Schema, exp.Redacted, exp.MachineId));
        Assert.Contains(exp.Items, r => r.Code == "STATS_PERIOD_RESET");

        // Exercise ServiceLogsRotate (negative retention rejected + valid retention committed)
        Assert.True(sl.BeginRotatePreview(-1));
        Assert.False(await sl.ConfirmRotateAsync());
        Assert.Equal("INVALID_RETENTION_COUNT", sl.LastErrorCode);
        Assert.True(sl.BeginRotatePreview(5), $"BeginRotate:{sl.LastErrorCode}");
        Assert.True(await sl.ConfirmRotateAsync(), $"ConfirmRotate:{sl.LastErrorCode}");
        Assert.NotNull(sl.LastPurgedCount);

        // Exercise ServiceLogsDelete: wrong confirmation, missing ID, protected audit entry, and unprotected entry on Mock
        Assert.True(sl.SelectRecord(resetAuditRow.SequenceId));
        Assert.True(sl.BeginDeleteSelected());
        sl.DeleteConfirmationInput = "delete";
        Assert.False(await sl.ConfirmDeleteSelectedAsync());
        Assert.Equal(("CONFIRMATION_MISMATCH", "delete"), (sl.LastErrorCode, sl.DeleteConfirmationInput));
        sl.DeleteConfirmationInput = "DELETE";
        Assert.False(await sl.ConfirmDeleteSelectedAsync());
        Assert.Equal("LOG_ENTRY_PROTECTED", sl.LastErrorCode);
        Assert.Contains(sl.VisibleItems, r => r.SequenceId == resetAuditRow.SequenceId);
        sl.CancelDeletePreview();

        var notFoundDel = await client.SendCommandAsync("ServiceLogsDelete", "{\"sequenceId\":999999,\"confirmationText\":\"DELETE\"}");
        Assert.Equal(OperationOutcome.NotCommitted, notFoundDel.Receipt.Outcome);
        Assert.Contains("LOG_ENTRY_NOT_FOUND", notFoundDel.ValidationErrors);

        if (!daemon1.IsUsingExternalBinary)
        {
            sl.SearchText = "STORAGE_CHECK";
            Assert.True(await sl.RefreshAsync());
            var unprot = Assert.Single(sl.VisibleItems);
            Assert.True(sl.SelectRecord(unprot.SequenceId));
            Assert.True(sl.BeginDeleteSelected());
            sl.DeleteConfirmationInput = "DELETE";
            Assert.True(await sl.ConfirmDeleteSelectedAsync());
            Assert.Empty(sl.VisibleItems);
            sl.SearchText = string.Empty;
            Assert.True(await sl.RefreshAsync());
        }

        // Role revoke wipes cached logs & export
        Assert.True(await shell.LockToOperatorAsync());
        Assert.True(sl.IsRestricted); Assert.Empty(sl.VisibleItems); Assert.Null(sl.ExportedJsonPreview);

        // Reboot daemon1 -> daemon2: SessionBends resets to 0 while LifetimeBends = 3 and PeriodBends = 0 persist
        await daemon1.StopAndWaitAsync();
        activeEp = (pipe2, sock2);
        await using var daemon2 = await E2EDaemonInstance.StartAsync("PB-E2E-U5A", MachineProfileKind.DualY1Y2, pipe2, sock2, dbPath, zonesRoot: zonesDir);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.True(shell.NavigateTo("STATISTICS", pushReturnTicket: false));
        st = Assert.IsType<StatisticsViewModel>(shell.CurrentPageViewModel);
        Assert.Equal(("3", "0", "0"), (st.GetMetric("bends")!.LifetimeText, st.GetMetric("bends")!.PeriodText, st.GetMetric("bends")!.SessionText));
    }

    [AvaloniaFact]
    public async Task ParametersAndQuit_WriteRealLocked_PreviewApplyDemoRestart_SameBootBlocked_RebootVerifyReadback_AndQuitConfirmLeaseRelease_AcrossDaemonRestarts()
    {
        string runId = $"u5b-{Guid.NewGuid():N}";
        string runDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "pressbrake-e2e", runId)).FullName;
        string dbPath = Path.Combine(runDir, "u5b.db"), zonesDir = Directory.CreateDirectory(Path.Combine(runDir, "zones")).FullName;
        string pipe1 = $"pb-u5b-{runId}-b1", sock1 = Path.Combine(runDir, "u5b-b1.sock");
        string pipe2 = $"pb-u5b-{runId}-b2", sock2 = Path.Combine(runDir, "u5b-b2.sock");
        (string Pipe, string Sock) activeEp = (pipe1, sock1);

        await using var daemon1 = await E2EDaemonInstance.StartAsync("PB-E2E-U5B", MachineProfileKind.DualY1Y2, pipe1, sock1, dbPath, zonesRoot: zonesDir);
        await using var client = new LocalIpcClient($"hmi-u5b-{runId}", pipeName: pipe1, unixSocketPath: sock1,
            customConnector: ct => { var ep = activeEp; return OpenOsEndpointAsync(ep.Pipe, ep.Sock, ct); });
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);

        var partDto = new PartProgramDto("PART-U5B-1", "ParamsE2EPart", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
            [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SavePart", JsonSerializer.Serialize(partDto, ContractJson.DefaultOptions))).Receipt.Outcome);
        Assert.True(client.LatestSnapshot!.MachineReady);

        using var shell = new KioskShellViewModel(client, new HmiLocalizer());
        shell.LoadWorkingPart(WorkingPartState.FromDto(shell.LatestSnapshot!.Parts.Single(p => p.PartId == "PART-U5B-1")));
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));

        var paramsVm = new ParametersQuitViewModel(shell, "PARAMETERS");
        Assert.True(shell.NavigateTo("PARAMETERS-QUIT", paramsVm, pushReturnTicket: false));

        // 1) ParametersWriteReal rejected with REAL_PARAMETERS_NO_SCHEMA_LOCKED
        Assert.False(await paramsVm.TryWriteRealParametersAsync());
        Assert.Equal("REAL_PARAMETERS_NO_SCHEMA_LOCKED", paramsVm.LastErrorCode);

        // 2) ParametersPreviewDemo + ParametersApplyDemo (A -> B sets RESTART_REQUIRED, Stored != Runtime, MachineReady == false)
        paramsVm.RawDemoLabel = "E2E-SHIFT-B";
        paramsVm.RawDemoTimeoutMs = "2500";
        paramsVm.RawDemoModeEnum = "B";
        Assert.True(await paramsVm.PreviewDiffAsync(), $"Preview:{paramsVm.LastErrorCode}");
        Assert.True(paramsVm.ActiveDiffPreview!.WillRequireRestart);
        Assert.True(await paramsVm.ApplyDemoAsync(), $"Apply:{paramsVm.LastErrorCode}");

        Assert.Equal(("E2E-SHIFT-B", 2500, "B", 2L), (paramsVm.StoredDemo.DemoLabel, paramsVm.StoredDemo.DemoTimeoutMs, paramsVm.StoredDemo.DemoModeEnum, paramsVm.StoredDemo.DemoRevision));
        Assert.Equal(("DEMO", 1000, "A"), (shell.LatestSnapshot.ParametersQuit!.DemoLabel, shell.LatestSnapshot.ParametersQuit.DemoTimeoutMs, shell.LatestSnapshot.ParametersQuit.DemoModeEnum));
        Assert.True(shell.LatestSnapshot.ParametersQuit.RestartRequired);
        Assert.False(shell.LatestSnapshot.MachineReady);
        Assert.True(paramsVm.IsBackupRecommended);

        // 3) Same-boot ParametersVerifyReadback rejected with RESTART_REQUIRED_BEFORE_VERIFY
        Assert.False(await paramsVm.VerifyRuntimeReadbackAsync());
        Assert.Equal("RESTART_REQUIRED_BEFORE_VERIFY", paramsVm.LastErrorCode);

        // 4) Reboot daemon1 -> daemon2 -> ParametersVerifyReadback copies Stored -> Runtime, VERIFIED_SIM, MachineReady == false
        await daemon1.StopAndWaitAsync();
        activeEp = (pipe2, sock2);
        await using var daemon2 = await E2EDaemonInstance.StartAsync("PB-E2E-U5B", MachineProfileKind.DualY1Y2, pipe2, sock2, dbPath, zonesRoot: zonesDir);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("TransportCommand", "{\"operation\":\"Heartbeat\",\"parametersJson\":\"{}\"}")).Receipt.Outcome);
        Assert.True(await shell.UnlockServiceAsync("975310", "DEV-SVC-KEY-01"));

        Assert.Equal(("DEMO", 1000, "A", true, false),
            (shell.LatestSnapshot.ParametersQuit!.DemoLabel, shell.LatestSnapshot.ParametersQuit.DemoTimeoutMs, shell.LatestSnapshot.ParametersQuit.DemoModeEnum, shell.LatestSnapshot.ParametersQuit.RestartRequired, shell.LatestSnapshot.MachineReady));
        Assert.True(await paramsVm.VerifyRuntimeReadbackAsync(), $"Verify:{paramsVm.LastErrorCode}");
        Assert.Equal(("VERIFIED_SIM", "E2E-SHIFT-B", 2500, "B", false, false),
            (paramsVm.DemoStage, shell.LatestSnapshot.ParametersQuit.DemoLabel, shell.LatestSnapshot.ParametersQuit.DemoTimeoutMs, shell.LatestSnapshot.ParametersQuit.DemoModeEnum, shell.LatestSnapshot.ParametersQuit.RestartRequired, shell.LatestSnapshot.MachineReady));

        // 5) QuitPrepare -> QuitConfirm (CLOSED_SIM, active lease released so old lease command gets INVALID_OR_EXPIRED_LEASE) -> Re-handshake (OPEN)
        var quitVm = new ParametersQuitViewModel(shell, "QUIT");
        Assert.True(shell.NavigateTo("PARAMETERS-QUIT", quitVm, pushReturnTicket: false));
        string oldLeaseId = client.LeaseId!;
        Assert.True(await quitVm.PrepareQuitAsync(), $"QuitPrepare:{quitVm.LastErrorCode}");
        Assert.Equal("PREPARING_QUIT", quitVm.QuitStage);
        Assert.True(await quitVm.ConfirmQuitAsync(), $"QuitConfirm:{quitVm.LastErrorCode}");
        Assert.Equal(("CLOSED_SIM", true, false), (quitVm.QuitStage, quitVm.IsOwnershipReleased, shell.LatestSnapshot.MachineReady));

        var rejectedOnReleasedLease = await client.SendCommandAsync("SetLanguage", "{\"languageCode\":\"EN\"}");
        Assert.Contains(IpcProtocolV1.InvalidLeaseCode, rejectedOnReleasedLease.ValidationErrors);
        Assert.True(shell.IsCoreDisconnected);

        Assert.True(await quitVm.ReconnectSessionAsync());
        Assert.False(shell.IsCoreDisconnected);
        Assert.NotEqual(oldLeaseId, client.LeaseId);
        Assert.Equal(("OPEN", "OPEN", false), (quitVm.QuitStage, shell.LatestSnapshot.ParametersQuit.QuitLifecyclePhase, quitVm.IsOwnershipReleased));
    }
}
