using System.Text.Json;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Fake;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class ContractSmokeTests
{
    [Fact]
    public void SupportedProtocol_AcceptsV10AndRejectsUnsupportedVersions()
    {
        Assert.Equal(new ProtocolVersion(1, 1), FakeTransportAnchor.SupportedProtocol);
        foreach (var good in new ProtocolVersion[] { new(1, 0), new(1, 1) })
        {
            var ok = FakeTransportAnchor.CheckClientProtocol(good);
            Assert.True(ok.IsCompatible);
            Assert.Null(ok.RejectionCode);
        }

        foreach (var bad in new ProtocolVersion?[] { new(2, 0), new(1, 2), new(0, 9), new(0, 0), null })
        {
            var res = FakeTransportAnchor.CheckClientProtocol(bad);
            Assert.False(res.IsCompatible);
            Assert.Equal(ProtocolVersion.MismatchRejectionCode, res.RejectionCode);
        }
    }

    [Fact]
    public void TelemetryFrameContract_RoundTripsStandaloneViaNuGetPackage()
    {
        var frame = new TelemetryFrame(1, 1, 100, 101, "VALID_SIM", "Idle", true,
            [new AxisFeedbackDto("Y1", 10.0, null, "UNMAPPED")]);
        var json = JsonSerializer.Serialize(frame, ContractJson.DefaultOptions);
        var back = JsonSerializer.Deserialize<TelemetryFrame>(json, ContractJson.DefaultOptions);
        Assert.Equal(frame, back);
        Assert.Null(back!.Axes[0].EncoderMm);
    }
}
