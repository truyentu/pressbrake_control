using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;

namespace Pressbrake.Application;

public sealed partial class FileTransferService
{
    private sealed record ParsedPackage(
        TransferPackageEnvelope Envelope,
        Dictionary<string, PartProgramDto> Parts,
        Dictionary<string, PunchDto> Punches,
        Dictionary<string, DieDto> Dies,
        Dictionary<string, MaterialDto> Materials);

    private async Task<TransferResult<ParsedPackage>> ReadAndParsePackageAsync(
        TransferZoneKind zone, string relativeFileName, UserRole role,
        MachineProfileKind? expectedProfile, CancellationToken ct)
    {
        if (CheckZoneAndRole(zone, role, out string? root, out string? gateErr))
            return Fail<ParsedPackage>(gateErr!);
        if (ValidateZonePath(root!, relativeFileName, out _, out _) is { } pathErr)
            return Fail<ParsedPackage>(pathErr);
        if (!relativeFileName.EndsWith(".pbpart.json", StringComparison.OrdinalIgnoreCase) &&
            !relativeFileName.EndsWith(".pblib.json", StringComparison.OrdinalIgnoreCase))
        {
            string errCode = relativeFileName.EndsWith(".pbcfg.json", StringComparison.OrdinalIgnoreCase)
                ? "RESTRICTED_GROUP_FORBIDDEN"
                : "EXTENSION_NOT_ALLOWED";
            return Fail<ParsedPackage>(errCode);
        }

        var raw = await ReadRawZoneFileAsync(zone, relativeFileName, role, ct).ConfigureAwait(false);
        if (!raw.Succeeded) return Fail<ParsedPackage>(raw.ErrorCode!);
        return ParseAndVerifyEnvelope(raw.Value!, expectedProfile, out var parsed, out string? err)
            ? Ok(parsed)
            : Fail<ParsedPackage>(err!);
    }

    private static bool ParseAndVerifyEnvelope(
        byte[] bytes, MachineProfileKind? expectedProfile, out ParsedPackage parsed, out string? error)
    {
        parsed = null!;
        error = null;
        ReadOnlySpan<byte> span = bytes.AsSpan();
        if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF)
            span = span[3..];

        TransferPackageEnvelope? env;
        try { env = JsonSerializer.Deserialize<TransferPackageEnvelope>(span, StrictJson); }
        catch { error = "INVALID_PACKAGE_SCHEMA"; return false; }

        if (env is null || env.Manifest is null || env.Items is null || env.Entries is null)
        { error = "INVALID_PACKAGE_SCHEMA"; return false; }
        if (RestrictedGroups.Contains(env.Purpose))
        { error = "RESTRICTED_GROUP_FORBIDDEN"; return false; }
        if (!string.Equals(env.Purpose, "production-data", StringComparison.Ordinal))
        { error = "INVALID_PACKAGE_PURPOSE"; return false; }
        if (!string.Equals(env.Manifest.SchemaVersion, RequiredSchemaVersion, StringComparison.Ordinal))
        { error = "UNSUPPORTED_PACKAGE_SCHEMA"; return false; }
        if (!string.Equals(env.Unit, "mm", StringComparison.Ordinal))
        { error = "UNSUPPORTED_PACKAGE_UNIT"; return false; }
        if (env.Profile is not ("Y" or "Y1Y2"))
        { error = "PROFILE_MISMATCH"; return false; }
        if (!ValidatePortableName(env.Manifest.PackageId, 64, out _) || !ValidateRunes(env.Comment, 160, false, out _))
        { error = "INVALID_PACKAGE_SCHEMA"; return false; }
        if (env.Items.Count is < 1 or > MaxPackageItems || env.Entries.Count > MaxPackageItems)
        { error = "PACKAGE_ITEM_LIMIT_EXCEEDED"; return false; }
        if (env.Entries.Count != env.Items.Count)
        { error = "PACKAGE_ENTRY_MISMATCH"; return false; }

        var entryMap = new Dictionary<string, (string Json, int ByteLen)>(StringComparer.Ordinal);
        var ciPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long totalBytes = 0;
        foreach (var e in env.Entries)
        {
            if (e is null || string.IsNullOrEmpty(e.Path) || e.PayloadJson is null)
            { error = "INVALID_PACKAGE_SCHEMA"; return false; }
            if (e.Path.Contains('\\') || e.Path.Contains("..", StringComparison.Ordinal) ||
                !e.Path.StartsWith("data/", StringComparison.Ordinal) ||
                !e.Path.EndsWith(".json", StringComparison.Ordinal) ||
                !KeyRegex.IsMatch(e.Path[5..^5]))
            { error = "INVALID_ENTRY_PATH"; return false; }
            if (!ciPaths.Add(e.Path)) { error = "DUPLICATE_PACKAGE_ENTRY"; return false; }
            int bLen = Encoding.UTF8.GetByteCount(e.PayloadJson);
            if (bLen <= 0 || bLen > MaxPackageEntryBytes) { error = "PACKAGE_ENTRY_SIZE_EXCEEDED"; return false; }
            if ((totalBytes += bLen) > MaxPackageTotalBytes) { error = "PACKAGE_TOTAL_SIZE_EXCEEDED"; return false; }
            entryMap[e.Path] = (e.PayloadJson, bLen);
        }

        string expectedSha = ComputeManifestSha(
            env.Manifest.PackageId, env.Manifest.SchemaVersion, env.Unit, env.Profile, env.Purpose, env.Comment, env.Items);
        if (!string.Equals(expectedSha, env.Manifest.Sha256Hex, StringComparison.OrdinalIgnoreCase))
        { error = "SHA256_MISMATCH"; return false; }

        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        var parts = new Dictionary<string, PartProgramDto>(StringComparer.Ordinal);
        var punches = new Dictionary<string, PunchDto>(StringComparer.Ordinal);
        var dies = new Dictionary<string, DieDto>(StringComparer.Ordinal);
        var mats = new Dictionary<string, MaterialDto>(StringComparer.Ordinal);

        foreach (var item in env.Items)
        {
            if (item is null || string.IsNullOrEmpty(item.Key) || item.Deps is null)
            { error = "INVALID_PACKAGE_SCHEMA"; return false; }
            if (RestrictedGroups.Contains(item.Kind))
            { error = "RESTRICTED_GROUP_FORBIDDEN"; return false; }
            if (item.Kind is not ("part" or "punch" or "die" or "material") ||
                !KeyRegex.IsMatch(item.Key) || item.Revision < 1 || !ValidatePortableName(item.Name, 64, out _))
            { error = "INVALID_PACKAGE_SCHEMA"; return false; }
            if (!seenKeys.Add(item.Key)) { error = "DUPLICATE_PACKAGE_ENTRY"; return false; }
            if (!string.Equals(item.Path, "data/" + item.Key + ".json", StringComparison.Ordinal) ||
                !entryMap.TryGetValue(item.Path, out var ent))
            { error = "INVALID_ENTRY_PATH"; return false; }
            if (!string.Equals(Sha256Utf8(ent.Json), item.Sha256Hex, StringComparison.OrdinalIgnoreCase))
            { error = "SHA256_MISMATCH"; return false; }
            if (item.SizeBytes != ent.ByteLen) { error = "PACKAGE_SIZE_MISMATCH"; return false; }

            if (!ParsePackageItemPayload(item, env.Profile, ent.Json, parts, punches, dies, mats))
            { error = "INVALID_PACKAGE_SCHEMA"; return false; }
        }

        foreach (var item in env.Items)
        {
            if (item.Kind != "part") continue;
            var p = parts[item.Key];
            string[] reqDeps = [MakeMaterialKey(p.MaterialId), MakePunchKey(p.PunchId), MakeDieKey(p.DieId)];
            if (item.Deps.Count != 3 ||
                !item.Deps.ToHashSet(StringComparer.Ordinal).SetEquals(reqDeps) ||
                !mats.ContainsKey(reqDeps[0]) ||
                !punches.ContainsKey(reqDeps[1]) ||
                !dies.ContainsKey(reqDeps[2]))
            { error = "DEPENDENCY_CLOSURE_MISSING"; return false; }
        }

        if (env.Manifest.SizeBytes != totalBytes) { error = "PACKAGE_SIZE_MISMATCH"; return false; }
        if (!env.Manifest.IncludedIds.SequenceEqual(env.Items.Select(i => i.Key), StringComparer.Ordinal))
        { error = "PACKAGE_MANIFEST_MISMATCH"; return false; }
        if (expectedProfile.HasValue &&
            TryProfileCode(expectedProfile.Value, out string expCode) &&
            parts.Count > 0 && env.Profile != expCode)
        { error = "PROFILE_MISMATCH"; return false; }

        parsed = new(env, parts, punches, dies, mats);
        return true;
    }

    private static bool ParsePackageItemPayload(
        TransferItemDescriptor item, string envProfile, string json,
        Dictionary<string, PartProgramDto> parts, Dictionary<string, PunchDto> punches,
        Dictionary<string, DieDto> dies, Dictionary<string, MaterialDto> mats)
    {
        try
        {
            if (item.Kind == "part")
            {
                var p = JsonSerializer.Deserialize<PartProgramDto>(json, StrictJson);
                if (p is null || p.PartId != item.SourceId || p.Name != item.Name || p.Revision != item.Revision ||
                    p.ThicknessMm <= 0.0 || p.LanguageHint is not ("VI" or "EN") ||
                    p.Bends is not { Count: > 0 } || item.Profile != envProfile)
                    return false;
                for (int bi = 0; bi < p.Bends.Count; bi++)
                {
                    if (p.Bends[bi] is not { } b) return false;
                    _ = new BendSnapshot(
                        $"B-{bi + 1}", b.TargetAngleDeg, b.BendLengthMm, b.BackgaugeXMm, b.BackgaugeRMm,
                        b.FingerZ1Mm, b.FingerZ2Mm, b.OpeningMm, b.SpeedMmPerSec, b.DwellMs,
                        b.AngleCorrectionDeg, b.DepthCorrectionMm, b.Y1IndepCorrMm, b.Y2IndepCorrMm,
                        b.RepeatCount, b.StepGroupId, null, null);
                }
                parts[item.Key] = p;
                return true;
            }
            if (item.Kind == "punch")
            {
                var pu = JsonSerializer.Deserialize<PunchDto>(json, StrictJson);
                if (pu is null || pu.PunchId != item.SourceId || pu.Name != item.Name ||
                    pu.Revision != item.Revision || item.Deps.Count != 0)
                    return false;
                _ = new PunchSnapshot(
                    pu.PunchId, pu.Name, pu.Revision, pu.HeightMm, pu.RadiusMm,
                    pu.AngleDeg, pu.MaxLoadTonPerMeter, pu.GeometryUsable, pu.Provenance);
                punches[item.Key] = pu;
                return true;
            }
            if (item.Kind == "die")
            {
                var d = JsonSerializer.Deserialize<DieDto>(json, StrictJson);
                if (d is null || d.DieId != item.SourceId || d.Name != item.Name ||
                    d.Revision != item.Revision || item.Deps.Count != 0)
                    return false;
                _ = new DieSnapshot(
                    d.DieId, d.Name, d.Revision, d.VOpeningMm, d.HeightMm, d.RadiusMm,
                    d.AngleDeg, d.MaxLoadTonPerMeter, d.GeometryUsable, d.Provenance);
                dies[item.Key] = d;
                return true;
            }

            var m = JsonSerializer.Deserialize<MaterialDto>(json, StrictJson);
            if (m is null || m.MaterialId != item.SourceId || m.Name != item.Name ||
                m.Revision != item.Revision || item.Deps.Count != 0)
                return false;
            _ = new MaterialSnapshot(
                m.MaterialId, m.Name, m.Revision, m.NominalUtsMpa,
                m.EModulusGpa, m.KFactor, m.IsCustom, !m.IsCustom, m.DatasetKind);
            mats[item.Key] = m;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
