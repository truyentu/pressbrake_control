using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class BackupRestoreAndTransferIpcTests
{
    private sealed class ControllableTransport : ITransport
    {
        public string CyclePhase { get; set; } = "Idle";
        public bool Stopped { get; set; } = true;
        public long BootCounter { get; set; } = 1;
        public long Seq { get; set; } = 1;
        public Exception? NextError { get; set; }
        public Task<TransportReceipt> SendCommandAsync(TransportCommand c, CancellationToken ct) { if (NextError is { } ex) { NextError = null; throw ex; } Seq++; return Task.FromResult(new TransportReceipt(c.CommandSequence, c.Token, true, null, BootCounter)); }
        public Task<TelemetryFrame> ReadTelemetryAsync(CancellationToken ct) { if (NextError is { } ex) { NextError = null; throw ex; } return Task.FromResult(new TelemetryFrame(BootCounter, Seq, 100, 100, "MONOTONIC_OK", CyclePhase, Stopped, [])); }
    }

    private static (string Dir, string DbPath, TransferZoneRoots Roots) CreateSandbox()
    {
        string dir = Path.Combine(Path.GetTempPath(), "pb-b3-u1b-" + Guid.NewGuid().ToString("N"));
        var roots = CoreApplicationService.CreateDefaultZoneRoots(Path.Combine(dir, "zones"));
        Directory.CreateDirectory(roots.LocalRoot); Directory.CreateDirectory(roots.UsbRoot); Directory.CreateDirectory(roots.SmbLan2Root);
        return (dir, Path.Combine(dir, "core.db"), roots);
    }
    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
    private static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, ContractJson.DefaultOptions)!;
    private static FullStateSnapshotDto Snap(CommandResult r) => FromJson<FullStateSnapshotDto>(r.SnapshotJson!);
    private static T Data<T>(CommandResult r) => FromJson<T>(CoreApplicationService.ExtractDataJson(r)!);
    private static string SamplePartJson(string id = "PART-B3") => ToJson(new PartProgramDto(id, "Panel B3", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", true, [new BendStepDto(1, 90.0, 500.0, 50.0, 0.0, 150.0, 350.0, 20.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]));
    private static Task<CommandResult> SendAsync(CoreApplicationService svc, string lease, int seq, string action, object? payload = null, string? profile = null)
        => svc.ExecuteCommandAsync(new CommandEnvelope($"tok-{seq:D4}-{action}", ProtocolVersion.Current, new SessionBinding(svc.MachineId, profile ?? (svc.TransferProfileKind == MachineProfileKind.SingleY ? "Y" : "Y1Y2"), lease, svc.CurrentBootId), svc.CurrentSnapshotRevision, lease, action, payload is null ? "{}" : payload is string s ? s : ToJson(payload)), CancellationToken.None);

    [Fact]
    public async Task BackupRestore_RoleGates_DirtyAndStoppedGates_TamperAndBindingChecks_PreimageDeleteProtection_AndRebootPostVerify()
    {
        var (_, dbPath, roots) = CreateSandbox(); var tx = new ControllableTransport(); int seq = 1;
        BackupEntryDto bkp1, bkpDel, preimage;
        await File.WriteAllTextAsync(Path.Combine(roots.LocalRoot, "BKP-0001.pbcfg.json"), "{}", new UTF8Encoding(false));

        using (var svc = new CoreApplicationService("M-C41-01", dbPath, tx, () => 1_000, MachineProfileKind.DualY1Y2, roots, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            var hs = svc.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-c41", null, null));
            string lease = hs.LeaseId!;
            Assert.Equal(UserRole.Setup, FromJson<FullStateSnapshotDto>(hs.FullStateSnapshotJson!).Auth.Role);
            var savePart = await SendAsync(svc, lease, seq++, "SavePart", SamplePartJson());
            Assert.True(savePart.Receipt.Outcome == OperationOutcome.Committed && Snap(savePart).MachineReady);
            var setOp = await SendAsync(svc, lease, seq++, "SetTestRole", new { Role = UserRole.Operator });
            Assert.Equal(UserRole.Operator, Snap(setOp).Auth.Role);
            var listOp = await SendAsync(svc, lease, seq++, "BackupList");
            Assert.Equal(listOp.Receipt, svc.HandleInspect(new InspectOperationRequest(lease, listOp.Receipt.Token)).Receipt);
            Assert.Contains(IpcProtocolV1.AuthRoleForbiddenCode, (await SendAsync(svc, lease, seq++, "BackupCreate", new { Name = "OpDenied", Comment = "" })).ValidationErrors);
            await SendAsync(svc, lease, seq++, "SetTestRole", new { Role = UserRole.Setup });
            svc.Owners.SetDirty(OwnerRegistry.ParametersOwner, true);
            Assert.Contains("DIRTY_OWNER_BLOCKED", (await SendAsync(svc, lease, seq++, "BackupCreate", new { Name = "DirtyBlocked", Comment = "" })).ValidationErrors);
            svc.Owners.SetDirty(OwnerRegistry.ParametersOwner, false);
            tx.CyclePhase = "Bending"; tx.Stopped = false;
            Assert.Contains(IpcProtocolV1.MachineNotStoppedCode, (await SendAsync(svc, lease, seq++, "BackupCreate", new { Name = "MovingBlocked", Comment = "" })).ValidationErrors);
            tx.CyclePhase = "Idle"; tx.Stopped = true;
            var createRes = await SendAsync(svc, lease, seq++, "BackupCreate", new { Name = "Baseline_VI", Comment = "Clean VI AUTO" });
            bkp1 = Data<BackupEntryDto>(createRes);
            Assert.Equal("BKP-0002", bkp1.BackupId);
            string bkp1Raw = await File.ReadAllTextAsync(Path.Combine(roots.LocalRoot, bkp1.BackupId + ".pbcfg.json"), Encoding.UTF8);
            Assert.True(!bkp1Raw.Contains("PART-B3", StringComparison.Ordinal) && !bkp1Raw.Contains("PUNCH-STD-86", StringComparison.Ordinal));
            bkpDel = Data<BackupEntryDto>(await SendAsync(svc, lease, seq++, "BackupCreate", new { Name = "Disposable_01", Comment = "Temp" }));
            Assert.Contains(IpcProtocolV1.AuthRoleForbiddenCode, (await SendAsync(svc, lease, seq++, "BackupDryRun", new { bkp1.BackupId })).ValidationErrors);
            Assert.Contains(IpcProtocolV1.AuthRoleForbiddenCode, (await SendAsync(svc, lease, seq++, "BackupDelete", new { bkpDel.BackupId, NameConfirmation = "Disposable_01" })).ValidationErrors);
            await SendAsync(svc, lease, seq++, "SetTestRole", new { Role = UserRole.Service });
            Assert.Contains("RESTORE_NO_OP", (await SendAsync(svc, lease, seq++, "BackupDryRun", new { bkp1.BackupId })).ValidationErrors);
            await SendAsync(svc, lease, seq++, "SetLanguage", new { LanguageCode = "EN" });
            await SendAsync(svc, lease, seq++, "SetOperatingMode", new { Mode = "SEMI" });
            long revBeforeDryRun = svc.CurrentSnapshotRevision;
            var dryRes = await SendAsync(svc, lease, seq++, "BackupDryRun", new { bkp1.BackupId });
            var diff = Data<BackupDryRunDiff>(dryRes);
            Assert.True(dryRes.Receipt.Outcome == OperationOutcome.Committed && svc.CurrentSnapshotRevision == revBeforeDryRun && diff.Before.Preferences.LanguageCode == "EN" && diff.After.Preferences.LanguageCode == "VI");

            var (_, otherDb, _) = CreateSandbox();
            using (var foreignMachine = new CoreApplicationService("M-OTHER-99", otherDb, tx, () => 1_000, MachineProfileKind.DualY1Y2, roots))
            {
                var fEntry = (await foreignMachine.BackupRestore.PrepareCreateAsync(UserRole.Service, "ForeignMach", "", foreignMachine.GetCommittedConfig(), "2026-11-23T00:00:00Z", CancellationToken.None, "BKP-FM99")).Value!;
                Assert.Contains("MACHINE_BINDING_MISMATCH", (await SendAsync(svc, lease, seq++, "BackupDryRun", new { BackupId = fEntry.Entry.BackupId + ".pbcfg.json" })).ValidationErrors);
            }
            var (_, singleYDb, _) = CreateSandbox();
            using (var singleYSvc = new CoreApplicationService("M-C41-01", singleYDb, tx, () => 1_000, MachineProfileKind.SingleY, roots))
            {
                var yEntry = (await singleYSvc.BackupRestore.PrepareCreateAsync(UserRole.Service, "SingleYPkg", "", singleYSvc.GetCommittedConfig(), "2026-11-23T00:00:00Z", CancellationToken.None, "BKP-SY99")).Value!;
                Assert.Contains("PROFILE_MISMATCH", (await SendAsync(svc, lease, seq++, "BackupDryRun", new { BackupId = yEntry.Entry.BackupId + ".pbcfg.json" })).ValidationErrors);
            }
            await File.WriteAllTextAsync(Path.Combine(roots.LocalRoot, "Tampered.pbcfg.json"), bkp1Raw.Replace("\"VI\"", "\"EN\"", StringComparison.Ordinal), Encoding.UTF8);
            Assert.Contains("SHA256_MISMATCH", (await SendAsync(svc, lease, seq++, "BackupDryRun", new { BackupId = "Tampered.pbcfg.json" })).ValidationErrors);
            await File.WriteAllTextAsync(Path.Combine(roots.LocalRoot, "ExtraSecret.pbcfg.json"), "{\"SecretPin\":\"1234\"," + bkp1Raw[1..], Encoding.UTF8);
            Assert.Contains("INVALID_BACKUP_SCHEMA", (await SendAsync(svc, lease, seq++, "BackupDryRun", new { BackupId = "ExtraSecret.pbcfg.json" })).ValidationErrors);
            string delArtifact = Path.Combine(roots.LocalRoot, bkpDel.BackupId + ".pbcfg.json");
            tx.CyclePhase = "Bending"; tx.Stopped = false;
            Assert.Contains(IpcProtocolV1.MachineNotStoppedCode, (await SendAsync(svc, lease, seq++, "BackupDelete", new { bkpDel.BackupId, NameConfirmation = "Disposable_01" })).ValidationErrors);
            tx.CyclePhase = "Idle"; tx.Stopped = true;
            Assert.Contains("CONFIRMATION_MISMATCH", (await SendAsync(svc, lease, seq++, "BackupDelete", new { bkpDel.BackupId, NameConfirmation = "WrongName" })).ValidationErrors);
            Assert.Equal(OperationOutcome.Committed, (await SendAsync(svc, lease, seq++, "BackupDelete", new { bkpDel.BackupId, NameConfirmation = "Disposable_01" })).Receipt.Outcome);
            var postDelList = Data<BackupStatusDto>(await SendAsync(svc, lease, seq++, "BackupList"));
            Assert.True(File.Exists(delArtifact) && postDelList.LastBackupId == bkp1.BackupId && postDelList.Entries.All(e => e.BackupId != bkpDel.BackupId));
            Assert.Contains("PREIMAGE_REQUIRED", (await SendAsync(svc, lease, seq++, "BackupApplyRestore", new { bkp1.BackupId, MachineIdConfirmation = "M-C41-01" })).ValidationErrors);
            preimage = Data<BackupEntryDto>(await SendAsync(svc, lease, seq++, "BackupSavePreimage", new { bkp1.BackupId }));
            Assert.True(preimage.ProtectedCopy);
            Assert.Contains("PROTECTED_BACKUP_CANNOT_DELETE", (await SendAsync(svc, lease, seq++, "BackupDelete", new { preimage.BackupId, NameConfirmation = "Preimage_" + bkp1.BackupId })).ValidationErrors);
            Assert.Contains("CONFIRMATION_MISMATCH", (await SendAsync(svc, lease, seq++, "BackupApplyRestore", new { bkp1.BackupId, MachineIdConfirmation = "WRONG-ID" })).ValidationErrors);
            var applyRes = await SendAsync(svc, lease, seq++, "BackupApplyRestore", new { bkp1.BackupId, MachineIdConfirmation = "M-C41-01" });
            var applySnap = Snap(applyRes);
            Assert.True(applyRes.Receipt.Outcome == OperationOutcome.Committed && applySnap.ParametersQuit!.RestartRequired && applySnap.LanguageCode == "EN" && applySnap.OperatingMode == "SEMI" && !applySnap.MachineReady && Assert.Single(applySnap.Parts).ValidationRequired);
            Assert.Contains("RESTART_REQUIRED_PENDING", (await SendAsync(svc, lease, seq++, "SetLanguage", new { LanguageCode = "VI" })).ValidationErrors);
            Assert.Contains("RESTORE_VERIFICATION_PENDING", (await SendAsync(svc, lease, seq++, "BackupSavePreimage", new { bkp1.BackupId })).ValidationErrors);
            Assert.Contains("RESTORE_VERIFICATION_PENDING", (await SendAsync(svc, lease, seq++, "TransportCommand", new { Operation = "StartCycle", ParametersJson = "{}" })).ValidationErrors);
            Assert.Contains("RESTART_REQUIRED_BEFORE_VERIFY", (await SendAsync(svc, lease, seq++, "BackupPostVerify")).ValidationErrors);
        }

        using (var rebooted = new CoreApplicationService("M-C41-01", dbPath, tx, () => 2_000, MachineProfileKind.DualY1Y2, roots, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            var hs2 = rebooted.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-c41", null, null));
            string lease2 = hs2.LeaseId!;
            var bootSnap = FromJson<FullStateSnapshotDto>(hs2.FullStateSnapshotJson!);
            Assert.True(bootSnap.LanguageCode == "VI" && bootSnap.OperatingMode == "AUTO" && !bootSnap.MachineReady && Assert.Single(bootSnap.Parts).ValidationRequired && rebooted.BackupRestore.RestoreStage == "VERIFY_REQUIRED");
            await SendAsync(rebooted, lease2, seq++, "SetTestRole", new { Role = UserRole.Service });
            Assert.Contains("RESTORE_VERIFICATION_PENDING", (await SendAsync(rebooted, lease2, seq++, "BackupSavePreimage", new { bkp1.BackupId })).ValidationErrors);
            Assert.Contains("RESTORE_VERIFICATION_PENDING", (await SendAsync(rebooted, lease2, seq++, "TransportCommand", new { Operation = "StartCycle", ParametersJson = "{}" })).ValidationErrors);
            var verifyRes = await SendAsync(rebooted, lease2, seq++, "BackupPostVerify");
            var verifySnap = Snap(verifyRes);
            Assert.True(verifyRes.Receipt.Outcome == OperationOutcome.Committed && !verifySnap.ParametersQuit!.RestartRequired && !verifySnap.MachineReady && rebooted.BackupRestore.RestoreStage == "VERIFIED_SIM");
            Assert.Contains("PROTECTED_BACKUP_CANNOT_DELETE", (await SendAsync(rebooted, lease2, seq++, "BackupDelete", new { bkp1.BackupId, NameConfirmation = "Baseline_VI" })).ValidationErrors);
        }
    }

    [Fact]
    public async Task BackupRollback_AndTransferExportImportDxfIpc_PersistUnusableDraftToolsAcrossSqliteRestart()
    {
        var (_, db1, roots1) = CreateSandbox(); var (_, db2, roots2) = CreateSandbox(); var tx = new ControllableTransport(); int seq = 1;
        using (var svc1 = new CoreApplicationService("M-RB-01", db1, tx, () => 1_000, MachineProfileKind.DualY1Y2, roots1, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            string lease = svc1.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-rb", null, null)).LeaseId!;
            await SendAsync(svc1, lease, seq++, "SavePart", SamplePartJson("PART-EXP-1"));
            var expRes = await SendAsync(svc1, lease, seq++, "TransferExportPackage", new { Zone = TransferZoneKind.Usb, PackageName = "ShopPkg01", SelectedKeys = new[] { FileTransferService.MakePartKey("PART-EXP-1") }, IncludeDependenciesConsent = true, Comment = "Export IPC" });
            Assert.Equal(OperationOutcome.Committed, expRes.Receipt.Outcome);
            File.Copy(Path.Combine(roots1.UsbRoot, "ShopPkg01.pblib.json"), Path.Combine(roots2.UsbRoot, "ShopPkg01.pblib.json"));

            await SendAsync(svc1, lease, seq++, "SetTestRole", new { Role = UserRole.Service });
            var bkpVi = Data<BackupEntryDto>(await SendAsync(svc1, lease, seq++, "BackupCreate", new { Name = "Snap_VI", Comment = "" }));
            await SendAsync(svc1, lease, seq++, "SetLanguage", new { LanguageCode = "EN" });
            await SendAsync(svc1, lease, seq++, "BackupSavePreimage", new { bkpVi.BackupId });
            await SendAsync(svc1, lease, seq++, "BackupApplyRestore", new { bkpVi.BackupId, MachineIdConfirmation = "M-RB-01" });
            var rbRes = await SendAsync(svc1, lease, seq++, "BackupRollback");
            Assert.True(rbRes.Receipt.Outcome == OperationOutcome.Committed && Snap(rbRes).ParametersQuit!.RestartRequired && !Snap(rbRes).MachineReady);
            Assert.Contains("RESTART_REQUIRED_PENDING", (await SendAsync(svc1, lease, seq++, "TransferExportPackage", new { Zone = TransferZoneKind.Usb, PackageName = "BlockedPkg", SelectedKeys = new[] { FileTransferService.MakePartKey("PART-EXP-1") }, IncludeDependenciesConsent = true })).ValidationErrors);
        }
        using (var rbBoot = new CoreApplicationService("M-RB-01", db1, tx, () => 2_000, MachineProfileKind.DualY1Y2, roots1, allowTestRoleOverride: true, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            var hsRb = rbBoot.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-rb", null, null));
            Assert.Equal("EN", FromJson<FullStateSnapshotDto>(hsRb.FullStateSnapshotJson!).LanguageCode);
            await SendAsync(rbBoot, hsRb.LeaseId!, seq++, "SetTestRole", new { Role = UserRole.Service });
            Assert.True((await SendAsync(rbBoot, hsRb.LeaseId!, seq++, "BackupPostVerify")).Receipt.Outcome == OperationOutcome.Committed && rbBoot.BackupRestore.RestoreStage == "VERIFIED_SIM");
        }

        string dxfRect = "0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n0\nLWPOLYLINE\n90\n4\n70\n1\n10\n0\n20\n0\n10\n24\n20\n0\n10\n24\n20\n65\n10\n0\n20\n65\n0\nENDSEC\n0\nEOF\n";
        await File.WriteAllTextAsync(Path.Combine(roots2.UsbRoot, "draft_punch.dxf"), dxfRect, new UTF8Encoding(false));
        using (var svc2 = new CoreApplicationService("M-IMP-02", db2, tx, () => 1_000, MachineProfileKind.DualY1Y2, roots2, devSeedFlag: AuthService.DevSeedRequiredFlag))
        {
            string lease = svc2.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-imp", null, null)).LeaseId!;
            Assert.Contains(IpcProtocolV1.AuthRoleForbiddenCode, (await SendAsync(svc2, lease, seq++, "SetTestRole", new { Role = UserRole.Service })).ValidationErrors);
            Assert.Equal(2, Data<IReadOnlyList<TransferZoneFileDto>>(await SendAsync(svc2, lease, seq++, "TransferListZone", new { Zone = TransferZoneKind.Usb })).Count);
            Assert.Equal("ShopPkg01", Data<TransferPackageEnvelope>(await SendAsync(svc2, lease, seq++, "TransferInspectPackage", new { Zone = TransferZoneKind.Usb, RelativeFileName = "ShopPkg01.pblib.json" })).Manifest.PackageId);
            var conflicts = new Dictionary<string, TransferConflictDecision> { ["PUNCH_PUNCH-STD-86"] = new(TransferConflictAction.Rename, "Imported Punch 86"), ["DIE_DIE-V24-88"] = new(TransferConflictAction.Rename, "Imported Die V24"), ["MATERIAL_MAT-S235-3MM"] = new(TransferConflictAction.Rename, "Imported S235") };
            svc2.Owners.SetDirty(OwnerRegistry.PartOwner, true);
            Assert.Contains("DIRTY_OWNER_BLOCKED", (await SendAsync(svc2, lease, seq++, "TransferImportPackage", new { Zone = TransferZoneKind.Usb, RelativeFileName = "ShopPkg01.pblib.json", ConflictDecisions = conflicts })).ValidationErrors);
            svc2.Owners.SetDirty(OwnerRegistry.PartOwner, false);
            tx.CyclePhase = "Bending"; tx.Stopped = false;
            Assert.Contains(IpcProtocolV1.MachineNotStoppedCode, (await SendAsync(svc2, lease, seq++, "TransferImportPackage", new { Zone = TransferZoneKind.Usb, RelativeFileName = "ShopPkg01.pblib.json", ConflictDecisions = conflicts })).ValidationErrors);
            tx.CyclePhase = "Idle"; tx.Stopped = true;
            var impRes = await SendAsync(svc2, lease, seq++, "TransferImportPackage", new { Zone = TransferZoneKind.Usb, RelativeFileName = "ShopPkg01.pblib.json", ConflictDecisions = conflicts });
            Assert.True(impRes.Receipt.Outcome == OperationOutcome.Committed && Snap(impRes).ActivePartId is null);
            Assert.Contains("INVALID_DRAFT_TOOL", (await SendAsync(svc2, lease, seq++, "TransferImportDxfTool", new { Zone = TransferZoneKind.Usb, RelativeFileName = "draft_punch.dxf", ToolKind = "PUNCH", ToolId = "bad/id", Name = "Custom DXF Punch" })).ValidationErrors);
            Assert.Equal(OperationOutcome.Committed, (await SendAsync(svc2, lease, seq++, "TransferImportDxfTool", new { Zone = TransferZoneKind.Usb, RelativeFileName = "draft_punch.dxf", ToolKind = "PUNCH", ToolId = "P-DXF-99", Name = "Custom DXF Punch", RadiusMm = 1.2, AngleDeg = 86.0 })).Receipt.Outcome);
            Assert.Equal(OperationOutcome.Committed, (await SendAsync(svc2, lease, seq++, "TransferImportDxfTool", new { Zone = TransferZoneKind.Usb, RelativeFileName = "draft_punch.dxf", ToolKind = "DIE", ToolId = "D-DXF-99", Name = "Custom DXF Die", VOpeningMm = 16.0, RadiusMm = 1.5, AngleDeg = 88.0 })).Receipt.Outcome);
        }
        using (var svc2Reboot = new CoreApplicationService("M-IMP-02", db2, tx, () => 2_000, MachineProfileKind.DualY1Y2))
        {
            Assert.EndsWith(Path.Combine("zones", "local"), svc2Reboot.TransferRoots.LocalRoot, StringComparison.OrdinalIgnoreCase);
            var snap = FromJson<FullStateSnapshotDto>(svc2Reboot.HandleHandshake(new HandshakeRequest(ProtocolVersion.Current, "hmi-imp", null, null)).FullStateSnapshotJson!);
            var dxfPunch = Assert.Single(snap.Punches, p => p.PunchId == "P-DXF-99");
            var dxfDie = Assert.Single(snap.Dies, d => d.DieId == "D-DXF-99");
            var impPunch = Assert.Single(snap.Punches, p => p.Name == "Imported Punch 86");
            Assert.True(!dxfPunch.GeometryUsable && dxfPunch.HeightMm == 65.0 && !dxfDie.GeometryUsable && !impPunch.GeometryUsable && Assert.Single(snap.Parts).ValidationRequired && !snap.MachineReady);
        }
    }
}
