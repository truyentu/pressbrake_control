using System.Net;
using System.Net.Sockets;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Transport.Smc606Modbus;

public sealed record ModbusTcpClientOptions(
    IPEndPoint Endpoint,
    byte UnitId = (byte)Smc606ContractConstants.ModbusStationId,
    bool HardwareAuthorized = false,
    int ConnectTimeoutMs = 1000,
    int IoTimeoutMs = 1000)
{
    public IPEndPoint Endpoint { get; init; } = Endpoint ?? throw new ArgumentNullException(nameof(Endpoint));
    public int ConnectTimeoutMs { get; init; } = ConnectTimeoutMs >= 10
        ? ConnectTimeoutMs : throw new ArgumentOutOfRangeException(nameof(ConnectTimeoutMs), "Must be >= 10 ms.");
    public int IoTimeoutMs { get; init; } = IoTimeoutMs >= 10
        ? IoTimeoutMs : throw new ArgumentOutOfRangeException(nameof(IoTimeoutMs), "Must be >= 10 ms.");
}

public sealed record Smc606AtomicSnapshot(int[] SystemHeaderDints, int[] AxisTelemetryDints, int FrameSequence);

public sealed class ModbusTcpClient : IAsyncDisposable
{
    public const int AtomicHeaderDintCount = Smc606RegisterMap.DdsPlcMonoMs + 1;
    public const int AtomicAxisAndTailDintCount =
        (Smc606RegisterMap.DdsTelemetryFrameSeqTail - Smc606RegisterMap.AxisTelemetryStartDds) + 1;

    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private ushort _nextTxId;
    private bool _disposed;

    public ModbusTcpClient(ModbusTcpClientOptions options)
        => Options = options ?? throw new ArgumentNullException(nameof(options));

    public ModbusTcpClientOptions Options { get; }
    public bool IsConnected => _tcp is { Connected: true } && _stream is not null;

    public static bool IsLoopbackEndpoint(IPEndPoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        IPAddress addr = endpoint.Address.IsIPv4MappedToIPv6 ? endpoint.Address.MapToIPv4() : endpoint.Address;
        return IPAddress.IsLoopback(addr);
    }

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        ThrowIfDisposed();
        if (!Options.HardwareAuthorized && !IsLoopbackEndpoint(Options.Endpoint))
            throw new ModbusTcpException(ModbusTcpException.HardwareNotAuthorized,
                $"Non-loopback endpoint '{Options.Endpoint}' forbidden while hardware_authorized=false.");

        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            CloseSocketNoLock();
            var tcp = new TcpClient(Options.Endpoint.AddressFamily) { NoDelay = true };
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(Options.ConnectTimeoutMs);
            try
            {
                await tcp.ConnectAsync(Options.Endpoint.Address, Options.Endpoint.Port, timeoutCts.Token).ConfigureAwait(false);
                _tcp = tcp;
                _stream = tcp.GetStream();
            }
            catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
            {
                tcp.Dispose();
                throw new ModbusTcpException(ModbusTcpException.Timeout,
                    $"Timed out connecting to {Options.Endpoint} after {Options.ConnectTimeoutMs} ms.", innerException: ex);
            }
            catch (Exception ex) when (ex is SocketException or IOException)
            {
                tcp.Dispose();
                throw new ModbusTcpException(ModbusTcpException.Disconnected,
                    $"Failed connecting to {Options.Endpoint}: {ex.Message}", innerException: ex);
            }
        }
        finally { _ioLock.Release(); }
    }

    public async Task DisconnectAsync()
    {
        if (_disposed) return;
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try { CloseSocketNoLock(); }
        finally { _ioLock.Release(); }
    }

    public async Task<int[]> ReadDintsAsync(int startDds, int count, CancellationToken ct = default)
    {
        ThrowIfDisposed(); ValidateDdsRange(startDds, count);
        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try { ThrowIfDisposed(); return await ReadDintsNoLockAsync(startDds, count, ct).ConfigureAwait(false); }
        finally { _ioLock.Release(); }
    }

    public async Task WriteDintsAsync(int startDds, ReadOnlyMemory<int> values, CancellationToken ct = default)
    {
        ThrowIfDisposed(); ValidateDdsRange(startDds, values.Length);
        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try { ThrowIfDisposed(); await WriteDintsNoLockAsync(startDds, values, ct).ConfigureAwait(false); }
        finally { _ioLock.Release(); }
    }

    public async Task<Smc606AtomicSnapshot> ReadAtomicSnapshotAsync(int maxAttempts = 3, CancellationToken ct = default)
    {
        ThrowIfDisposed();
        if (maxAttempts < 1)
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), maxAttempts, "maxAttempts must be >= 1.");

        await _ioLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                int[] header = await ReadDintsNoLockAsync(0, AtomicHeaderDintCount, ct).ConfigureAwait(false);
                if (header[Smc606RegisterMap.DdsMagicHeader] != Smc606RegisterMap.MagicHeaderValue)
                    throw new ModbusTcpException(ModbusTcpException.MagicHeaderMismatch,
                        $"Unexpected MagicHeader 0x{header[Smc606RegisterMap.DdsMagicHeader]:X8}.");

                uint remoteCrc = unchecked((uint)header[Smc606RegisterMap.DdsSchemaFingerprintCrc32]);
                if (remoteCrc != Smc606RegisterMap.SchemaFingerprintCrc32)
                    throw new ModbusTcpException(ModbusTcpException.SchemaFingerprintMismatch,
                        $"SchemaFingerprintCrc32 mismatch: expected 0x{Smc606RegisterMap.SchemaFingerprintCrc32:X8}, got 0x{remoteCrc:X8}.");

                int[] axisAndTail = await ReadDintsNoLockAsync(
                    Smc606RegisterMap.AxisTelemetryStartDds, AtomicAxisAndTailDintCount, ct).ConfigureAwait(false);
                int seqHead = header[Smc606RegisterMap.DdsTelemetryFrameSeqHead];
                int seqTail = axisAndTail[AtomicAxisAndTailDintCount - 1];
                if (seqHead == seqTail)
                    return new Smc606AtomicSnapshot(header, axisAndTail[..(AtomicAxisAndTailDintCount - 1)], seqHead);
            }
            throw new ModbusTcpException(ModbusTcpException.TelemetryTornFrame,
                $"Telemetry frame remained torn after {maxAttempts} consecutive attempts.");
        }
        finally { _ioLock.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        await _ioLock.WaitAsync().ConfigureAwait(false);
        try { _disposed = true; CloseSocketNoLock(); }
        finally { _ioLock.Release(); _ioLock.Dispose(); }
    }

    private async Task<int[]> ReadDintsNoLockAsync(int startDds, int count, CancellationToken ct)
    {
        int[] result = new int[count];
        for (int offset = 0; offset < count;)
        {
            int chunk = Math.Min(DintRegisterCodec.MaxDintsPerFrame, count - offset);
            ushort wordOffset = (ushort)Smc606RegisterMap.DdsToModbusWordOffset0(startDds + offset);
            ushort txId = NextTxId();
            byte[] req = DintRegisterCodec.BuildReadHoldingRegistersRequest(txId, Options.UnitId, wordOffset, (ushort)(chunk * 2));
            byte[] pdu = await ExchangePduNoLockAsync(req, txId, ct).ConfigureAwait(false);
            Array.Copy(DintRegisterCodec.ParseReadHoldingRegistersResponse(pdu, chunk), 0, result, offset, chunk);
            offset += chunk;
        }
        return result;
    }

    private async Task WriteDintsNoLockAsync(int startDds, ReadOnlyMemory<int> values, CancellationToken ct)
    {
        for (int offset = 0; offset < values.Length;)
        {
            int chunk = Math.Min(DintRegisterCodec.MaxDintsPerFrame, values.Length - offset);
            ushort wordOffset = (ushort)Smc606RegisterMap.DdsToModbusWordOffset0(startDds + offset);
            ushort txId = NextTxId();
            byte[] req = DintRegisterCodec.BuildWriteMultipleRegistersRequest(
                txId, Options.UnitId, wordOffset, values.Span.Slice(offset, chunk));
            byte[] pdu = await ExchangePduNoLockAsync(req, txId, ct).ConfigureAwait(false);
            DintRegisterCodec.ParseWriteMultipleRegistersResponse(pdu, wordOffset, (ushort)(chunk * 2));
            offset += chunk;
        }
    }

    private async Task<byte[]> ExchangePduNoLockAsync(byte[] request, ushort expectedTxId, CancellationToken ct)
    {
        NetworkStream stream = _stream ?? throw new ModbusTcpException(
            ModbusTcpException.Disconnected, "Modbus TCP client is not connected.");
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(Options.IoTimeoutMs);
        try
        {
            await stream.WriteAsync(request, timeoutCts.Token).ConfigureAwait(false);
            byte[] hdr = new byte[DintRegisterCodec.MbapHeaderBytes];
            await ReadExactAsync(stream, hdr, timeoutCts.Token).ConfigureAwait(false);
            int pduLen = DintRegisterCodec.ParseMbapHeader(hdr, expectedTxId, Options.UnitId);
            byte[] pdu = new byte[pduLen];
            await ReadExactAsync(stream, pdu, timeoutCts.Token).ConfigureAwait(false);
            return pdu;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            CloseSocketNoLock();
            throw new ModbusTcpException(ModbusTcpException.Timeout,
                $"Modbus TCP I/O timed out after {Options.IoTimeoutMs} ms.", innerException: ex);
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            CloseSocketNoLock();
            throw new ModbusTcpException(ModbusTcpException.Disconnected,
                $"Modbus TCP socket error: {ex.Message}", innerException: ex);
        }
        catch (ModbusTcpException ex) when (ex.ModbusExceptionCodeByte is null)
        {
            CloseSocketNoLock();
            throw;
        }
    }

    private static async Task ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int readTotal = 0;
        while (readTotal < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(readTotal), ct).ConfigureAwait(false);
            if (n <= 0)
                throw new ModbusTcpException(ModbusTcpException.Disconnected,
                    $"Unexpected EOF after {readTotal}/{buffer.Length} bytes.");
            readTotal += n;
        }
    }

    private static void ValidateDdsRange(int startDds, int count)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "Register count must be >= 1.");
        _ = Smc606RegisterMap.DdsToModbusWordOffset0(startDds);
        _ = Smc606RegisterMap.DdsToModbusWordOffset0(checked(startDds + count - 1));
    }

    private ushort NextTxId() => ++_nextTxId == 0 ? ++_nextTxId : _nextTxId;

    private void CloseSocketNoLock()
    {
        try { _stream?.Dispose(); } catch { }
        try { _tcp?.Dispose(); } catch { }
        _stream = null; _tcp = null;
    }

    private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(nameof(ModbusTcpClient)); }
}
