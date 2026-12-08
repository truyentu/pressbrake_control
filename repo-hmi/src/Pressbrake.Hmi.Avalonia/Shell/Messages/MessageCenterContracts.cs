namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed record MessageIngestRequest(
    string ReceiptId,
    string Code,
    string? Family = null,
    string? Severity = null,
    string? Owner = null,
    string? CycleEffect = null,
    string? RecoveryRequirement = null,
    string? OemReference = null,
    string? TitleVi = null,
    string? TitleEn = null,
    string? DetailVi = null,
    string? DetailEn = null,
    string SourceId = "SIM_SOURCE",
    string? SourceSession = null,
    long SourceSequence = 1,
    string? SourceTimeIso = null,
    bool? IsCondition = null,
    bool? IsLatched = null,
    string? PopupKind = null,
    int BatchCount = 0,
    string? AxisScope = null,
    bool IsMappedCatalogue = true,
    bool IsServerBacked = false,
    string? ServerMessageId = null);

public sealed class MessageEventRecord
{
    public required string EventId { get; init; }
    public required string ReceiptId { get; init; }
    public required string PayloadDigest { get; init; }
    public required string IdentityKey { get; init; }
    public required string Code { get; init; }
    public required string Family { get; init; }
    public required string Severity { get; init; }
    public required string Owner { get; init; }
    public required string CycleEffect { get; init; }
    public required string RecoveryRequirement { get; init; }
    public int CatalogueVersion { get; init; } = 1;
    public string HardwareMapping { get; init; } = "UNVERIFIED";
    public required string OemReference { get; init; }
    public required string TitleVi { get; init; }
    public required string TitleEn { get; init; }
    public required string DetailVi { get; init; }
    public required string DetailEn { get; init; }
    public required string SourceId { get; init; }
    public required string SourceSession { get; init; }
    public long SourceSequence { get; internal set; }
    public string? SourceTimeIso { get; init; }
    public required string ReceiveUtcIso { get; init; }
    public long ReceivedMonoMs { get; init; }
    public string? PartId { get; init; }
    public string? BendId { get; init; }
    public required string ProfileCode { get; init; }
    public required string CallerScreenId { get; init; }
    public string? AxisScope { get; init; }
    public bool IsActiveCondition { get; internal set; }
    public bool IsLatched { get; internal set; }
    public bool IsRead { get; internal set; }
    public string? ReadByRole { get; internal set; }
    public string? ReadUtcIso { get; internal set; }
    public bool IsDurable { get; internal set; }
    public string StorageStatus { get; internal set; } = "RAM_ONLY";
    public string PopupKind { get; init; } = "NONE";
    public int BatchCount { get; init; }
    public bool IsServerBacked { get; init; }
    public string? ServerMessageId { get; init; }
    public long EventVersion { get; internal set; } = 1;
}

public sealed record ResetTicket(
    string TicketId,
    string EventId,
    long PinnedEventVersion,
    long PinnedStoreRevision,
    string PinnedRole,
    string PinnedShellEpoch,
    string SourceId,
    string SourceSession,
    long PinnedSourceSequence,
    long RequestedMonoMs)
{
    public bool Consumed { get; internal set; }
}

public sealed record DeletePreviewTicket(
    long PinnedStoreRevision,
    IReadOnlyList<string> EligibleEventIds);

public sealed record IndexationWizardState(
    string EventId,
    string SourceId,
    string SourceSession,
    long LastSequence,
    string Phase,
    long LastUpdatedMonoMs,
    string CallerScreenId,
    string? PartId,
    string? BendId,
    string ProfileCode,
    long PinnedInputRevision);

public sealed record AdminAuditEntry(
    string Action,
    string Role,
    long MonoMs,
    string Summary);
