using System.Net;
using Attendance.API.Data;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncConfigurations;
using Attendance.API.Entities;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Attendance.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Services.Implementations;

/// <summary>Stores schedule settings only. Nothing in this application reads them to start a sync.</summary>
public class SyncConfigurationService(AppDbContext db, TimeProvider clock) : ISyncConfigurationService
{
    private static readonly Dictionary<string, string> SortKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["deviceName"] = nameof(Row.DeviceName),
        ["ipAddress"] = nameof(Row.IpAddress),
        ["port"] = nameof(Row.Port),
        ["totalRecords"] = nameof(Row.TotalRecords),
        ["syncStatus"] = nameof(Row.LatestStatus),
        ["lastConnectedAt"] = nameof(Row.LastConnectedAt),
        ["lastSyncAt"] = nameof(Row.LastSyncAt),
        ["schedule"] = nameof(Row.Schedule),
        ["isEnabled"] = nameof(Row.IsEnabled),
        ["nextSyncAt"] = nameof(Row.NextSyncAt),
        ["deviceNumber"] = nameof(Row.DeviceNumber),
    };

    public Task<PagedResult<SyncConfigurationDto>> ListAsync(SyncConfigurationQuery query, CancellationToken ct)
    {
        var devices = db.Devices.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = QueryExtensions.ContainsPattern(query.Q);
            devices = devices.Where(d => EF.Functions.ILike(d.DeviceName, pattern) ||
                EF.Functions.ILike(AppDbContext.HostText(d.IpAddress), pattern));
        }
        if (query.IsEnabled is not null) devices = devices.Where(d => d.SyncConfiguration.IsEnabled == query.IsEnabled);

        var rows = Project(devices);
        if (query.SyncStatus is LatestSyncStatus.None) rows = rows.Where(r => r.LatestStatus == null);
        else if (query.SyncStatus is not null)
        {
            var status = (SyncStatus)query.SyncStatus.Value;
            rows = rows.Where(r => r.LatestStatus == status);
        }
        return rows.SortBy(query, SortKeys, "deviceNumber").ToPagedAsync(query, ToDto, ct);
    }

    public async Task<SyncConfigurationStatsDto> StatsAsync(CancellationToken ct)
    {
        var total = await db.SyncConfigurations.CountAsync(ct);
        var enabled = await db.SyncConfigurations.CountAsync(c => c.IsEnabled, ct);
        return new SyncConfigurationStatsDto(total, enabled, total - enabled);
    }

    public async Task<SyncConfigurationDto> GetAsync(long deviceId, CancellationToken ct)
    {
        var row = await Project(db.Devices.AsNoTracking().Where(d => d.Id == deviceId)).SingleOrDefaultAsync(ct);
        return row is null ? throw AppException.NotFound("Cấu hình đồng bộ") : ToDto(row);
    }

    public Task<SyncConfigurationDto> UpdateAsync(long deviceId, SyncConfigurationRequest request, CancellationToken ct)
    {
        var schedule = string.IsNullOrWhiteSpace(request.Schedule) ? null : request.Schedule.Trim();
        if (request.IsEnabled == true && schedule is null)
            throw AppException.Validation("schedule", "Cần nhập lịch chạy để bật đồng bộ.");
        return ChangeAsync(deviceId, configuration =>
        {
            configuration.Schedule = schedule;
            configuration.IsEnabled = request.IsEnabled!.Value;
        }, ct);
    }

    public Task<SyncConfigurationDto> SetStatusAsync(long deviceId, bool isEnabled, CancellationToken ct) =>
        ChangeAsync(deviceId, configuration =>
        {
            if (isEnabled && configuration.Schedule is null)
                throw AppException.Conflict("SCHEDULE_REQUIRED", "Chưa có lịch chạy", "Cần cấu hình lịch chạy trước khi bật đồng bộ.");
            configuration.IsEnabled = isEnabled;
        }, ct);

    public async Task<BulkSyncStatusDto> SetAllStatusAsync(bool isEnabled, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Same row locks as the single-device writes: a device cannot become Inactive halfway through.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM devices ORDER BY id FOR UPDATE", ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var total = await db.SyncConfigurations.CountAsync(ct);
        var eligible = db.SyncConfigurations.AsQueryable();
        if (isEnabled) eligible = eligible.Where(c => c.Schedule != null && c.Device.Status == DeviceStatus.Active);
        var updated = await eligible.ExecuteUpdateAsync(set => set
            .SetProperty(c => c.IsEnabled, isEnabled)
            .SetProperty(c => c.NextSyncAt, (DateTime?)null)
            .SetProperty(c => c.UpdatedAt, now), ct);
        await transaction.CommitAsync(ct);
        return new BulkSyncStatusDto(updated, total - updated);
    }

    private async Task<SyncConfigurationDto> ChangeAsync(long deviceId, Action<SyncConfiguration> change, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM devices WHERE id = {deviceId} FOR UPDATE", ct);
        var configuration = await db.SyncConfigurations.Include(c => c.Device).SingleOrDefaultAsync(c => c.DeviceId == deviceId, ct)
            ?? throw AppException.NotFound("Cấu hình đồng bộ");
        change(configuration);
        if (configuration.IsEnabled && configuration.Device.Status != DeviceStatus.Active)
            throw AppException.Conflict("DEVICE_INACTIVE", "Thiết bị ngừng áp dụng", "Chỉ bật được lịch cho thiết bị đang áp dụng.");
        configuration.NextSyncAt = null; // No scheduler exists, so there is never a next run to promise.
        configuration.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(deviceId, ct);
    }

    /// <summary>One SQL query: the latest Auto/Manual history joins each device laterally. Imports are not connections.</summary>
    private IQueryable<Row> Project(IQueryable<Device> devices) =>
        from d in devices
        let latest = db.SyncHistories
            .Where(h => h.DeviceId == d.Id && h.SyncType != SyncType.Import)
            .OrderByDescending(h => h.CompletedAt).ThenByDescending(h => h.Id)
            .FirstOrDefault()
        select new Row
        {
            Id = d.Id,
            DeviceNumber = d.DeviceNumber,
            DeviceName = d.DeviceName,
            DeviceStatus = d.Status,
            IpAddress = d.IpAddress,
            Port = d.Port,
            TotalRecords = (int?)latest!.TotalRecords ?? 0,
            LatestStatus = (SyncStatus?)latest!.Status,
            LastSyncAt = (DateTime?)latest!.CompletedAt,
            LastConnectedAt = d.SyncConfiguration.LastConnectedAt,
            LastConnectionInfo = d.SyncConfiguration.LastConnectionInfo,
            Schedule = d.SyncConfiguration.Schedule,
            IsEnabled = d.SyncConfiguration.IsEnabled,
            NextSyncAt = d.SyncConfiguration.NextSyncAt,
        };

    private static SyncConfigurationDto ToDto(Row r) => new(
        r.Id, r.DeviceName, r.DeviceStatus, r.IpAddress.ToString(), r.Port, r.TotalRecords,
        (LatestSyncStatus)(short)(r.LatestStatus ?? 0), r.LastConnectedAt, r.LastConnectionInfo,
        r.LastSyncAt, r.Schedule, r.IsEnabled, r.NextSyncAt);

    private sealed class Row
    {
        public long Id { get; init; }
        public int DeviceNumber { get; init; }
        public string DeviceName { get; init; } = "";
        public DeviceStatus DeviceStatus { get; init; }
        public IPAddress IpAddress { get; init; } = IPAddress.None;
        public int Port { get; init; }
        public int TotalRecords { get; init; }
        public SyncStatus? LatestStatus { get; init; }
        public DateTime? LastSyncAt { get; init; }
        public DateTime? LastConnectedAt { get; init; }
        public string? LastConnectionInfo { get; init; }
        public string? Schedule { get; init; }
        public bool IsEnabled { get; init; }
        public DateTime? NextSyncAt { get; init; }
    }
}
