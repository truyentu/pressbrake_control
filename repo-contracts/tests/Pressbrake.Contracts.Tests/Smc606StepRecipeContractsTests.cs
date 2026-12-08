using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class Smc606StepRecipeContractsTests
{
    private static readonly JsonSerializerOptions JsonOpts = ContractJson.DefaultOptions;

    private static List<int> SampleTargets(int yUm = 120_500) =>
    [
        yUm, yUm, 100_000, 20_000, 450_000, 2_050_000, 120,
        0, 0, 0, 0, 0, 0, 0, 0, 0
    ];

    private static Smc606StepRecipeDto SampleRecipe(IReadOnlyList<int>? targets = null) => new(
        RecipeSeqId: 42,
        ExpectedCrc32: 0xDEADBEEFu,
        TriggerMode: TriggerModeKind.OperatorPedal,
        MuteYUm: 155_000,
        PinchPointYUm: 151_000,
        PinchPauseEnable: true,
        BackgaugeRetractXUm: 15_000,
        PressSpeedUmS: 8_000,
        DwellMs: 250,
        DecompDistUm: 600,
        DecompSpeedUmS: 4_000,
        ReturnYUm: 220_000,
        TorqueLimitPermille: 1200,
        SheetThicknessUm: 3_000,
        DieVOpeningUm: 24_000,
        SlotTargetPosUm: targets ?? SampleTargets());

    [Fact]
    public void AxisChannelKind_EtherCatCoeIs10_SerializesStrictlyAndPreservesPriorValues()
    {
        Assert.Equal(0, (int)AxisChannelKind.Unassigned);
        Assert.Equal(9, (int)AxisChannelKind.Rs485Actuator);
        Assert.Equal(10, (int)AxisChannelKind.EtherCatCoe);
        Assert.Equal("\"EtherCatCoe\"", JsonSerializer.Serialize(AxisChannelKind.EtherCatCoe, JsonOpts));
        Assert.Equal(AxisChannelKind.EtherCatCoe, JsonSerializer.Deserialize<AxisChannelKind>("\"EtherCatCoe\"", JsonOpts));

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<AxisChannelKind>("10", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<AxisChannelKind>("\"EtherCat\"", JsonOpts));

        Assert.Equal(TriggerModeKind.OperatorPedal, default);
        Assert.Equal(0, (int)TriggerModeKind.OperatorPedal);
        Assert.Equal(1, (int)TriggerModeKind.RobotAutoCell);
        Assert.Equal("\"RobotAutoCell\"", JsonSerializer.Serialize(TriggerModeKind.RobotAutoCell, JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TriggerModeKind>("1", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TriggerModeKind>("\"AUTO\"", JsonOpts));
    }

    [Fact]
    public void StepRecipeAndHandshakeDtos_RoundTripIsolateSlotTargetsAndMatchValueEquality()
    {
        var hs1 = new AutomationHandshakeDto(true, true, false, false, true);
        var hs2 = new AutomationHandshakeDto(true, true, false, false, true);
        Assert.Equal(hs1, hs2);
        Assert.Equal(hs1.GetHashCode(), hs2.GetHashCode());
        Assert.Equal(hs1, JsonSerializer.Deserialize<AutomationHandshakeDto>(JsonSerializer.Serialize(hs1, JsonOpts), JsonOpts));

        var rawTargets = SampleTargets(120_500);
        var r1 = SampleRecipe(rawTargets);
        var r2 = SampleRecipe(SampleTargets(120_500));
        rawTargets[0] = 999_999;

        Assert.Equal(Smc606RegisterMap.SlotCount, r1.SlotTargetPosUm.Count);
        Assert.Equal(120_500, r1.SlotTargetPosUm[0]);
        Assert.Equal(r1, r2);
        Assert.Equal(r1.GetHashCode(), r2.GetHashCode());
        Assert.NotEqual(r1, SampleRecipe(SampleTargets(121_000)));

        string json = JsonSerializer.Serialize(r1, JsonOpts);
        var roundTripped = JsonSerializer.Deserialize<Smc606StepRecipeDto>(json, JsonOpts);
        Assert.Equal(r1, roundTripped);
        Assert.Equal(r1.GetHashCode(), roundTripped!.GetHashCode());
    }

    [Fact]
    public void StepRecipeDto_FailsClosedOnInvalidSlotCountNullOrUnsafeRanges()
    {
        Assert.Throws<ArgumentNullException>(() => new Smc606StepRecipeDto(
            1, 0u, TriggerModeKind.OperatorPedal, 155_000, 151_000, false, 0, 8_000, 0, 0, 4_000, 220_000, 1000, 3_000, 24_000, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => SampleRecipe(new int[15]));
        Assert.Throws<ArgumentOutOfRangeException>(() => SampleRecipe(new int[17]));

        var valid = SampleRecipe();
        Assert.Throws<ArgumentNullException>(() => valid with { SlotTargetPosUm = null! });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { SlotTargetPosUm = new int[15] });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { SlotTargetPosUm = new int[17] });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { RecipeSeqId = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { RecipeSeqId = -5 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { TriggerMode = (TriggerModeKind)99 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { BackgaugeRetractXUm = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { PressSpeedUmS = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { PressSpeedUmS = -100 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { DwellMs = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { DecompDistUm = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { DecompSpeedUmS = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { TorqueLimitPermille = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { TorqueLimitPermille = 3501 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { SheetThicknessUm = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { DieVOpeningUm = 0 });

        var boundary = valid with
        {
            RecipeSeqId = 1,
            BackgaugeRetractXUm = 0,
            DwellMs = 0,
            DecompDistUm = 0,
            TorqueLimitPermille = 1,
            SheetThicknessUm = 0
        };
        Assert.Equal(1, boundary.TorqueLimitPermille);
        Assert.Equal(3500, (boundary with { TorqueLimitPermille = 3500 }).TorqueLimitPermille);

        string badSlotJson = JsonSerializer.Serialize(valid, JsonOpts)
            .Replace(",0,0,0,0,0,0,0,0,0]", ",0,0,0,0,0,0,0,0]", StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => JsonSerializer.Deserialize<Smc606StepRecipeDto>(badSlotJson, JsonOpts));
    }

    [Fact]
    public void TelemetryFrame_PreservesV12CompatibilityAndRoundTripsPhase2OptionalFields()
    {
        const string v12Json =
            "{\"BootCounter\":1,\"Sequence\":42,\"SourceMonoMs\":1000,\"ReceiveMonoMs\":1005," +
            "\"ClockQuality\":\"VALID_SIM\",\"CyclePhase\":\"Idle\",\"StoppedEvidence\":true," +
            "\"Axes\":[{\"AxisId\":\"Y1\",\"CommandMm\":150.0,\"EncoderMm\":150.0,\"Quality\":\"VALID_SIM\"}]}";

        var legacyCtor = new TelemetryFrame(
            1, 42, 1000, 1005, "VALID_SIM", "Idle", true,
            [new AxisFeedbackDto("Y1", 150.0, 150.0, "VALID_SIM")]);
        var fromV12 = JsonSerializer.Deserialize<TelemetryFrame>(v12Json, JsonOpts);

        Assert.Equal(legacyCtor, fromV12);
        Assert.Equal(legacyCtor.GetHashCode(), fromV12!.GetHashCode());
        Assert.Null(fromV12.SubPhase);
        Assert.Equal(TriggerModeKind.OperatorPedal, fromV12.TriggerMode);
        Assert.Null(fromV12.Pedal);
        Assert.False(fromV12.SafetyStoLatched);
        Assert.Null(fromV12.Y1Y2SkewMm);
        Assert.Null(fromV12.AutomationHandshake);
        Assert.Null(fromV12.ActiveFaultCodes);

        var faults = new List<string> { "SMC606_Y1_Y2_SKEW_FAULT" };
        var hs = new AutomationHandshakeDto(false, true, true, false, true);
        var full1 = new TelemetryFrame(
            2, 2085, 83400, 83402, "VALID_SIM", "Bending", false,
            [new AxisFeedbackDto("Y1", 153.0, 153.001, "VALID_SIM")],
            SubPhase: "PinchPointClamp",
            TriggerMode: TriggerModeKind.RobotAutoCell,
            Pedal: "DownBend",
            SafetyStoLatched: true,
            Y1Y2SkewMm: 0.003,
            AutomationHandshake: hs,
            ActiveFaultCodes: faults);
        var full2 = full1 with { ActiveFaultCodes = ["SMC606_Y1_Y2_SKEW_FAULT"] };
        faults.Add("MUTATED");

        Assert.Single(full1.ActiveFaultCodes!);
        Assert.Equal(full1, full2);
        Assert.Equal(full1.GetHashCode(), full2.GetHashCode());
        Assert.NotEqual(legacyCtor, full1);

        var roundTripped = JsonSerializer.Deserialize<TelemetryFrame>(JsonSerializer.Serialize(full1, JsonOpts), JsonOpts);
        Assert.Equal(full1, roundTripped);
        Assert.Equal(full1.GetHashCode(), roundTripped!.GetHashCode());

        Assert.Throws<ArgumentOutOfRangeException>(() => full1 with { Y1Y2SkewMm = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => full1 with { Y1Y2SkewMm = double.PositiveInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => full1 with { Y1Y2SkewMm = double.NegativeInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => full1 with { TriggerMode = (TriggerModeKind)99 });
    }
}
