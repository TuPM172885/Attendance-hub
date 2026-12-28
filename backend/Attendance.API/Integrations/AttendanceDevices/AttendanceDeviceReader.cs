using System.Net;
using Attendance.API.DTOs.Common;
using Attendance.API.Integrations.AttendanceDevices.ZkTeco;

namespace Attendance.API.Integrations.AttendanceDevices;

/// <param name="Password">Used for this one connection only. It must never be stored or logged.</param>
public record DeviceConnectionInfo(long DeviceId, IPAddress IpAddress, int Port, string DeviceTypeCode, string? Password = null)
{
    /// <summary>Replaces the generated text so that logging this record cannot reveal the password.</summary>
    public override string ToString() => $"{DeviceTypeCode} #{DeviceId} {IpAddress}:{Port}";
}

/// <summary>A null bound is open: without dates the whole log is read.</summary>
public record AttendanceReadFilter(DateOnly? FromDate, DateOnly? ToDate, string? AttendanceCode);

public record DeviceAttendanceEvent(string DeviceUserId, DateTime EventTimeUtc);

/// <param name="IsSimulated">True when the events are samples that did not come from a device.</param>
public record DeviceReadResult(bool IsSimulated, IReadOnlyList<DeviceAttendanceEvent> Events);

public interface IAttendanceDeviceReader
{
    Task<DeviceReadResult> ReadAsync(
        DeviceConnectionInfo connection, AttendanceReadFilter filter, CancellationToken cancellationToken);
}

/// <summary>Picks the adapter by device type. Types without a real adapter still get sample data.</summary>
public class AttendanceDeviceReaderRouter(ZkTecoDeviceReader zkTeco, MockAttendanceDeviceReader mock) : IAttendanceDeviceReader
{
    public Task<DeviceReadResult> ReadAsync(
        DeviceConnectionInfo connection, AttendanceReadFilter filter, CancellationToken cancellationToken)
    {
        IAttendanceDeviceReader reader = connection.DeviceTypeCode == ZkTecoDeviceReader.DeviceTypeCode ? zkTeco : mock;
        return reader.ReadAsync(connection, filter, cancellationToken);
    }
}

/// <summary>
/// Returns four fixed sample events on the first requested day. It never opens a network connection,
/// and equal input always gives equal events so repeated syncs are recognized as duplicates.
/// </summary>
public class MockAttendanceDeviceReader : IAttendanceDeviceReader
{
    private static readonly TimeOnly[] Times = [new(8, 15), new(11, 30), new(14, 0), new(17, 35)];

    public Task<DeviceReadResult> ReadAsync(
        DeviceConnectionInfo connection, AttendanceReadFilter filter, CancellationToken cancellationToken)
    {
        var day = filter.FromDate ?? throw new ArgumentException("Sample data needs a start date.", nameof(filter));
        IReadOnlyList<DeviceAttendanceEvent> events = Times
            .Select((time, i) => new DeviceAttendanceEvent(filter.AttendanceCode ?? $"NV{1001 + i % 2}", VietnamTime.ToUtc(day, time)))
            .ToList();
        return Task.FromResult(new DeviceReadResult(IsSimulated: true, events));
    }
}
