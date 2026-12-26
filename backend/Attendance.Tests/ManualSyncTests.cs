using System.Net.Http.Json;
using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.Devices;
using Attendance.API.DTOs.ManualSync;
using Attendance.API.DTOs.SyncConfigurations;
using Attendance.API.DTOs.SyncHistories;
using Attendance.API.Enums;
using Attendance.API.Integrations.AttendanceDevices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Attendance.Tests;

public class ManualSyncTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static ManualConnectRequest Request(DeviceDto device) => new()
    {
        DeviceId = device.Id, DeviceTypeId = device.DeviceTypeId, IpAddress = device.IpAddress, Port = device.Port,
        FromDate = new DateOnly(2026, 12, 25), ToDate = new DateOnly(2026, 12, 25),
    };

    private Task<HttpResponseMessage> ConnectAsync(object request) => api.Client.PostAsJsonAsync("/api/manual-sync/connect", request, ApiFactory.Json);
    private Task<HttpResponseMessage> ExecuteAsync(Guid id) => api.Client.PostAsJsonAsync("/api/manual-sync/execute", new { previewId = id });
    private async Task<ManualPreviewDto> PreviewAsync(DeviceDto device) => await (await ConnectAsync(Request(device))).ReadAsync<ManualPreviewDto>();
    private Task<(int Records, int Histories)> CountsAsync() => api.WithDbAsync(async db =>
        (await db.AttendanceRecords.CountAsync(), await db.SyncHistories.CountAsync()));

    [Fact]
    public async Task Connect_previews_four_simulated_rows_without_saving_them()
    {
        var device = await api.CreateDeviceAsync();
        var before = await CountsAsync();
        var preview = await PreviewAsync(device);

        Assert.True(preview.IsSimulated);
        Assert.Equal(4, preview.TotalRecords);
        Assert.Equal([new(8, 15), new(11, 30), new(14, 0), new TimeOnly(17, 35)], preview.Items.Select(i => i.RecordTime));
        Assert.Equal(["NV1001", "NV1002", "NV1001", "NV1002"], preview.Items.Select(i => i.DeviceUserId));
        Assert.Equal(new DateTime(2026, 12, 25, 1, 15, 0, DateTimeKind.Utc), preview.Items[0].EventTime);
        Assert.Equal(before, await CountsAsync());
        var configuration = await api.GetAsync<SyncConfigurationDto>($"/api/sync-configurations/{device.Id}");
        Assert.NotNull(configuration.LastConnectedAt);
        Assert.Equal("[DEMO][MANUAL_SYNC]", configuration.LastConnectionInfo);
        Assert.Null(configuration.LastSyncAt);
    }

    [Fact]
    public async Task Execute_saves_history_and_records_then_a_second_sync_is_skipped()
    {
        var device = await api.CreateDeviceAsync();
        var result = await (await ExecuteAsync((await PreviewAsync(device)).PreviewId)).ReadAsync<BatchResultDto>();
        Assert.Equal((SyncStatus.Success, 4, 4, true), (result.Status, result.TotalRecords, result.SuccessRecords, result.IsSimulated));
        var history = await api.GetAsync<SyncHistoryDto>($"/api/sync-histories/{result.HistoryId}");
        Assert.Equal((device.Id, SyncType.Manual, "admin@example.test"), (history.DeviceId, history.SyncType, history.ExecutedBy));
        var records = await api.GetAsync<PagedResult<AttendanceRecordDto>>($"/api/sync-histories/{result.HistoryId}/records");
        Assert.All(records.Items, r => Assert.Equal(AttendanceSource.Manual, r.Source));

        var again = await (await ExecuteAsync((await PreviewAsync(device)).PreviewId)).ReadAsync<BatchResultDto>();
        Assert.Equal((SyncStatus.Success, 0, 4), (again.Status, again.SuccessRecords, again.SkippedRecords));
        var configuration = await api.GetAsync<SyncConfigurationDto>($"/api/sync-configurations/{device.Id}");
        Assert.Equal((LatestSyncStatus.Success, 4), (configuration.SyncStatus, configuration.TotalRecords));
    }

    [Fact]
    public async Task Concurrent_and_repeated_execute_share_one_history()
    {
        var device = await api.CreateDeviceAsync();
        var preview = await PreviewAsync(device);
        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ExecuteAsync(preview.PreviewId)));
        var results = await Task.WhenAll(responses.Select(r => r.ReadAsync<BatchResultDto>()));
        Assert.Single(results.Distinct());
        // A retry still succeeds after the device changed: the work is already done.
        await UpdateAsync(device, r => r.Status = DeviceStatus.Inactive);
        Assert.Equal(results[0], await (await ExecuteAsync(preview.PreviewId)).ReadAsync<BatchResultDto>());
        Assert.Equal(1, await api.WithDbAsync(db => db.SyncHistories.CountAsync(h => h.DeviceId == device.Id)));
        Assert.Equal("PREVIEW_TYPE_MISMATCH", await (await api.Client.PostAsJsonAsync("/api/attendance-records/import/commit",
            new { previewId = preview.PreviewId })).ErrorCodeAsync(409));
    }

    [Fact]
    public async Task Connect_rejects_mismatched_or_inactive_devices()
    {
        var device = await api.CreateDeviceAsync();
        var other = await api.CreateDeviceAsync();
        async Task Mismatch(Action<ManualConnectRequest> change)
        {
            var request = Request(device);
            change(request);
            Assert.Equal("DEVICE_ENDPOINT_MISMATCH", await (await ConnectAsync(request)).ErrorCodeAsync(409));
        }

        await Mismatch(r => r.Port = 5000);
        await Mismatch(r => r.IpAddress = "10.99.99.99");
        await Mismatch(r => r.DeviceTypeId = 999);
        await Mismatch(r => r.DeviceId = other.Id);
        var inactive = await api.CreateDeviceAsync(r => r.Status = DeviceStatus.Inactive);
        Assert.Equal("DEVICE_INACTIVE", await (await ConnectAsync(Request(inactive))).ErrorCodeAsync(409));
    }

    [Fact]
    public async Task Connect_validates_the_date_range()
    {
        var device = await api.CreateDeviceAsync();
        async Task<HttpResponseMessage> Range(DateOnly? from, DateOnly? to)
        {
            var request = Request(device);
            (request.FromDate, request.ToDate) = (from, to);
            return await ConnectAsync(request);
        }

        (await Range(new(2026, 12, 1), new(2026, 12, 31))).EnsureSuccessStatusCode();
        Assert.Equal("VALIDATION_ERROR", await (await Range(new(2026, 12, 1), new(2027, 1, 1))).ErrorCodeAsync(400));
        Assert.Equal("VALIDATION_ERROR", await (await Range(new(2026, 12, 2), new(2026, 12, 1))).ErrorCodeAsync(400));
        Assert.Equal("VALIDATION_ERROR", await (await Range(null, new(2026, 12, 1))).ErrorCodeAsync(400));
    }

    [Fact]
    public async Task Device_id_is_optional_and_code_keeps_leading_zeros()
    {
        var device = await api.CreateDeviceAsync();
        var request = Request(device);
        request.DeviceId = null;
        request.AttendanceCode = " 000123 ";
        var preview = await (await ConnectAsync(request)).ReadAsync<ManualPreviewDto>();
        Assert.All(preview.Items, i => Assert.Equal("000123", i.DeviceUserId));
    }

    [Fact]
    public async Task Stale_preview_is_rejected_and_nothing_is_saved()
    {
        Action<DeviceRequest>[] changes = [r => r.Port++, r => r.Status = DeviceStatus.Inactive, r => r.IpAddress = "10.77.0.1"];
        foreach (var change in changes)
        {
            var device = await api.CreateDeviceAsync();
            var preview = await PreviewAsync(device);
            await UpdateAsync(device, change);
            var before = await CountsAsync();
            Assert.Equal("PREVIEW_STALE", await (await ExecuteAsync(preview.PreviewId)).ErrorCodeAsync(409));
            Assert.Equal(before, await CountsAsync());
        }
    }

    [Fact]
    public async Task Expired_preview_is_rejected()
    {
        var device = await api.CreateDeviceAsync();
        var preview = await PreviewAsync(device);
        try
        {
            api.Clock.Offset = TimeSpan.FromMinutes(15.1);
            Assert.Equal("PREVIEW_EXPIRED", await (await ExecuteAsync(preview.PreviewId)).ErrorCodeAsync(410));
        }
        finally { api.Clock.Offset = TimeSpan.Zero; }
        Assert.False(await api.WithDbAsync(db => db.SyncHistories.AnyAsync(h => h.DeviceId == device.Id)));
    }

    [Fact]
    public void Only_the_mock_reader_is_registered_and_the_api_has_no_network_or_password_surface()
    {
        Assert.IsType<MockAttendanceDeviceReader>(Assert.Single(api.Services.GetServices<IAttendanceDeviceReader>()));
        Assert.DoesNotContain(typeof(ManualConnectRequest).GetProperties(), p => p.Name.Contains("Password", StringComparison.OrdinalIgnoreCase));
        var references = typeof(Program).Assembly.GetReferencedAssemblies().Select(a => a.Name);
        Assert.DoesNotContain("System.Net.Http", references);
    }

    private async Task UpdateAsync(DeviceDto device, Action<DeviceRequest> change)
    {
        var request = new DeviceRequest
        {
            DeviceNumber = device.DeviceNumber, DeviceName = device.DeviceName, IpAddress = device.IpAddress, Port = device.Port,
            DeviceTypeId = device.DeviceTypeId, Status = device.Status, SerialNumber = device.SerialNumber,
        };
        change(request);
        (await api.Client.PutAsJsonAsync($"/api/devices/{device.Id}", request, ApiFactory.Json)).EnsureSuccessStatusCode();
    }
}
