using System.Globalization;
using System.Text;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed record MaterialRecord(string MaterialId, string Name, long Revision, double? KFactor, double? NominalUtsMpa, double? EModulusGpa, double? DefaultThicknessMm, double? MinThicknessMm, double? MaxThicknessMm, bool IsCustom, bool IsSystemDefault, string DatasetKind, string? DerivedFrom = null);
public sealed record SpringbackPoint(string Id, double AngleDeg, double? CompDeg, decimal AngleKey = 0m) { public decimal CanonicalAngle => AngleKey != 0m ? AngleKey : (decimal)AngleDeg; }
public sealed record ThicknessFactorPoint(string Id, double AngleDeg, double? RawFactor, decimal AngleKey = 0m) { public decimal CanonicalAngle => AngleKey != 0m ? AngleKey : (decimal)AngleDeg; }
public sealed record MaterialCustomSnapshot(bool PresetsEnabled, IReadOnlyList<double> PresetsMm, bool SpringbackEnabled, IReadOnlyList<SpringbackPoint> SpringbackPoints, bool ThicknessFactorEnabled, IReadOnlyList<ThicknessFactorPoint> ThicknessFactorPoints, bool UnitVerified = false, IReadOnlyList<decimal>? PresetKeys = null);
public sealed record MaterialCustomConfigRecord(string MaterialId, long ConfigRevision, bool UseDefaultTemplate, long? PinnedTemplateRevision, MaterialCustomSnapshot Own, MaterialCustomSnapshot? PinnedTemplateSnapshot);
public sealed record CustomAngleQueryResult(string Status, double? SpringbackCompDeg, double? RawThicknessFactor, bool UnitVerified, double? CalculatedCorrection);
public sealed record MaterialHistoryEntry(string Scope, string MaterialId, string Action, long? BeforeRevision, long AfterRevision, object? BeforeSnapshot, object? AfterSnapshot);

public sealed class MaterialLibraryStore
{
    private const decimal NormOne = 1.000000000000000000000000000000000m;
    private static readonly CompareInfo ViCompare = CultureInfo.GetCultureInfo("vi-VN").CompareInfo;
    private static readonly MaterialCustomSnapshot EmptyCustom = new(false, [], false, [], false, [], false, []);
    private readonly object _sync = new();
    private readonly Dictionary<string, MaterialRecord> _materials = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MaterialCustomConfigRecord> _configs = new(StringComparer.Ordinal);
    private readonly HashSet<string> _deletedIds = new(StringComparer.Ordinal);
    private readonly Queue<string> _deletedQ = new();
    private readonly List<MaterialHistoryEntry> _history = [];
    private MaterialCustomSnapshot _globalTemplate = new(true, [1.5, 2.0, 3.0, 4.0], false, [], false, [], false, [1.5m, 2m, 3m, 4m]);
    private bool _refIndexComplete = true, _selectionInitialized;
    private string? _lastSelectedId;
    private long _libVersion = 1, _refVersion = 1, _tplRev = 1, _idSeq = 10;

    public long LibraryVersion { get { lock (_sync) return _libVersion; } }
    public long ReferenceVersion { get { lock (_sync) return _refVersion; } } public long GlobalTemplateRevision { get { lock (_sync) return _tplRev; } }
    public MaterialCustomSnapshot GlobalDefaultTemplate { get { lock (_sync) return _globalTemplate; } }
    public bool IsReferenceIndexComplete { get { lock (_sync) return _refIndexComplete; } }
    public string? LastSelectedMaterialId { get { lock (_sync) return _lastSelectedId; } }
    internal bool HasExplicitSelection { get { lock (_sync) return _selectionInitialized; } }
    public IReadOnlyList<MaterialHistoryEntry> History { get { lock (_sync) return _history.ToArray(); } }
    public void SetReferenceIndexComplete(bool complete) { lock (_sync) { _refIndexComplete = complete; _refVersion++; } }
    internal void SetLastSelectedMaterialId(string? id) { lock (_sync) { _lastSelectedId = id; _selectionInitialized = true; } }
    public bool HasCustomConfigRecord(string materialId) { lock (_sync) return !string.IsNullOrWhiteSpace(materialId) && _configs.ContainsKey(materialId); }
    public void UpdateGlobalDefaultTemplate(MaterialCustomSnapshot next) { ArgumentNullException.ThrowIfNull(next); lock (_sync) { _globalTemplate = next with { UnitVerified = false }; _tplRev++; } }
    internal string NextMaterialId() { lock (_sync) { string id; do id = $"MAT-USR-{++_idSeq:D4}"; while (_materials.ContainsKey(id) || _deletedIds.Contains(id)); return id; } }

    public static bool TryNormalizeMaterialName(string? raw, out string normalized)
    {
        normalized = string.Empty; if (string.IsNullOrWhiteSpace(raw)) return false;
        for (int i = 0; i < raw.Length;) { if (!Rune.TryGetRuneAt(raw, i, out Rune r) || Rune.IsControl(r)) return false; i += r.Utf16SequenceLength; }
        string nfc; try { nfc = raw.Normalize(NormalizationForm.FormC).Trim(); } catch (ArgumentException) { return false; }
        var sb = new StringBuilder(nfc.Length); bool ws = false; int cp = 0;
        foreach (Rune r in nfc.EnumerateRunes()) { if (Rune.IsControl(r)) return false; if (Rune.IsWhiteSpace(r)) { ws = true; continue; } if (ws && sb.Length > 0) { if (++cp > 40) return false; sb.Append(' '); } ws = false; if (++cp > 40) return false; sb.Append(r.ToString()); }
        normalized = sb.ToString(); return cp >= 1;
    }

    public static bool TryParseCanonicalDecimal(string? raw, bool allowZero, bool allowNegative, out decimal? decVal, out double? dblVal)
    {
        decVal = null; dblVal = null; if (string.IsNullOrWhiteSpace(raw)) return true;
        string s = raw.Trim(); if (s.Contains('e') || s.Contains('E')) return false;
        s = s.Replace(',', '.'); if (s.Count(c => c == '.') > 1 || !decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal d)) return false;
        if (d == 0m) d = 0m;
        if ((!allowNegative && d < 0m) || (!allowZero && d == 0m)) return false;
        double dv = (double)d; if (!double.IsFinite(dv) || (!allowZero && dv <= 0.0)) return false;
        decVal = d / NormOne; dblVal = dv; return true;
    }

    public static bool ValidateThicknessBounds(double? min, double? def, double? max)
        => (!min.HasValue || min.Value > 0) && (!def.HasValue || def.Value > 0) && (!max.HasValue || max.Value > 0)
        && (!min.HasValue || !max.HasValue || min.Value <= max.Value) && (!min.HasValue || !def.HasValue || min.Value <= def.Value) && (!def.HasValue || !max.HasValue || def.Value <= max.Value);

    public void SyncFromSnapshot(FullStateSnapshotDto snapshot)
    {
        lock (_sync)
        {
            bool chg = false;
            foreach (var m in snapshot.Materials.Where(x => !_deletedIds.Contains(x.MaterialId)))
                if (!_materials.TryGetValue(m.MaterialId, out var ex)) { _materials[m.MaterialId] = new(m.MaterialId, m.Name, m.Revision, m.KFactor, m.NominalUtsMpa, m.EModulusGpa, null, null, null, m.IsCustom, !m.IsCustom, m.DatasetKind); chg = true; }
                else if (m.Revision > ex.Revision) { _materials[m.MaterialId] = ex with { Name = m.Name, Revision = m.Revision, KFactor = m.KFactor, NominalUtsMpa = m.NominalUtsMpa, EModulusGpa = m.EModulusGpa, IsCustom = m.IsCustom, DatasetKind = m.DatasetKind }; chg = true; }
            if (chg) _libVersion++;
        }
    }

    public IReadOnlyList<MaterialRecord> GetMaterials() { lock (_sync) return _materials.Values.OrderBy(m => m.IsSystemDefault ? 0 : 1).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToArray(); }
    public MaterialRecord? GetMaterial(string? id) { if (string.IsNullOrWhiteSpace(id)) return null; lock (_sync) return _materials.GetValueOrDefault(id); }
    public bool HasDuplicateName(string normalizedName, string? ignoreMaterialId = null) { lock (_sync) return _materials.Values.Any(m => m.MaterialId != ignoreMaterialId && ViCompare.Compare(m.Name, normalizedName, CompareOptions.IgnoreCase) == 0); }
    public IReadOnlyList<string> FindMaterialReferences(string materialId, KioskShellViewModel shell)
        => string.IsNullOrWhiteSpace(materialId) ? [] : shell.Tools.GetIndexedParts(shell.WorkingPart).Where(p => p.MaterialId == materialId).Select(p => p.PartId)
            .Concat((shell.LatestSnapshot?.Parts ?? []).Where(p => p.MaterialId == materialId).Select(p => p.PartId))
            .Concat(shell.Catalog.GetFolders("NC").SelectMany(f => shell.Catalog.GetEntries("NC", f.FolderId)).Where(e => e.Snapshot?.MaterialId == materialId).Select(e => e.PartId))
            .Distinct(StringComparer.Ordinal).ToArray();

    internal void UpsertMaterial(MaterialRecord rec, string action, MaterialRecord? beforeSnap) { lock (_sync) { _deletedIds.Remove(rec.MaterialId); _materials[rec.MaterialId] = rec; RecordHistory("LIBRARY", rec.MaterialId, action, beforeSnap?.Revision, rec.Revision, beforeSnap, rec); _libVersion++; } }

    internal bool TryDeleteMaterial(string materialId, long expectedMatRev, long expectedLibVer, KioskShellViewModel shell, out string? blockedSummary, out string? errorCode)
    {
        blockedSummary = null; errorCode = null;
        lock (_sync)
        {
            if (!_refIndexComplete) { errorCode = "REFERENCE_INDEX_INCOMPLETE"; return false; }
            if (_libVersion != expectedLibVer || !_materials.TryGetValue(materialId, out var cur) || cur.Revision != expectedMatRev) { errorCode = "DELETE_TICKET_STALE"; return false; }
            if (cur.IsSystemDefault) { errorCode = "SYSTEM_MATERIAL_PROTECTED"; return false; }
            var refs = FindMaterialReferences(materialId, shell);
            if (refs.Count > 0) { blockedSummary = string.Join(", ", refs); errorCode = "MATERIAL_IN_USE_DELETE_BLOCKED"; return false; }
            _materials.Remove(materialId); _configs.Remove(materialId);
            if (_deletedIds.Add(materialId)) { while (_deletedIds.Count > 256 && _deletedQ.Count > 0) _deletedIds.Remove(_deletedQ.Dequeue()); _deletedQ.Enqueue(materialId); }
            RecordHistory("LIBRARY", materialId, "DELETE", cur.Revision, cur.Revision, cur, null); _libVersion++; _refVersion++; return true;
        }
    }

    public MaterialCustomConfigRecord GetOrCreateCustomConfig(string materialId) { ArgumentException.ThrowIfNullOrWhiteSpace(materialId); lock (_sync) return _configs.TryGetValue(materialId, out var cfg) ? cfg : _materials.ContainsKey(materialId) ? (_configs[materialId] = new(materialId, 1, false, null, EmptyCustom, null)) : new(materialId, 1, false, null, EmptyCustom, null); }

    internal bool TryCommitCustomConfig(string materialId, long expectedMatRev, long expectedCfgRev, bool useDefault, long? pinnedTplRev, MaterialCustomSnapshot ownSnap, out MaterialCustomConfigRecord? committed, out string? errorCode)
    {
        committed = null; errorCode = null;
        lock (_sync)
        {
            if (!_materials.TryGetValue(materialId, out var mat)) { errorCode = "PARENT_MATERIAL_DELETED"; return false; }
            if (mat.Revision != expectedMatRev) { errorCode = "PARENT_MATERIAL_REVISION_STALE"; return false; }
            var prev = GetOrCreateCustomConfig(materialId);
            if (prev.ConfigRevision != expectedCfgRev) { errorCode = "CONFIG_REVISION_CONFLICT"; return false; }
            if (useDefault && pinnedTplRev != _tplRev) { errorCode = "TEMPLATE_REVISION_STALE"; return false; }
            if (!InBounds(ownSnap.PresetsMm, mat) || (useDefault && !InBounds(_globalTemplate.PresetsMm, mat))) { errorCode = "PRESET_OUT_OF_MATERIAL_BOUNDS"; return false; }
            if (prev.UseDefaultTemplate == useDefault && (!useDefault || prev.PinnedTemplateRevision == _tplRev) && SnapSemanticallyEqual(prev.Own, ownSnap)) { committed = prev; return true; }
            var next = new MaterialCustomConfigRecord(materialId, prev.ConfigRevision + 1, useDefault, useDefault ? _tplRev : null, ownSnap with { UnitVerified = false }, useDefault ? _globalTemplate : null);
            _configs[materialId] = next; committed = next; RecordHistory("CUSTOM", materialId, "SAVE_CUSTOM", prev.ConfigRevision, next.ConfigRevision, prev, next); return true;
        }
    }

    private static bool InBounds(IReadOnlyList<double> presets, MaterialRecord mat) => presets.All(p => p > 0 && (!mat.MinThicknessMm.HasValue || p >= mat.MinThicknessMm.Value) && (!mat.MaxThicknessMm.HasValue || p <= mat.MaxThicknessMm.Value));
    private static IReadOnlyList<decimal> KeysOf(MaterialCustomSnapshot s) => s.PresetKeys is { Count: var kc } pk && kc == s.PresetsMm.Count ? pk.Select(x => x / NormOne).ToArray() : s.PresetsMm.Select(x => (decimal)x / NormOne).ToArray();
    private static bool SnapSemanticallyEqual(MaterialCustomSnapshot a, MaterialCustomSnapshot b) => a.PresetsEnabled == b.PresetsEnabled && a.SpringbackEnabled == b.SpringbackEnabled && a.ThicknessFactorEnabled == b.ThicknessFactorEnabled && KeysOf(a).SequenceEqual(KeysOf(b)) && a.SpringbackPoints.Count == b.SpringbackPoints.Count && a.SpringbackPoints.Zip(b.SpringbackPoints).All(x => x.First.Id == x.Second.Id && x.First.CanonicalAngle == x.Second.CanonicalAngle && (decimal?)x.First.CompDeg == (decimal?)x.Second.CompDeg) && a.ThicknessFactorPoints.Count == b.ThicknessFactorPoints.Count && a.ThicknessFactorPoints.Zip(b.ThicknessFactorPoints).All(x => x.First.Id == x.Second.Id && x.First.CanonicalAngle == x.Second.CanonicalAngle && (decimal?)x.First.RawFactor == (decimal?)x.Second.RawFactor);

    public CustomAngleQueryResult QueryCustomAtAngle(string materialId, double queryAngleDeg) { var cfg = GetOrCreateCustomConfig(materialId); return EvaluateCustomSnapshot(cfg.UseDefaultTemplate ? (cfg.PinnedTemplateSnapshot ?? GlobalDefaultTemplate) : cfg.Own, queryAngleDeg); }

    public static CustomAngleQueryResult EvaluateCustomSnapshot(MaterialCustomSnapshot snap, double queryAngleDeg)
    {
        if (!double.IsFinite(queryAngleDeg) || queryAngleDeg <= 0.0 || queryAngleDeg > 180.0) return new("INVALID_ANGLE", null, null, false, null);
        var sbList = snap.SpringbackEnabled ? snap.SpringbackPoints : []; var tfList = snap.ThicknessFactorEnabled ? snap.ThicknessFactorPoints : [];
        if (sbList.Count == 0 && tfList.Count == 0) return new("NO_DATA", null, null, false, null);
        decimal key = (decimal)queryAngleDeg / NormOne;
        var sb = sbList.FirstOrDefault(p => p.CanonicalAngle == key); var tf = tfList.FirstOrDefault(p => p.CanonicalAngle == key);
        return sb is null && tf is null ? new("NO_EXACT_MATCH", null, null, false, null) : sb?.CompDeg is null && tf?.RawFactor is null ? new("UNKNOWN_VALUE", null, null, false, null) : new("EXACT_MATCH", sb?.CompDeg, tf?.RawFactor, false, null);
    }

    private void RecordHistory(string scope, string id, string action, long? beforeRev, long afterRev, object? before, object? after) { if (_history.Count >= 256) _history.RemoveAt(0); _history.Add(new(scope, id, action, beforeRev, afterRev, before, after)); }
}
