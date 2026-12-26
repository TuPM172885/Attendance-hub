using Attendance.API.DTOs.Common;
using Attendance.API.Enums;

namespace Attendance.API.DTOs.AttendanceRecords;

public class AttendanceRecordQuery : DateRangeQuery
{
    public string? Q { get; set; }
    public long? DeviceId { get; set; }
    public ImportStatus? ImportStatus { get; set; }
}

public class AttendanceRecordDto
{
    public long Id { get; init; }
    public required string AttendanceCode { get; init; }
    public long DeviceId { get; init; }
    public required string DeviceName { get; init; }
    public DateTime EventTime { get; init; }
    public DateOnly RecordDate => VietnamTime.DateOf(EventTime);
    public TimeOnly RecordTime => VietnamTime.TimeOf(EventTime);
    public ImportStatus ImportStatus { get; init; }
    public required string ImportedBy { get; init; }
    public DateTime ImportedAt { get; init; }
    public long? SyncHistoryId { get; init; }
    public AttendanceSource Source { get; init; }
}

public record AttendanceStatsDto(int Total, int Imported, int DevicesWithData);

public record ImportPreviewItemDto(
    int RowNumber, string? AttendanceCode, long? DeviceId, string? DeviceNumber, string? DeviceName, string? IpAddress,
    int? Port, string? SerialNumber, DateTime? EventTime, DateOnly? RecordDate, TimeOnly? RecordTime,
    ImportRowStatus Status, string? ErrorMessage);

public record ImportPreviewDto(
    Guid PreviewId, DateTime ExpiresAt, int TotalRecords, int ValidRecords, int FailedRecords, int SkippedRecords,
    bool PreviewTruncated, IReadOnlyList<ImportPreviewItemDto> Items);
