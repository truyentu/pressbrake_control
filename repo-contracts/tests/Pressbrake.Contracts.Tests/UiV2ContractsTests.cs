using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class UiV2ContractsTests
{
    [Fact]
    public void StepUnfoldAndSequenceDtos_RoundTrip_IsolateLists_AndRejectNonFinite()
    {
        var contour = new List<Point2DDto> { new(0, 0), new(190.43, 0), new(190.43, 200), new(0, 200) };
        var bends = new List<StepBendFeatureDto>
        {
            new(1, 90.0, 2.0, 200.0, 47.61, 5.215, 4.785, "UP"),
            new(2, 90.0, 2.0, 200.0, 142.82, 5.215, 4.785, "UP")
        };
        var unfold = new StepUnfoldResultDto(
            true, null, "U_Channel_100x50x3mm", 3.0, 190.43, 200.0, 0.44, contour, bends, null);

        contour.Clear();
        bends.Clear();
        Assert.Equal(4, unfold.FlatContour2D.Count);
        Assert.Equal(2, unfold.DetectedBends.Count);

        string json = JsonSerializer.Serialize(unfold, ContractJson.DefaultOptions);
        var decoded = JsonSerializer.Deserialize<StepUnfoldResultDto>(json, ContractJson.DefaultOptions);
        Assert.Equal(unfold, decoded);

        var st = new ToolStationSegmentDto("ST-1", 1, "BIU-013", "OZU-013", 120.0, 835.0, false, 25.0, [100.0, 200.0, 535.0]);
        var stepCol = new StepCollisionEntryDto(
            3, 3, 1, true, "COLLISION_FLANGE_UPPER_BEAM", "UPPER_BEAM", 45.0, 45.0, 12.0, 180.0, 620.0, false, "STEP_3_ERR");
        var eval = new BendSequenceEvaluationDto("P-BOX", false, false, 3, [st], [stepCol]);
        var evalBack = JsonSerializer.Deserialize<BendSequenceEvaluationDto>(
            JsonSerializer.Serialize(eval, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        Assert.Equal(eval, evalBack);

        var focus = new ViewportFocusStateDto(
            true, true, "TOOLING_FOCUS", ViewportFocusStateDto.DefaultActiveCreaseHex, ViewportFocusStateDto.DefaultCompletedCreaseHex);
        Assert.Equal("#FF6D00", focus.ActiveCreaseHex);
        Assert.Equal("#00BFA5", focus.CompletedCreaseHex);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StepBendFeatureDto(1, double.NaN, 2.0, 100.0, 50.0, 5.0, 4.0, "UP"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StepCollisionEntryDto(1, 1, 1, false, null, null, double.PositiveInfinity, 40, 10, 100, 300, false, "K"));
    }
}
