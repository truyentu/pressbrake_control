using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class Step3DContractsTests
{
    [Fact]
    public void FlatPattern2D_FoilHingeTree_AndCollisionDiagnostic_RoundTrip_Isolate_AndRejectNonFinite()
    {
        var outer = new List<Point2DDto> { new(0, 0), new(180, 0), new(180, 200), new(0, 200) };
        var hole = new List<Point2DDto> { new(40, 40), new(40, 60), new(60, 60), new(60, 40) };
        var bends = new List<FlatBendLine2DDto>
        {
            new("B1", 1, new(90, 0), new(90, 200), 90.0, 90.0, "UP", "SIMPLE", 2.0, 4.52, 3.48, 0.44, 200.0, false)
        };
        var cs = new List<CountersinkFeatureDto> { new(new(50, 50), 6.6, 12.6, 90.0, 0) };
        var flat = new FlatPattern2DDto(outer, [hole], bends, cs, 180.0, 200.0, 35600.0, false, []);

        outer.Clear(); hole.Clear(); bends.Clear(); cs.Clear();
        Assert.Equal(4, flat.OuterContour2D.Count);
        Assert.Equal(4, flat.InnerHoleLoops2D[0].Count);
        Assert.Single(flat.BendLines2D);
        Assert.Single(flat.Countersinks);

        var fl0 = new FoilFlangeNodeDto(
            0, null, null, true,
            [new(0, 0, 0), new(90, 0, 0), new(90, 200, 0)], [0, 1, 2],
            [new(0, 0, 0), new(90, 0, 0)], new(0, 0, 1));
        var h1 = new FoilHingeJointDto(
            "B1", 1, 0, 1, new(90, 0, 0), new(0, 1, 0), new(1, 0, 0),
            90.0, 90.0, 1, 2.0, 4.52, 200.0, "SIMPLE", false);
        var tree = new FoilHingeTreeDto("Bracket_3D", 2.0, 0, true, [fl0], [h1]);

        var diag = new CollisionDiagnosticDto(
            1, "B1", true, "BVH_3D_4LEVEL", "PUNCH", 2, 62.5, 90.0, 98.0, -3.2,
            new(-14, 45, 110), new(14, 80, 310), false, "LOCKED_TRAP", 160.0,
            "USE_GOOSENECK_PUNCH", "Flange 2 hits punch back at 62.5 deg");

        var unfold = new StepUnfoldResultDto(
            true, null, "Bracket_3D", 2.0, 180.0, 200.0, 0.44, flat.OuterContour2D,
            [new(1, 90.0, 2.0, 200.0, 90.0, 4.52, 3.48, "UP")], null, flat, tree, "BENT_SHEET", ["OK"]);
        var stepCol = new StepCollisionEntryDto(
            1, 1, 1, true, "COLLISION_PUNCH_BODY", "PUNCH", 50, 50, 10, 100, 300, false, "K1", diag);

        var unfoldBack = JsonSerializer.Deserialize<StepUnfoldResultDto>(
            JsonSerializer.Serialize(unfold, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        var stepBack = JsonSerializer.Deserialize<StepCollisionEntryDto>(
            JsonSerializer.Serialize(stepCol, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        Assert.Equal(unfold, unfoldBack);
        Assert.Equal(stepCol, stepBack);

        Assert.Throws<ArgumentOutOfRangeException>(() => new Vec3Dto(double.NaN, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CollisionDiagnosticDto(
            1, "B1", false, "FAST_2D_PARALLEL", "NONE", null, double.PositiveInfinity, 90, 92, 10, null, null, true, "DIE_CONTACT", 120, "CLEAR", "OK"));
    }
}
