using System.Globalization;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed class PreferencesStateStore(Func<DateTimeOffset>? utcClock = null)
{
    public static readonly IReadOnlyList<string> AllowedPartsAliases = ["PARTS_MAIN", "PARTS_TRAINING"];
    public static readonly IReadOnlyList<string> AllowedToolsAliases = ["TOOLS_MAIN", "TOOLS_TRAINING"];
    private readonly object _sync = new();
    private readonly Func<DateTimeOffset> _utcNow = utcClock ?? (() => DateTimeOffset.UtcNow);
    private long _rev = 1;
    private string _forcePair = "SI_KN", _upMode = "UPWARD_HOLD", _cntDir = "UP", _cntRestart = "RESET", _partsDir = "PARTS_MAIN", _toolsDir = "TOOLS_MAIN", _tz = "UTC+07:00";
    private double? _retractMm;
    private TimeSpan _clockDelta;

    public long SettingsRevision { get { lock (_sync) return _rev; } }
    public string ForceUnitPairMode { get { lock (_sync) return _forcePair; } }
    public string ForceUnit => ForceUnitPairMode == "SI_KN" ? "kN" : "—";
    public string ForcePerLengthUnit => ForceUnitPairMode == "SI_KN" ? "kN/m" : "—";
    public string LengthUnit => "mm";
    public string SigmaUnit => "N/mm²";
    public string ShowAxisPositions => "yes2";
    public string MenuBarSide => "LEFT";
    public string PopupPlacement => "BOTTOM";
    public string GlobalBdcDisplay => "— mm";
    public double? DefaultRearRetractMm { get { lock (_sync) return _retractMm; } }
    public string UpButtonMode { get { lock (_sync) return _upMode; } }
    public string CounterDirection { get { lock (_sync) return _cntDir; } }
    public string CounterRestart { get { lock (_sync) return _cntRestart; } }
    public string PartsDirectoryAlias { get { lock (_sync) return _partsDir; } }
    public string ToolsDirectoryAlias { get { lock (_sync) return _toolsDir; } }
    public TimeSpan DisplayClockDelta { get { lock (_sync) return _clockDelta; } }
    public string TimezoneId { get { lock (_sync) return _tz; } }

    public static bool IsValidDirectoryAlias(string? alias, bool isTools) => !string.IsNullOrWhiteSpace(alias) && (isTools ? AllowedToolsAliases : AllowedPartsAliases).Contains(alias, StringComparer.Ordinal);
    public DateTimeOffset GetDisplayWallTime(DateTimeOffset? nowUtcOverride = null) { lock (_sync) { var u = (nowUtcOverride ?? _utcNow()).ToUniversalTime() + _clockDelta; return u.ToOffset(_tz == "UTC" ? TimeSpan.Zero : TimeSpan.FromHours(7)); } }
    public string FormatDisplayClock(DateTimeOffset? nowUtcOverride = null) { lock (_sync) { var d = ((nowUtcOverride ?? _utcNow()).ToUniversalTime() + _clockDelta).ToOffset(_tz == "UTC" ? TimeSpan.Zero : TimeSpan.FromHours(7)); return FormattableString.Invariant($"{d:yyyy-MM-dd HH:mm:ss} ({_tz})"); } }
    public bool TrySeedNewBendRetract(WorkingBendState bend) { ArgumentNullException.ThrowIfNull(bend); lock (_sync) { if (_retractMm is not double mm) return false; bend.RearRetractTicks = (long)Math.Round(mm * 100.0, MidpointRounding.AwayFromZero); bend.RearRetractEnabled = true; return true; } }
    public void SeedNewPartCounter(WorkingPartState part) { ArgumentNullException.ThrowIfNull(part); lock (_sync) { part.CounterMode = _cntDir; part.CounterAutoReload = _cntRestart == "AUTORELOAD"; part.CounterCurrent = 0; part.CounterTarget = 0; } }
    public void SeedInitialNewPart(WorkingPartState part) { ArgumentNullException.ThrowIfNull(part); lock (_sync) { part.CounterMode = _cntDir; part.CounterAutoReload = _cntRestart == "AUTORELOAD"; part.CounterCurrent = 0; part.CounterTarget = 0; if (part.Bends.Count > 0) { var b = part.Bends[0]; if (_retractMm is double dr) { b.RearRetractEnabled = true; b.RearRetractTicks = (long)Math.Round(dr * 100.0, MidpointRounding.AwayFromZero); } else { b.RearRetractEnabled = false; b.RearRetractTicks = 0; } } } }

    public bool TryCommitP1(long expRev, string forcePair, out string? err) { lock (_sync) { err = expRev != _rev ? IpcProtocolV1.RevisionConflictCode : forcePair is not ("SI_KN" or "UNSET") ? "TON_UNIT_FORBIDDEN" : null; if (err is not null) return false; _forcePair = forcePair; _rev++; return true; } }
    public bool TryCommitP2(long expRev, double? retractMm, string upMode, out string? err) { lock (_sync) { err = expRev != _rev ? IpcProtocolV1.RevisionConflictCode : retractMm is double r && (!double.IsFinite(r) || r < 0.0 || r > 1_000.0) ? "INVALID_RETRACT_DEFAULT" : upMode != "UPWARD_HOLD" ? "UP_MODE_MOTION_UNVERIFIED" : null; if (err is not null) return false; _retractMm = retractMm is double v ? Math.Round(v, 2) : null; _upMode = upMode; _rev++; return true; } }
    public bool TryCommitP3(long expRev, string dir, string restart, out string? err) { lock (_sync) { err = expRev != _rev ? IpcProtocolV1.RevisionConflictCode : dir is not ("UP" or "DOWN") ? "INVALID_COUNTER_DIRECTION" : restart is not ("RESET" or "AUTORELOAD") ? "INVALID_COUNTER_RESTART" : null; if (err is not null) return false; _cntDir = dir; _cntRestart = restart; _rev++; return true; } }
    public bool TryCommitP4(long expRev, string partsAlias, string toolsAlias, out string? err) { lock (_sync) { err = expRev != _rev ? IpcProtocolV1.RevisionConflictCode : !IsValidDirectoryAlias(partsAlias, false) || !IsValidDirectoryAlias(toolsAlias, true) ? "INVALID_DIRECTORY_ALIAS" : null; if (err is not null) return false; _partsDir = partsAlias; _toolsDir = toolsAlias; _rev++; return true; } }

    public bool TryCommitClock(long expRev, int year, int month, int day, int hour, int minute, int second, string tz, out string? err)
    {
        lock (_sync)
        {
            if (expRev != _rev) { err = IpcProtocolV1.RevisionConflictCode; return false; }
            if (tz is not ("UTC" or "UTC+07:00")) { err = "INVALID_TIMEZONE"; return false; }
            if (year is < 2000 or > 2099 || month is < 1 or > 12 || hour is < 0 or > 23 || minute is < 0 or > 59 || second is < 0 or > 59 || day < 1 || day > DateTime.DaysInMonth(year, month)) { err = "INVALID_CALENDAR_DATE"; return false; }
            var targetUtc = new DateTimeOffset(year, month, day, hour, minute, second, tz == "UTC" ? TimeSpan.Zero : TimeSpan.FromHours(7)).ToUniversalTime();
            _clockDelta = targetUtc - _utcNow().ToUniversalTime(); _tz = tz; _rev++; err = null; return true;
        }
    }
}
