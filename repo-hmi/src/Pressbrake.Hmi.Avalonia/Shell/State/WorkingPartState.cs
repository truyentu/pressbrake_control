using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed record CorrectionHistoryEntry(
    string BendId,
    string Reason,
    string Mode,
    double? MeasuredAngleDeg,
    double AngleCorrDeg,
    double DepthCorrMm,
    double? Y1CorrMm,
    double? Y2CorrMm,
    string? CopiedFromBendId,
    string? SetupFingerprint);

public sealed record BendListUndoRecord(
    string PartId,
    string ProfileCode,
    long PostRevision,
    string PostSignature,
    string PriorSelectedBendId,
    IReadOnlyList<WorkingBendState> PriorBends,
    IReadOnlyList<WorkingBendState> PostBends);

public sealed class WorkingPartState(
    string partId,
    string name,
    long inputRevision,
    long thicknessTicks,
    string materialId,
    string punchId,
    string dieId,
    List<WorkingBendState> bends,
    bool machineReady = true)
{
    private readonly Queue<string> _eventOrder = new(), _obsOrder = new();

    private static long ToTicks(double v, double scale)
        => !double.IsFinite(v)
            ? 0L
            : (long)Math.Round(Math.Clamp(v * scale, -9_999_999_999d, 9_999_999_999d), MidpointRounding.AwayFromZero);

    public string PartId { get; } = string.IsNullOrWhiteSpace(partId)
        ? throw new ArgumentException(null, nameof(partId)) : partId;
    public string Name { get; set; } = name;
    public bool IsUnnamed { get; set; }
    public long SavedRevision { get; set; }
    public long InputRevision { get; set; } = inputRevision;
    public long ThicknessTicks { get; set; } = thicknessTicks;
    public long SigmaTicks { get; set; } = 4_200;
    public string MaterialId { get; set; } = materialId;
    public string PunchId { get; set; } = punchId;
    public string DieId { get; set; } = dieId;
    public string PunchOrientation { get; set; } = "STANDARD";
    public string DieOrientation { get; set; } = "STANDARD";
    public string CounterMode { get; set; } = "OFF";
    public int CounterTarget { get; set; }
    public int CounterCurrent { get; set; }
    public bool CounterAutoReload { get; set; }
    public bool IsQuantityReachedPendingAck { get; set; }
    public BendListUndoRecord? LastListUndo { get; internal set; }
    public Dictionary<string, WorkingBendState> ArchivedStepParents { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, IReadOnlyList<string>> StepGroupBaselineSigs { get; } = new(StringComparer.Ordinal);
    public List<CorrectionHistoryEntry> CorrectionHistory { get; } = [];
    public HashSet<string> ConsumedObservationIds { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ProcessedCycleEvents { get; } = new(StringComparer.Ordinal);
    public List<WorkingBendState> Bends { get; } = bends ?? throw new ArgumentNullException(nameof(bends));
    public bool MachineReady { get; set; } = machineReady;

    public bool TryRecordCycleEvent(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId) || !ProcessedCycleEvents.Add(eventId)) return false;
        _eventOrder.Enqueue(eventId);
        while (_eventOrder.Count > 512) ProcessedCycleEvents.Remove(_eventOrder.Dequeue());
        return true;
    }

    public bool TryRecordObservation(string obsId)
    {
        if (string.IsNullOrWhiteSpace(obsId) || !ConsumedObservationIds.Add(obsId)) return false;
        _obsOrder.Enqueue(obsId);
        while (_obsOrder.Count > 512) ConsumedObservationIds.Remove(_obsOrder.Dequeue());
        return true;
    }

    public void ArchiveCorrection(CorrectionHistoryEntry entry)
    {
        if (CorrectionHistory.Count >= 256) CorrectionHistory.RemoveAt(0);
        CorrectionHistory.Add(entry);
    }

    public void InvalidateAllBends()
    {
        foreach (var b in Bends) b.ApplyScopedInvalidation();
    }

    internal WorkingPartState CopyMetaFrom(WorkingPartState? s)
    {
        if (s is null) return this;
        SigmaTicks = s.SigmaTicks;
        PunchOrientation = s.PunchOrientation;
        DieOrientation = s.DieOrientation;
        CounterMode = s.CounterMode;
        CounterTarget = s.CounterTarget;
        CounterCurrent = s.CounterCurrent;
        CounterAutoReload = s.CounterAutoReload;
        IsQuantityReachedPendingAck = s.IsQuantityReachedPendingAck;
        LastListUndo = s.LastListUndo;
        foreach (var kv in s.ArchivedStepParents) ArchivedStepParents[kv.Key] = kv.Value.Clone();
        foreach (var kv in s.StepGroupBaselineSigs) StepGroupBaselineSigs[kv.Key] = kv.Value.ToArray();
        CorrectionHistory.AddRange(s.CorrectionHistory);
        foreach (string obs in s._obsOrder) TryRecordObservation(obs);
        foreach (string ev in s._eventOrder) TryRecordCycleEvent(ev);
        return this;
    }

    public void SyncPartTools(ToolLibraryStore tools)
    {
        if (Bends.Count == 0) return;
        if (!tools.HasPunch(PunchId) || Bends.All(b => b.PunchId == Bends[0].PunchId) || Bends.All(b => b.PunchId != PunchId))
            PunchId = Bends.Select(b => b.PunchId).FirstOrDefault(id => tools.GetPunch(id) is { GeometryUsable: true }) ?? Bends[0].PunchId;
        if (!tools.HasDie(DieId) || Bends.All(b => b.DieId == Bends[0].DieId) || Bends.All(b => b.DieId != DieId))
            DieId = Bends.Select(b => b.DieId).FirstOrDefault(id => tools.GetDie(id) is { GeometryUsable: true }) ?? Bends[0].DieId;
    }

    public WorkingPartState Clone()
        => new WorkingPartState(
            PartId, Name, InputRevision, ThicknessTicks, MaterialId, PunchId, DieId,
            Bends.Select(b => b.Clone()).ToList(), MachineReady)
        { IsUnnamed = IsUnnamed, SavedRevision = SavedRevision }.CopyMetaFrom(this);

    public string ComputeSignature()
        => string.Concat(
            FormattableString.Invariant($"{PartId}|{Name}|{IsUnnamed}|{InputRevision}|{ThicknessTicks}|{SigmaTicks}|"),
            FormattableString.Invariant($"{MaterialId}|{PunchId}|{DieId}|{PunchOrientation}|{DieOrientation}|"),
            string.Join(';', Bends.Select(b => b.FormatSig())));

    public PartProgramDto ToDto(string lang)
    {
        string ep = Bends.Count > 0 && (Bends.All(b => b.PunchId == Bends[0].PunchId) || Bends.All(b => b.PunchId != PunchId))
            ? Bends[0].PunchId : PunchId;
        string ed = Bends.Count > 0 && (Bends.All(b => b.DieId == Bends[0].DieId) || Bends.All(b => b.DieId != DieId))
            ? Bends[0].DieId : DieId;
        bool valReq = Bends.Any(b =>
            b.CalculationStatus != CalculationStatus.CalculatedSim || !b.BendLengthEnabled || b.PunchId != ep || b.DieId != ed);
        var bendDtos = Bends.Select((b, i) => new BendStepDto(
            i + 1, b.AngleTicks / 10.0, b.BendLengthTicks / 100.0, b.XTicks / 100.0, b.RTicks / 100.0,
            b.Z1Ticks / 100.0, b.Z2Ticks / 100.0, b.OpeningTicks / 100.0, b.SpeedTicks / 100.0,
            b.DwellMs, b.AngleCorrectionDeg, b.DepthCorrectionMm, b.Y1IndepCorrMm, b.Y2IndepCorrMm,
            b.RepeatCount, b.StepGroupId, b.Calculation)).ToArray();
        return new(PartId, Name, SavedRevision, MaterialId, ThicknessTicks / 100.0, ep, ed, lang, valReq, bendDtos);
    }

    public static WorkingPartState FromDto(PartProgramDto d, long inputRev = 1, WorkingPartState? prevPart = null)
    {
        var prev = prevPart?.Bends;
        var bends = d.Bends.Select((b, i) => MapBendFromDto(b, i, d, prev is not null && i < prev.Count ? prev[i] : null)).ToList();
        bool ready = !d.ValidationRequired && bends.All(x =>
            x.CalculationStatus == CalculationStatus.CalculatedSim && x.BendLengthEnabled &&
            x.PunchId == d.PunchId && x.DieId == d.DieId);
        return new WorkingPartState(
            d.PartId, d.Name, inputRev, ToTicks(d.ThicknessMm, 100.0), d.MaterialId, d.PunchId, d.DieId, bends, ready)
        { SavedRevision = d.Revision }.CopyMetaFrom(prevPart);
    }

    private static WorkingBendState MapBendFromDto(BendStepDto b, int i, PartProgramDto d, WorkingBendState? o)
    {
        bool lenOn = o?.BendLengthEnabled ?? true;
        string bp = o?.PunchId ?? d.PunchId, bd = o?.DieId ?? d.DieId;
        bool okCalc = lenOn && bp == d.PunchId && bd == d.DieId;
        bool sameCorr = o is not null && o.AngleCorrectionDeg == b.AngleCorrectionDeg &&
            o.DepthCorrectionMm == b.DepthCorrectionMm && o.Y1IndepCorrMm == b.Y1IndepCorrMm && o.Y2IndepCorrMm == b.Y2IndepCorrMm;
        bool hasCorr = sameCorr ? o!.HasAngleCorrectionApplied
            : (b.AngleCorrectionDeg != 0 || b.DepthCorrectionMm != 0 || b.Y1IndepCorrMm is not null || b.Y2IndepCorrMm is not null);
        double? meas = sameCorr
            ? (o!.CopiedFromBendId is not null ? null : o.LastMeasuredAngleDeg)
            : (o is null && b.AngleCorrectionDeg != 0 ? Math.Round(b.TargetAngleDeg - b.AngleCorrectionDeg, 3) : null);
        return new WorkingBendState(
            o?.BendId ?? $"B-{i + 1}", ToTicks(b.TargetAngleDeg, 10.0), ToTicks(b.BendLengthMm, 100.0),
            ToTicks(b.BackgaugeXMm, 100.0), ToTicks(b.BackgaugeRMm, 100.0),
            ToTicks(b.FingerZ1Mm, 100.0), ToTicks(b.FingerZ2Mm, 100.0), bp, bd, o?.IsLocked ?? false)
        {
            PunchToolRevision = o?.PunchToolRevision ?? 1, DieToolRevision = o?.DieToolRevision ?? 1,
            CxTicks = o?.CxTicks ?? 0, CrTicks = o?.CrTicks ?? 0, Cz1Ticks = o?.Cz1Ticks ?? 0, Cz2Ticks = o?.Cz2Ticks ?? 0,
            OffsetTicks = o?.OffsetTicks ?? 0, OpeningTicks = ToTicks(b.OpeningMm, 100.0),
            SpeedTicks = ToTicks(b.SpeedMmPerSec, 100.0), DwellMs = b.DwellMs,
            RearRetractTicks = o?.RearRetractTicks ?? 500, ChangeSpeedDistTicks = o?.ChangeSpeedDistTicks ?? 500,
            RearRetractEnabled = o?.RearRetractEnabled ?? true, BendLengthEnabled = lenOn,
            DwellEnabled = o?.DwellEnabled ?? true, OpeningEnabled = o?.OpeningEnabled ?? true,
            ManualForceOverrideKn = o?.ManualForceOverrideKn, LastMeasuredAngleDeg = meas,
            ArchivedMeasuredAngleDeg = o?.ArchivedMeasuredAngleDeg, RepeatCount = b.RepeatCount,
            IsSkipped = o?.IsSkipped ?? false, StepGroupId = b.StepGroupId,
            AngleCorrectionDeg = b.AngleCorrectionDeg, DepthCorrectionMm = b.DepthCorrectionMm,
            Y1IndepCorrMm = b.Y1IndepCorrMm, Y2IndepCorrMm = b.Y2IndepCorrMm,
            HasAngleCorrectionApplied = hasCorr, CopiedFromBendId = sameCorr ? o!.CopiedFromBendId : null,
            AppliedSetupFingerprint = sameCorr ? o!.AppliedSetupFingerprint : null,
            BeamCorrectionMode = o?.BeamCorrectionMode ?? "COMMON_Y", ManualYTrimMm = o?.ManualYTrimMm ?? 0,
            ManualY1TrimMm = o?.ManualY1TrimMm ?? 0, ManualY2TrimMm = o?.ManualY2TrimMm ?? 0,
            ManualCrowningTrimMm = o?.ManualCrowningTrimMm ?? 0, PinchPointTrimMm = o?.PinchPointTrimMm ?? 0,
            PinchPointTrimSet = o?.PinchPointTrimSet ?? false, FingerStopKind = o?.FingerStopKind ?? "UNKNOWN",
            XMode = o?.XMode ?? "ABS", BeamMode = o?.BeamMode ?? "ANGLE_AIR",
            Calculation = okCalc ? b.Calculation : null,
            CalculationStatus = okCalc ? (b.Calculation?.Status ?? CalculationStatus.NeedsData) : CalculationStatus.NeedsData
        };
    }
}
