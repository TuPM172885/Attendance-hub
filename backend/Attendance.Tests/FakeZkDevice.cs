using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Attendance.API.Integrations.AttendanceDevices.ZkTeco;

namespace Attendance.Tests;

public enum FakeZkMode { Direct, Blocks, SplitBlocks, WrongBlockLength, Silent, Drop }

/// <summary>
/// A device on a loopback port that follows the framing pyzk expects from real hardware, including the block transfer
/// and password steps that the external simulator gets wrong.
/// </summary>
public sealed class FakeZkDevice : IDisposable
{
    private const ushort Session = 2000;
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly byte[] _data;
    private readonly int _count;

    public FakeZkDevice(params (string UserId, DateTime Time)[] logs)
    {
        _count = logs.Length;
        _data = new byte[4 + 40 * logs.Length];
        BinaryPrimitives.WriteInt32LittleEndian(_data, 40 * logs.Length);
        for (var i = 0; i < logs.Length; i++) Record(logs[i].UserId, EncodeTime(logs[i].Time)).CopyTo(_data, 4 + 40 * i);
        _listener.Start();
        _ = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public FakeZkMode Mode { get; init; }
    public uint? Password { get; init; }
    public List<ushort> Commands { get; } = [];

    public static uint EncodeTime(DateTime t) =>
        (uint)((((t.Year - 2000) * 12 + t.Month - 1) * 31 + t.Day - 1) * 86400L + (long)t.TimeOfDay.TotalSeconds);

    public static byte[] Record(string userId, uint time)
    {
        var record = new byte[40];
        Encoding.UTF8.GetBytes(userId).CopyTo(record, 2);
        record[26] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(27), time);
        return record;
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync();
                try { await ServeAsync(client.GetStream()); }
                catch (IOException) { }
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
    }

    private async Task ServeAsync(NetworkStream stream)
    {
        var authorized = Password is null;
        while (true)
        {
            var prefix = new byte[8];
            await stream.ReadExactlyAsync(prefix);
            var frame = new byte[ZkProtocol.DecodePrefix(prefix)];
            await stream.ReadExactlyAsync(frame);
            var request = ZkProtocol.DecodeFrame(frame);
            lock (Commands) Commands.Add(request.Command);
            async Task Reply(ushort command, byte[]? payload = null) =>
                await stream.WriteAsync(ZkProtocol.Encode(new ZkPacket(command, Session, request.ReplyId, payload ?? [])));

            if (Mode == FakeZkMode.Silent) continue;
            switch (request.Command)
            {
                case ZkCommand.Connect:
                    await Reply(authorized ? ZkCommand.AckOk : ZkCommand.AckUnauthorized);
                    break;
                case ZkCommand.Auth:
                    authorized = request.Payload.SequenceEqual(ZkProtocol.MakeCommKey(Password!.Value, Session));
                    await Reply(authorized ? ZkCommand.AckOk : ZkCommand.AckUnauthorized);
                    break;
                case ZkCommand.GetFreeSizes when authorized:
                    var sizes = new byte[80];
                    BinaryPrimitives.WriteInt32LittleEndian(sizes.AsSpan(32), _count);
                    await Reply(ZkCommand.RealtimeEvent, new byte[32]);
                    await Reply(ZkCommand.AckOk, sizes);
                    break;
                case ZkCommand.PrepareBuffer when Mode == FakeZkMode.Drop:
                    return;
                case ZkCommand.PrepareBuffer when authorized && Mode == FakeZkMode.Direct:
                    await Reply(ZkCommand.Data, _data);
                    break;
                case ZkCommand.PrepareBuffer when authorized:
                    var announced = new byte[9];
                    BinaryPrimitives.WriteInt32LittleEndian(announced.AsSpan(1), _data.Length);
                    await Reply(ZkCommand.AckOk, announced);
                    break;
                case ZkCommand.ReadBuffer when authorized:
                    var start = BinaryPrimitives.ReadInt32LittleEndian(request.Payload);
                    var block = _data.AsSpan(start, BinaryPrimitives.ReadInt32LittleEndian(request.Payload.AsSpan(4))).ToArray();
                    if (Mode == FakeZkMode.SplitBlocks)
                    {
                        await Reply(ZkCommand.PrepareData, BitConverter.GetBytes(block.Length));
                        foreach (var part in block.Chunk(1000)) await Reply(ZkCommand.Data, part);
                        await Reply(ZkCommand.AckOk);
                    }
                    else await Reply(ZkCommand.Data, Mode == FakeZkMode.WrongBlockLength ? [.. new byte[8], .. block] : block);
                    break;
                case ZkCommand.FreeData or ZkCommand.Exit:
                    await Reply(ZkCommand.AckOk);
                    break;
                default:
                    await Reply(2001);
                    break;
            }
        }
    }

    public void Dispose() => _listener.Dispose();
}
