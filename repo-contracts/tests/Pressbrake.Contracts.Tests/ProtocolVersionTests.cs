using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class ProtocolVersionTests
{
    [Fact]
    public void ExactCurrentVersion_IsCompatible()
    {
        var check = ProtocolVersion.CheckCompatibility(ProtocolVersion.Current, new ProtocolVersion(1, 0));
        Assert.True(check.IsCompatible);
        Assert.Null(check.RejectionCode);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(0, 9)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, -1)]
    public void UnsupportedClientVersion_FailsClosed(int major, int minor)
    {
        var check = ProtocolVersion.CheckCompatibility(new ProtocolVersion(1, 0), new ProtocolVersion(major, minor));
        Assert.False(check.IsCompatible);
        Assert.Equal(ProtocolVersion.MismatchRejectionCode, check.RejectionCode);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, -1)]
    public void InvalidServerVersion_FailsClosed(int major, int minor)
    {
        var check = ProtocolVersion.CheckCompatibility(new ProtocolVersion(major, minor), ProtocolVersion.Current);
        Assert.False(check.IsCompatible);
        Assert.Equal(ProtocolVersion.MismatchRejectionCode, check.RejectionCode);
    }

    [Fact]
    public void NullClientOrServerVersion_FailsClosedWithoutThrowing()
    {
        var nullClient = ProtocolVersion.CheckCompatibility(ProtocolVersion.Current, null);
        var nullServer = ProtocolVersion.CheckCompatibility(null, ProtocolVersion.Current);

        Assert.False(nullClient.IsCompatible);
        Assert.Equal(ProtocolVersion.MismatchRejectionCode, nullClient.RejectionCode);
        Assert.False(nullServer.IsCompatible);
        Assert.Equal(ProtocolVersion.MismatchRejectionCode, nullServer.RejectionCode);
    }

    [Fact]
    public void OlderCompatibleMinor_IsAcceptedWhenMajorMatches()
    {
        var check = ProtocolVersion.CheckCompatibility(new ProtocolVersion(1, 2), new ProtocolVersion(1, 0));
        Assert.True(check.IsCompatible);
        Assert.Null(check.RejectionCode);
    }
}
