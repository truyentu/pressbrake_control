using System.Text;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record CatalogFolder(string FolderId, string VolumeId, string? ParentFolderId, string Name, bool IsRoot);
public sealed record FavoriteFolderEntry(string FavoriteId, string Name, string VolumeId, string FolderId);
public sealed record ProgramCatalogEntry(string EntryId, string PartId, string Name, string ProfileCode, string Unit, int SchemaVersion, string VolumeId, string FolderId, long Revision, int StepCount, PartProgramDto? Snapshot, string Provenance, bool IsDxfDraft = false, bool GeometryUsable = true, bool ServerBacked = false);
public sealed record TransferPreviewRow(string EntryId, string SourceName, string DestName, bool HasConflict, string Resolution, bool StripsRuntimeCache);
public sealed record FileTransferTicket(string TicketId, string Mode, string SourceVolumeId, long SourceEpoch, string DestVolumeId, long DestEpoch, string DestFolderId, long CatalogRevision, string? CallerPartId, long CallerInputRevision, string CallerProfileCode, bool CallerIsDirty, IReadOnlyList<TransferPreviewRow> Rows) { public bool Consumed { get; internal set; } }

public sealed class ProgramCatalogStore
{
    private static readonly char[] ForbiddenChars = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];
    private static readonly HashSet<string> ReservedNames = new(["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"], StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();
    private readonly Dictionary<string, CatalogFolder> _folders = new(StringComparer.Ordinal) { ["PARTS_MAIN"] = new("PARTS_MAIN", "NC", null, "PARTS_MAIN", true), ["USB_PARTS"] = new("USB_PARTS", "USB", null, "USB_PARTS", true), ["NET_PARTS"] = new("NET_PARTS", "NETWORK", null, "NET_PARTS", true) };
    private readonly Dictionary<string, ProgramCatalogEntry> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FavoriteFolderEntry> _favorites = new(StringComparer.Ordinal);
    private long _seq, _catRev = 1, _usbEpoch = 1, _netEpoch = 1;

    public long CatalogRevision { get { lock (_sync) return _catRev; } }
    public long GetEpoch(string volumeId) { lock (_sync) return volumeId switch { "USB" => _usbEpoch, "NETWORK" => _netEpoch, _ => 1 }; }
    public void BumpVolumeEpoch(string volumeId) { lock (_sync) { if (volumeId == "USB") _usbEpoch++; else if (volumeId == "NETWORK") _netEpoch++; } }
    public static string RootFolderOf(string volumeId) => volumeId switch { "NC" => "PARTS_MAIN", "USB" => "USB_PARTS", "NETWORK" => "NET_PARTS", _ => "PARTS_MAIN" };

    public static bool TryValidatePortableName(string? raw, int maxCodePoints, out string normalized, out string errorCode)
    {
        normalized = string.Empty; errorCode = "INVALID_TEXT_INPUT";
        if (string.IsNullOrEmpty(raw)) return false;
        for (int i = 0; i < raw.Length;) { if (!Rune.TryGetRuneAt(raw, i, out Rune r) || Rune.IsControl(r)) return false; i += r.Utf16SequenceLength; }
        string nfc; try { nfc = raw.Normalize(NormalizationForm.FormC).Trim(); } catch (ArgumentException) { return false; }
        var sb = new StringBuilder(nfc.Length); bool ws = false;
        foreach (Rune r in nfc.EnumerateRunes()) { if (Rune.IsControl(r)) return false; if (Rune.IsWhiteSpace(r)) { if (!ws) sb.Append(' '); ws = true; } else { sb.Append(r.ToString()); ws = false; } }
        normalized = sb.ToString(); int cp = normalized.EnumerateRunes().Count();
        if (cp < 1 || cp > maxCodePoints) return false;
        if (normalized is "." || normalized.EndsWith('.') || normalized.Contains("..", StringComparison.Ordinal) || normalized.IndexOfAny(ForbiddenChars) >= 0 || ReservedNames.Contains(normalized.Split('.')[0])) { errorCode = "INVALID_PORTABLE_NAME"; return false; }
        errorCode = string.Empty; return true;
    }

    public void SyncFromSnapshot(FullStateSnapshotDto snapshot, string profileCode)
    {
        lock (_sync)
        {
            var seen = new HashSet<string>(snapshot.Parts.Select(p => p.PartId), StringComparer.Ordinal);
            foreach (string k in _entries.Values.Where(e => e.VolumeId == "NC" && e.ServerBacked && !seen.Contains(e.PartId)).Select(e => e.EntryId).ToArray()) _entries.Remove(k);
            foreach (var p in snapshot.Parts) { var ex = _entries.Values.FirstOrDefault(e => e.VolumeId == "NC" && e.PartId == p.PartId); string eid = ex?.EntryId ?? $"E-NC-{++_seq:D4}"; _entries[eid] = new(eid, p.PartId, p.Name, ex?.ProfileCode ?? profileCode, "mm", 1, "NC", ex?.FolderId ?? "PARTS_MAIN", p.Revision, p.Bends.Count, p, "NC_LOCAL", ServerBacked: true); }
            _catRev++;
        }
    }

    public void SeedExternalEntry(ProgramCatalogEntry entry) { lock (_sync) { _entries[entry.EntryId] = entry; _catRev++; } }
    public void RemoveEntry(string entryId) { lock (_sync) { if (_entries.Remove(entryId)) _catRev++; } }
    public bool HasFolder(string volumeId, string folderId) { lock (_sync) return _folders.TryGetValue(folderId, out var f) && f.VolumeId == volumeId; }
    public IReadOnlyList<CatalogFolder> GetFolders(string volumeId) { lock (_sync) return _folders.Values.Where(f => f.VolumeId == volumeId).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToArray(); }
    public IReadOnlyList<ProgramCatalogEntry> GetEntries(string volumeId, string folderId) { lock (_sync) return _entries.Values.Where(e => e.VolumeId == volumeId && e.FolderId == folderId).ToArray(); }
    public ProgramCatalogEntry? GetEntry(string entryId) { lock (_sync) return _entries.GetValueOrDefault(entryId); }
    public IReadOnlyList<FavoriteFolderEntry> GetFavorites() { lock (_sync) return _favorites.Values.ToArray(); }
    public bool TryAddFavorite(string name, string volumeId, string folderId, out FavoriteFolderEntry? fav, out string? err) { fav = null; if (!TryValidatePortableName(name, 64, out string norm, out string pe)) { err = pe; return false; } lock (_sync) { if (!HasFolder(volumeId, folderId)) { err = "FOLDER_NOT_FOUND"; return false; } string id = $"FAV-{++_seq:D4}"; fav = _favorites[id] = new(id, norm, volumeId, folderId); _catRev++; err = null; return true; } }
    public bool TryRemoveFavorite(string favoriteId, out string? err) { lock (_sync) { if (!_favorites.Remove(favoriteId)) { err = "FAVORITE_NOT_FOUND"; return false; } _catRev++; err = null; return true; } }

    public bool TryCreateFolder(string volumeId, string parentFolderId, string rawName, out CatalogFolder? folder, out string? errorCode)
    {
        folder = null; if (!TryValidatePortableName(rawName, 64, out string norm, out string pe)) { errorCode = pe; return false; }
        lock (_sync) { if (volumeId != "NC" || !_folders.TryGetValue(parentFolderId, out var pf) || pf.VolumeId != "NC") { errorCode = "FOLDER_SCOPE_FORBIDDEN"; return false; } if (_folders.Values.Any(f => f.ParentFolderId == parentFolderId && string.Equals(f.Name, norm, StringComparison.OrdinalIgnoreCase))) { errorCode = "DUPLICATE_FOLDER_NAME"; return false; } string fid = parentFolderId == "PARTS_MAIN" ? $"NC:{norm}" : $"{parentFolderId}/{norm}"; folder = _folders[fid] = new(fid, "NC", parentFolderId, norm, false); _catRev++; errorCode = null; return true; }
    }
    public bool TryDeleteEmptyFolder(string folderId, out string? errorCode) { lock (_sync) { if (!_folders.TryGetValue(folderId, out var f) || f.VolumeId != "NC" || f.IsRoot) { errorCode = "FOLDER_DELETE_FORBIDDEN"; return false; } if (_folders.Values.Any(c => c.ParentFolderId == folderId) || _entries.Values.Any(e => e.FolderId == folderId)) { errorCode = "FOLDER_NOT_EMPTY"; return false; } _folders.Remove(folderId); _catRev++; errorCode = null; return true; } }
    public bool TryAddDxfDraft(string folderId, string rawName, string profileCode, out ProgramCatalogEntry? created, out string? errorCode)
    {
        created = null; if (!TryValidatePortableName(rawName, 64, out string norm, out string pe)) { errorCode = pe; return false; }
        lock (_sync) { if (!HasFolder("NC", folderId)) { errorCode = "FOLDER_NOT_FOUND"; return false; } if (_entries.Values.Any(e => e.VolumeId == "NC" && e.FolderId == folderId && string.Equals(e.Name, norm, StringComparison.OrdinalIgnoreCase))) { errorCode = "DUPLICATE_TARGET_NAME"; return false; } string eid = $"E-DXF-{++_seq:D4}"; created = _entries[eid] = new(eid, $"DXF-{_seq:D4}", norm, profileCode, "mm", 1, "NC", folderId, 1, 0, null, "DXF_RECEIPT_FIXTURE_UNVERIFIED", IsDxfDraft: true, GeometryUsable: false); _catRev++; errorCode = null; return true; }
    }

    public bool TryApplyTransfer(FileTransferTicket t, out string? errorCode)
    {
        lock (_sync)
        {
            if (t.CatalogRevision != _catRev || GetEpoch(t.SourceVolumeId) != t.SourceEpoch || GetEpoch(t.DestVolumeId) != t.DestEpoch) { errorCode = "TRANSFER_TICKET_STALE"; return false; }
            var next = new Dictionary<string, ProgramCatalogEntry>(_entries, StringComparer.Ordinal); long seq = _seq;
            foreach (var r in t.Rows.Where(x => x.Resolution != "SKIP"))
            {
                if (!next.TryGetValue(r.EntryId, out var src)) { errorCode = "SOURCE_ENTRY_MISSING"; return false; }
                if (src.IsDxfDraft && t.Mode != "MOVE") { errorCode = "DXF_OVERWRITE_FORBIDDEN"; return false; }
                var conflict = next.Values.FirstOrDefault(e => e.VolumeId == t.DestVolumeId && e.FolderId == t.DestFolderId && string.Equals(e.Name, r.DestName, StringComparison.OrdinalIgnoreCase));
                if (conflict is not null)
                {
                    if (r.Resolution != "OVERWRITE") { errorCode = "DUPLICATE_TARGET_NAME"; return false; }
                    if (src.IsDxfDraft || conflict.IsDxfDraft) { errorCode = "DXF_OVERWRITE_FORBIDDEN"; return false; }
                    if (conflict.PartId == t.CallerPartId) { errorCode = "ACTIVE_PART_OVERWRITE_BLOCKED"; return false; }
                    if (t.Mode == "MOVE" && conflict.ServerBacked) { errorCode = "SERVER_PART_OVERWRITE_FORBIDDEN"; return false; }
                    if (conflict.ProfileCode != src.ProfileCode) { errorCode = "PROFILE_MISMATCH"; return false; }
                }
                if (t.Mode == "MOVE") { if (conflict is not null && conflict.EntryId != src.EntryId) next.Remove(conflict.EntryId); next[src.EntryId] = src with { FolderId = t.DestFolderId, Name = r.DestName }; }
                else if (t.Mode == "EXPORT") { string eid = conflict?.EntryId ?? $"E-EXP-{++seq:D4}"; next[eid] = new(eid, src.PartId, r.DestName, src.ProfileCode, src.Unit, 1, t.DestVolumeId, t.DestFolderId, (conflict?.Revision ?? 0) + 1, src.StepCount, src.Snapshot is null ? null : src.Snapshot with { Name = r.DestName }, $"EXPORTED:{src.PartId}"); }
                else if (t.Mode == "IMPORT") { string eid = conflict?.EntryId ?? $"E-IMP-{++seq:D4}", pid = conflict?.PartId ?? $"IMP-{seq:D4}"; long rev = conflict is null ? 1 : conflict.Revision + 1; var st = src.Snapshot is null ? null : src.Snapshot with { PartId = pid, Name = r.DestName, Revision = rev, ValidationRequired = true, Bends = src.Snapshot.Bends.Select(b => b with { Calculation = null }).ToArray() }; next[eid] = new(eid, pid, r.DestName, src.ProfileCode, "mm", 1, "NC", t.DestFolderId, rev, src.StepCount, st, $"IMPORTED:{src.PartId}@r{src.Revision};LOCAL_BINDING=NULL"); }
            }
            _seq = seq; _entries.Clear(); foreach (var kv in next) _entries[kv.Key] = kv.Value; _catRev++; errorCode = null; return true;
        }
    }
}