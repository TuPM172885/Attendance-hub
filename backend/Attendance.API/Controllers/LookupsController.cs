using Attendance.API.Data;
using Attendance.API.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Controllers;

[ApiController]
[Route("api")]
public class LookupsController(AppDbContext db) : ControllerBase
{
    [HttpGet("organizations")]
    public Task<List<OrganizationDto>> Organizations(CancellationToken ct) =>
        db.Organizations.AsNoTracking().OrderBy(x => x.Code).Select(x => new OrganizationDto(x.Id, x.Code, x.Name, x.IsActive)).ToListAsync(ct);

    [HttpGet("locations")]
    public Task<List<LocationDto>> Locations(CancellationToken ct) =>
        db.Locations.AsNoTracking().OrderBy(x => x.Code).Select(x => new LocationDto(x.Id, x.Code, x.Name, x.Address, x.IsActive)).ToListAsync(ct);

    [HttpGet("device-types")]
    public Task<List<DeviceTypeDto>> DeviceTypes(CancellationToken ct) =>
        db.DeviceTypes.AsNoTracking().OrderBy(x => x.Id).Select(x => new DeviceTypeDto(x.Id, x.Code, x.Name, x.Description)).ToListAsync(ct);
}
