using System.Buffers.Binary;
using System.Text;

namespace Attendance.API.Integrations.AttendanceDevices.ZkTeco;

public static class ZkCommand
{
    public const ushort Connect = 1000;
    public const ushort Exit = 1001;
    public const ushort Auth = 1102;
    public const ushort GetFreeSizes = 50;
    public const ushort AttendanceLog = 13;
    public const ushort RealtimeEvent = 500;
    public const ushort PrepareData = 1500;
    public const ushort Data = 1501;
    public const ushort FreeData = 1502;
    public const ushort PrepareBuffer = 1503;
    public const ushort ReadBuffer = 1504;
    public const ushort AckOk = 2000;
    public const ushort AckUnauthorized = 2005;
}

/// <summary>The device sent something this client does not understand.</summary>
public class ZkProtocolException(string message) : Exception(message);

public record ZkPacket(ushort Command, ushort SessionId, ushort ReplyId, byte[] Payload);

public record ZkAttendanceLog(string UserId, DateTime LocalTime);

/// <summary>
/// Byte layouts of the ZKTeco standalone protocol over TCP. All numbers are little-endian.
/// The protocol is unpublished; the layouts follow the open-source pyzk client.
/// </summary>
public static class ZkProtocol
{
    public const int PrefixLength = 8;
    public const int HeaderLength = 8;
    private const uint Magic = 0x7D825050;

    /// <summary>Far above a full 100,000-record log (4 MB); stops a bad length from allocating gigabytes.</summary>
    public const int MaxDataLength = 64 * 1024 * 1024;

    public static byte[] Encode(ZkPacket packet)
    {
        var bytes = new byte[PrefixLength + HeaderLength + packet.Payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, Magic);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), HeaderLength + packet.Payload.Length);
        var frame = bytes.AsSpan(PrefixLength);
        BinaryPrimitives.WriteUInt16LittleEndian(frame, packet.Command);
        BinaryPrimitives.WriteUInt16LittleEndian(frame[4..], packet.SessionId);
        BinaryPrimitives.WriteUInt16LittleEndian(frame[6..], packet.ReplyId);
        packet.Payload.CopyTo(frame[HeaderLength..]);
        BinaryPrimitives.WriteUInt16LittleEndian(frame[2..], Checksum(frame));
        return bytes;
    }

    /// <summary>Validates the TCP prefix and returns the length of the frame that follows it.</summary>
    public static int DecodePrefix(ReadOnlySpan<byte> prefix)
    {
        var length = BinaryPrimitives.ReadUInt32LittleEndian(prefix[4..]);
        if (BinaryPrimitives.ReadUInt32LittleEndian(prefix) != Magic || length is < HeaderLength or > MaxDataLength)
            throw new ZkProtocolException("Invalid packet prefix.");
        return (int)length;
    }

    /// <summary>The checksum is not verified: TCP already protects the bytes, and other clients ignore it too.</summary>
    public static ZkPacket DecodeFrame(ReadOnlySpan<byte> frame) => new(
        BinaryPrimitives.ReadUInt16LittleEndian(frame),
        BinaryPrimitives.ReadUInt16LittleEndian(frame[4..]),
        BinaryPrimitives.ReadUInt16LittleEndian(frame[6..]),
        frame[HeaderLength..].ToArray());

    /// <summary>One's complement sum of 16-bit words, computed while the checksum field is still zero.</summary>
    public static ushort Checksum(ReadOnlySpan<byte> frame)
    {
        uint sum = 0;
        for (var i = 0; i < frame.Length; i += 2)
        {
            sum += i + 1 < frame.Length ? BinaryPrimitives.ReadUInt16LittleEndian(frame[i..]) : frame[i];
            if (sum > ushort.MaxValue) sum -= ushort.MaxValue;
        }
        return (ushort)(ushort.MaxValue - sum);
    }

    /// <summary>Scrambles the numeric device password with the session id, as CMD_AUTH expects.</summary>
    public static byte[] MakeCommKey(uint password, ushort sessionId)
    {
        const byte ticks = 50;
        uint reversed = 0;
        for (var i = 0; i < 32; i++) reversed = (reversed << 1) | ((password >> i) & 1);
        var k = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(k, unchecked(reversed + sessionId));
        for (var i = 0; i < 4; i++) k[i] ^= (byte)"ZKSO"[i];
        return [(byte)(k[2] ^ ticks), (byte)(k[3] ^ ticks), ticks, (byte)(k[1] ^ ticks)];
    }

    /// <summary>
    /// The device counts seconds in a calendar where every month has 31 days, not Unix time.
    /// Returns null for a date that does not exist, such as 31 February.
    /// </summary>
    public static DateTime? DecodeTime(uint value)
    {
        var (days, seconds) = (value / 86400, value % 86400);
        var (year, month, day) = ((int)(days / 372) + 2000, (int)(days / 31 % 12) + 1, (int)(days % 31) + 1);
        return day > DateTime.DaysInMonth(year, month) ? null : new DateTime(year, month, day).AddSeconds(seconds);
    }

    /// <summary>
    /// Splits a log download into records. <paramref name="expectedRecords"/> is the count the device reported just before;
    /// it selects the record layout, which depends on the firmware and is not named in the data.
    /// Records with an impossible date or no usable user id are counted in <paramref name="unreadable"/>.
    /// </summary>
    public static List<ZkAttendanceLog> DecodeAttendance(ReadOnlySpan<byte> data, int expectedRecords, out int unreadable)
    {
        unreadable = 0;
        if (data.Length < 4) throw new ZkProtocolException("Attendance data is too short.");
        var total = BinaryPrimitives.ReadUInt32LittleEndian(data);
        if (total != data.Length - 4) throw new ZkProtocolException($"Attendance data has {data.Length - 4} bytes, header says {total}.");
        var logs = new List<ZkAttendanceLog>();
        if (total == 0) return logs;

        var size = RecordSize((int)total, expectedRecords);
        for (var rest = data[4..]; rest.Length > 0; rest = rest[size..])
        {
            var (userId, time) = size == 40
                ? (ReadText(rest.Slice(2, 24)), BinaryPrimitives.ReadUInt32LittleEndian(rest[27..]))
                : (BinaryPrimitives.ReadUInt32LittleEndian(rest).ToString(), BinaryPrimitives.ReadUInt32LittleEndian(rest[4..]));
            if (userId.Length == 0 || userId.Any(c => char.IsControl(c) || c == '\uFFFD') || DecodeTime(time) is not { } localTime) unreadable++;
            else logs.Add(new ZkAttendanceLog(userId, localTime));
        }
        return logs;
    }

    private static int RecordSize(int total, int expectedRecords)
    {
        // Someone may clock in between the count and the download, so the nearest layout wins instead of an exact match.
        var (size, difference) = new[] { 40, 16, 8 }.Where(s => total % s == 0)
            .Select(s => (Size: s, Difference: Math.Abs(total / s - expectedRecords)))
            .OrderBy(x => x.Difference).FirstOrDefault();
        if (size == 0 || difference > 50) throw new ZkProtocolException($"Unknown record layout: {total} bytes for {expectedRecords} records.");
        // Old firmware stores only an internal number here, which is not the attendance code. Guessing would mix up people.
        if (size == 8) throw new ZkProtocolException("The 8-byte record layout is not supported.");
        return size;
    }

    private static string ReadText(ReadOnlySpan<byte> field)
    {
        var end = field.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? field : field[..end]).Trim();
    }
}
