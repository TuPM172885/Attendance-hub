using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.Devices;
using Attendance.API.DTOs.ManualSync;
using Attendance.API.DTOs.SyncConfigurations;
using Attendance.API.DTOs.SyncHistories;
using Attendance.API.Exceptions;
using Attendance.API.Integrations.AttendanceDevices;
using Attendance.API.Integrations.AttendanceDevices.ZkTeco;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Attendance.Tests;

public class ZkTecoReaderTests
{
    private static readonly DateOnly Day = new(2026, 12, 25);
    private static readonly AttendanceReadFilter Filter = new(Day, Day, null);

    private static Task<DeviceReadResult> ReadAsync(int port, AttendanceReadFilter? filter = null, string? password = null) =>
        new ZkTecoDeviceReader(NullLogger<ZkTecoDeviceReader>.Instance) { ReadTimeout = TimeSpan.FromSeconds(2) }
            .ReadAsync(new DeviceConnectionInfo(1, IPAddress.Loopback, port, "ZKTECO", password), filter ?? Filter, CancellationToken.None);

    private static async Task<AppException> FailAsync(int port, string? password = null) =>
        await Assert.ThrowsAsync<AppException>(() => ReadAsync(port, password: password));

    [Fact]
    public void Comm_key_and_checksum_match_reference_values()
    {
        // Computed with make_commkey(1234, 2000) of pyzk.
        Assert.Equal("4136327E", Convert.ToHexString(ZkProtocol.MakeCommKey(1234, 2000)));
        // The well-known CMD_CONNECT packet.
        Assert.Equal("5050827D08000000E80317FC00000000", Convert.ToHexString(ZkProtocol.Encode(new ZkPacket(ZkCommand.Connect, 0, 0, []))));
    }

    [Fact]
    public void Time_uses_31_day_months_and_impossible_dates_are_rejected()
    {
        foreach (var time in new DateTime[] { new(2000, 1, 1), new(2024, 2, 29, 23, 59, 59), new(2026, 12, 31, 8, 15, 7) })
            Assert.Equal(time, ZkProtocol.DecodeTime(FakeZkDevice.EncodeTime(time)));
        Assert.Null(ZkProtocol.DecodeTime(((26 * 12 + 1) * 31 + 30) * 86400u)); // 31 February 2026
        Assert.NotNull(ZkProtocol.DecodeTime(uint.MaxValue));
    }

    [Fact]
    public void Record_layout_follows_the_reported_count()
    {
        // 80 bytes fit two 40-byte, five 16-byte or ten 8-byte records.
        var data = new byte[84];
        BinaryPrimitives.WriteInt32LittleEndian(data, 80);
        for (var i = 0; i < 5; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4 + 16 * i), 1001 + i);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(8 + 16 * i), FakeZkDevice.EncodeTime(new(2026, 12, 25, 8, 0, i)));
        }
        var logs = ZkProtocol.DecodeAttendance(data, 5, out var unreadable);
        Assert.Equal((5, 0, new ZkAttendanceLog("1005", new(2026, 12, 25, 8, 0, 4))), (logs.Count, unreadable, logs[4]));
        Assert.Throws<ZkProtocolException>(() => ZkProtocol.DecodeAttendance(data, 10, out _));
        Assert.Throws<ZkProtocolException>(() => ZkProtocol.DecodeAttendance(data, 5000, out _));
        Assert.Throws<ZkProtocolException>(() => ZkProtocol.DecodeAttendance(data.AsSpan(0, 60), 5, out _));
    }

    [Fact]
    public void Unreadable_records_are_counted_and_do_not_hide_the_others()
    {
        var time = FakeZkDevice.EncodeTime(new(2026, 12, 25, 8, 0, 0));
        byte[] data = [120, 0, 0, 0, .. FakeZkDevice.Record("", time), .. FakeZkDevice.Record("1", 30 * 86400 + 31 * 86400), .. FakeZkDevice.Record("NV1", time)];
        Assert.Equal("NV1", Assert.Single(ZkProtocol.DecodeAttendance(data, 3, out var unreadable)).UserId);
        Assert.Equal(2, unreadable);
    }

    [Theory]
    [InlineData(FakeZkMode.Direct)]
    [InlineData(FakeZkMode.Blocks)]
    [InlineData(FakeZkMode.SplitBlocks)]
    public async Task Reads_large_logs_in_every_transfer_mode(FakeZkMode mode)
    {
        // 5,000 records need several blocks and exceed a 16-bit length.
        var start = new DateTime(2026, 12, 25);
        using var device = new FakeZkDevice([.. Enumerable.Range(0, 5000).Select(i => ($"NV{i:0000}", start.AddSeconds(i)))]) { Mode = mode };
        var result = await ReadAsync(device.Port);
        Assert.False(result.IsSimulated);
        Assert.Equal(5000, result.Events.Count);
        Assert.Equal(new DeviceAttendanceEvent("NV4999", new DateTime(2026, 12, 24, 17, 0, 0, DateTimeKind.Utc).AddSeconds(4999)), result.Events[^1]);
        ushort[] readOnly = [ZkCommand.Connect, ZkCommand.GetFreeSizes, ZkCommand.PrepareBuffer, ZkCommand.ReadBuffer, ZkCommand.FreeData, ZkCommand.Exit];
        Assert.Empty(device.Commands.Except(readOnly));
        Assert.Equal(ZkCommand.Exit, device.Commands[^1]);
    }

    [Fact]
    public async Task Filters_by_local_day_and_code_and_keeps_equal_punches()
    {
        using var device = new FakeZkDevice(
            ("0012", new(2026, 12, 24, 23, 59, 59)), ("0012", new(2026, 12, 25, 23, 59, 59)), ("12", new(2026, 12, 25, 9, 0, 0)),
            ("0012", new(2026, 12, 25)), ("0012", new(2026, 12, 25)), ("0012", new(2026, 12, 26)));
        Assert.Equal(["0012", "0012", "12", "0012"], (await ReadAsync(device.Port)).Events.Select(e => e.DeviceUserId));
        var events = (await ReadAsync(device.Port, Filter with { AttendanceCode = "0012" })).Events;
        Assert.Equal([new(2026, 12, 24, 17, 0, 0), new(2026, 12, 24, 17, 0, 0), new DateTime(2026, 12, 25, 16, 59, 59)], events.Select(e => e.EventTimeUtc));
    }

    [Fact]
    public async Task An_empty_device_gives_no_events()
    {
        using var device = new FakeZkDevice();
        Assert.Empty((await ReadAsync(device.Port)).Events);
    }

    [Fact]
    public async Task Password_is_checked_by_the_device()
    {
        using var device = new FakeZkDevice(("1", new(2026, 12, 25, 8, 0, 0))) { Password = 1234 };
        Assert.Single((await ReadAsync(device.Port, password: "1234")).Events);
        Assert.Equal((422, "DEVICE_AUTH_FAILED"), Error(await FailAsync(device.Port, "4321")));
        Assert.Contains("yêu cầu mật khẩu", (await FailAsync(device.Port)).Message);
        Assert.Equal((400, "VALIDATION_ERROR"), Error(await FailAsync(device.Port, "abc")));
    }

    [Theory]
    [InlineData(FakeZkMode.Silent, 504, "DEVICE_TIMEOUT")]
    [InlineData(FakeZkMode.Drop, 502, "DEVICE_UNREACHABLE")]
    [InlineData(FakeZkMode.WrongBlockLength, 502, "DEVICE_PROTOCOL_ERROR")]
    public async Task Device_failures_have_their_own_error(FakeZkMode mode, int status, string code)
    {
        using var device = new FakeZkDevice(("1", new(2026, 12, 25, 8, 0, 0))) { Mode = mode };
        Assert.Equal((status, code), Error(await FailAsync(device.Port)));
    }

    [Fact]
    public async Task A_closed_port_is_unreachable()
    {
        int port;
        using (var device = new FakeZkDevice()) port = device.Port;
        Assert.Contains(Error(await FailAsync(port)).Code, new[] { "DEVICE_UNREACHABLE", "DEVICE_TIMEOUT" });
    }

    [Fact]
    public void Connection_text_never_contains_the_password() =>
        Assert.DoesNotContain("98765", new DeviceConnectionInfo(1, IPAddress.Loopback, 4370, "ZKTECO", "98765").ToString());

    private static (int Status, string Code) Error(AppException e) => (e.Status, e.Code);
}

public class ZkTecoSyncTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<DeviceDto> CreateAsync(int port)
    {
        var type = (await api.GetAsync<List<DeviceTypeDto>>("/api/device-types")).Single(t => t.Code == "ZKTECO");
        return await api.CreateDeviceAsync(r => (r.IpAddress, r.Port, r.DeviceTypeId) = ("127.0.0.1", port, type.Id));
    }

    private Task<HttpResponseMessage> ConnectAsync(DeviceDto device, string? password = null) =>
        api.Client.PostAsJsonAsync("/api/manual-sync/connect", new ManualConnectRequest
        {
            DeviceId = device.Id, DeviceTypeId = device.DeviceTypeId, IpAddress = device.IpAddress, Port = device.Port, Password = password,
            FromDate = new DateOnly(2026, 12, 25), ToDate = new DateOnly(2026, 12, 25),
        }, ApiFactory.Json);

    [Fact]
    public async Task Real_logs_are_previewed_saved_as_not_simulated_and_not_duplicated()
    {
        using var fake = new FakeZkDevice(("NV1", new(2026, 12, 25, 8, 15, 0)), ("NV2", new(2026, 12, 25, 17, 35, 0))) { Password = 1234 };
        var device = await CreateAsync(fake.Port);
        async Task<BatchResultDto> SyncAsync()
        {
            var preview = await (await ConnectAsync(device, "1234")).ReadAsync<ManualPreviewDto>();
            Assert.Equal((false, 2), (preview.IsSimulated, preview.TotalRecords));
            Assert.Equal(new TimeOnly(8, 15), preview.Items[0].RecordTime);
            return await (await api.Client.PostAsJsonAsync("/api/manual-sync/execute", new { previewId = preview.PreviewId })).ReadAsync<BatchResultDto>();
        }

        var first = await SyncAsync();
        Assert.Equal((2, 0, false), (first.SuccessRecords, first.SkippedRecords, first.IsSimulated));
        Assert.False((await api.GetAsync<SyncHistoryDto>($"/api/sync-histories/{first.HistoryId}")).IsSimulated);
        var second = await SyncAsync();
        Assert.Equal((0, 2), (second.SuccessRecords, second.SkippedRecords));
        Assert.Equal("[ZKTECO][MANUAL_SYNC]", (await api.GetAsync<SyncConfigurationDto>($"/api/sync-configurations/{device.Id}")).LastConnectionInfo);
    }

    [Fact]
    public async Task Without_dates_every_punch_of_a_full_device_is_saved_once()
    {
        // Repeated punches of the same people over several years, as many as a device can hold.
        const int count = 100_000;
        var start = new DateTime(2023, 1, 1, 7, 0, 0);
        using var fake = new FakeZkDevice([.. Enumerable.Range(0, count).Select(i => ($"NV{i % 50}", start.AddMinutes(i * 20)))]) { Mode = FakeZkMode.SplitBlocks };
        var device = await CreateAsync(fake.Port);
        foreach (var (success, skipped) in new[] { (count, 0), (0, count) })
        {
            var response = await api.Client.PostAsJsonAsync("/api/manual-sync/connect",
                new { deviceId = device.Id, device.DeviceTypeId, device.IpAddress, device.Port }, ApiFactory.Json);
            var preview = await response.ReadAsync<ManualPreviewDto>();
            Assert.Equal((count, 1000), (preview.TotalRecords, preview.Items.Count));
            Assert.Equal(DateOnly.FromDateTime(start.AddMinutes((count - 1) * 20)), preview.Items[^1].RecordDate);
            var result = await (await api.Client.PostAsJsonAsync("/api/manual-sync/execute", new { previewId = preview.PreviewId })).ReadAsync<BatchResultDto>();
            Assert.Equal((success, skipped), (result.SuccessRecords, result.SkippedRecords));
        }
    }

    [Fact]
    public async Task Equal_punches_are_separate_records_and_a_repeated_sync_adds_only_new_ones()
    {
        var eight = new DateTime(2026, 12, 25, 8, 0, 0);
        using var three = new FakeZkDevice(("1004", eight), ("1004", eight), ("1004", eight), ("1001", eight));
        using var four = new FakeZkDevice(("1004", eight), ("1004", eight), ("1004", eight), ("1001", eight), ("1004", eight));
        var device = await CreateAsync(three.Port);
        async Task<(int, int)> SyncAsync()
        {
            var preview = await (await ConnectAsync(device)).ReadAsync<ManualPreviewDto>();
            var result = await (await api.Client.PostAsJsonAsync("/api/manual-sync/execute", new { previewId = preview.PreviewId })).ReadAsync<BatchResultDto>();
            return (result.SuccessRecords, result.SkippedRecords);
        }

        Assert.Equal((4, 0), await SyncAsync());
        Assert.Equal((0, 4), await SyncAsync());
        // The same device one punch later.
        await api.WithDbAsync(db => db.Devices.Where(d => d.Id == device.Id).ExecuteUpdateAsync(s => s.SetProperty(d => d.Port, four.Port)));
        device = await api.GetAsync<DeviceDto>($"/api/devices/{device.Id}");
        Assert.Equal((1, 4), await SyncAsync());
        Assert.Equal([1, 2, 3, 4], await api.WithDbAsync(db => db.AttendanceRecords
            .Where(r => r.DeviceId == device.Id && r.AttendanceCode == "1004").Select(r => r.Occurrence).Order().ToListAsync()));
    }

    [Fact]
    public async Task A_failed_connection_reports_the_reason_and_leaves_no_trace()
    {
        using var fake = new FakeZkDevice(("NV1", new(2026, 12, 25, 8, 15, 0))) { Password = 1234 };
        var device = await CreateAsync(fake.Port);
        Assert.Equal("DEVICE_AUTH_FAILED", await (await ConnectAsync(device, "1")).ErrorCodeAsync(422));
        Assert.Null((await api.GetAsync<SyncConfigurationDto>($"/api/sync-configurations/{device.Id}")).LastConnectedAt);
    }
}
