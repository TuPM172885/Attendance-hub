using Attendance.API.DTOs.Common;
using Attendance.API.Enums;

namespace Attendance.API.DTOs.SyncHistories;

public class SyncHistoryQuery : DateRangeQuery
{
    public string? Q { get; set; }
    public long? DeviceId { get; set; }
    public SyncStatus? Status { get; set; }
    public SyncType? SyncType { get; set; }
}

public class SyncHistoryDto
{
    public long Id { get; init; }
    public long? DeviceId { get; init; }
    public required string SourceName { get; init; }
    public SyncStatus Status { get; init; }
    public required string Message { get; init; }
    public int TotalRecords { get; init; }
    public int SuccessRecords { get; init; }
    public int FailedRecords { get; init; }
    public int SkippedRecords { get; init; }
    public DateTime StartedAt { get; init; }
    public DateTime CompletedAt { get; init; }
    public SyncType SyncType { get; init; }
    public required string ExecutedBy { get; init; }
    public bool IsSimulated { get; init; }
}
