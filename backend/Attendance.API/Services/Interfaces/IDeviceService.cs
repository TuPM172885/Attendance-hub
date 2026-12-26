using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.Devices;

namespace Attendance.API.Services.Interfaces;

public interface IDeviceService
{
    Task<PagedResult<DeviceDto>> ListAsync(DeviceQuery query, CancellationToken ct);
    Task<DeviceStatsDto> StatsAsync(CancellationToken ct);
    Task<DeviceDto> GetAsync(long id, CancellationToken ct);
    Task<DeviceDto> CreateAsync(DeviceRequest request, CancellationToken ct);
    Task<DeviceDto> UpdateAsync(long id, DeviceRequest request, CancellationToken ct);
    Task DeleteAsync(long id, CancellationToken ct);
    Task<byte[]> ExportAsync(DeviceQuery query, CancellationToken ct);
}
