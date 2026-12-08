using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Application;

public sealed record TransferZoneRoots(string LocalRoot, string UsbRoot, string SmbLan2Root);

public sealed record TransferZoneFileDto(string FileName, long SizeBytes);

public sealed record TransferResult<T>(bool Succeeded, string? ErrorCode, T? Value)
{
    public static TransferResult<T> Ok(T value) => new(true, null, value);
    public static TransferResult<T> Fail(string errorCode) => new(false, errorCode, default);
}

public enum TransferConflictAction
{
    Unresolved = 0,
    Skip = 1,
    Rename = 2,
    Overwrite = 3
}

public sealed record TransferConflictDecision(TransferConflictAction Action, string? NewName = null);

public sealed record PartDependencyPin(long MaterialRevision, long PunchRevision, long DieRevision);

public sealed record TransferLibraryState(
    MachineProfileKind ProfileKind,
    IReadOnlyList<PartProgramDto> Parts,
    IReadOnlyList<PunchDto> Punches,
    IReadOnlyList<DieDto> Dies,
    IReadOnlyList<MaterialDto> Materials,
    string? ActivePartId = null,
    bool ReferenceIndexComplete = true,
    IReadOnlyDictionary<string, PartDependencyPin>? PinnedPartRevisions = null);

public sealed record TransferExportRequest(
    TransferZoneKind Zone,
    UserRole Role,
    string PackageName,
    TransferLibraryState Library,
    IReadOnlyList<string> SelectedKeys,
    bool IncludeDependenciesConsent = false,
    string Comment = "");

public sealed record TransferItemDescriptor(
    string Key,
    string Kind,
    string SourceId,
    string Name,
    long Revision,
    string? Profile,
    string Path,
    long SizeBytes,
    string Sha256Hex,
    IReadOnlyList<string> Deps);

public sealed record TransferPackageEntry(string Path, string PayloadJson);

public sealed record TransferPackageEnvelope(
    TransferManifestDto Manifest,
    string Unit,
    string Profile,
    string Purpose,
    string Comment,
    IReadOnlyList<TransferItemDescriptor> Items,
    IReadOnlyList<TransferPackageEntry> Entries);

public sealed record TransferImportRequest(
    TransferZoneKind Zone,
    UserRole Role,
    string RelativeFileName,
    TransferLibraryState TargetLibrary,
    IReadOnlyList<string>? SelectedKeys = null,
    IReadOnlyDictionary<string, TransferConflictDecision>? ConflictDecisions = null);

public sealed record TransferImportItemReceipt(string SourceKey, string? LocalId, string Action);

public sealed record TransferImportOutcome(
    TransferManifestDto Manifest,
    TransferLibraryState UpdatedLibrary,
    IReadOnlyList<TransferImportItemReceipt> Receipts);
