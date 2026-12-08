using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia;

public static class HmiContractAnchor
{
    public static ProtocolVersion ClientProtocol => ProtocolVersion.Current;

    public static string ExpectedForceBadge => ForceAdvisoryDto.RequiredBadge;

    public static string ExpectedCollisionBadge => RenderSceneDto.RequiredCollisionBadge;

    public static HandshakeRequest CreateInitialHandshake(string clientInstanceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientInstanceId);
        return new(ClientProtocol, clientInstanceId, LastSeenBootId: null, LastSeenSnapshotRevision: null);
    }
}
