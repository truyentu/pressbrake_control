using System.Text;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Application;

public sealed partial class FileTransferService
{
    private sealed record CanonicalManifestPayload(
        string PackageId,
        string SchemaVersion,
        string Unit,
        string Profile,
        string Purpose,
        string Comment,
        IReadOnlyList<TransferItemDescriptor> Items);

    public async Task<TransferResult<TransferManifestDto>> ExportPackageAsync(
        TransferExportRequest request, CancellationToken ct = default)
    {
        if (request is null || request.Library is null || request.SelectedKeys is not { Count: > 0 })
            return Fail<TransferManifestDto>("INVALID_TRANSFER_SELECTION");
        if (CheckZoneAndRole(request.Zone, request.Role, out string? root, out string? gateErr))
            return Fail<TransferManifestDto>(gateErr!);
        if (!TryProfileCode(request.Library.ProfileKind, out string profileCode))
            return Fail<TransferManifestDto>("INVALID_MACHINE_PROFILE");
        if (!ValidateRunes(request.Comment ?? string.Empty, 160, false, out string normComment))
            return Fail<TransferManifestDto>("INVALID_PACKAGE_COMMENT");
        if (!ResolveExportFileName(request.PackageName, out string pkgStem, out string outFileName, out string nameErr))
            return Fail<TransferManifestDto>(nameErr);
        if (ValidateZonePath(root!, outFileName, out string finalPath, out string[] segs) is { } pathErr)
            return Fail<TransferManifestDto>(pathErr);

        var lib = request.Library;
        var punchesById = lib.Punches.ToDictionary(x => x.PunchId, StringComparer.Ordinal);
        var diesById = lib.Dies.ToDictionary(x => x.DieId, StringComparer.Ordinal);
        var matsById = lib.Materials.ToDictionary(x => x.MaterialId, StringComparer.Ordinal);
        var catalog = new Dictionary<string, (
            string Kind, string SourceId, string Name, long Rev, string? Prof,
            string Json, IReadOnlyList<string> Deps)>(StringComparer.Ordinal);

        foreach (var m in lib.Materials)
            if (!AddCatalogEntry(catalog, MakeMaterialKey(m.MaterialId), "material", m.MaterialId, m.Name, m.Revision, null, ToJson(m), []))
                return Fail<TransferManifestDto>("INVALID_PACKAGE_SCHEMA");
        foreach (var p in lib.Punches)
            if (!AddCatalogEntry(catalog, MakePunchKey(p.PunchId), "punch", p.PunchId, p.Name, p.Revision, null, ToJson(p), []))
                return Fail<TransferManifestDto>("INVALID_PACKAGE_SCHEMA");
        foreach (var d in lib.Dies)
            if (!AddCatalogEntry(catalog, MakeDieKey(d.DieId), "die", d.DieId, d.Name, d.Revision, null, ToJson(d), []))
                return Fail<TransferManifestDto>("INVALID_PACKAGE_SCHEMA");

        var chosen = new List<string>();
        var chosenSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawKey in request.SelectedKeys)
        {
            if (string.IsNullOrWhiteSpace(rawKey) || !chosenSet.Add(rawKey))
                return Fail<TransferManifestDto>("INVALID_TRANSFER_SELECTION");
            chosen.Add(rawKey);
        }

        foreach (var p in lib.Parts)
        {
            string pKey = MakePartKey(p.PartId);
            if (!chosenSet.Contains(pKey)) continue;
            if (!matsById.TryGetValue(p.MaterialId, out var mat) ||
                !punchesById.TryGetValue(p.PunchId, out var punch) ||
                !diesById.TryGetValue(p.DieId, out var die))
                return Fail<TransferManifestDto>("DEPENDENCY_SNAPSHOT_MISMATCH");
            if (lib.PinnedPartRevisions is not null &&
                lib.PinnedPartRevisions.TryGetValue(p.PartId, out var pin) &&
                (mat.Revision != pin.MaterialRevision ||
                 punch.Revision != pin.PunchRevision ||
                 die.Revision != pin.DieRevision))
                return Fail<TransferManifestDto>("DEPENDENCY_SNAPSHOT_MISMATCH");

            string[] deps = [MakeMaterialKey(mat.MaterialId), MakePunchKey(punch.PunchId), MakeDieKey(die.DieId)];
            foreach (var dep in deps)
            {
                if (chosenSet.Contains(dep)) continue;
                if (!request.IncludeDependenciesConsent)
                    return Fail<TransferManifestDto>("DEPENDENCY_CLOSURE_REQUIRED");
                chosenSet.Add(dep);
                chosen.Add(dep);
            }
            var stripped = p with
            {
                ValidationRequired = true,
                Bends = p.Bends.Select(b => b with { Calculation = null }).ToArray()
            };
            if (stripped.Bends.Count == 0 ||
                !AddCatalogEntry(catalog, pKey, "part", p.PartId, p.Name, p.Revision, profileCode, ToJson(stripped), deps))
                return Fail<TransferManifestDto>("INVALID_PACKAGE_SCHEMA");
        }

        if (chosen.Count > MaxPackageItems)
            return Fail<TransferManifestDto>("PACKAGE_ITEM_LIMIT_EXCEEDED");

        var items = new List<TransferItemDescriptor>(chosen.Count);
        var entries = new List<TransferPackageEntry>(chosen.Count);
        long totalBytes = 0;
        foreach (var key in chosen)
        {
            if (!catalog.TryGetValue(key, out var rec))
                return Fail<TransferManifestDto>("INVALID_TRANSFER_SELECTION");
            int byteLen = Encoding.UTF8.GetByteCount(rec.Json);
            if (byteLen <= 0 || byteLen > MaxPackageEntryBytes)
                return Fail<TransferManifestDto>("PACKAGE_ENTRY_SIZE_EXCEEDED");
            if ((totalBytes += byteLen) > MaxPackageTotalBytes)
                return Fail<TransferManifestDto>("PACKAGE_TOTAL_SIZE_EXCEEDED");
            string entryPath = "data/" + key + ".json";
            items.Add(new(key, rec.Kind, rec.SourceId, rec.Name, rec.Rev, rec.Prof, entryPath, byteLen, Sha256Utf8(rec.Json), rec.Deps));
            entries.Add(new(entryPath, rec.Json));
        }

        string manifestSha = ComputeManifestSha(
            pkgStem, RequiredSchemaVersion, "mm", profileCode, "production-data", normComment, items);
        var manifest = new TransferManifestDto(
            pkgStem, RequiredSchemaVersion, manifestSha, totalBytes, items.Select(i => i.Key).ToArray());
        var envelope = new TransferPackageEnvelope(
            manifest, "mm", profileCode, "production-data", normComment, items, entries);
        byte[] pkgBytes = Encoding.UTF8.GetBytes(ToJson(envelope));
        if (pkgBytes.Length > MaxRawFileBytes)
            return Fail<TransferManifestDto>("FILE_SIZE_LIMIT_EXCEEDED");
        return await WriteAtomicExclusiveAsync(root!, segs, finalPath, pkgBytes, manifest, ct).ConfigureAwait(false);
    }

    private static bool ResolveExportFileName(string? rawName, out string stem, out string fileName, out string err)
    {
        stem = fileName = string.Empty;
        err = "INVALID_PACKAGE_NAME";
        if (string.IsNullOrWhiteSpace(rawName) || rawName != rawName.Trim()) return false;
        string ext = ".pblib.json";
        string candidateStem = rawName;
        if (rawName.EndsWith(".pbpart.json", StringComparison.OrdinalIgnoreCase))
        {
            ext = ".pbpart.json";
            candidateStem = rawName[..^12];
        }
        else if (rawName.EndsWith(".pblib.json", StringComparison.OrdinalIgnoreCase))
        {
            ext = ".pblib.json";
            candidateStem = rawName[..^11];
        }
        else if (rawName.Contains('.'))
        {
            err = HasAllowedExtension(rawName) ? "EXTENSION_NOT_ALLOWED" : "INVALID_PACKAGE_NAME";
            return false;
        }
        if (!ValidatePortableName(candidateStem, 64, out stem)) return false;
        fileName = stem + ext;
        return true;
    }

    private static bool AddCatalogEntry(
        Dictionary<string, (string, string, string, long, string?, string, IReadOnlyList<string>)> map,
        string key, string kind, string id, string name, long rev, string? prof, string json, IReadOnlyList<string> deps)
    {
        if (!KeyRegex.IsMatch(key) || rev < 1 || !ValidatePortableName(name, 64, out string normName)) return false;
        map[key] = (kind, id, normName, rev, prof, json, deps);
        return true;
    }

    private static string ComputeManifestSha(
        string pkgId, string schema, string unit, string prof, string purpose,
        string comment, IReadOnlyList<TransferItemDescriptor> items)
        => Sha256Utf8(ToJson(new CanonicalManifestPayload(pkgId, schema, unit, prof, purpose, comment, items)));
}
