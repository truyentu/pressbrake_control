using System.Text.Json;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Xunit;

namespace Pressbrake.Domain.Tests;

public sealed class ContractSmokeTests
{
    [Fact]
    public void SupportedProtocol_AcceptsV10AndRejectsUnsupportedVersions()
    {
        Assert.Equal("1.3.0", IpcProtocolV1.PackageSemVer);
        Assert.Equal(new ProtocolVersion(1, 1), DomainContractAnchor.SupportedProtocol);

        foreach (var supported in new ProtocolVersion[] { new(1, 0), new(1, 1) })
        {
            var ok = DomainContractAnchor.CheckClientProtocol(supported);
            Assert.True(ok.IsCompatible);
            Assert.Null(ok.RejectionCode);
        }

        foreach (var bad in new ProtocolVersion?[] { new(2, 0), new(1, 2), new(1, -1), new(0, 9), new(0, 0), null })
        {
            var res = DomainContractAnchor.CheckClientProtocol(bad);
            Assert.False(res.IsCompatible);
            Assert.Equal(ProtocolVersion.MismatchRejectionCode, res.RejectionCode);
        }
    }

    [Fact]
    public void AdvisoryBadgesAndHandshakeContract_MatchSpecInvariants()
    {
        Assert.Equal("ESTIMATED_ADVISORY", DomainContractAnchor.RequiredForceBadge);
        Assert.Equal("SIM_2D_COLLISION_ADVISORY", DomainContractAnchor.RequiredCollisionBadge);

        var resp = new HandshakeResponse(true, null, ProtocolVersion.Current, "lease-1", "BOOT-1", 1, "{\"rev\":1}", []);
        var back = JsonSerializer.Deserialize<HandshakeResponse>(
            JsonSerializer.Serialize(resp, ContractJson.DefaultOptions), ContractJson.DefaultOptions);
        Assert.Equal(resp, back);
    }
}
