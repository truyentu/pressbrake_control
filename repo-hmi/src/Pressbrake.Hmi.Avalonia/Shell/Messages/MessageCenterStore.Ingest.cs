using System.Security.Cryptography;
using System.Text;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed partial class MessageCenterStore
{
    internal void SyncFromSnapshot(FullStateSnapshotDto snap)
    {
        long idx = 0;
        foreach (var m in snap.Messages)
        {
            string rcp = $"SRV-{snap.CurrentBootId}-{m.MessageId}";
            bool seen = false;
            lock (_sync)
            {
                if (_receipts.TryGetValue(rcp, out var ex))
                {
                    if (m.Acknowledged && !ex.IsRead)
                    {
                        ex.IsRead = true;
                        ex.EventVersion++;
                        _storeRev++;
                    }
                    seen = true;
                }
            }
            if (!seen)
            {
                var req = new MessageIngestRequest(
                    rcp, m.Code, Severity: m.Severity, TitleVi: m.TitleVi, TitleEn: m.TitleEn,
                    SourceId: m.Source, SourceSession: snap.CurrentBootId, SourceSequence: ++idx,
                    SourceTimeIso: m.RaisedUtc, IsCondition: m.Latched, IsLatched: m.Latched,
                    IsServerBacked: true, ServerMessageId: m.MessageId);
                _ = TryIngestCore(req, m.MessageId, m.Acknowledged, notify: false, out _, out _);
            }
        }
    }

    public bool TryIngestEvent(MessageIngestRequest req, out MessageEventRecord? record, out string? errorCode)
        => TryIngestCore(req, req?.ServerMessageId, false, notify: true, out record, out errorCode);

    private bool TryIngestCore(
        MessageIngestRequest? req, string? srvMsgId, bool preRead, bool notify,
        out MessageEventRecord? record, out string? errorCode)
    {
        record = null;
        if (req is null || string.IsNullOrWhiteSpace(req.ReceiptId) ||
            string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.SourceId))
        { errorCode = "INVALID_INGEST_REQUEST"; return false; }

        string prof = Shell.CurrentProfileCode;
        string sess = req.SourceSession ?? Shell.SessionEpoch;
        string caller = Shell.CurrentScreenId;
        string utc = UtcIso();
        string? partId = Shell.WorkingPart?.PartId;
        string? bendId = Shell.ActiveBendId;
        long now = Shell.NowMonoMs;

        bool mapped = req.IsMappedCatalogue && req.Code != "SIM-UNMAPPED" && Presets.TryGetValue(req.Code, out _);
        var p = mapped
            ? Presets[req.Code]
            : new CatDef(
                req.Family ?? "SIM_MACHINE", "UNCLASSIFIED", req.Owner ?? "SIM_SOURCE",
                req.CycleEffect ?? "NONE", "UNVERIFIED_LOCKED", req.OemReference ?? $"UNMAPPED/{req.Code}",
                true, false, "NONE", $"Thông báo chưa ánh xạ ({req.Code})", $"Unmapped source message ({req.Code})");
        string axisScope = req.AxisScope ?? p.Axis ?? "ANY";
        if (axisScope == "DUAL" && prof == "Y") { errorCode = "PROFILE_SINGLE_Y_SYNC_LOCKED"; return false; }

        string fam = req.Family ?? p.Family;
        string sev = mapped ? (req.Severity ?? p.Sev) : "UNCLASSIFIED";
        string owner = req.Owner ?? p.Owner;
        string effect = req.CycleEffect ?? p.Effect;
        string recov = mapped ? (req.RecoveryRequirement ?? p.Recov) : "UNVERIFIED_LOCKED";
        string oemRef = req.OemReference ?? p.Ref;
        string popup = req.PopupKind ?? p.Popup;
        string vi = req.TitleVi ?? p.Vi;
        string en = req.TitleEn ?? p.En;
        string detVi = req.DetailVi ?? p.DetVi ?? vi;
        string detEn = req.DetailEn ?? p.DetEn ?? en;
        bool isCond = req.IsCondition ?? p.Cond;
        bool isLatch = req.IsLatched ?? p.Latch;

        string raw = string.Concat(
            FormattableString.Invariant($"{req.Code}|{fam}|{sev}|{owner}|{effect}|{recov}|{oemRef}|{axisScope}|"),
            FormattableString.Invariant($"{req.SourceId}|{sess}|{req.SourceTimeIso ?? "<NULL>"}|{vi}|{en}|{detVi}|{detEn}|"),
            FormattableString.Invariant($"{partId ?? "<NULL>"}|{bendId ?? "<NULL>"}|{prof}|{caller}|{isCond}|{isLatch}|{popup}|{req.BatchCount}"));
        string digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        string srcKey = $"{req.Code}|{fam}|{req.SourceId}|{sess}";
        string idKey = $"{srcKey}|{partId}|{bendId}|{prof}|{caller}";

        lock (_sync)
        {
            if (_tombstones.TryGetValue(req.ReceiptId, out string? td))
            {
                errorCode = td == digest ? "TOMBSTONE_REPLAY_SUPPRESSED" : "RECEIPT_PAYLOAD_CONFLICT";
                return false;
            }
            if (_receipts.TryGetValue(req.ReceiptId, out var dup))
            {
                if (dup.PayloadDigest != digest) { errorCode = "RECEIPT_PAYLOAD_CONFLICT"; return false; }
                record = dup;
                errorCode = null;
                return true;
            }
            if (isCond && _events.FirstOrDefault(e => e.IsActiveCondition && e.IdentityKey == idKey) is { } act)
            {
                if (req.SourceSequence < act.SourceSequence) { errorCode = "STALE_SOURCE_SEQUENCE"; return false; }
                act.SourceSequence = Math.Max(act.SourceSequence, req.SourceSequence);
                act.EventVersion++;
                PutReceiptNoLock(req.ReceiptId, act);
                record = act;
                errorCode = null;
            }
            else
            {
                if ((_clearedSeq.TryGetValue(idKey, out long cSeq) || _clearedSeq.TryGetValue(srcKey, out cSeq)) &&
                    req.SourceSequence <= cSeq)
                { errorCode = "STALE_RECURRENCE_SEQUENCE"; return false; }
                var created = new MessageEventRecord
                {
                    EventId = $"EVT-{++_evtSeq:D4}", ReceiptId = req.ReceiptId, PayloadDigest = digest,
                    IdentityKey = idKey, Code = req.Code, Family = fam, Severity = sev, Owner = owner,
                    CycleEffect = effect, RecoveryRequirement = recov, OemReference = oemRef,
                    TitleVi = vi, TitleEn = en, DetailVi = detVi, DetailEn = detEn,
                    SourceId = req.SourceId, SourceSession = sess, SourceSequence = req.SourceSequence,
                    SourceTimeIso = req.SourceTimeIso, ReceiveUtcIso = utc, ReceivedMonoMs = now,
                    PartId = partId, BendId = bendId, ProfileCode = prof, CallerScreenId = caller,
                    AxisScope = axisScope, IsActiveCondition = isCond, IsLatched = isLatch, IsRead = preRead,
                    StorageStatus = _simFail ? "ERROR_VOLATILE" : "RAM_ONLY", PopupKind = popup,
                    BatchCount = req.BatchCount, IsServerBacked = req.IsServerBacked, ServerMessageId = srvMsgId
                };
                _events.Add(created);
                PutReceiptNoLock(req.ReceiptId, created);
                if (popup != "NONE" && !(popup == "BATCH" && req.BatchCount <= 0))
                {
                    _popupQueue.Enqueue(created.EventId);
                    PromotePopupHeadNoLock(now);
                }
                ApplyRetentionPruneNoLock(now);
                _storeRev++;
                record = created;
                errorCode = null;
            }
        }
        if (notify) Shell.RaiseShellChanged();
        return true;
    }

    public bool TryClearSourceCondition(
        string sourceId, string sourceSession, long seq, string code, string family, out string? errorCode)
    {
        lock (_sync)
        {
            var matches = _events.Where(e =>
                e.IsActiveCondition && e.SourceId == sourceId && e.SourceSession == sourceSession &&
                e.Code == code && e.Family == family).ToArray();
            if (matches.Length == 0 || matches.Any(m => seq <= m.SourceSequence))
            {
                errorCode = matches.Length == 0 ? "ACTIVE_CONDITION_NOT_FOUND" : "STALE_SOURCE_SEQUENCE";
                return false;
            }
            foreach (var m in matches)
            {
                m.IsActiveCondition = false;
                m.SourceSequence = seq;
                m.EventVersion++;
                SetClearedNoLock(m.IdentityKey, seq);
                SetClearedNoLock($"{code}|{family}|{sourceId}|{sourceSession}", seq);
            }
            _storeRev++;
            errorCode = null;
        }
        Shell.RaiseShellChanged();
        return true;
    }

    public void RecordVerifiedRecovery(string sourceId, string sourceSession, long seq, long? monoMs = null)
    {
        long t = monoMs ?? Shell.NowMonoMs;
        var k = (sourceId, sourceSession);
        lock (_sync)
        {
            if (!_recoveries.ContainsKey(k))
            {
                while (_recoveries.Count >= 256 && _recovQueue.Count > 0) _recoveries.Remove(_recovQueue.Dequeue());
                _recovQueue.Enqueue(k);
            }
            _recoveries[k] = new(seq, t);
        }
        Shell.RaiseShellChanged();
    }
}
