using System.Text;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed record PunchRecord(string PunchId, string Name, long Revision, double? AngleDeg, double? RadiusMm, double? HeightMm, double? H1ShoulderMm, double? H2HeadMm, string PunchReference, string Orientation, string PunchType, IReadOnlyList<double?> RawGooseneckL, double? MaxLoadTonPerMeter, double? SafetyXsMm, double? ToolXCorrMm, bool BottomingGated, bool GeometryUsable, string Provenance, string? DerivedFrom = null, string? ReferenceEvidence = null);
public sealed record DieRecord(string DieId, string Name, long Revision, double? VOpeningMm, double? VeOemMm, double? BracketRawMm, string OpeningConvention, bool OpeningMappingConfirmed, double? AngleDeg, double? HeightMm, double? RadiusMm, string Orientation, double? Angle1Deg, double? Load1TonPerMeter, double? Angle2Deg, double? Load2TonPerMeter, double? MaxLoadTonPerMeter, IReadOnlyList<double?> RawDieL, double? SafetyXsMm, double? SafetyRsMm, double? RetractZoneMm, bool GeometryUsable, string Provenance, string? DerivedFrom = null, string? ReferenceEvidence = null);
public sealed record DieRawLoadQueryResult(string Status, double? RawTonPerMeter, double? CalculatedLimit);
public sealed record ToolReferenceHit(string PartId, string BendId);
public sealed record ToolReplaceMatch(string PartId, string BendId, long OldRevision);
public sealed record ToolReplaceTicket(string TicketId, bool IsPunch, string ProfileCode, long IndexRevision, string SourceToolId, long SourceRevision, string TargetToolId, long TargetRevision, IReadOnlyDictionary<string, string> ScopedPartSignatures, IReadOnlyList<ToolReplaceMatch> Matches) { public bool Consumed { get; internal set; } }
public sealed record ToolHistoryEntry(string ToolKind, string ToolId, string Action, long? BeforeRevision, long AfterRevision, string? DerivedFrom, object? BeforeSnapshot, object? AfterSnapshot);

public sealed class ToolLibraryStore
{
    private readonly object _sync = new();
    private readonly Dictionary<string, PunchRecord> _punches = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DieRecord> _dies = new(StringComparer.Ordinal);
    private readonly HashSet<string> _deletedPunches = new(StringComparer.Ordinal), _deletedDies = new(StringComparer.Ordinal);
    private readonly Queue<string> _delPunchQ = new(), _delDieQ = new();
    private readonly Dictionary<string, WorkingPartState> _indexedParts = new(StringComparer.Ordinal);
    private readonly List<ToolHistoryEntry> _history = [];
    private IReadOnlyList<string> _lastScopedIds = [];
    private bool _refIndexComplete = true;
    private long _indexRev = 1, _idSeq = 20, _txSeq;

    public bool IsReferenceIndexComplete { get { lock (_sync) return _refIndexComplete; } }
    public long IndexRevision { get { lock (_sync) return _indexRev; } }
    public string? LastUsedPunchId { get; private set; } public string? LastUsedDieId { get; private set; }
    public IReadOnlyList<string> LastPreviewScopedPartIds { get { lock (_sync) return _lastScopedIds; } }
    public IReadOnlyList<ToolHistoryEntry> History { get { lock (_sync) return _history.ToArray(); } }
    public void SetReferenceIndexComplete(bool complete) { lock (_sync) { _refIndexComplete = complete; _indexRev++; } }
    public void SetLastUsedPunch(string punchId) { lock (_sync) LastUsedPunchId = punchId; } public void SetLastUsedDie(string dieId) { lock (_sync) LastUsedDieId = dieId; }
    internal string NextToolId(bool isPunch) { lock (_sync) return $"{(isPunch ? "PUNCH" : "DIE")}-USR-{++_idSeq:D4}"; }

    public static bool TryValidateToolName(string? raw, int maxCodePoints, out string normalized)
    {
        normalized = string.Empty; if (string.IsNullOrWhiteSpace(raw)) return false;
        for (int i = 0; i < raw.Length;) { if (!Rune.TryGetRuneAt(raw, i, out Rune r) || Rune.IsControl(r)) return false; i += r.Utf16SequenceLength; }
        try { normalized = raw.Normalize(NormalizationForm.FormC).Trim(); } catch (ArgumentException) { return false; }
        int cp = 0; foreach (Rune r in normalized.EnumerateRunes()) if (Rune.IsControl(r) || ++cp > maxCodePoints) return false;
        return cp >= 1;
    }

    public void SyncFromSnapshot(FullStateSnapshotDto snapshot)
    {
        lock (_sync)
        {
            bool chg = false;
            foreach (var p in snapshot.Punches.Where(x => !_deletedPunches.Contains(x.PunchId))) if (!_punches.TryGetValue(p.PunchId, out var ex)) { _punches[p.PunchId] = new(p.PunchId, p.Name, p.Revision, p.AngleDeg, p.RadiusMm, p.HeightMm, null, null, "UNKNOWN", "NORMAL", "NORMAL", new double?[13], p.MaxLoadTonPerMeter, null, null, true, p.GeometryUsable, p.Provenance, null, p.Provenance); chg = true; } else if (p.Revision > ex.Revision) { _punches[p.PunchId] = ex with { Name = p.Name, Revision = p.Revision, HeightMm = p.HeightMm, RadiusMm = p.RadiusMm, AngleDeg = p.AngleDeg, MaxLoadTonPerMeter = p.MaxLoadTonPerMeter, GeometryUsable = p.GeometryUsable }; chg = true; }
            foreach (var d in snapshot.Dies.Where(x => !_deletedDies.Contains(x.DieId))) if (!_dies.TryGetValue(d.DieId, out var ex)) { _dies[d.DieId] = new(d.DieId, d.Name, d.Revision, d.VOpeningMm, null, null, "UNVERIFIED", false, d.AngleDeg, d.HeightMm, d.RadiusMm, "NORMAL", null, d.MaxLoadTonPerMeter, null, null, d.MaxLoadTonPerMeter, new double?[9], null, null, null, d.GeometryUsable, d.Provenance, null, d.Provenance); chg = true; } else if (d.Revision > ex.Revision) { bool hasTbl = ex.Angle1Deg.HasValue || ex.Angle2Deg.HasValue; _dies[d.DieId] = ex with { Name = d.Name, Revision = d.Revision, VOpeningMm = d.VOpeningMm, HeightMm = d.HeightMm, RadiusMm = d.RadiusMm, AngleDeg = d.AngleDeg, Load1TonPerMeter = hasTbl ? ex.Load1TonPerMeter : d.MaxLoadTonPerMeter, MaxLoadTonPerMeter = hasTbl ? null : d.MaxLoadTonPerMeter, GeometryUsable = d.GeometryUsable }; chg = true; }
            foreach (var sp in snapshot.Parts) if (_indexedParts.TryGetValue(sp.PartId, out var prevP)) { if (sp.Revision > prevP.SavedRevision) { _indexedParts[sp.PartId] = WorkingPartState.FromDto(sp, prevPart: prevP); chg = true; } } else if (_indexedParts.Count < 3) { _indexedParts[sp.PartId] = WorkingPartState.FromDto(sp); chg = true; }
            if (chg) _indexRev++;
        }
    }

    public void RegisterIndexedPart(WorkingPartState part) { ArgumentNullException.ThrowIfNull(part); lock (_sync) { if (!_indexedParts.ContainsKey(part.PartId) && _indexedParts.Count >= 3) _indexedParts.Remove(_indexedParts.Keys.First()); _indexedParts[part.PartId] = part; _indexRev++; } }
    public void RemoveIndexedPart(string partId) { if (!string.IsNullOrWhiteSpace(partId)) lock (_sync) if (_indexedParts.Remove(partId)) _indexRev++; }
    public IReadOnlyList<WorkingPartState> GetIndexedParts(WorkingPartState? activeWorkingPart) { lock (_sync) { var list = new List<WorkingPartState>(4); if (activeWorkingPart is not null) list.Add(activeWorkingPart); foreach (var p in _indexedParts.Values.Where(x => x.PartId != activeWorkingPart?.PartId).Take(3)) list.Add(p); return list; } }
    public bool HasPunch(string? punchId) => GetPunch(punchId) is not null; public bool HasDie(string? dieId) => GetDie(dieId) is not null;
    public IReadOnlyList<PunchRecord> GetPunches() { lock (_sync) return _punches.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToArray(); }
    public PunchRecord? GetPunch(string? punchId) { if (string.IsNullOrWhiteSpace(punchId)) return null; lock (_sync) return _punches.GetValueOrDefault(punchId); }
    public IReadOnlyList<DieRecord> GetDies() { lock (_sync) return _dies.Values.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToArray(); }
    public DieRecord? GetDie(string? dieId) { if (string.IsNullOrWhiteSpace(dieId)) return null; lock (_sync) return _dies.GetValueOrDefault(dieId); }
    internal void UpsertPunch(PunchRecord rec, string action, PunchRecord? beforeSnap) { lock (_sync) { _deletedPunches.Remove(rec.PunchId); _punches[rec.PunchId] = rec; RecordHistory("PUNCH", rec.PunchId, action, beforeSnap?.Revision, rec.Revision, rec.DerivedFrom, beforeSnap, rec); _indexRev++; } }
    internal void UpsertDie(DieRecord rec, string action, DieRecord? beforeSnap) { lock (_sync) { _deletedDies.Remove(rec.DieId); _dies[rec.DieId] = rec; RecordHistory("DIE", rec.DieId, action, beforeSnap?.Revision, rec.Revision, rec.DerivedFrom, beforeSnap, rec); _indexRev++; } }
    public IReadOnlyList<ToolReferenceHit> FindToolReferences(bool isPunch, string toolId, WorkingPartState? activeWorkingPart) { if (string.IsNullOrWhiteSpace(toolId)) return []; var hits = new List<ToolReferenceHit>(); foreach (var p in GetIndexedParts(activeWorkingPart)) foreach (var b in p.Bends) if ((isPunch ? b.PunchId : b.DieId) == toolId) hits.Add(new(p.PartId, b.BendId)); return hits; }

    internal bool TryDeleteTool(bool isPunch, string toolId, long expectedRev, WorkingPartState? activePart, out string? blockedSummary, out string? errorCode)
    {
        blockedSummary = null; errorCode = null;
        lock (_sync)
        {
            if (!_refIndexComplete) { errorCode = "REFERENCE_INDEX_INCOMPLETE"; return false; }
            object? prev = isPunch ? _punches.GetValueOrDefault(toolId) : _dies.GetValueOrDefault(toolId);
            if ((isPunch ? (prev as PunchRecord)?.Revision : (prev as DieRecord)?.Revision) != expectedRev) { errorCode = "TOOL_NOT_FOUND_OR_STALE"; return false; }
            var refs = FindToolReferences(isPunch, toolId, activePart);
            if (refs.Count > 0) { blockedSummary = string.Join(", ", refs.Select(r => $"{r.PartId}:{r.BendId}")); errorCode = "TOOL_IN_USE_DELETE_BLOCKED"; return false; }
            if (isPunch) { _punches.Remove(toolId); TrackDeleted(_deletedPunches, _delPunchQ, toolId); } else { _dies.Remove(toolId); TrackDeleted(_deletedDies, _delDieQ, toolId); }
            RecordHistory(isPunch ? "PUNCH" : "DIE", toolId, "DELETE", expectedRev, expectedRev, null, prev, null); _indexRev++; return true;
        }
    }

    public DieRawLoadQueryResult QueryDieRawLoad(string dieId, double queryAngleDeg)
        => !double.IsFinite(queryAngleDeg) || queryAngleDeg <= 0.0 || queryAngleDeg >= 180.0 ? new("INVALID_ANGLE", null, null) : GetDie(dieId) is { } d ? EvaluateDieRawLoad(d.Angle1Deg, d.Load1TonPerMeter, d.Angle2Deg, d.Load2TonPerMeter, d.MaxLoadTonPerMeter, queryAngleDeg) : new("NO_DATA", null, null);

    public static DieRawLoadQueryResult EvaluateDieRawLoad(double? angle1, double? load1, double? angle2, double? load2, double? maxLoad, double queryAngleDeg)
    {
        if (!double.IsFinite(queryAngleDeg) || queryAngleDeg <= 0.0 || queryAngleDeg >= 180.0) return new("INVALID_ANGLE", null, null);
        if (angle1 is null && load1 is null && angle2 is null && load2 is null && maxLoad is null) return new("NO_DATA", null, null);
        if ((angle1.HasValue && !load1.HasValue) || (angle2.HasValue != load2.HasValue) || (angle2.HasValue && (!angle1.HasValue || !load1.HasValue))) return new("INCOMPLETE_DATA", null, null);
        if (!angle1.HasValue && !angle2.HasValue) return (load1 ?? maxLoad) is double sl ? new("SINGLE_LIMIT_METADATA", sl, null) : new("NO_DATA", null, null);
        double a1 = angle1!.Value, l1 = load1!.Value;
        if (!angle2.HasValue) return Math.Abs(queryAngleDeg - a1) < 1e-6 ? new("EXACT_DATA_ONLY", l1, null) : new("OUTSIDE_DATA", null, null);
        double a2 = angle2.Value, l2 = load2!.Value;
        return Math.Abs(queryAngleDeg - a1) < 1e-6 ? new("EXACT_DATA_ONLY", l1, null) : Math.Abs(queryAngleDeg - a2) < 1e-6 ? new("EXACT_DATA_ONLY", l2, null) : queryAngleDeg > Math.Min(a1, a2) && queryAngleDeg < Math.Max(a1, a2) ? new("NO_MODEL", null, null) : new("OUTSIDE_DATA", null, null);
    }

    internal bool TryPreviewReplace(bool isPunch, string profileCode, string sourceId, string targetId, long? filterAngleTicks, string? filterPunchId, string? filterDieId, long? filterLengthTicks, WorkingPartState? activePart, out ToolReplaceTicket? ticket, out string? errorCode)
    {
        ticket = null; errorCode = null;
        lock (_sync)
        {
            if (!_refIndexComplete) { errorCode = "REFERENCE_INDEX_INCOMPLETE"; return false; }
            if (filterAngleTicks is null && string.IsNullOrWhiteSpace(filterPunchId) && string.IsNullOrWhiteSpace(filterDieId) && filterLengthTicks is null) { errorCode = "FILTER_REQUIRED"; return false; }
            long? srcRev = isPunch ? _punches.GetValueOrDefault(sourceId)?.Revision : _dies.GetValueOrDefault(sourceId)?.Revision;
            bool tgtOk = isPunch ? _punches.TryGetValue(targetId, out var tp) && tp.GeometryUsable : _dies.TryGetValue(targetId, out var td) && td.GeometryUsable;
            long tgtRev = isPunch ? _punches.GetValueOrDefault(targetId)?.Revision ?? 0 : _dies.GetValueOrDefault(targetId)?.Revision ?? 0;
            if (srcRev is null || !tgtOk || sourceId == targetId) { errorCode = "TARGET_TOOL_INVALID_OR_UNUSABLE"; return false; }
            var parts = GetIndexedParts(activePart); _lastScopedIds = parts.Select(p => p.PartId).ToArray();
            var sigs = parts.ToDictionary(p => p.PartId, p => p.ComputeSignature(), StringComparer.Ordinal); var matches = new List<ToolReplaceMatch>();
            foreach (var p in parts) foreach (var b in p.Bends.Where(x => !x.IsLocked)) if ((filterAngleTicks is null || b.AngleTicks == filterAngleTicks) && (string.IsNullOrWhiteSpace(filterPunchId) || b.PunchId == filterPunchId) && (string.IsNullOrWhiteSpace(filterDieId) || b.DieId == filterDieId) && (filterLengthTicks is null || (b.BendLengthEnabled && b.BendLengthTicks == filterLengthTicks)) && !(isPunch ? b.PunchId == targetId && b.PunchToolRevision == tgtRev : b.DieId == targetId && b.DieToolRevision == tgtRev)) matches.Add(new(p.PartId, b.BendId, isPunch ? b.PunchToolRevision : b.DieToolRevision));
            if (matches.Count == 0) { errorCode = "ZERO_MATCHES"; return false; }
            ticket = new($"rpl-{++_txSeq:D4}", isPunch, profileCode, _indexRev, sourceId, srcRev.Value, targetId, tgtRev, sigs, matches); return true;
        }
    }

    internal bool TryCommitReplace(ToolReplaceTicket t, KioskShellViewModel shell, out string? errorCode)
    {
        errorCode = null;
        lock (_sync)
        {
            if (t.Consumed) { errorCode = "REPLACE_TICKET_CONSUMED"; return false; }
            if (shell.CurrentProfileCode != t.ProfileCode) { errorCode = "PROFILE_MISMATCH"; return false; }
            if (!_refIndexComplete || _indexRev != t.IndexRevision) { errorCode = "REFERENCE_INDEX_INCOMPLETE_OR_STALE"; return false; }
            long? srcRev = t.IsPunch ? _punches.GetValueOrDefault(t.SourceToolId)?.Revision : _dies.GetValueOrDefault(t.SourceToolId)?.Revision;
            bool tgtOk = t.IsPunch ? _punches.TryGetValue(t.TargetToolId, out var tp) && tp.GeometryUsable && tp.Revision == t.TargetRevision : _dies.TryGetValue(t.TargetToolId, out var td) && td.GeometryUsable && td.Revision == t.TargetRevision;
            if (srcRev != t.SourceRevision || !tgtOk) { errorCode = "REPLACE_TICKET_STALE"; return false; }
            var parts = GetIndexedParts(shell.WorkingPart).ToDictionary(p => p.PartId, p => p, StringComparer.Ordinal);
            if (parts.Count != t.ScopedPartSignatures.Count || t.ScopedPartSignatures.Any(kv => !parts.TryGetValue(kv.Key, out var p) || p.ComputeSignature() != kv.Value)) { errorCode = "REPLACE_TICKET_STALE"; return false; }
            foreach (var g in t.Matches.GroupBy(m => m.PartId, StringComparer.Ordinal)) { var p = parts[g.Key]; var ids = g.Select(x => x.BendId).ToHashSet(StringComparer.Ordinal); bool chg = false; foreach (var b in p.Bends.Where(x => ids.Contains(x.BendId))) { if (t.IsPunch ? (b.PunchId == t.TargetToolId && b.PunchToolRevision == t.TargetRevision) : (b.DieId == t.TargetToolId && b.DieToolRevision == t.TargetRevision)) continue; if (t.IsPunch) { b.PunchId = t.TargetToolId; b.PunchToolRevision = t.TargetRevision; } else { b.DieId = t.TargetToolId; b.DieToolRevision = t.TargetRevision; } b.ApplyScopedInvalidation(); chg = true; } if (!chg) continue; p.SyncPartTools(this); p.InputRevision++; p.MachineReady = false; if (shell.WorkingPart?.PartId == p.PartId) { shell.IsPartDirty = true; shell.SyncWorkflowPartCommit(); } else if (_indexedParts.ContainsKey(p.PartId)) _indexedParts[p.PartId] = p; }
            t.Consumed = true; _indexRev++; return true;
        }
    }

    private static void TrackDeleted(HashSet<string> set, Queue<string> q, string id) { if (set.Add(id)) { while (set.Count > 256 && q.Count > 0) set.Remove(q.Dequeue()); q.Enqueue(id); } }
    private void RecordHistory(string kind, string id, string action, long? beforeRev, long afterRev, string? derived, object? before, object? after) { if (_history.Count >= 256) _history.RemoveAt(0); _history.Add(new(kind, id, action, beforeRev, afterRev, derived, before, after)); }
}
