using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncConfigurations;

namespace Attendance.API.Services.Interfaces;

public interface ISyncConfigurationService
{
    Task<PagedResult<SyncConfigurationDto>> ListAsync(SyncConfigurationQuery query, CancellationToken ct);
    Task<SyncConfigurationStatsDto> StatsAsync(CancellationToken ct);
    Task<SyncConfigurationDto> GetAsync(long deviceId, CancellationToken ct);
    Task<SyncConfigurationDto> UpdateAsync(long deviceId, SyncConfigurationRequest request, CancellationToken ct);
    Task<SyncConfigurationDto> SetStatusAsync(long deviceId, bool isEnabled, CancellationToken ct);
    Task<BulkSyncStatusDto> SetAllStatusAsync(bool isEnabled, CancellationToken ct);
}
