using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Fake;
using Pressbrake.Transport.Smc606Modbus;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class ModbusTcpClientAndCodecTests
{
    [Fact]
    public void DintRegisterCodec_RoundTripsLeadshineLowHighWordsAndMatchesCrc32()
    {
        int[] samples = [0, 1, -1, int.MinValue, int.MaxValue, Smc606RegisterMap.MagicHeaderValue];
        byte[] wire = DintRegisterCodec.EncodeDints(samples);
        Assert.Equal(samples.Length * 4, wire.Length);

        // 0x50423630 => Low word 0x3630 (BE: 36 30), High word 0x5042 (BE: 50 42)
        int magicOff = 5 * 4;
        Assert.Equal(new byte[] { 0x36, 0x30, 0x50, 0x42 }, wire[magicOff..(magicOff + 4)]);

        // int.MinValue (0x80000000) => Low 0x0000, High 0x8000
        int minOff = 3 * 4;
        Assert.Equal(new byte[] { 0x00, 0x00, 0x80, 0x00 }, wire[minOff..(minOff + 4)]);

        int[] decoded = DintRegisterCodec.DecodeDints(wire);
        Assert.Equal(samples, decoded);

        Assert.Equal(0x9BE3E0A3u, DintRegisterCodec.ComputeDintCrc32([0x34333231]));
        Assert.Equal(Smc606ConfigStagingSimulator.ComputeCrc32(samples), DintRegisterCodec.ComputeDintCrc32(samples));
    }

    [Fact]
    public async Task ConnectAsync_RejectsNonLoopbackEndpointWhenHardwareNotAuthorized()
    {
        var opts = new ModbusTcpClientOptions(new IPEndPoint(IPAddress.Parse("192.168.1.3"), 502), HardwareAuthorized: false);
        await using var client = new ModbusTcpClient(opts);

        var ex = await Assert.ThrowsAsync<ModbusTcpException>(() => client.ConnectAsync());
        Assert.Equal(ModbusTcpException.HardwareNotAuthorized, ex.ErrorCode);
        Assert.False(client.IsConnected);

        var mappedOpts = new ModbusTcpClientOptions(
            new IPEndPoint(IPAddress.Parse("192.168.1.3").MapToIPv6(), 502), HardwareAuthorized: false);
        await using var mappedClient = new ModbusTcpClient(mappedOpts);
        var ex2 = await Assert.ThrowsAsync<ModbusTcpException>(() => mappedClient.ConnectAsync());
        Assert.Equal(ModbusTcpException.HardwareNotAuthorized, ex2.ErrorCode);
    }

    [Fact]
    public async Task ReadWriteDints_AutoChunks190DintsAcrossFourFramesAndPreservesData()
    {
        var words = new ushort[65536];
        int fc16Frames = 0, fc03Frames = 0;
        await using var server = await LoopbackModbusStub.StartAsync((txId, unitId, pdu) =>
        {
            byte fc = pdu[0];
            ushort start = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(1, 2));
            ushort count = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3, 2));
            if (fc == DintRegisterCodec.FcWriteMultipleRegisters)
            {
                Assert.True(count <= Smc606RegisterMap.MaxModbusWordsPerFrame);
                fc16Frames++;
                for (int i = 0; i < count; i++)
                    words[start + i] = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(6 + i * 2, 2));
                byte[] resp = new byte[12];
                WriteMbap(resp, txId, 6, unitId);
                resp[7] = fc;
                BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(8, 2), start);
                BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(10, 2), count);
                return resp;
            }
            Assert.Equal(DintRegisterCodec.FcReadHoldingRegisters, fc);
            Assert.True(count <= Smc606RegisterMap.MaxModbusWordsPerFrame);
            fc03Frames++;
            byte[] rd = new byte[9 + count * 2];
            WriteMbap(rd, txId, (ushort)(3 + count * 2), unitId);
            rd[7] = fc;
            rd[8] = (byte)(count * 2);
            for (int i = 0; i < count; i++)
                BinaryPrimitives.WriteUInt16BigEndian(rd.AsSpan(9 + i * 2, 2), words[start + i]);
            return rd;
        });

        await using var client = new ModbusTcpClient(new ModbusTcpClientOptions(server.EndPoint));
        await client.ConnectAsync();

        int[] payload = Enumerable.Range(0, 190).Select(i => (i % 2 == 0 ? 1 : -1) * (i * 1000 + 7)).ToArray();
        await client.WriteDintsAsync(Smc606RegisterMap.DdsConfigPayloadDintsBase, payload);
        int[] readBack = await client.ReadDintsAsync(Smc606RegisterMap.DdsConfigPayloadDintsBase, 190);

        Assert.Equal(4, fc16Frames); // 60 + 60 + 60 + 10
        Assert.Equal(4, fc03Frames);
        Assert.Equal(payload, readBack);
    }

    [Fact]
    public async Task Client_FailsClosedOnTxIdMismatch_ModbusException0x83_MidFrameEof_AndTimeout()
    {
        // 1. TxId mismatch
        await using (var sTx = await LoopbackModbusStub.StartAsync((txId, unitId, pdu) =>
        {
            byte[] r = new byte[13];
            WriteMbap(r, (ushort)(txId + 1), 7, unitId);
            r[7] = DintRegisterCodec.FcReadHoldingRegisters; r[8] = 4;
            return r;
        }))
        {
            await using var c = new ModbusTcpClient(new ModbusTcpClientOptions(sTx.EndPoint));
            await c.ConnectAsync();
            var ex = await Assert.ThrowsAsync<ModbusTcpException>(() => c.ReadDintsAsync(0, 1));
            Assert.Equal(ModbusTcpException.TransactionMismatch, ex.ErrorCode);
        }

        // 2. Modbus exception 0x83 code 0x02 (Illegal Data Address)
        await using (var sEx = await LoopbackModbusStub.StartAsync((txId, unitId, _) =>
        {
            byte[] r = new byte[9];
            WriteMbap(r, txId, 3, unitId);
            r[7] = 0x83; r[8] = 0x02;
            return r;
        }))
        {
            await using var c = new ModbusTcpClient(new ModbusTcpClientOptions(sEx.EndPoint));
            await c.ConnectAsync();
            var ex = await Assert.ThrowsAsync<ModbusTcpException>(() => c.ReadDintsAsync(0, 1));
            Assert.Equal("SMC606_MODBUS_EXCEPTION_02", ex.ErrorCode);
            Assert.Equal((byte)0x02, ex.ModbusExceptionCodeByte);
        }

        // 3. EOF mid-frame
        await using (var sEof = await LoopbackModbusStub.StartAsync((_, _, _) => [0x00, 0x01, 0x00]))
        {
            await using var c = new ModbusTcpClient(new ModbusTcpClientOptions(sEof.EndPoint));
            await c.ConnectAsync();
            var ex = await Assert.ThrowsAsync<ModbusTcpException>(() => c.ReadDintsAsync(0, 1));
            Assert.Equal(ModbusTcpException.Disconnected, ex.ErrorCode);
        }

        // 4. IO Timeout
        await using (var sSlow = await LoopbackModbusStub.StartAsync((_, _, _) => null, delayMs: 600))
        {
            await using var c = new ModbusTcpClient(new ModbusTcpClientOptions(sSlow.EndPoint, IoTimeoutMs: 120));
            await c.ConnectAsync();
            var ex = await Assert.ThrowsAsync<ModbusTcpException>(() => c.ReadDintsAsync(0, 1));
            Assert.Equal(ModbusTcpException.Timeout, ex.ErrorCode);
        }
    }

    [Fact]
    public async Task ReadAtomicSnapshot_RetriesTornFrameAndFailsClosedAfterMaxAttempts()
    {
        int headerReads = 0;
        int alwaysTorn = 0;
        await using var server = await LoopbackModbusStub.StartAsync((txId, unitId, pdu) =>
        {
            ushort start = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(1, 2));
            ushort count = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3, 2));
            int ddsStart = (start - Smc606RegisterMap.ModbusWordBase0) / 2;
            int dintCount = count / 2;
            var dints = new int[dintCount];
            if (ddsStart == 0)
            {
                headerReads++;
                dints[Smc606RegisterMap.DdsMagicHeader] = Smc606RegisterMap.MagicHeaderValue;
                dints[Smc606RegisterMap.DdsMapSchemaVersion] = Smc606RegisterMap.MapSchemaVersion;
                dints[Smc606RegisterMap.DdsTelemetryFrameSeqHead] = headerReads * 10;
                dints[Smc606RegisterMap.DdsSchemaFingerprintCrc32] = unchecked((int)Smc606RegisterMap.SchemaFingerprintCrc32);
            }
            else if (ddsStart + dintCount - 1 == Smc606RegisterMap.DdsTelemetryFrameSeqTail)
            {
                int tailIdx = Smc606RegisterMap.DdsTelemetryFrameSeqTail - ddsStart;
                bool match = alwaysTorn == 0 && headerReads >= 2;
                dints[tailIdx] = match ? headerReads * 10 : (headerReads * 10) + 1;
            }
            byte[] payload = DintRegisterCodec.EncodeDints(dints);
            byte[] resp = new byte[9 + payload.Length];
            WriteMbap(resp, txId, (ushort)(3 + payload.Length), unitId);
            resp[7] = DintRegisterCodec.FcReadHoldingRegisters;
            resp[8] = (byte)payload.Length;
            payload.CopyTo(resp, 9);
            return resp;
        });

        await using var client = new ModbusTcpClient(new ModbusTcpClientOptions(server.EndPoint));
        await client.ConnectAsync();

        // Attempt 1 torn -> Attempt 2 succeeds
        var snap = await client.ReadAtomicSnapshotAsync(maxAttempts: 3);
        Assert.Equal(20, snap.FrameSequence);
        Assert.Equal(2, headerReads);
        Assert.Equal(128, snap.AxisTelemetryDints.Length);

        // Always torn for 3 attempts -> throws SMC606_TELEMETRY_TORN_FRAME
        alwaysTorn = 1;
        var ex = await Assert.ThrowsAsync<ModbusTcpException>(() => client.ReadAtomicSnapshotAsync(maxAttempts: 3));
        Assert.Equal(ModbusTcpException.TelemetryTornFrame, ex.ErrorCode);
    }

    private static void WriteMbap(byte[] frame, ushort txId, ushort len, byte unitId)
    {
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(0, 2), txId);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4, 2), len);
        frame[6] = unitId;
    }

    private sealed class LoopbackModbusStub : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        private LoopbackModbusStub(Func<ushort, byte, byte[], byte[]?> handler, int delayMs)
        {
            _listener.Start();
            EndPoint = (IPEndPoint)_listener.LocalEndpoint;
            _loop = Task.Run(() => RunAsync(handler, delayMs, _cts.Token));
        }

        public IPEndPoint EndPoint { get; }

        public static Task<LoopbackModbusStub> StartAsync(Func<ushort, byte, byte[], byte[]?> handler, int delayMs = 0)
            => Task.FromResult(new LoopbackModbusStub(handler, delayMs));

        private async Task RunAsync(Func<ushort, byte, byte[], byte[]?> handler, int delayMs, CancellationToken ct)
        {
            try
            {
                using var tcp = await _listener.AcceptTcpClientAsync(ct);
                using var stream = tcp.GetStream();
                byte[] hdr = new byte[7];
                while (!ct.IsCancellationRequested)
                {
                    if (!await TryReadExactAsync(stream, hdr, ct)) break;
                    ushort txId = BinaryPrimitives.ReadUInt16BigEndian(hdr.AsSpan(0, 2));
                    int len = BinaryPrimitives.ReadUInt16BigEndian(hdr.AsSpan(4, 2));
                    byte unitId = hdr[6];
                    byte[] pdu = new byte[len - 1];
                    if (!await TryReadExactAsync(stream, pdu, ct)) break;
                    if (delayMs > 0) await Task.Delay(delayMs, ct);
                    byte[]? reply = handler(txId, unitId, pdu);
                    if (reply is null) break;
                    await stream.WriteAsync(reply, ct);
                    if (reply.Length < 7) break;
                }
            }
            catch { }
        }

        private static async Task<bool> TryReadExactAsync(NetworkStream s, byte[] buf, CancellationToken ct)
        {
            int got = 0;
            while (got < buf.Length)
            {
                int n = await s.ReadAsync(buf.AsMemory(got), ct);
                if (n <= 0) return false;
                got += n;
            }
            return true;
        }

        public async ValueTask DisposeAsync()
        {
            _cts.Cancel(); _listener.Stop();
            try { await _loop; } catch { }
            _cts.Dispose();
        }
    }
}
