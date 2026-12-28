using Attendance.API.Data;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.ManualSync;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Attendance.API.Integrations.AttendanceDevices;
using Attendance.API.Integrations.AttendanceDevices.ZkTeco;
using Attendance.API.Services.Interfaces;
using Attendance.API.Services.Previews;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Services.Implementations;

public class ManualSyncService(AppDbContext db, IAttendanceDeviceReader reader, PreviewStore previews, TimeProvider clock) : IManualSyncService
{
    private const int MaxSimulatedDays = 31;
    private const int MaxPreviewItems = 1000;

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

        if (device.DeviceType.Code != ZkTecoDeviceReader.DeviceTypeCode) ValidateSimulatedRange(request);

        var code = string.IsNullOrWhiteSpace(request.AttendanceCode) ? null : request.AttendanceCode.Trim();
        var (isSimulated, events) = await reader.ReadAsync(
            new DeviceConnectionInfo(device.Id, device.IpAddress, device.Port, device.DeviceType.Code, request.Password),
            new AttendanceReadFilter(request.FromDate, request.ToDate, code), ct);

        var now = clock.GetUtcNow().UtcDateTime;
        await db.SyncConfigurations.Where(c => c.DeviceId == device.Id).ExecuteUpdateAsync(set => set
            .SetProperty(c => c.LastConnectedAt, now)
            .SetProperty(c => c.LastConnectionInfo, isSimulated ? "[DEMO][MANUAL_SYNC]" : $"[{device.DeviceType.Code}][MANUAL_SYNC]"), ct);

        var batch = previews.Add(SyncType.Manual,
            events.Select(e => new PreviewEvent(e.DeviceUserId, device.Id, e.EventTimeUtc)).ToList(), failed: 0, skipped: 0,
            new DeviceSnapshot(device.Id, device.IpAddress, device.Port, device.DeviceTypeId), isSimulated);
        return new ManualPreviewDto(batch.Id, isSimulated, batch.ExpiresAt, events.Count, events.TakeLast(MaxPreviewItems).Select(e => new ManualPreviewItemDto(
            device.Id, e.EventTimeUtc, device.IpAddress.ToString(), device.Port, device.SerialNumber, e.DeviceUserId,
            VietnamTime.DateOf(e.EventTimeUtc), VietnamTime.TimeOf(e.EventTimeUtc))).ToList());
    }

    private static void ValidateSimulatedRange(ManualConnectRequest request)
    {
        if (request.FromDate is not { } from) throw AppException.Validation("fromDate", "Từ ngày là bắt buộc.");
        if (request.ToDate is not { } to) throw AppException.Validation("toDate", "Đến ngày là bắt buộc.");
        if (to.DayNumber - from.DayNumber >= MaxSimulatedDays)
            throw AppException.Validation("toDate", $"Khoảng truy vấn tối đa {MaxSimulatedDays} ngày.");
    }
}
