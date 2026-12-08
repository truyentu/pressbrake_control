using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Features.Simulation;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

public sealed record SimApiResult(bool Ok, int StatusCode, string Code, string Body);

public sealed record SegmentedToolSegmentSpec(
    double OffsetMm, double LengthMm, double HornLeftMm, double HornRightMm);

public sealed record SegmentedToolStationSpec(
    string StationId, string ToolId, double ZStartMm, bool Flipped180Z,
    IReadOnlyList<SegmentedToolSegmentSpec> Segments);

/// <summary>
/// Loopback-only HTTP client for Pressbrake-only sidecar configuration routes:
/// variants/generate, cad-assets, assembly/op (Pivot-Only), segmented tooling,
/// .msim package export/import, VirtualPLC HIL, and Blackbox replay.
/// </summary>
public sealed class MachineSettingsSimApiClient : IDisposable
{
    private static readonly string[] AllowedCadExts = [".stl", ".step", ".stp"];
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly Func<ExternalSimStudioConfig> _configProvider;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;

    public MachineSettingsSimApiClient(Func<ExternalSimStudioConfig>? configProvider = null, HttpMessageHandler? httpHandler = null)
    {
        _configProvider = configProvider ?? (() => ExternalSimStudioConfig.Current);
        _ownsHttp = httpHandler is null;
        _http = httpHandler is null
            ? new HttpClient { Timeout = TimeSpan.FromSeconds(8) }
            : new HttpClient(httpHandler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(8) };
    }

    public Task<SimApiResult> GetHealthAsync(CancellationToken ct = default) => SendJsonAsync(HttpMethod.Get, "/api/pressbrake/health", null, ct);
    public Task<SimApiResult> GetToolingCatalogAsync(CancellationToken ct = default) => SendJsonAsync(HttpMethod.Get, "/api/pressbrake/tooling/catalog", null, ct);
    public Task<SimApiResult> GetMachineManifestAsync(string machineId, CancellationToken ct = default) =>
        SendJsonAsync(HttpMethod.Get, $"/api/machines/{EscId(machineId)}", null, ct);

    public Task<SimApiResult> GenerateVariantAsync(
        string machineId, string preset, MachineDriveConfigDto drive, MachineCalibrationLimitsDto calib,
        double throatDepthMm, bool sf1Installed, bool sf2Installed, CancellationToken ct = default)
    {
        string safeId = ExternalSimStudioConfig.SanitizeMachineId(machineId);
        string? normPreset = NormalizePresetName(preset);
        var outbound = BuildOutboundDrive(drive, normPreset, sf1Installed, sf2Installed);
        return SendJsonAsync(HttpMethod.Post, "/api/pressbrake/variants/generate", new
        {
            machine_id = safeId, preset = normPreset, bending_length_mm = outbound.BendingLengthMm,
            throat_depth_mm = Math.Clamp(throatDepthMm, 200.0, 1200.0), drive = outbound,
            calibration = calib, persist = false, register_in_store = true,
        }, ct);
    }

    public async Task<SimApiResult> UploadCadAssetAsync(
        string machineId, string linkId, string fileName, byte[] fileBytes,
        string? defaultVisibility = null, CancellationToken ct = default)
    {
        if (!TryValidateCadFileName(fileName, out string safeName))
            return new(false, 400, "INVALID_CAD_FILENAME", "Only .STL/.STEP/.STP filenames without traversal are allowed.");
        if (fileBytes is null || fileBytes.Length == 0)
            return new(false, 400, "EMPTY_CAD_PAYLOAD", "CAD file payload is empty.");
        string visQ = string.IsNullOrWhiteSpace(defaultVisibility) ? "" : $"&default_visibility={Uri.EscapeDataString(defaultVisibility.Trim())}";
        string rel = $"/api/machines/{EscId(machineId)}/cad-assets?filename={Uri.EscapeDataString(safeName)}" +
            $"&link_id={Uri.EscapeDataString(linkId)}&replace_existing=true&persist=false{visQ}";
        if (!TryBuildUri(rel, out Uri? uri, out SimApiResult? err)) return err!;
        using var req = new HttpRequestMessage(HttpMethod.Post, uri) { Content = new ByteArrayContent(fileBytes) };
        req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await ExecuteAsync(req, ct).ConfigureAwait(false);
    }

    public Task<SimApiResult> ApplyPivotOnlyAsync(
        string machineId, string jointId, double pivotX, double pivotY, double pivotZ,
        bool keepWorldPose = true, CancellationToken ct = default) =>
        SendJsonAsync(HttpMethod.Post, $"/api/machines/{EscId(machineId)}/assembly/op", new
        {
            op = "update_joint", joint_id = jointId, keep_world_pose = keepWorldPose,
            patch = new { origin_xyz = new[] { pivotX, pivotY, pivotZ } }, persist = false,
        }, ct);

    public Task<SimApiResult> ApplySegmentedToolingAsync(
        string machineId, double bedLengthMm, IReadOnlyList<SegmentedToolStationSpec> upperStations,
        IReadOnlyList<SegmentedToolStationSpec> lowerStations, CancellationToken ct = default)
    {
        string safeId = ExternalSimStudioConfig.SanitizeMachineId(machineId);
        return SendJsonAsync(HttpMethod.Put, $"/api/pressbrake/machines/{Uri.EscapeDataString(safeId)}/tooling", new
        {
            machine_id = safeId, bed_length_mm = bedLengthMm,
            upper_stations = upperStations.Select(MapStation).ToArray(),
            lower_stations = lowerStations.Select(MapStation).ToArray(),
        }, ct);
    }

    public async Task<(SimApiResult Result, byte[] Data)> ExportPackageAsync(string machineId, CancellationToken ct = default)
    {
        string safeId = ExternalSimStudioConfig.SanitizeMachineId(machineId);
        if (!TryBuildUri($"/api/machines/{Uri.EscapeDataString(safeId)}/package/export", out Uri? uri, out SimApiResult? err))
            return (err!, []);
        try
        {
            using var resp = await _http.GetAsync(uri, ct).ConfigureAwait(false);
            byte[] data = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return (new(false, (int)resp.StatusCode, $"HTTP_{(int)resp.StatusCode}", ""), []);
            return (new(true, (int)resp.StatusCode, "MSIM_EXPORTED", $"{data.Length} bytes"), data);
        }
        catch (Exception ex) { return (new(false, 0, ex.GetType().Name, ex.Message), []); }
    }

    public async Task<SimApiResult> ImportPackageAsync(byte[] msimBytes, CancellationToken ct = default)
    {
        if (msimBytes is null || msimBytes.Length == 0)
            return new(false, 400, "EMPTY_MSIM_PACKAGE", "Empty .msim archive.");
        if (!TryBuildUri("/api/machines/package/import", out Uri? uri, out SimApiResult? err)) return err!;
        using var req = new HttpRequestMessage(HttpMethod.Post, uri);
        req.Content = new ByteArrayContent(msimBytes);
        req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await ExecuteAsync(req, ct).ConfigureAwait(false);
    }

    public Task<SimApiResult> SetHilConnectionAsync(
        string machineId, bool connect, string? modbusHost = "127.0.0.1", int port = 1502, CancellationToken ct = default)
    {
        if (connect && !ExternalSimStudioConfig.IsLoopbackHost(modbusHost))
            return Task.FromResult(new SimApiResult(false, 403, "HARDWARE_TRANSPORT_FORBIDDEN", "HIL endpoint must be loopback."));
        string safeId = ExternalSimStudioConfig.SanitizeMachineId(machineId);
        string path = connect ? "/api/pressbrake/hil/connect" : "/api/pressbrake/hil/disconnect";
        object body = connect ? new { machine_id = safeId, host = modbusHost, port } : new { };
        return SendJsonAsync(HttpMethod.Post, path, body, ct);
    }

    public Task<SimApiResult> LoadReplayAsync(string machineId, string jsonlPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(jsonlPath) || jsonlPath.Contains("..", StringComparison.Ordinal))
            return Task.FromResult(new SimApiResult(false, 400, "INVALID_REPLAY_PATH", "Unsafe replay path."));
        string safeId = ExternalSimStudioConfig.SanitizeMachineId(machineId);
        return SendJsonAsync(HttpMethod.Post, "/api/pressbrake/replay/load",
            new { machine_id = safeId, file_path = jsonlPath.Trim() }, ct);
    }

    public Task<SimApiResult> ControlReplayAsync(string machineId, string action, int? index = null, CancellationToken ct = default)
    {
        string safeId = ExternalSimStudioConfig.SanitizeMachineId(machineId);
        object body = index.HasValue
            ? new { machine_id = safeId, action, index = index.Value }
            : new { machine_id = safeId, action };
        return SendJsonAsync(HttpMethod.Post, "/api/pressbrake/replay/control", body, ct);
    }

    public static string? NormalizePresetName(string? preset) => (preset ?? "").Trim().ToUpperInvariant() switch
    {
        "3T" or "3AXIS" => "3axis",
        "5T" or "5AXIS" => "5axis",
        "7T" or "7AXIS" => "7axis",
        "8T" or "8AXIS" => "8axis",
        "12T" or "12AXIS" => "12axis",
        _ => null,
    };

    public static string? ResolveJointIdForLink(string? jsonBody, string linkId)
    {
        if (string.IsNullOrWhiteSpace(jsonBody) || string.IsNullOrWhiteSpace(linkId)) return null;
        try
        {
            using var doc = JsonDocument.Parse(jsonBody);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (root.TryGetProperty("joint_id", out var jid) && jid.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(jid.GetString()))
                return jid.GetString();
            JsonElement joints = default;
            if (root.TryGetProperty("manifest", out var man) && man.ValueKind == JsonValueKind.Object)
                man.TryGetProperty("joints", out joints);
            else
                root.TryGetProperty("joints", out joints);
            if (joints.ValueKind != JsonValueKind.Array) return null;
            foreach (var j in joints.EnumerateArray())
            {
                if (j.ValueKind != JsonValueKind.Object) continue;
                if (j.TryGetProperty("child", out var ch) && ch.ValueKind == JsonValueKind.String
                    && string.Equals(ch.GetString(), linkId, StringComparison.Ordinal)
                    && j.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String)
                    return idEl.GetString();
            }
        }
        catch { }
        return null;
    }

    public static bool TryValidateCadFileName(string? rawPathOrName, out string safeFileName)
    {
        safeFileName = string.Empty;
        if (string.IsNullOrWhiteSpace(rawPathOrName)) return false;
        string trimmed = rawPathOrName.Trim();
        if (trimmed.Contains("..", StringComparison.Ordinal)) return false;
        string name = Path.GetFileName(trimmed);
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) >= 0) return false;
        if (!AllowedCadExts.Contains(Path.GetExtension(name).ToLowerInvariant())) return false;
        safeFileName = name;
        return true;
    }

    private static MachineDriveConfigDto BuildOutboundDrive(
        MachineDriveConfigDto drive, string? normPreset, bool sf1Installed, bool sf2Installed)
    {
        var list = drive.Axes.ToList();
        var ids = new HashSet<string>(list.Select(a => a.AxisId), StringComparer.Ordinal);
        void EnsureExtra(string id, int leadUm)
        {
            if (ids.Contains(id)) return;
            list.Add(new(id, true, AxisChannelKind.EtherCatEm02DpCh0, PulseOutputModeKind.PulseDirMode0,
                10000, 1, 1, 20, 40, leadUm, false, false, HomingMethodKind.OrgAndEzLatch, 0x0F));
            ids.Add(id);
        }
        if (normPreset is "8axis" or "12axis") EnsureExtra("X2", 10000);
        if (normPreset == "12axis") EnsureExtra("R2", 5000);
        if (sf1Installed || normPreset == "12axis") EnsureExtra("SF1", 5000);
        if (sf2Installed || normPreset == "12axis") EnsureExtra("SF2", 5000);
        return drive with { Axes = list };
    }

    private async Task<SimApiResult> SendJsonAsync(HttpMethod method, string relPath, object? payload, CancellationToken ct)
    {
        if (!TryBuildUri(relPath, out Uri? uri, out SimApiResult? err)) return err!;
        using var req = new HttpRequestMessage(method, uri);
        if (payload is not null)
            req.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOpts), Encoding.UTF8, "application/json");
        return await ExecuteAsync(req, ct).ConfigureAwait(false);
    }

    private async Task<SimApiResult> ExecuteAsync(HttpRequestMessage req, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return new(resp.IsSuccessStatusCode, (int)resp.StatusCode, resp.IsSuccessStatusCode ? "OK" : $"HTTP_{(int)resp.StatusCode}", body);
        }
        catch (Exception ex) { return new(false, 0, ex.GetType().Name, ex.Message); }
    }

    private bool TryBuildUri(string relPath, out Uri? uri, out SimApiResult? error)
    {
        uri = null; error = null;
        var cfg = _configProvider();
        if (!cfg.Enabled || cfg.BaseUri is null) { error = new(false, 0, "SIM_STUDIO_DISABLED", "Sidecar not configured."); return false; }
        if (!cfg.HardwareAuthorized && !ExternalSimStudioConfig.IsLoopbackHost(cfg.BaseUri.Host))
        { error = new(false, 403, "HARDWARE_TRANSPORT_FORBIDDEN", "Non-loopback URI rejected."); return false; }
        uri = cfg.BuildApiUri(relPath);
        return true;
    }

    private static object MapStation(SegmentedToolStationSpec s) => new
    {
        station_id = s.StationId, tool_id = s.ToolId, z_start_mm = s.ZStartMm, flipped_180_z = s.Flipped180Z,
        segments = s.Segments.Select(seg => new
        { offset_mm = seg.OffsetMm, length_mm = seg.LengthMm, horn_left_mm = seg.HornLeftMm, horn_right_mm = seg.HornRightMm }).ToArray(),
    };

    private static string EscId(string id) => Uri.EscapeDataString(ExternalSimStudioConfig.SanitizeMachineId(id));
    public void Dispose() { if (_ownsHttp) _http.Dispose(); }
}
