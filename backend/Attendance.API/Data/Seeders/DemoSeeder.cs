using System.Net;
using Attendance.API.Entities;
using Attendance.API.Enums;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Data.Seeders;

/// <summary>
/// Synthetic development data. Lookups are added when missing; demo devices, histories and records are only
/// written while those tables are all empty, so running the command again never duplicates or overwrites user data.
/// </summary>
public class DemoSeeder(AppDbContext db)
{
    private const string Admin = "admin@example.test";

    public async Task<string> RunAsync(CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await SeedLookupsAsync(ct);

        if (await db.Devices.AnyAsync(ct) || await db.SyncHistories.AnyAsync(ct) || await db.AttendanceRecords.AnyAsync(ct))
        {
            await transaction.CommitAsync(ct);
            return "Đã có dữ liệu thiết bị/lịch sử: giữ nguyên, chỉ bổ sung danh mục còn thiếu.";
        }

        var devices = await SeedDevicesAsync(ct);
        var records = await SeedHistoriesAsync(devices, ct);
        await transaction.CommitAsync(ct);
        return $"Đã tạo {devices.Count} thiết bị, 21 lịch sử, {records} bản ghi chấm công.";
    }

    private async Task SeedLookupsAsync(CancellationToken ct)
    {
        Organization[] organizations =
        [
            new() { Code = "DV001", Name = "Đơn vị A" },
            new() { Code = "DV002", Name = "Đơn vị B" },
            new() { Code = "DV007", Name = "Đơn vị G" },
            new() { Code = "DV008", Name = "Phòng Công nghệ thông tin" },
        ];
        Location[] locations =
        [
            new() { Code = "HN01", Name = "Văn phòng Hà Nội" },
            new() { Code = "HP01", Name = "Văn phòng Hải Phòng" },
            new() { Code = "DN01", Name = "Văn phòng Đà Nẵng" },
            new() { Code = "HN02", Name = "Tòa nhà điều hành" },
        ];
        const string metadataOnly = "Chỉ là metadata phân loại, chưa hỗ trợ giao tiếp thật.";
        DeviceType[] types =
        [
            new() { Code = "RONALD_JACK", Name = "Ronald Jack", Description = metadataOnly },
            new() { Code = "ZKTECO", Name = "ZKTeco", Description = "Đọc log chấm công qua TCP, cổng mặc định 4370." },
            new() { Code = "BIOSTAR", Name = "BioStar", Description = metadataOnly },
        ];

        var organizationCodes = await db.Organizations.Select(x => x.Code).ToListAsync(ct);
        var locationCodes = await db.Locations.Select(x => x.Code).ToListAsync(ct);
        var typeCodes = await db.DeviceTypes.Select(x => x.Code).ToListAsync(ct);
        db.AddRange(organizations.ExceptBy(organizationCodes, x => x.Code));
        db.AddRange(locations.ExceptBy(locationCodes, x => x.Code));
        db.AddRange(types.ExceptBy(typeCodes, x => x.Code));
        await db.SaveChangesAsync(ct);
    }

    private async Task<List<Device>> SeedDevicesAsync(CancellationToken ct)
    {
        string[] names =
        [
            "MCC cổng A - Tầng 1", "MCC cổng B - Tầng 1", "MCC đơn vị G", "MCC văn phòng hành chính",
            "MCC khối kỹ thuật", "MCC khu vực lễ tân", "MCC nhà ăn nhân viên", "MCC cổng phụ",
        ];
        string[] schedules = ["5 phút, 09:00 và 18:00", "Hằng ngày lúc 08:00", "Hằng ngày lúc 18:00"];
        string[] organizationOrder = ["DV001", "DV002", "DV007", "DV008"];
        string[] locationOrder = ["HN01", "HP01", "DN01", "HN02"];
        var organizations = await db.Organizations.ToDictionaryAsync(x => x.Code, x => x.Id, ct);
        var locations = await db.Locations.ToDictionaryAsync(x => x.Code, x => x.Id, ct);
        var types = await db.DeviceTypes.ToDictionaryAsync(x => x.Code, x => x.Id, ct);
        var createdAt = new DateTime(2026, 12, 1, 1, 0, 0, DateTimeKind.Utc);

        var devices = Enumerable.Range(0, 27).Select(i =>
        {
            var active = i % 9 != 8;
            // The last three devices have no schedule yet.
            var schedule = i < 24 ? schedules[i % 3] : null;
            return new Device
            {
                DeviceNumber = 101 + i,
                DeviceName = names[i % 8] + (i >= 8 ? $" - {i / 8 + 1}" : ""),
                // The last device shares the first device's IP on another port.
                IpAddress = IPAddress.Parse(i == 26 ? "192.168.1.10" : $"192.168.{1 + i / 10}.{10 + i % 10}"),
                Port = 4370 + i % 3,
                DeviceTypeId = types[i > 0 && i % 7 == 0 ? "ZKTECO" : i == 11 ? "BIOSTAR" : "RONALD_JACK"],
                LocationId = locations[locationOrder[i % 4]],
                OrganizationId = organizations[organizationOrder[i % 4]],
                Status = active ? DeviceStatus.Active : DeviceStatus.Inactive,
                Note = i == 0 ? "Thiết bị cổng chính" : i == 26 ? "Thiết bị dự phòng, chưa phát sinh dữ liệu" : null,
                SerialNumber = $"DEMO-RJ-{i + 1:0000}",
                CreatedAt = createdAt,
                SyncConfiguration = new SyncConfiguration
                {
                    IsEnabled = active && schedule is not null && i % 4 != 3,
                    Schedule = schedule,
                    CreatedAt = createdAt,
                },
            };
        }).ToList();

        // One round trip per row keeps generated ids in device-number order.
        foreach (var device in devices)
        {
            db.Add(device);
            await db.SaveChangesAsync(ct);
        }
        return devices;
    }

    private async Task<int> SeedHistoriesAsync(List<Device> devices, CancellationToken ct)
    {
        var recordCount = 0;
        for (var i = 0; i < 21; i++)
        {
            var device = devices[i % 18];
            var success = i % 7 == 6 ? 0 : i % 5 == 4 ? 3 : 4;
            var failed = i % 7 == 6 ? 4 : i % 5 == 4 ? 1 : 0;
            var day = new DateTime(2026, 12, 24 - i % 6, 0, 0, 0, DateTimeKind.Utc);
            var completedAt = day.AddHours(10).AddMinutes(i);
            var history = new SyncHistory
            {
                DeviceId = device.Id,
                SourceName = device.DeviceName,
                Status = failed == 0 ? SyncStatus.Success : success == 0 ? SyncStatus.Failed : SyncStatus.Partial,
                Message = $"Thành công: {success} · Lỗi: {failed} · Bỏ qua: 0",
                TotalRecords = success + failed,
                SuccessRecords = success,
                FailedRecords = failed,
                SkippedRecords = 0,
                StartedAt = completedAt.AddSeconds(-30),
                CompletedAt = completedAt,
                SyncType = (i % 3) switch { 0 => SyncType.Import, 1 => SyncType.Manual, _ => SyncType.Auto },
                ExecutedBy = Admin,
                IsSimulated = true,
                OperationId = new Guid(i + 1, 0, 0, new byte[8]),
            };
            db.Add(history);

            if (history.SyncType != SyncType.Import && success > 0 &&
                !(device.SyncConfiguration.LastConnectedAt > history.StartedAt))
            {
                device.SyncConfiguration.LastConnectedAt = history.StartedAt;
                device.SyncConfiguration.LastConnectionInfo = "[DEMO][EVENT_SYNC]";
            }

            for (var j = 0; j < success; j++)
            {
                db.Add(new AttendanceRecord
                {
                    AttendanceCode = $"NV{100 + i * 4 + j:0000}",
                    DeviceId = device.Id,
                    EventTime = day.AddHours(j + 1).AddMinutes(15),
                    ImportStatus = ImportStatus.Imported,
                    ImportedBy = Admin,
                    ImportedAt = completedAt,
                    SyncHistory = history,
                    Source = AttendanceSource.Demo,
                    CreatedAt = completedAt,
                });
                recordCount++;
            }
            await db.SaveChangesAsync(ct);
        }
        return recordCount;
    }
}
