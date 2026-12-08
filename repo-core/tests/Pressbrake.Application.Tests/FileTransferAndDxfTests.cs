using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class FileTransferAndDxfTests
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static Task WriteZoneAsync(string dir, string name, string text) => File.WriteAllTextAsync(Path.Combine(dir, name), text, Utf8NoBom);
    private static async Task ResealMutatedAsync(string dir, string name, string rawJson, Func<TransferPackageEnvelope, TransferPackageEnvelope> mutator)
    {
        static string Sha(string s) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(s)));
        var env = mutator(System.Text.Json.JsonSerializer.Deserialize<TransferPackageEnvelope>(rawJson, ContractJson.DefaultOptions)!);
        var entries = env.Entries.ToDictionary(e => e.Path, e => e.PayloadJson);
        var items = env.Items.Select(i => i with { SizeBytes = Encoding.UTF8.GetByteCount(entries[i.Path]), Sha256Hex = Sha(entries[i.Path]) }).ToArray();
        string mSha = Sha(System.Text.Json.JsonSerializer.Serialize(new { env.Manifest.PackageId, env.Manifest.SchemaVersion, env.Unit, env.Profile, env.Purpose, env.Comment, Items = (IReadOnlyList<TransferItemDescriptor>)items }, ContractJson.DefaultOptions));
        await WriteZoneAsync(dir, name, System.Text.Json.JsonSerializer.Serialize(env with { Items = items, Manifest = env.Manifest with { Sha256Hex = mSha, SizeBytes = items.Sum(x => x.SizeBytes) } }, ContractJson.DefaultOptions));
    }
    private static TransferPackageEnvelope MutatePartEntry(TransferPackageEnvelope env, Action<JsonObject> edit)
        => env with { Entries = env.Entries.Select(x => { if (!x.Path.Contains("PART_", StringComparison.Ordinal)) return x; var obj = JsonNode.Parse(x.PayloadJson)!.AsObject(); edit(obj); return x with { PayloadJson = obj.ToJsonString() }; }).ToArray() };
    private static (TransferZoneRoots Roots, FileTransferService Svc) CreateZoneFixture(int ioTimeoutMs = 3_000, Func<CancellationToken, Task>? ioHook = null, Func<FileSystemInfo, FileAttributes>? attrReader = null)
    {
        string baseDir = Path.Combine(Path.GetTempPath(), "pb-b3-u1a-" + Guid.NewGuid().ToString("N"));
        var roots = new TransferZoneRoots(Path.Combine(baseDir, "local"), Path.Combine(baseDir, "usb"), Path.Combine(baseDir, "smb-lan2"));
        Directory.CreateDirectory(roots.LocalRoot); Directory.CreateDirectory(roots.UsbRoot); Directory.CreateDirectory(roots.SmbLan2Root);
        return (roots, new FileTransferService(roots, ioTimeoutMs, ioHook, attrReader));
    }
    private static TransferLibraryState DemoLibrary(MachineProfileKind kind = MachineProfileKind.DualY1Y2, string? activePartId = null)
    {
        var mat = new MaterialDto("MAT-S235", "S235 Steel", 1, 420.0, 210.0, 0.44, true, "DEMO");
        var punch = new PunchDto("PUNCH-86", "Gooseneck 86", 2, 120.0, 1.0, 86.0, 50.0, true, "VERIFIED");
        var die = new DieDto("DIE-V24", "Die V24 88", 3, 24.0, 60.0, 2.0, 88.0, 80.0, true, "VERIFIED");
        var calc = new BendCalculationDto(CalculationStatus.CalculatedSim, 90.0, 9.1, 90.9, 90.9, null, new ForceAdvisoryDto("UTS_TENSILE_NOMINAL", 15000.0, 30.0, 1.53, 3.06, 12.0, 50.0, ForceAdvisoryDto.RequiredBadge, []), []);
        var part = new PartProgramDto("PART-101", "Bracket Main", 4, mat.MaterialId, 3.0, punch.PunchId, die.DieId, "VI", false, [new BendStepDto(1, 90.0, 500.0, 50.0, 0.0, 100.0, 400.0, 20.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, calc)]);
        return new TransferLibraryState(kind, [part], [punch], [die], [mat], activePartId);
    }
    private static string BuildDxf(int? insUnits, params string[] entityTokens)
    {
        var sb = new StringBuilder();
        if (insUnits.HasValue) sb.Append("0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n").Append(insUnits.Value).Append("\n0\nENDSEC\n");
        sb.Append("0\nSECTION\n2\nENTITIES\n"); foreach (var tok in entityTokens) sb.Append(tok).Append('\n');
        return sb.Append("0\nENDSEC\n0\nEOF\n").ToString();
    }
    [Fact]
    public async Task ZoneIsolation_ExtensionWhitelist_PathTraversal_SizeCap_AndReparseGuard()
    {
        var (roots, svc) = CreateZoneFixture();
        await WriteZoneAsync(roots.LocalRoot, "p1.pbpart.json", "{}");
        await WriteZoneAsync(roots.UsbRoot, "tool.dxf", BuildDxf(4, "0", "LWPOLYLINE", "90", "3", "70", "1", "10", "0", "20", "0", "10", "20", "20", "0", "10", "10", "20", "50"));
        await WriteZoneAsync(roots.UsbRoot, "ignored.exe", "MZ"); await WriteZoneAsync(roots.SmbLan2Root, "cfg.pbcfg.json", "{}");
        Assert.Equal("INVALID_TRANSFER_ZONE", (await svc.ListZoneFilesAsync(TransferZoneKind.Unknown, UserRole.Setup)).ErrorCode);
        Assert.Equal(["p1.pbpart.json"], (await svc.ListZoneFilesAsync(TransferZoneKind.Local, UserRole.Operator)).Value!.Select(f => f.FileName));
        Assert.Equal(["tool.dxf"], (await svc.ListZoneFilesAsync(TransferZoneKind.Usb, UserRole.Operator)).Value!.Select(f => f.FileName));
        Assert.Equal(["cfg.pbcfg.json"], (await svc.ListZoneFilesAsync(TransferZoneKind.SmbLan2, UserRole.Setup)).Value!.Select(f => f.FileName));
        Assert.Equal("ROLE_FORBIDDEN", (await svc.ImportDxfFromZoneAsync(TransferZoneKind.Usb, "tool.dxf", UserRole.Operator)).ErrorCode);
        Assert.Equal("PATH_TRAVERSAL_REJECTED", (await svc.ImportDxfFromZoneAsync(TransferZoneKind.Usb, "../p1.pbpart.json", UserRole.Setup)).ErrorCode);
        Assert.Equal(50.0, (await svc.ImportDxfFromZoneAsync(TransferZoneKind.Usb, "tool.dxf", UserRole.Setup)).Value!.HeightMm);
        foreach (var bad in new[] { "../p1.pbpart.json", "sub/../../p1.pbpart.json", "/etc/p1.pbpart.json", "\\\\srv\\share\\p1.pbpart.json", "C:\\p1.pbpart.json" })
            Assert.Equal("PATH_TRAVERSAL_REJECTED", (await svc.ReadRawZoneFileAsync(TransferZoneKind.Local, bad, UserRole.Setup)).ErrorCode);
        foreach (var invalid in new[] { "", "   ", "bad\u0007name.dxf", "CON.dxf", "bad*name.dxf", ".dxf" })
            Assert.Equal("INVALID_TRANSFER_FILE_NAME", (await svc.ReadRawZoneFileAsync(TransferZoneKind.Local, invalid, UserRole.Setup)).ErrorCode);
        foreach (var badExt in new[] { "malware.exe", "plain.json", "archive.zip" })
            Assert.Equal("EXTENSION_NOT_ALLOWED", (await svc.ReadRawZoneFileAsync(TransferZoneKind.Local, badExt, UserRole.Setup)).ErrorCode);
        string subDir = Path.Combine(roots.UsbRoot, "nested"); Directory.CreateDirectory(subDir);
        string nestedFile = Path.Combine(subDir, "item.pblib.json"); await WriteZoneAsync(subDir, "item.pblib.json", "{}");
        var leafCheck = new FileTransferService(roots, attributeReader: fsi => string.Equals(fsi.FullName, Path.GetFullPath(nestedFile), StringComparison.OrdinalIgnoreCase) ? FileAttributes.ReparsePoint : fsi.Attributes);
        Assert.Equal("SYMLINK_REPARSE_REJECTED", (await leafCheck.ReadRawZoneFileAsync(TransferZoneKind.Usb, "nested/item.pblib.json", UserRole.Setup)).ErrorCode);
        var ancestorCheck = new FileTransferService(roots, attributeReader: fsi => string.Equals(fsi.FullName, Path.GetFullPath(subDir), StringComparison.OrdinalIgnoreCase) ? FileAttributes.Directory | FileAttributes.ReparsePoint : fsi.Attributes);
        Assert.Equal("SYMLINK_REPARSE_REJECTED", (await ancestorCheck.ReadRawZoneFileAsync(TransferZoneKind.Usb, "nested/item.pblib.json", UserRole.Setup)).ErrorCode);
        var danglingCheck = new FileTransferService(roots, attributeReader: fsi => string.Equals(fsi.Name, "dangling.pblib.json", StringComparison.OrdinalIgnoreCase) ? FileAttributes.ReparsePoint : fsi.Attributes);
        Assert.Equal("SYMLINK_REPARSE_REJECTED", (await danglingCheck.ReadRawZoneFileAsync(TransferZoneKind.Usb, "dangling.pblib.json", UserRole.Setup)).ErrorCode);
        await using (var fs = new FileStream(Path.Combine(roots.LocalRoot, "huge.dxf"), FileMode.CreateNew, FileAccess.Write, FileShare.None)) fs.SetLength(FileTransferService.MaxRawFileBytes + 1);
        Assert.Equal("FILE_SIZE_LIMIT_EXCEEDED", (await svc.ReadRawZoneFileAsync(TransferZoneKind.Local, "huge.dxf", UserRole.Setup)).ErrorCode);
    }
    [Fact]
    public async Task AsyncIoTimeoutAndStructuredErrors_MapWithoutHangingOrExposingPaths()
    {
        var (_, slowSvc) = CreateZoneFixture(ioTimeoutMs: 60, ioHook: _ => Task.Delay(2_000));
        var sw = Stopwatch.StartNew(); var listRes = await slowSvc.ListZoneFilesAsync(TransferZoneKind.SmbLan2, UserRole.Setup); sw.Stop();
        Assert.True(!listRes.Succeeded && listRes.ErrorCode == "TRANSFER_IO_TIMEOUT" && sw.ElapsedMilliseconds < 1_500);
        int unobserved = 0;
        EventHandler<UnobservedTaskExceptionEventArgs> handler = (_, e) => { Interlocked.Increment(ref unobserved); e.SetObserved(); };
        TaskScheduler.UnobservedTaskException += handler;
        try
        {
            var (_, lateFaultSvc) = CreateZoneFixture(ioTimeoutMs: 30, ioHook: async _ => { await Task.Delay(80); throw new InvalidOperationException("abandoned-io-fault"); });
            Assert.Equal("TRANSFER_IO_TIMEOUT", (await lateFaultSvc.ListZoneFilesAsync(TransferZoneKind.SmbLan2, UserRole.Setup)).ErrorCode);
            await Task.Delay(120);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Assert.Equal(0, Volatile.Read(ref unobserved));
        }
        finally { TaskScheduler.UnobservedTaskException -= handler; }
        var (_, ioErrSvc) = CreateZoneFixture(ioHook: _ => throw new IOException("sim-disk-err"));
        Assert.Equal("TRANSFER_IO_ERROR", (await ioErrSvc.ListZoneFilesAsync(TransferZoneKind.Local, UserRole.Setup)).ErrorCode);
        var (_, aclErrSvc) = CreateZoneFixture(ioHook: _ => throw new UnauthorizedAccessException("sim-acl-err"));
        Assert.Equal("TRANSFER_ACCESS_DENIED", (await aclErrSvc.ListZoneFilesAsync(TransferZoneKind.Local, UserRole.Setup)).ErrorCode);
    }
    [Fact]
    public async Task Export_StripsRuntimeState_EnforcesDependencyClosure_PackageCaps_NoOverwrite_AndSha256Tamper()
    {
        var (roots, svc) = CreateZoneFixture(); var lib = DemoLibrary(); string pKey = FileTransferService.MakePartKey("PART-101");
        Assert.Equal("DEPENDENCY_CLOSURE_REQUIRED", (await svc.ExportPackageAsync(new(TransferZoneKind.Usb, UserRole.Operator, "PkgNoDeps", lib, [pKey], false))).ErrorCode);
        Assert.Equal("DEPENDENCY_SNAPSHOT_MISMATCH", (await svc.ExportPackageAsync(new(TransferZoneKind.Usb, UserRole.Operator, "PkgBadPin", lib with { PinnedPartRevisions = new Dictionary<string, PartDependencyPin> { ["PART-101"] = new(1, 99, 3) } }, [pKey], true))).ErrorCode);
        var manyPunches = Enumerable.Range(1, 65).Select(i => new PunchDto($"P-{i}", $"Punch {i}", 1, 100.0, 1.0, 86.0, null, false, "DEMO")).ToArray();
        Assert.Equal("PACKAGE_ITEM_LIMIT_EXCEEDED", (await svc.ExportPackageAsync(new(TransferZoneKind.Usb, UserRole.Setup, "TooMany", lib with { Punches = manyPunches }, manyPunches.Select(x => FileTransferService.MakePunchKey(x.PunchId)).ToArray()))).ErrorCode);
        var expOk = await svc.ExportPackageAsync(new(TransferZoneKind.Usb, UserRole.Operator, "PkgValid_01", lib, [pKey], true, "Shift A batch"));
        Assert.True(expOk.Succeeded && expOk.Value!.SchemaVersion == FileTransferService.RequiredSchemaVersion && expOk.Value.IncludedIds.Count == 4);
        Assert.Equal("PACKAGE_ALREADY_EXISTS", (await svc.ExportPackageAsync(new(TransferZoneKind.Usb, UserRole.Operator, "PkgValid_01", lib, [pKey], true))).ErrorCode);
        var inspected = await svc.InspectPackageAsync(TransferZoneKind.Usb, "PkgValid_01.pblib.json", UserRole.Operator, MachineProfileKind.DualY1Y2);
        Assert.DoesNotContain("CalculatedSim", inspected.Value!.Entries.Single(e => e.Path == "data/PART_PART-101.json").PayloadJson, StringComparison.Ordinal);
        Assert.Equal("PROFILE_MISMATCH", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "PkgValid_01.pblib.json", UserRole.Operator, MachineProfileKind.SingleY)).ErrorCode);
        string rawJson = await File.ReadAllTextAsync(Path.Combine(roots.UsbRoot, "PkgValid_01.pblib.json"), Encoding.UTF8);
        await File.WriteAllTextAsync(Path.Combine(roots.UsbRoot, "PkgTampered.pblib.json"), rawJson.Replace("500", "525", StringComparison.Ordinal), Encoding.UTF8);
        Assert.Equal("SHA256_MISMATCH", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "PkgTampered.pblib.json", UserRole.Setup)).ErrorCode);
        await WriteZoneAsync(roots.UsbRoot, "BadSchema.pblib.json", rawJson.Replace("PB_TRANSFER_FIXTURE/1", "OEM_PKG/9", StringComparison.Ordinal));
        Assert.Equal("UNSUPPORTED_PACKAGE_SCHEMA", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "BadSchema.pblib.json", UserRole.Setup)).ErrorCode);
        await WriteZoneAsync(roots.UsbRoot, "BadUnit.pblib.json", rawJson.Replace("\"Unit\":\"mm\"", "\"Unit\":\"inch\"", StringComparison.Ordinal));
        Assert.Equal("UNSUPPORTED_PACKAGE_UNIT", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "BadUnit.pblib.json", UserRole.Setup)).ErrorCode);
        await WriteZoneAsync(roots.UsbRoot, "BadPath.pblib.json", rawJson.Replace("data/PART_PART-101.json", "../PART_PART-101.json", StringComparison.Ordinal));
        Assert.Equal("INVALID_ENTRY_PATH", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "BadPath.pblib.json", UserRole.Setup)).ErrorCode);
        await WriteZoneAsync(roots.UsbRoot, "BadRestr.pblib.json", rawJson.Replace("\"production-data\"", "\"parameters\"", StringComparison.Ordinal));
        Assert.Equal("RESTRICTED_GROUP_FORBIDDEN", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "BadRestr.pblib.json", UserRole.Service)).ErrorCode);
        await ResealMutatedAsync(roots.UsbRoot, "EmptyDeps.pblib.json", rawJson, e => e with { Items = e.Items.Select(i => i.Kind == "part" ? i with { Deps = [] } : i).ToArray() });
        Assert.Equal("DEPENDENCY_CLOSURE_MISSING", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "EmptyDeps.pblib.json", UserRole.Setup)).ErrorCode);
        await ResealMutatedAsync(roots.UsbRoot, "NullBend.pblib.json", rawJson, e => MutatePartEntry(e, o => o["Bends"] = new JsonArray((JsonNode?)null)));
        Assert.Equal("INVALID_PACKAGE_SCHEMA", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "NullBend.pblib.json", UserRole.Setup)).ErrorCode);
        await ResealMutatedAsync(roots.UsbRoot, "NegThick.pblib.json", rawJson, e => MutatePartEntry(e, o => o["ThicknessMm"] = -3.0));
        Assert.Equal("INVALID_PACKAGE_SCHEMA", (await svc.InspectPackageAsync(TransferZoneKind.Usb, "NegThick.pblib.json", UserRole.Setup)).ErrorCode);
    }
    [Fact]
    public async Task RoleGates_ConflictModes_SkipRenameOverwrite_AndImportedToolGeometryUsableFalse()
    {
        var (_, svc) = CreateZoneFixture(); var sourceLib = DemoLibrary();
        string pKey = FileTransferService.MakePartKey("PART-101"), puKey = FileTransferService.MakePunchKey("PUNCH-86"), dKey = FileTransferService.MakeDieKey("DIE-V24"), mKey = FileTransferService.MakeMaterialKey("MAT-S235");
        Assert.Equal("ROLE_FORBIDDEN", (await svc.ExportPackageAsync(new(TransferZoneKind.SmbLan2, UserRole.Operator, "SmbDenied", sourceLib, [pKey], true))).ErrorCode);
        Assert.True((await svc.ExportPackageAsync(new(TransferZoneKind.SmbLan2, UserRole.Setup, "SmbPkg", sourceLib, [pKey], true))).Succeeded);
        Assert.Equal("ROLE_FORBIDDEN", (await svc.InspectPackageAsync(TransferZoneKind.SmbLan2, "SmbPkg.pblib.json", UserRole.Operator)).ErrorCode);
        Assert.True((await svc.ExportPackageAsync(new(TransferZoneKind.Usb, UserRole.Operator, "UsbPkg", sourceLib, [pKey], true))).Succeeded);
        var emptyTarget = new TransferLibraryState(MachineProfileKind.DualY1Y2, [], [], [], []);
        Assert.Equal("ROLE_FORBIDDEN", (await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Operator, "UsbPkg.pblib.json", emptyTarget))).ErrorCode);
        Assert.Equal("DEPENDENCY_CLOSURE_MISSING", (await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Setup, "UsbPkg.pblib.json", emptyTarget, ConflictDecisions: new Dictionary<string, TransferConflictDecision> { [puKey] = new(TransferConflictAction.Skip) }))).ErrorCode);
        Assert.Equal("ALL_ITEMS_SKIPPED", (await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Setup, "UsbPkg.pblib.json", emptyTarget, SelectedKeys: [puKey], ConflictDecisions: new Dictionary<string, TransferConflictDecision> { [puKey] = new(TransferConflictAction.Skip) }))).ErrorCode);
        var firstImport = await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Setup, "UsbPkg.pblib.json", emptyTarget));
        var importedPart = Assert.Single(firstImport.Value!.UpdatedLibrary.Parts);
        Assert.True(!Assert.Single(firstImport.Value.UpdatedLibrary.Punches).GeometryUsable && !Assert.Single(firstImport.Value.UpdatedLibrary.Dies).GeometryUsable && importedPart.ValidationRequired && importedPart.Revision == 1);
        Assert.Equal(new PartDependencyPin(1, 1, 1), firstImport.Value.UpdatedLibrary.PinnedPartRevisions![importedPart.PartId]);
        var opImport = await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Operator, "UsbPkg.pblib.json", sourceLib with { Parts = [] }, SelectedKeys: [pKey]));
        Assert.Equal(new PartDependencyPin(1, 2, 3), opImport.Value!.UpdatedLibrary.PinnedPartRevisions![Assert.Single(opImport.Value.UpdatedLibrary.Parts).PartId]);
        Assert.Equal("UNRESOLVED_CONFLICT", (await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Setup, "UsbPkg.pblib.json", firstImport.Value.UpdatedLibrary))).ErrorCode);
        var overwriteRef = new Dictionary<string, TransferConflictDecision> { [pKey] = new(TransferConflictAction.Skip), [puKey] = new(TransferConflictAction.Overwrite), [dKey] = new(TransferConflictAction.Skip), [mKey] = new(TransferConflictAction.Skip) };
        Assert.Equal("OVERWRITE_ACTIVE_OR_REFERENCED_FORBIDDEN", (await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Setup, "UsbPkg.pblib.json", firstImport.Value.UpdatedLibrary, ConflictDecisions: overwriteRef))).ErrorCode);
        var mixed = new Dictionary<string, TransferConflictDecision> { [pKey] = new(TransferConflictAction.Overwrite), [puKey] = new(TransferConflictAction.Rename, "Gooseneck 86 V2"), [dKey] = new(TransferConflictAction.Rename, "Die V24 V2"), [mKey] = new(TransferConflictAction.Rename, "S235 V2") };
        Assert.Equal("OVERWRITE_ACTIVE_OR_REFERENCED_FORBIDDEN", (await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Setup, "UsbPkg.pblib.json", firstImport.Value.UpdatedLibrary with { ActivePartId = importedPart.PartId }, ConflictDecisions: mixed))).ErrorCode);
        var resolved = await svc.ImportPackageAsync(new(TransferZoneKind.Usb, UserRole.Service, "UsbPkg.pblib.json", firstImport.Value.UpdatedLibrary, ConflictDecisions: mixed));
        var overPart = Assert.Single(resolved.Value!.UpdatedLibrary.Parts);
        Assert.True(overPart.PartId == importedPart.PartId && overPart.Revision == 2 && resolved.Value.UpdatedLibrary.Punches.Count == 2 && resolved.Value.UpdatedLibrary.Punches.All(p => !p.GeometryUsable));
    }
    [Fact]
    public void DxfImporter_UnitsMmInchesAndAssumed_LineArcLoop_ClosedLwPolylineWithBulge_AndDraftTools()
    {
        var mmRes = DxfProfileImporter.Parse(BuildDxf(4, "0", "LINE", "10", "0.0", "20", "10.0", "11", "0.0", "21", "100.0", "0", "LINE", "10", "0.0", "20", "100.0", "11", "20.0", "21", "100.0", "0", "LINE", "10", "20.0", "20", "100.0", "11", "20.0", "21", "10.0", "0", "ARC", "10", "10.0", "20", "10.0", "40", "10.0", "50", "180.0", "51", "360.0"));
        Assert.True(mmRes.Succeeded && mmRes.Profile!.Warnings.Count == 0 && mmRes.Profile.ContourMm.Count > 6);
        Assert.Equal(20.0, mmRes.Profile.WidthMm, 3); Assert.Equal(100.0, mmRes.Profile.HeightMm, 3);
        var inRes = DxfProfileImporter.Parse(BuildDxf(1, "0", "LWPOLYLINE", "90", "4", "70", "1", "10", "0.0", "20", "0.0", "42", "0.0", "10", "2.0", "20", "0.0", "42", "1.0", "10", "2.0", "20", "4.0", "42", "0.0", "10", "0.0", "20", "4.0", "42", "0.0"));
        Assert.True(inRes.Succeeded && inRes.Profile!.UnitScaleToMm == 25.4);
        Assert.Equal(4.0 * 25.4, inRes.Profile.WidthMm, 2); Assert.Equal(4.0 * 25.4, inRes.Profile.HeightMm, 2);
        Assert.Contains("DXF_UNITS_ASSUMED_MM", DxfProfileImporter.Parse(BuildDxf(null, "0", "LWPOLYLINE", "90", "3", "70", "1", "10", "0", "20", "0", "10", "10", "20", "0", "10", "5", "20", "20") + "\n\n\n").Profile!.Warnings);
        var draftPunch = DxfProfileImporter.CreateDraftPunch("P-DXF-1", "Imported Punch", mmRes.Profile, radiusMm: 1.5, angleDeg: 86.0);
        var draftDie = DxfProfileImporter.CreateDraftDie("D-DXF-1", "Imported Die", inRes.Profile);
        Assert.True(!draftPunch.GeometryUsable && draftPunch.MaxLoadTonPerMeter is null && draftPunch.Provenance == DxfProfileImporter.UnverifiedProvenance && draftPunch.HeightMm == mmRes.Profile.HeightMm);
        Assert.True(!draftDie.GeometryUsable && draftDie.MaxLoadTonPerMeter is null && draftDie.Provenance == DxfProfileImporter.UnverifiedProvenance && draftDie.HeightMm == inRes.Profile.HeightMm);
    }
    [Fact]
    public void DxfImporter_RejectsOpen_SelfIntersecting_Degenerate_UnsupportedUnits_NonFinite_Oversized_AndEntityCap()
    {
        Assert.Equal("DXF_OPEN_CONTOUR", DxfProfileImporter.Parse(BuildDxf(4, "0", "LINE", "10", "0", "20", "0", "11", "10", "21", "0", "0", "LINE", "10", "10", "20", "0", "11", "10", "21", "10")).ErrorCode);
        Assert.Equal("DXF_SELF_INTERSECTING_CONTOUR", DxfProfileImporter.Parse(BuildDxf(4, "0", "LWPOLYLINE", "90", "4", "70", "1", "10", "0", "20", "0", "10", "20", "20", "20", "10", "0", "20", "20", "10", "20", "20", "0")).ErrorCode);
        Assert.Equal("DXF_DEGENERATE_CONTOUR", DxfProfileImporter.Parse(BuildDxf(4, "0", "LWPOLYLINE", "90", "3", "70", "1", "10", "0", "20", "0", "10", "0.01", "20", "0", "10", "0.005", "20", "0.01")).ErrorCode);
        Assert.Equal("DXF_UNSUPPORTED_UNITS", DxfProfileImporter.Parse(BuildDxf(2)).ErrorCode);
        Assert.Equal("DXF_NON_FINITE_VALUE", DxfProfileImporter.Parse(BuildDxf(4, "0", "LINE", "10", "NaN", "20", "0", "11", "10", "21", "0")).ErrorCode);
        Assert.Equal("DXF_COORDINATE_OUT_OF_DOMAIN", DxfProfileImporter.Parse(BuildDxf(4, "0", "LWPOLYLINE", "90", "3", "70", "1", "10", "0", "20", "0", "10", "15000", "20", "0", "10", "0", "20", "50")).ErrorCode);
        Assert.Equal("DXF_EMPTY_CONTOUR", DxfProfileImporter.Parse(BuildDxf(4)).ErrorCode);
        Assert.Equal("DXF_MALFORMED_SYNTAX", DxfProfileImporter.Parse("0\nSECTION\n2\nENTITIES\n0\nEOF\n").ErrorCode);
        Assert.Equal("DXF_MALFORMED_SYNTAX", DxfProfileImporter.Parse("0\nSECTION\n2\nENTITIES\n0\nLWPOLYLINE\n90\n3\n70\n1\n10\n0\n20\n0\n10\n10\n20\n0\n10\n5\n20\n10\n0\nENDSEC\n0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n1\n0\nENDSEC\n0\nEOF\n").ErrorCode);
        Assert.Equal("DXF_UNSUPPORTED_3D_OR_EXTRUSION", DxfProfileImporter.Parse(BuildDxf(4, "0", "LINE", "10", "0", "20", "0", "30", "5.0", "11", "10", "21", "0")).ErrorCode);
        Assert.Equal("DXF_UNSUPPORTED_3D_OR_EXTRUSION", DxfProfileImporter.Parse(BuildDxf(4, "0", "LWPOLYLINE", "230", "-1.0", "90", "3", "70", "1", "10", "0", "20", "0", "10", "10", "20", "0", "10", "5", "20", "10")).ErrorCode);
        var manyVerts = new[] { "0", "LWPOLYLINE", "90", "4097", "70", "1" }.Concat(Enumerable.Range(0, 4097).SelectMany(i => new[] { "10", (i % 97).ToString(), "20", (i / 97).ToString() })).ToArray();
        Assert.Equal("DXF_ENTITY_LIMIT_EXCEEDED", DxfProfileImporter.Parse(BuildDxf(4, manyVerts)).ErrorCode);
        var manyLines = Enumerable.Range(0, 2049).SelectMany(_ => new[] { "0", "LINE", "10", "0", "20", "0", "11", "1", "21", "1" }).ToArray();
        Assert.Equal("DXF_ENTITY_LIMIT_EXCEEDED", DxfProfileImporter.Parse(BuildDxf(4, manyLines)).ErrorCode);
    }
}
