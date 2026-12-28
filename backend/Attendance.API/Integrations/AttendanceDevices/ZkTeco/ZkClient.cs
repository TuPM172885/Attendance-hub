using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Attendance.API.Integrations.AttendanceDevices.ZkTeco;

public class ZkAuthenticationException(bool passwordMissing) : Exception("The device rejected the password.")
{
    public bool PasswordMissing { get; } = passwordMissing;
}

/// <summary>One read-only session with a device. It never clears logs, changes settings or locks the keypad.</summary>
public sealed class ZkClient : IDisposable
{
    /// <summary>Largest block that fits the 16-bit lengths inside device firmware.</summary>
    private const int MaxChunk = 0xFFC0;

    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private ushort _sessionId;
    private ushort _replyId;

    private ZkClient(TcpClient tcp)
    {
        _tcp = tcp;
        _stream = tcp.GetStream();
    }

    public static async Task<ZkClient> ConnectAsync(IPAddress address, int port, CancellationToken ct)
    {
        var tcp = new TcpClient(address.AddressFamily) { NoDelay = true };
        try
        {
            await tcp.ConnectAsync(address, port, ct);
            return new ZkClient(tcp);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    public async Task LoginAsync(uint? password, CancellationToken ct)
    {
        var reply = await SendAsync(ZkCommand.Connect, [], ct);
        _sessionId = reply.SessionId;
        if (reply.Command == ZkCommand.AckUnauthorized)
        {
            if (password is null) throw new ZkAuthenticationException(passwordMissing: true);
            reply = await SendAsync(ZkCommand.Auth, ZkProtocol.MakeCommKey(password.Value, _sessionId), ct);
            if (reply.Command != ZkCommand.AckOk) throw new ZkAuthenticationException(passwordMissing: false);
        }
        EnsureOk(reply, "connect");
    }

    /// <summary>The protocol has no date filter, so this always downloads the whole log.</summary>
    public async Task<(List<ZkAttendanceLog> Logs, int Unreadable)> ReadAttendanceAsync(CancellationToken ct)
    {
        var sizes = await SendAsync(ZkCommand.GetFreeSizes, [], ct);
        EnsureOk(sizes, "read sizes");
        if (sizes.Payload.Length < 36) throw new ZkProtocolException("The size reply is too short.");
        var count = BinaryPrimitives.ReadInt32LittleEndian(sizes.Payload.AsSpan(32));
        if (count == 0) return ([], 0);

        var data = await ReadBufferedAsync(ZkCommand.AttendanceLog, ct);
        var logs = ZkProtocol.DecodeAttendance(data, count, out var unreadable);
        return (logs, unreadable);
    }

    /// <summary>Tells the device to free the session. Closing the socket is enough when this fails.</summary>
    public async Task LogoutAsync(CancellationToken ct) => await SendAsync(ZkCommand.Exit, [], ct);

    private async Task<byte[]> ReadBufferedAsync(ushort command, CancellationToken ct)
    {
        var request = new byte[11];
        request[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(1), command);
        var reply = await SendAsync(ZkCommand.PrepareBuffer, request, ct);
        // Small results come back at once; larger ones are announced and then fetched in blocks.
        if (reply.Command == ZkCommand.Data) return reply.Payload;
        EnsureOk(reply, "prepare buffer");
        if (reply.Payload.Length < 5) throw new ZkProtocolException("The buffer reply is too short.");
        var size = BinaryPrimitives.ReadUInt32LittleEndian(reply.Payload.AsSpan(1));
        if (size > ZkProtocol.MaxDataLength) throw new ZkProtocolException($"The device announced {size} bytes.");

        var data = new byte[size];
        for (var start = 0; start < data.Length; start += MaxChunk)
            await ReadChunkAsync(data.AsMemory(start, Math.Min(MaxChunk, data.Length - start)), start, ct);
        await SendAsync(ZkCommand.FreeData, [], ct);
        return data;
    }

    private async Task ReadChunkAsync(Memory<byte> target, int start, CancellationToken ct)
    {
        var request = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(request, start);
        BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(4), target.Length);
        var reply = await SendAsync(ZkCommand.ReadBuffer, request, ct);
        if (reply.Command == ZkCommand.Data)
        {
            if (reply.Payload.Length != target.Length)
                throw new ZkProtocolException($"Asked for {target.Length} bytes, got {reply.Payload.Length}.");
            reply.Payload.CopyTo(target);
            return;
        }

        // PREPARE_DATA, then DATA packets until the block is complete, then ACK_OK.
        if (reply.Command != ZkCommand.PrepareData) throw new ZkProtocolException($"Read block failed with reply {reply.Command}.");
        var received = 0;
        while (received < target.Length)
        {
            var part = await ReceiveAsync(ct);
            if (part.Command != ZkCommand.Data || part.Payload.Length == 0 || part.Payload.Length > target.Length - received)
                throw new ZkProtocolException($"Unexpected packet {part.Command} with {part.Payload.Length} bytes inside a block.");
            part.Payload.CopyTo(target[received..]);
            received += part.Payload.Length;
        }
        EnsureOk(await ReceiveAsync(ct), "finish block");
    }

    private async Task<ZkPacket> SendAsync(ushort command, byte[] payload, CancellationToken ct)
    {
        await _stream.WriteAsync(ZkProtocol.Encode(new ZkPacket(command, _sessionId, _replyId, payload)), ct);
        _replyId = (ushort)((_replyId + 1) % ushort.MaxValue);
        return await ReceiveAsync(ct);
    }

    private async Task<ZkPacket> ReceiveAsync(CancellationToken ct)
    {
        while (true)
        {
            var prefix = new byte[ZkProtocol.PrefixLength];
            await _stream.ReadExactlyAsync(prefix, ct);
            var frame = new byte[ZkProtocol.DecodePrefix(prefix)];
            await _stream.ReadExactlyAsync(frame, ct);
            var packet = ZkProtocol.DecodeFrame(frame);
            // Live clock-in notices can arrive between a request and its reply.
            if (packet.Command != ZkCommand.RealtimeEvent) return packet;
        }
    }

    private static void EnsureOk(ZkPacket reply, string step)
    {
        if (reply.Command != ZkCommand.AckOk) throw new ZkProtocolException($"Step '{step}' failed with reply {reply.Command}.");
    }

    public void Dispose() => _tcp.Dispose();
}
