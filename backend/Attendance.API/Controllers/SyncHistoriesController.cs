using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncHistories;
using Attendance.API.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Attendance.API.Controllers;

[ApiController]
[Route("api/sync-histories")]
public class SyncHistoriesController(ISyncHistoryService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<SyncHistoryDto>> List([FromQuery] SyncHistoryQuery query, CancellationToken ct) => service.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    public Task<SyncHistoryDto> Get(long id, CancellationToken ct) => service.GetAsync(id, ct);

    [HttpGet("{id:long}/records")]
    public Task<PagedResult<AttendanceRecordDto>> Records(long id, [FromQuery] PagedQuery query, CancellationToken ct) =>
        service.RecordsAsync(id, query, ct);
}
