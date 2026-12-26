using System.Net;
using Attendance.API.DTOs.Common;

namespace Attendance.API.Integrations.AttendanceDevices;

public record DeviceConnectionInfo(long DeviceId, IPAddress IpAddress, int Port, string DeviceTypeCode);

public record AttendanceReadFilter(DateOnly FromDate, DateOnly ToDate, string? AttendanceCode);

public record DeviceAttendanceEvent(string DeviceUserId, DateTime EventTimeUtc);

/// <summary>Seam for a real device adapter in a later phase. Phase 1 registers only the mock.</summary>
public interface IAttendanceDeviceReader
{
    Task<IReadOnlyList<DeviceAttendanceEvent>> ReadAsync(
        DeviceConnectionInfo connection, AttendanceReadFilter filter, CancellationToken cancellationToken);
}

/// <summary>
/// Returns four fixed sample events on the first requested day. It never opens a network connection,
/// and equal input always gives equal events so repeated syncs are recognized as duplicates.
/// </summary>
public class MockAttendanceDeviceReader : IAttendanceDeviceReader
{
    private static readonly TimeOnly[] Times = [new(8, 15), new(11, 30), new(14, 0), new(17, 35)];

    public Task<IReadOnlyList<DeviceAttendanceEvent>> ReadAsync(
        DeviceConnectionInfo connection, AttendanceReadFilter filter, CancellationToken cancellationToken)
    {
        IReadOnlyList<DeviceAttendanceEvent> events = Times
            .Select((time, i) => new DeviceAttendanceEvent(filter.AttendanceCode ?? $"NV{1001 + i % 2}", VietnamTime.ToUtc(filter.FromDate, time)))
            .ToList();
        return Task.FromResult(events);
    }
}
