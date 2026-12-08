using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class CamPlanningContractsTests
{
    [Fact]
    public void CamPlanningDtos_RoundTripJson_IsolateSnapshots_AndRejectNonFinite()
    {
        var cList = new List<PunchCFeatureDto> { new(-1, 4.0, 20.0, 122.0) };
        var stock = new Dictionary<int, int> { [100] = 2, [40] = 2 };
        var tool = new ToolCatalogEntryDto(
            "PUNCH-GOOSE-H170", "Wila BIU-013 Gooseneck", "WILA", "PUNCH", "GOOSENECK",
            86.0, 1.0, null, 170.0, 16.0, 500.0, true, 100.0, 0.72, cList, stock);
        cList.Clear();
        stock.Clear();
        Assert.Single(tool.CFeatures);
        Assert.Equal(2, tool.SegmentStockMm.Count);

        var segs = new ToolSegmentPieceDto[]
        {
            new("LEFT_HORN", 100.0, 1080.0, false),
            new("STD", 100.0, 1180.0, false),
            new("STD", 40.0, 1280.0, false),
            new("RIGHT_HORN", 100.0, 1320.0, false),
        };
        var st = new PlannedStationDto(
            "ST-1", 1, tool.ToolId, "DIE-V16-85", tool.Name, "Wila OZU-013 V16", "GOOSENECK",
            1080.0, 1250.0, 340.0, 45.0, 45.0, false, 30.0, 170.0, 60.0, 230.0, 133.0, 500.0,
            true, true, tool.CFeatures, segs);
        var bg = new BackgaugeCpfPoseDto(65.0, 65.0, 10.0, 1120.0, 1380.0, true, 25.0, "EDGE_STOP", "CPF-E1", 0.92, 0.58);
        var diag = new CollisionDiagnosticDto(
            1, "B1", false, "FAST_2D_PARALLEL", "NONE", null, 93.0, 90.0, 93.0, 12.5,
            null, null, true, "DIE_CONTACT", 110.0, "CLEAR", "OK");
        var step = new PlannedBendStepDto(
            1, 1, "B1", 1, tool.ToolId, "DIE-V16-85", false, "*1", "NONE",
            90.0, 90.0, 240.0, 32.0, 133.3, bg, 0.0818, 0.25, 0.58, 1.4, diag);
        var plan = new CamSequencePlanResultDto(
            true, "L4_05", true, true, "BRANCH_AND_BOUND_WEIGHTED_ASTAR", 14.2, 12, 0, 2, 0,
            1.4, 0.0, true, 230.0, true, ["PATTERN_U"], null, null, null, [st], [step]);

        var toolRt = JsonSerializer.Deserialize<ToolCatalogEntryDto>(
            JsonSerializer.Serialize(tool, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        var planRt = JsonSerializer.Deserialize<CamSequencePlanResultDto>(
            JsonSerializer.Serialize(plan, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        Assert.Equal(tool, toolRt);
        Assert.Equal(plan, planRt);
        Assert.Equal(4, st.ToLegacySegmentDto().SegmentLengthsMm.Count);

        Assert.Throws<ArgumentOutOfRangeException>(() => new PunchCFeatureDto(-1, double.NaN, 20.0, 100.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BackgaugeCpfPoseDto(double.PositiveInfinity, 50, 0, 100, 300, false, 0, "EDGE_STOP", "C1", 1, 0.5));
    }
}
