using System.Collections.ObjectModel;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Domain;
using Pressbrake.Storage.Sqlite;

namespace Pressbrake.Application;

public sealed class ActiveHmiLeaseManager(int heartbeatTimeoutMs = IpcProtocolV1.HeartbeatTimeoutMs)
{
    private sealed record LeaseEntry(string LeaseId, string ClientInstanceId, long LastHeartbeatMonoMs, int InFlightCount = 0);
    private readonly object _sync = new();
    private readonly int _timeoutMs = heartbeatTimeoutMs > 0 ? heartbeatTimeoutMs : throw new ArgumentOutOfRangeException(nameof(heartbeatTimeoutMs));
    private LeaseEntry? _active;

    public HandshakeResponse NegotiateHandshake(HandshakeRequest? request, long nowMonoMs, string currentBootId, long currentSnapshotRevision, Func<string> buildSnapshotJson, Func<IReadOnlyList<OperationReceipt>> getPendingOps)
    {
        ArgumentNullException.ThrowIfNull(buildSnapshotJson);
        return NegotiateHandshake(request, nowMonoMs, currentBootId, () => currentSnapshotRevision, () => (currentSnapshotRevision, buildSnapshotJson()), getPendingOps);
    }

    public HandshakeResponse NegotiateHandshake(HandshakeRequest? request, long nowMonoMs, string currentBootId, Func<long> getRevision, Func<(long Revision, string Json)> captureSnapshot, Func<IReadOnlyList<OperationReceipt>> getPendingOps)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentBootId); ArgumentNullException.ThrowIfNull(getRevision); ArgumentNullException.ThrowIfNull(captureSnapshot); ArgumentNullException.ThrowIfNull(getPendingOps);
        var compat = ProtocolVersion.CheckCompatibility(ProtocolVersion.Current, request?.Protocol);
        if (!compat.IsCompatible || request is null) return Reject(compat.RejectionCode ?? ProtocolVersion.MismatchRejectionCode, currentBootId, getRevision());
        if (string.IsNullOrWhiteSpace(request.ClientInstanceId)) return Reject("INVALID_CLIENT_INSTANCE_ID", currentBootId, getRevision());
        lock (_sync)
        {
            if (_active is not null && IsWithinWindow(_active, nowMonoMs) && !string.Equals(_active.ClientInstanceId, request.ClientInstanceId, StringComparison.Ordinal))
                return Reject(IpcProtocolV1.ActiveLeaseBusyCode, currentBootId, getRevision());
            _active = new LeaseEntry($"lease-{Guid.NewGuid():N}", request.ClientInstanceId, nowMonoMs);
            var (rev, snapJson) = captureSnapshot();
            return new HandshakeResponse(true, null, ProtocolVersion.Current, _active.LeaseId, currentBootId, rev, snapJson, getPendingOps());
        }
    }

    public HeartbeatPong? ProcessHeartbeat(HeartbeatPing? ping, long nowMonoMs, string currentBootId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentBootId);
        lock (_sync)
        {
            if (_active is not null && !IsWithinWindow(_active, nowMonoMs)) _active = null;
            if (ping is null || string.IsNullOrWhiteSpace(ping.LeaseId) || _active is null || !string.Equals(_active.LeaseId, ping.LeaseId, StringComparison.Ordinal)) return null;
            _active = _active with { LastHeartbeatMonoMs = nowMonoMs };
            return new HeartbeatPong(ping.LeaseId, nowMonoMs, currentBootId);
        }
    }

    public bool IsValidActiveLease(string? leaseId, long nowMonoMs)
    {
        lock (_sync)
        {
            if (_active is not null && !IsWithinWindow(_active, nowMonoMs)) { _active = null; return false; }
            return _active is not null && !string.IsNullOrWhiteSpace(leaseId) && string.Equals(_active.LeaseId, leaseId, StringComparison.Ordinal);
        }
    }

    public bool TouchActiveLease(string? leaseId, long nowMonoMs)
    {
        lock (_sync)
        {
            if (_active is null || nowMonoMs < _active.LastHeartbeatMonoMs) return false;
            if (!IsWithinWindow(_active, nowMonoMs)) { _active = null; return false; }
            if (string.IsNullOrWhiteSpace(leaseId) || !string.Equals(_active.LeaseId, leaseId, StringComparison.Ordinal))
                return false;
            _active = _active with { LastHeartbeatMonoMs = nowMonoMs };
            return true;
        }
    }

    public bool BeginValidatedCommand(string? leaseId, long nowMonoMs)
    {
        lock (_sync)
        {
            if (_active is not null && !IsWithinWindow(_active, nowMonoMs)) { _active = null; return false; }
            if (_active is null || string.IsNullOrWhiteSpace(leaseId) || !string.Equals(_active.LeaseId, leaseId, StringComparison.Ordinal))
                return false;
            _active = _active with { LastHeartbeatMonoMs = nowMonoMs, InFlightCount = _active.InFlightCount + 1 };
            return true;
        }
    }

    public void EndValidatedCommand(string? leaseId, long nowMonoMs)
    {
        if (string.IsNullOrWhiteSpace(leaseId)) return;
        lock (_sync)
        {
            if (_active is null || !string.Equals(_active.LeaseId, leaseId, StringComparison.Ordinal))
                return;
            _active = _active with
            {
                LastHeartbeatMonoMs = Math.Max(_active.LastHeartbeatMonoMs, nowMonoMs),
                InFlightCount = Math.Max(0, _active.InFlightCount - 1)
            };
        }
    }

    public void ReleaseLease(string leaseId) { if (!string.IsNullOrWhiteSpace(leaseId)) lock (_sync) if (_active is not null && string.Equals(_active.LeaseId, leaseId, StringComparison.Ordinal)) _active = null; }
    private bool IsWithinWindow(LeaseEntry l, long now) => now >= l.LastHeartbeatMonoMs && (l.InFlightCount > 0 || (ulong)(now - l.LastHeartbeatMonoMs) <= (ulong)_timeoutMs);
    private static HandshakeResponse Reject(string code, string bootId, long rev) => new(false, code, ProtocolVersion.Current, null, bootId, rev, null, []);
}

public sealed class OwnerRegistry
{
    public const string PartOwner = "PART", PunchLibOwner = "PUNCH_LIB", DieLibOwner = "DIE_LIB", MaterialLibOwner = "MATERIAL_LIB", ParametersOwner = "PARAMETERS";
    private static readonly string[] OrderedOwners = [PartOwner, PunchLibOwner, DieLibOwner, MaterialLibOwner, ParametersOwner];
    private readonly object _sync = new();
    private readonly HashSet<string> _dirty = new(StringComparer.Ordinal);

    public void SetDirty(string ownerId, bool isDirty) { RequireValidOwner(ownerId); lock (_sync) { if (isDirty) _dirty.Add(ownerId); else _dirty.Remove(ownerId); } }
    public bool IsDirty(string ownerId) { RequireValidOwner(ownerId); lock (_sync) return _dirty.Contains(ownerId); }
    public IReadOnlyList<string> GetDirtyOwners() { lock (_sync) return _dirty.Count == 0 ? ReadOnlyCollection<string>.Empty : OrderedOwners.Where(_dirty.Contains).ToArray().AsReadOnly(); }
    private static void RequireValidOwner(string? ownerId) { if (string.IsNullOrWhiteSpace(ownerId) || !OrderedOwners.Contains(ownerId, StringComparer.Ordinal)) throw new DomainException("INVALID_OWNER_ID", $"Unsupported owner '{ownerId}'."); }
}

public sealed class OperationJournal(int maxEntries = OperationJournal.MaxEntries)
{
    public const int MaxEntries = 512;
    private readonly object _sync = new();
    private readonly int _capacity = maxEntries > 0 ? maxEntries : throw new ArgumentOutOfRangeException(nameof(maxEntries));
    private readonly Dictionary<string, OperationReceipt> _pending = new(StringComparer.Ordinal), _reconciled = new(StringComparer.Ordinal);
    private readonly Queue<string> _pendingOrder = new(), _reconciledOrder = new();

    public void MarkUnknown(OperationReceipt receipt)
    {
        RequireReceipt(receipt);
        var norm = receipt.Outcome is OperationOutcome.Unknown or OperationOutcome.Requested ? receipt : receipt with { Outcome = OperationOutcome.Unknown, NewRevision = null };
        lock (_sync)
        {
            _reconciled.Remove(norm.Token);
            if (!_pending.ContainsKey(norm.Token)) { while (_pending.Count >= _capacity && _pendingOrder.Count > 0) _pending.Remove(_pendingOrder.Dequeue()); _pendingOrder.Enqueue(norm.Token); }
            _pending[norm.Token] = norm;
        }
    }

    public void RecordTerminal(OperationReceipt receipt) { RequireReceipt(receipt); lock (_sync) { RemovePendingNoLock(receipt.Token); StoreReconciledNoLock(receipt); } }
    public IReadOnlyList<OperationReceipt> GetPendingOperations() { lock (_sync) return _pending.Count == 0 ? ReadOnlyCollection<OperationReceipt>.Empty : _pendingOrder.Where(_pending.ContainsKey).Select(t => _pending[t]).ToArray().AsReadOnly(); }
    internal bool TryGetPending(string token, out OperationReceipt? receipt) { lock (_sync) return _pending.TryGetValue(token, out receipt); }
    internal bool TryGetReconciled(string token, out OperationReceipt? receipt) { lock (_sync) return _reconciled.TryGetValue(token, out receipt); }

    public OperationReceipt? ResolveFromStorage(SqliteAtomicStore store, string token)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (string.IsNullOrWhiteSpace(token)) return null;
        var persisted = store.InspectOperation(token);
        lock (_sync)
        {
            if (persisted is { } p) { RemovePendingNoLock(token); _reconciled.Remove(token); return p.Receipt; }
            if (!_pending.TryGetValue(token, out var pending)) return _reconciled.GetValueOrDefault(token);
            RemovePendingNoLock(token);
            return StoreReconciledNoLock(new OperationReceipt(token, OperationOutcome.NotCommitted, pending.ExpectedRevision, null, pending.RequestDigest));
        }
    }

    private OperationReceipt StoreReconciledNoLock(OperationReceipt receipt)
    {
        if (!_reconciled.ContainsKey(receipt.Token)) { while (_reconciled.Count >= _capacity && _reconciledOrder.Count > 0) _reconciled.Remove(_reconciledOrder.Dequeue()); _reconciledOrder.Enqueue(receipt.Token); }
        return _reconciled[receipt.Token] = receipt;
    }

    private void RemovePendingNoLock(string token)
    {
        if (!_pending.Remove(token)) return;
        for (int i = 0, n = _pendingOrder.Count; i < n; i++) { var cur = _pendingOrder.Dequeue(); if (!string.Equals(cur, token, StringComparison.Ordinal) && _pending.ContainsKey(cur)) _pendingOrder.Enqueue(cur); }
    }

    private static void RequireReceipt(OperationReceipt receipt) { ArgumentNullException.ThrowIfNull(receipt); if (string.IsNullOrWhiteSpace(receipt.Token)) throw new ArgumentException("Token is required.", nameof(receipt)); }
}
