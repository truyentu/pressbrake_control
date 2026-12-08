using Pressbrake.Contracts.Protocol;

namespace Pressbrake.IpcMockServer;

public static class MockHandshakeHandler
{
    private const string MockBootId = "MOCK-BOOT-001";

    public static HandshakeResponse Handle(HandshakeRequest? request)
    {
        var check = ProtocolVersion.CheckCompatibility(ProtocolVersion.Current, request?.Protocol);
        if (!check.IsCompatible)
        {
            return new HandshakeResponse(
                false, check.RejectionCode, ProtocolVersion.Current, null, MockBootId, 0, null, []);
        }

        if (string.IsNullOrWhiteSpace(request!.ClientInstanceId))
        {
            return new HandshakeResponse(
                false, "INVALID_CLIENT_INSTANCE_ID", ProtocolVersion.Current, null, MockBootId, 0, null, []);
        }

        return new HandshakeResponse(
            true, null, ProtocolVersion.Current, $"mock-lease-{request!.ClientInstanceId}",
            MockBootId, 1, "{\"origin\":\"MOCK_SKELETON\",\"snapshotRevision\":1}", []);
    }
}
