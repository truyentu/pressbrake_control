using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed class Pb11PreferencesViewModel : IDisposable
{
    private static readonly string[] ClockFields = ["Hour", "Minute", "Second", "Day", "Month", "Year"];
    private (int Y, int M, int D, int H, int Min, int S, string Tz) _initClock;
    private string? _pendingNavIntent;

    public Pb11PreferencesViewModel(KioskShellViewModel shell, string pageId = "PB11-P1")
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        PageId = pageId == "PB11" ? "PB11-P1" : pageId is "PB11-P1" or "PB11-P2" or "PB11-P3" or "PB11-P4" or "PB11-CLOCK" ? pageId : throw new ArgumentOutOfRangeException(nameof(pageId));
        LoadBufferFromCommitted();
    }

    public KioskShellViewModel Shell { get; }
    public string PageId { get; }
    public long ExpectedSettingsRevision { get; private set; }
    public bool IsPreviousVisible => PageId is "PB11-P2" or "PB11-P3" or "PB11-P4";
    public bool IsNextVisible => PageId is "PB11-P1" or "PB11-P2" or "PB11-P3" or "PB11-P4";
    public bool IsDirty => PageId switch { "PB11-P1" => BufferForceUnitPair != Shell.Preferences.ForceUnitPairMode, "PB11-P2" => BufferRearRetractRaw != FormatRetract(Shell.Preferences.DefaultRearRetractMm) || BufferUpMode != Shell.Preferences.UpButtonMode, "PB11-P3" => BufferCounterDirection != Shell.Preferences.CounterDirection || BufferCounterRestart != Shell.Preferences.CounterRestart, "PB11-P4" => BufferPartsDirAlias != Shell.Preferences.PartsDirectoryAlias || BufferToolsDirAlias != Shell.Preferences.ToolsDirectoryAlias, "PB11-CLOCK" => (ClockYear, ClockMonth, ClockDay, ClockHour, ClockMinute, ClockSecond, BufferTimezone) != _initClock, _ => false };
    public bool IsDirtyGuardOpen => _pendingNavIntent is not null;
    public string ProvenanceBannerText => Shell.Localizer["pb11.prov"];
    public string ClockDisplayText => Shell.Preferences.FormatDisplayClock();
    public string BufferForceUnitPair { get; private set; } = "SI_KN";
    public string BufferRearRetractRaw { get; private set; } = string.Empty;
    public string BufferUpMode { get; private set; } = "UPWARD_HOLD";
    public string BufferCounterDirection { get; private set; } = "UP";
    public string BufferCounterRestart { get; private set; } = "RESET";
    public string BufferPartsDirAlias { get; private set; } = "PARTS_MAIN";
    public string BufferToolsDirAlias { get; private set; } = "TOOLS_MAIN";
    public string SelectedClockField { get; private set; } = "Hour";
    public int ClockYear { get; private set; }
    public int ClockMonth { get; private set; }
    public int ClockDay { get; private set; }
    public int ClockHour { get; private set; }
    public int ClockMinute { get; private set; }
    public int ClockSecond { get; private set; }
    public string BufferTimezone { get; private set; } = "UTC+07:00";
    public string SetupPinInput { get; set; } = string.Empty;
    public string ServicePinInput { get; set; } = string.Empty;
    public string ServiceKeyInput { get; set; } = string.Empty;
    public string NewPinInput { get; set; } = string.Empty;
    public string? LastGateNoticeCode { get; private set; }
    public string? LastErrorCode { get; private set; }

    private void LoadBufferFromCommitted()
    {
        var p = Shell.Preferences; ExpectedSettingsRevision = p.SettingsRevision;
        BufferForceUnitPair = p.ForceUnitPairMode; BufferRearRetractRaw = FormatRetract(p.DefaultRearRetractMm); BufferUpMode = p.UpButtonMode;
        BufferCounterDirection = p.CounterDirection; BufferCounterRestart = p.CounterRestart; BufferPartsDirAlias = p.PartsDirectoryAlias; BufferToolsDirAlias = p.ToolsDirectoryAlias;
        var dt = p.GetDisplayWallTime(); ClockYear = dt.Year; ClockMonth = dt.Month; ClockDay = dt.Day; ClockHour = dt.Hour; ClockMinute = dt.Minute; ClockSecond = dt.Second; BufferTimezone = p.TimezoneId;
        _initClock = (ClockYear, ClockMonth, ClockDay, ClockHour, ClockMinute, ClockSecond, BufferTimezone);
    }

    public bool NextPage() => IsNextVisible && GuardOrNavigate("NEXT");
    public bool PreviousPage() => IsPreviousVisible && GuardOrNavigate("PREV");
    public bool ExitToMenu() => GuardOrNavigate("MENU");
    public bool TapStatusZone() => GuardOrNavigate("STATUS");
    public bool HoldStatusZone() => Gate("STATUS_HOLD_DISABLED_ON_PB11");
    public bool OpenMaterials() => PageId == "PB11-P1" && GuardOrNavigate("MATERIALS");
    public bool OpenSetClock() => PageId == "PB11-P2" && GuardOrNavigate("SET_CLOCK");
    public bool ClockBack() => PageId == "PB11-CLOCK" && GuardOrNavigate("CLOCK_BACK");
    public bool StartScreenCleaning() { bool ok = Shell.ScreenCleaning.TryStart(); LastErrorCode = ok ? null : Shell.ScreenCleaning.LastRejectionCode; if (!ok) Shell.RaiseShellChanged(); return ok; }

    public bool SavePage()
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        var p = Shell.Preferences; string? err;
        bool ok = PageId switch { "PB11-P1" => p.TryCommitP1(ExpectedSettingsRevision, BufferForceUnitPair, out err), "PB11-P2" => TryParseRetract(BufferRearRetractRaw, out double? rm, out err) && p.TryCommitP2(ExpectedSettingsRevision, rm, BufferUpMode, out err), "PB11-P3" => p.TryCommitP3(ExpectedSettingsRevision, BufferCounterDirection, BufferCounterRestart, out err), "PB11-P4" => p.TryCommitP4(ExpectedSettingsRevision, BufferPartsDirAlias, BufferToolsDirAlias, out err), "PB11-CLOCK" => p.TryCommitClock(ExpectedSettingsRevision, ClockYear, ClockMonth, ClockDay, ClockHour, ClockMinute, ClockSecond, BufferTimezone, out err), _ => (err = "INVALID_PAGE") is null };
        if (!ok) return Fail(err ?? "SAVE_REJECTED");
        LoadBufferFromCommitted(); LastErrorCode = null; Shell.RaiseShellChanged(); return true;
    }

    public void CancelPageEdits() { LoadBufferFromCommitted(); _pendingNavIntent = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool DirtyGuardSaveAndProceed() { if (_pendingNavIntent is not { } intent || !SavePage()) return false; _pendingNavIntent = null; return ExecuteNavIntent(intent); }
    public bool DirtyGuardCancelAndProceed() { if (_pendingNavIntent is not { } intent) return false; LoadBufferFromCommitted(); _pendingNavIntent = null; LastErrorCode = null; return ExecuteNavIntent(intent); }
    public void DismissDirtyGuard() { _pendingNavIntent = null; Shell.RaiseShellChanged(); }

    public async Task<bool> ToggleLanguageAsync(CancellationToken ct = default)
    {
        string next = Shell.Localizer.CurrentLanguage == "VI" ? "EN" : "VI"; Shell.Localizer.SetLanguage(next);
        if (!Shell.IsCoreDisconnected && !Shell.HasPendingUnknown && Shell.TryBeginIpcBusy()) try { _ = await Shell.IpcClient.SendCommandAsync("SetLanguage", JsonSerializer.Serialize(new { languageCode = next }, ContractJson.DefaultOptions), ct: ct); } finally { Shell.EndIpcBusy(); }
        return true;
    }

    public bool TapLengthUnit() => Gate("FIXED_CONFIRMED_MM");
    public bool SelectForceUnitPair(string mode) { if (mode is not ("SI_KN" or "UNSET")) return Fail("TON_UNIT_FORBIDDEN"); BufferForceUnitPair = mode; LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    public bool TapSigmaUnit() => Gate("PROPOSED_SIGMA_DISPLAY_N_PER_MM2");
    public bool TapAxisPositionMode() => Gate("PROPOSED_FIXED_ALWAYS_SHOW");
    public bool TapBentPartDisplay() => Gate("DEFERRED_GRAPHICAL_PART");
    public bool TapGlobalBdc() => Gate("BDC_PROVENANCE_UNVERIFIED");
    public bool TapMenuPlacement() => Gate("FIXED_CURRENT_LEFT_LAYOUT");
    public bool TapPopupPlacement() => Gate("FIXED_CURRENT_BOTTOM_MENU");

    public async Task<bool> ProvisionFirstBootAsync(CancellationToken ct = default) => FinishAuth(await Shell.ProvisionFirstBootAsync(SetupPinInput, ServicePinInput, ServiceKeyInput, ct));
    public async Task<bool> UnlockSetupAsync(CancellationToken ct = default) => FinishAuth(await Shell.UnlockSetupAsync(SetupPinInput, ct));
    public async Task<bool> UnlockServiceAsync(CancellationToken ct = default) => FinishAuth(await Shell.UnlockServiceAsync(ServicePinInput, ServiceKeyInput, ct));
    public async Task<bool> ChangePinAsync(UserRole targetRole, CancellationToken ct = default) => FinishAuth(await Shell.ChangePinAsync(targetRole, targetRole == UserRole.Setup ? SetupPinInput : ServicePinInput, NewPinInput, ct));
    public async Task<bool> LockAuthAsync(CancellationToken ct = default) => FinishAuth(await Shell.LockToOperatorAsync(ct), forceClear: true);
    public async Task<bool> SwitchProfileAsync(string targetProfile, CancellationToken ct = default) { if (IsDirty) return Fail("DIRTY_OWNER_BLOCKED"); bool ok = await Shell.SwitchMachineProfileAsync(targetProfile, ct); LastErrorCode = ok ? null : Shell.LastAuthOrProfileError; Shell.RaiseShellChanged(); return ok; }

    public bool TapClearIndexation() => Shell.CurrentRole != UserRole.Service ? Fail(IpcProtocolV1.AuthRoleForbiddenCode) : Gate("INDEX_PROCEDURE_UNVERIFIED");
    public bool TapUsbBrowser() => Gate("USB_ADAPTER_UNAVAILABLE");
    public bool TapTrace() => Gate("DEFERRED_C18");
    public bool TapAutoTrace() => Gate("DEFERRED_C18");
    public void SetDefaultRearRetractBuffer(string? raw) { BufferRearRetractRaw = raw?.Trim() ?? string.Empty; Shell.RaiseShellChanged(); }
    public bool TapTouchCalibration() => Shell.CurrentRole != UserRole.Service ? Fail(IpcProtocolV1.AuthRoleForbiddenCode) : Gate("TOUCH_PANEL_UNVERIFIED");
    public bool TapPinchPoint() => Gate("PINCH_MODEL_UNVERIFIED");
    public bool TapShowUp() => Gate("SHOW_UP_TDC_UNVERIFIED");
    public bool SelectUpMode(string mode) { if (mode != "UPWARD_HOLD") return Gate("UP_MODE_MOTION_UNVERIFIED"); BufferUpMode = mode; Shell.RaiseShellChanged(); return true; }
    public bool SetUpMode(string mode) => SelectUpMode(mode);

    public bool SelectCounterDirection(string dir) { if (dir is not ("UP" or "DOWN")) return Fail("INVALID_COUNTER_DIRECTION"); BufferCounterDirection = dir; LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    public bool SelectCounterRestart(string restart) { if (restart is not ("RESET" or "AUTORELOAD")) return Fail("INVALID_COUNTER_RESTART"); BufferCounterRestart = restart; LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    public bool TapShowLFirst() => Gate("FLANGE_ENGINE_UNVERIFIED");
    public bool TapIndexationAids() => Gate("INDEX_PROCEDURE_UNVERIFIED");
    public bool TapSkipRecalculation() => Gate("STALE_NO_TARGET");
    public bool TapStopBeamDuringRetract() => Gate("BEAM_RETRACT_SYNC_UNVERIFIED");

    public bool SelectPartsDirectoryAlias(string alias) { if (!PreferencesStateStore.IsValidDirectoryAlias(alias, false)) return Fail("INVALID_DIRECTORY_ALIAS"); BufferPartsDirAlias = alias; LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    public bool SelectToolsDirectoryAlias(string alias) { if (!PreferencesStateStore.IsValidDirectoryAlias(alias, true)) return Fail("INVALID_DIRECTORY_ALIAS"); BufferToolsDirAlias = alias; LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    public bool TapAllowNewSlot() => Gate("HOLD_UNRESOLVED_PART");
    public bool TapAllowDefaultSlot() => Gate("HOLD_UNRESOLVED_PART");

    public bool SelectClockField(string field) { if (!ClockFields.Contains(field, StringComparer.Ordinal)) return false; SelectedClockField = field; Shell.RaiseShellChanged(); return true; }
    public bool ClockUp() => StepClock(+1);
    public bool ClockDown() => StepClock(-1);
    public bool SelectTimezone(string tz) { if (tz is not ("UTC" or "UTC+07:00")) return Fail("INVALID_TIMEZONE"); BufferTimezone = tz; LastErrorCode = IsCalendarValid() ? null : "INVALID_CALENDAR_DATE"; Shell.RaiseShellChanged(); return true; }

    private bool StepClock(int d)
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        if (ExpectedSettingsRevision != Shell.Preferences.SettingsRevision) return Fail(IpcProtocolV1.RevisionConflictCode);
        switch (SelectedClockField) { case "Hour": ClockHour = Math.Clamp(ClockHour + d, 0, 23); break; case "Minute": ClockMinute = Math.Clamp(ClockMinute + d, 0, 59); break; case "Second": ClockSecond = Math.Clamp(ClockSecond + d, 0, 59); break; case "Day": ClockDay = Math.Clamp(ClockDay + d, 1, 31); break; case "Month": ClockMonth = Math.Clamp(ClockMonth + d, 1, 12); break; case "Year": ClockYear = Math.Clamp(ClockYear + d, 2000, 2099); break; }
        LastErrorCode = IsCalendarValid() ? null : "INVALID_CALENDAR_DATE"; Shell.RaiseShellChanged(); return true;
    }

    private bool GuardOrNavigate(string intent) { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return false; if (IsDirty) { _pendingNavIntent = intent; LastGateNoticeCode = "DIRTY_BUFFER_GUARD"; Shell.RaiseShellChanged(); return false; } return ExecuteNavIntent(intent); }
    private bool NavigatePrefPage(string target) => Shell.CreatePageViewModel(target) is { } vm ? Shell.NavigateTo(target, vm, pushReturnTicket: false) : Gate("DESTINATION_PENDING_UNIT");
    private bool ExecuteNavIntent(string intent) => intent switch { "NEXT" => NavigatePrefPage(PageId switch { "PB11-P1" => "PB11-P2", "PB11-P2" => "PB11-P3", "PB11-P3" => "PB11-P4", _ => "PB11-P5" }), "PREV" => NavigatePrefPage(PageId switch { "PB11-P4" => "PB11-P3", "PB11-P3" => "PB11-P2", _ => "PB11-P1" }), "MENU" => Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("NAV-MENU", new NavMenuViewModel(Shell, "MORE"), pushReturnTicket: false), "STATUS" => Shell.NavigateTo("PB10", pushReturnTicket: true), "MATERIALS" => Shell.NavigateTo("PB07", pushReturnTicket: true), "SET_CLOCK" => Shell.NavigateTo("PB11-CLOCK", pushReturnTicket: true), "CLOCK_BACK" => Shell.ReturnStack.Count > 0 && Shell.ReturnStack.First().ScreenId == "PB11-P2" ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : NavigatePrefPage("PB11-P2"), _ => false };
    private bool FinishAuth(bool ok, bool forceClear = false) { LastErrorCode = ok ? null : Shell.LastAuthOrProfileError; if (ok || forceClear) { SetupPinInput = string.Empty; ServicePinInput = string.Empty; ServiceKeyInput = string.Empty; NewPinInput = string.Empty; } Shell.RaiseShellChanged(); return ok; }
    private bool IsCalendarValid() => ClockYear is >= 2000 and <= 2099 && ClockMonth is >= 1 and <= 12 && ClockDay >= 1 && ClockDay <= DateTime.DaysInMonth(ClockYear, ClockMonth);
    private static string FormatRetract(double? v) => v is double d ? d.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty;
    private static bool TryParseRetract(string raw, out double? val, out string? err) { val = null; err = null; if (string.IsNullOrWhiteSpace(raw)) return true; string norm = raw.Trim().Replace(',', '.'); if (!double.TryParse(norm, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double d) || !double.IsFinite(d) || d < 0.0 || d > 1_000.0) { err = "INVALID_RETRACT_DEFAULT"; return false; } val = d; return true; }
    private string? CheckWriteGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool Gate(string code) { LastGateNoticeCode = code; Shell.RaiseShellChanged(); return false; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}
