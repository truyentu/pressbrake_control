using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Transport.Fake;

public static class FakeTransportAnchor
{
    public const string TransportKind = "FAKE_SIM_SKELETON";

    public static ProtocolVersion SupportedProtocol => ProtocolVersion.Current;

    public static ProtocolCompatibilityResult CheckClientProtocol(ProtocolVersion? clientVersion)
        => ProtocolVersion.CheckCompatibility(SupportedProtocol, clientVersion);
}
