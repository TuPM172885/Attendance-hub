using System.Net;
using System.Net.Http.Json;
using System.Text;
using Attendance.API.Data.Seeders;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.Devices;
using Attendance.API.Enums;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Tests;

public class DeviceTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Create_stores_device_and_disabled_configuration()
    {
        var request = await api.NewDeviceRequestAsync();
        request.DeviceName = "  Máy mới  ";
        var response = await api.Client.PostAsJsonAsync("/api/devices", request, ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var device = await response.ReadAsync<DeviceDto>();
        Assert.EndsWith($"/api/devices/{device.Id}", response.Headers.Location!.ToString());
        Assert.Equal("Máy mới", device.DeviceName);
        var configuration = await api.WithDbAsync(db => db.SyncConfigurations.SingleAsync(c => c.DeviceId == device.Id));
        Assert.False(configuration.IsEnabled);
        Assert.Null(configuration.NextSyncAt);
    }

    [Fact]
    public async Task Duplicate_number_or_endpoint_is_rejected_and_original_kept()
    {
        var first = await api.CreateDeviceAsync();
        var second = await api.CreateDeviceAsync();

        var number = await api.NewDeviceRequestAsync();
        number.DeviceNumber = first.DeviceNumber;
        Assert.Equal("DEVICE_NUMBER_EXISTS", await (await api.Client.PostAsJsonAsync("/api/devices", number, ApiFactory.Json)).ErrorCodeAsync(409));

        var endpoint = await api.NewDeviceRequestAsync();
        endpoint.DeviceNumber = second.DeviceNumber;
        endpoint.IpAddress = first.IpAddress;
        Assert.Equal("DEVICE_ENDPOINT_EXISTS", await (await api.Client.PutAsJsonAsync($"/api/devices/{second.Id}", endpoint, ApiFactory.Json)).ErrorCodeAsync(409));
        Assert.Equal(second, await api.GetAsync<DeviceDto>($"/api/devices/{second.Id}"));
    }

    [Fact]
    public async Task Same_ip_with_another_port_is_allowed()
    {
        var first = await api.CreateDeviceAsync();
        var second = await api.CreateDeviceAsync(r => { r.IpAddress = first.IpAddress; r.Port = first.Port + 1; });
        Assert.Equal(first.IpAddress, second.IpAddress);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("192.168.1")]
    [InlineData("192.168.1.256")]
    [InlineData("192.168.01.1")]
    [InlineData("192.168.1.0/24")]
    [InlineData("fe80::1%3")]
    [InlineData("2001:db8::/64")]
    [InlineData("[::1]")]
    [InlineData("may-cham-cong.local")]
    public async Task Invalid_ip_is_rejected(string ip)
    {
        var request = await api.NewDeviceRequestAsync();
        request.IpAddress = ip;
        await AssertRejectedAsync(request);
    }

    [Theory]
    [InlineData("2001:DB8:0:0:0:0:0:1", "2001:db8::1")]
    [InlineData("::ffff:172.16.5.9", "172.16.5.9")]
    public async Task Ip_is_normalized_and_round_trips(string input, string stored)
    {
        var device = await api.CreateDeviceAsync(r => r.IpAddress = input);
        Assert.Equal(stored, (await api.GetAsync<DeviceDto>($"/api/devices/{device.Id}")).IpAddress);
    }

    [Fact]
    public async Task Invalid_fields_and_foreign_keys_are_rejected()
    {
        async Task Check(Action<DeviceRequest> change)
        {
            var request = await api.NewDeviceRequestAsync();
            change(request);
            await AssertRejectedAsync(request);
        }

        await Check(r => r.DeviceNumber = 0);
        await Check(r => r.DeviceName = "   ");
        await Check(r => r.Port = 0);
        await Check(r => r.Port = 65536);
        await Check(r => r.DeviceTypeId = 999_999);
        await Check(r => r.OrganizationId = 999_999);
        await Check(r => r.LocationId = 999_999);
        await Check(r => r.Status = null);
    }

    [Theory]
    [InlineData("""{"status":"Broken"}""")]
    [InlineData("""{"status":7}""")]
    [InlineData("""{ not json""")]
    public async Task Malformed_body_returns_validation_problem_without_internals(string json)
    {
        var response = await api.Client.PostAsync("/api/devices", new StringContent(json, Encoding.UTF8, "application/json"));
        Assert.Equal("VALIDATION_ERROR", await response.ErrorCodeAsync(400));
        Assert.DoesNotContain("Attendance.API", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Null_character_is_a_client_error()
    {
        var request = await api.NewDeviceRequestAsync();
        request.DeviceName = "a\0b";
        Assert.Equal("INVALID_TEXT", await (await api.Client.PostAsJsonAsync("/api/devices", request, ApiFactory.Json)).ErrorCodeAsync(400));
    }

    [Fact]
    public async Task Deactivating_disables_schedule_and_keeps_history()
    {
        var device = await api.WithDbAsync(db => db.Devices.Include(d => d.SyncConfiguration).FirstAsync(d => d.SyncConfiguration.IsEnabled));
        var historyCount = await api.WithDbAsync(db => db.SyncHistories.CountAsync(h => h.DeviceId == device.Id));
        var current = await api.GetAsync<DeviceDto>($"/api/devices/{device.Id}");
        var response = await api.Client.PutAsJsonAsync($"/api/devices/{device.Id}", new DeviceRequest
        {
            DeviceNumber = current.DeviceNumber, DeviceName = "Đã đổi tên", IpAddress = current.IpAddress, Port = current.Port,
            DeviceTypeId = current.DeviceTypeId, Status = DeviceStatus.Inactive,
        }, ApiFactory.Json);

        var updated = await response.ReadAsync<DeviceDto>();
        Assert.Equal(device.Id, updated.Id);
        Assert.Equal("Đã đổi tên", updated.DeviceName);
        Assert.NotNull(updated.UpdatedAt);
        Assert.Null(updated.OrganizationId);
        var configuration = await api.WithDbAsync(db => db.SyncConfigurations.SingleAsync(c => c.DeviceId == device.Id));
        Assert.False(configuration.IsEnabled);
        Assert.Equal(device.SyncConfiguration.Schedule, configuration.Schedule);
        Assert.Equal(historyCount, await api.WithDbAsync(db => db.SyncHistories.CountAsync(h => h.DeviceId == device.Id)));
    }

    [Fact]
    public async Task Delete_removes_unused_device_and_its_configuration()
    {
        var device = await api.CreateDeviceAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await api.Client.DeleteAsync($"/api/devices/{device.Id}")).StatusCode);
        Assert.Equal("NOT_FOUND", await (await api.Client.GetAsync($"/api/devices/{device.Id}")).ErrorCodeAsync(404));
        Assert.Equal("NOT_FOUND", await (await api.Client.DeleteAsync($"/api/devices/{device.Id}")).ErrorCodeAsync(404));
        Assert.False(await api.WithDbAsync(db => db.SyncConfigurations.AnyAsync(c => c.DeviceId == device.Id)));
    }

    [Fact]
    public async Task Delete_is_blocked_when_device_has_data()
    {
        var id = await api.WithDbAsync(db => db.AttendanceRecords.Select(r => r.DeviceId).FirstAsync());
        var before = await api.WithDbAsync(db => db.AttendanceRecords.CountAsync());
        Assert.Equal("DEVICE_IN_USE", await (await api.Client.DeleteAsync($"/api/devices/{id}")).ErrorCodeAsync(409));
        Assert.Equal(before, await api.WithDbAsync(db => db.AttendanceRecords.CountAsync()));
    }

    [Fact]
    public async Task Search_filter_sort_and_paging_run_on_the_server()
    {
        var all = await api.GetAsync<PagedResult<DeviceDto>>("/api/devices?q=MCC&pageSize=100");
        Assert.Equal(await api.WithDbAsync(db => db.Devices.CountAsync(d => d.DeviceName.Contains("MCC"))), all.TotalRecords);

        var second = await api.GetAsync<PagedResult<DeviceDto>>("/api/devices?q=MCC&pageSize=10&pageNumber=2&sortBy=deviceName&sortDirection=desc");
        var names = await api.WithDbAsync(db => db.Devices.Where(d => d.DeviceName.Contains("MCC"))
            .OrderByDescending(d => d.DeviceName).ThenByDescending(d => d.Id).Skip(10).Take(10).Select(d => d.Id).ToListAsync());
        Assert.Equal(names, second.Items.Select(d => d.Id));
        Assert.Equal(all.TotalRecords, second.TotalRecords);

        var byIp = await api.GetAsync<PagedResult<DeviceDto>>("/api/devices?q=192.168.2.1&pageSize=100");
        Assert.NotEmpty(byIp.Items);
        Assert.All(byIp.Items, d => Assert.Contains("192.168.2.1", d.IpAddress));
        // The /32 netmask that PostgreSQL adds when casting inet to text must not be searchable.
        Assert.Equal(0, (await api.GetAsync<PagedResult<DeviceDto>>("/api/devices?q=/32")).TotalRecords);
        Assert.Equal(0, (await api.GetAsync<PagedResult<DeviceDto>>("/api/devices?q=%25")).TotalRecords);

        var organization = (await api.GetAsync<List<OrganizationDto>>("/api/organizations"))[0];
        var filtered = await api.GetAsync<PagedResult<DeviceDto>>($"/api/devices?status=Inactive&organizationId={organization.Id}&pageSize=100");
        Assert.NotEmpty(filtered.Items);
        Assert.All(filtered.Items, d => { Assert.Equal(DeviceStatus.Inactive, d.Status); Assert.Equal(organization.Id, d.OrganizationId); });

        var empty = await api.GetAsync<PagedResult<DeviceDto>>("/api/devices?q=khong-co-may-nay");
        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.TotalPages);
    }

    [Theory]
    [InlineData("deviceNumber")]
    [InlineData("ipAddress")]
    [InlineData("port")]
    [InlineData("deviceTypeName")]
    [InlineData("locationName")]
    [InlineData("organizationName")]
    [InlineData("status")]
    [InlineData("note")]
    public async Task Every_sort_key_works(string key) =>
        Assert.NotEmpty((await api.GetAsync<PagedResult<DeviceDto>>($"/api/devices?sortBy={key}&sortDirection=desc")).Items);

    [Theory]
    [InlineData("sortBy=password")]
    [InlineData("sortDirection=sideways")]
    [InlineData("pageSize=101")]
    [InlineData("pageNumber=0")]
    [InlineData("status=Broken")]
    public async Task Invalid_query_returns_400(string query) =>
        Assert.Equal("VALIDATION_ERROR", await (await api.Client.GetAsync($"/api/devices?{query}")).ErrorCodeAsync(400));

    [Fact]
    public async Task Export_covers_whole_filter_and_neutralizes_formulas()
    {
        await api.CreateDeviceAsync(r => { r.DeviceName = "=HYPERLINK(\"x\"),1"; r.Note = "@cmd"; });
        var response = await api.Client.GetAsync("/api/devices/export?pageSize=1");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\"),1\"", text);
        Assert.Contains("\"'@cmd\"", text);
        Assert.Equal(await api.WithDbAsync(db => db.Devices.CountAsync()) + 1, text.TrimEnd().Split("\r\n").Length);
    }

    [Fact]
    public async Task Seeding_again_changes_nothing()
    {
        var count = await api.WithDbAsync(db => db.Devices.CountAsync());
        await api.WithDbAsync(db => new DemoSeeder(db).RunAsync());
        Assert.Equal(count, await api.WithDbAsync(db => db.Devices.CountAsync()));
        Assert.Equal(4, await api.WithDbAsync(db => db.Organizations.CountAsync()));
    }

    [Fact]
    public async Task Health_and_unknown_routes_respond()
    {
        Assert.Equal(HttpStatusCode.OK, (await api.Client.GetAsync("/health")).StatusCode);
        Assert.Equal("NOT_FOUND", await (await api.Client.GetAsync("/api/nope")).ErrorCodeAsync(404));
    }

    private async Task AssertRejectedAsync(DeviceRequest request)
    {
        Assert.Equal("VALIDATION_ERROR", await (await api.Client.PostAsJsonAsync("/api/devices", request, ApiFactory.Json)).ErrorCodeAsync(400));
        Assert.False(await api.WithDbAsync(db => db.Devices.AnyAsync(d => d.DeviceNumber == request.DeviceNumber)));
    }
}
