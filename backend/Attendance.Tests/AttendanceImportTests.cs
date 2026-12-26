using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.SyncHistories;
using Attendance.API.Enums;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Tests;

public class AttendanceImportTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Header = "attendance_code,date,time,device_number";

    private async Task<HttpResponseMessage> UploadAsync(byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        return await api.Client.PostAsync("/api/attendance-records/import/preview", new MultipartFormDataContent { { file, "file", "test.csv" } });
    }

    private Task<HttpResponseMessage> UploadAsync(params string[] lines) => UploadAsync(Encoding.UTF8.GetBytes(string.Join("\r\n", lines)));

    private async Task<ImportPreviewDto> PreviewAsync(params string[] rows)
    {
        var response = await UploadAsync([Header, .. rows]);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.ReadAsync<ImportPreviewDto>();
    }

    private Task<HttpResponseMessage> CommitAsync(Guid id) =>
        api.Client.PostAsJsonAsync("/api/attendance-records/import/commit", new { previewId = id });

    private Task<(int Records, int Histories)> CountsAsync() => api.WithDbAsync(async db =>
        (await db.AttendanceRecords.CountAsync(), await db.SyncHistories.CountAsync()));

    [Fact]
    public async Task Mixed_file_saves_only_new_valid_rows_and_totals_add_up()
    {
        var device = await api.CreateDeviceAsync();
        var n = device.DeviceNumber;
        var before = await CountsAsync();
        var preview = await PreviewAsync(
            $"000123,2026-12-20,08:00:00,{n}",
            $"000123,2026-12-20,08:00:00,{n}",
            $"\"A,1\",2026-12-20,08:00:00,{n}",
            $",2026-12-20,08:00:00,{n}",
            $"X,2026-02-30,08:00:00,{n}",
            $"X,2026-12-20,24:00:00,{n}",
            $"X,2026-12-20,8:00,{n}",
            "X,2026-12-20,08:00:00,987654",
            "X,2026-12-20",
            "",
            $"{new string('9', 51)},2026-12-20,08:00:00,{n}");

        Assert.Equal((10, 2, 7, 1), (preview.TotalRecords, preview.ValidRecords, preview.FailedRecords, preview.SkippedRecords));
        Assert.Equal(before, await CountsAsync());
        Assert.Equal(3, preview.Items.Single(i => i.Status == ImportRowStatus.Duplicate).RowNumber);
        Assert.Equal(12, preview.Items[^1].RowNumber);
        Assert.All(preview.Items.Where(i => i.Status == ImportRowStatus.Error), i => Assert.NotEmpty(i.ErrorMessage!));

        var result = await (await CommitAsync(preview.PreviewId)).ReadAsync<BatchResultDto>();
        Assert.Equal((SyncStatus.Partial, 10, 2, 7, 1, false),
            (result.Status, result.TotalRecords, result.SuccessRecords, result.FailedRecords, result.SkippedRecords, result.IsSimulated));

        var history = await api.GetAsync<SyncHistoryDto>($"/api/sync-histories/{result.HistoryId}");
        Assert.Equal((device.Id, device.DeviceName, SyncType.Import), (history.DeviceId, history.SourceName, history.SyncType));
        var records = await api.GetAsync<PagedResult<AttendanceRecordDto>>($"/api/sync-histories/{result.HistoryId}/records");
        Assert.Equal(["000123", "A,1"], records.Items.Select(r => r.AttendanceCode).Order());
        Assert.All(records.Items, r => { Assert.Equal(AttendanceSource.Import, r.Source); Assert.Equal(result.HistoryId, r.SyncHistoryId); });
        Assert.Equal(records.Items[0].Id, (await api.GetAsync<AttendanceRecordDto>($"/api/attendance-records/{records.Items[0].Id}")).Id);
    }

    [Fact]
    public async Task Importing_the_same_data_again_is_all_duplicates_and_cannot_commit()
    {
        var device = await api.CreateDeviceAsync();
        var row = $"DUP1,2026-12-21,08:00:00,{device.DeviceNumber}";
        (await CommitAsync((await PreviewAsync(row)).PreviewId)).EnsureSuccessStatusCode();
        var before = await CountsAsync();
        var again = await PreviewAsync(row);
        Assert.Equal((0, 1, 0), (again.ValidRecords, again.SkippedRecords, again.FailedRecords));
        Assert.Equal("NO_VALID_ROWS", await (await CommitAsync(again.PreviewId)).ErrorCodeAsync(422));
        Assert.Equal(before, await CountsAsync());
    }

    [Fact]
    public async Task Repeated_and_concurrent_commits_return_one_history()
    {
        var device = await api.CreateDeviceAsync();
        var before = await CountsAsync();
        var preview = await PreviewAsync($"C1,2026-12-21,08:00:00,{device.DeviceNumber}", $"C2,2026-12-21,08:00:00,{device.DeviceNumber}");
        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CommitAsync(preview.PreviewId)));
        var results = await Task.WhenAll(responses.Select(r => r.ReadAsync<BatchResultDto>()));
        Assert.Single(results.Distinct());
        Assert.Equal(results[0], await (await CommitAsync(preview.PreviewId)).ReadAsync<BatchResultDto>());
        Assert.Equal((before.Records + 2, before.Histories + 1), await CountsAsync());
    }

    [Fact]
    public async Task Overlapping_batches_never_store_an_event_twice()
    {
        var device = await api.CreateDeviceAsync();
        var rows = Enumerable.Range(0, 300).Select(i => $"O{i:000},2026-12-21,08:00:00,{device.DeviceNumber}").ToArray();
        var first = await PreviewAsync(rows);
        var second = await PreviewAsync([.. rows.Reverse()]);
        var results = await Task.WhenAll((await Task.WhenAll(CommitAsync(first.PreviewId), CommitAsync(second.PreviewId)))
            .Select(r => r.ReadAsync<BatchResultDto>()));
        Assert.Equal(300, results.Sum(r => r.SuccessRecords));
        Assert.Equal(300, results.Sum(r => r.SkippedRecords));
        Assert.Equal(300, await api.WithDbAsync(db => db.AttendanceRecords.CountAsync(r => r.DeviceId == device.Id)));
    }

    [Fact]
    public async Task Database_error_during_commit_rolls_everything_back()
    {
        var device = await api.CreateDeviceAsync();
        var preview = await PreviewAsync($"OK1,2026-12-21,08:00:00,{device.DeviceNumber}", $"ROLLBACK,2026-12-21,08:00:00,{device.DeviceNumber}");
        var before = await CountsAsync();
        await api.WithDbAsync(db => db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION fail_insert() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'boom secret'; END $$;
            CREATE TRIGGER fail_insert BEFORE INSERT ON attendance_records FOR EACH ROW WHEN (NEW.attendance_code = 'ROLLBACK') EXECUTE FUNCTION fail_insert();
            """));
        var response = await CommitAsync(preview.PreviewId);
        Assert.Equal("INTERNAL_ERROR", await response.ErrorCodeAsync(500));
        Assert.DoesNotContain("boom", await response.Content.ReadAsStringAsync());
        Assert.Equal(before, await CountsAsync());

        await api.WithDbAsync(db => db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_insert ON attendance_records; DROP FUNCTION fail_insert();"));
        Assert.Equal(2, (await (await CommitAsync(preview.PreviewId)).ReadAsync<BatchResultDto>()).SuccessRecords);
    }

    [Fact]
    public async Task Device_deleted_after_preview_counts_as_failed()
    {
        var kept = await api.CreateDeviceAsync();
        var deleted = await api.CreateDeviceAsync();
        var preview = await PreviewAsync($"G1,2026-12-21,08:00:00,{kept.DeviceNumber}", $"G2,2026-12-21,08:00:00,{deleted.DeviceNumber}");
        (await api.Client.DeleteAsync($"/api/devices/{deleted.Id}")).EnsureSuccessStatusCode();
        var result = await (await CommitAsync(preview.PreviewId)).ReadAsync<BatchResultDto>();
        Assert.Equal((SyncStatus.Partial, 1, 1), (result.Status, result.SuccessRecords, result.FailedRecords));
    }

    [Fact]
    public async Task Multi_device_import_has_no_single_device_and_accepts_inactive_devices()
    {
        var active = await api.CreateDeviceAsync();
        var inactive = await api.CreateDeviceAsync(r => r.Status = DeviceStatus.Inactive);
        var preview = await PreviewAsync($"M1,2020-01-01,08:00:00,{active.DeviceNumber}", $"M1,2020-01-01,08:00:00,{inactive.DeviceNumber}");
        var result = await (await CommitAsync(preview.PreviewId)).ReadAsync<BatchResultDto>();
        var history = await api.GetAsync<SyncHistoryDto>($"/api/sync-histories/{result.HistoryId}");
        Assert.Null(history.DeviceId);
        Assert.Equal("Import CSV", history.SourceName);
        Assert.Equal("DEVICE_IN_USE", await (await api.Client.DeleteAsync($"/api/devices/{inactive.Id}")).ErrorCodeAsync(409));
    }

    [Fact]
    public async Task Midnight_events_keep_their_vietnam_date_and_filters_are_inclusive()
    {
        var device = await api.CreateDeviceAsync();
        var n = device.DeviceNumber;
        var preview = await PreviewAsync($"T0,2026-11-09,23:59:59,{n}", $"T1,2026-11-10,00:00:00,{n}", $"T2,2026-11-10,23:59:59,{n}", $"T3,2026-11-11,00:00:00,{n}");
        (await CommitAsync(preview.PreviewId)).EnsureSuccessStatusCode();

        var day = await api.GetAsync<PagedResult<AttendanceRecordDto>>(
            $"/api/attendance-records?deviceId={device.Id}&fromDate=2026-11-10&toDate=2026-11-10&sortBy=eventTime&sortDirection=asc");
        Assert.Equal(["T1", "T2"], day.Items.Select(r => r.AttendanceCode));
        Assert.All(day.Items, r => Assert.Equal(new DateOnly(2026, 11, 10), r.RecordDate));
        Assert.Equal([new TimeOnly(0, 0, 0), new TimeOnly(23, 59, 59)], day.Items.Select(r => r.RecordTime));
        Assert.Equal(new DateTime(2026, 11, 9, 17, 0, 0, DateTimeKind.Utc), day.Items[0].EventTime);
    }

    [Fact]
    public async Task Broken_files_are_rejected_without_a_history()
    {
        var before = await CountsAsync();
        Assert.Equal("MISSING_COLUMNS", await (await UploadAsync("attendance_code,date,time", "a,b,c")).ErrorCodeAsync(422));
        Assert.Equal("DUPLICATE_COLUMNS", await (await UploadAsync(Header + ",Date", "a,b,c,d,e")).ErrorCodeAsync(422));
        Assert.Equal("EMPTY_FILE", await (await UploadAsync(Header, "", ",,,")).ErrorCodeAsync(422));
        Assert.Equal("EMPTY_FILE", await (await UploadAsync("")).ErrorCodeAsync(422));
        Assert.Equal("MALFORMED_CSV", await (await UploadAsync(Header, "\"NV1,2026-12-20,08:00:00,101")).ErrorCodeAsync(422));
        Assert.Equal("MALFORMED_CSV", await (await UploadAsync(Header, "N\"V\"1,2026-12-20,08:00:00,101")).ErrorCodeAsync(422));
        Assert.Equal("INVALID_ENCODING", await (await UploadAsync([.. Encoding.UTF8.GetBytes(Header + "\n"), 0xFF, 0xFE])).ErrorCodeAsync(422));
        Assert.Equal("TOO_MANY_ROWS", await (await UploadAsync([Header, .. Enumerable.Repeat("a,b,c,d", 10_001)])).ErrorCodeAsync(422));
        Assert.Equal("FILE_TOO_LARGE", await (await UploadAsync(new byte[2 * 1024 * 1024 + 1])).ErrorCodeAsync(413));
        Assert.Equal("FILE_TOO_LARGE", await (await UploadAsync(new byte[3 * 1024 * 1024])).ErrorCodeAsync(413));
        Assert.Equal("VALIDATION_ERROR", await (await api.Client.PostAsync("/api/attendance-records/import/preview",
            new MultipartFormDataContent { { new StringContent("x"), "other" } })).ErrorCodeAsync(400));
        Assert.Equal(before, await CountsAsync());
    }

    [Fact]
    public async Task Bom_header_case_and_column_order_are_tolerated()
    {
        var device = await api.CreateDeviceAsync();
        var csv = $"\uFEFF Device_Number , TIME,Date,Attendance_Code,extra\n{device.DeviceNumber},08:00:00,2026-12-20,H1,zzz\n";
        var preview = await (await UploadAsync(Encoding.UTF8.GetBytes(csv))).ReadAsync<ImportPreviewDto>();
        Assert.Equal(1, preview.ValidRecords);
    }

    [Fact]
    public async Task Large_file_returns_a_sample_but_commits_everything()
    {
        var device = await api.CreateDeviceAsync();
        var rows = Enumerable.Range(0, 9_990).Select(i => $"L{i},2026-12-20,08:00:00,{device.DeviceNumber}").Concat(Enumerable.Repeat("bad,,,", 10));
        var preview = await PreviewAsync([.. rows]);
        Assert.True(preview.PreviewTruncated);
        Assert.Equal(200, preview.Items.Count);
        Assert.Equal(10, preview.Items.Count(i => i.Status == ImportRowStatus.Error));
        Assert.Equal((10_000, 9_990), (preview.TotalRecords, preview.ValidRecords));
        Assert.Equal(9_990, (await (await CommitAsync(preview.PreviewId)).ReadAsync<BatchResultDto>()).SuccessRecords);
    }

    [Fact]
    public async Task Unknown_preview_is_gone()
    {
        Assert.Equal("PREVIEW_EXPIRED", await (await CommitAsync(Guid.NewGuid())).ErrorCodeAsync(410));
        Assert.Equal("VALIDATION_ERROR", await (await api.Client.PostAsJsonAsync("/api/attendance-records/import/commit", new { })).ErrorCodeAsync(400));
    }

    [Fact]
    public async Task Template_can_be_imported_as_is()
    {
        var bytes = await api.Client.GetByteArrayAsync("/api/attendance-records/import/template");
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        Assert.Equal(2, (await (await UploadAsync(bytes)).ReadAsync<ImportPreviewDto>()).ValidRecords);
    }
}
