using System.Buffers.Binary;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Transport.Smc606Modbus;

public static class DintRegisterCodec
{
    public const int MbapHeaderBytes = 7;
    public const ushort ModbusProtocolId = 0x0000;
    public const byte FcReadHoldingRegisters = 0x03;
    public const byte FcWriteMultipleRegisters = 0x10;
    public const byte ExceptionFlag = 0x80;
    public const int MaxWordsPerFrame = Smc606RegisterMap.MaxModbusWordsPerFrame;
    public const int MaxDintsPerFrame = Smc606RegisterMap.MaxDintsPerFrame;

    private const uint Crc32Polynomial = 0xEDB8_8320u;

    public static (ushort LowWord, ushort HighWord) EncodeDintToWords(int value)
        => (unchecked((ushort)(value & 0xFFFF)), unchecked((ushort)((uint)value >> 16)));

    public static int DecodeDintFromWords(ushort lowWord, ushort highWord)
        => unchecked((int)(((uint)highWord << 16) | lowWord));

    public static void EncodeDintsToBigEndianBytes(ReadOnlySpan<int> dints, Span<byte> destination)
    {
        int required = checked(dints.Length * 4);
        if (destination.Length < required)
            throw new ArgumentException($"Destination span requires at least {required} bytes.", nameof(destination));

        for (int i = 0; i < dints.Length; i++)
        {
            var (lo, hi) = EncodeDintToWords(dints[i]);
            int offset = i * 4;
            BinaryPrimitives.WriteUInt16BigEndian(destination.Slice(offset, 2), lo);
            BinaryPrimitives.WriteUInt16BigEndian(destination.Slice(offset + 2, 2), hi);
        }
    }

    public static byte[] EncodeDints(ReadOnlySpan<int> dints)
    {
        byte[] bytes = new byte[checked(dints.Length * 4)];
        EncodeDintsToBigEndianBytes(dints, bytes);
        return bytes;
    }

    public static void DecodeDintsFromBigEndianBytes(ReadOnlySpan<byte> wireBytes, Span<int> destination)
    {
        if (wireBytes.Length % 4 != 0)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame,
                $"DINT wire byte count ({wireBytes.Length}) is not a multiple of 4.");

        int count = wireBytes.Length / 4;
        if (destination.Length < count)
            throw new ArgumentException($"Destination span requires at least {count} DINT slots.", nameof(destination));

        for (int i = 0; i < count; i++)
        {
            int offset = i * 4;
            ushort lo = BinaryPrimitives.ReadUInt16BigEndian(wireBytes.Slice(offset, 2));
            ushort hi = BinaryPrimitives.ReadUInt16BigEndian(wireBytes.Slice(offset + 2, 2));
            destination[i] = DecodeDintFromWords(lo, hi);
        }
    }

    public static int[] DecodeDints(ReadOnlySpan<byte> wireBytes)
    {
        if (wireBytes.Length % 4 != 0)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame,
                $"DINT wire byte count ({wireBytes.Length}) is not a multiple of 4.");

        int[] result = new int[wireBytes.Length / 4];
        DecodeDintsFromBigEndianBytes(wireBytes, result);
        return result;
    }

    public static uint ComputeDintCrc32(ReadOnlySpan<int> dints)
    {
        uint crc = 0xFFFF_FFFFu;
        Span<byte> buf = stackalloc byte[4];
        for (int i = 0; i < dints.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buf, dints[i]);
            for (int b = 0; b < 4; b++)
            {
                crc ^= buf[b];
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc & 1u) != 0u ? (crc >> 1) ^ Crc32Polynomial : crc >> 1;
            }
        }
        return ~crc;
    }

    public static byte[] BuildReadHoldingRegistersRequest(
        ushort transactionId, byte unitId, ushort startWord0, ushort wordCount)
    {
        if (wordCount is < 1 or > MaxWordsPerFrame)
            throw new ArgumentOutOfRangeException(nameof(wordCount), wordCount,
                $"Word count must be within [1, {MaxWordsPerFrame}].");
        if (startWord0 + wordCount > 65536)
            throw new ArgumentOutOfRangeException(nameof(startWord0), startWord0, "Modbus word range exceeds 65535.");

        byte[] frame = new byte[12];
        WriteMbapHeader(frame, transactionId, lengthField: 6, unitId);
        frame[7] = FcReadHoldingRegisters;
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(8, 2), startWord0);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(10, 2), wordCount);
        return frame;
    }

    public static byte[] BuildWriteMultipleRegistersRequest(
        ushort transactionId, byte unitId, ushort startWord0, ReadOnlySpan<int> dints)
    {
        if (dints.Length is < 1 or > MaxDintsPerFrame)
            throw new ArgumentOutOfRangeException(nameof(dints), dints.Length,
                $"DINT count must be within [1, {MaxDintsPerFrame}].");

        ushort wordCount = (ushort)(dints.Length * 2);
        byte byteCount = (byte)(dints.Length * 4);
        if (startWord0 + wordCount > 65536)
            throw new ArgumentOutOfRangeException(nameof(startWord0), startWord0, "Modbus word range exceeds 65535.");

        byte[] frame = new byte[13 + byteCount];
        WriteMbapHeader(frame, transactionId, lengthField: (ushort)(7 + byteCount), unitId);
        frame[7] = FcWriteMultipleRegisters;
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(8, 2), startWord0);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(10, 2), wordCount);
        frame[12] = byteCount;
        EncodeDintsToBigEndianBytes(dints, frame.AsSpan(13, byteCount));
        return frame;
    }

    public static int ParseMbapHeader(ReadOnlySpan<byte> header7, ushort expectedTxId, byte expectedUnitId)
    {
        if (header7.Length != MbapHeaderBytes)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame, "MBAP header must be exactly 7 bytes.");

        ushort txId = BinaryPrimitives.ReadUInt16BigEndian(header7.Slice(0, 2));
        ushort protocolId = BinaryPrimitives.ReadUInt16BigEndian(header7.Slice(2, 2));
        ushort length = BinaryPrimitives.ReadUInt16BigEndian(header7.Slice(4, 2));
        byte unitId = header7[6];

        if (txId != expectedTxId)
            throw new ModbusTcpException(ModbusTcpException.TransactionMismatch,
                $"Modbus TransactionId mismatch: expected {expectedTxId}, got {txId}.");
        if (protocolId != ModbusProtocolId)
            throw new ModbusTcpException(ModbusTcpException.ProtocolIdMismatch,
                $"Modbus ProtocolId must be 0, got {protocolId}.");
        if (unitId != expectedUnitId)
            throw new ModbusTcpException(ModbusTcpException.UnitIdMismatch,
                $"Modbus UnitId mismatch: expected {expectedUnitId}, got {unitId}.");
        if (length is < 2 or > 253)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame,
                $"Modbus MBAP length ({length}) out of valid [2, 253] bounds.");

        return length - 1;
    }

    public static int[] ParseReadHoldingRegistersResponse(ReadOnlySpan<byte> pdu, int expectedDintCount)
    {
        ThrowIfModbusException(pdu, FcReadHoldingRegisters);
        if (pdu.Length < 2)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame, "FC03 response PDU truncated.");
        if (pdu[0] != FcReadHoldingRegisters)
            throw new ModbusTcpException(ModbusTcpException.FunctionCodeMismatch,
                $"Expected FC03 response, got 0x{pdu[0]:X2}.");

        int expectedBytes = expectedDintCount * 4;
        if (pdu[1] != expectedBytes || pdu.Length != 2 + expectedBytes)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame,
                $"FC03 byte count mismatch: expected {expectedBytes} bytes, got header={pdu[1]} pduLen={pdu.Length}.");

        return DecodeDints(pdu.Slice(2, expectedBytes));
    }

    public static void ParseWriteMultipleRegistersResponse(
        ReadOnlySpan<byte> pdu, ushort expectedStartWord0, ushort expectedWordCount)
    {
        ThrowIfModbusException(pdu, FcWriteMultipleRegisters);
        if (pdu.Length < 2)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame, "FC16 response PDU truncated.");
        if (pdu[0] != FcWriteMultipleRegisters)
            throw new ModbusTcpException(ModbusTcpException.FunctionCodeMismatch,
                $"Expected FC16 response, got 0x{pdu[0]:X2}.");
        if (pdu.Length != 5)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame,
                $"FC16 response PDU must be 5 bytes, got {pdu.Length}.");

        ushort echoedStart = BinaryPrimitives.ReadUInt16BigEndian(pdu.Slice(1, 2));
        ushort echoedWords = BinaryPrimitives.ReadUInt16BigEndian(pdu.Slice(3, 2));
        if (echoedStart != expectedStartWord0 || echoedWords != expectedWordCount)
            throw new ModbusTcpException(ModbusTcpException.MalformedFrame,
                $"FC16 echo mismatch: expected ({expectedStartWord0},{expectedWordCount}), got ({echoedStart},{echoedWords}).");
    }

    private static void ThrowIfModbusException(ReadOnlySpan<byte> pdu, byte expectedFc)
    {
        if (pdu.Length >= 1 && pdu[0] == (byte)(expectedFc | ExceptionFlag))
        {
            if (pdu.Length != 2)
                throw new ModbusTcpException(ModbusTcpException.MalformedFrame,
                    $"Modbus exception PDU for FC 0x{expectedFc:X2} has invalid length {pdu.Length}.");
            byte code = pdu[1];
            throw new ModbusTcpException(
                ModbusTcpException.ForModbusException(code),
                $"Modbus exception 0x{code:X2} returned for FC 0x{expectedFc:X2}.",
                modbusExceptionCodeByte: code);
        }
    }

    private static void WriteMbapHeader(Span<byte> dest, ushort txId, ushort lengthField, byte unitId)
    {
        BinaryPrimitives.WriteUInt16BigEndian(dest.Slice(0, 2), txId);
        BinaryPrimitives.WriteUInt16BigEndian(dest.Slice(2, 2), ModbusProtocolId);
        BinaryPrimitives.WriteUInt16BigEndian(dest.Slice(4, 2), lengthField);
        dest[6] = unitId;
    }
}
