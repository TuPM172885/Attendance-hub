using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncConfigurations;
using Attendance.API.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Attendance.API.Controllers;

[ApiController]
[Route("api/sync-configurations")]
public class SyncConfigurationsController(ISyncConfigurationService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<SyncConfigurationDto>> List([FromQuery] SyncConfigurationQuery query, CancellationToken ct) => service.ListAsync(query, ct);

    [HttpGet("stats")]
    public Task<SyncConfigurationStatsDto> Stats(CancellationToken ct) => service.StatsAsync(ct);

    [HttpGet("{deviceId:long}")]
    public Task<SyncConfigurationDto> Get(long deviceId, CancellationToken ct) => service.GetAsync(deviceId, ct);

    [HttpPut("{deviceId:long}")]
    public Task<SyncConfigurationDto> Update(long deviceId, SyncConfigurationRequest request, CancellationToken ct) =>
        service.UpdateAsync(deviceId, request, ct);

    [HttpPatch("{deviceId:long}/status")]
    public Task<SyncConfigurationDto> SetStatus(long deviceId, SyncStatusRequest request, CancellationToken ct) =>
        service.SetStatusAsync(deviceId, request.IsEnabled!.Value, ct);

    [HttpPatch("status")]
    public Task<BulkSyncStatusDto> SetAllStatus(SyncStatusRequest request, CancellationToken ct) =>
        service.SetAllStatusAsync(request.IsEnabled!.Value, ct);
}
