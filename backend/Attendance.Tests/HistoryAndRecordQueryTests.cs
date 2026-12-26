using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncHistories;
using Attendance.API.Enums;
using Attendance.API.Services.Implementations;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Tests;

public class HistoryAndRecordQueryTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Histories_default_to_newest_first_and_filter()
    {
        var all = await api.GetAsync<PagedResult<SyncHistoryDto>>("/api/sync-histories?pageSize=100");
        Assert.Equal(21, all.TotalRecords);
        Assert.Equal(all.Items.OrderByDescending(h => h.CompletedAt).ThenByDescending(h => h.Id).Select(h => h.Id), all.Items.Select(h => h.Id));

        var filtered = await api.GetAsync<PagedResult<SyncHistoryDto>>("/api/sync-histories?status=Success&syncType=Manual&q=MCC&pageSize=100");
        Assert.NotEmpty(filtered.Items);
        Assert.All(filtered.Items, h => { Assert.Equal(SyncStatus.Success, h.Status); Assert.Equal(SyncType.Manual, h.SyncType); });

        var day = await api.GetAsync<PagedResult<SyncHistoryDto>>("/api/sync-histories?fromDate=2026-12-24&toDate=2026-12-24&pageSize=100");
        Assert.Equal(all.Items.Where(h => VietnamTime.DateOf(h.CompletedAt) == new DateOnly(2026, 12, 24)).Select(h => h.Id), day.Items.Select(h => h.Id));

        var deviceId = all.Items[0].DeviceId;
        var byDevice = await api.GetAsync<PagedResult<SyncHistoryDto>>($"/api/sync-histories?deviceId={deviceId}");
        Assert.All(byDevice.Items, h => Assert.Equal(deviceId, h.DeviceId));
    }

    [Fact]
    public async Task Seeded_history_counts_match_their_records()
    {
        var all = await api.GetAsync<PagedResult<SyncHistoryDto>>("/api/sync-histories?pageSize=100");
        foreach (var history in all.Items)
        {
            var records = await api.GetAsync<PagedResult<AttendanceRecordDto>>($"/api/sync-histories/{history.Id}/records");
            Assert.Equal(history.SuccessRecords, records.TotalRecords);
        }
    }

    [Fact]
    public async Task Records_filter_and_stats()
    {
        var stats = await api.GetAsync<AttendanceStatsDto>("/api/attendance-records/stats");
        var devices = await api.WithDbAsync(db => db.AttendanceRecords.Select(r => r.DeviceId).Distinct().CountAsync());
        Assert.Equal((68, 68, devices), (stats.Total, stats.Imported, stats.DevicesWithData));
        Assert.Equal(0, (await api.GetAsync<PagedResult<AttendanceRecordDto>>("/api/attendance-records?importStatus=Pending")).TotalRecords);
        var search = await api.GetAsync<PagedResult<AttendanceRecordDto>>("/api/attendance-records?q=nv0100");
        Assert.Equal("NV0100", Assert.Single(search.Items).AttendanceCode);
    }

    [Theory]
    [InlineData("/api/sync-histories/999999")]
    [InlineData("/api/sync-histories/999999/records")]
    [InlineData("/api/attendance-records/999999")]
    [InlineData("/api/attendance-records/abc")]
    public async Task Unknown_ids_return_404(string url) =>
        Assert.Equal("NOT_FOUND", await (await api.Client.GetAsync(url)).ErrorCodeAsync(404));

    [Theory]
    [InlineData("/api/sync-histories?fromDate=2026-12-25&toDate=2026-12-24")]
    [InlineData("/api/sync-histories?fromDate=0001-01-01")]
    [InlineData("/api/attendance-records?toDate=9999-12-31")]
    [InlineData("/api/attendance-records?fromDate=31-12-2026x")]
    [InlineData("/api/attendance-records?sortBy=createdAt")]
    public async Task Invalid_queries_return_400(string url) =>
        Assert.Equal("VALIDATION_ERROR", await (await api.Client.GetAsync(url)).ErrorCodeAsync(400));

    [Theory]
    [InlineData("sync-histories", "id,sourceName,status,message,totalRecords,completedAt,syncType")]
    [InlineData("attendance-records", "id,attendanceCode,eventTime,deviceName,importStatus,importedBy,importedAt")]
    public async Task Every_sort_key_works(string resource, string keys)
    {
        foreach (var key in keys.Split(','))
            (await api.Client.GetAsync($"/api/{resource}?sortBy={key}&sortDirection=desc")).EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData(1, 0, 0, SyncStatus.Success)]
    [InlineData(0, 0, 5, SyncStatus.Success)]
    [InlineData(1, 1, 0, SyncStatus.Partial)]
    [InlineData(0, 1, 1, SyncStatus.Partial)]
    [InlineData(0, 3, 0, SyncStatus.Failed)]
    public void Result_classification(int success, int failed, int skipped, SyncStatus expected) =>
        Assert.Equal(expected, AttendancePersistenceService.Classify(success, failed, skipped));
}
