using System.Text.Json;
using System.Text.RegularExpressions;
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Core;
using Xunit;

namespace Pressbrake.Core.Tests;

public sealed class CoreModularDecompositionParityTests
{
    private static string NewSandboxDir()
        => Path.Combine(Path.GetTempPath(), "pb-m4-u1-parity-" + Guid.NewGuid().ToString("N"));

    private static string ToJson<T>(T value)
        => JsonSerializer.Serialize(value, ContractJson.DefaultOptions);

    private static CommandEnvelope MakeCmd(
        HandshakeResponse hs, long rev, string token, string action, object? payload = null)
        => new(
            token,
            ProtocolVersion.Current,
            new SessionBinding("PB-M4U1-01", "Y1Y2", hs.LeaseId!, hs.CurrentBootId),
            rev,
            hs.LeaseId!,
            action,
            payload is null ? "{}" : ToJson(payload));

    [Fact]
    public void PublicApiSurface_PreservesExactTypesNamespacesAndMembersAfterDecomposition()
    {
        var appAsm = typeof(CoreApplicationService).Assembly;
        var coreAsm = typeof(LocalIpcServer).Assembly;

        string[] expectedAppTypes =
        [
            "Pressbrake.Application.IProfileSwitchableTransport",
            "Pressbrake.Application.CoreApplicationService",
            "Pressbrake.Application.FileTransferService",
            "Pressbrake.Application.TransferZoneRoots",
            "Pressbrake.Application.TransferZoneFileDto",
            "Pressbrake.Application.TransferResult`1",
            "Pressbrake.Application.TransferConflictAction",
            "Pressbrake.Application.TransferConflictDecision",
            "Pressbrake.Application.PartDependencyPin",
            "Pressbrake.Application.TransferLibraryState",
            "Pressbrake.Application.TransferExportRequest",
            "Pressbrake.Application.TransferItemDescriptor",
            "Pressbrake.Application.TransferPackageEntry",
            "Pressbrake.Application.TransferPackageEnvelope",
            "Pressbrake.Application.TransferImportRequest",
            "Pressbrake.Application.TransferImportItemReceipt",
            "Pressbrake.Application.TransferImportOutcome"
        ];
        foreach (string fullName in expectedAppTypes)
            Assert.NotNull(appAsm.GetType(fullName));

        string[] expectedCoreTypes =
        [
            "Pressbrake.Core.IpcFrameCodec",
            "Pressbrake.Core.LocalIpcServer",
            "Pressbrake.Core.CoreFakeTransport"
        ];
        foreach (string fullName in expectedCoreTypes)
            Assert.NotNull(coreAsm.GetType(fullName));

        Assert.NotNull(typeof(CoreApplicationService).GetMethod("ExecuteCommandAsync"));
        Assert.NotNull(typeof(CoreApplicationService).GetMethod("HandleHandshakeAsync"));
        Assert.NotNull(typeof(CoreApplicationService).GetMethod("HandleHeartbeat"));
        Assert.NotNull(typeof(CoreApplicationService).GetMethod("HandleInspectAsync"));
        Assert.NotNull(typeof(FileTransferService).GetMethod("ExportPackageAsync"));
        Assert.NotNull(typeof(FileTransferService).GetMethod("ImportPackageAsync"));
        Assert.NotNull(typeof(FileTransferService).GetMethod("InspectPackageAsync"));
        Assert.NotNull(typeof(IpcFrameCodec).GetMethod("WriteFrameAsync"));
        Assert.NotNull(typeof(IpcFrameCodec).GetMethod("ReadFrameAsync"));
    }

    [Fact]
    public async Task CrossSliceSmoke_PreservesIpcSqliteTransferBackup16SlotAndFakeTransportParity()
    {
        string sandbox = NewSandboxDir();
        Directory.CreateDirectory(sandbox);
        string dbPath = Path.Combine(sandbox, "core.db");
        var roots = CoreApplicationService.CreateDefaultZoneRoots(Path.Combine(sandbox, "zones"));
        var fakeTx = new CoreFakeTransport("PB-M4U1-01", MachineProfileKind.DualY1Y2);
        var recorder = new BlackboxFlightRecorder(Path.Combine(sandbox, "blackbox"));
        var wrappedTx = new FlightRecordingTransport(fakeTx, recorder);

        using var app = new CoreApplicationService(
            "PB-M4U1-01", dbPath, wrappedTx, monoClockMs: () => 5_000L,
            initialProfile: MachineProfileKind.DualY1Y2, transferRoots: roots,
            allowTestRoleOverride: true);

        var hs = await app.HandleHandshakeAsync(new HandshakeRequest(ProtocolVersion.Current, "hmi-m4", null, null));
        Assert.True(hs.Accepted);
        long rev = hs.CurrentSnapshotRevision;

        var (pong, hbErr) = app.HandleHeartbeat(new HeartbeatPing(hs.LeaseId!, 5_000L));
        Assert.Null(hbErr);
        Assert.NotNull(pong);

        var langRes = await app.ExecuteCommandAsync(MakeCmd(hs, rev, "tok-lang", "SetLanguage", new { languageCode = "EN" }));
        Assert.Equal(OperationOutcome.Committed, langRes.Receipt.Outcome);
        rev = langRes.CurrentSnapshotRevision;

        var part = new PartProgramDto(
            "PART-M4U1-01", "Parity Part", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "EN", true,
            [new BendStepDto(1, 90.0, 500.0, 50.0, 0.0, 150.0, 350.0, 20.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);
        var saveRes = await app.ExecuteCommandAsync(MakeCmd(hs, rev, "tok-part", "SavePart", part));
        Assert.Equal(OperationOutcome.Committed, saveRes.Receipt.Outcome);
        rev = saveRes.CurrentSnapshotRevision;

        var msRes = await app.ExecuteCommandAsync(MakeCmd(hs, rev, "tok-ms", "MachineSettingsGet"));
        Assert.Equal(OperationOutcome.Committed, msRes.Receipt.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(CoreApplicationService.ExtractDataJson(msRes)));

        var expRes = await app.ExecuteCommandAsync(MakeCmd(hs, rev, "tok-exp", "TransferExportPackage", new
        {
            zone = TransferZoneKind.Local,
            packageName = "m4u1-parity",
            selectedKeys = new[] { FileTransferService.MakePartKey("PART-M4U1-01") },
            includeDependenciesConsent = true,
            comment = "parity-check"
        }));
        Assert.Equal(OperationOutcome.Committed, expRes.Receipt.Outcome);
        rev = expRes.CurrentSnapshotRevision;

        var listRes = await app.ExecuteCommandAsync(MakeCmd(hs, rev, "tok-list", "TransferListZone", new { zone = TransferZoneKind.Local }));
        Assert.Equal(OperationOutcome.Committed, listRes.Receipt.Outcome);
        Assert.Contains("m4u1-parity.pblib.json", CoreApplicationService.ExtractDataJson(listRes)!, StringComparison.Ordinal);

        var roleRes = await app.ExecuteCommandAsync(MakeCmd(hs, rev, "tok-role", "SetTestRole", new { role = UserRole.Service }));
        Assert.Equal(OperationOutcome.Committed, roleRes.Receipt.Outcome);
        rev = roleRes.CurrentSnapshotRevision;

        var bkpRes = await app.ExecuteCommandAsync(MakeCmd(hs, rev, "tok-bkp", "BackupCreate", new { name = "m4u1-snap", comment = "ok" }));
        Assert.Equal(OperationOutcome.Committed, bkpRes.Receipt.Outcome);
        rev = bkpRes.CurrentSnapshotRevision;

        var infoRes = await app.ExecuteCommandAsync(MakeCmd(hs, rev, "tok-info", "SystemGetInfo"));
        Assert.Equal(OperationOutcome.Committed, infoRes.Receipt.Outcome);

        var jogReject = await fakeTx.SendCommandAsync(
            new TransportCommand(10, "tok-jog-y1", new SessionBinding("PB-M4U1-01", "Y1Y2", "s1", "BOOT-1"),
                "JogAxis", "{\"axis\":\"Y1\",\"targetMm\":80}"),
            CancellationToken.None);
        Assert.False(jogReject.Accepted);
        Assert.Equal("SMC606_INDEPENDENT_Y_JOG_FORBIDDEN", jogReject.RejectionCode);

        using var ms = new MemoryStream();
        var frame = new IpcFrameEnvelope(IpcFrameKind.HeartbeatPing, 7, "{\"leaseId\":\"L1\"}");
        await IpcFrameCodec.WriteFrameAsync(ms, frame);
        ms.Position = 0;
        var decoded = await IpcFrameCodec.ReadFrameAsync(ms);
        Assert.Equal(frame, decoded);
    }

    [Fact]
    public void StaticGovernanceGuard_ZeroProcessStartInCoreSrc_AndAllDecomposedFilesUnderLimit()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Pressbrake.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);

        string srcRoot = Path.Combine(dir!.FullName, "src");
        var stripComments = new Regex(@"//[^\n]*|/\*[\s\S]*?\*/", RegexOptions.Compiled);
        foreach (string csFile in Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (csFile.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                csFile.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                continue;
            string code = stripComments.Replace(File.ReadAllText(csFile), " ");
            Assert.DoesNotContain("Process.Start", code, StringComparison.Ordinal);
        }

        string[] m4u1Files =
        [
            "Pressbrake.Application/CoreApplicationService.cs",
            "Pressbrake.Application/Core/CoreApplicationService.Payloads.cs",
            "Pressbrake.Application/Core/CoreApplicationService.Lifecycle.cs",
            "Pressbrake.Application/Core/CoreApplicationService.Dispatch.cs",
            "Pressbrake.Application/Core/CoreApplicationService.PartAndCorrection.cs",
            "Pressbrake.Application/Core/CoreApplicationService.LibraryAndProfile.cs",
            "Pressbrake.Application/Core/CoreApplicationService.TransportAndSettings.cs",
            "Pressbrake.Application/Core/CoreApplicationService.Transfer.cs",
            "Pressbrake.Application/Core/CoreApplicationService.Backup.cs",
            "Pressbrake.Application/Core/CoreApplicationService.SystemAdmin.cs",
            "Pressbrake.Application/FileTransferService.cs",
            "Pressbrake.Application/Transfer/FileTransferContracts.cs",
            "Pressbrake.Application/Transfer/FileTransferService.Export.cs",
            "Pressbrake.Application/Transfer/FileTransferService.Import.cs",
            "Pressbrake.Application/Transfer/FileTransferService.PackageParser.cs",
            "Pressbrake.Application/Transfer/FileTransferService.ZoneSecurity.cs",
            "Pressbrake.Core/LocalIpcDaemon.cs",
            "Pressbrake.Core/IpcFrameCodec.cs",
            "Pressbrake.Core/CoreFakeTransport.cs"
        ];
        foreach (string rel in m4u1Files)
        {
            string full = Path.Combine(srcRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(full), $"Missing modular file: {rel}");
            int lineCount = File.ReadAllLines(full).Length;
            Assert.True(lineCount <= 240, $"Modular file {rel} has {lineCount} lines > 240");
        }
    }
}
