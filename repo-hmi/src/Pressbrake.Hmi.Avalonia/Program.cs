using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.Features.Simulation;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;

namespace Pressbrake.Hmi.Avalonia;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        args ??= [];
        var localizer = new HmiLocalizer();
        if (HasFlag(args, "--self-check"))
        {
            var v2Loc = new DelemV2Localizer();
            int distinctIcons = DelemV2Icons.PathDataByKey.Values.Distinct(StringComparer.Ordinal).Count();
            if (HmiAppBuilder.MaxGpuCacheBytes != 128L * 1024 * 1024
                || string.IsNullOrWhiteSpace(IpcProtocolV1.PackageSemVer)
                || string.IsNullOrWhiteSpace(localizer["banner.ready"])
                || string.IsNullOrWhiteSpace(v2Loc["mode.DM06"])
                || distinctIcons != DelemV2Icons.PathDataByKey.Count)
            {
                return 1;
            }

            Console.WriteLine("PRESSBRAKE_HMI_SELF_CHECK=OK");
            return 0;
        }

        string pipe = ReadArg(args, "--pipe=")
            ?? NonEmpty(Environment.GetEnvironmentVariable("PRESSBRAKE_IPC_PIPE"))
            ?? IpcProtocolV1.DefaultNamedPipeName;
        string? socket = ReadArg(args, "--socket=")
            ?? NonEmpty(Environment.GetEnvironmentVariable("PRESSBRAKE_IPC_SOCKET"));
        string machine = ReadArg(args, "--machine=") ?? ReadArg(args, "--machine-id=") ?? "PB-SIM-01";
        string lang = (ReadArg(args, "--lang=") ?? "VI").ToUpperInvariant();
        if (lang is not ("VI" or "EN"))
        {
            return 2;
        }
        if (!ExternalSimStudioConfig.TryFromArgsAndEnvironment(
            args, Environment.GetEnvironmentVariable, out var simConfig, out string? simError))
        {
            Console.Error.WriteLine(simError ?? "INVALID_SIM_STUDIO_URL");
            return 2;
        }
        ExternalSimStudioConfig.Current = simConfig;

        bool qaWindowMode = HasFlag(args, "--qa-window");
        bool qaSeedDemo = HasFlag(args, "--qa-seed-demo");
        string? rawScreen = ReadArg(args, "--screen=");
        string uiGen = (ReadArg(args, "--ui=") ?? (rawScreen?.StartsWith("PB", StringComparison.OrdinalIgnoreCase) == true ? "v1" : "v2")).ToLowerInvariant();
        string initialScreen = (rawScreen ?? "PB01").ToUpperInvariant();
        string initialMode = ReadArg(args, "--mode=") ?? rawScreen ?? "DM06-AUTO";
        string? initialSub = ReadArg(args, "--sub=");
        string? qaModal = ReadArg(args, "--modal=");
        string? qaStepFile = ReadArg(args, "--step-file=");
        bool qaKeypad = HasFlag(args, "--qa-open-keypad");
        string? qaDumpPng = ReadArg(args, "--qa-dump-png=");
        string? qaDumpMatrix = ReadArg(args, "--qa-dump-matrix=");
        bool qaAutoExit = HasFlag(args, "--qa-auto-exit");
        int vpW = 1920, vpH = 1080;
        bool hasExplicitRes = ResponsiveViewportService.TryParseResolutionArg(ReadArg(args, "--resolution="), out int rw, out int rh);
        if (hasExplicitRes)
        {
            vpW = rw;
            vpH = rh;
        }

        localizer.SetLanguage(lang);

        using var cts = new CancellationTokenSource();
        using var sidecar = new PressbrakeSimSidecarSupervisor(simConfig);
        using var client = new LocalIpcClient($"hmi-{machine}", pipeName: pipe, unixSocketPath: socket);
        using var shell = new KioskShellViewModel(client, localizer);
        var v2Localizer = new DelemV2Localizer();
        v2Localizer.SetLanguage(lang);
        using var v2Vm = new DelemShellViewModel(client, v2Localizer, simConfig);
        v2Vm.RequestNavigateMode(initialMode);
        if (!string.IsNullOrWhiteSpace(initialSub)) v2Vm.SetSubTab(initialSub);
        if (!string.IsNullOrWhiteSpace(qaModal)) v2Vm.OpenModal(qaModal);
        if (qaKeypad) v2Vm.OpenKeypad("angle", "Angle (°)", 90.0, v => v2Vm.UpdateStepGeometry(newAngleDeg: v));

        if (qaSeedDemo)
        {
            SeedQaDemoPart(shell);
        }

        shell.NavigateTo("PB01", pushReturnTicket: false);
        if (!string.Equals(initialScreen, "PB01", StringComparison.OrdinalIgnoreCase) && uiGen == "v1")
        {
            shell.NavigateTo(initialScreen, pushReturnTicket: true);
        }

        Task? bgTask = null;
        try
        {
            return HmiAppBuilder.BuildAvaloniaApp().AfterSetup(builder =>
            {
                if (builder.Instance?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
                {
                    return;
                }

                if (uiGen == "v1")
                {
                    desktop.MainWindow = new KioskShellWindow(shell, qaWindowMode);
                }
                else
                {
                    var v2Win = new DelemShellWindow(v2Vm, qaWindowMode, vpW, vpH, autoFitHostScreen: !qaWindowMode && !hasExplicitRes);
                    if (!string.IsNullOrWhiteSpace(qaStepFile) || !string.IsNullOrWhiteSpace(qaDumpMatrix) || !string.IsNullOrWhiteSpace(qaDumpPng))
                    {
                        v2Win.Opened += async (_, _) =>
                        {
                            await Task.Delay(900);
                            if (!string.IsNullOrWhiteSpace(qaStepFile) && File.Exists(qaStepFile))
                            {
                                await v2Vm.LoadExternalStepFileAsync(qaStepFile, commitImmediately: true);
                                await Task.Delay(400);
                            }
                            v2Win.RefreshAll();
                            if (!string.IsNullOrWhiteSpace(qaDumpMatrix)) v2Win.Dump5ResAuditMatrix(qaDumpMatrix);
                            if (!string.IsNullOrWhiteSpace(qaDumpPng)) v2Win.RenderExactViewportPng(qaDumpPng);
                            if (qaAutoExit) v2Win.Close();
                        };
                    }
                    desktop.MainWindow = v2Win;
                }
                desktop.Exit += (_, _) => cts.Cancel();
                bgTask = Task.Run(() => ConnectBackgroundAsync(client, sidecar, cts.Token));
            }).StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            cts.Cancel();
            sidecar.Stop();
            if (bgTask is not null)
            {
                try
                {
                    bgTask.GetAwaiter().GetResult();
                }
                catch
                {
                }
            }
        }
    }

    private static void SeedQaDemoPart(KioskShellViewModel shell)
    {
        var bends = new List<WorkingBendState>
        {
            new("B-1", angleTicks: 900, lengthTicks: 50_000, xTicks: 10_000, rTicks: 2_000, z1Ticks: 4_000, z2Ticks: 16_000, punchId: "BIU-013", dieId: "OZU-013"),
            new("B-2", angleTicks: 900, lengthTicks: 50_000, xTicks: 15_000, rTicks: 2_000, z1Ticks: 4_000, z2Ticks: 16_000, punchId: "BIU-013", dieId: "OZU-013"),
            new("B-3", angleTicks: 1_200, lengthTicks: 50_000, xTicks: 20_000, rTicks: 2_500, z1Ticks: 4_000, z2Ticks: 16_000, punchId: "BIU-013", dieId: "OZU-013"),
        };

        var demoPart = new WorkingPartState(
            partId: "P-DEMO",
            name: "DEMO-3MM",
            inputRevision: 1,
            thicknessTicks: 300,
            materialId: "MAT-S235-3MM",
            punchId: "BIU-013",
            dieId: "OZU-013",
            bends: bends,
            machineReady: false);

        shell.LoadWorkingPart(demoPart, "B-1");
        shell.SetRoleForSession(UserRole.Setup);
        shell.SetMachineStoppedForSession(true);
    }

    private static async Task ConnectBackgroundAsync(
        LocalIpcClient client, PressbrakeSimSidecarSupervisor sidecar, CancellationToken ct)
    {
        try
        {
            _ = sidecar.EnsureStartedAsync(ct);
            // Retry handshake across transient Core startup or prior HMI lease expiry (~3 s ACTIVE_HMI_LEASE_HELD)
            for (int attempt = 0; attempt < 8 && !ct.IsCancellationRequested; attempt++)
            {
                try
                {
                    var hs = await client.ConnectAndHandshakeAsync(ct).ConfigureAwait(false);
                    if (hs.Accepted && !ct.IsCancellationRequested)
                    {
                        client.StartHeartbeatLoop();
                        return;
                    }
                }
                catch when (!ct.IsCancellationRequested) { }
                await Task.Delay(650, ct).ConfigureAwait(false);
            }
        }
        catch
        {
        }
    }

    private static bool HasFlag(string[] args, string flag) =>
        args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

    private static string? ReadArg(string[] args, string prefix) =>
        NonEmpty(args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?[prefix.Length..]);

    private static string? NonEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
