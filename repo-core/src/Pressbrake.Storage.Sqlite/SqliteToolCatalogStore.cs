using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain.Tooling;

namespace Pressbrake.Storage.Sqlite;

/// <summary>
/// Independent SQLite store for the 28+ Amada-Promecam / Wila tooling ecosystem (<c>TOOLING-U7</c>):
/// self-initializes <c>tool_definitions</c>, <c>tool_holders</c>, <c>die_risers</c>, and <c>tool_segment_stock</c>
/// via <c>CREATE TABLE IF NOT EXISTS</c> and auto-seeds from embedded <c>amada_euro_catalog_seed.json</c>.
/// </summary>
public sealed class SqliteToolCatalogStore
{
    private const string ToolCols = "tool_id,name,vendor,kind,shape,tip_angle_deg,tip_radius_mm,die_opening_v_mm,working_height_mm,body_half_width_mm,max_load_kn_per_m,has_horn_end_segments,horn_length_mm,shop_preference_score,c_features_json,contour_2d_json,extended_json";
    private readonly SqliteAtomicStore _store;

    public SqliteToolCatalogStore(SqliteAtomicStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        if (!_store.Context.IsReadOnlyFallback) EnsureSchemaAndSeed();
    }

    public ToolCatalogBundleDto GetBundle() => new(ListTools(), ListHolders(), ListDieRisers());

    public IReadOnlyList<ToolCatalogEntryDto> ListTools(string? kindFilter = null)
    {
        try
        {
            using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
            var stockByTool = LoadStockMap(conn);
            bool filter = !string.IsNullOrWhiteSpace(kindFilter);
            string sql = filter
                ? $"SELECT {ToolCols} FROM tool_definitions WHERE UPPER(kind)=UPPER($k) ORDER BY tool_id;"
                : $"SELECT {ToolCols} FROM tool_definitions ORDER BY kind,tool_id;";
            using var cmd = filter
                ? SqliteDatabaseManager.CreateCmd(conn, sql, ("$k", kindFilter!.Trim()))
                : SqliteDatabaseManager.CreateCmd(conn, sql);
            using var r = cmd.ExecuteReader();
            var list = new List<ToolCatalogEntryDto>(32);
            while (r.Read()) list.Add(ReadToolRow(r, stockByTool));
            return list.AsReadOnly();
        }
        catch (SqliteException) when (_store.Context.IsReadOnlyFallback) { return []; }
    }

    public ToolCatalogEntryDto? FindTool(string? toolId)
    {
        if (string.IsNullOrWhiteSpace(toolId)) return null;
        string trimmed = toolId.Trim();
        return FindToolExact(trimmed)
            ?? (AmadaEuroCatalogSeedLoader.ResolveLegacyAlias(trimmed) is { } alias ? FindToolExact(alias) : null);
    }

    public IReadOnlyList<ToolHolderSpecDto> ListHolders()
    {
        try
        {
            using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
            using var cmd = SqliteDatabaseManager.CreateCmd(conn,
                "SELECT holder_id,name,clamping_standard,height_mm,front_protrusion_x_mm,rear_protrusion_x_mm,tang_slot_width_mm,max_load_kn_per_m FROM tool_holders ORDER BY holder_id;");
            using var r = cmd.ExecuteReader();
            var list = new List<ToolHolderSpecDto>(4);
            while (r.Read())
                list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetDouble(3), r.GetDouble(4), r.GetDouble(5), r.GetDouble(6), r.GetDouble(7)));
            return list.AsReadOnly();
        }
        catch (SqliteException) when (_store.Context.IsReadOnlyFallback) { return []; }
    }

    public IReadOnlyList<DieRiserSpecDto> ListDieRisers()
    {
        try
        {
            using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
            using var cmd = SqliteDatabaseManager.CreateCmd(conn,
                "SELECT riser_id,name,height_mm,half_width_mm,max_load_kn_per_m FROM die_risers ORDER BY height_mm;");
            using var r = cmd.ExecuteReader();
            var list = new List<DieRiserSpecDto>(6);
            while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetDouble(2), r.GetDouble(3), r.GetDouble(4)));
            return list.AsReadOnly();
        }
        catch (SqliteException) when (_store.Context.IsReadOnlyFallback) { return []; }
    }

    public ToolCatalogEntryDto UpsertTool(ToolCatalogEntryDto entry)
    {
        var norm = NormalizeEntry(entry ?? throw new ArgumentNullException(nameof(entry)));
        string utc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        _store.ExecuteInImmediateTransaction(conn => { UpsertToolNoTx(conn, norm, utc); return 0; });
        return norm;
    }

    public Action<SqliteConnection> CreateUpsertCompanionWriter(ToolCatalogEntryDto entry, string utc)
    {
        var norm = NormalizeEntry(entry ?? throw new ArgumentNullException(nameof(entry)));
        return conn => UpsertToolNoTx(conn, norm, utc);
    }

    public bool DeleteTool(string toolId)
        => !string.IsNullOrWhiteSpace(toolId) && _store.ExecuteInImmediateTransaction(conn => DeleteToolNoTx(conn, toolId.Trim()));

    public Action<SqliteConnection> CreateDeleteCompanionWriter(string toolId)
    {
        string id = (toolId ?? string.Empty).Trim();
        return conn => DeleteToolNoTx(conn, id);
    }

    public ToolCatalogEntryDto? UpdateMeasuredHeight(string toolId, double measuredHeightMm)
    {
        if (!double.IsFinite(measuredHeightMm) || measuredHeightMm <= 10.0) return null;
        var existing = FindTool(toolId);
        if (existing is null) return null;
        var ext = (existing.Extended ?? ToolCatalogExtendedMetadataDto.CreateDefault(existing.WorkingHeightMm)) with
        {
            MeasuredHeightMm = Math.Round(measuredHeightMm, 3),
        };
        return UpsertTool(existing with { Extended = ext });
    }

    private ToolCatalogEntryDto? FindToolExact(string id)
    {
        try
        {
            using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
            using var cmd = SqliteDatabaseManager.CreateCmd(conn,
                $"SELECT {ToolCols} FROM tool_definitions WHERE UPPER(tool_id)=UPPER($id) LIMIT 1;", ("$id", id));
            using var r = cmd.ExecuteReader();
            return r.Read() ? ReadToolRow(r, LoadStockMap(conn, r.GetString(0))) : null;
        }
        catch (SqliteException) when (_store.Context.IsReadOnlyFallback) { return null; }
    }

    private void EnsureSchemaAndSeed()
    {
        _store.ExecuteInImmediateTransaction(conn =>
        {
            SqliteDatabaseManager.ExecuteSql(conn, """
                CREATE TABLE IF NOT EXISTS tool_definitions (
                    tool_id TEXT PRIMARY KEY, name TEXT NOT NULL, vendor TEXT NOT NULL, kind TEXT NOT NULL,
                    shape TEXT NOT NULL, tip_angle_deg REAL NOT NULL, tip_radius_mm REAL NOT NULL,
                    die_opening_v_mm REAL NULL, working_height_mm REAL NOT NULL, body_half_width_mm REAL NOT NULL,
                    max_load_kn_per_m REAL NOT NULL, has_horn_end_segments INTEGER NOT NULL, horn_length_mm REAL NOT NULL,
                    shop_preference_score REAL NOT NULL, c_features_json TEXT NOT NULL, contour_2d_json TEXT NOT NULL,
                    extended_json TEXT NOT NULL, updated_utc TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS tool_holders (
                    holder_id TEXT PRIMARY KEY, name TEXT NOT NULL, clamping_standard TEXT NOT NULL,
                    height_mm REAL NOT NULL, front_protrusion_x_mm REAL NOT NULL, rear_protrusion_x_mm REAL NOT NULL,
                    tang_slot_width_mm REAL NOT NULL, max_load_kn_per_m REAL NOT NULL);
                CREATE TABLE IF NOT EXISTS die_risers (
                    riser_id TEXT PRIMARY KEY, name TEXT NOT NULL, height_mm REAL NOT NULL,
                    half_width_mm REAL NOT NULL, max_load_kn_per_m REAL NOT NULL);
                CREATE TABLE IF NOT EXISTS tool_segment_stock (
                    tool_id TEXT NOT NULL, segment_length_mm INTEGER NOT NULL, qty INTEGER NOT NULL,
                    PRIMARY KEY(tool_id, segment_length_mm));
                """);

            long tc = Convert.ToInt64(SqliteDatabaseManager.ExecuteScalar(conn, "SELECT COUNT(*) FROM tool_definitions;") ?? 0L);
            long hc = Convert.ToInt64(SqliteDatabaseManager.ExecuteScalar(conn, "SELECT COUNT(*) FROM tool_holders;") ?? 0L);
            long rc = Convert.ToInt64(SqliteDatabaseManager.ExecuteScalar(conn, "SELECT COUNT(*) FROM die_risers;") ?? 0L);
            if (tc > 0 && hc > 0 && rc > 0) return 0;

            var seed = AmadaEuroCatalogSeedLoader.LoadSeed();
            const string utc = "2026-12-07T00:00:00Z";
            if (hc == 0)
                foreach (var h in seed.Holders)
                {
                    using var c = SqliteDatabaseManager.CreateCmd(conn,
                        "INSERT OR IGNORE INTO tool_holders VALUES($id,$n,$cs,$h,$fp,$rp,$ts,$ml);",
                        ("$id", h.HolderId), ("$n", h.Name), ("$cs", h.ClampingStandard), ("$h", h.HeightMm),
                        ("$fp", h.FrontProtrusionXMm), ("$rp", h.RearProtrusionXMm), ("$ts", h.TangSlotWidthMm), ("$ml", h.MaxLoadKnPerM));
                    c.ExecuteNonQuery();
                }
            if (rc == 0)
                foreach (var dr in seed.DieRisers)
                {
                    using var c = SqliteDatabaseManager.CreateCmd(conn,
                        "INSERT OR IGNORE INTO die_risers VALUES($id,$n,$h,$hw,$ml);",
                        ("$id", dr.RiserId), ("$n", dr.Name), ("$h", dr.HeightMm), ("$hw", dr.HalfWidthMm), ("$ml", dr.MaxLoadKnPerM));
                    c.ExecuteNonQuery();
                }
            if (tc == 0)
                foreach (var t in seed.Tools) UpsertToolNoTx(conn, NormalizeEntry(t), utc);
            return 0;
        });
    }

    private static void UpsertToolNoTx(SqliteConnection conn, ToolCatalogEntryDto e, string utc)
    {
        var ext = e.Extended ?? ToolCatalogExtendedMetadataDto.CreateDefault(e.WorkingHeightMm);
        using var cmd = SqliteDatabaseManager.CreateCmd(conn, """
            INSERT INTO tool_definitions VALUES($id,$n,$v,$k,$sh,$ang,$rad,$vo,$wh,$bw,$ml,$horn,$hl,$pref,$cf,$ct,$ex,$utc)
            ON CONFLICT(tool_id) DO UPDATE SET name=excluded.name,vendor=excluded.vendor,kind=excluded.kind,shape=excluded.shape,
                tip_angle_deg=excluded.tip_angle_deg,tip_radius_mm=excluded.tip_radius_mm,die_opening_v_mm=excluded.die_opening_v_mm,
                working_height_mm=excluded.working_height_mm,body_half_width_mm=excluded.body_half_width_mm,
                max_load_kn_per_m=excluded.max_load_kn_per_m,has_horn_end_segments=excluded.has_horn_end_segments,
                horn_length_mm=excluded.horn_length_mm,shop_preference_score=excluded.shop_preference_score,
                c_features_json=excluded.c_features_json,contour_2d_json=excluded.contour_2d_json,
                extended_json=excluded.extended_json,updated_utc=excluded.updated_utc;
            """,
            ("$id", e.ToolId), ("$n", e.Name), ("$v", e.Vendor), ("$k", e.Kind), ("$sh", e.Shape),
            ("$ang", e.TipAngleDeg), ("$rad", e.TipRadiusMm), ("$vo", e.DieOpeningVMm), ("$wh", e.WorkingHeightMm),
            ("$bw", e.BodyHalfWidthMm), ("$ml", e.MaxLoadKnPerM), ("$horn", e.HasHornEndSegments ? 1 : 0),
            ("$hl", e.HornLengthMm), ("$pref", e.ShopPreferenceScore),
            ("$cf", JsonSerializer.Serialize(e.CFeatures, ContractJson.DefaultOptions)),
            ("$ct", JsonSerializer.Serialize(e.ProfileContour2D, ContractJson.DefaultOptions)),
            ("$ex", JsonSerializer.Serialize(ext, ContractJson.DefaultOptions)), ("$utc", utc));
        cmd.ExecuteNonQuery();

        using var delStock = SqliteDatabaseManager.CreateCmd(conn, "DELETE FROM tool_segment_stock WHERE tool_id=$id;", ("$id", e.ToolId));
        delStock.ExecuteNonQuery();
        foreach (var kv in e.SegmentStockMm.Count > 0 ? e.SegmentStockMm : AmadaEuroCatalogSeedLoader.EuStandardStock)
        {
            using var sc = SqliteDatabaseManager.CreateCmd(conn,
                "INSERT INTO tool_segment_stock VALUES($id,$len,$qty);", ("$id", e.ToolId), ("$len", kv.Key), ("$qty", kv.Value));
            sc.ExecuteNonQuery();
        }
    }

    private static bool DeleteToolNoTx(SqliteConnection conn, string toolId)
    {
        using var ds = SqliteDatabaseManager.CreateCmd(conn, "DELETE FROM tool_segment_stock WHERE UPPER(tool_id)=UPPER($id);", ("$id", toolId));
        ds.ExecuteNonQuery();
        using var dt = SqliteDatabaseManager.CreateCmd(conn, "DELETE FROM tool_definitions WHERE UPPER(tool_id)=UPPER($id);", ("$id", toolId));
        return dt.ExecuteNonQuery() > 0;
    }

    private static Dictionary<string, Dictionary<int, int>> LoadStockMap(SqliteConnection conn, string? onlyToolId = null)
    {
        var map = new Dictionary<string, Dictionary<int, int>>(StringComparer.OrdinalIgnoreCase);
        using var cmd = string.IsNullOrWhiteSpace(onlyToolId)
            ? SqliteDatabaseManager.CreateCmd(conn, "SELECT tool_id,segment_length_mm,qty FROM tool_segment_stock;")
            : SqliteDatabaseManager.CreateCmd(conn, "SELECT tool_id,segment_length_mm,qty FROM tool_segment_stock WHERE tool_id=$id;", ("$id", onlyToolId));
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            string tid = r.GetString(0);
            if (!map.TryGetValue(tid, out var d)) map[tid] = d = new();
            d[r.GetInt32(1)] = r.GetInt32(2);
        }
        return map;
    }

    private static ToolCatalogEntryDto ReadToolRow(SqliteDataReader r, Dictionary<string, Dictionary<int, int>> stockMap)
    {
        string tid = r.GetString(0);
        double workH = r.GetDouble(8);
        var cFeats = JsonSerializer.Deserialize<PunchCFeatureDto[]>(r.GetString(14), ContractJson.DefaultOptions) ?? [];
        var contour = JsonSerializer.Deserialize<Point2DDto[]>(r.GetString(15), ContractJson.DefaultOptions) ?? [];
        var ext = JsonSerializer.Deserialize<ToolCatalogExtendedMetadataDto>(r.GetString(16), ContractJson.DefaultOptions)
            ?? ToolCatalogExtendedMetadataDto.CreateDefault(workH);
        IReadOnlyDictionary<int, int> stock = stockMap.TryGetValue(tid, out var s) && s.Count > 0 ? s : AmadaEuroCatalogSeedLoader.EuStandardStock;
        return new(tid, r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
            r.GetDouble(5), r.GetDouble(6), r.IsDBNull(7) ? null : r.GetDouble(7),
            workH, r.GetDouble(9), r.GetDouble(10), r.GetInt32(11) != 0, r.GetDouble(12), r.GetDouble(13),
            cFeats, stock, contour, ext);
    }

    private static ToolCatalogEntryDto NormalizeEntry(ToolCatalogEntryDto e) => e with
    {
        ToolId = e.ToolId.Trim(),
        Name = e.Name.Trim(),
        Vendor = string.IsNullOrWhiteSpace(e.Vendor) ? "CUSTOM" : e.Vendor.Trim().ToUpperInvariant(),
        Kind = string.Equals(e.Kind, "DIE", StringComparison.OrdinalIgnoreCase) ? "DIE" : "PUNCH",
        Extended = e.Extended ?? ToolCatalogExtendedMetadataDto.CreateDefault(e.WorkingHeightMm),
        SegmentStockMm = e.SegmentStockMm.Count > 0 ? e.SegmentStockMm : AmadaEuroCatalogSeedLoader.EuStandardStock,
    };
}
