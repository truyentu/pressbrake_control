using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Application;

public sealed partial class FileTransferService
{
    private async Task<TransferResult<T>> RunZoneIoAsync<T>(
        Func<CancellationToken, TransferResult<T>> work, CancellationToken callerCt)
    {
        using var timeoutCts = new CancellationTokenSource(_ioTimeoutMs);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(callerCt, timeoutCts.Token);
        var token = linked.Token;
        try
        {
            var ioTask = Task.Factory.StartNew(async () =>
            {
                try
                {
                    if (_ioHook is not null) await _ioHook(token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    return work(token);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    return Fail<T>("TRANSFER_FILE_NOT_FOUND");
                }
                catch (UnauthorizedAccessException)
                {
                    return Fail<T>("TRANSFER_ACCESS_DENIED");
                }
                catch (IOException)
                {
                    return Fail<T>("TRANSFER_IO_ERROR");
                }
            }, token, TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach, TaskScheduler.Default).Unwrap();

            _ = ioTask.ContinueWith(
                static t => _ = t.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            return await ioTask.WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !callerCt.IsCancellationRequested)
        {
            return Fail<T>("TRANSFER_IO_TIMEOUT");
        }
    }

    private bool CheckZoneAndRole(TransferZoneKind zone, UserRole role, out string? root, out string? error)
    {
        root = zone switch
        {
            TransferZoneKind.Local => _localRoot,
            TransferZoneKind.Usb => _usbRoot,
            TransferZoneKind.SmbLan2 => _smbRoot,
            _ => null
        };
        error = root is null
            ? "INVALID_TRANSFER_ZONE"
            : (!Enum.IsDefined(role) || (zone == TransferZoneKind.SmbLan2 && role == UserRole.Operator))
                ? "ROLE_FORBIDDEN"
                : null;
        return error is not null;
    }

    private static string? ValidateZonePath(
        string zoneRoot, string? relativeFileName, out string fullPath, out string[] segments)
    {
        fullPath = string.Empty;
        segments = [];
        if (string.IsNullOrWhiteSpace(relativeFileName)) return "INVALID_TRANSFER_FILE_NAME";
        if (relativeFileName[0] is '/' or '\\' ||
            relativeFileName.Contains(':') ||
            Path.IsPathRooted(relativeFileName))
            return "PATH_TRAVERSAL_REJECTED";

        segments = relativeFileName.Split(['/', '\\']);
        foreach (var s in segments)
            if (s is "." or "..") return "PATH_TRAVERSAL_REJECTED";
        foreach (var s in segments)
            if (!ValidatePortableName(s, 128, out _)) return "INVALID_TRANSFER_FILE_NAME";
        if (!HasAllowedExtension(segments[^1])) return "EXTENSION_NOT_ALLOWED";

        fullPath = Path.GetFullPath(Path.Combine(zoneRoot, Path.Combine(segments)));
        return fullPath.StartsWith(WithSep(zoneRoot), PathCmp) && !string.Equals(fullPath, zoneRoot, PathCmp)
            ? null
            : "PATH_TRAVERSAL_REJECTED";
    }

    private string? CheckReparseChain(string zoneRoot, ReadOnlySpan<string> segments)
    {
        if (HasReparse(new DirectoryInfo(zoneRoot))) return "SYMLINK_REPARSE_REJECTED";
        string cur = zoneRoot;
        for (int i = 0; i < segments.Length; i++)
        {
            cur = Path.Combine(cur, segments[i]);
            var di = new DirectoryInfo(cur);
            if (HasReparse(di) || HasReparse(new FileInfo(cur))) return "SYMLINK_REPARSE_REJECTED";
            if (i == segments.Length - 1 && di.Exists) return "INVALID_TRANSFER_FILE_NAME";
        }
        return null;
    }

    private bool HasReparse(FileSystemInfo fsi)
    {
        try { if (fsi.LinkTarget is not null) return true; } catch { }
        try
        {
            var a = _attrReader(fsi);
            return a != (FileAttributes)(-1) && (a & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return false;
        }
    }

    internal static bool ValidatePortableName(string? raw, int maxRunes, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw) || raw != raw.Trim() ||
            raw[0] == '.' || raw[^1] == '.' ||
            !ValidateRunes(raw, maxRunes, true, out normalized))
            return false;
        int dot = normalized.IndexOf('.');
        string baseStem = dot >= 0 ? normalized[..dot] : normalized;
        return baseStem.Length > 0 && !DosReserved.Contains(baseStem);
    }

    internal static bool ValidateRunes(string? raw, int maxRunes, bool forbidPathChars, out string normalized)
    {
        normalized = string.Empty;
        string src = raw ?? string.Empty;
        for (int i = 0; i < src.Length; i++)
        {
            if (char.IsSurrogate(src[i]) &&
                !(char.IsHighSurrogate(src[i]) && i + 1 < src.Length && char.IsLowSurrogate(src[++i])))
                return false;
        }
        try { normalized = src.Normalize(NormalizationForm.FormC); }
        catch (ArgumentException) { return false; }

        int runes = 0;
        foreach (var r in normalized.EnumerateRunes())
        {
            if (++runes > maxRunes || r.Value <= 0x1F || r.Value == 0x7F ||
                r.Value is >= 0x202A and <= 0x202E ||
                r.Value is >= 0x2066 and <= 0x2069 ||
                (forbidPathChars && r.Value is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|'))
                return false;
        }
        return true;
    }

    private static string SafeFormC(string s)
    {
        try { return s.Normalize(NormalizationForm.FormC); }
        catch (ArgumentException) { return s; }
    }

    private static bool HasAllowedExtension(string leaf)
        => AllowedExtensions.Any(ext => leaf.Length > ext.Length && leaf.EndsWith(ext, StringComparison.OrdinalIgnoreCase));

    private static bool TryProfileCode(MachineProfileKind kind, out string code)
    {
        code = kind == MachineProfileKind.SingleY ? "Y" : kind == MachineProfileKind.DualY1Y2 ? "Y1Y2" : string.Empty;
        return code.Length > 0;
    }

    private static string NormRoot(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));

    private static string WithSep(string p)
        => p.EndsWith(Path.DirectorySeparatorChar) ? p : p + Path.DirectorySeparatorChar;

    private static bool RootsOverlap(string a, string b)
        => string.Equals(a, b, PathCmp) || a.StartsWith(WithSep(b), PathCmp) || b.StartsWith(WithSep(a), PathCmp);

    internal static string Sha256Utf8(string s) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static string ToJson<T>(T value) => JsonSerializer.Serialize(value, StrictJson);

    private static JsonSerializerOptions CreateStrictJson()
    {
        var o = new JsonSerializerOptions(ContractJson.DefaultOptions)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        o.MakeReadOnly(populateMissingResolver: true);
        return o;
    }
}
