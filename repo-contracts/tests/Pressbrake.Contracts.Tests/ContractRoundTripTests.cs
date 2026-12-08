using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class ContractRoundTripTests
{
    private static readonly JsonSerializerOptions JsonOpts = ContractJson.DefaultOptions;

    [Fact]
    public void CommandEnvelopeAndResult_RoundTripWithStructuralEquality()
    {
        var binding = new SessionBinding("M01", "Y1Y2", "S-1", "BOOT-7");
        var env = new CommandEnvelope(
            Token: "tok-001",
            Protocol: ProtocolVersion.Current,
            Binding: binding,
            ExpectedRevision: 4,
            ActorSessionId: "actor-setup",
            Action: "UpdateBend",
            PayloadJson: "{\"angleDeg\":90.0}");
        var receipt = new OperationReceipt("tok-001", OperationOutcome.Committed, 4, 5, "sha256:def");
        var result = new CommandResult(receipt, 5, "{\"rev\":5}", ["WARN_TEST"]);

        Assert.Equal(env, JsonSerializer.Deserialize<CommandEnvelope>(JsonSerializer.Serialize(env, JsonOpts), JsonOpts));
        Assert.Equal(result, JsonSerializer.Deserialize<CommandResult>(JsonSerializer.Serialize(result, JsonOpts), JsonOpts));
    }

    [Fact]
    public void HandshakeAcceptedRejectedAndHeartbeat_RoundTripCompletely()
    {
        var firstReq = new HandshakeRequest(ProtocolVersion.Current, "hmi-01", null, null);
        var reconnectReq = new HandshakeRequest(ProtocolVersion.Current, "hmi-01", "BOOT-7", 12);
        var accepted = new HandshakeResponse(
            Accepted: true,
            RejectionCode: null,
            ServerVersion: ProtocolVersion.Current,
            LeaseId: "lease-01",
            CurrentBootId: "BOOT-7",
            CurrentSnapshotRevision: 15,
            FullStateSnapshotJson: "{\"machineId\":\"M01\",\"rev\":15}",
            PendingOperations: [new OperationReceipt("tok-99", OperationOutcome.Unknown, 14, null, "sha256:abc")]);
        var rejected = new HandshakeResponse(
            Accepted: false,
            RejectionCode: ProtocolVersion.MismatchRejectionCode,
            ServerVersion: ProtocolVersion.Current,
            LeaseId: null,
            CurrentBootId: "BOOT-7",
            CurrentSnapshotRevision: 15,
            FullStateSnapshotJson: null,
            PendingOperations: []);
        var ping = new HeartbeatPing("lease-01", 10250);
        var pong = new HeartbeatPong("lease-01", 10252, "BOOT-7");

        Assert.Equal(firstReq, JsonSerializer.Deserialize<HandshakeRequest>(JsonSerializer.Serialize(firstReq, JsonOpts), JsonOpts));
        Assert.Equal(reconnectReq, JsonSerializer.Deserialize<HandshakeRequest>(JsonSerializer.Serialize(reconnectReq, JsonOpts), JsonOpts));
        Assert.Equal(accepted, JsonSerializer.Deserialize<HandshakeResponse>(JsonSerializer.Serialize(accepted, JsonOpts), JsonOpts));
        Assert.Equal(rejected, JsonSerializer.Deserialize<HandshakeResponse>(JsonSerializer.Serialize(rejected, JsonOpts), JsonOpts));
        Assert.Equal(ping, JsonSerializer.Deserialize<HeartbeatPing>(JsonSerializer.Serialize(ping, JsonOpts), JsonOpts));
        Assert.Equal(pong, JsonSerializer.Deserialize<HeartbeatPong>(JsonSerializer.Serialize(pong, JsonOpts), JsonOpts));
    }

    [Fact]
    public void TransportMessagesAndTelemetry_RoundTripAndIsolateCallerLists()
    {
        var binding = new SessionBinding("M01", "Y1Y2", "S-1", "BOOT-7");
        var cmd = new TransportCommand(7, "tok-007", binding, "JogAxis", "{\"axis\":\"X\",\"mm\":10.0}");
        var receipt = new TransportReceipt(7, "tok-007", true, null, 3);
        var sourceAxes = new List<AxisFeedbackDto> { new("Y1", CommandMm: 10.0, EncoderMm: null, Quality: "UNMAPPED") };
        var frame = new TelemetryFrame(3, 42, 12000, 12005, "VALID_SIM", "Idle", true, sourceAxes);

        sourceAxes.Add(new AxisFeedbackDto("Y2", 10.0, 10.0, "VALID"));
        Assert.Single(frame.Axes);

        var frameBack = JsonSerializer.Deserialize<TelemetryFrame>(JsonSerializer.Serialize(frame, JsonOpts), JsonOpts);
        Assert.Equal(cmd, JsonSerializer.Deserialize<TransportCommand>(JsonSerializer.Serialize(cmd, JsonOpts), JsonOpts));
        Assert.Equal(receipt, JsonSerializer.Deserialize<TransportReceipt>(JsonSerializer.Serialize(receipt, JsonOpts), JsonOpts));
        Assert.Equal(frame, frameBack);
        Assert.Null(frameBack!.Axes[0].EncoderMm);
    }

    [Fact]
    public void ForceAdvisoryAndRenderScene_RoundTripAndEnforceMandatoryBadges()
    {
        var force = new ForceAdvisoryDto(
            StrengthDefinition: "UTS_TENSILE_NOMINAL",
            ForceN: 104737.5,
            ForcePerLengthNPerMm: 209.475,
            ForceTon: 10.680,
            ToolLoadTonPerMeter: 21.361,
            MachineLimitTon: 12.0,
            ToolLimitTonPerMeter: null,
            Badge: ForceAdvisoryDto.RequiredBadge,
            Warnings: ["TOOL_LIMIT_UNKNOWN"]);

        var marker = new CollisionMarkerDto("SHEET", "PUNCH", new Point2DDto(12.5, 4.0), "ADVISORY_CONTACT");
        var scene = new RenderSceneDto(
            RenderSceneRevision: 5,
            Polygons2D: [new Polygon2DDto("SHEET", [new Point2DDto(0, 0), new Point2DDto(50, 0), new Point2DDto(50, 3)])],
            Meshes3D: [new ExtrudedMesh3DDto("PUNCH", 0.0, 500.0, [new Point2DDto(0, 10), new Point2DDto(10, 0)])],
            CollisionBadge: RenderSceneDto.RequiredCollisionBadge,
            CollisionMarkers: [marker]);

        var forceJson = JsonSerializer.Serialize(force, JsonOpts);
        var sceneJson = JsonSerializer.Serialize(scene, JsonOpts);
        Assert.Equal(force, JsonSerializer.Deserialize<ForceAdvisoryDto>(forceJson, JsonOpts));
        Assert.Equal(scene, JsonSerializer.Deserialize<RenderSceneDto>(sceneJson, JsonOpts));

        Assert.Throws<ArgumentException>(() => force with { Badge = "REAL_SENSOR" });
        Assert.Throws<ArgumentException>(() => scene with { CollisionBadge = "EXACT_3D" });
        Assert.Throws<ArgumentException>(() => JsonSerializer.Deserialize<ForceAdvisoryDto>(
            forceJson.Replace(ForceAdvisoryDto.RequiredBadge, "BAD_BADGE", StringComparison.Ordinal), JsonOpts));
        Assert.Throws<ArgumentException>(() => JsonSerializer.Deserialize<RenderSceneDto>(
            sceneJson.Replace(RenderSceneDto.RequiredCollisionBadge, "BAD_BADGE", StringComparison.Ordinal), JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ForceAdvisoryDto>("{}", JsonOpts));
    }

    [Fact]
    public void OperationOutcome_UsesStrictStringsDefaultsUnknownAndRejectsNumbers()
    {
        Assert.Equal(OperationOutcome.Unknown, default);
        var receipt = new OperationReceipt("tok-1", OperationOutcome.Committed, 1, 2, "sha256:1");
        var json = JsonSerializer.Serialize(receipt, JsonOpts);
        Assert.Contains("\"Outcome\":\"Committed\"", json, StringComparison.Ordinal);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<OperationReceipt>(
            "{\"Token\":\"t\",\"Outcome\":999,\"ExpectedRevision\":1,\"NewRevision\":null,\"RequestDigest\":\"d\"}", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<OperationReceipt>(
            "{\"Token\":\"t\",\"Outcome\":0,\"ExpectedRevision\":1,\"NewRevision\":null,\"RequestDigest\":\"d\"}", JsonOpts));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<OperationReceipt>(
            "{\"Token\":\"t\",\"Outcome\":\"BOGUS\",\"ExpectedRevision\":1,\"NewRevision\":null,\"RequestDigest\":\"d\"}", JsonOpts));
    }

    [Fact]
    public void FlywheelRecordDto_AndNonFiniteGuards_BehaveFailClosed()
    {
        var rec = new FlywheelRecordDto(
            "obs-1", "2026-11-22T09:00:00Z", "M01", "Y1Y2", "SIM_DEMO", 1,
            "MAT-S235", 3.0, 24.0, 500.0, 90.0, 12.1, null, null, "SIMULATED");
        Assert.Equal(rec, JsonSerializer.Deserialize<FlywheelRecordDto>(JsonSerializer.Serialize(rec, JsonOpts), JsonOpts));

        Assert.Throws<ArgumentOutOfRangeException>(() => new AxisFeedbackDto("Y1", double.NaN, null, "BAD"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AxisFeedbackDto("Y1", 1.0, double.PositiveInfinity, "BAD"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Point2DDto(double.NegativeInfinity, 0.0));
    }
}
