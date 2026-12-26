using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.Devices;
using Attendance.API.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Attendance.API.Controllers;

[ApiController]
[Route("api/devices")]
public class DevicesController(IDeviceService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<DeviceDto>> List([FromQuery] DeviceQuery query, CancellationToken ct) => service.ListAsync(query, ct);

    [HttpGet("stats")]
    public Task<DeviceStatsDto> Stats(CancellationToken ct) => service.StatsAsync(ct);

    [HttpGet("export")]
    public async Task<FileContentResult> Export([FromQuery] DeviceQuery query, CancellationToken ct) =>
        File(await service.ExportAsync(query, ct), "text/csv; charset=utf-8", "devices.csv");

    [HttpGet("{id:long}")]
    public Task<DeviceDto> Get(long id, CancellationToken ct) => service.GetAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<DeviceDto>> Create(DeviceRequest request, CancellationToken ct)
    {
        var device = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = device.Id }, device);
    }

    [HttpPut("{id:long}")]
    public Task<DeviceDto> Update(long id, DeviceRequest request, CancellationToken ct) => service.UpdateAsync(id, request, ct);

    [HttpDelete("{id:long}")]
    public async Task<NoContentResult> Delete(long id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }
}
