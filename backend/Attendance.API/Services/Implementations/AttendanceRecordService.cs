using Attendance.API.Data;
using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.Entities;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Attendance.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Services.Implementations;

public class AttendanceRecordService(AppDbContext db) : IAttendanceRecordService
{
    internal static readonly Dictionary<string, string> SortKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = nameof(AttendanceRecordDto.Id),
        ["attendanceCode"] = nameof(AttendanceRecordDto.AttendanceCode),
        ["eventTime"] = nameof(AttendanceRecordDto.EventTime),
        ["deviceName"] = nameof(AttendanceRecordDto.DeviceName),
        ["importStatus"] = nameof(AttendanceRecordDto.ImportStatus),
        ["importedBy"] = nameof(AttendanceRecordDto.ImportedBy),
        ["importedAt"] = nameof(AttendanceRecordDto.ImportedAt),
    };

    public Task<PagedResult<AttendanceRecordDto>> ListAsync(AttendanceRecordQuery query, CancellationToken ct)
    {
        var records = db.AttendanceRecords.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = QueryExtensions.ContainsPattern(query.Q);
            records = records.Where(r => EF.Functions.ILike(r.AttendanceCode, pattern));
        }
        if (query.DeviceId is not null) records = records.Where(r => r.DeviceId == query.DeviceId);
        if (query.ImportStatus is not null) records = records.Where(r => r.ImportStatus == query.ImportStatus);
        if (query.FromDate is { } from)
        {
            var start = VietnamTime.StartOfDayUtc(from);
            records = records.Where(r => r.EventTime >= start);
        }
        if (query.ToDate is { } to)
        {
            var end = VietnamTime.StartOfDayUtc(to.AddDays(1));
            records = records.Where(r => r.EventTime < end);
        }
        return Project(records).SortBy(query, SortKeys, "eventTime", defaultDescending: true).ToPagedAsync(query, r => r, ct);
    }

    public async Task<AttendanceStatsDto> StatsAsync(CancellationToken ct) => new(
        await db.AttendanceRecords.CountAsync(ct),
        await db.AttendanceRecords.CountAsync(r => r.ImportStatus == ImportStatus.Imported, ct),
        await db.Devices.CountAsync(d => db.AttendanceRecords.Any(r => r.DeviceId == d.Id), ct));

    public async Task<AttendanceRecordDto> GetAsync(long id, CancellationToken ct) =>
        await Project(db.AttendanceRecords.AsNoTracking().Where(r => r.Id == id)).SingleOrDefaultAsync(ct)
        ?? throw AppException.NotFound("Bản ghi chấm công");

    internal static IQueryable<AttendanceRecordDto> Project(IQueryable<AttendanceRecord> records) => records.Select(r => new AttendanceRecordDto
    {
        Id = r.Id,
        AttendanceCode = r.AttendanceCode,
        DeviceId = r.DeviceId,
        DeviceName = r.Device.DeviceName,
        EventTime = r.EventTime,
        ImportStatus = r.ImportStatus,
        ImportedBy = r.ImportedBy,
        ImportedAt = r.ImportedAt,
        SyncHistoryId = r.SyncHistoryId,
        Source = r.Source,
    });
}
