using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry;

namespace Pressbrake.Application;

public sealed partial class CoreApplicationService
{
    private sealed record PersistedRuntimeState(
        long SnapshotRevision, string LanguageCode, string OperatingMode, string? ActivePartId,
        bool HasTransportFault, string LastCyclePhase, long? LastCountedBoot, long? LastCountedSeq,
        IReadOnlyList<ActiveMessageDto> Messages);

    private sealed record LanguagePayload(string LanguageCode);
    private sealed record ModePayload(string Mode);
    private sealed record SetRolePayload(UserRole Role);
    private sealed record PartIdPayload(string PartId);
    private sealed record TransportCmdPayload(string Operation, string? ParametersJson = null);

    private sealed record AngleCorrectionPayload(
        string PartId, int BendIndex, string ObservationId, double MeasuredAngleDeg,
        string MeasuredLocation, double ObservedAppliedDepthMm);

    private sealed record AckMessagePayload(string MessageId);
    private sealed record TransferZonePayload(TransferZoneKind Zone);
    private sealed record TransferInspectCmdPayload(TransferZoneKind Zone, string RelativeFileName);

    private sealed record TransferExportCmdPayload(
        TransferZoneKind Zone, string PackageName, IReadOnlyList<string> SelectedKeys,
        bool IncludeDependenciesConsent = false, string Comment = "");

    private sealed record TransferImportCmdPayload(
        TransferZoneKind Zone, string RelativeFileName, IReadOnlyList<string>? SelectedKeys = null,
        IReadOnlyDictionary<string, TransferConflictDecision>? ConflictDecisions = null);

    private sealed record TransferImportDxfToolPayload(
        TransferZoneKind Zone, string RelativeFileName, string ToolKind, string ToolId, string Name,
        double? VOpeningMm = null, double RadiusMm = 0.0, double AngleDeg = 90.0);

    private sealed record BackupCreatePayload(string Name, string Comment = "");
    private sealed record BackupTargetPayload(string BackupId);
    private sealed record BackupApplyPayload(string BackupId, string MachineIdConfirmation);
    private sealed record BackupRollbackPayload(string? PreimageBackupId = null);
    private sealed record BackupDeletePayload(string BackupId, string NameConfirmation);
    private sealed record AuthProvisionPayload(string SetupPin, string ServicePin, string ServiceKeyToken);
    private sealed record AuthUnlockPayload(string Pin, string? ServiceKeyToken = null);
    private sealed record AuthChangePinPayload(UserRole TargetRole, string CurrentPin, string NewPin);
    private sealed record SwitchProfilePayload(string TargetProfile);
    private sealed record StatsResetPayload(string ConfirmationText);

    private sealed record LogsQueryPayload(
        int PageIndex = 0, int PageSize = EventCursorService.DefaultPageSize,
        string? SearchText = null, string? SeverityFilter = null,
        string? FromUtc = null, string? ToUtc = null);

    private sealed record LogsDeletePayload(long SequenceId, string ConfirmationText);
    private sealed record LogsRotatePayload(int KeepLatestUnprotectedCount = 0);

    private sealed record DemoParamsPayload(
        long ExpectedDemoRevision, string DemoLabel, string DemoTimeoutMs, string DemoModeEnum);

    private const string PlannedStationsKind = "PLANNED_STATIONS";

    private sealed record DeleteToolCmdPayload(string ToolId);
    private sealed record ExportToolStlCmdPayload(string ToolId, double LengthMm = 100.0, string HornSide = "NONE", string? FileName = null);
    private sealed record EvalStepToolCandCmdPayload(string? PartId = null, int StepNumber = 1, string Kind = "PUNCH", int? StationNumber = null);
    private sealed record AssignStepToolCmdPayload(
        string? PartId = null, int StepNumber = 1, string? PunchId = null, string? DieId = null,
        bool? PunchFlipped = null, string? HolderId = null, string? RiserId = null, int? StationNumber = null);
    private sealed record AddRemoveStationCmdPayload(
        string? PartId = null, string Operation = "ADD", int? StationNumber = null, string? PunchId = null,
        string? DieId = null, double? LengthMm = null, bool? FlippedOrientation = null,
        string? HolderId = null, string? RiserId = null);

    private sealed record ApplyRecDieCmdPayload(
        string? PartId = null, string DieId = "DIE-V16-85", string? MaterialCode = null, string? LotCode = null);
    private sealed record ListShopBdtCmdPayload(string? MaterialCode = null);
    private sealed record ListLotCalibCmdPayload(string? MaterialCode = null, int Limit = 50);

    private sealed record EvalPartPhysicsCmdPayload(
        string? PartId = null, string? MaterialCode = null, string? LotCode = null, string? DieIdOverride = null);
    private sealed record OneTrialJacobianCmdPayload(
        string? PartId = null, int BendIndex = 1, double MeasuredAngleBetaDeg = 90.0, string? ObservationId = null,
        string? MaterialCode = null, string? LotCode = null, double? PreviousTrialDepthYMm = null,
        double? PreviousMeasuredAngleBetaDeg = null, bool PersistToSqlite = true);
    private sealed record PlanBumpCmdPayload(
        double InnerRadiusMm = 100.0, double TotalIncludedBetaDeg = 90.0, double ThicknessMm = 2.0,
        double BendLengthMm = 1000.0, double DieOpeningVMm = 16.0, double? KFactor = null,
        string MaterialCode = "S235JR", double MaxSagittaErrMm = 0.20);
    private sealed record PlanHemCmdPayload(
        string HemKind = "CLOSED_HEM", double ThicknessMm = 2.0, double BendLengthMm = 1000.0,
        string MaterialCode = "S235JR", double PreBendDieOpeningVMm = 16.0, double InnerGapMm = 0.0,
        double KHem = HemmingAndBumpPlanner.DefaultHemKFactor);

    private sealed record QuitConfirmPayload(string TicketId);

    private static MachineProfileState BuildProfileState(string machineId, MachineProfileKind kind, long rev)
    {
        var datum = new AxisDatum(100.0, 0.0, -1);
        return kind == MachineProfileKind.SingleY
            ? MachineProfileState.CreateDefaultSingleY(machineId) with
                { ProfileRevision = rev, LeftDatum = datum, RightDatum = null }
            : MachineProfileState.CreateDefaultDualY1Y2(machineId) with
                { ProfileRevision = rev, LeftDatum = datum, RightDatum = datum };
    }

    private static MachineProfileState FromProfileDto(MachineProfileDto d)
        => new(
            d.MachineId, d.Kind, d.ProfileRevision, d.MaxForceTon, d.BedLengthMm, d.ActiveAxes,
            d.DatumY0LeftMm.HasValue && d.DatumD0LeftMm.HasValue && d.SignLeft.HasValue
                ? new AxisDatum(d.DatumY0LeftMm.Value, d.DatumD0LeftMm.Value, d.SignLeft.Value)
                : null,
            d.DatumY0RightMm.HasValue && d.DatumD0RightMm.HasValue && d.SignRight.HasValue
                ? new AxisDatum(d.DatumY0RightMm.Value, d.DatumD0RightMm.Value, d.SignRight.Value)
                : null);

    private RenderSceneDto BuildSceneForPart(
        PartProgramDto part, PunchSnapshot punch, DieSnapshot die, long sceneRev)
    {
        var s = part.Bends[0];
        double ang = s.Calculation is { Status: CalculationStatus.CalculatedSim, UnloadedAngleDeg: double ua }
            ? ua : Math.Clamp(s.TargetAngleDeg, 1.0, 180.0);
        double pen = s.Calculation is { Status: CalculationStatus.CalculatedSim, PenetrationDepthMm: double pd }
            ? pd : 0.0;
        static double? ClampFinger(double z)
            => z >= 0.0 && z <= SimulationSceneRequest.MaxDimensionMm ? z : null;
        return SimulationSceneBuilder.BuildScene(new SimulationSceneRequest(
            sceneRev, _profile, punch, die, part.ThicknessMm, s.BendLengthMm, 50.0,
            Math.Max(20.0, s.BackgaugeXMm > 0.0 ? s.BackgaugeXMm : 50.0),
            ang, pen, s.OpeningMm, s.BackgaugeXMm, s.BackgaugeRMm,
            ClampFinger(s.FingerZ1Mm), ClampFinger(s.FingerZ2Mm)));
    }

    private static bool TryParseOptionalCmd<T>(
        string? json, T fallback, [NotNullWhen(true)] out T? value) where T : class
    {
        if (string.IsNullOrWhiteSpace(json) || json.AsSpan().Trim().SequenceEqual("{}"))
        {
            value = fallback;
            return true;
        }
        return TryParseCmd(json, out value);
    }

    private static bool TryParseCmd<T>(string? json, [NotNullWhen(true)] out T? value) where T : class
    {
        value = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try { value = JsonSerializer.Deserialize<T>(json, CmdJson); return value is not null; }
        catch { return false; }
    }

    private static string ToJson<T>(T value) => JsonSerializer.Serialize(value, ContractJson.DefaultOptions);
    private static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions)!;

    private static BendSnapshot ToDomainBend(string bendId, BendStepDto s)
        => new(
            bendId, s.TargetAngleDeg, s.BendLengthMm, s.BackgaugeXMm, s.BackgaugeRMm,
            s.FingerZ1Mm, s.FingerZ2Mm, s.OpeningMm, s.SpeedMmPerSec, s.DwellMs,
            s.AngleCorrectionDeg, s.DepthCorrectionMm, s.Y1IndepCorrMm, s.Y2IndepCorrMm,
            s.RepeatCount, s.StepGroupId, null, s.Calculation);

    private static string SerializeRuntimeState(
        long snapRev, string lang, string mode, string? activePartId, bool fault,
        string cyclePhase, (long Boot, long Seq)? counted, IReadOnlyList<ActiveMessageDto> msgs)
        => ToJson(new PersistedRuntimeState(
            snapRev, lang, mode, activePartId, fault, cyclePhase, counted?.Boot, counted?.Seq, msgs));

    private static string UtcNowIso() => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);

    private static void UpsertObject(
        SqliteConnection conn, string kind, string id, long rev, string json, string utc)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            "INSERT INTO objects (object_kind, object_id, revision, payload_json, updated_utc) " +
            "VALUES ($k, $i, $r, $p, $u) ON CONFLICT(object_kind, object_id) DO UPDATE SET " +
            "revision = excluded.revision, payload_json = excluded.payload_json, updated_utc = excluded.updated_utc;";
        cmd.Parameters.AddWithValue("$k", kind);
        cmd.Parameters.AddWithValue("$i", id);
        cmd.Parameters.AddWithValue("$r", rev);
        cmd.Parameters.AddWithValue("$p", json);
        cmd.Parameters.AddWithValue("$u", utc);
        cmd.ExecuteNonQuery();
    }
}
