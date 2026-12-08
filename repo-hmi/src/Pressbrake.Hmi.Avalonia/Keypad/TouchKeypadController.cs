using System.Globalization;
using System.Text;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Keypad;

public sealed record KeypadFieldSpec(string FieldId, string LabelKey, int Decimals, long MinTicks, long MaxTicks, bool ExclusiveMin, bool AllowSigned, bool IsCopyEligible, bool IsDerivedReadOnly = false);

public static class KeypadFieldSpecs
{
    public static readonly KeypadFieldSpec Thickness = new("Thickness", "field.thickness", 2, 0, 10_000, true, false, false), Sigma = new("Sigma", "field.sigma", 1, 0, 30_000, true, false, false), Angle = new("Angle", "field.angle", 1, 0, 1_800, true, false, true);
    public static readonly KeypadFieldSpec X = new("X", "field.x", 2, 0, 999_999, false, false, true), R = new("R", "field.r", 2, 0, 999_999, false, false, true);
    public static readonly KeypadFieldSpec Z1 = new("Z1", "field.z1", 2, 0, 999_999, false, false, true), Z2 = new("Z2", "field.z2", 2, 0, 999_999, false, false, true);
    public static readonly KeypadFieldSpec CX = new("CX", "field.cx", 2, -99_999, 99_999, false, true, true), CR = new("CR", "field.cr", 2, -99_999, 99_999, false, true, true);
    public static readonly KeypadFieldSpec CZ1 = new("CZ1", "field.cz1", 2, -99_999, 99_999, false, true, true), CZ2 = new("CZ2", "field.cz2", 2, -99_999, 99_999, false, true, true);
    public static readonly KeypadFieldSpec BendLength = new("BendLength", "field.length", 2, 0, 999_999, true, false, true), Offset = new("Offset", "field.offset", 2, -99_999, 99_999, false, true, true);
    public static readonly KeypadFieldSpec Opening = new("Opening", "field.opening", 2, 0, 999_999, false, false, false), Speed = new("Speed", "field.speed", 2, 0, 99_999, true, false, false), Dwell = new("Dwell", "field.dwell", 0, 0, 60_000, false, false, false);
    public static readonly KeypadFieldSpec RearRetract = new("RearRetract", "field.retract", 2, 0, 999_999, false, false, false), ChangeSpeedDist = new("ChangeSpeedDist", "field.slow_dist", 2, 0, 99_999, false, false, false), ForceOverride = new("ForceOverride", "field.force", 2, 0, 5_000_000, true, false, false);
    public static readonly KeypadFieldSpec DerivedY = new("Y", "field.y", 2, 0, 999_999, false, false, false, true), DerivedY1 = new("Y1", "field.y1", 2, 0, 999_999, false, false, false, true), DerivedY2 = new("Y2", "field.y2", 2, 0, 999_999, false, false, false, true);
}

public static class TickNumberParser
{
    public static bool TryParseTicks(string? raw, KeypadFieldSpec spec, out long ticks, out string? errorCode)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (spec.Decimals is < 0 or > 9) throw new ArgumentOutOfRangeException(nameof(spec));
        ticks = 0; errorCode = null;
        if (raw is null || raw.AsSpan().Trim() is var s && s.IsEmpty) { errorCode = "EMPTY_INPUT"; return false; }
        foreach (char c in s) if (char.IsWhiteSpace(c)) { errorCode = "INTERNAL_WHITESPACE"; return false; }
        bool neg = false;
        if (s[0] is '+' or '-') { if (!spec.AllowSigned) { errorCode = "SIGN_NOT_ALLOWED"; return false; } neg = s[0] == '-'; s = s[1..]; if (s.IsEmpty) { errorCode = "SIGN_ONLY"; return false; } }
        int sepIdx = -1;
        for (int i = 0; i < s.Length; i++) { if (s[i] is '.' or ',') { if (sepIdx >= 0) { errorCode = "INVALID_SEPARATOR"; return false; } sepIdx = i; } else if (s[i] is < '0' or > '9') { errorCode = "INVALID_CHARACTER"; return false; } }
        if (sepIdx >= 0 && spec.Decimals == 0) { errorCode = "DECIMAL_NOT_ALLOWED"; return false; }
        ReadOnlySpan<char> ip = sepIdx < 0 ? s : s[..sepIdx], fp = sepIdx < 0 ? ReadOnlySpan<char>.Empty : s[(sepIdx + 1)..];
        if (ip.IsEmpty || (sepIdx >= 0 && fp.IsEmpty)) { errorCode = "MALFORMED_NUMBER"; return false; }
        if (fp.Length > spec.Decimals) { errorCode = "EXCESS_DECIMALS"; return false; }
        Int128 acc = 0;
        foreach (char c in ip) { acc = acc * 10 + (c - '0'); if (acc > long.MaxValue) { errorCode = "NUMBER_OVERFLOW"; return false; } }
        for (int i = 0; i < spec.Decimals; i++) { acc = acc * 10 + (i < fp.Length ? fp[i] - '0' : 0); if (acc > long.MaxValue) { errorCode = "NUMBER_OVERFLOW"; return false; } }
        long val = neg ? -(long)acc : (long)acc;
        if ((spec.ExclusiveMin ? val <= spec.MinTicks : val < spec.MinTicks) || val > spec.MaxTicks) { errorCode = "OUT_OF_RANGE"; return false; }
        ticks = val; return true;
    }

    public static string FormatTicks(long ticks, int decimals)
    {
        if (decimals is < 0 or > 9) throw new ArgumentOutOfRangeException(nameof(decimals));
        if (decimals == 0) return ticks.ToString(CultureInfo.InvariantCulture);
        Int128 scale = 1; for (int i = 0; i < decimals; i++) scale *= 10;
        Int128 abs = ticks < 0 ? -(Int128)ticks : ticks;
        return $"{(ticks < 0 ? "-" : "")}{abs / scale}.{((long)(abs % scale)).ToString($"D{decimals}", CultureInfo.InvariantCulture)}";
    }
}

public sealed record CopyCandidateRow(string BendId, string BeforeFormatted, string AfterFormatted);
public sealed record CopyExcludedRow(string BendId, string ReasonCode);
public sealed record CopyTicket(string TicketId, string PartId, string PartSignature, long InputRevision, string ProfileCode, string CallerScreenId, string SourceBendId, string FieldId, string RawBuffer, long CandidateTicks, IReadOnlySet<string> AllowedTargetBendIds)
{
    public bool Consumed { get; internal set; }
}

public sealed class TouchKeypadController
{
    private static readonly char[] ForbiddenPortableChars = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];
    private sealed record PinnedContext(string CallerScreenId, string PinnedScreenId, string PartId, string PartSignature, string? BendId, string? PinnedActiveBendId, long InputRevision, string ProfileCode, KeypadFieldSpec Spec, long InitialTicks, string InitialRawText);
    private sealed record TextSession(string FieldId, string LabelKey, string? PartId, string? PartSignature, string? PinnedActiveBendId, long InputRevision, string ProfileCode, string PinnedScreenId, string InitialRawText, int MinCodePoints, int MaxCodePoints, bool PortableFileNameOnly, Func<string, string?> CommitCallback);
    private readonly KioskShellViewModel _shell;
    private readonly List<CopyCandidateRow> _candidates = [];
    private readonly List<CopyExcludedRow> _excluded = [];
    private List<string> _selectedTargets = [];
    private PinnedContext? _pinned;
    private TextSession? _textSession;
    private long _ticketSeq;

    internal TouchKeypadController(KioskShellViewModel shell) => _shell = shell;
    public bool IsOpen => _pinned is not null || _textSession is not null;
    public bool IsTextMode => _textSession is not null;
    public bool IsCopyMode { get; private set; }
    public string RawBuffer { get; private set; } = string.Empty;
    public string? ValidationErrorCode { get; private set; }
    public string? LastRejectedOpenCode { get; private set; }
    public KeypadFieldSpec? ActiveSpec => _pinned?.Spec;
    public string? ActiveLabelKey => _pinned?.Spec.LabelKey ?? _textSession?.LabelKey;
    public bool CanCopy => _pinned is { Spec.IsCopyEligible: true, BendId: not null };
    public bool FilterAngle { get; private set; } = true;
    public bool FilterPunch { get; private set; }
    public bool FilterDie { get; private set; }
    public bool FilterLength { get; private set; }
    public CopyTicket? ActiveCopyTicket { get; private set; }
    public IReadOnlyList<CopyCandidateRow> CopyCandidateRows => _candidates.ToArray();
    public IReadOnlyList<CopyExcludedRow> CopyExcludedRows => _excluded.ToArray();
    public IReadOnlyCollection<string> SelectedTargetBendIds => _selectedTargets.Distinct(StringComparer.Ordinal).ToArray();

    public bool Open(string callerScreenId, string? bendId, KeypadFieldSpec spec)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(callerScreenId); ArgumentNullException.ThrowIfNull(spec);
        if (spec.IsDerivedReadOnly) return RejectOpen("DERIVED_FIELD_READONLY");
        if (IsOpen) return RejectOpen("KEYPAD_BUFFER_OPEN");
        if (_shell.ScreenCleaning.IsActive) return RejectOpen("SCREEN_CLEANING_ACTIVE");
        if (_shell.WorkingPart is not { } part) return RejectOpen("NO_ACTIVE_PART");
        long initTicks;
        if (spec.FieldId is "Thickness" or "Sigma") initTicks = spec.FieldId == "Thickness" ? part.ThicknessTicks : part.SigmaTicks;
        else { var bend = part.Bends.FirstOrDefault(b => b.BendId == bendId); if (bend is null || bend.IsLocked) return RejectOpen("BEND_NOT_EDITABLE"); if (!bend.IsFieldEnabled(spec.FieldId)) return RejectOpen("FIELD_DISABLED"); initTicks = spec.FieldId == "ForceOverride" ? (bend.ManualForceOverrideKn is double ov ? (long)Math.Round(ov * 100.0, MidpointRounding.AwayFromZero) : bend.Calculation?.ForceAdvisory?.ForceN is double fn ? (long)Math.Round(fn / 10.0, MidpointRounding.AwayFromZero) : 1_000L) : bend.GetTicks(spec.FieldId); }
        string initRaw = TickNumberParser.FormatTicks(initTicks, spec.Decimals);
        _pinned = new PinnedContext(callerScreenId, _shell.CurrentScreenId, part.PartId, part.ComputeSignature(), bendId, _shell.ActiveBendId, part.InputRevision, _shell.CurrentProfileCode, spec, initTicks, initRaw);
        _textSession = null; RawBuffer = initRaw; ValidationErrorCode = null; LastRejectedOpenCode = null; IsCopyMode = false; ActiveCopyTicket = null;
        FilterAngle = true; FilterPunch = false; FilterDie = false; FilterLength = false;
        _candidates.Clear(); _excluded.Clear(); _selectedTargets.Clear(); _shell.RaiseShellChanged(); return true;
    }

    public bool OpenText(string fieldId, string labelKey, string initialText, int minCodePoints, int maxCodePoints, bool portableFileNameOnly, Func<string, string?> commitCallback)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldId); ArgumentException.ThrowIfNullOrWhiteSpace(labelKey); ArgumentNullException.ThrowIfNull(initialText); ArgumentNullException.ThrowIfNull(commitCallback);
        if (minCodePoints < 0 || maxCodePoints < minCodePoints) throw new ArgumentOutOfRangeException(nameof(minCodePoints));
        if (IsOpen) return RejectOpen("KEYPAD_BUFFER_OPEN");
        if (_shell.ScreenCleaning.IsActive) return RejectOpen("SCREEN_CLEANING_ACTIVE");
        var wp = _shell.WorkingPart;
        _textSession = new TextSession(fieldId, labelKey, wp?.PartId, wp?.ComputeSignature(), _shell.ActiveBendId, wp?.InputRevision ?? 0, _shell.CurrentProfileCode, _shell.CurrentScreenId, initialText, minCodePoints, maxCodePoints, portableFileNameOnly, commitCallback);
        _pinned = null; RawBuffer = initialText; ValidationErrorCode = null; LastRejectedOpenCode = null; IsCopyMode = false; ActiveCopyTicket = null;
        _candidates.Clear(); _excluded.Clear(); _selectedTargets.Clear(); _shell.RaiseShellChanged(); return true;
    }

    public void SetRawBuffer(string text) { if (!IsOpen || IsCopyMode) return; RawBuffer = text ?? string.Empty; ValidationErrorCode = null; _shell.RaiseShellChanged(); }
    public void PressKey(string key) { if (!IsOpen || IsCopyMode || string.IsNullOrEmpty(key)) return; if (key == "⌫") Backspace(); else if (key == "C") Clear(); else if (key == "±") { if (IsTextMode) return; RawBuffer = RawBuffer.StartsWith('-') ? RawBuffer[1..] : "-" + RawBuffer; ValidationErrorCode = null; _shell.RaiseShellChanged(); } else { RawBuffer += key; ValidationErrorCode = null; _shell.RaiseShellChanged(); } }
    public void Backspace() { if (!IsOpen || IsCopyMode) return; if (RawBuffer.Length > 0) { int cut = RawBuffer.Length >= 2 && char.IsSurrogatePair(RawBuffer[^2], RawBuffer[^1]) ? 2 : 1; RawBuffer = RawBuffer[..^cut]; } ValidationErrorCode = null; _shell.RaiseShellChanged(); }
    public void Clear() { if (!IsOpen || IsCopyMode) return; RawBuffer = string.Empty; ValidationErrorCode = null; _shell.RaiseShellChanged(); }
    public void Reset() { if (!IsOpen || IsCopyMode) return; RawBuffer = _pinned?.InitialRawText ?? _textSession!.InitialRawText; ValidationErrorCode = null; _shell.RaiseShellChanged(); }
    public void Cancel() { _pinned = null; _textSession = null; IsCopyMode = false; ActiveCopyTicket = null; RawBuffer = string.Empty; ValidationErrorCode = null; _candidates.Clear(); _excluded.Clear(); _selectedTargets.Clear(); _shell.RaiseShellChanged(); }

    public bool Confirm()
    {
        if (_textSession is { } ts) return ConfirmText(ts);
        if (_pinned is not { } pin) return false;
        if (IsCopyMode) return Fail("COPY_PREVIEW_ACTIVE");
        if (CheckWriteGates() is { } gateErr) return Fail(gateErr);
        if (!MatchesPinnedContext(pin)) return Fail("STALE_CALLER_CONTEXT");
        if (!TickNumberParser.TryParseTicks(RawBuffer, pin.Spec, out long parsed, out string? parseErr)) return Fail(parseErr!);
        var clone = _shell.WorkingPart!.Clone(); WorkingBendState? bend = null;
        if (pin.Spec.FieldId is not ("Thickness" or "Sigma")) { bend = clone.Bends.FirstOrDefault(b => b.BendId == pin.BendId); if (bend is null || bend.IsLocked || !bend.IsFieldEnabled(pin.Spec.FieldId)) return Fail("BEND_NOT_EDITABLE"); }
        if (pin.Spec.FieldId == "ForceOverride" ? bend!.ManualForceOverrideKn != Math.Round(parsed / 100.0, 2) : parsed != pin.InitialTicks)
        {
            if (pin.Spec.FieldId is "Thickness" or "Sigma") { if (pin.Spec.FieldId == "Thickness") clone.ThicknessTicks = parsed; else clone.SigmaTicks = parsed; clone.InvalidateAllBends(); }
            else if (pin.Spec.FieldId == "ForceOverride") bend!.ManualForceOverrideKn = Math.Round(parsed / 100.0, 2);
            else { bend!.SetTicks(pin.Spec.FieldId, parsed); bend.ApplyFieldEditInvalidation(pin.Spec.FieldId); }
            clone.InputRevision++; clone.MachineReady = false; _shell.WorkingPart = clone; _shell.IsPartDirty = true; _shell.SyncWorkflowPartCommit();
        }
        Cancel(); return true;
    }

    private bool ConfirmText(TextSession ts)
    {
        if (CheckWriteGates() is { } gateErr) return Fail(gateErr);
        var wp = _shell.WorkingPart;
        if (wp?.PartId != ts.PartId || (wp?.InputRevision ?? 0) != ts.InputRevision || wp?.ComputeSignature() != ts.PartSignature || _shell.CurrentProfileCode != ts.ProfileCode || _shell.CurrentScreenId != ts.PinnedScreenId || _shell.ActiveBendId != ts.PinnedActiveBendId) return Fail("STALE_CALLER_CONTEXT");
        if (!TryNormalizeText(RawBuffer, out string norm)) return Fail("INVALID_TEXT_INPUT");
        if (ts.PortableFileNameOnly && norm.Length > 0 && (norm is "." || norm.EndsWith('.') || norm.Contains("..", StringComparison.Ordinal) || norm.IndexOfAny(ForbiddenPortableChars) >= 0)) return Fail("INVALID_PORTABLE_NAME");
        int cp = norm.EnumerateRunes().Count();
        if (cp < ts.MinCodePoints || cp > ts.MaxCodePoints) return Fail("INVALID_TEXT_INPUT");
        if ((!TryNormalizeText(ts.InitialRawText, out string initNorm) || !string.Equals(norm, initNorm, StringComparison.Ordinal)) && ts.CommitCallback(norm) is { } cbErr) return Fail(cbErr);
        Cancel(); return true;
    }

    private static bool TryNormalizeText(string raw, out string normalized)
    {
        normalized = string.Empty;
        for (int i = 0; i < raw.Length;) { if (!Rune.TryGetRuneAt(raw, i, out Rune r) || Rune.IsControl(r)) return false; i += r.Utf16SequenceLength; }
        string nfc; try { nfc = raw.Normalize(NormalizationForm.FormC).Trim(); } catch (ArgumentException) { return false; }
        var sb = new StringBuilder(nfc.Length); bool prevWs = false;
        foreach (Rune r in nfc.EnumerateRunes()) { if (Rune.IsControl(r)) return false; if (Rune.IsWhiteSpace(r)) { if (!prevWs) sb.Append(' '); prevWs = true; } else { sb.Append(r.ToString()); prevWs = false; } }
        normalized = sb.ToString(); return true;
    }

    public void SetCopyFilters(bool angle, bool punch, bool die, bool length)
    {
        if (IsCopyMode && (_pinned is not { } pin || !MatchesPinnedContext(pin))) { Fail("COPY_PREVIEW_STALE"); return; }
        FilterAngle = angle; FilterPunch = punch; FilterDie = die; FilterLength = length;
        if (IsCopyMode) BuildAndPinCopyPreview(preserveSelection: true); else _shell.RaiseShellChanged();
    }

    public void ResetFilters() => SetCopyFilters(true, false, false, false);
    public bool OpenCopyPreview() => _pinned is { } pin && (!pin.Spec.IsCopyEligible || pin.BendId is null ? Fail("COPY_FIELD_NOT_ELIGIBLE") : CheckWriteGates() is { } g ? Fail(g) : !MatchesPinnedContext(pin) ? Fail("STALE_CALLER_CONTEXT") : BuildAndPinCopyPreview(false));
    public void SelectCopyTargets(IReadOnlyList<string> bendIds) { _selectedTargets = bendIds?.ToList() ?? []; ValidationErrorCode = null; _shell.RaiseShellChanged(); }
    public void ToggleCopyTarget(string bendId) { if (!_selectedTargets.Remove(bendId)) _selectedTargets.Add(bendId); ValidationErrorCode = null; _shell.RaiseShellChanged(); }
    public void CancelCopyPreview() { if (!IsCopyMode) return; IsCopyMode = false; ActiveCopyTicket = null; ValidationErrorCode = null; _candidates.Clear(); _excluded.Clear(); _selectedTargets.Clear(); _shell.RaiseShellChanged(); }

    public bool ConfirmCopy()
    {
        if (!IsCopyMode || _pinned is not { } pin || ActiveCopyTicket is not { } ticket) return false;
        if (ticket.Consumed) return Fail("COPY_TICKET_CONSUMED");
        if (CheckWriteGates() is { } gateErr) return Fail(gateErr);
        if (!MatchesPinnedContext(pin) || _shell.WorkingPart is not { } part || part.PartId != ticket.PartId || part.InputRevision != ticket.InputRevision || part.ComputeSignature() != ticket.PartSignature || _shell.CurrentProfileCode != ticket.ProfileCode || RawBuffer != ticket.RawBuffer || pin.CallerScreenId != ticket.CallerScreenId || pin.BendId != ticket.SourceBendId || pin.Spec.FieldId != ticket.FieldId)
            return Fail("COPY_PREVIEW_STALE");
        if (_selectedTargets.Count == 0) return Fail("COPY_TARGETS_EMPTY");
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in _selectedTargets) { if (string.IsNullOrWhiteSpace(id) || !unique.Add(id)) return Fail("COPY_TARGETS_DUPLICATE"); if (!ticket.AllowedTargetBendIds.Contains(id)) return Fail("COPY_TARGET_FORBIDDEN"); }
        var clone = part.Clone();
        var srcBend = clone.Bends.FirstOrDefault(b => b.BendId == ticket.SourceBendId);
        if (srcBend is null || srcBend.IsLocked) return Fail("BEND_NOT_EDITABLE");
        var targetBends = new List<WorkingBendState>(unique.Count);
        foreach (string id in unique) { var tb = clone.Bends.FirstOrDefault(b => b.BendId == id); if (tb is null || tb.IsLocked) return Fail("COPY_TARGET_FORBIDDEN"); targetBends.Add(tb); }
        ticket.Consumed = true;
        if (srcBend.GetTicks(ticket.FieldId) != ticket.CandidateTicks || targetBends.Any(tb => tb.GetTicks(ticket.FieldId) != ticket.CandidateTicks))
        {
            if (srcBend.GetTicks(ticket.FieldId) != ticket.CandidateTicks) { srcBend.SetTicks(ticket.FieldId, ticket.CandidateTicks); srcBend.ApplyFieldEditInvalidation(ticket.FieldId); }
            foreach (var tb in targetBends) if (tb.GetTicks(ticket.FieldId) != ticket.CandidateTicks) { tb.SetTicks(ticket.FieldId, ticket.CandidateTicks); tb.ApplyFieldEditInvalidation(ticket.FieldId); }
            clone.InputRevision++; clone.MachineReady = false; _shell.WorkingPart = clone; _shell.IsPartDirty = true; _shell.SyncWorkflowPartCommit();
        }
        Cancel(); return true;
    }

    private bool BuildAndPinCopyPreview(bool preserveSelection)
    {
        string? err = null;
        if (_pinned is not { } pin || !MatchesPinnedContext(pin) || _shell.WorkingPart is not { } part) return Fail("COPY_PREVIEW_STALE");
        if (!TickNumberParser.TryParseTicks(RawBuffer, pin.Spec, out long candTicks, out err)) return Fail(err!);
        var src = part.Bends.FirstOrDefault(b => b.BendId == pin.BendId);
        if (src is null || src.IsLocked) return Fail("BEND_NOT_EDITABLE");
        if (!preserveSelection) _selectedTargets.Clear();
        _candidates.Clear(); _excluded.Clear();
        var allowed = new HashSet<string>(StringComparer.Ordinal);
        string afterFmt = TickNumberParser.FormatTicks(candTicks, pin.Spec.Decimals);
        foreach (var b in part.Bends)
        {
            if (b.BendId == src.BendId) continue;
            if (b.IsLocked) { _excluded.Add(new(b.BendId, "BEND_LOCKED")); continue; }
            string? ex = pin.Spec.FieldId == "BendLength" && !b.BendLengthEnabled ? "FIELD_DISABLED" : FilterAngle && b.AngleTicks != src.AngleTicks ? "FILTER_ANGLE_MISMATCH" : FilterPunch && b.PunchId != src.PunchId ? "FILTER_PUNCH_MISMATCH" : FilterDie && b.DieId != src.DieId ? "FILTER_DIE_MISMATCH" : FilterLength && (b.BendLengthEnabled != src.BendLengthEnabled || b.BendLengthTicks != src.BendLengthTicks) ? "FILTER_LENGTH_MISMATCH" : null;
            if (ex is not null) _excluded.Add(new(b.BendId, ex)); else { allowed.Add(b.BendId); _candidates.Add(new(b.BendId, TickNumberParser.FormatTicks(b.GetTicks(pin.Spec.FieldId), pin.Spec.Decimals), afterFmt)); }
        }
        if (preserveSelection) _selectedTargets = _selectedTargets.Where(allowed.Contains).ToList();
        ActiveCopyTicket = new CopyTicket($"cpy-{++_ticketSeq:D4}", part.PartId, part.ComputeSignature(), part.InputRevision, _shell.CurrentProfileCode, pin.CallerScreenId, src.BendId, pin.Spec.FieldId, RawBuffer, candTicks, allowed);
        IsCopyMode = true; ValidationErrorCode = null; _shell.RaiseShellChanged(); return true;
    }

    private bool MatchesPinnedContext(PinnedContext pin) => _shell.WorkingPart is { } p && p.PartId == pin.PartId && p.InputRevision == pin.InputRevision && p.ComputeSignature() == pin.PartSignature && _shell.CurrentProfileCode == pin.ProfileCode && _shell.CurrentScreenId == pin.PinnedScreenId && _shell.ActiveBendId == pin.PinnedActiveBendId;
    private string? CheckWriteGates() => _shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : _shell.HasPendingUnknown || _shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : _shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : !_shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool Fail(string code) { ValidationErrorCode = code; _shell.RaiseShellChanged(); return false; }
    private bool RejectOpen(string code) { LastRejectedOpenCode = code; return false; }
}