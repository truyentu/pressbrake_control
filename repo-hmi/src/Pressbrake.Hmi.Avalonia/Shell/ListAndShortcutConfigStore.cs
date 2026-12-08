using System.Text;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed record ColumnViewConfig(string ViewId, string Name, string ProfileCode, IReadOnlyList<string> Columns, bool IsDefault);
public sealed record ShortcutSetConfig(string SetId, string Name, string ProfileCode, IReadOnlyList<string> OptionalShortcuts, bool IsDefault);
public sealed record ExternalUiConfigPayload(int SchemaVersion, string ProfileCode, string Name, IReadOnlyList<string> Columns);

public sealed class ListAndShortcutConfigStore
{
    public static readonly IReadOnlyList<string> ImmutableAnchors = ["List", "Index", "Start", "Stop"];
    public static readonly IReadOnlyList<string> AllowedShortcutCatalog = ["Previous", "Next", "Insert", "Delete", "MoveUp", "MoveDown", "Undo", "Attributes", "Corrections", "Programs", "Preview2D3D", "Skip"];
    private static readonly string[] SingleColCatalog = ["Index", "Angle", "BendLength", "X", "Y", "R", "Z1", "Z2", "CX", "CR", "CZ1", "CZ2", "Offset", "Punch", "Die", "Opening", "Speed", "Dwell", "Repeat", "Force", "RearRetract", "ChangeSpeedDist"];
    private static readonly string[] DualColCatalog = ["Index", "Angle", "BendLength", "X", "Y1", "Y2", "R", "Z1", "Z2", "CX", "CR", "CZ1", "CZ2", "Offset", "Punch", "Die", "Opening", "Speed", "Dwell", "Repeat", "Force", "RearRetract", "ChangeSpeedDist"];
    private static readonly HashSet<string> CommonCols = new(["Index", "Angle", "BendLength", "X", "R", "Z1", "Z2", "CX", "CR", "CZ1", "CZ2", "Offset", "Punch", "Die", "Opening", "Speed", "Dwell", "Repeat", "Force", "RearRetract", "ChangeSpeedDist"], StringComparer.Ordinal);
    private static readonly HashSet<string> AllowedShortcuts = new(AllowedShortcutCatalog, StringComparer.Ordinal);
    private readonly object _sync = new();
    private readonly Dictionary<string, List<ColumnViewConfig>> _views = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ShortcutSetConfig>> _shortcuts = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Scope, string Profile), string> _lastView = [];
    private readonly Dictionary<string, string> _activeShortcut = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Scope, string Profile, string ViewId), (int Top, int Left)> _scroll = [];
    private long _seq = 10, _configRev;
    private int _quarantined; private string? _lastQuarantine;

    public ListAndShortcutConfigStore() { RestoreFactoryDefaults("Y"); RestoreFactoryDefaults("Y1Y2"); }
    public long ConfigRevision { get { lock (_sync) return _configRev; } }
    public int QuarantinedCount { get { lock (_sync) return _quarantined; } }
    public string? LastQuarantineReason { get { lock (_sync) return _lastQuarantine; } }

    public void RestoreFactoryDefaults(string profileCode)
    {
        if (profileCode is not ("Y" or "Y1Y2")) throw new ArgumentOutOfRangeException(nameof(profileCode));
        lock (_sync)
        {
            string[] std = profileCode == "Y" ? ["Index", "Angle", "BendLength", "X", "Y", "Punch", "Die"] : ["Index", "Angle", "BendLength", "X", "Y1", "Y2", "Punch", "Die"];
            string[] proc = profileCode == "Y" ? ["Index", "Angle", "BendLength", "Y", "Opening", "Speed", "Dwell", "Force"] : ["Index", "Angle", "BendLength", "Y1", "Y2", "Opening", "Speed", "Dwell", "Force"];
            _views[profileCode] = [new($"V-{profileCode}-1", "Standard", profileCode, std, true), new($"V-{profileCode}-2", "Backgauge", profileCode, ["Index", "Angle", "X", "R", "Z1", "Z2", "CX", "CR"], false), new($"V-{profileCode}-3", "Process", profileCode, proc, false)];
            _shortcuts[profileCode] = [new($"S-{profileCode}-1", "Standard", profileCode, ["Previous", "Next", "Insert", "Delete", "Attributes", "Undo"], true), new($"S-{profileCode}-2", "Reorder", profileCode, ["MoveUp", "MoveDown", "Insert", "Delete", "Undo", "Corrections"], false)];
            _activeShortcut[profileCode] = $"S-{profileCode}-1"; _configRev++;
            foreach (var k in _lastView.Keys.Where(k => k.Profile == profileCode).ToArray()) _lastView.Remove(k);
            foreach (var k in _scroll.Keys.Where(k => k.Profile == profileCode).ToArray()) _scroll.Remove(k);
        }
    }

    public IReadOnlyList<ColumnViewConfig> GetColumnViews(string profileCode) { lock (_sync) return _views.TryGetValue(profileCode, out var l) ? l.ToArray() : []; }
    public ColumnViewConfig GetActiveColumnView(string profileCode, string? partId = null) { lock (_sync) { string p = profileCode == "Y" ? "Y" : "Y1Y2"; var l = _views[p]; return _lastView.TryGetValue((ScopeKey(partId), p), out string? id) && l.FirstOrDefault(v => v.ViewId == id) is { } hit ? hit : l.FirstOrDefault(v => v.IsDefault) ?? l[0]; } }
    public bool TrySelectActiveView(string profileCode, string? partId, string viewId, out string? errorCode) { lock (_sync) { errorCode = null; if (!_views.TryGetValue(profileCode, out var l) || l.All(v => v.ViewId != viewId)) { errorCode = "VIEW_NOT_FOUND_OR_PROFILE_MISMATCH"; return false; } var k = (ScopeKey(partId), profileCode); if (_lastView.Count >= 256 && !_lastView.ContainsKey(k)) _lastView.Remove(_lastView.Keys.First()); _lastView[k] = viewId; return true; } }
    public (int ScrollTop, int ScrollLeft) GetViewScrollOffset(string profileCode, string? partId, string viewId) { lock (_sync) return _scroll.TryGetValue((ScopeKey(partId), profileCode, viewId), out var p) ? p : (0, 0); }
    public void SetViewScrollOffset(string profileCode, string? partId, string viewId, int scrollTop, int scrollLeft) { lock (_sync) { var k = (ScopeKey(partId), profileCode, viewId); if (_scroll.Count >= 256 && !_scroll.ContainsKey(k)) _scroll.Remove(_scroll.Keys.First()); _scroll[k] = (Math.Max(0, scrollTop), Math.Max(0, scrollLeft)); } }

    public bool TrySaveColumnView(string profileCode, string? existingViewId, string rawName, IReadOnlyList<string> columns, out ColumnViewConfig? saved, out string? errorCode)
    {
        lock (_sync)
        {
            saved = null; errorCode = null;
            if (!_views.TryGetValue(profileCode, out var list)) { errorCode = "INVALID_PROFILE"; return false; }
            if (!TryNormalizeName(rawName, out string name) || list.Any(v => v.ViewId != existingViewId && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase))) { errorCode = "INVALID_OR_DUPLICATE_VIEW_NAME"; return false; }
            if (!ValidateColumns(profileCode, columns, out errorCode)) return false;
            if (existingViewId is null) { if (list.Count >= 3) { errorCode = "MAX_VIEWS_REACHED"; return false; } saved = new($"V-{profileCode}-{++_seq}", name, profileCode, columns.ToArray(), false); list.Add(saved); _configRev++; return true; }
            int idx = list.FindIndex(v => v.ViewId == existingViewId); if (idx < 0) { errorCode = "VIEW_NOT_FOUND"; return false; }
            saved = list[idx] with { Name = name, Columns = columns.ToArray() }; list[idx] = saved; _configRev++; return true;
        }
    }

    public bool TryRemoveColumnView(string profileCode, string viewId, out string? errorCode) { lock (_sync) { errorCode = null; if (!_views.TryGetValue(profileCode, out var l) || l.FindIndex(v => v.ViewId == viewId) is var idx && idx < 0) { errorCode = "VIEW_NOT_FOUND"; return false; } if (l.Count <= 1) { errorCode = "CANNOT_DELETE_LAST_VIEW"; return false; } l.RemoveAt(idx); if (l.All(v => !v.IsDefault)) l[0] = l[0] with { IsDefault = true }; _configRev++; foreach (var k in _lastView.Where(kv => kv.Key.Profile == profileCode && kv.Value == viewId).Select(kv => kv.Key).ToArray()) _lastView.Remove(k); foreach (var k in _scroll.Keys.Where(k => k.Profile == profileCode && k.ViewId == viewId).ToArray()) _scroll.Remove(k); return true; } }
    public bool TrySetDefaultColumnView(string profileCode, string viewId, out string? errorCode) { lock (_sync) { errorCode = null; if (!_views.TryGetValue(profileCode, out var l) || l.All(v => v.ViewId != viewId)) { errorCode = "VIEW_NOT_FOUND"; return false; } for (int i = 0; i < l.Count; i++) l[i] = l[i] with { IsDefault = l[i].ViewId == viewId }; _configRev++; return true; } }
    public bool TryLoadExternalPayload(string currentProfileCode, ExternalUiConfigPayload? payload, out ColumnViewConfig? imported, bool allowCommit = true) { lock (_sync) { imported = null; string? colErr = null; if (payload is null || payload.SchemaVersion != 2) return QuarantineNoLock("QUARANTINED_INVALID_SCHEMA"); if (payload.ProfileCode != currentProfileCode || currentProfileCode is not ("Y" or "Y1Y2")) return QuarantineNoLock("QUARANTINED_PROFILE_MISMATCH"); if (!TryNormalizeName(payload.Name, out string name) || !ValidateColumns(currentProfileCode, payload.Columns, out colErr)) return QuarantineNoLock(colErr ?? "QUARANTINED_INVALID_PAYLOAD"); var l = _views[currentProfileCode]; var m = l.FirstOrDefault(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)); if (m is null && l.Count >= 3) return QuarantineNoLock("QUARANTINED_SLOTS_FULL"); if (!allowCommit) return false; return TrySaveColumnView(currentProfileCode, m?.ViewId, name, payload.Columns, out imported, out string? err) || QuarantineNoLock(err ?? "QUARANTINED_SAVE_REJECTED"); } }
    public IReadOnlyList<ShortcutSetConfig> GetShortcutSets(string profileCode) { lock (_sync) return _shortcuts.TryGetValue(profileCode, out var l) ? l.ToArray() : []; }
    public ShortcutSetConfig GetActiveShortcutSet(string profileCode) { lock (_sync) { string p = profileCode == "Y" ? "Y" : "Y1Y2"; var l = _shortcuts[p]; return _activeShortcut.TryGetValue(p, out string? id) && l.FirstOrDefault(s => s.SetId == id) is { } hit ? hit : l.FirstOrDefault(s => s.IsDefault) ?? l[0]; } }
    public bool TrySelectShortcutSet(string profileCode, string setId, out string? errorCode) { lock (_sync) { errorCode = null; if (!_shortcuts.TryGetValue(profileCode, out var l) || l.All(s => s.SetId != setId)) { errorCode = "SHORTCUT_SET_NOT_FOUND"; return false; } _activeShortcut[profileCode] = setId; return true; } }

    public bool TrySaveShortcutSet(string profileCode, string? existingSetId, string rawName, IReadOnlyList<string> optionalShortcuts, out ShortcutSetConfig? saved, out string? errorCode)
    {
        lock (_sync)
        {
            saved = null; errorCode = null;
            if (!_shortcuts.TryGetValue(profileCode, out var list)) { errorCode = "INVALID_PROFILE"; return false; }
            if (!TryNormalizeName(rawName, out string name) || list.Any(s => s.SetId != existingSetId && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))) { errorCode = "INVALID_OR_DUPLICATE_SET_NAME"; return false; }
            if (optionalShortcuts is null || optionalShortcuts.Count > 6) { errorCode = "SHORTCUT_LIMIT_EXCEEDED"; return false; }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string sc in optionalShortcuts) if (string.IsNullOrWhiteSpace(sc) || ImmutableAnchors.Contains(sc, StringComparer.Ordinal) || !AllowedShortcuts.Contains(sc) || !seen.Add(sc)) { errorCode = "INVALID_OR_ANCHOR_SHORTCUT"; return false; }
            if (existingSetId is null) { if (list.Count >= 3) { errorCode = "MAX_SHORTCUT_SETS_REACHED"; return false; } saved = new($"S-{profileCode}-{++_seq}", name, profileCode, optionalShortcuts.ToArray(), false); list.Add(saved); _configRev++; return true; }
            int idx = list.FindIndex(s => s.SetId == existingSetId); if (idx < 0) { errorCode = "SHORTCUT_SET_NOT_FOUND"; return false; }
            saved = list[idx] with { Name = name, OptionalShortcuts = optionalShortcuts.ToArray() }; list[idx] = saved; _configRev++; return true;
        }
    }

    public bool TryRemoveShortcutSet(string profileCode, string setId, out string? errorCode) { lock (_sync) { errorCode = null; if (!_shortcuts.TryGetValue(profileCode, out var l) || l.FindIndex(s => s.SetId == setId) is var idx && idx < 0) { errorCode = "SHORTCUT_SET_NOT_FOUND"; return false; } if (l.Count <= 1) { errorCode = "CANNOT_DELETE_LAST_SET"; return false; } l.RemoveAt(idx); if (l.All(s => !s.IsDefault)) l[0] = l[0] with { IsDefault = true }; _configRev++; return true; } }
    public static IReadOnlyList<string> GetCatalogColumns(string profileCode) => profileCode == "Y" ? SingleColCatalog : DualColCatalog;
    public static IReadOnlyList<string> GetTemplateColumns(string profileCode, string? viewId) => viewId == $"V-{profileCode}-2" ? ["Index", "Angle", "X", "R", "Z1", "Z2", "CX", "CR"] : viewId == $"V-{profileCode}-3" ? (profileCode == "Y" ? ["Index", "Angle", "BendLength", "Y", "Opening", "Speed", "Dwell", "Force"] : ["Index", "Angle", "BendLength", "Y1", "Y2", "Opening", "Speed", "Dwell", "Force"]) : (profileCode == "Y" ? ["Index", "Angle", "BendLength", "X", "Y", "Punch", "Die"] : ["Index", "Angle", "BendLength", "X", "Y1", "Y2", "Punch", "Die"]);
    public static IReadOnlyList<string> GetTemplateShortcuts(string profileCode, string? setId) => setId == $"S-{profileCode}-2" ? ["MoveUp", "MoveDown", "Insert", "Delete", "Undo", "Corrections"] : ["Previous", "Next", "Insert", "Delete", "Attributes", "Undo"];
    public static bool ValidateColumnSelection(string prof, IReadOnlyList<string>? cols, out string? err) => ValidateColumns(prof, cols, out err);
    public static bool TryNormalizeConfigName(string? raw, out string norm) => TryNormalizeName(raw, out norm);
    public string AllocateColumnViewId(string profileCode) { lock (_sync) return $"V-{profileCode}-{++_seq}"; }
    public string AllocateShortcutSetId(string profileCode) { lock (_sync) return $"S-{profileCode}-{++_seq}"; }

    public bool TryApplyCustomization(string profileCode, long expectedRevision, IReadOnlyList<ColumnViewConfig> views, IReadOnlyList<ShortcutSetConfig> sets, out string? errorCode)
    {
        lock (_sync)
        {
            errorCode = null;
            if (profileCode is not ("Y" or "Y1Y2") || !_views.ContainsKey(profileCode)) { errorCode = "INVALID_PROFILE"; return false; }
            if (expectedRevision != _configRev) { errorCode = IpcProtocolV1.RevisionConflictCode; return false; }
            if (views is not { Count: >= 1 and <= 3 }) { errorCode = views is { Count: 0 } ? "CANNOT_DELETE_LAST_VIEW" : "MAX_VIEWS_REACHED"; return false; }
            if (sets is not { Count: >= 1 and <= 3 }) { errorCode = sets is { Count: 0 } ? "CANNOT_DELETE_LAST_SET" : "MAX_SHORTCUT_SETS_REACHED"; return false; }
            var normViews = new List<ColumnViewConfig>(views.Count); var vIds = new HashSet<string>(StringComparer.Ordinal); var vNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase); bool vDef = false;
            foreach (var v in views)
            {
                if (string.IsNullOrWhiteSpace(v.ViewId) || !vIds.Add(v.ViewId) || !TryNormalizeName(v.Name, out string vn) || !vNames.Add(vn)) { errorCode = "INVALID_OR_DUPLICATE_VIEW_NAME"; return false; }
                if (!ValidateColumns(profileCode, v.Columns, out errorCode)) return false;
                bool isDef = v.IsDefault && !vDef; if (isDef) vDef = true;
                normViews.Add(new(v.ViewId, vn, profileCode, v.Columns.ToArray(), isDef));
            }
            if (!vDef) normViews[0] = normViews[0] with { IsDefault = true };
            var normSets = new List<ShortcutSetConfig>(sets.Count); var sIds = new HashSet<string>(StringComparer.Ordinal); var sNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase); bool sDef = false;
            foreach (var s in sets)
            {
                if (string.IsNullOrWhiteSpace(s.SetId) || !sIds.Add(s.SetId) || !TryNormalizeName(s.Name, out string sn) || !sNames.Add(sn)) { errorCode = "INVALID_OR_DUPLICATE_SET_NAME"; return false; }
                if (s.OptionalShortcuts is null || s.OptionalShortcuts.Count > 6) { errorCode = "SHORTCUT_LIMIT_EXCEEDED"; return false; }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (string sc in s.OptionalShortcuts) if (string.IsNullOrWhiteSpace(sc) || ImmutableAnchors.Contains(sc, StringComparer.Ordinal) || !AllowedShortcuts.Contains(sc) || !seen.Add(sc)) { errorCode = "INVALID_OR_ANCHOR_SHORTCUT"; return false; }
                bool isDef = s.IsDefault && !sDef; if (isDef) sDef = true;
                normSets.Add(new(s.SetId, sn, profileCode, s.OptionalShortcuts.ToArray(), isDef));
            }
            if (!sDef) normSets[0] = normSets[0] with { IsDefault = true };
            string prevDefSet = _shortcuts[profileCode].FirstOrDefault(s => s.IsDefault)?.SetId ?? string.Empty, nextDefSet = normSets.First(s => s.IsDefault).SetId, defVid = (normViews.FirstOrDefault(v => v.IsDefault) ?? normViews[0]).ViewId;
            _views[profileCode] = normViews; _shortcuts[profileCode] = normSets; _configRev++;
            foreach (var kv in _lastView.Where(kv => kv.Key.Profile == profileCode && normViews.All(v => v.ViewId != kv.Value)).ToArray()) _lastView[kv.Key] = defVid;
            foreach (var k in _scroll.Keys.Where(k => k.Profile == profileCode && normViews.All(v => v.ViewId != k.ViewId)).ToArray()) _scroll.Remove(k);
            if (!_activeShortcut.TryGetValue(profileCode, out string? curAct) || normSets.All(s => s.SetId != curAct) || prevDefSet != nextDefSet) _activeShortcut[profileCode] = nextDefSet;
            return true;
        }
    }
    private static bool ValidateColumns(string prof, IReadOnlyList<string>? cols, out string? err) { err = null; if (cols is not { Count: >= 2 and <= 12 } || cols[0] != "Index") { err = "INVALID_COLUMN_ANCHOR_OR_COUNT"; return false; } var seen = new HashSet<string>(StringComparer.Ordinal); foreach (string c in cols) { if (string.IsNullOrWhiteSpace(c) || !(CommonCols.Contains(c) || (prof == "Y" && c == "Y") || (prof == "Y1Y2" && c is "Y1" or "Y2"))) { err = "QUARANTINED_PROFILE_COLUMN_MISMATCH"; return false; } if (!seen.Add(c)) { err = "DUPLICATE_COLUMN"; return false; } } return true; }
    private static bool TryNormalizeName(string? raw, out string norm) { norm = string.Empty; if (string.IsNullOrWhiteSpace(raw) || raw.Any(char.IsControl)) return false; try { norm = raw.Normalize(NormalizationForm.FormC).Trim(); } catch (ArgumentException) { return false; } int n = 0; foreach (Rune r in norm.EnumerateRunes()) { if (Rune.IsControl(r) || ++n > 32) return false; } return n >= 1; }
    private static string ScopeKey(string? partId) => string.IsNullOrWhiteSpace(partId) ? "*" : partId;
    private bool QuarantineNoLock(string reason) { _quarantined++; _lastQuarantine = reason; return false; }
}
