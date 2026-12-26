using System.Net;
using Attendance.API.Data;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.Devices;
using Attendance.API.Entities;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Attendance.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Attendance.API.Services.Implementations;

public class DeviceService(AppDbContext db, TimeProvider clock) : IDeviceService
{
    private static readonly Dictionary<string, string> SortKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = nameof(Row.Id),
        ["deviceNumber"] = nameof(Row.DeviceNumber),
        ["deviceName"] = nameof(Row.DeviceName),
        ["ipAddress"] = nameof(Row.IpAddress),
        ["port"] = nameof(Row.Port),
        ["deviceTypeName"] = nameof(Row.DeviceTypeName),
        ["locationName"] = nameof(Row.LocationName),
        ["organizationName"] = nameof(Row.OrganizationName),
        ["status"] = nameof(Row.Status),
        ["note"] = nameof(Row.Note),
        ["createdAt"] = nameof(Row.CreatedAt),
    };

    public Task<PagedResult<DeviceDto>> ListAsync(DeviceQuery query, CancellationToken ct) =>
        Rows(query).ToPagedAsync(query, ToDto, ct);

    public async Task<DeviceStatsDto> StatsAsync(CancellationToken ct)
    {
        var active = await db.Devices.CountAsync(d => d.Status == DeviceStatus.Active, ct);
        var total = await db.Devices.CountAsync(ct);
        return new DeviceStatsDto(total, active, total - active);
    }

    public async Task<DeviceDto> GetAsync(long id, CancellationToken ct)
    {
        var row = await Project(db.Devices.AsNoTracking().Where(d => d.Id == id)).SingleOrDefaultAsync(ct);
        return row is null ? throw AppException.NotFound("Thiết bị") : ToDto(row);
    }

    public async Task<DeviceDto> CreateAsync(DeviceRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var device = new Device { CreatedAt = now };
        await ApplyAsync(device, request, ct);
        device.SyncConfiguration = new SyncConfiguration { IsEnabled = false, CreatedAt = now };
        db.Add(device);
        await db.SaveChangesAsync(ct); // One SaveChanges is one transaction for both rows.
        return await GetAsync(device.Id, ct);
    }

    public async Task<DeviceDto> UpdateAsync(long id, DeviceRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(id, ct);
        var device = await db.Devices.Include(d => d.SyncConfiguration).SingleAsync(d => d.Id == id, ct);
        await ApplyAsync(device, request, ct);
        device.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        if (device.Status == DeviceStatus.Inactive)
        {
            var configuration = device.SyncConfiguration;
            if (configuration.IsEnabled || configuration.NextSyncAt is not null) configuration.UpdatedAt = device.UpdatedAt;
            configuration.IsEnabled = false;
            configuration.NextSyncAt = null;
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(id, ct);
        if (await db.AttendanceRecords.AnyAsync(r => r.DeviceId == id, ct) || await db.SyncHistories.AnyAsync(h => h.DeviceId == id, ct))
            throw AppException.DeviceInUse();
        try
        {
            await db.Devices.Where(d => d.Id == id).ExecuteDeleteAsync(ct);
        }
        catch (PostgresException e) when (e.SqlState is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation)
        {
            throw AppException.DeviceInUse();
        }
        await transaction.CommitAsync(ct);
    }

    public async Task<byte[]> ExportAsync(DeviceQuery query, CancellationToken ct)
    {
        var rows = (await Rows(query).ToListAsync(ct)).Select(ToDto);
        string[] header =
        [
            "Số máy", "Tên thiết bị", "Địa chỉ IP", "Cổng mạng", "Loại thiết bị",
            "Địa điểm đặt máy", "Đơn vị sử dụng", "Trạng thái máy", "Ghi chú",
        ];
        return Csv.Write(rows.Select(IEnumerable<object?> (d) =>
        [
            d.DeviceNumber, d.DeviceName, d.IpAddress, d.Port, d.DeviceTypeName,
            d.LocationId is null ? "" : $"[{d.LocationCode}] {d.LocationName}",
            d.OrganizationId is null ? "" : $"[{d.OrganizationCode}] {d.OrganizationName}",
            d.Status == DeviceStatus.Active ? "Áp dụng" : "Ngừng áp dụng", d.Note,
        ]).Prepend(header));
    }

    /// <summary>Serializes writers on one device, so status, configuration and usage checks cannot race.</summary>
    private async Task LockAsync(long id, CancellationToken ct)
    {
        var found = await db.Database.SqlQuery<long>($"SELECT id AS \"Value\" FROM devices WHERE id = {id} FOR UPDATE").ToListAsync(ct);
        if (found.Count == 0) throw AppException.NotFound("Thiết bị");
    }

    private async Task ApplyAsync(Device device, DeviceRequest request, CancellationToken ct)
    {
        if (!IpAddressParser.TryParse(request.IpAddress, out var address))
            throw AppException.Validation("ipAddress", "Địa chỉ IP không hợp lệ.");
        if (!await db.DeviceTypes.AnyAsync(t => t.Id == request.DeviceTypeId, ct))
            throw AppException.Validation("deviceTypeId", "Loại thiết bị không tồn tại.");
        if (request.OrganizationId is not null && !await db.Organizations.AnyAsync(o => o.Id == request.OrganizationId, ct))
            throw AppException.Validation("organizationId", "Đơn vị sử dụng không tồn tại.");
        if (request.LocationId is not null && !await db.Locations.AnyAsync(l => l.Id == request.LocationId, ct))
            throw AppException.Validation("locationId", "Địa điểm đặt máy không tồn tại.");

        device.DeviceNumber = request.DeviceNumber!.Value;
        device.DeviceName = request.DeviceName!.Trim();
        device.IpAddress = address;
        device.Port = request.Port!.Value;
        device.DeviceTypeId = request.DeviceTypeId!.Value;
        device.OrganizationId = request.OrganizationId;
        device.LocationId = request.LocationId;
        device.Status = request.Status!.Value;
        device.Note = NullIfBlank(request.Note);
        device.SerialNumber = NullIfBlank(request.SerialNumber);
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private IQueryable<Row> Rows(DeviceQuery query)
    {
        var devices = db.Devices.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = QueryExtensions.ContainsPattern(query.Q);
            devices = devices.Where(d => EF.Functions.ILike(d.DeviceName, pattern) ||
                EF.Functions.ILike(d.DeviceNumber.ToString(), pattern) ||
                EF.Functions.ILike(AppDbContext.HostText(d.IpAddress), pattern));
        }
        if (query.Status is not null) devices = devices.Where(d => d.Status == query.Status);
        if (query.DeviceTypeId is not null) devices = devices.Where(d => d.DeviceTypeId == query.DeviceTypeId);
        if (query.OrganizationId is not null) devices = devices.Where(d => d.OrganizationId == query.OrganizationId);
        if (query.LocationId is not null) devices = devices.Where(d => d.LocationId == query.LocationId);
        return Project(devices).SortBy(query, SortKeys, "deviceNumber");
    }

    private static IQueryable<Row> Project(IQueryable<Device> devices) => devices.Select(d => new Row
    {
        Id = d.Id,
        DeviceNumber = d.DeviceNumber,
        DeviceName = d.DeviceName,
        IpAddress = d.IpAddress,
        Port = d.Port,
        DeviceTypeId = d.DeviceTypeId,
        DeviceTypeName = d.DeviceType.Name,
        OrganizationId = d.OrganizationId,
        OrganizationCode = d.Organization!.Code,
        OrganizationName = d.Organization!.Name,
        LocationId = d.LocationId,
        LocationCode = d.Location!.Code,
        LocationName = d.Location!.Name,
        Status = d.Status,
        Note = d.Note,
        SerialNumber = d.SerialNumber,
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt,
    });

    private static DeviceDto ToDto(Row r) => new(
        r.Id, r.DeviceNumber, r.DeviceName, r.IpAddress.ToString(), r.Port, r.DeviceTypeId, r.DeviceTypeName,
        r.OrganizationId, r.OrganizationCode, r.OrganizationName, r.LocationId, r.LocationCode, r.LocationName,
        r.Status, r.Note, r.SerialNumber, r.CreatedAt, r.UpdatedAt);

    private sealed class Row
    {
        public long Id { get; init; }
        public int DeviceNumber { get; init; }
        public string DeviceName { get; init; } = "";
        public IPAddress IpAddress { get; init; } = IPAddress.None;
        public int Port { get; init; }
        public long DeviceTypeId { get; init; }
        public string DeviceTypeName { get; init; } = "";
        public long? OrganizationId { get; init; }
        public string? OrganizationCode { get; init; }
        public string? OrganizationName { get; init; }
        public long? LocationId { get; init; }
        public string? LocationCode { get; init; }
        public string? LocationName { get; init; }
        public DeviceStatus Status { get; init; }
        public string? Note { get; init; }
        public string? SerialNumber { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }
}
