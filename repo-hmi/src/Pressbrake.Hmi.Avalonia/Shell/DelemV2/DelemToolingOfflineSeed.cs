using System.Reflection;
using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Static UI offline fallback loader for the 28-tool Amada-Promecam / Wila catalog seed
/// (15 punches, 13 dies, 3 clamp holders, 4 die risers) embedded in HMI resources.
/// When connected to Core IPC, live SQLite catalog &amp; evaluation results always supersede this fallback.
/// </summary>
public static class DelemToolingOfflineSeed
{
    private const string ResourceName = "Pressbrake.Hmi.Resources.amada_euro_catalog_seed.json";
    private static readonly IReadOnlyDictionary<int, int> EuStock = new Dictionary<int, int>
    {
        [415] = 2, [200] = 2, [100] = 2, [50] = 2, [40] = 2, [20] = 2, [15] = 2, [10] = 2,
    };

    private static readonly Lazy<ToolCatalogBundleDto> Cached = new(LoadFromResource);

    private static readonly Dictionary<string, string> LegacyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WILA-BIU014"] = "AMADA-AFH-HORN86-H120", ["BIU-014"] = "AMADA-AFH-HORN86-H120",
        ["WILA-BIU013"] = "WILA-BIU013-GOOSE86-H170", ["BIU-013"] = "WILA-BIU013-GOOSE86-H170",
        ["WILA-BIU011"] = "WILA-BIU011-STR86-H170", ["BIU-011"] = "WILA-BIU011-STR86-H170",
        ["WILA-BIU031"] = "WILA-BIU031-ACUTE28-H170", ["BIU-031"] = "WILA-BIU031-ACUTE28-H170",
        ["WILA-OZU013"] = "AMADA-DIE-V16-85-H60", ["OZU-013"] = "AMADA-DIE-V16-85-H60",
        ["OZU-024"] = "AMADA-DIE-V24-85-H60", ["PUNCH-STD-86"] = "AMADA-AFH-STR86-H120",
        ["PUNCH-GOOSE-86"] = "AMADA-AFH-GOOSE86-H120", ["PUNCH-GOOSE-DEEP-86"] = "AMADA-AFH-DEEPGOOSE-H120",
        ["PUNCH-ACUTE-30"] = "AMADA-AFH-ACUTE30-H120", ["PUNCH-ACUTE-24"] = "AMADA-AFH-HEM26-H120",
        ["PUNCH-HORN-86"] = "AMADA-AFH-HORN86-H120", ["PUNCH-WILA-STD-H170"] = "WILA-BIU011-STR86-H170",
        ["PUNCH-GOOSE-H170"] = "WILA-BIU013-GOOSE86-H170", ["PUNCH-GOOSE-DEEP-H170"] = "AMADA-AFH-GOOSE86-H160",
        ["PUNCH-ACUTE-28-H170"] = "WILA-BIU031-ACUTE28-H170", ["DIE-V12-85"] = "AMADA-DIE-V12-85-H60",
        ["DIE-V16-85"] = "AMADA-DIE-V16-85-H60", ["DIE-V16-NARROW"] = "AMADA-DIE-V16-NARROW-H60",
        ["DIE-V16-30"] = "AMADA-DIE-V16-30-H60", ["DIE-V16-24"] = "AMADA-SPRING-HEM-H60",
        ["DIE-V24-88"] = "AMADA-DIE-V24-85-H60", ["DIE-V32-86"] = "AMADA-DIE-V32-85-H60",
    };

    public static ToolCatalogBundleDto LoadDefault() => Cached.Value;

    public static string? ResolveLegacyAlias(string? toolId)
        => !string.IsNullOrWhiteSpace(toolId) && LegacyAliases.TryGetValue(toolId.Trim(), out var target) ? target : null;

    public static MultiSetupPlanDto? PartitionOfflineStations(
        List<PlannedStationDto> stations, double bedLen, IReadOnlyList<DelemBendRow> bends)
    {
        if (stations.Count == 0) return null;
        double lBed = Math.Max(400.0, bedLen);
        const double gap = 60.0;
        var groups = new List<MultiSetupGroupDto>();
        var cur = new List<int>();
        double curSpan = 0.0;
        for (int i = 0; i < stations.Count; i++)
        {
            var st = stations[i];
            double addW = cur.Count == 0 ? st.LengthMm : gap + st.LengthMm;
            bool shutDiff = cur.Count > 0 && Math.Abs(stations[cur[0]].ShutHeightMm - st.ShutHeightMm) > 0.5;
            if (cur.Count > 0 && (curSpan + addW > lBed + 1e-6 || shutDiff))
            {
                groups.Add(FinalizeOfflineGroup(groups.Count + 1, cur, curSpan, lBed, stations, bends));
                cur = [i]; curSpan = st.LengthMm;
            }
            else { cur.Add(i); curSpan += addW; }
        }
        if (cur.Count > 0) groups.Add(FinalizeOfflineGroup(groups.Count + 1, cur, curSpan, lBed, stations, bends));
        bool multi = groups.Count > 1;
        string summary = multi ? $"Vượt bàn máy {lBed:F0} mm → tách {groups.Count} Setups" : "Tất cả trạm vừa 1 Setup ✓";
        return new(lBed, gap, multi, groups.Count, groups, summary);
    }

    private static MultiSetupGroupDto FinalizeOfflineGroup(
        int setupNum, List<int> indices, double span, double lBed, List<PlannedStationDto> stations, IReadOnlyList<DelemBendRow> bends)
    {
        double curZ = Math.Max(0.0, 0.5 * (lBed - span));
        var stNums = new int[indices.Count];
        for (int k = 0; k < indices.Count; k++)
        {
            int idx = indices[k];
            var st = stations[idx];
            double zStart = Math.Round(curZ, 2), zCenter = Math.Round(curZ + 0.5 * st.LengthMm, 2);
            stations[idx] = st with { SetupNumber = setupNum, ZStartMm = zStart, ZCenterMm = zCenter, Segments = [new("STD", st.LengthMm, zStart, st.FlippedOrientation)] };
            stNums[k] = st.StationNumber;
            curZ += st.LengthMm + 60.0;
        }
        int[] steps = bends.Where(b => stNums.Contains(b.Station)).Select(b => b.Step).ToArray();
        return new(setupNum, Math.Round(span, 2), Math.Round(stations[indices[0]].ShutHeightMm, 2), span <= lBed + 1e-6, stNums, steps);
    }

    public static ToolCatalogEntryDto CreateNewTemplateTool(string kind, int seqNum)
    {
        bool isDie = string.Equals(kind, "DIE", StringComparison.OrdinalIgnoreCase);
        if (isDie)
        {
            string id = $"SHOP-DIE-V16-{seqNum:00}";
            return new ToolCatalogEntryDto(
                id, $"Custom Shop V16 Die #{seqNum}", "SHOP", "DIE", "V_DIE",
                85.0, 2.0, 16.0, 60.0, 24.0, 1000.0, false, 0.0, 0.80, [], EuStock,
                [new(-24, 0), new(-24, -60), new(24, -60), new(24, 0), new(8, 0), new(0, -8.73), new(-8, 0)],
                ToolCatalogExtendedMetadataDto.CreateDefault(60.0, "AMADA_PROMECAM"));
        }
        string pid = $"SHOP-PUNCH-86-{seqNum:00}";
        return new ToolCatalogEntryDto(
            pid, $"Custom Shop Gooseneck 86° #{seqNum}", "SHOP", "PUNCH", "GOOSENECK",
            86.0, 0.8, null, 120.0, 22.0, 480.0, true, 100.0, 0.78,
            [new PunchCFeatureDto(-1, 12.0, 20.0, 92.0)], EuStock,
            [new(0, 0), new(10, 12), new(22, 22), new(22, 96), new(13.5, 100), new(13.5, 120), new(0.5, 120), new(0.5, 100), new(-12, 96), new(-12, 92), new(12, 92), new(12, 20), new(-8, 18)],
            ToolCatalogExtendedMetadataDto.CreateDefault(120.0, "AMADA_PROMECAM") with { TipOffsetXMm = 7.0 });
    }

    public static StepToolCandidatesResultDto BuildOfflineCandidatePreview(
        string partId, int stepNumber, string kind, IReadOnlyList<ToolCatalogEntryDto> catalog,
        IReadOnlyList<DieRiserSpecDto> risers, string currentToolId, double refShutH, double bendAngleDeg, bool stepHasCollision)
    {
        bool isDie = string.Equals(kind, "DIE", StringComparison.OrdinalIgnoreCase);
        var items = catalog.Where(t => string.Equals(t.Kind, isDie ? "DIE" : "PUNCH", StringComparison.OrdinalIgnoreCase)).ToArray();
        double loadedBeta = Math.Max(15.0, bendAngleDeg - 3.0);
        var scored = new List<ToolCandidateScoreDto>(items.Length);

        foreach (var t in items)
        {
            double shutH = isDie ? (120.0 + t.WorkingHeightMm) : (t.WorkingHeightMm + 60.0);
            double delta = Math.Round(shutH - refShutH, 1);
            if (t.TipAngleDeg >= loadedBeta)
            {
                scored.Add(new(t.ToolId, t.Name, t.Kind, t.Shape, ToolCandidateScoreDto.StatusBlocked, 0.0,
                    isDie ? "DIE_BOTTOMING_INTERLOCK" : "PUNCH_ANGLE_COLLISION",
                    $"α={t.TipAngleDeg:F0}° >= β_load={loadedBeta:F0}°", t.Kind, 0.0, 120.0, t.MaxLoadKnPerM, t.WorkingHeightMm, delta, false, null, 0.0, false, t.ProfileContour2D));
                continue;
            }
            if (!isDie && stepHasCollision && t.CFeatures.Count == 0 && t.Shape == "STRAIGHT")
            {
                scored.Add(new(t.ToolId, t.Name, t.Kind, t.Shape, ToolCandidateScoreDto.StatusBlocked, 0.0,
                    "COLLISION_PUNCH", "Chày thẳng đụng mép gập ngược — gợi ý Gooseneck", "PUNCH", 48.0, 120.0, t.MaxLoadKnPerM, t.WorkingHeightMm, delta, false, null, 0.0, false, t.ProfileContour2D));
                continue;
            }
            if (Math.Abs(delta) > 0.5)
            {
                var riser = delta < 0 ? risers.FirstOrDefault(r => Math.Abs(r.HeightMm + delta) <= 0.6) : null;
                string detail = riser is not null ? $"Hợp lệ nếu lắp {riser.RiserId} (+{riser.HeightMm:F0} mm)" : $"Lệch Shut-H {delta:+0;-0} mm — cần Setup mới";
                scored.Add(new(t.ToolId, t.Name, t.Kind, t.Shape, ToolCandidateScoreDto.StatusNeedsRiserOrNewSetup, 68.0 + t.ShopPreferenceScore * 15.0,
                    riser is not null ? "NEEDS_DIE_RISER" : "NEEDS_NEW_SETUP", detail, null, null, 120.0, t.MaxLoadKnPerM, t.WorkingHeightMm, delta, false,
                    riser?.RiserId, riser?.HeightMm ?? 0.0, riser is null, t.ProfileContour2D));
                continue;
            }
            double sc = 82.0 + t.ShopPreferenceScore * 15.0 + (t.CFeatures.Count > 0 && stepHasCollision ? 8.0 : 0.0);
            scored.Add(new(t.ToolId, t.Name, t.Kind, t.Shape, ToolCandidateScoreDto.StatusSafeSameSetup, Math.Round(sc, 1),
                "SAFE_SAME_SETUP", "An toàn — cùng Shut-Height hiện tại ✓", null, null, 120.0, t.MaxLoadKnPerM, t.WorkingHeightMm, 0.0, false, null, 0.0, false, t.ProfileContour2D));
        }

        var ordered = scored.OrderBy(s => s.Status == ToolCandidateScoreDto.StatusSafeSameSetup ? 0 : (s.Status == ToolCandidateScoreDto.StatusNeedsRiserOrNewSetup ? 1 : 2))
            .ThenByDescending(s => s.Score).ToArray();
        var top3 = ordered.Where(s => s.Status != ToolCandidateScoreDto.StatusBlocked).Take(3).ToArray();
        if (top3.Length == 0) top3 = ordered.Take(3).ToArray();
        return new StepToolCandidatesResultDto(partId, stepNumber, isDie ? "DIE" : "PUNCH", currentToolId, refShutH, top3, ordered);
    }

    public static string BuildSamplePunchStlBase64()
    {
        // Minimal watertight Binary STL of a straight 86° punch prism (L=100 mm, H=120 mm, W=28 mm)
        (float X, float Y)[] p = [(0, 0), (14, 15), (14, 120), (-14, 120), (-14, 15)];
        var tris = new List<(float[] A, float[] B, float[] C)>();
        float z0 = 0f, z1 = 100f;
        for (int i = 1; i + 1 < p.Length; i++)
        {
            tris.Add(([p[0].X, p[0].Y, z1], [p[i].X, p[i].Y, z1], [p[i + 1].X, p[i + 1].Y, z1]));
            tris.Add(([p[0].X, p[0].Y, z0], [p[i + 1].X, p[i + 1].Y, z0], [p[i].X, p[i].Y, z0]));
        }
        for (int i = 0; i < p.Length; i++)
        {
            var a = p[i]; var b = p[(i + 1) % p.Length];
            tris.Add(([a.X, a.Y, z0], [b.X, b.Y, z0], [b.X, b.Y, z1]));
            tris.Add(([a.X, a.Y, z0], [b.X, b.Y, z1], [a.X, a.Y, z1]));
        }
        using var ms = new MemoryStream(84 + tris.Count * 50);
        using var bw = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true);
        var hdr = new byte[80]; Encoding.ASCII.GetBytes("Pressbrake Sample Punch STL").CopyTo(hdr, 0);
        bw.Write(hdr); bw.Write((uint)tris.Count);
        foreach (var (a, b, c) in tris)
        {
            bw.Write(0f); bw.Write(0f); bw.Write(1f);
            bw.Write(a[0]); bw.Write(a[1]); bw.Write(a[2]);
            bw.Write(b[0]); bw.Write(b[1]); bw.Write(b[2]);
            bw.Write(c[0]); bw.Write(c[1]); bw.Write(c[2]);
            bw.Write((ushort)0);
        }
        return Convert.ToBase64String(ms.ToArray());
    }

    private static ToolCatalogBundleDto LoadFromResource()
    {
        var asm = typeof(DelemToolingOfflineSeed).Assembly;
        using var s = asm.GetManifestResourceStream(ResourceName);
        if (s is null) return new ToolCatalogBundleDto([], [], []);
        using var doc = JsonDocument.Parse(s);
        var root = doc.RootElement;
        var holders = new List<ToolHolderSpecDto>();
        if (root.TryGetProperty("holders", out var hArr))
            foreach (var h in hArr.EnumerateArray())
                holders.Add(new(Str(h, "holderId"), Str(h, "name"), Str(h, "clampingStandard", "AMADA_PROMECAM"),
                    Dbl(h, "heightMm", 100), Dbl(h, "frontProtrusionXMm", 26), Dbl(h, "rearProtrusionXMm", 20), Dbl(h, "tangSlotWidthMm", 13), Dbl(h, "maxLoadKnPerM", 1000)));
        var risers = new List<DieRiserSpecDto>();
        if (root.TryGetProperty("dieRisers", out var rArr))
            foreach (var r in rArr.EnumerateArray())
                risers.Add(new(Str(r, "riserId"), Str(r, "name"), Dbl(r, "heightMm", 20), Dbl(r, "halfWidthMm", 30), Dbl(r, "maxLoadKnPerM", 1100)));
        var tools = new List<ToolCatalogEntryDto>();
        if (root.TryGetProperty("tools", out var tArr))
        {
            foreach (var t in tArr.EnumerateArray())
            {
                double wh = Dbl(t, "workingHeightMm", 120), mh = Dbl(t, "measuredHeightMm", wh);
                var cfs = t.TryGetProperty("cFeatures", out var cfa)
                    ? cfa.EnumerateArray().Select(c => new PunchCFeatureDto(c.GetProperty("cSide").GetInt32(), Dbl(c, "cDepthMm"), Dbl(c, "cLowMm"), Dbl(c, "cHighMm"))).ToArray()
                    : [];
                var pts = t.TryGetProperty("contour2DMm", out var ca)
                    ? ca.EnumerateArray().Select(pt => new Point2DDto(pt[0].GetDouble(), pt[1].GetDouble())).ToArray()
                    : [];
                var ext = new ToolCatalogExtendedMetadataDto(Str(t, "clampingStandard", "AMADA_PROMECAM"), Dbl(t, "tipOffsetXMm"),
                    wh, mh, Str(t, "toolCategory", "AIR_BEND"), Dbl(t, "tonnageMultiplier", 1), OptDbl(t, "minOutsideFlangeMm"),
                    OptDbl(t, "multiVBlockWidthMm"), Dbl(t, "multiVGrooveOffsetXMm"), OptDbl(t, "springHemStrokeMm"),
                    OptDbl(t, "hornEarHeightMm"), OptDbl(t, "hornReliefWidthMm"));
                tools.Add(new(Str(t, "toolId"), Str(t, "name"), Str(t, "vendor", "AMADA_EURO_COMPAT"), Str(t, "kind", "PUNCH"), Str(t, "shape", "STRAIGHT"),
                    Dbl(t, "tipAngleDeg", 86), Dbl(t, "tipRadiusMm", 1), OptDbl(t, "dieOpeningVMm"), wh, Dbl(t, "bodyHalfWidthMm", 14),
                    Dbl(t, "maxLoadKnPerM", 800), t.TryGetProperty("hasHornEndSegments", out var he) && he.GetBoolean(),
                    Dbl(t, "hornLengthMm"), Dbl(t, "shopPreferenceScore", 0.8), cfs, EuStock, pts, ext));
            }
        }
        return new ToolCatalogBundleDto(tools, holders, risers);
    }

    private static string Str(JsonElement e, string p, string fb = "") => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? fb) : fb;
    private static double Dbl(JsonElement e, string p, double fb = 0) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fb;
    private static double? OptDbl(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
}
