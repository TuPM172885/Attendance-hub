using Attendance.API.Data;
using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncHistories;
using Attendance.API.Entities;
using Attendance.API.Exceptions;
using Attendance.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Services.Implementations;

public class SyncHistoryService(AppDbContext db) : ISyncHistoryService
{
    private static readonly Dictionary<string, string> SortKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = nameof(SyncHistoryDto.Id),
        ["sourceName"] = nameof(SyncHistoryDto.SourceName),
        ["status"] = nameof(SyncHistoryDto.Status),
        ["message"] = nameof(SyncHistoryDto.Message),
        ["totalRecords"] = nameof(SyncHistoryDto.TotalRecords),
        ["completedAt"] = nameof(SyncHistoryDto.CompletedAt),
        ["syncType"] = nameof(SyncHistoryDto.SyncType),
    };

    public Task<PagedResult<SyncHistoryDto>> ListAsync(SyncHistoryQuery query, CancellationToken ct)
    {
        var histories = db.SyncHistories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = QueryExtensions.ContainsPattern(query.Q);
            histories = histories.Where(h => EF.Functions.ILike(h.SourceName, pattern));
        }
        if (query.DeviceId is not null) histories = histories.Where(h => h.DeviceId == query.DeviceId);
        if (query.Status is not null) histories = histories.Where(h => h.Status == query.Status);
        if (query.SyncType is not null) histories = histories.Where(h => h.SyncType == query.SyncType);
        if (query.FromDate is { } from)
        {
            var start = VietnamTime.StartOfDayUtc(from);
            histories = histories.Where(h => h.CompletedAt >= start);
        }
        if (query.ToDate is { } to)
        {
            var end = VietnamTime.StartOfDayUtc(to.AddDays(1));
            histories = histories.Where(h => h.CompletedAt < end);
        }
        return Project(histories).SortBy(query, SortKeys, "completedAt", defaultDescending: true).ToPagedAsync(query, h => h, ct);
    }

    public async Task<SyncHistoryDto> GetAsync(long id, CancellationToken ct) =>
        await Project(db.SyncHistories.AsNoTracking().Where(h => h.Id == id)).SingleOrDefaultAsync(ct)
        ?? throw AppException.NotFound("Lịch sử đồng bộ");

    public async Task<PagedResult<AttendanceRecordDto>> RecordsAsync(long id, PagedQuery query, CancellationToken ct)
    {
        if (!await db.SyncHistories.AnyAsync(h => h.Id == id, ct)) throw AppException.NotFound("Lịch sử đồng bộ");
        return await AttendanceRecordService.Project(db.AttendanceRecords.AsNoTracking().Where(r => r.SyncHistoryId == id))
            .SortBy(query, AttendanceRecordService.SortKeys, "id").ToPagedAsync(query, r => r, ct);
    }

    private static IQueryable<SyncHistoryDto> Project(IQueryable<SyncHistory> histories) => histories.Select(h => new SyncHistoryDto
    {
        Id = h.Id,
        DeviceId = h.DeviceId,
        SourceName = h.SourceName,
        Status = h.Status,
        Message = h.Message,
        TotalRecords = h.TotalRecords,
        SuccessRecords = h.SuccessRecords,
        FailedRecords = h.FailedRecords,
        SkippedRecords = h.SkippedRecords,
        StartedAt = h.StartedAt,
        CompletedAt = h.CompletedAt,
        SyncType = h.SyncType,
        ExecutedBy = h.ExecutedBy,
        IsSimulated = h.IsSimulated,
    });
}
