using System.Globalization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed partial class MessageCenterStore
{
    private sealed record RecoveryRec(long Seq, long MonoMs);

    internal ResetTicket? TryCreateResetTicket(string? eventId, string ticketId, out string? errorCode)
    {
        bool stopped = IsConfirmedStopped;
        string role = Shell.CurrentRole.ToString();
        string epoch = Shell.SessionEpoch;
        long now = Shell.NowMonoMs;
        lock (_sync)
        {
            if (CheckResetGatesNoLock(eventId, stopped, now, out var r) is { } err)
            { errorCode = err; return null; }
            errorCode = null;
            return new(ticketId, r.EventId, r.EventVersion, _storeRev, role, epoch, r.SourceId, r.SourceSession, r.SourceSequence, now);
        }
    }

    internal bool TryCompleteResetTicket(
        ResetTicket? t, string ticketId, long completionSeq,
        string? sourceId, string? sourceSession, out string? errorCode)
    {
        if (t is null || t.Consumed || t.TicketId != ticketId) { errorCode = "INVALID_RESET_TICKET"; return false; }
        bool stopped = IsConfirmedStopped;
        string role = Shell.CurrentRole.ToString();
        string epoch = Shell.SessionEpoch;
        long now = Shell.NowMonoMs;
        lock (_sync)
        {
            if (_viewerRo) { errorCode = "ROLE_FORBIDDEN"; return false; }
            if (role != t.PinnedRole || epoch != t.PinnedShellEpoch || now - t.RequestedMonoMs is < 0 or > 5_000)
            { errorCode = "RESET_TICKET_STALE_OR_EXPIRED"; return false; }
            if (_storeRev != t.PinnedStoreRevision) { errorCode = "RESET_REVISION_CONFLICT"; return false; }
            if (CheckResetGatesNoLock(t.EventId, stopped, now, out var r) is { } err) { errorCode = err; return false; }
            if (r.EventVersion != t.PinnedEventVersion ||
                (sourceId is not null && sourceId != t.SourceId) ||
                (sourceSession is not null && sourceSession != t.SourceSession))
            { errorCode = "RESET_TICKET_MISMATCH"; return false; }
            if (completionSeq <= t.PinnedSourceSequence) { errorCode = "STALE_COMPLETION_RECEIPT"; return false; }

            r.IsLatched = false;
            r.SourceSequence = completionSeq;
            r.EventVersion++;
            SetClearedNoLock(r.IdentityKey, completionSeq);
            SetClearedNoLock($"{r.Code}|{r.Family}|{r.SourceId}|{r.SourceSession}", completionSeq);
            t.Consumed = true;
            _storeRev++;
            errorCode = null;
        }
        if (Shell.WorkingPart is not null) Shell.WorkingPart.MachineReady = false;
        Shell.RaiseShellChanged();
        return true;
    }

    private string? CheckResetGatesNoLock(string? eventId, bool confirmedStopped, long now, out MessageEventRecord rec)
    {
        rec = null!;
        if (_viewerRo) return "ROLE_FORBIDDEN";
        if (!confirmedStopped) return "STOPPED_STATE_REQUIRED";
        if (string.IsNullOrWhiteSpace(eventId) || _events.FirstOrDefault(e => e.EventId == eventId) is not { } r)
            return "EVENT_NOT_FOUND";
        if (!r.IsLatched) return "EVENT_NOT_LATCHED";
        if (_events.Any(e => e.IsLatched && e.IsActiveCondition)) return "ACTIVE_FAULT_PRESENT";
        if (r.IsActiveCondition) return "TARGET_CONDITION_STILL_ACTIVE";
        if (r.RecoveryRequirement != "SIM_VERIFIED" || r.Severity is "FATAL" or "UNCLASSIFIED")
            return "RECOVERY_UNVERIFIED_LOCKED";
        if (!_recoveries.TryGetValue((r.SourceId, r.SourceSession), out var v) ||
            v.Seq <= r.SourceSequence || now - v.MonoMs is < 0 or > 5_000)
            return "VERIFIED_RECOVERY_MISSING_OR_STALE";
        rec = r;
        return null;
    }

    internal bool TrySaveRetentionPolicy(int days, int maxRecords, out string? errorCode)
    {
        var role = Shell.CurrentRole;
        bool stopped = IsConfirmedStopped;
        long now = Shell.NowMonoMs;
        lock (_sync)
        {
            if (_viewerRo || role != UserRole.Service) { errorCode = "ROLE_FORBIDDEN"; return false; }
            if (!stopped) { errorCode = "STOPPED_STATE_REQUIRED"; return false; }
            if (days is < 1 or > 365 || maxRecords is < 100 or > 10_000)
            { errorCode = "INVALID_RETENTION_POLICY"; return false; }
            if (_simFail) { errorCode = "STORAGE_TRANSACTION_FAILED"; return false; }
            _retDays = days;
            _maxRecs = maxRecords;
            AddAuditNoLock("SAVE_RETENTION_POLICY", role.ToString(), now, $"days={days},max={maxRecords}");
            ApplyRetentionPruneNoLock(now);
            _storeRev++;
            errorCode = null;
        }
        Shell.RaiseShellChanged();
        return true;
    }

    internal DeletePreviewTicket? CreateDeletePreview(out string? errorCode)
    {
        var role = Shell.CurrentRole;
        bool stopped = IsConfirmedStopped;
        lock (_sync)
        {
            if (_viewerRo || role != UserRole.Service) { errorCode = "ROLE_FORBIDDEN"; return null; }
            if (!stopped) { errorCode = "STOPPED_STATE_REQUIRED"; return null; }
            errorCode = null;
            return new(_storeRev, _events.Where(e => !IsProtectedNoLock(e)).Select(e => e.EventId).ToArray());
        }
    }

    internal bool ConfirmDeletePreview(DeletePreviewTicket? ticket, out string? errorCode)
    {
        if (ticket is null) { errorCode = "NO_DELETE_PREVIEW"; return false; }
        var role = Shell.CurrentRole;
        bool stopped = IsConfirmedStopped;
        long now = Shell.NowMonoMs;
        lock (_sync)
        {
            if (_viewerRo || role != UserRole.Service) { errorCode = "ROLE_FORBIDDEN"; return false; }
            if (!stopped) { errorCode = "STOPPED_STATE_REQUIRED"; return false; }
            if (ticket.PinnedStoreRevision != _storeRev) { errorCode = "DELETE_PREVIEW_STALE"; return false; }
            if (!_events.Where(e => !IsProtectedNoLock(e)).Select(e => e.EventId)
                .SequenceEqual(ticket.EligibleEventIds, StringComparer.Ordinal))
            { errorCode = "DELETE_SET_CHANGED"; return false; }
            if (_simFail) { errorCode = "STORAGE_TRANSACTION_FAILED"; return false; }
            var delSet = new HashSet<string>(ticket.EligibleEventIds, StringComparer.Ordinal);
            PurgeRecordsNoLock(e => delSet.Contains(e.EventId));
            AddAuditNoLock("DELETE_HISTORY", role.ToString(), now, $"deleted={delSet.Count}");
            ApplyRetentionPruneNoLock(now);
            _storeRev++;
            errorCode = null;
        }
        Shell.RaiseShellChanged();
        return true;
    }

    private bool IsProtectedNoLock(MessageEventRecord r)
        => r.IsActiveCondition || r.IsLatched || !r.IsRead || _popupQueue.Contains(r.EventId);

    private void PromotePopupHeadNoLock(long now)
    {
        if (_popupQueue.Count == 0) { _popupHeadId = null; _popupHeadMs = 0; }
        else if (_popupQueue.Peek() != _popupHeadId) { _popupHeadId = _popupQueue.Peek(); _popupHeadMs = now; }
    }

    private void PutReceiptNoLock(string k, MessageEventRecord v)
    {
        if (!_receipts.ContainsKey(k))
        {
            while (_receipts.Count >= 2048 && _rcpQueue.Count > 0) _receipts.Remove(_rcpQueue.Dequeue());
            _rcpQueue.Enqueue(k);
        }
        _receipts[k] = v;
    }

    private void SetClearedNoLock(string k, long seq)
    {
        if (!_clearedSeq.ContainsKey(k))
        {
            while (_clearedSeq.Count >= 1024 && _clrQueue.Count > 0) _clearedSeq.Remove(_clrQueue.Dequeue());
            _clrQueue.Enqueue(k);
        }
        _clearedSeq[k] = Math.Max(_clearedSeq.GetValueOrDefault(k), seq);
    }

    private void ApplyRetentionPruneNoLock(long now)
    {
        PurgeRecordsNoLock(e => !IsProtectedNoLock(e) && now - e.ReceivedMonoMs > _retDays * 86_400_000L);
        while (_events.Count > _maxRecs && _events.FirstOrDefault(e => !IsProtectedNoLock(e)) is { } old)
            PurgeRecordsNoLock(e => e.EventId == old.EventId);
        _capOverflow = _events.Count > _maxRecs;
    }

    private void PurgeRecordsNoLock(Func<MessageEventRecord, bool> pred)
    {
        var victims = _events.Where(pred).ToArray();
        if (victims.Length == 0) return;
        var vIds = new HashSet<string>(victims.Select(v => v.EventId), StringComparer.Ordinal);
        foreach (var kv in _receipts.Where(kv => vIds.Contains(kv.Value.EventId)).ToArray())
        {
            _receipts.Remove(kv.Key);
            if (!_tombstones.ContainsKey(kv.Key))
            {
                while (_tombstones.Count >= 1024 && _tombQueue.Count > 0) _tombstones.Remove(_tombQueue.Dequeue());
                _tombQueue.Enqueue(kv.Key);
            }
            _tombstones[kv.Key] = kv.Value.PayloadDigest;
        }
        _events.RemoveAll(e => vIds.Contains(e.EventId));
    }

    private void AddAuditNoLock(string act, string role, long now, string sum)
    {
        if (_audit.Count >= 256) _audit.RemoveAt(0);
        _audit.Add(new(act, role, now, sum));
    }

    private static string UtcIso() => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
}
