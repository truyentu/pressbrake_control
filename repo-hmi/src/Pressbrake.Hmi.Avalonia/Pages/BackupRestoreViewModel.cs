using System.ComponentModel;
using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record BackupMachineDefRow(string MachineId, string ProfileCode, string ControllerKind, string Unit, long ProfileRevision);
public sealed record BackupCalibRow(string DatasetId, long DatasetRevision);
public sealed record BackupPrefsRow(string LanguageCode, string OperatingMode, int DisplayClockOffsetMinutes);
public sealed record BackupConfigPayloadRow(BackupMachineDefRow MachineDefinition, BackupCalibRow Calibration, BackupPrefsRow Preferences);
public sealed record BackupStatusSnapshot(string RestoreStage, bool RestartRequired, string? LastBackupId, string? PreparedForBackupId, string? PreimageBackupId, string? ActiveRestoredBackupId, IReadOnlyList<BackupEntryDto> Entries);
public sealed record BackupDryRunPreview(string BackupId, string TargetSha256Hex, BackupConfigPayloadRow Before, BackupConfigPayloadRow After, IReadOnlyList<string> ChangedTokens);
public sealed record BackupRestoreTicket(string TicketId, string BackupId, string TargetSha256Hex, IReadOnlyList<string> ChangedTokens, string? PreimageBackupId, string? PreimageSha256Hex, string MachineId, string ProfileCode, long ProfileRevision, long SnapshotRevision, UserRole Role, string? BootId, string SessionEpoch);

public sealed class BackupRestoreViewModel : IDisposable
{
    public const string BoundaryBanner = "PB_CONFIG_BACKUP_FIXTURE/1 · DEMO CONFIG ONLY (NO PARTS/TOOLS, NO REAL CONTROLLER SCHEMA)";
    private static readonly JsonSerializerOptions WireJson = new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };
    private string _filterText = string.Empty, _lastProfile;
    private string? _lastBoot;
    private UserRole _lastRole;
    private long _ticketSeq, _abandonedReadGen;
    private bool _disposed;

    public BackupRestoreViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        PinnedMachineId = Shell.LatestSnapshot?.MachineId ?? Shell.IpcClient.MachineId ?? "DEMO";
        _lastProfile = Shell.CurrentProfileCode; _lastBoot = Shell.LatestSnapshot?.CurrentBootId; _lastRole = Shell.CurrentRole;
        Shell.PropertyChanged += OnShellChanged;
    }

    public KioskShellViewModel Shell { get; }
    public string BoundaryBannerText => BoundaryBanner;
    public string PinnedMachineId { get; private set; }
    public long ReadGeneration { get; private set; }
    public BackupStatusSnapshot? Status { get; private set; }
    public string RestoreStage => Status?.RestoreStage ?? "IDLE";
    public bool RestartRequired => Status?.RestartRequired ?? false;
    public string? LastBackupId => Status?.LastBackupId;
    public string? PreparedForBackupId => Status?.PreparedForBackupId;
    public string? PreimageBackupId => Status?.PreimageBackupId;
    public string? ActiveRestoredBackupId => Status?.ActiveRestoredBackupId;
    public string ConfigQualityBadge => RestartRequired || RestoreStage == "PENDING_RESTART" ? "PENDING_RESTART / UNVERIFIED" : RestoreStage == "VERIFY_REQUIRED" ? "VERIFY_REQUIRED / UNVERIFIED" : RestoreStage == "RECOVERY_REQUIRED" || UiPhase == "UNKNOWN" ? "RECOVERY_REQUIRED / UNVERIFIED" : RestoreStage == "VERIFIED_SIM" ? "VERIFIED_SIM (NOT_READY)" : RestoreStage == "PREPARED" ? "PREPARED (PREIMAGE_SAVED)" : "COMMITTED_SIM";
    public IReadOnlyList<BackupEntryDto> Entries => Status?.Entries ?? [];
    public IReadOnlyList<BackupEntryDto> VisibleEntries => string.IsNullOrWhiteSpace(_filterText) ? Entries : Entries.Where(e => MatchesFilter(e, _filterText.Trim())).ToArray();
    public string FilterText { get => _filterText; set { string v = value ?? string.Empty; if (_filterText == v) return; _filterText = v; EnsureSelectionVisible(); Shell.RaiseShellChanged(); } }
    public string? SelectedBackupId { get; private set; }
    public string BackupNameRaw { get; set; } = string.Empty;
    public string BackupCommentRaw { get; set; } = string.Empty;
    public string MachineIdConfirmRaw { get; set; } = string.Empty;
    public bool ScopeAckChecked { get; set; }
    public string DeleteNameConfirmRaw { get; set; } = string.Empty;
    public BackupDryRunPreview? DryRunPreview { get; private set; }
    public BackupRestoreTicket? ActiveTicket { get; private set; }
    public BackupEntryDto? LastCreatedEntry { get; private set; }
    public string UiPhase { get; private set; } = "IDLE";
    public bool IsPendingRead { get; private set; }
    public bool IsCommitting { get; private set; }
    public bool HasActiveStaging => DryRunPreview is not null || ActiveTicket is not null;
    public bool IsStagingOrCommitting => IsCommitting || HasActiveStaging;
    public bool IsDirty => BackupNameRaw.Length > 0 || BackupCommentRaw.Length > 0 || MachineIdConfirmRaw.Length > 0 || DeleteNameConfirmRaw.Length > 0 || ScopeAckChecked || HasActiveStaging;
    public bool IsBusyOrDirty => IsStagingOrCommitting || IsDirty;
    public bool CanCreate => !IsCommitting && !Shell.HasPendingUnknown && Shell.CurrentRole is UserRole.Setup or UserRole.Service;
    public bool CanServiceAction => !IsCommitting && !Shell.HasPendingUnknown && Shell.CurrentRole == UserRole.Service;
    public bool CanSavePreimage => CanServiceAction && DryRunPreview is not null && ActiveTicket is not null;
    public bool CanApplyRestore => CanServiceAction && ActiveTicket?.PreimageBackupId is not null && RestoreStage == "PREPARED";
    public string? LastErrorCode { get; private set; }

    public string GetDisplayName(BackupEntryDto e) => Shell.KnownBackupMeta.TryGetValue(e.BackupId, out var m) ? m.Name : e.ProtectedCopy ? "Preimage" : e.BackupId;
    public bool SelectBackup(string? backupId) { if (IsCommitting) return Fail("IO_BUSY"); if (backupId is not null && VisibleEntries.All(e => e.BackupId != backupId)) return Fail("BACKUP_NOT_FOUND"); SelectedBackupId = backupId; if (DryRunPreview is not null && DryRunPreview.BackupId != backupId) { DryRunPreview = null; ActiveTicket = null; if (UiPhase == "PREVIEWED") UiPhase = "IDLE"; } return Ok(); }
    public void CancelPreview() { if (!IsCommitting) { DryRunPreview = null; ActiveTicket = null; if (UiPhase is "PREVIEWED" or "PREPARED") UiPhase = "IDLE"; LastErrorCode = null; Shell.RaiseShellChanged(); } }
    public bool NavigateBack() { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || IsCommitting) return Fail("MODAL_OPEN"); if (IsPendingRead) { _abandonedReadGen = ReadGeneration; IsPendingRead = false; } return Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("PB01", pushReturnTicket: false); }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (Shell.LatestSnapshot?.MachineId is { } mach && mach != PinnedMachineId) PinnedMachineId = mach;
        string prof = Shell.CurrentProfileCode; string? boot = Shell.LatestSnapshot?.CurrentBootId; var role = Shell.CurrentRole;
        if (prof != _lastProfile || (boot is not null && boot != _lastBoot))
        {
            _lastProfile = prof; if (boot is not null) _lastBoot = boot;
            if (!IsCommitting) { DryRunPreview = null; ActiveTicket = null; if (UiPhase is "PREVIEWED" or "PREPARED") UiPhase = "IDLE"; }
        }
        if (role != _lastRole)
        {
            bool wasSvc = _lastRole == UserRole.Service; _lastRole = role;
            if (wasSvc && role != UserRole.Service && (HasActiveStaging || UiPhase is "PREVIEWED" or "PREPARED")) { DryRunPreview = null; ActiveTicket = null; if (!IsCommitting) UiPhase = "IDLE"; LastErrorCode = IpcProtocolV1.AuthRoleForbiddenCode; }
        }
    }

    public async Task<bool> RefreshAsync(CancellationToken ct = default)
    {
        if (UiPhase == "UNKNOWN" && !Shell.HasPendingUnknown) UiPhase = "IDLE";
        if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return Fail("MODAL_OPEN");
        if (Shell.IsCoreDisconnected) return Fail(IpcProtocolV1.CoreDisconnectedCode);
        if (IsPendingRead || IsCommitting || Shell.HasPendingUnknown || !Shell.TryBeginIpcBusy()) return Fail(Shell.HasPendingUnknown ? "PENDING_UNKNOWN_OPERATION" : "IO_BUSY");
        long gen = ++ReadGeneration; IsPendingRead = true; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("BackupList", "{}", ct: ct);
            if (_disposed || _abandonedReadGen >= gen) return false;
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<BackupStatusSnapshot>(res) is not { } st) return Fail(FirstErr(res, "BACKUP_LIST_FAILED"));
            ApplyStatus(st); return Ok();
        }
        finally { if (ReadGeneration == gen) IsPendingRead = false; Shell.EndIpcBusy(); }
    }

    public async Task<bool> CreateBackupAsync(CancellationToken ct = default)
    {
        if (CheckMutateGates(UserRole.Setup, false) is { } g) return Fail(g);
        if (RestartRequired || RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") return Fail("RESTORE_VERIFICATION_PENDING");
        if (string.IsNullOrWhiteSpace(BackupNameRaw) || BackupNameRaw != BackupNameRaw.Trim() || BackupNameRaw[0] == '.' || !ProgramCatalogStore.TryValidatePortableName(BackupNameRaw, 64, out string normName, out _)) return Fail("INVALID_BACKUP_NAME");
        string normCmt; try { normCmt = BackupCommentRaw.Normalize(NormalizationForm.FormC); } catch { return Fail("INVALID_BACKUP_COMMENT"); }
        if (normCmt.Any(char.IsControl) || normCmt.EnumerateRunes().Count() > 160) return Fail("INVALID_BACKUP_COMMENT");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("BackupCreate", JsonSerializer.Serialize(new { name = normName, comment = normCmt }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; ActiveTicket = null; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<BackupEntryDto>(res) is not { } entry) return Fail(FirstErr(res, "BACKUP_CREATE_REJECTED"));
            Shell.KnownBackupMeta[entry.BackupId] = (normName, normCmt); LastCreatedEntry = entry;
            var cur = Status; Status = cur is null ? new("IDLE", false, entry.BackupId, null, null, null, [entry]) : cur with { LastBackupId = entry.BackupId, Entries = cur.Entries.Where(x => x.BackupId != entry.BackupId).Append(entry).OrderBy(x => x.BackupId, StringComparer.Ordinal).ToArray() };
            EnsureSelectionVisible(); UiPhase = "COMPLETED"; return Ok();
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> DryRunAsync(string? backupIdOrFile = null, CancellationToken ct = default)
    {
        if (CheckMutateGates(UserRole.Service, false) is { } g) return Fail(g);
        string? target = backupIdOrFile ?? SelectedBackupId; if (string.IsNullOrWhiteSpace(target) || Shell.LatestSnapshot is not { } s0) return Fail("NO_BACKUP_SELECTED");
        var pin = (s0.MachineId, Shell.CurrentProfileCode, s0.Profile.ProfileRevision, s0.SnapshotRevision, Shell.CurrentRole, s0.CurrentBootId, Shell.SessionEpoch);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("BackupDryRun", JsonSerializer.Serialize(new { backupId = target }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<BackupDryRunPreview>(res) is not { } diff) { DryRunPreview = null; ActiveTicket = null; return Fail(FirstErr(res, "DRY_RUN_REJECTED")); }
            if (Shell.LatestSnapshot is not { } s1 || pin != (s1.MachineId, Shell.CurrentProfileCode, s1.Profile.ProfileRevision, s1.SnapshotRevision, Shell.CurrentRole, s1.CurrentBootId, Shell.SessionEpoch)) { DryRunPreview = null; ActiveTicket = null; return Fail("TICKET_CONTEXT_DRIFT"); }
            SelectedBackupId = diff.BackupId; DryRunPreview = diff;
            ActiveTicket = new($"br-{++_ticketSeq:D4}", diff.BackupId, diff.TargetSha256Hex, diff.ChangedTokens, null, null, s1.MachineId, Shell.CurrentProfileCode, s1.Profile.ProfileRevision, s1.SnapshotRevision, Shell.CurrentRole, s1.CurrentBootId, Shell.SessionEpoch);
            UiPhase = "PREVIEWED"; return Ok();
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> SavePreimageAsync(CancellationToken ct = default)
    {
        if (CheckMutateGates(UserRole.Service, false) is { } g) return Fail(g);
        if (RestartRequired || RestoreStage is "PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED") return Fail("RESTORE_VERIFICATION_PENDING");
        if (DryRunPreview is null || ActiveTicket is not { } tk) return Fail("DRY_RUN_REQUIRED");
        if (!IsTicketFresh(tk)) return FailReset("TICKET_CONTEXT_DRIFT");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("BackupSavePreimage", JsonSerializer.Serialize(new { backupId = tk.BackupId }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; ActiveTicket = null; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<BackupEntryDto>(res) is not { } pre || Shell.LatestSnapshot is not { } s1) return FailReset(FirstErr(res, "SAVE_PREIMAGE_REJECTED"));
            Shell.KnownBackupMeta[pre.BackupId] = ($"Preimage_{tk.BackupId}", "Protected recovery preimage");
            Status = new("PREPARED", false, Status?.LastBackupId, tk.BackupId, pre.BackupId, Status?.ActiveRestoredBackupId, Entries.Where(x => x.BackupId != pre.BackupId).Append(pre).OrderBy(x => x.BackupId, StringComparer.Ordinal).ToArray());
            ActiveTicket = tk with { PreimageBackupId = pre.BackupId, PreimageSha256Hex = pre.Sha256Hex, SnapshotRevision = s1.SnapshotRevision };
            UiPhase = "PREPARED"; return Ok();
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> ApplyRestoreAsync(CancellationToken ct = default)
    {
        if (CheckMutateGates(UserRole.Service, false) is { } g) return Fail(g);
        if (ActiveTicket is not { PreimageBackupId: not null } tk || RestoreStage != "PREPARED" || PreparedForBackupId != tk.BackupId) return Fail("PREIMAGE_REQUIRED");
        if (!IsTicketFresh(tk)) return FailReset("TICKET_CONTEXT_DRIFT");
        if (!string.Equals(MachineIdConfirmRaw, PinnedMachineId, StringComparison.Ordinal)) return Fail("CONFIRMATION_MISMATCH");
        if (!ScopeAckChecked) return Fail("SCOPE_ACK_REQUIRED");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("BackupApplyRestore", JsonSerializer.Serialize(new { backupId = tk.BackupId, machineIdConfirmation = MachineIdConfirmRaw }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; ActiveTicket = null; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<BackupStatusSnapshot>(res) is not { } st) return Fail(FirstErr(res, "APPLY_RESTORE_REJECTED"));
            ApplyStatus(st); DryRunPreview = null; ActiveTicket = null; ScopeAckChecked = false; UiPhase = "COMPLETED"; return Ok();
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> RollbackAsync(string? preimageBackupId = null, CancellationToken ct = default)
    {
        if (CheckMutateGates(UserRole.Service, false) is { } g) return Fail(g);
        string? pid = preimageBackupId ?? PreimageBackupId;
        if (string.IsNullOrWhiteSpace(pid) || RestoreStage is not ("PENDING_RESTART" or "VERIFY_REQUIRED" or "RECOVERY_REQUIRED")) return Fail("PREIMAGE_REQUIRED");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("BackupRollback", JsonSerializer.Serialize(new { preimageBackupId = pid }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; ActiveTicket = null; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<BackupStatusSnapshot>(res) is not { } st) return Fail(FirstErr(res, "ROLLBACK_REJECTED"));
            ApplyStatus(st); DryRunPreview = null; ActiveTicket = null; UiPhase = "COMPLETED"; return Ok();
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> PostVerifyAsync(CancellationToken ct = default)
    {
        if (CheckMutateGates(UserRole.Service, false) is { } g) return Fail(g);
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("BackupPostVerify", "{}", ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<BackupStatusSnapshot>(res) is not { } st) return Fail(FirstErr(res, "POST_VERIFY_REJECTED"));
            ApplyStatus(st); UiPhase = "COMPLETED"; return Ok();
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    public async Task<bool> DeleteBackupAsync(string? backupId = null, CancellationToken ct = default)
    {
        if (CheckMutateGates(UserRole.Service, true) is { } g) return Fail(g);
        string? target = backupId ?? SelectedBackupId; if (string.IsNullOrWhiteSpace(target)) return Fail("NO_BACKUP_SELECTED");
        var entry = Entries.FirstOrDefault(e => e.BackupId == target);
        if (entry is not null && (entry.ProtectedCopy || PreimageBackupId == target || ActiveRestoredBackupId == target || (RestoreStage == "PREPARED" && PreparedForBackupId == target))) return Fail("PROTECTED_BACKUP_CANNOT_DELETE");
        if (string.IsNullOrEmpty(DeleteNameConfirmRaw)) return Fail("CONFIRMATION_MISMATCH");
        if (!Shell.TryBeginIpcBusy()) return Fail("IO_BUSY");
        IsCommitting = true; UiPhase = "COMMITTING"; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("BackupDelete", JsonSerializer.Serialize(new { backupId = target, nameConfirmation = DeleteNameConfirmRaw }, ContractJson.DefaultOptions), ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { UiPhase = "UNKNOWN"; return Fail("OPERATION_OUTCOME_UNKNOWN"); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || ParseData<BackupStatusSnapshot>(res) is not { } st) return Fail(FirstErr(res, "DELETE_REJECTED"));
            Shell.KnownBackupMeta.Remove(target); ApplyStatus(st);
            if (SelectedBackupId == target) { SelectedBackupId = null; if (DryRunPreview?.BackupId == target) { DryRunPreview = null; ActiveTicket = null; } }
            DeleteNameConfirmRaw = string.Empty; UiPhase = "COMPLETED"; return Ok();
        }
        finally { IsCommitting = false; if (UiPhase == "COMMITTING") UiPhase = "ERROR"; Shell.EndIpcBusy(); }
    }

    private void ApplyStatus(BackupStatusSnapshot st) { Status = st; if (st.PreimageBackupId is { } pid && !Shell.KnownBackupMeta.ContainsKey(pid) && st.PreparedForBackupId is { } pf) Shell.KnownBackupMeta[pid] = ($"Preimage_{pf}", "Protected recovery preimage"); EnsureSelectionVisible(); }
    private void EnsureSelectionVisible() { if (SelectedBackupId is not null && VisibleEntries.All(e => e.BackupId != SelectedBackupId)) { SelectedBackupId = null; if (!IsCommitting && RestoreStage != "PREPARED") { DryRunPreview = null; ActiveTicket = null; if (UiPhase == "PREVIEWED") UiPhase = "IDLE"; } } }
    private bool MatchesFilter(BackupEntryDto e, string f) => e.BackupId.Contains(f, StringComparison.OrdinalIgnoreCase) || GetDisplayName(e).Contains(f, StringComparison.OrdinalIgnoreCase) || (Shell.KnownBackupMeta.TryGetValue(e.BackupId, out var m) && m.Comment.Contains(f, StringComparison.OrdinalIgnoreCase)) || e.CreatedUtc.Contains(f, StringComparison.OrdinalIgnoreCase) || e.Sha256Hex.Contains(f, StringComparison.OrdinalIgnoreCase);
    private bool IsTicketFresh(BackupRestoreTicket tk) => Shell.LatestSnapshot is { } s && s.MachineId == tk.MachineId && Shell.CurrentProfileCode == tk.ProfileCode && s.Profile.ProfileRevision == tk.ProfileRevision && s.SnapshotRevision == tk.SnapshotRevision && Shell.CurrentRole == tk.Role && s.CurrentBootId == tk.BootId && Shell.SessionEpoch == tk.SessionEpoch;
    private string? CheckMutateGates(UserRole minRole, bool blockRestart) { if (UiPhase == "UNKNOWN" && !Shell.HasPendingUnknown) UiPhase = "IDLE"; return Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive ? "MODAL_OPEN" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : IsCommitting || IsPendingRead ? "IO_BUSY" : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : (minRole == UserRole.Service ? Shell.CurrentRole != UserRole.Service : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service)) ? IpcProtocolV1.AuthRoleForbiddenCode : Shell.IsPartDirty ? "DIRTY_OWNER_BLOCKED" : blockRestart && (RestartRequired || (Shell.LatestSnapshot?.ParametersQuit?.RestartRequired ?? false)) ? "RESTART_REQUIRED_PENDING" : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null; }
    private static T? ParseData<T>(CommandResult r) where T : class { if (r.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal)) is not { } d) return null; try { return JsonSerializer.Deserialize<T>(d[5..], WireJson); } catch (JsonException) { return null; } }
    private static string FirstErr(CommandResult r, string fb) => r.ValidationErrors.FirstOrDefault(e => !e.StartsWith("DATA:", StringComparison.Ordinal)) ?? fb;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    private bool FailReset(string code) { DryRunPreview = null; ActiveTicket = null; UiPhase = "IDLE"; return Fail(code); }
    public void Dispose() { if (!_disposed) { _disposed = true; Shell.PropertyChanged -= OnShellChanged; if (IsPendingRead) { _abandonedReadGen = ReadGeneration; IsPendingRead = false; } } }
}
