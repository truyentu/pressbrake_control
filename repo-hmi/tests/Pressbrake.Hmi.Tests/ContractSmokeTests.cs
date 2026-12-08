using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class ContractSmokeTests
{
    [Fact]
    public void MockHandshake_AcceptsV11AndV10WithSnapshotAndRejectsUnsupportedVersions()
    {
        Assert.Equal(new ProtocolVersion(1, 1), ProtocolVersion.Current);
        Assert.Equal("1.3.0", IpcProtocolV1.PackageSemVer);

        var req = HmiContractAnchor.CreateInitialHandshake("hmi-kiosk-01");
        var accepted = MockHandshakeHandler.Handle(req);
        Assert.True(accepted.Accepted);
        Assert.Null(accepted.RejectionCode);
        Assert.NotNull(accepted.FullStateSnapshotJson);
        Assert.Equal("mock-lease-hmi-kiosk-01", accepted.LeaseId);

        var compatV10 = MockHandshakeHandler.Handle(req with { Protocol = new(1, 0) });
        Assert.True(compatV10.Accepted);
        Assert.Equal(new ProtocolVersion(1, 1), compatV10.ServerVersion);

        foreach (var bad in new ProtocolVersion[] { new(2, 0), new(1, 2), new(0, 9), new(0, 0) })
        {
            var rejected = MockHandshakeHandler.Handle(req with { Protocol = bad });
            Assert.False(rejected.Accepted);
            Assert.Equal(ProtocolVersion.MismatchRejectionCode, rejected.RejectionCode);
            Assert.Null(rejected.FullStateSnapshotJson);
        }

        var nullReq = MockHandshakeHandler.Handle(null);
        Assert.False(nullReq.Accepted);
        Assert.Equal(ProtocolVersion.MismatchRejectionCode, nullReq.RejectionCode);
    }

    [Fact]
    public void RenderSceneContract_RoundTripsStandaloneViaNuGetPackage()
    {
        Assert.Equal("ESTIMATED_ADVISORY", HmiContractAnchor.ExpectedForceBadge);
        Assert.Equal("SIM_2D_COLLISION_ADVISORY", HmiContractAnchor.ExpectedCollisionBadge);

        var scene = new RenderSceneDto(
            1,
            [new Polygon2DDto("SHEET", [new Point2DDto(0, 0), new Point2DDto(10, 0)])],
            [],
            RenderSceneDto.RequiredCollisionBadge,
            []);
        var json = JsonSerializer.Serialize(scene, ContractJson.DefaultOptions);
        var back = JsonSerializer.Deserialize<RenderSceneDto>(json, ContractJson.DefaultOptions);
        Assert.Equal(scene, back);
    }
}
