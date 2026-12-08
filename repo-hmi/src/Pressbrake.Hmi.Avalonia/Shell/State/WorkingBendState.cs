using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed class WorkingBendState
{
    private static readonly string[] FieldOrder =
    [
        "Angle", "BendLength", "X", "R", "Z1", "Z2",
        "CX", "CR", "CZ1", "CZ2", "Offset", "Opening",
        "Speed", "Dwell", "RearRetract", "ChangeSpeedDist"
    ];

    private readonly long[] _t = new long[16];

    public WorkingBendState(
        string bendId,
        long angleTicks,
        long lengthTicks,
        long xTicks,
        long rTicks = 0,
        long z1Ticks = 15_000,
        long z2Ticks = 35_000,
        string punchId = "PUNCH-STD-86",
        string dieId = "DIE-V24-88",
        bool isLocked = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bendId);
        BendId = bendId;
        _t[0] = angleTicks;
        _t[1] = lengthTicks;
        _t[2] = xTicks;
        _t[3] = rTicks;
        _t[4] = z1Ticks;
        _t[5] = z2Ticks;
        _t[11] = 2_500;
        _t[12] = 1_000;
        _t[13] = 200;
        _t[14] = 500;
        _t[15] = 500;
        PunchId = punchId;
        DieId = dieId;
        IsLocked = isLocked;
    }

    public string BendId { get; }
    public long AngleTicks { get => _t[0]; set => _t[0] = value; }
    public long BendLengthTicks { get => _t[1]; set => _t[1] = value; }
    public long XTicks { get => _t[2]; set => _t[2] = value; }
    public long RTicks { get => _t[3]; set => _t[3] = value; }
    public long Z1Ticks { get => _t[4]; set => _t[4] = value; }
    public long Z2Ticks { get => _t[5]; set => _t[5] = value; }
    public long CxTicks { get => _t[6]; set => _t[6] = value; }
    public long CrTicks { get => _t[7]; set => _t[7] = value; }
    public long Cz1Ticks { get => _t[8]; set => _t[8] = value; }
    public long Cz2Ticks { get => _t[9]; set => _t[9] = value; }
    public long OffsetTicks { get => _t[10]; set => _t[10] = value; }
    public long OpeningTicks { get => _t[11]; set => _t[11] = value; }
    public long SpeedTicks { get => _t[12]; set => _t[12] = value; }
    public int DwellMs { get => (int)_t[13]; set => _t[13] = value; }
    public long RearRetractTicks { get => _t[14]; set => _t[14] = value; }
    public long ChangeSpeedDistTicks { get => _t[15]; set => _t[15] = value; }
    public bool RearRetractEnabled { get; set; } = true;
    public bool BendLengthEnabled { get; set; } = true;
    public bool DwellEnabled { get; set; } = true;
    public bool OpeningEnabled { get; set; } = true;
    public double? ManualForceOverrideKn { get; set; }
    public double? LastMeasuredAngleDeg { get; set; }
    public double? ArchivedMeasuredAngleDeg { get; set; }
    public int RepeatCount { get; set; } = 1;
    public bool IsSkipped { get; set; }
    public string? StepGroupId { get; set; }
    public double AngleCorrectionDeg { get; set; }
    public double DepthCorrectionMm { get; set; }
    public double? Y1IndepCorrMm { get; set; }
    public double? Y2IndepCorrMm { get; set; }
    public bool HasAngleCorrectionApplied { get; set; }
    public string? CopiedFromBendId { get; set; }
    public string? AppliedSetupFingerprint { get; set; }
    public string BeamCorrectionMode { get; set; } = "COMMON_Y";
    public double ManualYTrimMm { get; set; }
    public double ManualY1TrimMm { get; set; }
    public double ManualY2TrimMm { get; set; }
    public double ManualCrowningTrimMm { get; set; }
    public double PinchPointTrimMm { get; set; }
    public bool PinchPointTrimSet { get; set; }
    public string FingerStopKind { get; set; } = "UNKNOWN";
    public string XMode { get; set; } = "ABS";
    public string BeamMode { get; set; } = "ANGLE_AIR";
    public BendCalculationDto? Calculation { get; set; }
    public string PunchId { get; set; }
    public string DieId { get; set; }
    public long PunchToolRevision { get; set; } = 1;
    public long DieToolRevision { get; set; } = 1;
    public bool IsLocked { get; set; }
    public CalculationStatus CalculationStatus { get; set; } = CalculationStatus.CalculatedSim;

    public long GetTicks(string fieldId)
    {
        int i = Array.IndexOf(FieldOrder, fieldId);
        return i >= 0 ? _t[i] : throw new ArgumentOutOfRangeException(nameof(fieldId));
    }

    public void SetTicks(string fieldId, long v)
    {
        int i = Array.IndexOf(FieldOrder, fieldId);
        if (i < 0) throw new ArgumentOutOfRangeException(nameof(fieldId));
        _t[i] = v;
    }

    public bool IsFieldEnabled(string fieldId) => fieldId switch
    {
        "BendLength" or "ForceOverride" => BendLengthEnabled,
        "RearRetract" => RearRetractEnabled,
        "Opening" => OpeningEnabled,
        "Dwell" => DwellEnabled,
        _ => true
    };

    public void ApplyScopedInvalidation()
    {
        CalculationStatus = CalculationStatus.Stale;
        Calculation = null;
        ManualForceOverrideKn = null;
        if (LastMeasuredAngleDeg is not null)
        {
            ArchivedMeasuredAngleDeg = LastMeasuredAngleDeg;
            LastMeasuredAngleDeg = null;
        }
        AngleCorrectionDeg = 0;
        DepthCorrectionMm = 0;
        Y1IndepCorrMm = null;
        Y2IndepCorrMm = null;
        HasAngleCorrectionApplied = false;
        CopiedFromBendId = null;
        AppliedSetupFingerprint = null;
    }

    public void ApplyFieldEditInvalidation(string fieldId)
    {
        if (fieldId is "BendLength" or "Offset" or "Angle") ApplyScopedInvalidation();
        else { Calculation = null; CalculationStatus = CalculationStatus.Stale; }
    }

    public WorkingBendState CloneForInsert(string newBendId)
        => new(newBendId, _t[0], _t[1], _t[2], _t[3], _t[4], _t[5], PunchId, DieId)
        {
            PunchToolRevision = PunchToolRevision, DieToolRevision = DieToolRevision,
            OffsetTicks = OffsetTicks, OpeningTicks = OpeningTicks, SpeedTicks = SpeedTicks,
            DwellMs = DwellMs, RearRetractTicks = RearRetractTicks, ChangeSpeedDistTicks = ChangeSpeedDistTicks,
            RearRetractEnabled = RearRetractEnabled, BendLengthEnabled = BendLengthEnabled,
            DwellEnabled = DwellEnabled, OpeningEnabled = OpeningEnabled,
            FingerStopKind = FingerStopKind, XMode = XMode, BeamMode = BeamMode,
            RepeatCount = 1, IsSkipped = false, CalculationStatus = CalculationStatus.Stale
        };

    public WorkingBendState Clone()
    {
        var c = new WorkingBendState(BendId, _t[0], _t[1], _t[2], _t[3], _t[4], _t[5], PunchId, DieId, IsLocked)
        {
            PunchToolRevision = PunchToolRevision, DieToolRevision = DieToolRevision,
            CalculationStatus = CalculationStatus, RearRetractEnabled = RearRetractEnabled,
            BendLengthEnabled = BendLengthEnabled, DwellEnabled = DwellEnabled, OpeningEnabled = OpeningEnabled,
            ManualForceOverrideKn = ManualForceOverrideKn, LastMeasuredAngleDeg = LastMeasuredAngleDeg,
            ArchivedMeasuredAngleDeg = ArchivedMeasuredAngleDeg, RepeatCount = RepeatCount,
            IsSkipped = IsSkipped, StepGroupId = StepGroupId, AngleCorrectionDeg = AngleCorrectionDeg,
            DepthCorrectionMm = DepthCorrectionMm, Y1IndepCorrMm = Y1IndepCorrMm, Y2IndepCorrMm = Y2IndepCorrMm,
            HasAngleCorrectionApplied = HasAngleCorrectionApplied, CopiedFromBendId = CopiedFromBendId,
            AppliedSetupFingerprint = AppliedSetupFingerprint, BeamCorrectionMode = BeamCorrectionMode,
            ManualYTrimMm = ManualYTrimMm, ManualY1TrimMm = ManualY1TrimMm, ManualY2TrimMm = ManualY2TrimMm,
            ManualCrowningTrimMm = ManualCrowningTrimMm, PinchPointTrimMm = PinchPointTrimMm,
            PinchPointTrimSet = PinchPointTrimSet, FingerStopKind = FingerStopKind,
            XMode = XMode, BeamMode = BeamMode, Calculation = Calculation
        };
        Array.Copy(_t, c._t, _t.Length);
        return c;
    }

    internal string FormatSig()
        => string.Concat(
            FormattableString.Invariant($"{BendId}:{string.Join(':', _t)}:{PunchId}@{PunchToolRevision}:{DieId}@{DieToolRevision}:"),
            FormattableString.Invariant($"{IsLocked}:{RepeatCount}:{IsSkipped}:{StepGroupId}:{RearRetractEnabled}:{BendLengthEnabled}:"),
            FormattableString.Invariant($"{DwellEnabled}:{OpeningEnabled}:{ManualForceOverrideKn}:{LastMeasuredAngleDeg}:"),
            FormattableString.Invariant($"{AngleCorrectionDeg}:{DepthCorrectionMm}:{Y1IndepCorrMm}:{Y2IndepCorrMm}:"),
            FormattableString.Invariant($"{HasAngleCorrectionApplied}:{CopiedFromBendId}:{BeamCorrectionMode}:{ManualYTrimMm}:"),
            FormattableString.Invariant($"{ManualY1TrimMm}:{ManualY2TrimMm}:{ManualCrowningTrimMm}:{PinchPointTrimSet}:"),
            FormattableString.Invariant($"{PinchPointTrimMm}:{FingerStopKind}"));
}
