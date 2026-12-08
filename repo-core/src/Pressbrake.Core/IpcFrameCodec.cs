using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Core;

public static class IpcFrameCodec
{
    private static readonly UTF8Encoding StrictUtf8 =
        new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static async Task WriteFrameAsync(
        Stream stream, IpcFrameEnvelope frame, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.Kind == IpcFrameKind.Unknown || !Enum.IsDefined(frame.Kind))
            throw new InvalidDataException("Invalid outgoing IPC frame kind.");

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(frame, ContractJson.DefaultOptions);
        if (payload.Length <= 0 || payload.Length > IpcProtocolV1.MaxFrameBytes)
            throw new InvalidDataException($"Outgoing IPC frame size {payload.Length} out of bounds.");

        int total = 4 + payload.Length;
        byte[] buf = ArrayPool<byte>.Shared.Rent(total);
        try
        {
            BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0, 4), payload.Length);
            payload.CopyTo(buf.AsSpan(4));
            await stream.WriteAsync(buf.AsMemory(0, total), ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buf);
        }
    }

    public static async Task<IpcFrameEnvelope?> ReadFrameAsync(
        Stream stream, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        int len;
        byte[] hdr = ArrayPool<byte>.Shared.Rent(4);
        try
        {
            for (int r = 0; r < 4;)
            {
                int n = await stream.ReadAsync(hdr.AsMemory(r, 4 - r), ct).ConfigureAwait(false);
                if (n == 0)
                    return r == 0 ? null : throw new InvalidDataException("Truncated IPC frame header.");
                r += n;
            }
            len = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0, 4));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(hdr);
        }

        if (len <= 0 || len > IpcProtocolV1.MaxFrameBytes)
            throw new InvalidDataException($"Invalid IPC frame length: {len}.");

        byte[] body = ArrayPool<byte>.Shared.Rent(len);
        try
        {
            for (int r = 0; r < len;)
            {
                int n = await stream.ReadAsync(body.AsMemory(r, len - r), ct).ConfigureAwait(false);
                if (n == 0)
                    throw new InvalidDataException("Truncated IPC frame body.");
                r += n;
            }

            IpcFrameEnvelope? env;
            try
            {
                _ = StrictUtf8.GetCharCount(body, 0, len);
                env = JsonSerializer.Deserialize<IpcFrameEnvelope>(
                    body.AsSpan(0, len), ContractJson.DefaultOptions);
            }
            catch (Exception ex) when (ex is DecoderFallbackException or JsonException
                or ArgumentException or NotSupportedException)
            {
                throw new InvalidDataException("Malformed IPC frame payload.", ex);
            }

            return env is not null && env.Kind != IpcFrameKind.Unknown && Enum.IsDefined(env.Kind)
                ? env
                : throw new InvalidDataException("Unknown IPC frame kind.");
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(body);
        }
    }
}
