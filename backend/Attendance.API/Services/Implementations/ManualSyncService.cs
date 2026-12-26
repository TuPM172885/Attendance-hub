using Attendance.API.Data;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.ManualSync;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Attendance.API.Integrations.AttendanceDevices;
using Attendance.API.Services.Interfaces;
using Attendance.API.Services.Previews;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Services.Implementations;

public class ManualSyncService(AppDbContext db, IAttendanceDeviceReader reader, PreviewStore previews, TimeProvider clock) : IManualSyncService
{
    public async Task<ManualPreviewDto> ConnectAsync(ManualConnectRequest request, CancellationToken ct)
    {
        if (!IpAddressParser.TryParse(request.IpAddress, out var address))
            throw AppException.Validation("ipAddress", "Địa chỉ IP không hợp lệ.");
        var device = await db.Devices.AsNoTracking().Include(d => d.DeviceType)
            .SingleOrDefaultAsync(d => d.IpAddress == address && d.Port == request.Port && d.DeviceTypeId == request.DeviceTypeId, ct);
        if (device is null || (request.DeviceId is not null && request.DeviceId != device.Id))
            throw AppException.Conflict("DEVICE_ENDPOINT_MISMATCH", "Không khớp thiết bị",
                "Địa chỉ IP, cổng và loại thiết bị không khớp với thiết bị đã khai báo.");
        if (device.Status != DeviceStatus.Active)
            throw AppException.Conflict("DEVICE_INACTIVE", "Thiết bị ngừng áp dụng", "Chỉ đồng bộ được thiết bị đang áp dụng.");

        var code = string.IsNullOrWhiteSpace(request.AttendanceCode) ? null : request.AttendanceCode.Trim();
        var events = await reader.ReadAsync(
            new DeviceConnectionInfo(device.Id, device.IpAddress, device.Port, device.DeviceType.Code),
            new AttendanceReadFilter(request.FromDate!.Value, request.ToDate!.Value, code), ct);

        var now = clock.GetUtcNow().UtcDateTime;
        await db.SyncConfigurations.Where(c => c.DeviceId == device.Id).ExecuteUpdateAsync(set => set
            .SetProperty(c => c.LastConnectedAt, now)
            .SetProperty(c => c.LastConnectionInfo, "[DEMO][MANUAL_SYNC]"), ct);

        var batch = previews.Add(SyncType.Manual,
            events.Select(e => new PreviewEvent(e.DeviceUserId, device.Id, e.EventTimeUtc)).ToList(), failed: 0, skipped: 0,
            new DeviceSnapshot(device.Id, device.IpAddress, device.Port, device.DeviceTypeId));
        return new ManualPreviewDto(batch.Id, IsSimulated: true, batch.ExpiresAt, events.Count, events.Select(e => new ManualPreviewItemDto(
            device.Id, e.EventTimeUtc, device.IpAddress.ToString(), device.Port, device.SerialNumber, e.DeviceUserId,
            VietnamTime.DateOf(e.EventTimeUtc), VietnamTime.TimeOf(e.EventTimeUtc))).ToList());
    }
}
