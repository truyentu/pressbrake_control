using System.Text.Json;
using Microsoft.Data.Sqlite;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;
using Xunit;

namespace Pressbrake.Storage.Tests;

public sealed class BendObservationFlywheelTests
{
    private static string NewTempDbPath()
        => Path.Combine(Path.GetTempPath(), "pb-b1-u5b-tests", Guid.NewGuid().ToString("N") + ".db");

    private static CasMutationRequest MakeCasRequest(string token, string partId, long expectedRev, string payloadJson)
    {
        var key = RequestKey.Create(token, $"part:{partId}", "ApplyBendCorrection", payloadJson);
        return new CasMutationRequest(
            key, "ApplyBendCorrection", "part", partId, expectedRev,
            payloadJson, UserRole.Setup, "sess-setup-01", "apply-corr", "2026-11-23T00:10:00Z");
    }

    private static FlywheelExportRecordDto MakeObservation(
        string observationId, string origin = "SIM_DEMO", string? materialLot = "LOT-2026-A",
        double thicknessMm = 3.0, string materialId = "MAT-S235", string dieId = "DI-V24", double? measuredAngleDeg = 90.4)
        => new(
            FlywheelExportRecordDto.RequiredExportSchema, observationId, "2026-11-23T00:10:00Z", "M-01", "Y1Y2", origin, 1,
            materialId, "S235JR", materialLot, 410.0, thicknessMm, 500.0, "PU-88-R1", 1.0, 88.0, dieId, 24.0, 2.5, 88.0,
            10.0, 250, 90.0, "AIR_BEND_MONOTONIC_V1", origin == "PHYSICAL_MEASURED" ? "PHYS_S235_3MM_V24" : "DEMO_S235_3MM_V24",
            2, 4.20, 0.05, 4.25, 107355.0, measuredAngleDeg, measuredAngleDeg.HasValue ? "CENTER" : null,
            measuredAngleDeg.HasValue ? 0.03 : null, measuredAngleDeg.HasValue ? measuredAngleDeg.Value - 90.0 : null, "APPLIED");

    [Fact]
    public void ExecuteCasMutation_WithCompanionWriter_CommitsAtomicallyAndRollsBackPartOnFlywheelMismatch()
    {
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath()));
        var flywheel = new BendObservationFlywheelStore(store);
        var obs1 = MakeObservation("obs-cas-01");

        var r1 = store.ExecuteCasMutation(MakeCasRequest("tok-fw-1", "P-FW-1", 0, "{\"rev\":1}"), flywheel.CreateCompanionWriter(obs1));
        Assert.Equal(CasMutationOutcome.Committed, r1.Outcome);
        Assert.Equal(1L, store.GetObject("part", "P-FW-1")!.Revision);
        Assert.Single(flywheel.ListObservations());

        var r2 = store.ExecuteCasMutation(MakeCasRequest("tok-fw-2", "P-FW-1", 1, "{\"rev\":2}"), flywheel.CreateCompanionWriter(obs1));
        Assert.Equal(CasMutationOutcome.Committed, r2.Outcome);
        Assert.Equal(2L, store.GetObject("part", "P-FW-1")!.Revision);
        Assert.Single(flywheel.ListObservations());

        var tamperedObs = obs1 with { MeasuredAngleUnloadedDeg = 91.8 };
        var ex = Assert.Throws<DomainException>(() => store.ExecuteCasMutation(
            MakeCasRequest("tok-fw-3", "P-FW-1", 2, "{\"rev\":3}"), flywheel.CreateCompanionWriter(tamperedObs)));
        Assert.Equal(BendObservationFlywheelStore.DuplicateMismatchCode, ex.ErrorCode);

        var partAfterRollback = store.GetObject("part", "P-FW-1");
        Assert.True(partAfterRollback is not null && partAfterRollback.Revision == 2 && partAfterRollback.PayloadJson == "{\"rev\":2}");
        Assert.Null(store.InspectOperation("tok-fw-3"));
        Assert.Equal(2, store.ListAuditEntries().Count);
        Assert.Equal(obs1, Assert.Single(flywheel.ListObservations()));
    }

    [Fact]
    public void AppendObservation_HandlesIdempotentReplayDuplicateMismatchNullLotAndReadOnlyFallback()
    {
        var dbPath = NewTempDbPath();
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));
        var flywheel = new BendObservationFlywheelStore(store);

        var obsWithLot = MakeObservation("obs-app-01", materialLot: "LOT-99");
        var obsNullLot = MakeObservation("obs-app-02", materialLot: null, measuredAngleDeg: null);

        Assert.True(flywheel.AppendObservation(obsWithLot, UserRole.Operator, "sess-op-1"));
        Assert.False(flywheel.AppendObservation(obsWithLot, UserRole.Operator, "sess-op-1"));
        Assert.True(flywheel.AppendObservation(obsNullLot, UserRole.Setup, "sess-su-1"));
        Assert.False(flywheel.AppendObservation(obsNullLot, UserRole.Setup, "sess-su-1"));

        var mismatch = Assert.Throws<DomainException>(() =>
            flywheel.AppendObservation(obsWithLot with { MeasuredAngleUnloadedDeg = 88.9 }, UserRole.Setup, "sess-su-1"));
        Assert.Equal(BendObservationFlywheelStore.DuplicateMismatchCode, mismatch.ErrorCode);

        Assert.Equal([obsWithLot, obsNullLot], flywheel.ListObservations());
        Assert.Equal(2, store.ListAuditEntries().Count(a => a.Action == "AppendFlywheelObservation"));

        var ctxFail = SqliteDatabaseManager.OpenOrMigrate(dbPath, [new SqliteMigrationStep(2, "CREATE TABLE broken_v2 (x INT; BAD_SQL")]);
        Assert.True(ctxFail.IsReadOnlyFallback);
        var roFlywheel = new BendObservationFlywheelStore(new SqliteAtomicStore(ctxFail));
        Assert.Equal(
            SqliteDatabaseManager.ReadOnlyMigrationFallbackCode,
            Assert.Throws<DomainException>(() => roFlywheel.AppendObservation(MakeObservation("obs-app-03"), UserRole.Service, "sess-svc-1")).ErrorCode);
        Assert.Equal([obsWithLot, obsNullLot], roFlywheel.ListObservations());
        Assert.Equal(2, roFlywheel.ExportJsonl(UserRole.Service, "sess-svc-1").Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void BendObservationsTriggers_BlockDirectSqlUpdateAndDeleteAndExposeAll34SpecColumns()
    {
        var dbPath = NewTempDbPath();
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));
        var flywheel = new BendObservationFlywheelStore(store);
        var obs = MakeObservation("obs-imm-01");
        Assert.True(flywheel.AppendObservation(obs, UserRole.Service, "sess-svc"));

        using (var conn = SqliteDatabaseManager.OpenConnection(dbPath, SqliteOpenMode.ReadWriteCreate, pooling: false))
        {
            using var colCmd = conn.CreateCommand();
            colCmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('bend_observations') WHERE name <> 'seq_no';";
            Assert.Equal(34L, (long)colCmd.ExecuteScalar()!);

            using var upd = conn.CreateCommand();
            upd.CommandText = "UPDATE bend_observations SET outcome_status = 'SCRAPPED';";
            Assert.Contains(SqliteDatabaseManager.FlywheelObservationsImmutableCode, Assert.Throws<SqliteException>(() => upd.ExecuteNonQuery()).Message, StringComparison.Ordinal);

            using var del = conn.CreateCommand();
            del.CommandText = "DELETE FROM bend_observations;";
            Assert.Contains(SqliteDatabaseManager.FlywheelObservationsImmutableCode, Assert.Throws<SqliteException>(() => del.ExecuteNonQuery()).Message, StringComparison.Ordinal);
        }

        Assert.Equal(obs, Assert.Single(flywheel.ListObservations()));
    }

    [Fact]
    public void QueryPhysicalCalibrationRecords_NeverReturnsSimDemoObservations()
    {
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath()));
        var flywheel = new BendObservationFlywheelStore(store);

        flywheel.AppendObservation(MakeObservation("obs-sim-1", "SIM_DEMO"), UserRole.Operator, "sess-1");
        flywheel.AppendObservation(MakeObservation("obs-sim-2", "SIM_DEMO"), UserRole.Operator, "sess-1");
        var phys1 = MakeObservation("obs-phys-1", "PHYSICAL_MEASURED", measuredAngleDeg: 90.2);
        flywheel.AppendObservation(phys1, UserRole.Setup, "sess-2");
        flywheel.AppendObservation(MakeObservation("obs-sim-3", "SIM_DEMO"), UserRole.Operator, "sess-1");
        flywheel.AppendObservation(MakeObservation("obs-sim-4", "SIM_DEMO"), UserRole.Operator, "sess-1");
        var phys2 = MakeObservation("obs-phys-2", "PHYSICAL_MEASURED", measuredAngleDeg: 90.1);
        flywheel.AppendObservation(phys2, UserRole.Setup, "sess-2");
        flywheel.AppendObservation(MakeObservation("obs-sim-5", "SIM_DEMO"), UserRole.Operator, "sess-1");
        var physOtherDie = MakeObservation("obs-phys-other", "PHYSICAL_MEASURED", thicknessMm: 4.0, dieId: "DI-V32");
        flywheel.AppendObservation(physOtherDie, UserRole.Setup, "sess-2");

        var calibrated = flywheel.QueryPhysicalCalibrationRecords(materialId: "MAT-S235", thicknessMm: 3.0 + 5e-7, dieId: "DI-V24");
        Assert.Equal([phys1, phys2], calibrated);
        Assert.All(calibrated, r => Assert.Equal("PHYSICAL_MEASURED", r.Origin));

        Assert.Equal([phys1, phys2, physOtherDie], flywheel.QueryPhysicalCalibrationRecords());
        Assert.Equal(5, flywheel.ListObservations("SIM_DEMO").Count);
        Assert.Equal(8, flywheel.ListObservations().Count);
    }

    [Fact]
    public void ExportJsonl_EnforcesServiceRoleAuditsDenialsRoundTripsAll34FieldsBlocksLeaksAndAllowsTriggerMigrations()
    {
        var dbPath = NewTempDbPath();
        var store = new SqliteAtomicStore(SqliteDatabaseManager.OpenOrMigrate(dbPath));
        var flywheel = new BendObservationFlywheelStore(store);

        var recSim = MakeObservation("obs-exp-1", "SIM_DEMO", materialLot: null, measuredAngleDeg: null);
        var recPhys = MakeObservation("obs-exp-2", "PHYSICAL_MEASURED", materialLot: "LOT-77", measuredAngleDeg: 89.85);
        flywheel.AppendObservation(recSim, UserRole.Operator, "sess-op");
        flywheel.AppendObservation(recPhys, UserRole.Setup, "sess-su");

        Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, Assert.Throws<DomainException>(() => flywheel.ExportJsonl(UserRole.Operator, "sess-op")).ErrorCode);
        Assert.Equal(IpcProtocolV1.AuthRoleForbiddenCode, Assert.Throws<DomainException>(() => flywheel.ExportJsonl(UserRole.Setup, "sess-su")).ErrorCode);

        var lines = flywheel.ExportJsonl(UserRole.Service, "sess-svc").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.All(lines, l => Assert.Contains("\"ExportSchema\":\"PB_FLYWHEEL/1\"", l, StringComparison.Ordinal));
        Assert.Equal([recSim, recPhys], lines.Select(l => JsonSerializer.Deserialize<FlywheelExportRecordDto>(l, ContractJson.DefaultOptions)!).ToArray());

        var physOnlyLines = flywheel.ExportJsonl(UserRole.Service, "sess-svc", originFilter: "PHYSICAL_MEASURED").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(recPhys, JsonSerializer.Deserialize<FlywheelExportRecordDto>(Assert.Single(physOnlyLines), ContractJson.DefaultOptions));

        var exportAudits = store.ListAuditEntries().Where(a => a.Action == "ExportFlywheelJsonl").ToArray();
        Assert.Equal(
            [("Operator", IpcProtocolV1.AuthRoleForbiddenCode), ("Setup", IpcProtocolV1.AuthRoleForbiddenCode), ("Service", "COMMITTED"), ("Service", "COMMITTED")],
            exportAudits.Select(a => (a.ActorRole, a.OutcomeCode)).ToArray());

        string winLeak = string.Concat("C:", '\\', "Us", "ers", '\\', "admin", '\\', "part.dxf");
        string unixHomeLeak = string.Concat('/', "ho", "me", '/', "op", '/', "secret.json");
        string unixUsersLeak = string.Concat('/', "Us", "ers", '/', "op", '/', "part.json");
        foreach (var bad in new[]
        {
            recSim with { MaterialLot = winLeak }, recSim with { DatasetId = unixHomeLeak }, recSim with { ModelId = unixUsersLeak },
            recSim with { MachineId = "eng@factory.example" }, recSim with { MaterialGrade = "S235 pin=1234" },
            recSim with { PunchId = "PU-password-leak" }, recSim with { DieId = "DI-secret-01" }
        })
        {
            Assert.Equal(BendObservationFlywheelStore.RedactionViolationCode, Assert.Throws<DomainException>(() => flywheel.AppendObservation(bad, UserRole.Service, "sess-svc")).ErrorCode);
        }

        var migDb = NewTempDbPath();
        var ctxTriggerMig = SqliteDatabaseManager.OpenOrMigrate(migDb,
        [
            new SqliteMigrationStep(2, """
                CREATE TABLE mig_guard_test (id INTEGER PRIMARY KEY, label TEXT NOT NULL);
                CREATE TRIGGER trg_mig_guard_no_del BEFORE DELETE ON mig_guard_test
                BEGIN SELECT RAISE(ABORT, 'MIG_GUARD_IMMUTABLE'); END;
                """)
        ]);
        Assert.True(!ctxTriggerMig.IsReadOnlyFallback && ctxTriggerMig.SchemaVersion == 2);
        using (var migConn = SqliteDatabaseManager.OpenConnection(migDb, SqliteOpenMode.ReadWriteCreate, pooling: false))
        {
            using (var insMig = migConn.CreateCommand()) { insMig.CommandText = "INSERT INTO mig_guard_test(id, label) VALUES (1, 'ok');"; insMig.ExecuteNonQuery(); }
            using var delMig = migConn.CreateCommand();
            delMig.CommandText = "DELETE FROM mig_guard_test;";
            Assert.Contains("MIG_GUARD_IMMUTABLE", Assert.Throws<SqliteException>(() => delMig.ExecuteNonQuery()).Message, StringComparison.Ordinal);
        }

        Assert.Equal("INVALID_MIGRATION_SQL", Assert.Throws<DomainException>(() =>
            SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath(), [new SqliteMigrationStep(2, "CREATE TABLE t(x INT); END;")])).ErrorCode);
        Assert.Equal("INVALID_MIGRATION_SQL", Assert.Throws<DomainException>(() =>
            SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath(), [new SqliteMigrationStep(2, "CREATE TABLE t(x INT); END TRANSACTION;")])).ErrorCode);
        Assert.Equal("INVALID_MIGRATION_SQL", Assert.Throws<DomainException>(() =>
            SqliteDatabaseManager.OpenOrMigrate(NewTempDbPath(), [new SqliteMigrationStep(2, "CREATE TRIGGER fake; END; CREATE TRIGGER t BEFORE DELETE ON objects BEGIN SELECT 1; END;")])).ErrorCode);
    }
}
