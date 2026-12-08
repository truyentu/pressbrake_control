using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Application;

public sealed partial class FileTransferService
{
    public const string RequiredSchemaVersion = "PB_TRANSFER_FIXTURE/1";
    public const long MaxRawFileBytes = 10L * 1024L * 1024L;
    public const int MaxPackageItems = 64;
    public const int MaxPackageEntryBytes = 128 * 1024;
    public const int MaxPackageTotalBytes = 2 * 1024 * 1024;

    private static readonly string[] AllowedExtensions = [".pbpart.json", ".pblib.json", ".pbcfg.json", ".dxf"];
    private static readonly HashSet<string> RestrictedGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        "parameters", "machine-config", "backups", "backup", "logs",
        "traces", "offline-full", "user-config", "screenshots", "parameter-pictures"
    };
    private static readonly HashSet<string> DosReserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };
    private static readonly Regex KeyRegex = new("^[A-Za-z0-9_-]{1,160}$", RegexOptions.CultureInvariant);
    private static readonly StringComparison PathCmp =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    internal static readonly JsonSerializerOptions StrictJson = CreateStrictJson();

    private readonly string _localRoot;
    private readonly string _usbRoot;
    private readonly string _smbRoot;
    private readonly int _ioTimeoutMs;
    private readonly Func<CancellationToken, Task>? _ioHook;
    private readonly Func<FileSystemInfo, FileAttributes> _attrReader;

    public FileTransferService(
        TransferZoneRoots roots,
        int ioTimeoutMs = 3_000,
        Func<CancellationToken, Task>? ioHook = null,
        Func<FileSystemInfo, FileAttributes>? attributeReader = null)
    {
        ArgumentNullException.ThrowIfNull(roots);
        if (string.IsNullOrWhiteSpace(roots.LocalRoot) ||
            string.IsNullOrWhiteSpace(roots.UsbRoot) ||
            string.IsNullOrWhiteSpace(roots.SmbLan2Root))
            throw new ArgumentException("All zone roots required.", nameof(roots));
        if (ioTimeoutMs < 10)
            throw new ArgumentOutOfRangeException(nameof(ioTimeoutMs));

        _localRoot = NormRoot(roots.LocalRoot);
        _usbRoot = NormRoot(roots.UsbRoot);
        _smbRoot = NormRoot(roots.SmbLan2Root);
        if (RootsOverlap(_localRoot, _usbRoot) ||
            RootsOverlap(_localRoot, _smbRoot) ||
            RootsOverlap(_usbRoot, _smbRoot))
            throw new ArgumentException("Zone roots must be isolated.", nameof(roots));

        _ioTimeoutMs = ioTimeoutMs;
        _ioHook = ioHook;
        _attrReader = attributeReader ?? (static fsi => fsi.Attributes);
    }

    public static string MakePartKey(string partId) => "PART_" + partId;
    public static string MakePunchKey(string punchId) => "PUNCH_" + punchId;
    public static string MakeDieKey(string dieId) => "DIE_" + dieId;
    public static string MakeMaterialKey(string materialId) => "MATERIAL_" + materialId;
    private static TransferResult<T> Fail<T>(string code) => TransferResult<T>.Fail(code);
    private static TransferResult<T> Ok<T>(T value) => TransferResult<T>.Ok(value);

    public Task<TransferResult<IReadOnlyList<TransferZoneFileDto>>> ListZoneFilesAsync(
        TransferZoneKind zone, UserRole role, CancellationToken ct = default)
    {
        if (CheckZoneAndRole(zone, role, out string? root, out string? err))
            return Task.FromResult(Fail<IReadOnlyList<TransferZoneFileDto>>(err!));
        return RunZoneIoAsync<IReadOnlyList<TransferZoneFileDto>>(token =>
        {
            var rootDir = new DirectoryInfo(root!);
            if (!rootDir.Exists) return Ok<IReadOnlyList<TransferZoneFileDto>>([]);
            if (HasReparse(rootDir)) return Fail<IReadOnlyList<TransferZoneFileDto>>("SYMLINK_REPARSE_REJECTED");
            var files = new List<TransferZoneFileDto>();
            foreach (var fi in rootDir.EnumerateFiles())
            {
                token.ThrowIfCancellationRequested();
                if (HasAllowedExtension(fi.Name) && !HasReparse(fi))
                    files.Add(new(fi.Name, fi.Length));
            }
            files.Sort((a, b) => string.CompareOrdinal(a.FileName, b.FileName));
            return Ok<IReadOnlyList<TransferZoneFileDto>>(files);
        }, ct);
    }

    public Task<TransferResult<byte[]>> ReadRawZoneFileAsync(
        TransferZoneKind zone, string relativeFileName, UserRole role, CancellationToken ct = default)
    {
        if (CheckZoneAndRole(zone, role, out string? root, out string? gateErr))
            return Task.FromResult(Fail<byte[]>(gateErr!));
        if (ValidateZonePath(root!, relativeFileName, out string fullPath, out string[] segs) is { } pathErr)
            return Task.FromResult(Fail<byte[]>(pathErr));
        return RunZoneIoAsync<byte[]>(token =>
        {
            if (CheckReparseChain(root!, segs) is { } repErr) return Fail<byte[]>(repErr);
            var fi = new FileInfo(fullPath);
            if (!fi.Exists) return Fail<byte[]>("TRANSFER_FILE_NOT_FOUND");
            if (fi.Length > MaxRawFileBytes) return Fail<byte[]>("FILE_SIZE_LIMIT_EXCEEDED");
            using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (fs.Length > MaxRawFileBytes) return Fail<byte[]>("FILE_SIZE_LIMIT_EXCEEDED");
            using var ms = new MemoryStream((int)Math.Min(fs.Length, MaxRawFileBytes));
            byte[] buf = new byte[16 * 1024];
            int read;
            while ((read = fs.Read(buf, 0, buf.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                if (ms.Length + read > MaxRawFileBytes) return Fail<byte[]>("FILE_SIZE_LIMIT_EXCEEDED");
                ms.Write(buf, 0, read);
            }
            return Ok(ms.ToArray());
        }, ct);
    }

    public async Task<TransferResult<DxfImportedProfile>> ImportDxfFromZoneAsync(
        TransferZoneKind zone, string relativeFileName, UserRole role, CancellationToken ct = default)
    {
        if (CheckZoneAndRole(zone, role, out string? root, out string? gateErr))
            return Fail<DxfImportedProfile>(gateErr!);
        if (role == UserRole.Operator) return Fail<DxfImportedProfile>("ROLE_FORBIDDEN");
        if (ValidateZonePath(root!, relativeFileName, out _, out _) is { } pathErr)
            return Fail<DxfImportedProfile>(pathErr);
        if (!relativeFileName.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase))
            return Fail<DxfImportedProfile>("EXTENSION_NOT_ALLOWED");
        var raw = await ReadRawZoneFileAsync(zone, relativeFileName, role, ct).ConfigureAwait(false);
        if (!raw.Succeeded) return Fail<DxfImportedProfile>(raw.ErrorCode!);
        var dxf = DxfProfileImporter.Parse(Encoding.UTF8.GetString(raw.Value!));
        return dxf.Succeeded ? Ok(dxf.Profile!) : Fail<DxfImportedProfile>(dxf.ErrorCode!);
    }

    public async Task<TransferResult<TransferPackageEnvelope>> InspectPackageAsync(
        TransferZoneKind zone, string relativeFileName, UserRole role,
        MachineProfileKind? expectedProfile = null, CancellationToken ct = default)
    {
        var res = await ReadAndParsePackageAsync(zone, relativeFileName, role, expectedProfile, ct)
            .ConfigureAwait(false);
        return res.Succeeded ? Ok(res.Value!.Envelope) : Fail<TransferPackageEnvelope>(res.ErrorCode!);
    }

    internal bool LocalFileExistsNoThrow(string fileName)
    {
        try
        {
            return ValidateZonePath(_localRoot, fileName, out string fullPath, out _) is null && File.Exists(fullPath);
        }
        catch
        {
            return false;
        }
    }

    internal Task<TransferResult<bool>> WriteLocalConfigArtifactAsync(
        string fileName, byte[] bytes, CancellationToken ct = default)
    {
        if (ValidateZonePath(_localRoot, fileName, out string fullPath, out string[] segs) is { } err)
            return Task.FromResult(Fail<bool>(err));
        if (!fileName.EndsWith(".pbcfg.json", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(Fail<bool>("EXTENSION_NOT_ALLOWED"));
        return WriteAtomicExclusiveAsync(_localRoot, segs, fullPath, bytes, true, ct);
    }

    private Task<TransferResult<T>> WriteAtomicExclusiveAsync<T>(
        string root, string[] segs, string finalPath, byte[] bytes, T okValue, CancellationToken ct)
        => RunZoneIoAsync<T>(token =>
        {
            if (CheckReparseChain(root, segs) is { } repErr) return Fail<T>(repErr);
            if (File.Exists(finalPath)) return Fail<T>("PACKAGE_ALREADY_EXISTS");
            string dir = Path.GetDirectoryName(finalPath)!;
            Directory.CreateDirectory(dir);
            string stagingPath = Path.Combine(dir, $".staging.{Guid.NewGuid():N}.tmp");
            using (var fs = new FileStream(stagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                token.ThrowIfCancellationRequested();
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }
            try
            {
                File.Move(stagingPath, finalPath, overwrite: false);
            }
            catch (IOException)
            {
                return Fail<T>(File.Exists(finalPath) ? "PACKAGE_ALREADY_EXISTS" : "TRANSFER_IO_ERROR");
            }
            return Ok(okValue);
        }, ct);
}
