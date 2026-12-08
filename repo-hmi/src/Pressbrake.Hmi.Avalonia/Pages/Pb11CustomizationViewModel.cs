using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record CustomizationConfirmTicket(string TicketId, string Kind, string TargetId, long ExpectedConfigRevision, long BufferGeneration, string ProfileCode);

public sealed class Pb11CustomizationBuffer
{
    public Pb11CustomizationBuffer(string profileCode, ListAndShortcutConfigStore store) { ProfileCode = profileCode; ReloadFrom(store, profileCode); }
    public string ProfileCode { get; private set; }
    public long ExpectedConfigRevision { get; set; }
    public long Generation { get; set; }
    public long TxSeq { get; set; }
    public List<ColumnViewConfig> Views { get; } = [];
    public List<ShortcutSetConfig> Sets { get; } = [];
    public string SelectedViewId { get; set; } = string.Empty;
    public string SelectedSetId { get; set; } = string.Empty;

    public void ReloadFrom(ListAndShortcutConfigStore store, string? profileCode = null)
    {
        if (profileCode is "Y" or "Y1Y2") ProfileCode = profileCode;
        ExpectedConfigRevision = store.ConfigRevision; Generation++;
        Views.Clear(); Views.AddRange(store.GetColumnViews(ProfileCode));
        Sets.Clear(); Sets.AddRange(store.GetShortcutSets(ProfileCode));
        if (Views.All(v => v.ViewId != SelectedViewId)) SelectedViewId = store.GetActiveColumnView(ProfileCode).ViewId;
        if (Sets.All(s => s.SetId != SelectedSetId)) SelectedSetId = store.GetActiveShortcutSet(ProfileCode).SetId;
    }
}

public sealed class Pb11CustomizationViewModel : IDisposable
{
    public static IReadOnlyList<string> ContextGroups { get; } = ["NUMERICAL", "GRAPH_NUMERICAL", "2D_3D", "VIEWER"];
    private string? _pendingNavIntent;

    public Pb11CustomizationViewModel(KioskShellViewModel shell, string pageId = "PB11-P5", Pb11CustomizationBuffer? sharedBuffer = null)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        PageId = pageId is "PB11-P5" or "PB11-P6" ? pageId : throw new ArgumentOutOfRangeException(nameof(pageId));
        SharedBuffer = sharedBuffer is not null && sharedBuffer.ProfileCode == shell.CurrentProfileCode ? sharedBuffer : new Pb11CustomizationBuffer(shell.CurrentProfileCode, shell.ConfigStore);
        SyncSelections();
    }

    public KioskShellViewModel Shell { get; }
    public string PageId { get; }
    public Pb11CustomizationBuffer SharedBuffer { get; }
    public string ProfileCode => SharedBuffer.ProfileCode;
    public bool IsPreviousVisible => true;
    public bool IsNextVisible => PageId == "PB11-P5";
    public bool IsDirtyGuardOpen => _pendingNavIntent is not null;
    public CustomizationConfirmTicket? ActiveTicket { get; private set; }
    public bool HasActiveModal => IsDirtyGuardOpen || ActiveTicket is not null;
    public string ProvenanceBannerText => Shell.Localizer["pb11.prov"];
    public string ClockDisplayText => Shell.Preferences.FormatDisplayClock();
    public string NameInput { get; set; } = string.Empty;
    public IReadOnlyList<ColumnViewConfig> BufferViews => SharedBuffer.Views;
    public string SelectedViewId => SharedBuffer.SelectedViewId;
    public ColumnViewConfig SelectedView => SharedBuffer.Views.FirstOrDefault(v => v.ViewId == SelectedViewId) ?? SharedBuffer.Views[0];
    public IReadOnlyList<string> SelectedColumns => SelectedView.Columns;
    public IReadOnlyList<string> AvailableColumns => ListAndShortcutConfigStore.GetCatalogColumns(ProfileCode).Where(c => !SelectedColumns.Contains(c, StringComparer.Ordinal)).ToArray();
    public string? SelectedColumnItem { get; private set; }
    public string? AvailableColumnItem { get; private set; }
    public string SelectedContextGroup => "NUMERICAL";
    public IReadOnlyList<ShortcutSetConfig> BufferShortcutSets => SharedBuffer.Sets;
    public string SelectedSetId => SharedBuffer.SelectedSetId;
    public ShortcutSetConfig SelectedSet => SharedBuffer.Sets.FirstOrDefault(s => s.SetId == SelectedSetId) ?? SharedBuffer.Sets[0];
    public IReadOnlyList<string> ImmutableAnchors => ListAndShortcutConfigStore.ImmutableAnchors;
    public IReadOnlyList<string> SelectedShortcuts => SelectedSet.OptionalShortcuts;
    public IReadOnlyList<string> AvailableShortcuts => ListAndShortcutConfigStore.AllowedShortcutCatalog.Where(s => !SelectedShortcuts.Contains(s, StringComparer.Ordinal)).ToArray();
    public string? SelectedShortcutItem { get; private set; }
    public string? AvailableShortcutItem { get; private set; }
    public IReadOnlyList<string> PreviewStripItems => ["List", .. SelectedShortcuts, "Index", "Start", "Stop"];
    public string? LastPreviewReceipt { get; private set; }
    public string? LastGateNoticeCode { get; private set; }
    public string? LastErrorCode { get; private set; }

    public bool IsDirty
    {
        get
        {
            var cv = Shell.ConfigStore.GetColumnViews(ProfileCode); var cs = Shell.ConfigStore.GetShortcutSets(ProfileCode);
            if (cv.Count != SharedBuffer.Views.Count || cs.Count != SharedBuffer.Sets.Count) return true;
            for (int i = 0; i < cv.Count; i++) if (cv[i] is var a && SharedBuffer.Views[i] is var b && (a.ViewId != b.ViewId || a.Name != b.Name || a.IsDefault != b.IsDefault || !a.Columns.SequenceEqual(b.Columns, StringComparer.Ordinal))) return true;
            for (int i = 0; i < cs.Count; i++) if (cs[i] is var a && SharedBuffer.Sets[i] is var b && (a.SetId != b.SetId || a.Name != b.Name || a.IsDefault != b.IsDefault || !a.OptionalShortcuts.SequenceEqual(b.OptionalShortcuts, StringComparer.Ordinal))) return true;
            return false;
        }
    }

    internal void SyncProfileIfClean() { if (SharedBuffer.ProfileCode != Shell.CurrentProfileCode && !IsDirty && !HasActiveModal) { SharedBuffer.ReloadFrom(Shell.ConfigStore, Shell.CurrentProfileCode); SyncSelections(); } }
    public bool NextPage() => PageId == "PB11-P5" && !Shell.Keypad.IsOpen && !Shell.ScreenCleaning.IsActive && (ActiveTicket is not null ? Fail("CONFIRM_TICKET_OPEN") : Shell.NavigateTo("PB11-P6", new Pb11CustomizationViewModel(Shell, "PB11-P6", SharedBuffer), pushReturnTicket: false));
    public bool PreviousPage() => !Shell.Keypad.IsOpen && !Shell.ScreenCleaning.IsActive && (ActiveTicket is not null ? Fail("CONFIRM_TICKET_OPEN") : PageId == "PB11-P6" ? Shell.NavigateTo("PB11-P5", new Pb11CustomizationViewModel(Shell, "PB11-P5", SharedBuffer), pushReturnTicket: false) : GuardOrNavigate("PREV"));
    public bool ExitToMenu() => GuardOrNavigate("MENU");
    public bool TapStatusZone() => GuardOrNavigate("STATUS");
    public bool HoldStatusZone() => Gate("STATUS_HOLD_DISABLED_ON_PB11");
    public bool StartScreenCleaning() { bool ok = Shell.ScreenCleaning.TryStart(); LastErrorCode = ok ? null : Shell.ScreenCleaning.LastRejectionCode; if (!ok) Shell.RaiseShellChanged(); return ok; }

    public bool ApplyChanges()
    {
        if (ActiveTicket is not null) return Fail("CONFIRM_TICKET_OPEN");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (ProfileCode != Shell.CurrentProfileCode) return Fail("PROFILE_MISMATCH");
        if (!Shell.ConfigStore.TryApplyCustomization(ProfileCode, SharedBuffer.ExpectedConfigRevision, SharedBuffer.Views, SharedBuffer.Sets, out string? err)) return Fail(err ?? "APPLY_REJECTED");
        SharedBuffer.ReloadFrom(Shell.ConfigStore, Shell.CurrentProfileCode); SyncSelections(); return Ok();
    }

    public void CancelChanges() { ActiveTicket = null; _pendingNavIntent = null; SharedBuffer.ReloadFrom(Shell.ConfigStore, Shell.CurrentProfileCode); SyncSelections(); LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool DirtyGuardApplyAndProceed() { if (_pendingNavIntent is not { } intent || !ApplyChanges()) return false; _pendingNavIntent = null; return ExecuteNavIntent(intent); }
    public bool DirtyGuardCancelAndProceed() { if (_pendingNavIntent is not { } intent) return false; ActiveTicket = null; _pendingNavIntent = null; SharedBuffer.ReloadFrom(Shell.ConfigStore, Shell.CurrentProfileCode); SyncSelections(); LastErrorCode = null; return ExecuteNavIntent(intent); }
    public void DismissDirtyGuard() { _pendingNavIntent = null; Shell.RaiseShellChanged(); }
    public void CancelTicket() { ActiveTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public bool SelectColumnView(string viewId) { if (SharedBuffer.Views.All(v => v.ViewId != viewId)) return Fail("VIEW_NOT_FOUND"); SharedBuffer.SelectedViewId = viewId; SharedBuffer.Generation++; SyncSelections(); return Ok(); }
    public void SelectSelectedColumn(string? col) { if (col is not null && SelectedColumns.Contains(col, StringComparer.Ordinal)) SelectedColumnItem = col; }
    public void SelectAvailableColumn(string? col) { if (col is not null && AvailableColumns.Contains(col, StringComparer.Ordinal)) AvailableColumnItem = col; }

    public bool AddColumnView(string? rawName = null)
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        if (SharedBuffer.Views.Count >= 3) return Fail("MAX_VIEWS_REACHED");
        if (!ListAndShortcutConfigStore.TryNormalizeConfigName(rawName ?? NameInput, out string name) || SharedBuffer.Views.Any(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase))) return Fail("INVALID_OR_DUPLICATE_VIEW_NAME");
        var added = new ColumnViewConfig(Shell.ConfigStore.AllocateColumnViewId(ProfileCode), name, ProfileCode, SelectedColumns.ToArray(), false);
        SharedBuffer.Views.Add(added); SharedBuffer.SelectedViewId = added.ViewId; SharedBuffer.Generation++; NameInput = string.Empty; SyncSelections(); return Ok();
    }

    public bool RenameColumnView(string? rawName = null) { if (CheckWriteGates() is { } g) return Fail(g); if (!ListAndShortcutConfigStore.TryNormalizeConfigName(rawName ?? NameInput, out string name) || SharedBuffer.Views.Any(v => v.ViewId != SelectedViewId && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase))) return Fail("INVALID_OR_DUPLICATE_VIEW_NAME"); int idx = SharedBuffer.Views.FindIndex(v => v.ViewId == SelectedViewId); SharedBuffer.Views[idx] = SharedBuffer.Views[idx] with { Name = name }; SharedBuffer.Generation++; NameInput = string.Empty; return Ok(); }
    public bool OverwriteColumnView(string? targetViewId = null) { if (CheckWriteGates() is { } g) return Fail(g); string tid = targetViewId ?? (ListAndShortcutConfigStore.TryNormalizeConfigName(NameInput, out string tn) && SharedBuffer.Views.FirstOrDefault(v => string.Equals(v.Name, tn, StringComparison.OrdinalIgnoreCase)) is { } hit ? hit.ViewId : SelectedViewId); int idx = SharedBuffer.Views.FindIndex(v => v.ViewId == tid); if (idx < 0) return Fail("VIEW_NOT_FOUND"); SharedBuffer.Views[idx] = SharedBuffer.Views[idx] with { Columns = SelectedColumns.ToArray() }; SharedBuffer.Generation++; NameInput = string.Empty; return Ok(); }
    public bool SetDefaultColumnView(string? viewId = null) { if (CheckWriteGates() is { } g) return Fail(g); string vid = viewId ?? SelectedViewId; if (SharedBuffer.Views.All(v => v.ViewId != vid)) return Fail("VIEW_NOT_FOUND"); for (int i = 0; i < SharedBuffer.Views.Count; i++) SharedBuffer.Views[i] = SharedBuffer.Views[i] with { IsDefault = SharedBuffer.Views[i].ViewId == vid }; SharedBuffer.Generation++; return Ok(); }
    public bool RequestRemoveColumnView() => CheckWriteGates() is { } g ? Fail(g) : SharedBuffer.Views.Count <= 1 ? Fail("CANNOT_DELETE_LAST_VIEW") : OpenTicket("REMOVE_VIEW", SelectedViewId);
    public bool RequestResetColumnView() => CheckWriteGates() is { } g ? Fail(g) : OpenTicket("RESET_VIEW", SelectedViewId);
    public bool RequestFactoryRestore() => CheckWriteGates() is { } g ? Fail(g) : OpenTicket("FACTORY_RESTORE", Shell.CurrentProfileCode);

    public bool AddColumnToSelected(string? columnId = null)
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        string? col = columnId ?? AvailableColumnItem;
        if (string.IsNullOrWhiteSpace(col) || !ListAndShortcutConfigStore.GetCatalogColumns(ProfileCode).Contains(col, StringComparer.Ordinal)) return Fail("QUARANTINED_PROFILE_COLUMN_MISMATCH");
        if (SelectedColumns.Contains(col, StringComparer.Ordinal)) return Fail("DUPLICATE_COLUMN");
        if (SelectedColumns.Count >= 12) return Fail("MAX_COLUMNS_REACHED");
        UpdateSelectedColumns([.. SelectedColumns, col]); SelectedColumnItem = col; SyncSelections(); return Ok();
    }

    public bool RemoveColumnFromSelected(string? columnId = null)
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        string? col = columnId ?? SelectedColumnItem;
        if (col == "Index") return Fail("MANDATORY_INDEX_COLUMN");
        if (string.IsNullOrWhiteSpace(col) || !SelectedColumns.Contains(col, StringComparer.Ordinal)) return Fail("COLUMN_NOT_SELECTED");
        if (SelectedColumns.Count <= 2) return Fail("MIN_COLUMNS_REACHED");
        UpdateSelectedColumns(SelectedColumns.Where(c => c != col).ToArray()); AvailableColumnItem = col; SyncSelections(); return Ok();
    }

    public bool MoveColumnUp(string? columnId = null) => MoveCol(columnId, -1);
    public bool MoveColumnDown(string? columnId = null) => MoveCol(columnId, +1);
    private bool MoveCol(string? columnId, int delta) { if (CheckWriteGates() is { } g) return Fail(g); string? col = columnId ?? SelectedColumnItem; var cols = SelectedColumns.ToArray(); int idx = Array.IndexOf(cols, col); if (idx < 0) return Fail("COLUMN_NOT_SELECTED"); if (idx == 0 || idx + delta == 0) return Fail("INDEX_COLUMN_PINNED_FIRST"); int dst = idx + delta; if (dst < 1 || dst >= cols.Length) return Fail("COLUMN_ORDER_OUT_OF_BOUNDS"); (cols[idx], cols[dst]) = (cols[dst], cols[idx]); UpdateSelectedColumns(cols); SelectedColumnItem = col; return Ok(); }
    public bool TryImportExternalPayload(ExternalUiConfigPayload? payload) { if (CheckWriteGates() is { } g) return Fail(g); bool wasDirty = IsDirty; int qBefore = Shell.ConfigStore.QuarantinedCount; if (!Shell.ConfigStore.TryLoadExternalPayload(Shell.CurrentProfileCode, payload, out _, allowCommit: !wasDirty)) return Fail(wasDirty && Shell.ConfigStore.QuarantinedCount == qBefore ? "DIRTY_BUFFER_PROTECTED" : Shell.ConfigStore.LastQuarantineReason ?? "QUARANTINED_INVALID_PAYLOAD"); SharedBuffer.ReloadFrom(Shell.ConfigStore, Shell.CurrentProfileCode); SyncSelections(); return Ok(); }
    public bool RestoreFactoryLayout(bool confirmDiscardDirty = false) { if (CheckWriteGates() is { } g) return Fail(g); if (IsDirty && !confirmDiscardDirty) return Fail("DIRTY_BUFFER_PROTECTED"); ActiveTicket = null; Shell.ConfigStore.RestoreFactoryDefaults(Shell.CurrentProfileCode); SharedBuffer.ReloadFrom(Shell.ConfigStore, Shell.CurrentProfileCode); SyncSelections(); return Ok(); }

    public string GetContextGroupStatus(string groupId) => groupId == "NUMERICAL" ? "EDITABLE_NUMERICAL" : ContextGroups.Contains(groupId, StringComparer.Ordinal) ? "READONLY_DEFERRED" : "UNKNOWN_CONTEXT";
    public bool SelectContextGroup(string groupId) => groupId == "NUMERICAL" ? Ok() : Gate("READONLY_DEFERRED");
    public bool SelectShortcutSet(string setId, string contextGroup = "NUMERICAL") { if (contextGroup != "NUMERICAL") return Gate("READONLY_DEFERRED"); if (SharedBuffer.Sets.All(s => s.SetId != setId)) return Fail("SHORTCUT_SET_NOT_FOUND"); SharedBuffer.SelectedSetId = setId; SharedBuffer.Generation++; SyncSelections(); return Ok(); }
    public void SelectSelectedShortcut(string? sc) { if (sc is not null && SelectedShortcuts.Contains(sc, StringComparer.Ordinal)) SelectedShortcutItem = sc; }
    public void SelectAvailableShortcut(string? sc) { if (sc is not null && AvailableShortcuts.Contains(sc, StringComparer.Ordinal)) AvailableShortcutItem = sc; }

    public bool AddShortcutSet(string? rawName = null)
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        if (SharedBuffer.Sets.Count >= 3) return Fail("MAX_SHORTCUT_SETS_REACHED");
        if (!ListAndShortcutConfigStore.TryNormalizeConfigName(rawName ?? NameInput, out string name) || SharedBuffer.Sets.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))) return Fail("INVALID_OR_DUPLICATE_SET_NAME");
        var added = new ShortcutSetConfig(Shell.ConfigStore.AllocateShortcutSetId(ProfileCode), name, ProfileCode, SelectedShortcuts.ToArray(), false);
        SharedBuffer.Sets.Add(added); SharedBuffer.SelectedSetId = added.SetId; SharedBuffer.Generation++; NameInput = string.Empty; SyncSelections(); return Ok();
    }

    public bool RenameShortcutSet(string? rawName = null) { if (CheckWriteGates() is { } g) return Fail(g); if (!ListAndShortcutConfigStore.TryNormalizeConfigName(rawName ?? NameInput, out string name) || SharedBuffer.Sets.Any(s => s.SetId != SelectedSetId && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))) return Fail("INVALID_OR_DUPLICATE_SET_NAME"); int idx = SharedBuffer.Sets.FindIndex(s => s.SetId == SelectedSetId); SharedBuffer.Sets[idx] = SharedBuffer.Sets[idx] with { Name = name }; SharedBuffer.Generation++; NameInput = string.Empty; return Ok(); }
    public bool OverwriteShortcutSet(string? targetSetId = null) { if (CheckWriteGates() is { } g) return Fail(g); string tid = targetSetId ?? (ListAndShortcutConfigStore.TryNormalizeConfigName(NameInput, out string tn) && SharedBuffer.Sets.FirstOrDefault(s => string.Equals(s.Name, tn, StringComparison.OrdinalIgnoreCase)) is { } hit ? hit.SetId : SelectedSetId); int idx = SharedBuffer.Sets.FindIndex(s => s.SetId == tid); if (idx < 0) return Fail("SHORTCUT_SET_NOT_FOUND"); SharedBuffer.Sets[idx] = SharedBuffer.Sets[idx] with { OptionalShortcuts = SelectedShortcuts.ToArray() }; SharedBuffer.Generation++; NameInput = string.Empty; return Ok(); }
    public bool SetDefaultShortcutSet(string? setId = null) { if (CheckWriteGates() is { } g) return Fail(g); string sid = setId ?? SelectedSetId; if (SharedBuffer.Sets.All(s => s.SetId != sid)) return Fail("SHORTCUT_SET_NOT_FOUND"); for (int i = 0; i < SharedBuffer.Sets.Count; i++) SharedBuffer.Sets[i] = SharedBuffer.Sets[i] with { IsDefault = SharedBuffer.Sets[i].SetId == sid }; SharedBuffer.Generation++; return Ok(); }
    public bool RequestRemoveShortcutSet() => CheckWriteGates() is { } g ? Fail(g) : SharedBuffer.Sets.Count <= 1 ? Fail("CANNOT_DELETE_LAST_SET") : OpenTicket("REMOVE_SET", SelectedSetId);
    public bool RequestResetShortcutSet() => CheckWriteGates() is { } g ? Fail(g) : OpenTicket("RESET_SET", SelectedSetId);

    public bool AddShortcutToSelected(string? shortcutId = null, string contextGroup = "NUMERICAL")
    {
        if (contextGroup != "NUMERICAL") return Gate("READONLY_DEFERRED");
        if (CheckWriteGates() is { } g) return Fail(g);
        string? sc = shortcutId ?? AvailableShortcutItem;
        if (sc is not null && ImmutableAnchors.Contains(sc, StringComparer.Ordinal)) return Fail("IMMUTABLE_ANCHOR_PROTECTED");
        if (string.IsNullOrWhiteSpace(sc) || !ListAndShortcutConfigStore.AllowedShortcutCatalog.Contains(sc, StringComparer.Ordinal)) return Fail("INVALID_OR_ANCHOR_SHORTCUT");
        if (SelectedShortcuts.Contains(sc, StringComparer.Ordinal)) return Fail("DUPLICATE_SHORTCUT");
        if (SelectedShortcuts.Count >= 6) return Fail("SHORTCUT_LIMIT_EXCEEDED");
        UpdateSelectedShortcuts([.. SelectedShortcuts, sc]); SelectedShortcutItem = sc; SyncSelections(); return Ok();
    }

    public bool RemoveShortcutFromSelected(string? shortcutId = null)
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        string? sc = shortcutId ?? SelectedShortcutItem;
        if (sc is not null && ImmutableAnchors.Contains(sc, StringComparer.Ordinal)) return Fail("IMMUTABLE_ANCHOR_PROTECTED");
        if (string.IsNullOrWhiteSpace(sc) || !SelectedShortcuts.Contains(sc, StringComparer.Ordinal)) return Fail("SHORTCUT_NOT_SELECTED");
        UpdateSelectedShortcuts(SelectedShortcuts.Where(x => x != sc).ToArray()); AvailableShortcutItem = sc; SyncSelections(); return Ok();
    }

    public bool MoveShortcutUp(string? shortcutId = null) => MoveSc(shortcutId, -1);
    public bool MoveShortcutDown(string? shortcutId = null) => MoveSc(shortcutId, +1);
    private bool MoveSc(string? shortcutId, int delta) { if (CheckWriteGates() is { } g) return Fail(g); string? sc = shortcutId ?? SelectedShortcutItem; if (sc is not null && ImmutableAnchors.Contains(sc, StringComparer.Ordinal)) return Fail("IMMUTABLE_ANCHOR_PROTECTED"); var arr = SelectedShortcuts.ToArray(); int idx = Array.IndexOf(arr, sc); if (idx < 0) return Fail("SHORTCUT_NOT_SELECTED"); int dst = idx + delta; if (dst < 0 || dst >= arr.Length) return Fail("SHORTCUT_ORDER_OUT_OF_BOUNDS"); (arr[idx], arr[dst]) = (arr[dst], arr[idx]); UpdateSelectedShortcuts(arr); SelectedShortcutItem = sc; return Ok(); }

    public bool TapPreviewStripItem(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return false;
        if (itemId is "Index" or "Start" or "Stop") { LastPreviewReceipt = $"ANCHOR_LOCKED_NO_DISPATCH:{itemId}"; Shell.RaiseShellChanged(); return false; }
        if (itemId == "List") { LastPreviewReceipt = "COMMITTED_ANCHOR_RECEIPT:List->PB03"; Shell.RaiseShellChanged(); return true; }
        var committed = Shell.ConfigStore.GetShortcutSets(ProfileCode).FirstOrDefault(s => s.SetId == SelectedSetId);
        if (IsDirty || committed is null || !committed.OptionalShortcuts.Contains(itemId, StringComparer.Ordinal)) { LastPreviewReceipt = $"PREVIEW_UNCOMMITTED_BUFFER:{itemId}"; Shell.RaiseShellChanged(); return false; }
        LastPreviewReceipt = $"COMMITTED_PREVIEW_RECEIPT:{SelectedSetId}:{itemId}"; Shell.RaiseShellChanged(); return true;
    }

    public bool ConfirmTicket()
    {
        if (ActiveTicket is not { } t) return Fail("NO_CONFIRM_TICKET");
        if (CheckWriteGates() is { } g) return Fail(g);
        bool match = t.Kind == "FACTORY_RESTORE" ? t.TargetId == Shell.CurrentProfileCode : t.Kind is "REMOVE_VIEW" or "RESET_VIEW" ? SelectedViewId == t.TargetId && SharedBuffer.Views.Any(v => v.ViewId == t.TargetId) : SelectedSetId == t.TargetId && SharedBuffer.Sets.Any(s => s.SetId == t.TargetId);
        if (!match || t.ProfileCode != Shell.CurrentProfileCode || t.ExpectedConfigRevision != Shell.ConfigStore.ConfigRevision || t.BufferGeneration != SharedBuffer.Generation) { ActiveTicket = null; return Fail("CONFIRM_TICKET_STALE"); }
        switch (t.Kind)
        {
            case "REMOVE_VIEW": if (SharedBuffer.Views.Count <= 1) { ActiveTicket = null; return Fail("CANNOT_DELETE_LAST_VIEW"); } SharedBuffer.Views.RemoveAll(v => v.ViewId == t.TargetId); if (SharedBuffer.Views.All(v => !v.IsDefault)) SharedBuffer.Views[0] = SharedBuffer.Views[0] with { IsDefault = true }; SharedBuffer.SelectedViewId = SharedBuffer.Views[0].ViewId; break;
            case "RESET_VIEW": UpdateSelectedColumns(ListAndShortcutConfigStore.GetTemplateColumns(ProfileCode, t.TargetId).ToArray()); break;
            case "REMOVE_SET": if (SharedBuffer.Sets.Count <= 1) { ActiveTicket = null; return Fail("CANNOT_DELETE_LAST_SET"); } SharedBuffer.Sets.RemoveAll(s => s.SetId == t.TargetId); if (SharedBuffer.Sets.All(s => !s.IsDefault)) SharedBuffer.Sets[0] = SharedBuffer.Sets[0] with { IsDefault = true }; SharedBuffer.SelectedSetId = SharedBuffer.Sets[0].SetId; break;
            case "RESET_SET": UpdateSelectedShortcuts(ListAndShortcutConfigStore.GetTemplateShortcuts(ProfileCode, t.TargetId).ToArray()); break;
            case "FACTORY_RESTORE": Shell.ConfigStore.RestoreFactoryDefaults(Shell.CurrentProfileCode); SharedBuffer.ReloadFrom(Shell.ConfigStore, Shell.CurrentProfileCode); break;
        }
        ActiveTicket = null; SharedBuffer.Generation++; SyncSelections(); return Ok();
    }

    private void UpdateSelectedColumns(string[] cols) { int idx = SharedBuffer.Views.FindIndex(v => v.ViewId == SelectedViewId); SharedBuffer.Views[idx] = SharedBuffer.Views[idx] with { Columns = cols }; SharedBuffer.Generation++; }
    private void UpdateSelectedShortcuts(string[] scs) { int idx = SharedBuffer.Sets.FindIndex(s => s.SetId == SelectedSetId); SharedBuffer.Sets[idx] = SharedBuffer.Sets[idx] with { OptionalShortcuts = scs }; SharedBuffer.Generation++; }
    private void SyncSelections() { if (SelectedColumnItem is null || !SelectedColumns.Contains(SelectedColumnItem, StringComparer.Ordinal)) SelectedColumnItem = SelectedColumns.FirstOrDefault(); if (AvailableColumnItem is null || !AvailableColumns.Contains(AvailableColumnItem, StringComparer.Ordinal)) AvailableColumnItem = AvailableColumns.FirstOrDefault(); if (SelectedShortcutItem is null || !SelectedShortcuts.Contains(SelectedShortcutItem, StringComparer.Ordinal)) SelectedShortcutItem = SelectedShortcuts.FirstOrDefault(); if (AvailableShortcutItem is null || !AvailableShortcuts.Contains(AvailableShortcutItem, StringComparer.Ordinal)) AvailableShortcutItem = AvailableShortcuts.FirstOrDefault(); }
    private bool OpenTicket(string kind, string id) { ActiveTicket = new($"cust-{++SharedBuffer.TxSeq:D4}", kind, id, SharedBuffer.ExpectedConfigRevision, SharedBuffer.Generation, ProfileCode); return Ok(); }
    private bool GuardOrNavigate(string intent) { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return false; if (ActiveTicket is not null) return Fail("CONFIRM_TICKET_OPEN"); if (IsDirty) { _pendingNavIntent = intent; LastGateNoticeCode = "DIRTY_BUFFER_GUARD"; Shell.RaiseShellChanged(); return false; } return ExecuteNavIntent(intent); }
    private bool ExecuteNavIntent(string intent) => intent switch { "PREV" => Shell.NavigateTo("PB11-P4", pushReturnTicket: false), "MENU" => Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("NAV-MENU", new NavMenuViewModel(Shell, "MORE"), pushReturnTicket: false), "STATUS" => Shell.NavigateTo("PB10", pushReturnTicket: true), _ => false };
    private string? CheckWriteGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : Shell.CurrentRole is not (UserRole.Operator or UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Gate(string code) { LastGateNoticeCode = code; Shell.RaiseShellChanged(); return false; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}
