using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Domain;
using Pressbrake.Transport.Smc606Modbus;

namespace Pressbrake.Core;

public sealed record CoreDaemonOptions(
    string TransportMode, string PipeName, string UnixSocketPath, string DbPath,
    string MachineId, MachineProfileKind Profile, string? ZonesRoot = null, string? DevSeedFlag = null,
    Uri? SimStudioUrl = null, string SimVariantId = SimStudioPublisherOptions.DefaultMachineVariantId,
    int HilPort = 0, int HilBridgePort = 0)
{
    public static bool TryParse(
        IReadOnlyList<string>? args, [NotNullWhen(true)] out CoreDaemonOptions? options, out string errorCode)
    {
        options = null;
        string transport = "fake", pipe = IpcProtocolV1.DefaultNamedPipeName;
        string socket = IpcProtocolV1.DefaultUnixSocketPath, db = "pressbrake-core.db", machineId = "PB-OFFLINE-01";
        string? zonesRoot = null, devSeed = null;
        string simVariant = SimStudioPublisherOptions.DefaultMachineVariantId;
        Uri? simStudioUrl = null;
        int hilPort = 0, hilBridgePort = 0;
        var profile = MachineProfileKind.DualY1Y2;

        for (int i = 0; args is not null && i < args.Count; i++)
        {
            string arg = args[i] ?? string.Empty;
            if (string.Equals(arg, "--dev-seed", StringComparison.Ordinal))
            { errorCode = "DEV_SEED_FORBIDDEN"; return false; }
            int eq = arg.IndexOf('=');
            if (eq <= 2 || !arg.StartsWith("--", StringComparison.Ordinal))
            { errorCode = "INVALID_CLI_ARGUMENT"; return false; }
            string key = arg[..eq], val = arg[(eq + 1)..];
            switch (key)
            {
                case "--transport":
                    if (val is not ("fake" or "virtual-plc"))
                    { errorCode = "HARDWARE_TRANSPORT_FORBIDDEN"; return false; }
                    transport = val; break;
                case "--pipe" when !string.IsNullOrWhiteSpace(val): pipe = val; break;
                case "--socket" when !string.IsNullOrWhiteSpace(val): socket = val; break;
                case "--db" when !string.IsNullOrWhiteSpace(val): db = val; break;
                case "--machine-id" when !string.IsNullOrWhiteSpace(val): machineId = val; break;
                case "--profile" when val is "Y" or "Y1Y2":
                    profile = val == "Y" ? MachineProfileKind.SingleY : MachineProfileKind.DualY1Y2; break;
                case "--zones-root" when !string.IsNullOrWhiteSpace(val): zonesRoot = val; break;
                case "--sim-studio-url":
                    if (!TryParseLoopbackUrl(val, out simStudioUrl, out errorCode)) return false;
                    break;
                case "--sim-variant":
                    try { simVariant = SimStudioPublisherOptions.SanitizeMachineVariantId(val); }
                    catch (ArgumentException) { errorCode = "INVALID_CLI_ARGUMENT"; return false; }
                    break;
                case "--hil-port":
                    if (!int.TryParse(val, out hilPort) || hilPort is < 0 or > 65535)
                    { errorCode = "INVALID_CLI_ARGUMENT"; return false; }
                    break;
                case "--hil-bridge-port":
                    if (!int.TryParse(val, out hilBridgePort) || hilBridgePort is < 0 or > 65535)
                    { errorCode = "INVALID_CLI_ARGUMENT"; return false; }
                    break;
                case "--dev-seed":
                    if (!string.Equals(val, AuthService.DevSeedRequiredFlag, StringComparison.Ordinal))
                    { errorCode = "DEV_SEED_FORBIDDEN"; return false; }
                    devSeed = val; break;
                default: errorCode = "INVALID_CLI_ARGUMENT"; return false;
            }
        }
        errorCode = string.Empty;
        options = new CoreDaemonOptions(
            transport, pipe, socket, db, machineId, profile, zonesRoot, devSeed,
            simStudioUrl, simVariant, hilPort, hilBridgePort);
        return true;
    }

    private static bool TryParseLoopbackUrl(string raw, out Uri? uri, out string errorCode)
    {
        uri = null;
        if (!Uri.TryCreate(raw, UriKind.Absolute, out Uri? parsed)
            || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
        {
            errorCode = "INVALID_CLI_ARGUMENT";
            return false;
        }
        if (!SimStudioPublisherOptions.IsLoopbackHost(parsed.Host))
        {
            errorCode = SimStudioPublisherOptions.NonLoopbackErrorCode;
            return false;
        }
        uri = parsed;
        errorCode = string.Empty;
        return true;
    }
}

public static class CoreDaemonRunner
{
    public const string ReadyBanner = "PRESSBRAKE_CORE_READY";

    public static async Task<int> RunAsync(
        IReadOnlyList<string>? args, TextWriter stdOut, TextWriter stdErr, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(stdOut);
        ArgumentNullException.ThrowIfNull(stdErr);
        if (!CoreDaemonOptions.TryParse(args, out var opts, out string errCode))
            return await FailAsync(stdErr, errCode).ConfigureAwait(false);

        VirtualPlcModbusTwin? virtualTwin = null;
        VirtualPlcHilBridge? hilBridge = null;
        IAsyncDisposable? transportToDispose = null;
        try
        {
            var zoneRoots = opts.ZonesRoot is null ? null : CoreApplicationService.CreateDefaultZoneRoots(opts.ZonesRoot);
            string recorderDir = Path.Combine(
                Path.GetDirectoryName(Path.GetFullPath(opts.DbPath)) ?? Path.GetTempPath(), "flight-recorder");
            var recorder = new BlackboxFlightRecorder(recorderDir);

            ITransport baseTransport;
            Action<MachineProfileKind>? profileFallback = null;
            if (opts.TransportMode == "virtual-plc")
            {
                var variant = VirtualPlcVariantConfig.FromProfile(opts.Profile);
                virtualTwin = VirtualPlcModbusTwin.StartLoopback(
                    port: opts.HilPort, autoTickIntervalMs: 16, variantConfig: variant);
                hilBridge = VirtualPlcHilBridge.StartLoopback(virtualTwin.Faults, port: opts.HilBridgePort);
                var modbus = new Smc606ModbusTransport(new Smc606ModbusOptions(
                    virtualTwin.EndPoint, MachineId: opts.MachineId, Profile: opts.Profile, HardwareAuthorized: false));
                baseTransport = modbus;
                profileFallback = modbus.SetActiveProfile;
            }
            else
            {
                baseTransport = new CoreFakeTransport(opts.MachineId, opts.Profile);
            }

            FlightRecordingTransport recorded = new(baseTransport, recorder, profileFallback);
            ITransport effectiveTransport = recorded;
            if (opts.SimStudioUrl is not null)
            {
                var pubOpts = new SimStudioPublisherOptions(
                    opts.SimStudioUrl, machineVariantId: opts.SimVariantId, hardwareAuthorized: false);
                var publisher = new MachineSimStudioPublisher(pubOpts);
                var simTransport = new SimPublishingTransport(recorded, publisher, ownsPublisher: true);
                effectiveTransport = simTransport;
                transportToDispose = simTransport;
            }
            else
            {
                transportToDispose = recorded;
            }

            using var app = new CoreApplicationService(
                opts.MachineId, opts.DbPath, effectiveTransport, initialProfile: opts.Profile,
                transferRoots: zoneRoots, devSeedFlag: opts.DevSeedFlag);
            await using var server = new LocalIpcServer(app, opts.PipeName, opts.UnixSocketPath);
            server.Start(ct);
            await stdOut.WriteLineAsync(ReadyBanner).ConfigureAwait(false);
            await stdOut.FlushAsync(CancellationToken.None).ConfigureAwait(false);
            try { await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false); } catch (OperationCanceledException) { }
            await server.StopAsync().ConfigureAwait(false);
            return 0;
        }
        catch (DomainException dex) { return await FailAsync(stdErr, dex.ErrorCode).ConfigureAwait(false); }
        catch (ModbusTcpException mex) { return await FailAsync(stdErr, mex.ErrorCode).ConfigureAwait(false); }
        catch (Exception ex) when (ex is IOException or SocketException)
        { return await FailAsync(stdErr, "IPC_BIND_FAILED").ConfigureAwait(false); }
        finally
        {
            if (transportToDispose is not null) await transportToDispose.DisposeAsync().ConfigureAwait(false);
            if (hilBridge is not null) await hilBridge.DisposeAsync().ConfigureAwait(false);
            if (virtualTwin is not null) await virtualTwin.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task<int> FailAsync(TextWriter stdErr, string code)
    {
        await stdErr.WriteLineAsync(code).ConfigureAwait(false);
        await stdErr.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        return 2;
    }
}

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        using var cts = new CancellationTokenSource();
        ConsoleCancelEventHandler onCancel = (_, e) => { e.Cancel = true; try { cts.Cancel(); } catch { } };
        EventHandler onExit = (_, _) => { try { cts.Cancel(); } catch { } };
        Console.CancelKeyPress += onCancel;
        AppDomain.CurrentDomain.ProcessExit += onExit;
        try { return await CoreDaemonRunner.RunAsync(args, Console.Out, Console.Error, cts.Token).ConfigureAwait(false); }
        finally { Console.CancelKeyPress -= onCancel; AppDomain.CurrentDomain.ProcessExit -= onExit; }
    }
}
