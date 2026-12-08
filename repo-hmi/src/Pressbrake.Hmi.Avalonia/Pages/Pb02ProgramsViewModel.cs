using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed class Pb02ProgramsViewModel(KioskShellViewModel shell) : IDisposable
{
    private readonly List<string> _selectedIds = [];
    private string _volumeId = "NC", _folderId = "PARTS_MAIN", _filter = string.Empty;
    private string? _transferMode, _destVol, _destFolder, _deleteTargetEntryId, _pendingDirtyAction, _pendingLoadEntryId;
    private long _txSeq, _newSeq;

    public KioskShellViewModel Shell { get; } = shell ?? throw new ArgumentNullException(nameof(shell));
    public string CurrentVolumeId => _volumeId;
    public string CurrentFolderId => _folderId;
    public string FilterQuery => _filter;
    public bool SortAscending { get; private set; } = true;
    public bool IsOemTreeTrashEnabled => false;
    public bool IsDirtyGuardOpen => _pendingDirtyAction is not null;
    public bool IsFileManagementOpen => _transferMode is not null;
    public string? TransferMode => _transferMode;
    public string? DestVolumeId => _destVol;
    public string? DestFolderId => _destFolder;
    public FileTransferTicket? ActiveTransferTicket { get; private set; }
    public string? LastErrorCode { get; private set; }
    public string? LastTransferStatus { get; private set; }
    public IReadOnlyCollection<string> SelectedEntryIds => _selectedIds.ToArray();

    public IReadOnlyList<ProgramCatalogEntry> VisibleEntries { get { var rows = Shell.Catalog.GetEntries(_volumeId, _folderId).AsEnumerable(); if (!string.IsNullOrWhiteSpace(_filter)) { string q = _filter.Trim().Normalize(NormalizationForm.FormC); rows = rows.Where(e => e.Name.Normalize(NormalizationForm.FormC).Contains(q, StringComparison.OrdinalIgnoreCase)); } return (SortAscending ? rows.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase) : rows.OrderByDescending(e => e.Name, StringComparer.OrdinalIgnoreCase)).ToArray(); } }
    public bool CancelAndReturn() => Shell.ReturnToCaller(Shell.CreatePageViewModel);
    public bool SelectVolume(string volumeId) { if (volumeId is not ("NC" or "USB" or "NETWORK")) return Fail("VOLUME_FORBIDDEN"); if (volumeId == "NETWORK" && Shell.CurrentRole is not (UserRole.Setup or UserRole.Service)) return Fail(IpcProtocolV1.AuthRoleForbiddenCode); _volumeId = volumeId; _folderId = ProgramCatalogStore.RootFolderOf(volumeId); InvalidateSelectionAndTicket(); return true; }
    public bool SelectFolder(string folderId) { if (!Shell.Catalog.HasFolder(_volumeId, folderId)) return Fail("FOLDER_NOT_FOUND"); _folderId = folderId; InvalidateSelectionAndTicket(); return true; }
    public bool AddFavorite(string name, string? volumeId = null, string? folderId = null) => CheckWriteGates() is { } g ? Fail(g) : !Shell.Catalog.TryAddFavorite(name, volumeId ?? _volumeId, folderId ?? _folderId, out _, out string? err) ? Fail(err!) : Ok();
    public bool RemoveFavorite(string favoriteId) => CheckWriteGates() is { } g ? Fail(g) : !Shell.Catalog.TryRemoveFavorite(favoriteId, out string? err) ? Fail(err!) : Ok();
    public bool OpenFavorite(string favoriteId) { var fav = Shell.Catalog.GetFavorites().FirstOrDefault(f => f.FavoriteId == favoriteId); if (fav is null) return Fail("FAVORITE_NOT_FOUND"); if (fav.VolumeId == "NETWORK" && Shell.CurrentRole is not (UserRole.Setup or UserRole.Service)) return Fail(IpcProtocolV1.AuthRoleForbiddenCode); if (!Shell.Catalog.HasFolder(fav.VolumeId, fav.FolderId)) return Fail("FOLDER_NOT_FOUND"); _volumeId = fav.VolumeId; _folderId = fav.FolderId; InvalidateSelectionAndTicket(); return true; }
    public void SetFilter(string query) { _filter = query ?? string.Empty; InvalidateSelectionAndTicket(); }
    public void SetSortOrder(bool ascending) { SortAscending = ascending; InvalidateSelectionAndTicket(); }
    public void SelectEntry(string entryId, bool multi = false) { if (VisibleEntries.All(e => e.EntryId != entryId)) return; if (!multi) _selectedIds.Clear(); if (!_selectedIds.Contains(entryId, StringComparer.Ordinal)) _selectedIds.Add(entryId); LastErrorCode = null; Shell.RaiseShellChanged(); }
    public void SelectAllVisible() { _selectedIds.Clear(); foreach (var e in VisibleEntries) _selectedIds.Add(e.EntryId); ActiveTransferTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool CreateFolder(string rawName) => CheckWriteGates() is { } g ? Fail(g) : !Shell.Catalog.TryCreateFolder(_volumeId, _folderId, rawName, out _, out string? err) ? Fail(err!) : Ok();
    public bool DeleteEmptyFolder(string folderId) { if (CheckWriteGates() is { } g) return Fail(g); if (!Shell.Catalog.TryDeleteEmptyFolder(folderId, out string? err)) return Fail(err!); if (_folderId == folderId) _folderId = "PARTS_MAIN"; InvalidateSelectionAndTicket(); return true; }
    public void TapOemTreeTrashM30() => Fail("M30_OEM_TRASH_UNVERIFIED");
    public bool NewNumericalPart() { if (CheckWriteGates() is { } g) return Fail(g); if (Shell.IsPartDirty) { _pendingDirtyAction = "NEW"; _pendingLoadEntryId = null; Shell.RaiseShellChanged(); return false; } return ExecuteNewNumerical(); }
    public bool LoadSelectedPart() { if (!TryValidateSelectedLoadCandidate(out var e, out string? err)) return Fail(err!); if (Shell.IsPartDirty) { _pendingDirtyAction = "LOAD"; _pendingLoadEntryId = e!.EntryId; Shell.RaiseShellChanged(); return false; } return ExecuteLoadEntry(e!); }

    public async Task<bool> DirtyGuardSaveAndLoadAsync(CancellationToken ct = default)
    {
        if (_pendingDirtyAction is not { } act) return false;
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || wp.IsUnnamed || string.IsNullOrWhiteSpace(wp.Name)) return Fail("UNNAMED_PART_REQUIRES_SAVE_AS");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        try { var res = await Shell.IpcClient.SendCommandAsync("SavePart", JsonSerializer.Serialize(wp.ToDto(Shell.Localizer.CurrentLanguage), ContractJson.DefaultOptions), ct: ct); if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "SAVE_PART_REJECTED"); Shell.IsPartDirty = false; }
        finally { Shell.EndIpcBusy(); }
        return FinishPendingDirtyAction(act);
    }

    public bool DirtyGuardDiscardAndLoad() => _pendingDirtyAction is { } act && FinishPendingDirtyAction(act);
    public void DirtyGuardCancel() { _pendingDirtyAction = null; _pendingLoadEntryId = null; Shell.RaiseShellChanged(); }
    private bool FinishPendingDirtyAction(string act) { if (act == "NEW") { _pendingDirtyAction = null; _pendingLoadEntryId = null; return ExecuteNewNumerical(); } if (act != "LOAD" || _pendingLoadEntryId is not { } eid || Shell.Catalog.GetEntry(eid) is not { } e || e.IsDxfDraft || !e.GeometryUsable || e.Snapshot is null || e.ProfileCode != Shell.CurrentProfileCode) return Fail("ENTRY_NOT_LOADABLE"); _pendingDirtyAction = null; _pendingLoadEntryId = null; return ExecuteLoadEntry(e); }

    private bool TryValidateSelectedLoadCandidate(out ProgramCatalogEntry? entry, out string? err)
    {
        entry = null; err = null;
        if (_volumeId != "NC" || _selectedIds.Count != 1 || Shell.Catalog.GetEntry(_selectedIds[0]) is not { } e) { err = "SELECT_SINGLE_NC_PART"; return false; }
        if (e.IsDxfDraft || !e.GeometryUsable || e.Snapshot is null || e.SchemaVersion != 1 || e.Unit != "mm" || e.ProfileCode != Shell.CurrentProfileCode) { err = e.ProfileCode != Shell.CurrentProfileCode ? "PROFILE_MISMATCH" : e.SchemaVersion != 1 ? "UNSUPPORTED_SCHEMA" : e.Unit != "mm" ? "UNSUPPORTED_UNIT" : "ENTRY_NOT_LOADABLE"; return false; }
        entry = e; return true;
    }

    private bool ExecuteLoadEntry(ProgramCatalogEntry e) { var wp = WorkingPartState.FromDto(e.Snapshot!); wp.MachineReady = false; return Shell.CompleteChildLoadAndReturn(wp, isDirty: false, Shell.CreatePageViewModel); }
    private bool ExecuteNewNumerical() { var wp = new WorkingPartState($"UNSAVED-{++_newSeq:D4}", string.Empty, 1, 100, "MAT-S235-3MM", "PUNCH-STD-86", "DIE-V24-88", [new("B-1", 900, 50_000, 0) { CalculationStatus = CalculationStatus.NeedsData }], false) { IsUnnamed = true }; Shell.Preferences.SeedInitialNewPart(wp); return Shell.CompleteChildLoadAndReturn(wp, isDirty: true, Shell.CreatePageViewModel); }
    public bool RequestDeleteSelected(bool allowActiveLoadedPart = false) { if (CheckWriteGates() is { } g) return Fail(g); if (_volumeId != "NC" || _selectedIds.Count != 1 || Shell.Catalog.GetEntry(_selectedIds[0]) is not { } e) return Fail("SELECT_SINGLE_NC_PART"); if (Shell.WorkingPart?.PartId == e.PartId && (!allowActiveLoadedPart || Shell.IsPartDirty)) return Fail(Shell.IsPartDirty ? "CALLER_PART_DIRTY" : "ACTIVE_PART_DELETE_BLOCKED"); _deleteTargetEntryId = e.EntryId; return Ok(); }

    public async Task<bool> ConfirmDeleteSelectedAsync(CancellationToken ct = default)
    {
        if (_deleteTargetEntryId is not { } eid || Shell.Catalog.GetEntry(eid) is not { } e || CheckWriteGates() is not null || !Shell.TryBeginIpcBusy()) return false;
        try { if (e.ServerBacked) { var res = await Shell.IpcClient.SendCommandAsync("DeletePart", JsonSerializer.Serialize(new { partId = e.PartId }, ContractJson.DefaultOptions), ct: ct); if (res.Receipt.Outcome != OperationOutcome.Committed) return Fail(res.ValidationErrors.FirstOrDefault() ?? "DELETE_PART_REJECTED"); } else Shell.Catalog.RemoveEntry(eid); if (Shell.WorkingPart?.PartId == e.PartId) { Shell.LoadWorkingPart(null, null, clearDirty: true); Shell.SyncDeletedPartInReturnStack(e.PartId); } _deleteTargetEntryId = null; InvalidateSelectionAndTicket(); return true; }
        finally { Shell.EndIpcBusy(); }
    }

    public bool OpenFileManagement(string mode, string sourceVol, string sourceFolder, string destVol, string destFolder)
    {
        bool okPair = (mode == "EXPORT" && sourceVol == "NC" && destVol is "USB" or "NETWORK") || (mode == "IMPORT" && sourceVol is "USB" or "NETWORK" && destVol == "NC") || (mode == "MOVE" && sourceVol == "NC" && destVol == "NC" && sourceFolder != destFolder);
        if (!okPair) return Fail(mode == "MOVE" ? "MOVE_CROSS_VOLUME_FORBIDDEN" : "INVALID_TRANSFER_DIRECTION");
        if ((sourceVol == "NETWORK" || destVol == "NETWORK") && Shell.CurrentRole is not (UserRole.Setup or UserRole.Service)) return Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (!Shell.Catalog.HasFolder(sourceVol, sourceFolder) || !Shell.Catalog.HasFolder(destVol, destFolder)) return Fail("FOLDER_NOT_FOUND");
        _transferMode = mode; _volumeId = sourceVol; _folderId = sourceFolder; _destVol = destVol; _destFolder = destFolder; InvalidateSelectionAndTicket(); return true;
    }

    public bool PreviewTransfer()
    {
        if (_transferMode is not { } mode || _destVol is not { } dv || _destFolder is not { } df) return Fail("FILE_MGR_NOT_OPEN");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (_selectedIds.Count == 0) return Fail("EMPTY_SELECTION");
        var destExisting = Shell.Catalog.GetEntries(dv, df);
        var rows = new List<TransferPreviewRow>(_selectedIds.Count);
        foreach (string id in _selectedIds)
        {
            if (Shell.Catalog.GetEntry(id) is not { } src || src.VolumeId != _volumeId || src.FolderId != _folderId) return Fail("ENTRY_OUT_OF_SCOPE");
            if (mode == "IMPORT" && (src.IsDxfDraft || src.Snapshot is null || src.SchemaVersion is not (0 or 1) || src.Unit != "mm" || src.ProfileCode != Shell.CurrentProfileCode))
                return Fail(src.ProfileCode != Shell.CurrentProfileCode ? "PROFILE_MISMATCH" : src.Unit != "mm" ? "UNSUPPORTED_UNIT" : src.SchemaVersion is not (0 or 1) ? "UNSUPPORTED_SCHEMA" : "INVALID_IMPORT_PAYLOAD");
            bool conflict = destExisting.Any(x => string.Equals(x.Name, src.Name, StringComparison.OrdinalIgnoreCase) && (mode != "MOVE" || x.EntryId != src.EntryId));
            rows.Add(new(src.EntryId, src.Name, src.Name, conflict, conflict ? "UNRESOLVED" : "NEW", mode == "IMPORT"));
        }
        ActiveTransferTicket = new($"tx-{++_txSeq:D4}", mode, _volumeId, Shell.Catalog.GetEpoch(_volumeId), dv, Shell.Catalog.GetEpoch(dv), df, Shell.Catalog.CatalogRevision, Shell.WorkingPart?.PartId, Shell.WorkingPart?.InputRevision ?? 0, Shell.CurrentProfileCode, Shell.IsPartDirty, rows);
        return Ok();
    }

    public void CancelTransferPreview() { ActiveTransferTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public bool SetConflictResolution(string entryId, string resolution, string? renameTo = null)
    {
        if (ActiveTransferTicket is not { Consumed: false } t || resolution is not ("RENAME" or "SKIP" or "OVERWRITE")) return false;
        int idx = t.Rows.ToList().FindIndex(r => r.EntryId == entryId); if (idx < 0) return false;
        string destName = t.Rows[idx].SourceName;
        if (resolution == "RENAME" && !ProgramCatalogStore.TryValidatePortableName(renameTo, 64, out destName, out string pe)) return Fail(pe);
        var updated = t.Rows.ToArray(); updated[idx] = updated[idx] with { DestName = destName, Resolution = resolution };
        ActiveTransferTicket = t with { Rows = updated }; return Ok();
    }

    public bool CommitTransfer()
    {
        if (ActiveTransferTicket is not { } t) return Fail("NO_TRANSFER_TICKET");
        if (t.Consumed) return Fail("TRANSFER_TICKET_CONSUMED");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart?.PartId != t.CallerPartId || (Shell.WorkingPart?.InputRevision ?? 0) != t.CallerInputRevision || Shell.CurrentProfileCode != t.CallerProfileCode || Shell.IsPartDirty != t.CallerIsDirty || Shell.Catalog.CatalogRevision != t.CatalogRevision || Shell.Catalog.GetEpoch(t.SourceVolumeId) != t.SourceEpoch || Shell.Catalog.GetEpoch(t.DestVolumeId) != t.DestEpoch)
            return Fail("TRANSFER_TICKET_STALE");
        if (t.Rows.Any(r => r.Resolution == "UNRESOLVED")) return Fail("CONFLICT_UNRESOLVED");
        var activeRows = t.Rows.Where(r => r.Resolution != "SKIP").ToArray();
        if (activeRows.Length == 0) { t.Consumed = true; ActiveTransferTicket = null; LastTransferStatus = "ALL_SKIPPED_NO_TX"; Shell.RaiseShellChanged(); return true; }
        var batchNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in activeRows) if (!batchNames.Add(r.DestName)) return Fail("DUPLICATE_TARGET_NAME");
        if (!Shell.Catalog.TryApplyTransfer(t, out string? applyErr)) return Fail(applyErr!);
        t.Consumed = true; ActiveTransferTicket = null; _selectedIds.Clear(); LastErrorCode = null; LastTransferStatus = "COMMITTED_RAM"; Shell.RaiseShellChanged(); return true;
    }

    public bool ImportDxfDraft(string draftName, string unit = "mm", bool closedSingleContour = true) => CheckWriteGates() is { } g ? Fail(g) : Shell.IsPartDirty ? Fail("CALLER_PART_DIRTY") : unit != "mm" ? Fail("DXF_UNIT_NOT_MM") : !closedSingleContour ? Fail("DXF_CONTOUR_INVALID") : !Shell.Catalog.TryAddDxfDraft(_volumeId == "NC" ? _folderId : "PARTS_MAIN", draftName, Shell.CurrentProfileCode, out _, out string? err) ? Fail(err!) : Ok();
    private void InvalidateSelectionAndTicket() { _selectedIds.Clear(); ActiveTransferTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    private string? CheckWriteGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}