using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record ServiceLogQueryWire(IReadOnlyList<ServiceLogEntryDto> Items, int TotalMatched, int PageIndex, int PageSize, bool IsFull, long DroppedCount);
public sealed record ServiceLogExportWire(string Schema, bool Redacted, string MachineId, string ProfileCode, long StoreRevision, IReadOnlyList<ServiceLogEntryDto> Items);

public sealed class ServiceLogsViewModel : IDisposable
{
    public const int DefaultPageSize = 6;
    public const string ExportAliasUri = "DEMO://exports/service-logs.json";
    private static readonly JsonSerializerOptions WireJson = new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };
    private IReadOnlyList<ServiceLogEntryDto>? _pinnedAll;
    private string _pinnedMachine, _pinnedProfile, _searchText = string.Empty, _severityFilter = string.Empty, _sourceFilter = string.Empty, _fromUtc = string.Empty, _toUtc = string.Empty, _pb12Ref = string.Empty;
    private string? _pinnedBoot;
    private UserRole _pinnedRole;
    private long _abandonedReadGen, _loadedSnapshotRevision, _pinnedDroppedCount;
    private bool _pinnedIsFull, _disposed;

    public ServiceLogsViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _pinnedMachine = Shell.LatestSnapshot?.MachineId ?? Shell.IpcClient.MachineId ?? "DEMO";
        _pinnedProfile = Shell.CurrentProfileCode; _pinnedBoot = Shell.LatestSnapshot?.CurrentBootId; _pinnedRole = Shell.CurrentRole;
        SnapshotQuality = IsRestricted ? "RESTRICTED" : "UNREAD";
        Shell.PropertyChanged += OnShellChanged;
    }

    public KioskShellViewModel Shell { get; }
    public bool IsRestricted => Shell.CurrentRole != UserRole.Service;
    public long ReadGeneration { get; private set; }
    public long AuthEpoch { get; private set; } = 1;
    public string SnapshotQuality { get; private set; }
    public IReadOnlyList<ServiceLogEntryDto> VisibleItems { get; private set; } = [];
    public int TotalMatched { get; private set; }
    public int ExcludedUnknownUtcCount { get; private set; }
    public bool HasActiveUtcFilter => !string.IsNullOrEmpty(_fromUtc) || !string.IsNullOrEmpty(_toUtc);
    public int PageIndex { get; private set; }
    public int TotalPages => TotalMatched <= 0 ? 1 : (TotalMatched + DefaultPageSize - 1) / DefaultPageSize;
    public bool IsBufferFull => _pinnedIsFull;
    public long DroppedCount => _pinnedDroppedCount;
    public bool HasNewerCollectorActivity => !IsRestricted && _pinnedAll is not null && _loadedSnapshotRevision > 0 && (Shell.LatestSnapshot?.SnapshotRevision ?? 0) > _loadedSnapshotRevision;
    public string SearchText { get => _searchText; set => SetFilter(ref _searchText, value); }
    public string SeverityFilter { get => _severityFilter; set => SetFilter(ref _severityFilter, value); }
    public string SourceFilter { get => _sourceFilter; set => SetFilter(ref _sourceFilter, value); }
    public string FromUtcInput { get => _fromUtc; set => SetFilter(ref _fromUtc, value); }
    public string ToUtcInput { get => _toUtc; set => SetFilter(ref _toUtc, value); }
    public string Pb12RefInput { get => _pb12Ref; set { _pb12Ref = value ?? string.Empty; Shell.RaiseShellChanged(); } }
    public long? SelectedSequenceId { get; private set; }
    public ServiceLogEntryDto? SelectedRecord => SelectedSequenceId is long id ? VisibleItems.FirstOrDefault(x => x.SequenceId == id) : null;
    public bool IsPendingRead { get; private set; }
    public bool IsCommitting { get; private set; }
    public bool IsDetailOpen { get; private set; }
    public bool IsPb12ProxyOpen { get; private set; }
    public string Pb12ProxyStatus { get; private set; } = "NONE";
    public string? Pb12ProxyRefId { get; private set; }
    public ActiveMessageDto? Pb12ProxyRecord { get; private set; }
    public bool IsDeletePreviewOpen { get; private set; }
    public ServiceLogEntryDto? DeleteTargetRecord { get; private set; }
    public string DeleteConfirmationInput { get; set; } = string.Empty;
    public string DeletePreviewSummary => DeleteTargetRecord is not { } r ? string.Empty : $"{FormatRecordId(r)} | {_pinnedMachine} | {Shell.CurrentProfileCode} | r{_loadedSnapshotRevision}";
    public bool IsRotatePreviewOpen { get; private set; }
    public int RotateKeepCount { get; set; } = 5;
    public string RotatePreviewSummary => $"KeepLatestUnprotected:{RotateKeepCount} | {_pinnedMachine} | {Shell.CurrentProfileCode} | r{_loadedSnapshotRevision}";
    public int? LastPurgedCount { get; private set; }
    public string? ExportedJsonPreview { get; private set; }
    public string? ExportAlias { get; private set; }
    public string UiPhase { get; private set; } = "IDLE";
    public string? LastErrorCode { get; private set; }
    public bool CanPrevPage => !IsRestricted && _pinnedAll is not null && PageIndex > 0 && !IsPendingRead && !IsCommitting;
    public bool CanNextPage => !IsRestricted && _pinnedAll is not null && (PageIndex + 1) * DefaultPageSize < TotalMatched && !IsPendingRead && !IsCommitting;
    public bool HasActiveModalOrBusy => IsDetailOpen || IsPb12ProxyOpen || IsDeletePreviewOpen || IsRotatePreviewOpen || ExportedJsonPreview is not null || IsCommitting;
    public string FormatRecordId(ServiceLogEntryDto r) => $"DEMO:{r.Source}:{Shell.LatestSnapshot?.CurrentBootId ?? "boot"}:{r.SequenceId}";
    public static string FormatRecordedUtc(ServiceLogEntryDto r) => r.RecordedUtc == "UNKNOWN" ? "— (UNKNOWN)" : r.RecordedUtc;
    public static string GetClockQuality(ServiceLogEntryDto r) => r.RecordedUtc == "UNKNOWN" ? "UNKNOWN" : "UNVERIFIED";

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (UiPhase == "UNKNOWN" && !Shell.HasPendingUnknown) UiPhase = "IDLE";
        string mach = Shell.LatestSnapshot?.MachineId ?? _pinnedMachine, prof = Shell.CurrentProfileCode;
        string? boot = Shell.LatestSnapshot?.CurrentBootId ?? _pinnedBoot; var role = Shell.CurrentRole;
        if ((mach, prof, boot, role) == (_pinnedMachine, _pinnedProfile, _pinnedBoot, _pinnedRole)) return;
        _pinnedMachine = mach; _pinnedProfile = prof; _pinnedBoot = boot; _pinnedRole = role; AuthEpoch++; WipeViewerState();
    }

    private void WipeViewerState()
    {
        if (IsPendingRead) { _abandonedReadGen = ReadGeneration; IsPendingRead = false; }
        _pinnedAll = null; _pinnedIsFull = false; _pinnedDroppedCount = 0; VisibleItems = []; TotalMatched = 0; ExcludedUnknownUtcCount = 0; _loadedSnapshotRevision = 0;
        SnapshotQuality = IsRestricted ? "RESTRICTED" : "UNREAD";
        SelectedSequenceId = null; _searchText = _severityFilter = _sourceFilter = _fromUtc = _toUtc = _pb12Ref = string.Empty; PageIndex = 0;
        IsDetailOpen = false; IsPb12ProxyOpen = false; Pb12ProxyStatus = "NONE"; Pb12ProxyRefId = null; Pb12ProxyRecord = null;
        if (!IsCommitting) { IsDeletePreviewOpen = false; DeleteTargetRecord = null; DeleteConfirmationInput = string.Empty; IsRotatePreviewOpen = false; UiPhase = "IDLE"; }
        ExportedJsonPreview = null; ExportAlias = null;
    }

    private void SetFilter(ref string field, string? val)
    {
        string v = val ?? string.Empty; if (field == v) return; field = v; PageIndex = 0;
        if (IsPendingRead) { _abandonedReadGen = ReadGeneration; IsPendingRead = false; }
        if (!IsCommitting) { IsDeletePreviewOpen = false; DeleteTargetRecord = null; DeleteConfirmationInput = string.Empty; IsRotatePreviewOpen = false; }
        if (_pinnedAll is not null && !IsRestricted) RecomputeFilteredView();
        Shell.RaiseShellChanged();
    }

    public Task<bool> RefreshAsync(CancellationToken ct = default) => RefreshCoreAsync(clampPageToLast: false, ct);

    private async Task<bool> RefreshCoreAsync(bool clampPageToLast, CancellationToken ct)
    {
        if (CheckGate(mutating: false, forDelete: false) is { } g) { if (g == IpcProtocolV1.CoreDisconnectedCode) SnapshotQuality = _pinnedAll is null ? "UNAVAILABLE" : "STALE_READ_ERROR"; return Fail(g); }
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        long gen = ++ReadGeneration;
        try
        {
            long ep = AuthEpoch; string mach = _pinnedMachine, prof = Shell.CurrentProfileCode; string? boot = _pinnedBoot;
            IsPendingRead = true; Shell.RaiseShellChanged();
            if (!TryValidateUtcFilter(_fromUtc, _toUtc, out _, out _))
            {
                var badRes = await Shell.IpcClient.SendCommandAsync("ServiceLogsQuery", JsonSerializer.Serialize(new { pageIndex = 0, pageSize = DefaultPageSize, fromUtc = NullEmpty(_fromUtc), toUtc = NullEmpty(_toUtc) }, ContractJson.DefaultOptions), ct: ct);
                if (_disposed || _abandonedReadGen >= gen || IsRestricted || (mach, prof, boot, ep) != (_pinnedMachine, Shell.CurrentProfileCode, _pinnedBoot, AuthEpoch)) return false;
                SnapshotQuality = _pinnedAll is null ? "UNAVAILABLE" : "STALE_INVALID_FILTER";
                return Fail(FirstErr(badRes, "INVALID_UTC_RANGE"));
            }
            var acc = new List<ServiceLogEntryDto>(); var seen = new HashSet<long>(); bool isFull = false; long dropped = 0;
            for (int p = 0; p < 4; p++)
            {
                var res = await Shell.IpcClient.SendCommandAsync("ServiceLogsQuery", JsonSerializer.Serialize(new { pageIndex = p, pageSize = 64 }, ContractJson.DefaultOptions), ct: ct);
                if (_disposed || _abandonedReadGen >= gen || IsRestricted || (mach, prof, boot, ep) != (_pinnedMachine, Shell.CurrentProfileCode, _pinnedBoot, AuthEpoch)) return false;
                if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<ServiceLogQueryWire>(res) is not { } w)
                {
                    SnapshotQuality = _pinnedAll is null ? "READ_ERROR" : "STALE_READ_ERROR";
                    return Fail(FirstErr(res, "LOGS_QUERY_FAILED"));
                }
                isFull = w.IsFull; dropped = w.DroppedCount;
                foreach (var item in w.Items) if (seen.Add(item.SequenceId) && acc.Count < 256) acc.Add(item);
                if (w.Items.Count < 64 || acc.Count >= w.TotalMatched || acc.Count >= 256) break;
            }
            _pinnedAll = acc.OrderByDescending(x => x.SequenceId).ToArray(); _pinnedIsFull = isFull; _pinnedDroppedCount = dropped;
            _loadedSnapshotRevision = Shell.LatestSnapshot?.SnapshotRevision ?? 0;
            RecomputeFilteredView(clampPageToLast);
            return Ok();
        }
        finally { if (ReadGeneration == gen) IsPendingRead = false; Shell.EndIpcBusy(); }
    }

    private void RecomputeFilteredView(bool clampPageToLast = false)
    {
        if (_pinnedAll is null) return;
        if (!TryValidateUtcFilter(_fromUtc, _toUtc, out var fDt, out var tDt)) { LastErrorCode = "INVALID_UTC_RANGE"; SnapshotQuality = "STALE_INVALID_FILTER"; return; }
        string? sf = string.IsNullOrWhiteSpace(_severityFilter) || string.Equals(_severityFilter, "ALL", StringComparison.OrdinalIgnoreCase) ? null : _severityFilter.Trim();
        var matched = new List<ServiceLogEntryDto>(_pinnedAll.Count); int unkExcl = 0;
        foreach (var e in _pinnedAll)
        {
            if (sf is not null && !string.Equals(e.Severity, sf, StringComparison.OrdinalIgnoreCase)) continue;
            if (!MatchesTextAndSource(e)) continue;
            if (fDt.HasValue || tDt.HasValue)
            {
                if (e.RecordedUtc == "UNKNOWN" || !TryParseExplicitUtc(e.RecordedUtc, out var rDt)) { unkExcl++; continue; }
                if ((fDt.HasValue && rDt < fDt.Value) || (tDt.HasValue && rDt > tDt.Value)) continue;
            }
            matched.Add(e);
        }
        ExcludedUnknownUtcCount = unkExcl; TotalMatched = matched.Count;
        if (PageIndex < 0) PageIndex = 0;
        if ((clampPageToLast || PageIndex > 0) && PageIndex * DefaultPageSize >= TotalMatched) PageIndex = TotalMatched == 0 ? 0 : (TotalMatched - 1) / DefaultPageSize;
        VisibleItems = matched.Skip(PageIndex * DefaultPageSize).Take(DefaultPageSize).ToArray();
        SnapshotQuality = _pinnedIsFull ? "FULL_LOSS_WARNING" : "CURRENT_DEMO";
        if (LastErrorCode == "INVALID_UTC_RANGE") LastErrorCode = null;
        EnsureSelectionVisible();
    }

    public Task<bool> NextPageAsync(CancellationToken ct = default) { if (!CanNextPage) return Task.FromResult(false); PageIndex++; RecomputeFilteredView(); Shell.RaiseShellChanged(); return Task.FromResult(true); }
    public Task<bool> PrevPageAsync(CancellationToken ct = default) { if (!CanPrevPage) return Task.FromResult(false); PageIndex--; RecomputeFilteredView(); Shell.RaiseShellChanged(); return Task.FromResult(true); }

    public bool SelectRecord(long? seqId)
    {
        if (IsRestricted) return Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (seqId is long id && VisibleItems.All(x => x.SequenceId != id)) return Fail("LOG_ENTRY_NOT_VISIBLE");
        SelectedSequenceId = seqId; if (DeleteTargetRecord is not null && DeleteTargetRecord.SequenceId != seqId) CancelDeletePreview();
        return Ok();
    }

    public bool OpenDetail() { if (IsRestricted) return Fail(IpcProtocolV1.AuthRoleForbiddenCode); if (SelectedRecord is null) return Fail("NO_LOG_SELECTED"); IsDetailOpen = true; return Ok(); }
    public void CloseDetail() { IsDetailOpen = false; Shell.RaiseShellChanged(); }

    public bool OpenPb12ContextProxy(string? exactMessageId = null)
    {
        if (IsRestricted) return Fail(IpcProtocolV1.AuthRoleForbiddenCode);
        string? refId = string.IsNullOrWhiteSpace(exactMessageId) ? (string.IsNullOrWhiteSpace(_pb12Ref) ? null : _pb12Ref.Trim()) : exactMessageId.Trim();
        Pb12ProxyRefId = refId;
        Pb12ProxyRecord = refId is null ? null : Shell.LatestSnapshot?.Messages.FirstOrDefault(m => string.Equals(m.MessageId, refId, StringComparison.Ordinal));
        Pb12ProxyStatus = refId is null ? "NONE" : Pb12ProxyRecord is not null ? "RESOLVED_READONLY" : "UNRESOLVED";
        IsPb12ProxyOpen = true; return Ok();
    }
    public void ClosePb12ContextProxy() { IsPb12ProxyOpen = false; Shell.RaiseShellChanged(); }

    public bool BeginDeleteSelected() { if (CheckGate(mutating: true, forDelete: true) is { } g) return Fail(g); if (SelectedRecord is not { } r) return Fail("NO_LOG_SELECTED"); DeleteTargetRecord = r; DeleteConfirmationInput = string.Empty; IsRotatePreviewOpen = false; IsDeletePreviewOpen = true; return Ok(); }
    public void CancelDeletePreview() { if (!IsCommitting) { IsDeletePreviewOpen = false; DeleteTargetRecord = null; DeleteConfirmationInput = string.Empty; LastErrorCode = null; Shell.RaiseShellChanged(); } }

    public async Task<bool> ConfirmDeleteSelectedAsync(CancellationToken ct = default)
    {
        if (!IsDeletePreviewOpen || DeleteTargetRecord is not { } target) return Fail("NO_DELETE_PREVIEW");
        if (CheckGate(mutating: true, forDelete: true) is { } g) return Fail(g);
        if (!string.Equals(DeleteConfirmationInput, "DELETE", StringComparison.Ordinal)) return Fail("CONFIRMATION_MISMATCH");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        bool committed = false;
        try
        {
            IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
            var res = await Shell.IpcClient.SendCommandAsync("ServiceLogsDelete", JsonSerializer.Serialize(new { sequenceId = target.SequenceId, confirmationText = "DELETE" }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; IsDeletePreviewOpen = false; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed) { UiPhase = "ERROR"; return Fail(FirstErr(res, "LOG_DELETE_REJECTED")); }
            IsDeletePreviewOpen = false; DeleteTargetRecord = null; DeleteConfirmationInput = string.Empty;
            SnapshotQuality = IsRestricted ? "RESTRICTED" : "STALE_AFTER_MUTATION"; UiPhase = "COMPLETED"; committed = true;
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; if (IsRestricted) { SnapshotQuality = "RESTRICTED"; IsDeletePreviewOpen = false; DeleteTargetRecord = null; DeleteConfirmationInput = string.Empty; IsRotatePreviewOpen = false; } Shell.EndIpcBusy(); }
        LastErrorCode = null;
        if (!IsRestricted) _ = await RefreshCoreAsync(clampPageToLast: true, ct); else Shell.RaiseShellChanged();
        return committed;
    }

    public bool BeginRotatePreview(int keepLatestUnprotectedCount = 5) { if (CheckGate(mutating: true, forDelete: false) is { } g) return Fail(g); RotateKeepCount = keepLatestUnprotectedCount; IsDeletePreviewOpen = false; IsRotatePreviewOpen = true; return Ok(); }
    public void CancelRotatePreview() { if (!IsCommitting) { IsRotatePreviewOpen = false; LastErrorCode = null; Shell.RaiseShellChanged(); } }

    public async Task<bool> ConfirmRotateAsync(CancellationToken ct = default)
    {
        if (!IsRotatePreviewOpen) return Fail("NO_ROTATE_PREVIEW");
        if (CheckGate(mutating: true, forDelete: false) is { } g) return Fail(g);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        bool committed = false;
        try
        {
            IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
            var res = await Shell.IpcClient.SendCommandAsync("ServiceLogsRotate", JsonSerializer.Serialize(new { keepLatestUnprotectedCount = RotateKeepCount }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; IsRotatePreviewOpen = false; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed) { UiPhase = "ERROR"; return Fail(FirstErr(res, "LOG_ROTATE_REJECTED")); }
            string? d = res.ValidationErrors.FirstOrDefault(x => x.StartsWith("DATA:", StringComparison.Ordinal));
            LastPurgedCount = d is not null && int.TryParse(d.AsSpan(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;
            IsRotatePreviewOpen = false; SnapshotQuality = IsRestricted ? "RESTRICTED" : "STALE_AFTER_MUTATION"; UiPhase = "COMPLETED"; committed = true;
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; if (IsRestricted) { SnapshotQuality = "RESTRICTED"; IsDeletePreviewOpen = false; DeleteTargetRecord = null; DeleteConfirmationInput = string.Empty; IsRotatePreviewOpen = false; } Shell.EndIpcBusy(); }
        LastErrorCode = null;
        if (!IsRestricted) _ = await RefreshCoreAsync(clampPageToLast: true, ct); else Shell.RaiseShellChanged();
        return committed;
    }

    public async Task<bool> ExportFilteredAsync(CancellationToken ct = default)
    {
        if (CheckGate(mutating: false, forDelete: false) is { } g) return Fail(g);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        long gen = ++ReadGeneration;
        try
        {
            long ep = AuthEpoch; var pinSet = _pinnedAll?.Select(x => x.SequenceId).ToHashSet(); IsPendingRead = true; Shell.RaiseShellChanged();
            var res = await Shell.IpcClient.SendCommandAsync("ServiceLogsExport", JsonSerializer.Serialize(new { searchText = NullEmpty(_searchText), severityFilter = NullEmpty(_severityFilter), fromUtc = NullEmpty(_fromUtc), toUtc = NullEmpty(_toUtc) }, ContractJson.DefaultOptions), ct: ct);
            if (_disposed || _abandonedReadGen >= gen || IsRestricted || ep != AuthEpoch) return false;
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<ServiceLogExportWire>(res) is not { } exp) return Fail(FirstErr(res, "LOG_EXPORT_FAILED"));
            var items = exp.Items.Where(x => (pinSet is null || pinSet.Contains(x.SequenceId)) && MatchesTextAndSource(x)).ToArray();
            ExportedJsonPreview = JsonSerializer.Serialize(exp with { Items = items }, ContractJson.DefaultOptions); ExportAlias = ExportAliasUri; return Ok();
        }
        finally { if (ReadGeneration == gen) IsPendingRead = false; Shell.EndIpcBusy(); }
    }

    public void CloseExportPreview() { ExportedJsonPreview = null; ExportAlias = null; Shell.RaiseShellChanged(); }
    public bool HandleEscape() { if (IsPb12ProxyOpen) { ClosePb12ContextProxy(); return true; } if (IsDetailOpen) { CloseDetail(); return true; } if (IsDeletePreviewOpen && !IsCommitting) { CancelDeletePreview(); return true; } if (IsRotatePreviewOpen && !IsCommitting) { CancelRotatePreview(); return true; } if (ExportedJsonPreview is not null) { CloseExportPreview(); return true; } return !IsCommitting && NavigateBack(); }
    public bool NavigateBack() { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || IsCommitting) return Fail("MODAL_OPEN"); if (IsPendingRead) { _abandonedReadGen = ReadGeneration; IsPendingRead = false; } IsDetailOpen = false; IsPb12ProxyOpen = false; IsDeletePreviewOpen = false; DeleteTargetRecord = null; IsRotatePreviewOpen = false; return Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("PB01", pushReturnTicket: false); }

    private bool MatchesTextAndSource(ServiceLogEntryDto e)
    {
        if (!string.IsNullOrWhiteSpace(_sourceFilter) && !e.Source.Contains(_sourceFilter.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrWhiteSpace(_searchText)) return true;
        string q = _searchText.Trim();
        return e.SequenceId.ToString(CultureInfo.InvariantCulture).Contains(q, StringComparison.OrdinalIgnoreCase) || FormatRecordId(e).Contains(q, StringComparison.OrdinalIgnoreCase) || e.Code.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Source.Contains(q, StringComparison.OrdinalIgnoreCase) || e.RedactedSummary.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void EnsureSelectionVisible() { if (SelectedSequenceId is long id && VisibleItems.All(x => x.SequenceId != id)) { SelectedSequenceId = null; IsDetailOpen = false; IsPb12ProxyOpen = false; if (!IsCommitting) { IsDeletePreviewOpen = false; DeleteTargetRecord = null; DeleteConfirmationInput = string.Empty; } } }
    private string? CheckGate(bool mutating, bool forDelete) => IsRestricted ? IpcProtocolV1.AuthRoleForbiddenCode : Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive ? "MODAL_OPEN" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : IsPendingRead || IsCommitting ? "IO_BUSY" : Shell.HasPendingUnknown ? "PENDING_UNKNOWN_OPERATION" : Shell.IsIpcBusy ? "IO_BUSY" : mutating && (_pinnedAll is null || SnapshotQuality is "STALE_INVALID_FILTER" or "STALE_READ_ERROR" or "UNAVAILABLE" or "RESTRICTED" or "READ_ERROR") ? "LOGS_SNAPSHOT_NOT_READY" : forDelete && _pinnedIsFull ? "LOG_STORAGE_FULL" : null;
    private static bool TryParseExplicitUtc(string? s, out DateTimeOffset utc) { utc = default; if (string.IsNullOrWhiteSpace(s)) return false; string t = s.Trim(); int ti = t.IndexOf('T'); if (ti <= 0 || ti >= t.Length - 1) return false; var sp = t.AsSpan(ti + 1); return (t.EndsWith('Z') || t.EndsWith('z') || sp.IndexOf('+') >= 0 || sp.IndexOf('-') >= 0) && DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utc); }
    private static bool TryValidateUtcFilter(string fromRaw, string toRaw, out DateTimeOffset? fromDt, out DateTimeOffset? toDt) { fromDt = toDt = null; if (!string.IsNullOrEmpty(fromRaw)) { if (!TryParseExplicitUtc(fromRaw, out var f)) return false; fromDt = f; } if (!string.IsNullOrEmpty(toRaw)) { if (!TryParseExplicitUtc(toRaw, out var t)) return false; toDt = t; } return !fromDt.HasValue || !toDt.HasValue || fromDt.Value <= toDt.Value; }
    private static string? NullEmpty(string s) => string.IsNullOrEmpty(s) ? null : s;
    private static T? ParseData<T>(CommandResult r) where T : class { if (r.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal)) is not { } d) return null; try { return JsonSerializer.Deserialize<T>(d[5..], WireJson); } catch (JsonException) { return null; } }
    private static string FirstErr(CommandResult r, string fb) => r.ValidationErrors.FirstOrDefault(e => !e.StartsWith("DATA:", StringComparison.Ordinal)) ?? fb;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { if (!_disposed) { _disposed = true; Shell.PropertyChanged -= OnShellChanged; if (IsPendingRead) { _abandonedReadGen = ReadGeneration; IsPendingRead = false; } } }
}
