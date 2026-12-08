using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Application;

public sealed partial class FileTransferService
{
    public async Task<TransferResult<TransferImportOutcome>> ImportPackageAsync(
        TransferImportRequest request, CancellationToken ct = default)
    {
        if (request is null || request.TargetLibrary is null)
            return Fail<TransferImportOutcome>("INVALID_TRANSFER_SELECTION");
        if (!TryProfileCode(request.TargetLibrary.ProfileKind, out _))
            return Fail<TransferImportOutcome>("INVALID_MACHINE_PROFILE");

        var pkgRes = await ReadAndParsePackageAsync(
            request.Zone, request.RelativeFileName, request.Role, request.TargetLibrary.ProfileKind, ct)
            .ConfigureAwait(false);
        if (!pkgRes.Succeeded) return Fail<TransferImportOutcome>(pkgRes.ErrorCode!);

        var pkg = pkgRes.Value!;
        var itemByKey = pkg.Envelope.Items.ToDictionary(i => i.Key, StringComparer.Ordinal);
        var selected = request.SelectedKeys ?? pkg.Envelope.Items.Select(i => i.Key).ToArray();
        if (selected.Count == 0) return Fail<TransferImportOutcome>("INVALID_TRANSFER_SELECTION");

        var selSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var k in selected)
            if (string.IsNullOrWhiteSpace(k) || !itemByKey.ContainsKey(k) || !selSet.Add(k))
                return Fail<TransferImportOutcome>("INVALID_TRANSFER_SELECTION");

        var decisions = request.ConflictDecisions ?? new Dictionary<string, TransferConflictDecision>();
        var activeImportKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var k in selected)
        {
            var act = decisions.TryGetValue(k, out var d) ? d.Action : TransferConflictAction.Unresolved;
            if (!Enum.IsDefined(act)) return Fail<TransferImportOutcome>("UNRESOLVED_CONFLICT");
            if (act == TransferConflictAction.Skip) continue;
            if (itemByKey[k].Kind != "part" && request.Role == UserRole.Operator)
                return Fail<TransferImportOutcome>("ROLE_FORBIDDEN");
            activeImportKeys.Add(k);
        }
        if (activeImportKeys.Count == 0) return Fail<TransferImportOutcome>("ALL_ITEMS_SKIPPED");

        var target = request.TargetLibrary;
        var parts = target.Parts.ToDictionary(p => p.PartId, StringComparer.Ordinal);
        var punches = target.Punches.ToDictionary(p => p.PunchId, StringComparer.Ordinal);
        var dies = target.Dies.ToDictionary(d => d.DieId, StringComparer.Ordinal);
        var mats = target.Materials.ToDictionary(m => m.MaterialId, StringComparer.Ordinal);
        var keyToLocalId = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var k in activeImportKeys)
        {
            if (itemByKey[k].Kind != "part") continue;
            foreach (var depKey in itemByKey[k].Deps)
            {
                if (decisions.TryGetValue(depKey, out var dd) && dd.Action == TransferConflictAction.Skip)
                    return Fail<TransferImportOutcome>("DEPENDENCY_CLOSURE_MISSING");
                if (!activeImportKeys.Contains(depKey))
                {
                    if (!IsExactLocalDep(depKey, pkg, punches, dies, mats, out string? exId))
                        return Fail<TransferImportOutcome>("DEPENDENCY_CLOSURE_MISSING");
                    keyToLocalId[depKey] = exId!;
                }
            }
        }

        var referencedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in parts.Values)
        {
            referencedIds.Add(p.MaterialId);
            referencedIds.Add(p.PunchId);
            referencedIds.Add(p.DieId);
        }

        var pinnedRevs = target.PinnedPartRevisions is null
            ? new Dictionary<string, PartDependencyPin>(StringComparer.Ordinal)
            : new Dictionary<string, PartDependencyPin>(target.PinnedPartRevisions, StringComparer.Ordinal);
        var batchNames = new HashSet<string>(StringComparer.Ordinal);
        var receiptsByKey = new Dictionary<string, TransferImportItemReceipt>(StringComparer.Ordinal);
        int idSeed = parts.Count + punches.Count + dies.Count + mats.Count + 1;

        foreach (var k in selected.OrderBy(x => itemByKey[x].Kind == "part" ? 1 : 0))
        {
            var item = itemByKey[k];
            var dec = decisions.TryGetValue(k, out var d) ? d : new(TransferConflictAction.Unresolved);
            if (dec.Action == TransferConflictAction.Skip) { receiptsByKey[k] = new(k, null, "SKIPPED"); continue; }

            string effName = dec.Action == TransferConflictAction.Rename ? (dec.NewName ?? string.Empty) : item.Name;
            if (!ValidatePortableName(effName, 64, out string normName))
                return Fail<TransferImportOutcome>("INVALID_PACKAGE_NAME");
            if (!batchNames.Add(item.Kind + ":" + normName.ToUpperInvariant()))
                return Fail<TransferImportOutcome>("DUPLICATE_BATCH_NAME");

            string? conflictId = FindExistingByName(item.Kind, normName, parts.Values, punches.Values, dies.Values, mats.Values);
            if (conflictId is not null && dec.Action != TransferConflictAction.Overwrite)
                return Fail<TransferImportOutcome>("UNRESOLVED_CONFLICT");
            if (conflictId is null && dec.Action == TransferConflictAction.Overwrite)
                return Fail<TransferImportOutcome>("OVERWRITE_TARGET_NOT_FOUND");
            if (conflictId is not null && !target.ReferenceIndexComplete)
                return Fail<TransferImportOutcome>("REFERENCE_INDEX_INCOMPLETE");
            if (conflictId is not null && (
                (item.Kind == "part" && string.Equals(conflictId, target.ActivePartId, StringComparison.Ordinal)) ||
                (item.Kind != "part" && referencedIds.Contains(conflictId)) ||
                (item.Kind == "material" && !mats[conflictId].IsCustom)))
                return Fail<TransferImportOutcome>("OVERWRITE_ACTIVE_OR_REFERENCED_FORBIDDEN");

            string localId = conflictId ?? NextLocalId(item.Kind, ref idSeed, parts, punches, dies, mats);
            keyToLocalId[k] = localId;
            string prov = "TRANSFER_IMPORT:" + k;
            if (item.Kind == "material")
                mats[localId] = pkg.Materials[k] with
                {
                    MaterialId = localId, Name = normName,
                    Revision = conflictId is null ? 1 : mats[conflictId].Revision + 1, IsCustom = true
                };
            else if (item.Kind == "punch")
                punches[localId] = pkg.Punches[k] with
                {
                    PunchId = localId, Name = normName,
                    Revision = conflictId is null ? 1 : punches[conflictId].Revision + 1,
                    GeometryUsable = false, Provenance = prov
                };
            else if (item.Kind == "die")
                dies[localId] = pkg.Dies[k] with
                {
                    DieId = localId, Name = normName,
                    Revision = conflictId is null ? 1 : dies[conflictId].Revision + 1,
                    GeometryUsable = false, Provenance = prov
                };
            else
            {
                var sp = pkg.Parts[k];
                if (!keyToLocalId.TryGetValue(MakeMaterialKey(sp.MaterialId), out string? matId) ||
                    !keyToLocalId.TryGetValue(MakePunchKey(sp.PunchId), out string? punchId) ||
                    !keyToLocalId.TryGetValue(MakeDieKey(sp.DieId), out string? dieId) ||
                    !mats.ContainsKey(matId) || !punches.ContainsKey(punchId) || !dies.ContainsKey(dieId))
                    return Fail<TransferImportOutcome>("DEPENDENCY_CLOSURE_MISSING");
                parts[localId] = sp with
                {
                    PartId = localId, Name = normName,
                    Revision = conflictId is null ? 1 : parts[conflictId].Revision + 1,
                    MaterialId = matId, PunchId = punchId, DieId = dieId, ValidationRequired = true,
                    Bends = sp.Bends.Select(b => b with { Calculation = null }).ToArray()
                };
                pinnedRevs[localId] = new(mats[matId].Revision, punches[punchId].Revision, dies[dieId].Revision);
            }
            receiptsByKey[k] = new(k, localId, conflictId is null ? "CREATED" : "OVERWRITTEN");
        }

        var nextLib = target with
        {
            Parts = parts.Values.OrderBy(x => x.PartId, StringComparer.Ordinal).ToArray(),
            Punches = punches.Values.OrderBy(x => x.PunchId, StringComparer.Ordinal).ToArray(),
            Dies = dies.Values.OrderBy(x => x.DieId, StringComparer.Ordinal).ToArray(),
            Materials = mats.Values.OrderBy(x => x.MaterialId, StringComparer.Ordinal).ToArray(),
            PinnedPartRevisions = pinnedRevs
        };
        return Ok(new TransferImportOutcome(
            pkg.Envelope.Manifest, nextLib, selected.Select(x => receiptsByKey[x]).ToArray()));
    }

    private static bool IsExactLocalDep(
        string depKey, ParsedPackage pkg, Dictionary<string, PunchDto> punches,
        Dictionary<string, DieDto> dies, Dictionary<string, MaterialDto> mats, out string? existingId)
    {
        existingId = null;
        if (pkg.Materials.TryGetValue(depKey, out var pm) && mats.TryGetValue(pm.MaterialId, out var lm) &&
            lm.Revision == pm.Revision && lm.NominalUtsMpa == pm.NominalUtsMpa &&
            lm.EModulusGpa == pm.EModulusGpa && lm.KFactor == pm.KFactor && lm.DatasetKind == pm.DatasetKind)
        { existingId = lm.MaterialId; return true; }
        if (pkg.Punches.TryGetValue(depKey, out var pp) && punches.TryGetValue(pp.PunchId, out var lp) &&
            lp.Revision == pp.Revision && lp.HeightMm == pp.HeightMm &&
            lp.RadiusMm == pp.RadiusMm && lp.AngleDeg == pp.AngleDeg && lp.MaxLoadTonPerMeter == pp.MaxLoadTonPerMeter)
        { existingId = lp.PunchId; return true; }
        if (pkg.Dies.TryGetValue(depKey, out var pd) && dies.TryGetValue(pd.DieId, out var ld) &&
            ld.Revision == pd.Revision && ld.VOpeningMm == pd.VOpeningMm && ld.HeightMm == pd.HeightMm &&
            ld.RadiusMm == pd.RadiusMm && ld.AngleDeg == pd.AngleDeg && ld.MaxLoadTonPerMeter == pd.MaxLoadTonPerMeter)
        { existingId = ld.DieId; return true; }
        return false;
    }

    private static string? FindExistingByName(
        string kind, string normName, IEnumerable<PartProgramDto> parts,
        IEnumerable<PunchDto> punches, IEnumerable<DieDto> dies, IEnumerable<MaterialDto> mats)
    {
        string t = SafeFormC(normName);
        return kind switch
        {
            "part" => parts.FirstOrDefault(x => string.Equals(SafeFormC(x.Name), t, StringComparison.OrdinalIgnoreCase))?.PartId,
            "punch" => punches.FirstOrDefault(x => string.Equals(SafeFormC(x.Name), t, StringComparison.OrdinalIgnoreCase))?.PunchId,
            "die" => dies.FirstOrDefault(x => string.Equals(SafeFormC(x.Name), t, StringComparison.OrdinalIgnoreCase))?.DieId,
            "material" => mats.FirstOrDefault(x => string.Equals(SafeFormC(x.Name), t, StringComparison.OrdinalIgnoreCase))?.MaterialId,
            _ => null
        };
    }

    private static string NextLocalId(
        string kind, ref int seed, Dictionary<string, PartProgramDto> parts,
        Dictionary<string, PunchDto> punches, Dictionary<string, DieDto> dies, Dictionary<string, MaterialDto> mats)
    {
        string prefix = kind.ToUpperInvariant() + "-IMP-";
        while (true)
        {
            string id = $"{prefix}{seed++:D4}";
            if (!parts.ContainsKey(id) && !punches.ContainsKey(id) && !dies.ContainsKey(id) && !mats.ContainsKey(id))
                return id;
        }
    }
}
