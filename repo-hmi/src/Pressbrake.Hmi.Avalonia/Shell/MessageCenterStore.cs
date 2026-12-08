using System.Text.Json;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed partial class MessageCenterStore(KioskShellViewModel shell)
{
    private readonly object _sync = new();
    private readonly List<MessageEventRecord> _events = [];
    private readonly Dictionary<string, MessageEventRecord> _receipts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _tombstones = new(StringComparer.Ordinal);
    private readonly Queue<string> _rcpQueue = new(), _tombQueue = new(), _popupQueue = new(), _clrQueue = new();
    private readonly Dictionary<string, long> _clearedSeq = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Src, string Sess), RecoveryRec> _recoveries = [];
    private readonly Queue<(string Src, string Sess)> _recovQueue = new();
    private readonly List<AdminAuditEntry> _audit = [];
    private string _noAxisMode = "UNKNOWN", _noAxisSess = string.Empty, _idxAids = "OFF";
    private string? _popupHeadId;
    private long _evtSeq, _noAxisSeq, _noAxisMonoMs = -10_000, _storeRev = 1, _popupHeadMs;
    private int _retDays = 30, _maxRecs = 1_000;
    private bool _simFail, _viewerRo, _capOverflow;

    public KioskShellViewModel Shell { get; } = shell ?? throw new ArgumentNullException(nameof(shell));
    public bool IsConfirmedStopped => Shell.IsMachineStopped && !Shell.IsCoreDisconnected &&
        !Shell.HasPendingUnknown && Shell.StopState is not ("STOP_REQUESTED" or "UNKNOWN_TIMEOUT");
    public long StoreRevision { get { lock (_sync) return _storeRev; } }
    public int RetentionDays { get { lock (_sync) return _retDays; } }
    public int MaxRecords { get { lock (_sync) return _maxRecs; } }
    public bool SimulateStorageFailure { get { lock (_sync) return _simFail; } set { lock (_sync) _simFail = value; } }
    public bool IsViewerReadOnly { get { lock (_sync) return _viewerRo; } set { lock (_sync) _viewerRo = value; } }
    public bool IsCapacityOverflow { get { lock (_sync) return _capOverflow; } }
    public string StorageStatus
    {
        get { lock (_sync) return _simFail || _events.Any(e => e.StorageStatus == "ERROR_VOLATILE") ? "ERROR_VOLATILE" : "RAM_ONLY"; }
    }
    public string IndexationAidsState { get { lock (_sync) return _idxAids; } }
    public event Action? IndexationAidsChanged;
    public IReadOnlyList<MessageEventRecord> AllEvents { get { lock (_sync) return _events.ToArray(); } }
    public IReadOnlyList<MessageEventRecord> ActiveEvents
    {
        get { lock (_sync) return _events.Where(e => e.IsActiveCondition || e.IsLatched).ToArray(); }
    }
    public IReadOnlyList<AdminAuditEntry> AdminAudit { get { lock (_sync) return _audit.ToArray(); } }
    public string? PopupHeadEventId { get { lock (_sync) return _popupHeadId; } }
    public long PopupHeadShownAtMonoMs { get { lock (_sync) return _popupHeadMs; } }
    public MessageEventRecord? ActivePopup
    {
        get { lock (_sync) return _popupHeadId is { } id ? _events.FirstOrDefault(e => e.EventId == id) : null; }
    }
    public bool IsNoAxisBackgaugeDimmed
    {
        get
        {
            string ep = Shell.SessionEpoch;
            long now = Shell.NowMonoMs;
            lock (_sync) return _noAxisSess == ep && now - _noAxisMonoMs is >= 0 and <= 5_000 && _noAxisMode == "NO_AXIS";
        }
    }
    public bool ShowNoAxisRightTriangle => IsNoAxisBackgaugeDimmed;
    public bool IsBackgaugePositioningLocked
    {
        get
        {
            string ep = Shell.SessionEpoch;
            long now = Shell.NowMonoMs;
            lock (_sync) return _noAxisSess != ep || now - _noAxisMonoMs is < 0 or > 5_000 || _noAxisMode is "NO_AXIS" or "UNKNOWN";
        }
    }

    internal string? GetBannerText(string lang)
    {
        var act = ActiveEvents;
        if (act.FirstOrDefault(e => !e.IsRead) is { } u) return lang == "EN" ? u.TitleEn : u.TitleVi;
        if (act.FirstOrDefault() is { } a) return lang == "EN" ? a.TitleEn : a.TitleVi;
        return null;
    }

    public string FormatPopupDisplayText(string lang)
    {
        if (ActivePopup is not { } p) return string.Empty;
        bool en = lang == "EN";
        string t = en ? p.TitleEn : p.TitleVi, d = en ? p.DetailEn : p.DetailVi, part = p.PartId ?? "—";
        int qty = p.BatchCount > 0 ? p.BatchCount : (Shell.WorkingPart?.CounterTarget ?? 0);
        return p.PopupKind switch
        {
            "QUANTITY" => FormattableString.Invariant($"{t} · {part} · {qty}"),
            "BATCH" => FormattableString.Invariant($"{t} · {part}\n{(en ? "Quantity" : "Số lượng")}: {p.BatchCount}"),
            _ => $"{t}\n{d}"
        };
    }

    public void SetIndexationAidsState(string state)
    {
        if (state is not ("ON" or "OFF" or "UNKNOWN")) return;
        lock (_sync) _idxAids = state;
        IndexationAidsChanged?.Invoke();
        Shell.RaiseShellChanged();
    }

    public async Task<(bool Ok, string? Error)> AcknowledgeEventAsync(string eventId, CancellationToken ct = default)
    {
        bool srvBacked;
        string? mid;
        lock (_sync)
        {
            if (_viewerRo) return (false, "ROLE_FORBIDDEN");
            if (_events.FirstOrDefault(e => e.EventId == eventId) is not { } r0) return (false, "EVENT_NOT_FOUND");
            srvBacked = r0.IsServerBacked;
            mid = r0.ServerMessageId;
        }
        bool ipcOk = false;
        if (srvBacked && mid is not null && !Shell.IsCoreDisconnected && !Shell.HasPendingUnknown && Shell.TryBeginIpcBusy())
        {
            try
            {
                string payload = JsonSerializer.Serialize(new { messageId = mid }, ContractJson.DefaultOptions);
                var res = await Shell.IpcClient.SendCommandAsync("AcknowledgeMessage", payload, ct: ct);
                ipcOk = res.Receipt.Outcome == OperationOutcome.Committed;
            }
            catch { ipcOk = false; }
            finally { Shell.EndIpcBusy(); }
        }
        string role = Shell.CurrentRole.ToString(), utc = UtcIso();
        lock (_sync)
        {
            if (_viewerRo) return (false, "ROLE_FORBIDDEN");
            if (_events.FirstOrDefault(e => e.EventId == eventId) is not { } r) return (false, "EVENT_NOT_FOUND");
            r.IsRead = true;
            r.ReadByRole = role;
            r.ReadUtcIso = utc;
            r.IsDurable = false;
            if (_simFail || (srvBacked && !ipcOk)) r.StorageStatus = "ERROR_VOLATILE";
            r.EventVersion++;
            _storeRev++;
        }
        Shell.RaiseShellChanged();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> ConfirmPopupHeadAsync(CancellationToken ct = default)
    {
        string? hid;
        lock (_sync)
        {
            if (_viewerRo) return (false, "ROLE_FORBIDDEN");
            hid = _popupHeadId is { } id && _events.Any(e => e.EventId == id) ? id : null;
        }
        if (hid is null) return (false, "NO_ACTIVE_POPUP");
        var (ok, err) = await AcknowledgeEventAsync(hid, ct);
        if (!ok) return (false, err);
        long now = Shell.NowMonoMs;
        bool popped = false;
        lock (_sync)
        {
            if (_popupHeadId == hid)
            {
                if (_popupQueue.Count > 0) _popupQueue.Dequeue();
                PromotePopupHeadNoLock(now);
                _storeRev++;
                popped = true;
            }
        }
        if (popped) Shell.RaiseShellChanged();
        return (true, null);
    }

    public bool DismissPopupHeadEscape()
    {
        long now = Shell.NowMonoMs;
        lock (_sync)
        {
            if (_popupHeadId is null || _events.All(e => e.EventId != _popupHeadId)) return false;
            if (_popupQueue.Count > 0) _popupQueue.Dequeue();
            PromotePopupHeadNoLock(now);
            _storeRev++;
        }
        Shell.RaiseShellChanged();
        return true;
    }

    public bool TickPopupTimer(long? nowMs = null, string? expectedHeadEventId = null)
    {
        long t = nowMs ?? Shell.NowMonoMs;
        lock (_sync)
        {
            if (_popupQueue.Count == 0 || _popupHeadId is not { } hid ||
                (expectedHeadEventId is not null && expectedHeadEventId != hid) ||
                _events.FirstOrDefault(e => e.EventId == hid) is not { PopupKind: "BATCH", BatchCount: > 0 } ||
                t - _popupHeadMs < 3_000)
                return false;
            _popupQueue.Dequeue();
            PromotePopupHeadNoLock(t);
            _storeRev++;
        }
        Shell.RaiseShellChanged();
        return true;
    }

    public bool ApplyNoAxisMode(string mode, string sourceSession, long seq, long? monoMs = null)
    {
        string ep = Shell.SessionEpoch;
        long t = monoMs ?? Shell.NowMonoMs;
        if (mode is not ("NO_AXIS" or "NORMAL" or "UNKNOWN") || sourceSession != ep) return false;
        lock (_sync)
        {
            if (seq <= _noAxisSeq) return false;
            _noAxisMode = mode;
            _noAxisSess = sourceSession;
            _noAxisSeq = seq;
            _noAxisMonoMs = t;
        }
        Shell.RaiseShellChanged();
        return true;
    }

    public bool RetryVolatileSync(out string? errorCode)
    {
        lock (_sync)
        {
            if (_simFail) { errorCode = "STORAGE_TRANSACTION_FAILED"; return false; }
            foreach (var e in _events) { e.StorageStatus = "RAM_ONLY"; e.IsDurable = false; }
            _storeRev++;
            errorCode = null;
        }
        Shell.RaiseShellChanged();
        return true;
    }
}
