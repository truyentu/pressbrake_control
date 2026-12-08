using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Transport.Smc606Modbus;

public sealed class VirtualPlcModbusTwin : IAsyncDisposable
{
    private const byte ExIllegalFunction = 0x01;
    private const byte ExIllegalDataAddress = 0x02;
    private const byte ExIllegalDataValue = 0x03;

    private readonly TcpListener _listener;
    private readonly int? _autoTickIntervalMs;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<Task> _tasks = [];
    private readonly object _taskGate = new();
    private bool _started;
    private bool _disposed;

    public VirtualPlcModbusTwin(
        IPAddress? bindAddress = null,
        int port = 0,
        int? autoTickIntervalMs = null,
        VirtualPlcStateEngine? engine = null,
        VirtualPlcVariantConfig? variantConfig = null)
    {
        IPAddress addr = bindAddress ?? IPAddress.Loopback;
        IPAddress normalized = addr.IsIPv4MappedToIPv6 ? addr.MapToIPv4() : addr;
        if (!IPAddress.IsLoopback(normalized))
            throw new ModbusTcpException(ModbusTcpException.HardwareNotAuthorized,
                $"VirtualPlcModbusTwin may only bind loopback addresses, rejected '{addr}'.");
        if (port is < 0 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), port, "Port must be within [0, 65535].");
        if (autoTickIntervalMs is { } ms && ms < 1)
            throw new ArgumentOutOfRangeException(nameof(autoTickIntervalMs), ms, "Auto-tick interval must be >= 1 ms.");

        Engine = engine ?? new VirtualPlcStateEngine(variantConfig: variantConfig);
        _autoTickIntervalMs = autoTickIntervalMs;
        _listener = new TcpListener(addr, port);
    }

    public VirtualPlcStateEngine Engine { get; }
    public PlcFaultInjector Faults => Engine.Faults;
    public IPEndPoint EndPoint => (IPEndPoint)_listener.LocalEndpoint;

    public static VirtualPlcModbusTwin StartLoopback(
        int port = 0,
        int? autoTickIntervalMs = null,
        VirtualPlcVariantConfig? variantConfig = null)
    {
        var twin = new VirtualPlcModbusTwin(
            IPAddress.Loopback, port, autoTickIntervalMs, variantConfig: variantConfig);
        twin.Start();
        return twin;
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started) return;
        _started = true;
        _listener.Start();
        TrackTask(Task.Run(() => AcceptLoopAsync(_cts.Token)));
        if (_autoTickIntervalMs is { } intervalMs)
            TrackTask(Task.Run(() => AutoTickLoopAsync(intervalMs, _cts.Token)));
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        try { _listener.Stop(); } catch { }
        Task[] pending;
        lock (_taskGate) pending = [.. _tasks];
        try { await Task.WhenAll(pending).ConfigureAwait(false); } catch { }
        _cts.Dispose();
    }

    private async Task AutoTickLoopAsync(int intervalMs, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(intervalMs));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
                Engine.StepTick(intervalMs);
        }
        catch (OperationCanceledException) { }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                client.NoDelay = true;
                TrackTask(Task.Run(() => HandleClientAsync(client, ct)));
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { if (ct.IsCancellationRequested) break; }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        using (NetworkStream stream = client.GetStream())
        {
            byte[] header = new byte[DintRegisterCodec.MbapHeaderBytes];
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    if (!await TryReadExactAsync(stream, header, ct).ConfigureAwait(false)) break;
                    ushort txId = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(0, 2));
                    ushort proto = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2, 2));
                    ushort len = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4, 2));
                    byte unitId = header[6];
                    if (proto != DintRegisterCodec.ModbusProtocolId || len is < 2 or > 253) break;

                    byte[] pdu = new byte[len - 1];
                    if (!await TryReadExactAsync(stream, pdu, ct).ConfigureAwait(false)) break;
                    if (Faults.ConsumeDropNextClientFrame()) break;

                    byte[] reply = BuildResponseFrame(txId, unitId, pdu);
                    await stream.WriteAsync(reply, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (SocketException) { }
        }
    }

    private byte[] BuildResponseFrame(ushort txId, byte unitId, ReadOnlySpan<byte> pdu)
    {
        byte fc = pdu[0];
        if (fc == DintRegisterCodec.FcReadHoldingRegisters)
        {
            if (pdu.Length != 5) return BuildExceptionFrame(txId, unitId, fc, ExIllegalDataValue);
            ushort startWord = BinaryPrimitives.ReadUInt16BigEndian(pdu.Slice(1, 2));
            ushort wordCount = BinaryPrimitives.ReadUInt16BigEndian(pdu.Slice(3, 2));
            if (!TryMapWordsToDds(startWord, wordCount, out int startDds, out int dintCount))
                return BuildExceptionFrame(txId, unitId, fc, ExIllegalDataAddress);

            int[] dints = Engine.ReadDdsRange(startDds, dintCount);
            byte[] data = DintRegisterCodec.EncodeDints(dints);
            byte[] resp = new byte[9 + data.Length];
            WriteMbap(resp, txId, (ushort)(3 + data.Length), unitId);
            resp[7] = fc;
            resp[8] = (byte)data.Length;
            data.CopyTo(resp, 9);
            return resp;
        }
        if (fc == DintRegisterCodec.FcWriteMultipleRegisters)
        {
            if (pdu.Length < 6) return BuildExceptionFrame(txId, unitId, fc, ExIllegalDataValue);
            ushort startWord = BinaryPrimitives.ReadUInt16BigEndian(pdu.Slice(1, 2));
            ushort wordCount = BinaryPrimitives.ReadUInt16BigEndian(pdu.Slice(3, 2));
            byte byteCount = pdu[5];
            if (byteCount != wordCount * 2 || pdu.Length != 6 + byteCount)
                return BuildExceptionFrame(txId, unitId, fc, ExIllegalDataValue);
            if (!TryMapWordsToDds(startWord, wordCount, out int startDds, out _))
                return BuildExceptionFrame(txId, unitId, fc, ExIllegalDataAddress);

            int[] dints = DintRegisterCodec.DecodeDints(pdu.Slice(6, byteCount));
            Engine.WriteDdsRange(startDds, dints);
            byte[] resp = new byte[12];
            WriteMbap(resp, txId, 6, unitId);
            resp[7] = fc;
            BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(8, 2), startWord);
            BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(10, 2), wordCount);
            return resp;
        }
        return BuildExceptionFrame(txId, unitId, fc, ExIllegalFunction);
    }

    private static bool TryMapWordsToDds(ushort startWord, ushort wordCount, out int startDds, out int dintCount)
    {
        startDds = 0; dintCount = 0;
        if (wordCount is < 2 or > DintRegisterCodec.MaxWordsPerFrame || (wordCount & 1) != 0) return false;
        int rel = startWord - Smc606RegisterMap.ModbusWordBase0;
        if (rel < 0 || (rel & 1) != 0) return false;
        startDds = rel / 2;
        dintCount = wordCount / 2;
        return startDds >= Smc606RegisterMap.DdsMinIndex
            && startDds + dintCount - 1 <= Smc606RegisterMap.DdsMaxIndex;
    }

    private static byte[] BuildExceptionFrame(ushort txId, byte unitId, byte fc, byte exCode)
    {
        byte[] resp = new byte[9];
        WriteMbap(resp, txId, 3, unitId);
        resp[7] = (byte)(fc | DintRegisterCodec.ExceptionFlag);
        resp[8] = exCode;
        return resp;
    }

    private static void WriteMbap(byte[] frame, ushort txId, ushort length, byte unitId)
    {
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(0, 2), txId);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2, 2), DintRegisterCodec.ModbusProtocolId);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4, 2), length);
        frame[6] = unitId;
    }

    private static async Task<bool> TryReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(total), ct).ConfigureAwait(false);
            if (n <= 0) return false;
            total += n;
        }
        return true;
    }

    private void TrackTask(Task task) { lock (_taskGate) _tasks.Add(task); }
}
