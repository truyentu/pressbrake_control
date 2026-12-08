using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pressbrake.Application;

/// <summary>
/// Configuration and loopback guard for pushing 60 Hz Pressbrake telemetry
/// and program metadata to MachineSim Studio over WebSocket / HTTP.
/// </summary>
public sealed record SimStudioPublisherOptions
{
    public const string NonLoopbackErrorCode = "HARDWARE_TRANSPORT_FORBIDDEN";
    public const string DefaultMachineVariantId = "electric_servo_pressbrake_7axis";

    public static JsonSerializerOptions CamelCaseJsonOptions { get; } = CreateCamelCaseJsonOptions();

    public SimStudioPublisherOptions(
        Uri baseUri,
        string machineVariantId = DefaultMachineVariantId,
        bool enabled = true,
        int targetHz = 60,
        bool hardwareAuthorized = false,
        int initialReconnectBackoffMs = 500,
        int maxReconnectBackoffMs = 5_000,
        int httpTimeoutMs = 2_000)
    {
        BaseUri = baseUri ?? throw new ArgumentNullException(nameof(baseUri));
        if (!BaseUri.IsAbsoluteUri || (BaseUri.Scheme != Uri.UriSchemeHttp && BaseUri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("BaseUri must be an absolute http/https URI.", nameof(baseUri));

        MachineVariantId = SanitizeMachineVariantId(machineVariantId);
        if (targetHz is < 1 or > 120)
            throw new ArgumentOutOfRangeException(nameof(targetHz), targetHz, "TargetHz must be within [1, 120].");
        if (initialReconnectBackoffMs < 10)
            throw new ArgumentOutOfRangeException(nameof(initialReconnectBackoffMs), "Must be >= 10 ms.");
        if (maxReconnectBackoffMs < initialReconnectBackoffMs)
            throw new ArgumentOutOfRangeException(nameof(maxReconnectBackoffMs), "Must be >= InitialReconnectBackoffMs.");
        if (httpTimeoutMs < 50)
            throw new ArgumentOutOfRangeException(nameof(httpTimeoutMs), "Must be >= 50 ms.");

        Enabled = enabled;
        TargetHz = targetHz;
        HardwareAuthorized = hardwareAuthorized;
        InitialReconnectBackoffMs = initialReconnectBackoffMs;
        MaxReconnectBackoffMs = maxReconnectBackoffMs;
        HttpTimeoutMs = httpTimeoutMs;

        EnsureEndpointAuthorized();
    }

    public Uri BaseUri { get; }
    public string MachineVariantId { get; }
    public bool Enabled { get; }
    public int TargetHz { get; }
    public bool HardwareAuthorized { get; }
    public int InitialReconnectBackoffMs { get; }
    public int MaxReconnectBackoffMs { get; }
    public int HttpTimeoutMs { get; }

    public void EnsureEndpointAuthorized()
    {
        if (!HardwareAuthorized && !IsLoopbackHost(BaseUri.Host))
            throw new InvalidOperationException(
                $"{NonLoopbackErrorCode}: Non-loopback Sim Studio URI '{BaseUri}' forbidden while hardware_authorized=false.");
    }

    public Uri BuildTelemetryWebSocketUri()
    {
        EnsureEndpointAuthorized();
        var builder = new UriBuilder(BaseUri)
        {
            Scheme = BaseUri.Scheme == Uri.UriSchemeHttps ? "wss" : "ws",
            Path = "/ws/telemetry",
            Query = $"machine_id={Uri.EscapeDataString(MachineVariantId)}",
        };
        return builder.Uri;
    }

    public Uri BuildEndpointUri(string relativePath)
    {
        EnsureEndpointAuthorized();
        return new Uri(BaseUri, relativePath);
    }

    public static bool IsLoopbackHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        string trimmed = host.Trim().Trim('[', ']');
        if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase)) return true;
        if (!IPAddress.TryParse(trimmed, out IPAddress? ip)) return false;
        IPAddress normalized = ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
        return IPAddress.IsLoopback(normalized);
    }

    public static string SanitizeMachineVariantId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return DefaultMachineVariantId;
        string trimmed = raw.Trim();
        if (trimmed.Length > 128 || trimmed.Contains("..", StringComparison.Ordinal))
            throw new ArgumentException($"Invalid machine variant id '{raw}'.", nameof(raw));
        foreach (char c in trimmed)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.'))
                throw new ArgumentException($"Invalid machine variant id '{raw}'.", nameof(raw));
        }
        return trimmed;
    }

    private static JsonSerializerOptions CreateCamelCaseJsonOptions()
    {
        var opts = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            WriteIndented = false,
        };
        opts.Converters.Add(new JsonStringEnumConverter());
        return opts;
    }
}
