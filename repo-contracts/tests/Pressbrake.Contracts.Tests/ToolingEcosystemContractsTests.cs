using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class ToolingEcosystemContractsTests
{
    [Fact]
    public void ToolingU7Dtos_RoundTripJson_IsolateSnapshots_AndRejectNonFinite()
    {
        var holder = new ToolHolderSpecDto(
            "HOLDER-PROMECAM-H100", "Promecam H100", "AMADA_PROMECAM", 100.0, 26.0, 20.0, 13.0, 1000.0);
        var riser = new DieRiserSpecDto("RISER-H50", "Die Riser +50 mm", 50.0, 30.0, 1100.0);
        var ext = new ToolCatalogExtendedMetadataDto(
            "AMADA_PROMECAM", 7.0, 120.0, 119.55, "AIR_BEND", 1.0, null, null, 0.0, null, 34.0, 28.0);
        var contour = new List<Point2DDto> { new(0, 0), new(10, 12), new(10, 120), new(-10, 120), new(-10, 12) };
        var tool = new ToolCatalogEntryDto(
            "AMADA-AFH-GOOSE86-H120", "Amada AFH Gooseneck 86 H120", "AMADA_EURO_COMPAT", "PUNCH", "GOOSENECK",
            86.0, 0.8, null, 120.0, 24.0, 450.0, true, 100.0, 0.82,
            [new PunchCFeatureDto(-1, 14.0, 20.0, 92.0)], new Dictionary<int, int> { [100] = 2 }, contour, ext);
        contour.Clear();
        Assert.Equal(5, tool.ProfileContour2D.Count);

        var bundle = new ToolCatalogBundleDto([tool], [holder], [riser]);
        var bundleRt = JsonSerializer.Deserialize<ToolCatalogBundleDto>(
            JsonSerializer.Serialize(bundle, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        Assert.Equal(bundle, bundleRt);

        var score = new ToolCandidateScoreDto(
            tool.ToolId, tool.Name, "PUNCH", "GOOSENECK", ToolCandidateScoreDto.StatusNeedsRiserOrNewSetup, 88.5,
            "NEEDS_RISER", "Match H170 via RISER-H50", null, null, 133.0, 450.0, 120.0, -50.0, false,
            "RISER-H50", 50.0, false, tool.ProfileContour2D);
        var candRes = new StepToolCandidatesResultDto("L4_05", 1, "PUNCH", "AMADA-AFH-STR86-H120", 230.0, [score], [score]);
        var candRt = JsonSerializer.Deserialize<StepToolCandidatesResultDto>(
            JsonSerializer.Serialize(candRes, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        Assert.Equal(candRes, candRt);

        var msPlan = new MultiSetupPlanDto(2500.0, 60.0, true, 2,
            [new MultiSetupGroupDto(1, 2110.0, 180.0, true, [1, 2], [1, 2]),
             new MultiSetupGroupDto(2, 900.0, 180.0, true, [3], [3])],
            "Split 3 stations into 2 setups");
        var msRt = JsonSerializer.Deserialize<MultiSetupPlanDto>(
            JsonSerializer.Serialize(msPlan, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        Assert.Equal(msPlan, msRt);

        var stl = new ExportToolSegmentStlResultDto(true, tool.ToolId, 100.0, "LEFT", 48, 2100.0, 210000.0, true, "out.stl", "AAAA");
        var stlRt = JsonSerializer.Deserialize<ExportToolSegmentStlResultDto>(
            JsonSerializer.Serialize(stl, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        Assert.Equal(stl, stlRt);

        Assert.Throws<ArgumentOutOfRangeException>(() => new ToolHolderSpecDto("H", "H", "AMADA", double.NaN, 26, 20, 13, 1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DieRiserSpecDto("R", "R", double.PositiveInfinity, 30, 1100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ToolCatalogExtendedMetadataDto("AMADA", double.NaN, 120, 120, "AIR_BEND", 1.0));
    }
}
