using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncHistories;
using Attendance.API.Enums;

namespace Attendance.API.Services.Interfaces;

public interface ISyncHistoryService
{
    Task<PagedResult<SyncHistoryDto>> ListAsync(SyncHistoryQuery query, CancellationToken ct);
    Task<SyncHistoryDto> GetAsync(long id, CancellationToken ct);
    Task<PagedResult<AttendanceRecordDto>> RecordsAsync(long id, PagedQuery query, CancellationToken ct);
}

public interface IAttendanceRecordService
{
    Task<PagedResult<AttendanceRecordDto>> ListAsync(AttendanceRecordQuery query, CancellationToken ct);
    Task<AttendanceStatsDto> StatsAsync(CancellationToken ct);
    Task<AttendanceRecordDto> GetAsync(long id, CancellationToken ct);
}

public interface IAttendanceImportService
{
    Task<byte[]> TemplateAsync(CancellationToken ct);
    Task<ImportPreviewDto> PreviewAsync(Stream file, CancellationToken ct);
}

public interface IAttendancePersistenceService
{
    /// <summary>
    /// Saves a preview as one history plus its records, atomically. Safe to repeat: the preview id is the
    /// operation id, so retries and concurrent submits all get the first result.
    /// </summary>
    Task<BatchResultDto> CommitAsync(Guid previewId, SyncType type, CancellationToken ct);
}
