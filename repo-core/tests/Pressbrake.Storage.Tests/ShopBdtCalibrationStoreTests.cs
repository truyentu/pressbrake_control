using Pressbrake.Contracts.Dto;
using Pressbrake.Storage.Sqlite;
using Xunit;

namespace Pressbrake.Storage.Tests;

public sealed class ShopBdtCalibrationStoreTests
{
    private static string TempDbPath()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"pb-bdt-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "bdt.sqlite");
    }

    [Fact]
    public void ShopBdtStore_PrioritizesEmpiricalBdtOverDin6935_ClampsK_AndPersistsAcrossReopen()
    {
        string dbPath = TempDbPath();

        // Session 1: verify seeds + upsert custom shop BDT + record lot calibration
        var store1 = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));
        var bdt1 = new ShopBdtCalibrationStore(store1);
        Assert.True(bdt1.ListBdtEntries().Count >= 6);

        // Exact seeded BDT match for S235JR t=2 V=16 90° (BD=3.85) takes priority over DIN 6935 (~3.9935)
        var exact = bdt1.LookupBendDeduction("S235JR", 2.0, 16.0, 90.0, 2.56);
        Assert.True(exact.UsedShopBdt);
        Assert.Equal("SHOP_BDT_EXACT", exact.Source);
        Assert.Equal(3.85, exact.BendDeductionMm, 3);
        Assert.InRange(exact.EffectiveKFactor, 0.25, 0.50);

        // Bracketed interpolation between 45° (14.12) and 90° (3.85) -> 67.5°
        var interp = bdt1.LookupBendDeduction("S235JR", 2.0, 16.0, 67.5, 2.56);
        Assert.True(interp.UsedShopBdt);
        Assert.Equal("SHOP_BDT_INTERP", interp.Source);
        Assert.InRange(interp.BendDeductionMm, 3.85, 14.12);
        Assert.InRange(interp.EffectiveKFactor, 0.25, 0.50);

        // Unmeasured combo falls back cleanly to DIN 6935 clamped to [0.25, 0.50]
        var fb = bdt1.LookupBendDeduction("STRENX700MC", 4.0, 32.0, 90.0, 0.0);
        Assert.False(fb.UsedShopBdt);
        Assert.Equal("DIN_6935_FALLBACK", fb.Source);
        Assert.Equal(0.25, fb.EffectiveKFactor, 6);

        // Upsert new custom shop BDT + 1-trial lot calibration
        bdt1.UpsertBdtEntry(new ShopBdtEntryDto(
            "BDT-CUSTOM-SS316-2-V16-90", "AISI316L", 2.0, 16.0, 90.0, 2.56, 3.70, 0.42, "SHOP_TRIAL", "2026-12-07T12:00:00Z"));
        bdt1.RecordLotCalibration(new MaterialLotCalibrationDto(
            "CAL-001", "S235JR", "LOT-2026A", 2.0, 16.0, 90.0, 91.6, -1.6, 0.133, 0.133, 1.6, "ANALYTICAL_JACOBIAN", "2026-12-07T12:01:00Z"));

        // Session 2: reopen SQLite DB and verify persistence
        var store2 = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));
        var bdt2 = new ShopBdtCalibrationStore(store2);
        var customLookup = bdt2.LookupBendDeduction("AISI316L", 2.0, 16.0, 90.0, 2.56);
        Assert.True(customLookup.UsedShopBdt);
        Assert.Equal(3.70, customLookup.BendDeductionMm, 3);

        double learned = bdt2.GetLatestLearnedSpringbackDeltaDeg("S235JR", "LOT-2026A", 2.0, 16.0);
        Assert.Equal(1.6, learned, 4);
        Assert.Single(bdt2.ListLotCalibrations("S235JR"));
    }
}
