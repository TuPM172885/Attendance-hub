using System.ComponentModel.DataAnnotations;
using Attendance.API.DTOs.Common;
using Attendance.API.Enums;

namespace Attendance.API.DTOs.SyncConfigurations;

public class SyncConfigurationQuery : PagedQuery
{
    public string? Q { get; set; }
    public LatestSyncStatus? SyncStatus { get; set; }
    public bool? IsEnabled { get; set; }
}

public class SyncConfigurationRequest
{
    [StringLength(255, ErrorMessage = "Lịch chạy tối đa 255 ký tự.")]
    public string? Schedule { get; set; }

    [Required(ErrorMessage = "Trạng thái lịch là bắt buộc.")]
    public bool? IsEnabled { get; set; }
}

public class SyncStatusRequest
{
    [Required(ErrorMessage = "Trạng thái lịch là bắt buộc.")]
    public bool? IsEnabled { get; set; }
}

public record SyncConfigurationDto(
    long DeviceId, string DeviceName, DeviceStatus DeviceStatus, string IpAddress, int Port,
    int TotalRecords, LatestSyncStatus SyncStatus, DateTime? LastConnectedAt, string? LastConnectionInfo,
    DateTime? LastSyncAt, string? Schedule, bool IsEnabled, DateTime? NextSyncAt);

public record SyncConfigurationStatsDto(int Total, int Enabled, int Disabled);

/// <summary>Skipped devices are Inactive or have no schedule.</summary>
public record BulkSyncStatusDto(int Updated, int Skipped);
