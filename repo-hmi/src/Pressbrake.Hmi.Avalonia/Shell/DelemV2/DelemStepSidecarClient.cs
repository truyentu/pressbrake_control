using System.Net.Http;
using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Features.Simulation;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Loopback HTTP client calling the isolated Python Sidecar (<c>POST /api/pressbrake/step/unfold</c>)
/// to parse real ISO-10303-21 <c>.STEP</c> B-Rep files via <c>cascadio</c>/OCCT and deserialize
/// <see cref="StepUnfoldResultDto"/> (including <see cref="FlatPattern2DDto"/> and <see cref="FoilHingeTreeDto"/>).
/// </summary>
public static class DelemStepSidecarClient
{
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions SidecarJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public static async Task<StepUnfoldResultDto?> TryUnfoldViaSidecarAsync(
        ExternalSimStudioConfig simConfig,
        byte[] rawStepBytes,
        string fileName,
        double kFactor = 0.44,
        bool useDin6935 = false,
        HttpClient? httpClient = null,
        CancellationToken ct = default)
    {
        if (!simConfig.Enabled || simConfig.BaseUri is not { } baseUri
            || !ExternalSimStudioConfig.IsLoopbackHost(baseUri.Host)
            || rawStepBytes.Length < 16)
            return null;

        try
        {
            var payload = new
            {
                data_base64 = Convert.ToBase64String(rawStepBytes),
                filename = string.IsNullOrWhiteSpace(fileName) ? "imported.step" : fileName,
                k_factor = Math.Clamp(kFactor, 0.20, 0.50),
                use_din6935 = useDin6935,
            };
            using var content = new StringContent(
                JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var client = httpClient ?? SharedHttp;
            using var resp = await client.PostAsync(
                new Uri(baseUri, "/api/pressbrake/step/unfold"), content, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return null;

            string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return ParseSidecarResponse(json, fileName, kFactor);
        }
        catch
        {
            return null;
        }
    }

    public static StepUnfoldResultDto ParseSidecarResponse(string json, string fallbackFileName, double fallbackK = 0.44)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        string stem = Path.GetFileNameWithoutExtension(fallbackFileName);
        if (string.IsNullOrWhiteSpace(stem)) stem = "STEP_PART";

        bool ok = r.TryGetProperty("ok", out var okEl) && okEl.ValueKind == JsonValueKind.True;
        string? err = GetStr(r, "error_code");
        string? cls = GetStr(r, "classification");
        var diags = ReadStringList(r, "diagnostics");
        if (!ok)
        {
            return new StepUnfoldResultDto(
                false, err ?? StepUnfoldResultDto.NonSheetMetalErrorCode, stem,
                0.0, 0.0, 0.0, fallbackK, [], [], null,
                FlatPattern2D: null, FoilTree: null, Classification: cls ?? "NON_SHEET_METAL", Diagnostics: diags);
        }

        string partName = GetStr(r, "part_name") ?? stem;
        double thick = GetDbl(r, "thickness_mm", 2.0);
        double flatLen = GetDbl(r, "flat_length_mm", 100.0);
        double flatWid = GetDbl(r, "flat_width_mm", 100.0);
        double kVal = GetDbl(r, "k_factor", fallbackK);

        var opts = SidecarJsonOptions;
        var flat2d = r.TryGetProperty("flat_pattern_2d", out var f2El) && f2El.ValueKind == JsonValueKind.Object
            ? f2El.Deserialize<FlatPattern2DDto>(opts)
            : null;
        var foil = r.TryGetProperty("foil_hinge_tree", out var ftEl) && ftEl.ValueKind == JsonValueKind.Object
            ? ftEl.Deserialize<FoilHingeTreeDto>(opts)
            : null;

        var bends = new List<StepBendFeatureDto>();
        if (r.TryGetProperty("bends", out var bArr) && bArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var b in bArr.EnumerateArray())
            {
                bends.Add(new StepBendFeatureDto(
                    GetInt(b, "bendOrder", bends.Count + 1),
                    GetDbl(b, "bendAngleDeg", 90.0),
                    GetDbl(b, "innerRadiusMm", thick),
                    GetDbl(b, "bendLengthMm", flatWid),
                    GetDbl(b, "bendPositionMm", flatLen * 0.5),
                    GetDbl(b, "bendAllowanceMm", 3.0),
                    GetDbl(b, "bendDeductionMm", 3.0),
                    GetStr(b, "direction") ?? "UP"));
            }
        }

        var contour = flat2d is { OuterContour2D.Count: >= 3 }
            ? flat2d.OuterContour2D
            : (IReadOnlyList<Point2DDto>)[new(0, 0), new(flatLen, 0), new(flatLen, flatWid), new(0, flatWid)];

        var genSteps = bends.Select((b, idx) => new BendStepDto(
            idx + 1, b.BendAngleDeg, Math.Max(10.0, b.BendLengthMm),
            Math.Round(Math.Max(15.0, b.BendPositionMm * 0.45), 3),
            0.0, Math.Round(b.BendLengthMm * 0.2, 1), Math.Round(b.BendLengthMm * 0.8, 1),
            35.0, 10.0, 200, 0.0, 0.0, null, null, 1, b.Direction, null)).ToArray();

        var part = new PartProgramDto(
            partName, partName, 1, "MAT-S235-3MM", Math.Round(thick, 3),
            "PUNCH-STD-86", "DIE-V24-88", "VI", false, genSteps);

        return new StepUnfoldResultDto(
            true, null, partName, Math.Round(thick, 4), Math.Round(flatLen, 4), Math.Round(flatWid, 4),
            Math.Round(kVal, 4), contour, bends, part, flat2d, foil, cls ?? "SHEET_METAL", diags);
    }

    private static string? GetStr(JsonElement e, string key) =>
        e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static double GetDbl(JsonElement e, string key, double fb) =>
        e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetDouble() : fb;

    private static int GetInt(JsonElement e, string key, int fb) =>
        e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : fb;

    private static IReadOnlyList<string> ReadStringList(JsonElement e, string key)
    {
        if (!e.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) return [];
        var list = new List<string>();
        foreach (var el in arr.EnumerateArray())
            if (el.ValueKind == JsonValueKind.String && el.GetString() is { } s) list.Add(s);
        return list;
    }
}
