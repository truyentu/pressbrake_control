using System.Security.Cryptography;
using System.Text;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Xunit;

namespace Pressbrake.Domain.Tests;

public sealed class DomainAggregatesTests
{
    private static MaterialSnapshot SampleMaterial(string id = "mat-ss400", string name = "SS400", bool systemDefault = true)
        => new(id, name, 1, 400.0, 205.0, 0.44, !systemDefault, systemDefault, "DEMO");
    private static PunchSnapshot SamplePunch(string id = "punch-88", long rev = 1, double angle = 88.0, double height = 120.0)
        => new(id, "P88-R1", rev, height, 1.0, angle, 50.0, true, "CATALOG");
    private static DieSnapshot SampleDie(string id = "die-v16", long rev = 1, double angle = 88.0, double height = 60.0)
        => new(id, "V16-88", rev, 16.0, height, 2.0, angle, 80.0, true, "CATALOG");
    private static BendSnapshot SampleBend(string id = "bend-1", double angle = 90.0)
        => new(id, angle, 500.0, 40.0, 0.0, 100.0, 400.0, 50.0, 10.0, 200);
    private static BendCalculationDto ValidSimCalc(double? crowningMm = null)
        => new(CalculationStatus.CalculatedSim, 90.0, 3.25, 103.25, 103.25, crowningMm, null, []);

    [Fact]
    public void RequestKey_And_ReceiptEvaluator_EnforceDeterministicSha256AndIdempotencyPrecedence()
    {
        var key1 = RequestKey.Create("tok-01", "part:P1", "SavePart", "{\"rev\":1}");
        var expectedHex = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("SavePart\n{\"rev\":1}")));
        Assert.True(key1.RequestDigest == $"sha256:{expectedHex}" && key1 == RequestKey.Create("tok-01", "part:P1", "SavePart", "{\"rev\":1}"));
        Assert.Equal(RequestKey.Create("tok-02", "part:P1", "Ping", null).RequestDigest, RequestKey.Create("tok-02", "part:P1", "Ping", "").RequestDigest);
        Assert.Throws<DomainException>(() => RequestKey.Create(" ", "part:P1", "SavePart", "{}"));

        Assert.Equal(ReceiptDecisionKind.ProceedNew, ReceiptEvaluator.Evaluate(key1, 4, 4, null).Kind);
        var conflict = ReceiptEvaluator.Evaluate(key1, currentRevision: 5, expectedRevision: 4, existingForToken: null);
        Assert.True(conflict.Kind == ReceiptDecisionKind.RevisionConflict && conflict.ErrorCode == IpcProtocolV1.RevisionConflictCode);

        var savedReceipt = new OperationReceipt("tok-01", OperationOutcome.Committed, 4, 5, key1.RequestDigest);
        var replay = ReceiptEvaluator.Evaluate(key1, currentRevision: 9, expectedRevision: 4, existingForToken: savedReceipt);
        Assert.True(replay.Kind == ReceiptDecisionKind.IdempotentReplay && replay.ErrorCode is null && replay.ReplayReceipt == savedReceipt);

        var mismatch = ReceiptEvaluator.Evaluate(RequestKey.Create("tok-01", "part:P1", "SavePart", "{\"rev\":2}"), 4, 4, savedReceipt);
        Assert.True(mismatch.Kind == ReceiptDecisionKind.TokenDigestMismatch && mismatch.ErrorCode == IpcProtocolV1.TokenDigestMismatchCode);
    }

    [Fact]
    public void ReturnTicket_ResolveSurvivingBendId_SelectsExactOrNearestSurvivor_NeverByScrollIndex()
    {
        var prior = new[] { "b1", "b2", "b3", "b4" };
        var ticketMid = new ReturnTicket("PB03", "P1", "b2", MachineProfileKind.SingleY, 3, ScrollIndex: 0, "Angle", "90.5");
        Assert.Null(ticketMid.ResolveSurvivingBendId([], prior));
        Assert.Equal("b2", ticketMid.ResolveSurvivingBendId(["b4", "b3", "b2", "b1"], prior));
        Assert.Equal("b3", ticketMid.ResolveSurvivingBendId(["b1", "b3", "b4"], prior));
        Assert.Equal("b1", ticketMid.ResolveSurvivingBendId(["b1", "b4"], prior));
        Assert.Equal("b2", (ticketMid with { BendId = "b1", ScrollIndex = 1 }).ResolveSurvivingBendId(["b2", "b3"], prior));
        Assert.Equal("b3", (ticketMid with { BendId = "b4", ScrollIndex = 0 }).ResolveSurvivingBendId(["b1", "b2", "b3"], prior));
        Assert.Equal("b2", (ticketMid with { BendId = "b99", ScrollIndex = 2 }).ResolveSurvivingBendId(["b2", "b3", "b4"], prior));
    }

    [Fact]
    public void MachineProfileState_EnforcesAxisDatumIntegrity_SingleYRestrictions_AndSwitchGates()
    {
        var single = MachineProfileState.CreateDefaultSingleY("M-01");
        var dual = MachineProfileState.CreateDefaultDualY1Y2("M-01");
        Assert.True(single.MaxForceTon == 6.0 && dual.MaxForceTon == 12.0 && single == (single with { ActiveAxes = ["Y1", "X", "R", "Z1", "Z2"] }));
        Assert.Throws<NotSupportedException>(() => ((IList<string>)single.ActiveAxes)[0] = "HACK");

        Assert.Equal("INVALID_DATUM_SIGN", Assert.Throws<DomainException>(() => new AxisDatum(100.0, 0.0, 0)).ErrorCode);
        Assert.Equal("INVALID_DATUM_SIGN", Assert.Throws<DomainException>(() => new AxisDatum(100.0, 0.0, 1) with { Sign = 2 }).ErrorCode);
        Assert.Throws<DomainException>(() => new AxisDatum(double.NaN, 0.0, 1));
        Assert.Equal("SINGLE_Y_RIGHT_DATUM_FORBIDDEN", Assert.Throws<DomainException>(() => single with { RightDatum = new AxisDatum(100.0, 0.0, 1) }).ErrorCode);
        Assert.Equal("SINGLE_Y_AXIS_FORBIDDEN", Assert.Throws<DomainException>(() => single with { ActiveAxes = ["Y1", "Y2", "X"] }).ErrorCode);
        Assert.Throws<DomainException>(() => dual with { ActiveAxes = ["Y1", "X", "X"] });
        Assert.Throws<DomainException>(() => dual with { Kind = MachineProfileKind.Unknown });

        var calibratedDual = dual with { LeftDatum = new AxisDatum(100.0, 0.0, -1), RightDatum = new AxisDatum(100.2, 0.0, 1) };
        Assert.Equal("SINGLE_Y_RIGHT_DATUM_FORBIDDEN", Assert.Throws<DomainException>(() => calibratedDual with { Kind = MachineProfileKind.SingleY }).ErrorCode);
        Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, Assert.Throws<DomainException>(() => calibratedDual.SwitchProfile(MachineProfileKind.SingleY, false, false)).ErrorCode);
        Assert.Equal("DOMAIN_OPEN_OPERATION_ACTIVE", Assert.Throws<DomainException>(() => calibratedDual.SwitchProfile(MachineProfileKind.SingleY, true, true)).ErrorCode);

        var noOp = calibratedDual.SwitchProfile(MachineProfileKind.DualY1Y2, true, false);
        Assert.True(!noOp.InvalidatedReady && noOp.Profile == calibratedDual);
        var switched = calibratedDual.SwitchProfile(MachineProfileKind.SingleY, true, false);
        Assert.True(switched.InvalidatedReady && switched.Profile.ProfileRevision == 2 && switched.Profile.MaxForceTon == 6.0);
        Assert.True(switched.Profile.LeftDatum?.Sign == -1 && switched.Profile.RightDatum is null && switched.Profile.ToDto().DatumY0RightMm is null);
    }

    [Fact]
    public void MaterialAndTools_EnforceConflictingFlags_SystemProtection_AndScopedAtomicReplace()
    {
        var m1 = SampleMaterial("mat-1", "SS400");
        Assert.True(!m1.HasSameIdentity(SampleMaterial("mat-2", "SS400")) && m1.HasSameIdentity(m1 with { Name = "SS400-R" }));
        Assert.Equal("MATERIAL_CONFLICTING_FLAGS", Assert.Throws<DomainException>(() => new MaterialSnapshot("m-x", "X", 1, 400, 200, 0.4, true, true, "DEMO")).ErrorCode);
        Assert.Equal("MATERIAL_CONFLICTING_FLAGS", Assert.Throws<DomainException>(() => m1 with { IsCustom = true }).ErrorCode);

        var sysAgg = new MaterialAggregate(m1);
        Assert.Equal("MATERIAL_SYSTEM_DEFAULT_PROTECTED", Assert.Throws<DomainException>(sysAgg.EnsureDeletable).ErrorCode);
        sysAgg.EditWork("Edited", 420.0, 205.0, 0.42);
        Assert.Equal("MATERIAL_SYSTEM_DEFAULT_PROTECTED", Assert.Throws<DomainException>(() => sysAgg.CommitSave(1)).ErrorCode);

        var customAgg = sysAgg.CloneAsCustom("mat-custom-1", "SS400 Lot B");
        customAgg.EditWork("SS400 Lot B+", 430.0, 206.0, 0.45);
        customAgg.DiscardWork();
        Assert.True(!customAgg.IsDirty && customAgg.Work.Name == "SS400 Lot B");
        customAgg.EditWork("SS400 Lot B2", 435.0, 206.0, 0.45);
        Assert.Equal(IpcProtocolV1.RevisionConflictCode, Assert.Throws<DomainException>(() => customAgg.CommitSave(99)).ErrorCode);
        Assert.True(customAgg.CommitSave(1).ToDto().Revision == 2 && !customAgg.IsDirty);

        var dxfPunch = PunchSnapshot.CreateDxfDraft("p-dxf", "Imported Punch");
        Assert.Equal(2, dxfPunch.NextRevision(1).Revision);
        Assert.Equal("REPLACE_FILTER_EMPTY", Assert.Throws<DomainException>(() => new ScopedToolReplaceFilter(null, null, null)).ErrorCode);

        var pA = new PartAggregate(new SavedPartSnapshot("pA", "A", 1, 3.0, m1, SamplePunch("p-old", 1, 88.0, 120.0), SampleDie("d-old", 1, 88.0, 60.0), "VI", [SampleBend()]));
        var pB = new PartAggregate(new SavedPartSnapshot("pB", "B", 1, 3.0, m1, SamplePunch("p-old", 1, 88.0, 130.0), SampleDie("d-old", 1, 88.0, 65.0), "VI", [SampleBend()]));
        var pOther = new PartAggregate(new SavedPartSnapshot("pC", "C", 1, 3.0, m1, SamplePunch("p-keep", 1, 60.0, 90.0), SampleDie("d-keep", 1, 60.0, 50.0), "VI", [SampleBend()]));
        var filter = new ScopedToolReplaceFilter("p-old", 88.0, 120.0);
        var nextPunch = SamplePunch("p-new", 1, 88.0, 125.0);

        Assert.Equal("REPLACE_TARGET_NOT_USABLE", Assert.Throws<DomainException>(() => ScopedToolReplacer.ReplacePunchAtomic([pA], filter, dxfPunch)).ErrorCode);
        Assert.Equal("REPLACE_SAME_TOOL", Assert.Throws<DomainException>(() => ScopedToolReplacer.ReplacePunchAtomic([pA], filter, SamplePunch("p-old"))).ErrorCode);

        pB.UpdateThickness(4.0);
        Assert.Equal("REPLACE_PART_DIRTY_CONFLICT", Assert.Throws<DomainException>(() => ScopedToolReplacer.ReplacePunchAtomic([pA, pB, pOther], filter, nextPunch)).ErrorCode);
        Assert.True(!pA.IsDirty && pA.PinnedPunch.PunchId == "p-old");

        pB.DiscardWorkCopy();
        Assert.Equal(2, ScopedToolReplacer.ReplacePunchAtomic([pA, pB, pOther], filter, nextPunch));
        Assert.True(pA.PinnedPunch.PunchId == "p-new" && pB.PinnedPunch.PunchId == "p-new" && pOther.PinnedPunch.PunchId == "p-keep");
        pA.CommitSave(1); pB.CommitSave(1);
        Assert.Equal(2, ScopedToolReplacer.ReplaceDieAtomic([pA, pB, pOther], new ScopedToolReplaceFilter("d-old", 88.0, 60.0), SampleDie("d-new")));
        Assert.True(pA.PinnedDie.DieId == "d-new" && pOther.PinnedDie.DieId == "d-keep");
    }

    [Fact]
    public void PartAggregate_EnforcesImmutability_ProfileSaveSafety_CalcInvariants_AndCacheScrub()
    {
        var saved = new SavedPartSnapshot("part-01", "Bracket", 1, 3.0, SampleMaterial(), SamplePunch(), SampleDie(), "VI", [SampleBend("b1", 90.0), SampleBend("b2", 120.0)], SavedProfileRevision: 2);
        var part = new PartAggregate(saved, boundProfileRevision: 2);
        Assert.Throws<NotSupportedException>(() => ((IList<BendSnapshot>)saved.Bends)[0] = SampleBend("hack"));
        Assert.Throws<NotSupportedException>(() => ((IList<BendSnapshot>)part.Bends)[0] = SampleBend("hack"));

        Assert.Equal("CROWNING_NOT_APPLICABLE_MVP", Assert.Throws<DomainException>(() => part.TryAttachCalculation("b1", part.InputRevision, 2, ValidSimCalc(0.2))).ErrorCode);
        Assert.Equal("INVALID_CALCULATION_STATUS", Assert.Throws<DomainException>(() => part.TryAttachCalculation("b1", part.InputRevision, 2, new(CalculationStatus.Unknown, null, null, null, null, null, null, []))).ErrorCode);
        Assert.Equal("INVALID_CALCULATED_SIM_PAYLOAD", Assert.Throws<DomainException>(() => part.TryAttachCalculation("b1", part.InputRevision, 2, new(CalculationStatus.CalculatedSim, null, 0.0, null, null, null, null, []))).ErrorCode);

        Assert.True(!part.TryAttachCalculation("b1", 99, 2, ValidSimCalc()) && part.TryAttachCalculation("b1", part.InputRevision, 2, ValidSimCalc()) && part.TryAttachCalculation("b2", part.InputRevision, 2, ValidSimCalc()));
        part.MarkSimulationReady(2);
        Assert.True(part.TryAttachCalculation("b2", part.InputRevision, 2, new(CalculationStatus.OutOfDomain, null, null, null, null, null, null, ["OUT"])));
        Assert.True(!part.MachineReady && part.ValidationRequired);

        Assert.True(part.TryAttachCalculation("b2", part.InputRevision, 2, ValidSimCalc()));
        part.MarkSimulationReady(2);
        long revBefore = part.InputRevision;
        part.SetLanguageHint("EN"); part.SelectBend("b2");
        Assert.True(part.InputRevision == revBefore && !part.IsDirty && part.MachineReady);

        var dirtyTpl = SampleBend("tpl") with { AngleCorrectionDeg = -1.5, DepthCorrectionMm = 0.12, Y1IndepCorrMm = 0.05, RepeatCount = 4, StepGroupId = "grp-1", ConsumedObservationId = "obs-1", Calculation = ValidSimCalc() };
        part.InsertBend(1, "b-ins", dirtyTpl);
        Assert.True(part.Bends[1].Calculation is null && part.Bends[1].ConsumedObservationId is null && part.Bends[1].DepthCorrectionMm == 0.0 && part.Bends[1].RepeatCount == 1 && part.Bends[1].StepGroupId is null);
        part.SelectBend("b-ins"); part.DeleteBend("b-ins");
        Assert.Equal("b2", part.SelectedBendId);

        var partCorr = new PartAggregate(new SavedPartSnapshot("p2", "P2", 1, 3.0, SampleMaterial(), SamplePunch(), SampleDie(), "VI", [dirtyTpl with { BendId = "c1", Calculation = ValidSimCalc() }]));
        partCorr.CopyBend("c1", "c2");
        Assert.True(partCorr.Bends[1].RepeatCount == 1 && partCorr.Bends[1].StepGroupId is null && partCorr.Bends[1].DepthCorrectionMm == 0.0);
        partCorr.UpdateBendParameters("c1", targetAngleDeg: 85.0);
        Assert.True(partCorr.Bends[0].AngleCorrectionDeg == 0.0 && partCorr.Bends[0].DepthCorrectionMm == 0.0 && partCorr.Bends[0].ConsumedObservationId is null && partCorr.Bends[0].Calculation!.Status == CalculationStatus.Stale);
        partCorr.DeleteBend("c2");
        Assert.Equal("PART_MIN_ONE_BEND", Assert.Throws<DomainException>(() => partCorr.DeleteBend("c1")).ErrorCode);

        part.DiscardWorkCopy();
        Assert.True(part.TryAttachCalculation("b1", part.InputRevision, 2, ValidSimCalc()) && part.TryAttachCalculation("b2", part.InputRevision, 2, ValidSimCalc()));
        var committed = part.CommitSave(1);
        Assert.True(committed.SavedProfileRevision == 2 && new PartAggregate(committed, boundProfileRevision: 3).ValidationRequired);
        part.InvalidateForProfileChange(3);
        part.DiscardWorkCopy();
        Assert.True(part.ValidationRequired && part.Bends.All(b => b.Calculation!.Status == CalculationStatus.Stale));
        Assert.Equal("PART_VALIDATION_REQUIRED", Assert.Throws<DomainException>(() => part.MarkSimulationReady(3)).ErrorCode);

        part.ReplacePunch(PunchSnapshot.CreateDxfDraft("p-draft", "Draft"));
        Assert.True(part.TryAttachCalculation("b1", part.InputRevision, 3, ValidSimCalc()) && part.TryAttachCalculation("b2", part.InputRevision, 3, ValidSimCalc()) && part.ValidationRequired);
        Assert.Throws<DomainException>(() => part.MarkSimulationReady(3));
        Assert.Throws<DomainException>(() => part.HasLibraryDrift(0, 1, 1));
        Assert.True(part.HasLibraryDrift(1, 2, 1) && part.PinnedPunch.Revision == 1 && part.ToDto().Bends.Select(b => b.BendIndex).SequenceEqual([1, 2]));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(0.0)]
    [InlineData(-2.5)]
    public void DomainRecords_RejectNonFiniteAndOutOfBoundsPhysicalInputs(double bad)
    {
        Assert.Throws<DomainException>(() => SampleMaterial() with { NominalUtsMpa = bad });
        Assert.Throws<DomainException>(() => SamplePunch() with { HeightMm = bad });
        Assert.Throws<DomainException>(() => SampleDie() with { VOpeningMm = bad });
        Assert.Throws<DomainException>(() => SampleBend() with { TargetAngleDeg = bad });
        Assert.Throws<DomainException>(() => SampleBend() with { SpeedMmPerSec = bad });
    }
}
