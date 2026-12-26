using System.Net.Http.Json;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncConfigurations;
using Attendance.API.Entities;
using Attendance.API.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Attendance.Tests;

public class SyncConfigurationTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private Task<HttpResponseMessage> PutAsync(long id, string? schedule, bool enabled) =>
        api.Client.PutAsJsonAsync($"/api/sync-configurations/{id}", new { schedule, isEnabled = enabled });

    private Task<HttpResponseMessage> PatchAsync(string path, bool enabled) =>
        api.Client.PatchAsJsonAsync($"/api/sync-configurations/{path}", new { isEnabled = enabled });

    [Fact]
    public async Task Device_without_history_shows_none()
    {
        var device = await api.CreateDeviceAsync();
        var item = await api.GetAsync<SyncConfigurationDto>($"/api/sync-configurations/{device.Id}");
        Assert.Equal(LatestSyncStatus.None, item.SyncStatus);
        Assert.Equal(0, item.TotalRecords);
        Assert.Null(item.LastSyncAt);
        var none = await api.GetAsync<PagedResult<SyncConfigurationDto>>("/api/sync-configurations?syncStatus=None&pageSize=100");
        Assert.Contains(none.Items, i => i.DeviceId == device.Id);
        Assert.All(none.Items, i => Assert.Equal(LatestSyncStatus.None, i.SyncStatus));
    }

    [Fact]
    public async Task Latest_result_ignores_imports_and_breaks_ties_by_id()
    {
        var device = await api.CreateDeviceAsync();
        var at = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc);
        SyncHistory History(SyncType type, SyncStatus status, int total, DateTime completed) => new()
        {
            DeviceId = device.Id, SourceName = device.DeviceName, Status = status, Message = "x", TotalRecords = total,
            SuccessRecords = total, StartedAt = completed, CompletedAt = completed, SyncType = type, ExecutedBy = "t", OperationId = Guid.NewGuid(),
        };
        await api.WithDbAsync(async db =>
        {
            foreach (var history in new[]
            {
                History(SyncType.Manual, SyncStatus.Failed, 1, at), History(SyncType.Auto, SyncStatus.Partial, 2, at),
                History(SyncType.Import, SyncStatus.Success, 9, at.AddDays(1)),
            })
            {
                db.Add(history);
                await db.SaveChangesAsync();
            }
            return 0;
        });

        var item = await api.GetAsync<SyncConfigurationDto>($"/api/sync-configurations/{device.Id}");
        Assert.Equal((LatestSyncStatus.Partial, 2, (DateTime?)at), (item.SyncStatus, item.TotalRecords, item.LastSyncAt));
        var partial = await api.GetAsync<PagedResult<SyncConfigurationDto>>($"/api/sync-configurations?syncStatus=Partial&q={device.IpAddress}");
        Assert.Contains(partial.Items, i => i.DeviceId == device.Id);
    }

    [Fact]
    public async Task Schedule_is_saved_without_running_anything()
    {
        var device = await api.CreateDeviceAsync();
        var saved = await (await PutAsync(device.Id, "  Hằng ngày lúc 09:00 ", true)).ReadAsync<SyncConfigurationDto>();
        Assert.Equal("Hằng ngày lúc 09:00", saved.Schedule);
        Assert.True(saved.IsEnabled);
        Assert.Null(saved.NextSyncAt);
        Assert.Null(saved.LastSyncAt);
        Assert.Null(saved.LastConnectedAt);

        var paused = await (await PatchAsync($"{device.Id}/status", false)).ReadAsync<SyncConfigurationDto>();
        Assert.False(paused.IsEnabled);
        Assert.Equal("Hằng ngày lúc 09:00", paused.Schedule);
    }

    [Fact]
    public async Task Enabling_requires_active_device_and_schedule()
    {
        var active = await api.CreateDeviceAsync();
        Assert.Equal("VALIDATION_ERROR", await (await PutAsync(active.Id, "  ", true)).ErrorCodeAsync(400));
        Assert.Equal("SCHEDULE_REQUIRED", await (await PatchAsync($"{active.Id}/status", true)).ErrorCodeAsync(409));

        var inactive = await api.CreateDeviceAsync(r => r.Status = DeviceStatus.Inactive);
        Assert.Equal("DEVICE_INACTIVE", await (await PutAsync(inactive.Id, "Hằng ngày", true)).ErrorCodeAsync(409));
        var stored = await api.GetAsync<SyncConfigurationDto>($"/api/sync-configurations/{inactive.Id}");
        Assert.Null(stored.Schedule);
        (await PutAsync(inactive.Id, "Hằng ngày", false)).EnsureSuccessStatusCode();
        Assert.Equal("DEVICE_INACTIVE", await (await PatchAsync($"{inactive.Id}/status", true)).ErrorCodeAsync(409));
        Assert.Equal("NOT_FOUND", await (await PutAsync(999_999, null, false)).ErrorCodeAsync(404));
    }

    [Fact]
    public async Task Bulk_status_skips_ineligible_devices()
    {
        await api.CreateDeviceAsync();
        var off = await (await PatchAsync("status", false)).ReadAsync<BulkSyncStatusDto>();
        Assert.Equal(0, off.Skipped);
        Assert.Equal(0, await api.WithDbAsync(db => db.SyncConfigurations.CountAsync(c => c.IsEnabled)));

        var on = await (await PatchAsync("status", true)).ReadAsync<BulkSyncStatusDto>();
        var enabled = await api.WithDbAsync(db => db.SyncConfigurations.Include(c => c.Device).Where(c => c.IsEnabled).ToListAsync());
        Assert.True(on is { Updated: > 0, Skipped: > 0 });
        Assert.Equal(on.Updated, enabled.Count);
        Assert.All(enabled, c => { Assert.Equal(DeviceStatus.Active, c.Device.Status); Assert.NotNull(c.Schedule); });
        Assert.Equal("VALIDATION_ERROR", await (await api.Client.PatchAsJsonAsync("/api/sync-configurations/status", new { })).ErrorCodeAsync(400));
    }

    [Theory]
    [InlineData("deviceName")]
    [InlineData("ipAddress")]
    [InlineData("totalRecords")]
    [InlineData("syncStatus")]
    [InlineData("lastConnectedAt")]
    [InlineData("lastSyncAt")]
    [InlineData("schedule")]
    [InlineData("isEnabled")]
    [InlineData("nextSyncAt")]
    public async Task Every_sort_key_works(string key) =>
        Assert.NotEmpty((await api.GetAsync<PagedResult<SyncConfigurationDto>>($"/api/sync-configurations?sortBy={key}&sortDirection=desc&isEnabled=false")).Items);

    [Fact]
    public async Task Empty_values_sort_last_in_both_directions()
    {
        foreach (var direction in new[] { "asc", "desc" })
        {
            var page = await api.GetAsync<PagedResult<SyncConfigurationDto>>($"/api/sync-configurations?sortBy=lastSyncAt&sortDirection={direction}&pageSize=100");
            Assert.NotNull(page.Items[0].LastSyncAt);
            Assert.Null(page.Items[^1].LastSyncAt);
        }
    }

    [Fact]
    public void Application_registers_no_background_worker() =>
        Assert.DoesNotContain(api.Services.GetServices<IHostedService>(), s => s.GetType().Assembly == typeof(Program).Assembly);
}
