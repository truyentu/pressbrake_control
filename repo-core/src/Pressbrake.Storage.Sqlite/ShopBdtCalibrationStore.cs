using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Storage.Sqlite;

/// <summary>
/// Independent SQLite persistence store for Shop Bend Deduction Tables (<c>P13_Schmid2026</c>,
/// <c>shop_bdt_entries</c>) and 1-Trial Material Lot Calibrations (<c>material_lot_calibrations</c>).
/// Self-initializes its own tables via <c>CREATE TABLE IF NOT EXISTS</c>.
/// </summary>
public sealed class ShopBdtCalibrationStore
{
    private readonly SqliteAtomicStore _store;

    public ShopBdtCalibrationStore(SqliteAtomicStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        if (!_store.Context.IsReadOnlyFallback)
            EnsureSchemaAndSeed();
    }

    public ShopBdtEntryDto UpsertBdtEntry(ShopBdtEntryDto entry)
    {
        var norm = NormalizeBdtEntry(entry ?? throw new ArgumentNullException(nameof(entry)));
        _store.ExecuteInImmediateTransaction(conn => { UpsertBdtEntryNoTx(conn, norm); return 0; });
        return norm;
    }

    public Action<SqliteConnection> CreateBdtCompanionWriter(ShopBdtEntryDto entry)
    {
        var norm = NormalizeBdtEntry(entry ?? throw new ArgumentNullException(nameof(entry)));
        return conn => UpsertBdtEntryNoTx(conn, norm);
    }

    public IReadOnlyList<ShopBdtEntryDto> ListBdtEntries(string? materialCode = null)
    {
        try
        {
            using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
            bool filter = !string.IsNullOrWhiteSpace(materialCode);
            string sql = filter
                ? "SELECT entry_id,material_code,thickness_mm,die_opening_v_mm,included_angle_beta_deg,inner_radius_mm,bend_deduction_mm,effective_k_factor,source,updated_utc FROM shop_bdt_entries WHERE UPPER(material_code)=UPPER($mat) ORDER BY thickness_mm,die_opening_v_mm,included_angle_beta_deg;"
                : "SELECT entry_id,material_code,thickness_mm,die_opening_v_mm,included_angle_beta_deg,inner_radius_mm,bend_deduction_mm,effective_k_factor,source,updated_utc FROM shop_bdt_entries ORDER BY material_code,thickness_mm,die_opening_v_mm,included_angle_beta_deg;";
            using var cmd = filter
                ? SqliteDatabaseManager.CreateCmd(conn, sql, ("$mat", materialCode!.Trim()))
                : SqliteDatabaseManager.CreateCmd(conn, sql);
            using var r = cmd.ExecuteReader();
            var list = new List<ShopBdtEntryDto>();
            while (r.Read())
                list.Add(new(r.GetString(0), r.GetString(1), r.GetDouble(2), r.GetDouble(3), r.GetDouble(4), r.GetDouble(5), r.GetDouble(6), r.GetDouble(7), r.GetString(8), r.GetString(9)));
            return list.AsReadOnly();
        }
        catch (SqliteException) when (_store.Context.IsReadOnlyFallback) { return []; }
    }

    /// <summary>Resolve Bend Deduction prioritizing Shop BDT over DIN 6935 (clamped <c>K_ISO ∈ [0.25, 0.50]</c>).</summary>
    public ShopBdtLookupResultDto LookupBendDeduction(
        string materialCode, double thicknessMm, double dieOpeningVMm, double includedAngleBetaDeg, double innerRadiusMm)
    {
        double t = Math.Max(0.1, thicknessMm), beta = Math.Clamp(includedAngleBetaDeg, 5.0, 179.0), rIn = Math.Max(0.0, innerRadiusMm);
        double kDin = Din6935KIsoClamped(rIn, t);

        var cands = ListBdtEntries(materialCode)
            .Where(e => Math.Abs(e.ThicknessMm - t) <= 0.08 && Math.Abs(e.DieOpeningVMm - dieOpeningVMm) <= 0.5)
            .OrderBy(e => e.IncludedAngleBetaDeg).ToArray();

        if (cands.Length > 0)
        {
            if (cands.FirstOrDefault(e => Math.Abs(e.IncludedAngleBetaDeg - beta) <= 0.2) is { } exact)
                return new("SHOP_BDT_EXACT", exact.BendDeductionMm, ComputeBaFromBd(rIn, t, exact.BendDeductionMm, beta), Math.Clamp(exact.EffectiveKFactor, 0.25, 0.50), kDin, true);

            ShopBdtEntryDto? lo = null, hi = null;
            foreach (var c in cands) { if (c.IncludedAngleBetaDeg < beta) lo = c; else if (hi is null) hi = c; }
            if (lo is not null && hi is not null && hi.IncludedAngleBetaDeg > lo.IncludedAngleBetaDeg + 1e-6)
            {
                double a = (beta - lo.IncludedAngleBetaDeg) / (hi.IncludedAngleBetaDeg - lo.IncludedAngleBetaDeg);
                double bdI = lo.BendDeductionMm + a * (hi.BendDeductionMm - lo.BendDeductionMm);
                double kI = Math.Clamp(InvertKFromBd(rIn, t, bdI, beta), 0.25, 0.50);
                return new("SHOP_BDT_INTERP", Math.Round(bdI, 4), Math.Round(ComputeBaFromBd(rIn, t, bdI, beta), 4), Math.Round(kI, 4), kDin, true);
            }

            var anchor = cands.OrderBy(e => Math.Abs(e.IncludedAngleBetaDeg - beta)).First();
            double kA = Math.Clamp(anchor.EffectiveKFactor, 0.25, 0.50);
            var (baA, bdA) = ComputeIsoBaBd(rIn, t, kA, beta);
            return new("SHOP_BDT_KEFF", Math.Round(bdA, 4), Math.Round(baA, 4), Math.Round(kA, 4), kDin, true);
        }

        var (baDin, bdDin) = ComputeIsoBaBd(rIn, t, kDin, beta);
        return new("DIN_6935_FALLBACK", Math.Round(bdDin, 4), Math.Round(baDin, 4), Math.Round(kDin, 4), Math.Round(kDin, 4), false);
    }

    public MaterialLotCalibrationDto RecordLotCalibration(MaterialLotCalibrationDto record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _store.ExecuteInImmediateTransaction(conn => { InsertLotCalibrationNoTx(conn, record); return 0; });
        return record;
    }

    public Action<SqliteConnection> CreateLotCalibrationCompanionWriter(MaterialLotCalibrationDto record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return conn => InsertLotCalibrationNoTx(conn, record);
    }

    public IReadOnlyList<MaterialLotCalibrationDto> ListLotCalibrations(string? materialCode = null, int limit = 50)
    {
        try
        {
            int lim = Math.Clamp(limit, 1, 500);
            using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
            bool filter = !string.IsNullOrWhiteSpace(materialCode);
            string sql = filter
                ? "SELECT calibration_id,material_code,lot_code,thickness_mm,die_opening_v_mm,target_angle_deg,measured_angle_deg,angle_error_core_deg,delta_depth_y_mm,applied_total_offset_mm,learned_springback_delta_deg,method_used,recorded_utc FROM material_lot_calibrations WHERE UPPER(material_code)=UPPER($mat) ORDER BY rowid DESC LIMIT $lim;"
                : "SELECT calibration_id,material_code,lot_code,thickness_mm,die_opening_v_mm,target_angle_deg,measured_angle_deg,angle_error_core_deg,delta_depth_y_mm,applied_total_offset_mm,learned_springback_delta_deg,method_used,recorded_utc FROM material_lot_calibrations ORDER BY rowid DESC LIMIT $lim;";
            using var cmd = filter
                ? SqliteDatabaseManager.CreateCmd(conn, sql, ("$mat", materialCode!.Trim()), ("$lim", lim))
                : SqliteDatabaseManager.CreateCmd(conn, sql, ("$lim", lim));
            using var r = cmd.ExecuteReader();
            var list = new List<MaterialLotCalibrationDto>();
            while (r.Read())
                list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetDouble(3), r.GetDouble(4), r.GetDouble(5), r.GetDouble(6), r.GetDouble(7), r.GetDouble(8), r.GetDouble(9), r.GetDouble(10), r.GetString(11), r.GetString(12)));
            return list.AsReadOnly();
        }
        catch (SqliteException) when (_store.Context.IsReadOnlyFallback) { return []; }
    }

    public double GetLatestLearnedSpringbackDeltaDeg(string materialCode, string lotCode, double thicknessMm, double dieOpeningVMm)
    {
        try
        {
            using var conn = SqliteDatabaseManager.OpenConnection(_store.Context, writeRequired: false);
            using var cmd = SqliteDatabaseManager.CreateCmd(conn, """
                SELECT learned_springback_delta_deg FROM material_lot_calibrations
                WHERE UPPER(material_code)=UPPER($mat) AND UPPER(lot_code)=UPPER($lot)
                  AND ABS(thickness_mm-$t)<=0.15 AND ABS(die_opening_v_mm-$v)<=0.5
                ORDER BY rowid DESC LIMIT 1;
                """, ("$mat", (materialCode ?? string.Empty).Trim()), ("$lot", (lotCode ?? string.Empty).Trim()), ("$t", thicknessMm), ("$v", dieOpeningVMm));
            return cmd.ExecuteScalar() is double d && double.IsFinite(d) ? Math.Clamp(d, -10.0, 10.0) : 0.0;
        }
        catch (SqliteException) when (_store.Context.IsReadOnlyFallback) { return 0.0; }
    }

    private void EnsureSchemaAndSeed()
    {
        _store.ExecuteInImmediateTransaction(conn =>
        {
            SqliteDatabaseManager.ExecuteSql(conn, """
                CREATE TABLE IF NOT EXISTS shop_bdt_entries (
                    entry_id TEXT PRIMARY KEY, material_code TEXT NOT NULL, thickness_mm REAL NOT NULL,
                    die_opening_v_mm REAL NOT NULL, included_angle_beta_deg REAL NOT NULL, inner_radius_mm REAL NOT NULL,
                    bend_deduction_mm REAL NOT NULL, effective_k_factor REAL NOT NULL, source TEXT NOT NULL, updated_utc TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS ix_shop_bdt_lookup
                    ON shop_bdt_entries (material_code, thickness_mm, die_opening_v_mm, included_angle_beta_deg);
                CREATE TABLE IF NOT EXISTS material_lot_calibrations (
                    calibration_id TEXT PRIMARY KEY, material_code TEXT NOT NULL, lot_code TEXT NOT NULL,
                    thickness_mm REAL NOT NULL, die_opening_v_mm REAL NOT NULL, target_angle_deg REAL NOT NULL,
                    measured_angle_deg REAL NOT NULL, angle_error_core_deg REAL NOT NULL, delta_depth_y_mm REAL NOT NULL,
                    applied_total_offset_mm REAL NOT NULL, learned_springback_delta_deg REAL NOT NULL,
                    method_used TEXT NOT NULL, recorded_utc TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS ix_lot_calib_lookup
                    ON material_lot_calibrations (material_code, lot_code, thickness_mm, die_opening_v_mm);
                """);
            using var cntCmd = SqliteDatabaseManager.CreateCmd(conn, "SELECT COUNT(*) FROM shop_bdt_entries;");
            if (Convert.ToInt64(cntCmd.ExecuteScalar() ?? 0L) == 0L)
            {
                const string utc = "2026-12-07T00:00:00Z";
                ShopBdtEntryDto[] seeds =
                [
                    NormalizeBdtEntry(new("BDT-S235-2-V16-90", "S235JR", 2.0, 16.0, 90.0, 2.56, 3.85, 0.397, "SHOP_TRIAL_SEED", utc)),
                    NormalizeBdtEntry(new("BDT-S235-2-V16-45", "S235JR", 2.0, 16.0, 45.0, 2.56, 14.12, 0.396, "SHOP_TRIAL_SEED", utc)),
                    NormalizeBdtEntry(new("BDT-S235-2-V16-135", "S235JR", 2.0, 16.0, 135.0, 2.56, 1.15, 0.393, "SHOP_TRIAL_SEED", utc)),
                    NormalizeBdtEntry(new("BDT-S235-3-V24-90", "S235JR", 3.0, 24.0, 90.0, 3.84, 5.75, 0.402, "SHOP_TRIAL_SEED", utc)),
                    NormalizeBdtEntry(new("BDT-SS304-2-V16-90", "AISI304", 2.0, 16.0, 90.0, 2.80, 3.62, 0.448, "SHOP_TRIAL_SEED", utc)),
                    NormalizeBdtEntry(new("BDT-AL5052-2-V16-90", "AL5052", 2.0, 16.0, 90.0, 2.40, 3.92, 0.380, "SHOP_TRIAL_SEED", utc)),
                ];
                foreach (var s in seeds) UpsertBdtEntryNoTx(conn, s);
            }
            return 0;
        });
    }

    private static void UpsertBdtEntryNoTx(SqliteConnection conn, ShopBdtEntryDto e)
    {
        using var cmd = SqliteDatabaseManager.CreateCmd(conn, """
            INSERT INTO shop_bdt_entries (entry_id,material_code,thickness_mm,die_opening_v_mm,included_angle_beta_deg,inner_radius_mm,bend_deduction_mm,effective_k_factor,source,updated_utc)
            VALUES ($id,$mat,$t,$v,$beta,$ri,$bd,$k,$src,$utc)
            ON CONFLICT(entry_id) DO UPDATE SET material_code=excluded.material_code,thickness_mm=excluded.thickness_mm,
                die_opening_v_mm=excluded.die_opening_v_mm,included_angle_beta_deg=excluded.included_angle_beta_deg,
                inner_radius_mm=excluded.inner_radius_mm,bend_deduction_mm=excluded.bend_deduction_mm,
                effective_k_factor=excluded.effective_k_factor,source=excluded.source,updated_utc=excluded.updated_utc;
            """,
            ("$id", e.EntryId), ("$mat", e.MaterialCode), ("$t", e.ThicknessMm), ("$v", e.DieOpeningVMm),
            ("$beta", e.IncludedAngleBetaDeg), ("$ri", e.InnerRadiusMm), ("$bd", e.BendDeductionMm),
            ("$k", e.EffectiveKFactor), ("$src", e.Source), ("$utc", e.UpdatedUtc));
        cmd.ExecuteNonQuery();
    }

    private static void InsertLotCalibrationNoTx(SqliteConnection conn, MaterialLotCalibrationDto r)
    {
        using var cmd = SqliteDatabaseManager.CreateCmd(conn, """
            INSERT OR REPLACE INTO material_lot_calibrations (calibration_id,material_code,lot_code,thickness_mm,die_opening_v_mm,target_angle_deg,measured_angle_deg,angle_error_core_deg,delta_depth_y_mm,applied_total_offset_mm,learned_springback_delta_deg,method_used,recorded_utc)
            VALUES ($id,$mat,$lot,$t,$v,$tgt,$meas,$err,$ddy,$tot,$sb,$meth,$utc);
            """,
            ("$id", r.CalibrationId), ("$mat", r.MaterialCode), ("$lot", r.LotCode), ("$t", r.ThicknessMm),
            ("$v", r.DieOpeningVMm), ("$tgt", r.TargetAngleDeg), ("$meas", r.MeasuredAngleDeg),
            ("$err", r.AngleErrorCoreDeg), ("$ddy", r.DeltaDepthYMm), ("$tot", r.AppliedTotalOffsetMm),
            ("$sb", r.LearnedSpringbackDeltaDeg), ("$meth", r.MethodUsed), ("$utc", r.RecordedUtc));
        cmd.ExecuteNonQuery();
    }

    private static ShopBdtEntryDto NormalizeBdtEntry(ShopBdtEntryDto e)
    {
        double kInv = Math.Clamp(InvertKFromBd(e.InnerRadiusMm, e.ThicknessMm, e.BendDeductionMm, e.IncludedAngleBetaDeg), 0.25, 0.50);
        string id = string.IsNullOrWhiteSpace(e.EntryId)
            ? $"BDT-{e.MaterialCode.Trim().ToUpperInvariant()}-{e.ThicknessMm:0.#}-V{e.DieOpeningVMm:0.#}-{e.IncludedAngleBetaDeg:0.#}"
            : e.EntryId.Trim();
        return e with { EntryId = id, MaterialCode = e.MaterialCode.Trim().ToUpperInvariant(), EffectiveKFactor = Math.Round(kInv, 4) };
    }

    private static double Din6935KIsoClamped(double rIn, double t)
    {
        double ratio = Math.Max(0.0, rIn) / t;
        return ratio <= 0.0 ? 0.25 : 0.5 * Math.Clamp(0.65 + 0.5 * Math.Log10(ratio), 0.50, 1.00);
    }

    private static (double Ba, double Bd) ComputeIsoBaBd(double rIn, double t, double kIso, double betaDeg)
    {
        double th = (180.0 - Math.Clamp(betaDeg, 5.0, 179.0)) * (Math.PI / 180.0);
        double ba = th * (rIn + kIso * t), ossb = (rIn + t) * Math.Tan(0.5 * th);
        return (ba, 2.0 * ossb - ba);
    }

    private static double ComputeBaFromBd(double rIn, double t, double bd, double betaDeg)
    {
        double th = (180.0 - Math.Clamp(betaDeg, 5.0, 179.0)) * (Math.PI / 180.0);
        return Math.Max(0.01, 2.0 * (rIn + t) * Math.Tan(0.5 * th) - bd);
    }

    private static double InvertKFromBd(double rIn, double t, double bd, double betaDeg)
    {
        double th = (180.0 - Math.Clamp(betaDeg, 5.0, 179.0)) * (Math.PI / 180.0);
        double ba = 2.0 * (Math.Max(0.0, rIn) + t) * Math.Tan(0.5 * th) - bd;
        return (ba / th - Math.Max(0.0, rIn)) / Math.Max(0.01, t);
    }
}
