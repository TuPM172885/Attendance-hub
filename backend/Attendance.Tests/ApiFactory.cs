using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Attendance.API.Data;
using Attendance.API.Data.Seeders;
using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.Devices;
using Attendance.API.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Attendance.Tests;

public class TestClock : TimeProvider
{
    public TimeSpan Offset { get; set; }
    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
}

/// <summary>
/// Runs the real API against a throwaway PostgreSQL database, one per test class. The development database is never touched:
/// only its server and credentials are reused (User Secrets, or TEST_CONNECTION_STRING).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static int _sequence;
    private readonly string _connection = BuildConnection();

    public TestClock Clock { get; } = new();
    public HttpClient Client { get; private set; } = null!;

    private static string BuildConnection()
    {
        var source = Environment.GetEnvironmentVariable("TEST_CONNECTION_STRING")
            ?? new ConfigurationBuilder().AddUserSecrets<Program>().Build().GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Cần User Secrets của API hoặc biến TEST_CONNECTION_STRING để chạy test.");
        return new NpgsqlConnectionStringBuilder(source)
        {
            Database = $"attendance_test_{Guid.NewGuid():N}",
            MaxPoolSize = 15,
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connection);
        builder.ConfigureAppConfiguration(c => c.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = _connection }));
        builder.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(Clock));
    }

    public async Task InitializeAsync()
    {
        Client = CreateClient();
        await WithDbAsync(async db =>
        {
            await db.Database.MigrateAsync();
            await new DemoSeeder(db).RunAsync();
            return 0;
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await WithDbAsync(db => db.Database.EnsureDeletedAsync());
        await base.DisposeAsync();
    }

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<T> GetAsync<T>(string url) => (await Client.GetFromJsonAsync<T>(url, Json))!;

    public async Task<DeviceRequest> NewDeviceRequestAsync()
    {
        var n = Interlocked.Increment(ref _sequence);
        var types = await GetAsync<List<DeviceTypeDto>>("/api/device-types");
        return new DeviceRequest
        {
            DeviceNumber = 10_000 + n,
            DeviceName = $"Máy test {n}",
            IpAddress = $"10.1.{n / 250}.{n % 250 + 1}",
            Port = 4370,
            DeviceTypeId = types[0].Id,
            Status = DeviceStatus.Active,
            SerialNumber = $"TEST-{n}",
        };
    }

    public async Task<DeviceDto> CreateDeviceAsync(Action<DeviceRequest>? customize = null)
    {
        var request = await NewDeviceRequestAsync();
        customize?.Invoke(request);
        var response = await Client.PostAsJsonAsync("/api/devices", request, Json);
        response.EnsureSuccessStatusCode();
        return await response.ReadAsync<DeviceDto>();
    }
}

public static class HttpExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(ApiFactory.Json))!;

    /// <summary>Asserts the status and returns the stable business code of the ProblemDetails body.</summary>
    public static async Task<string?> ErrorCodeAsync(this HttpResponseMessage response, int expectedStatus)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True((int)response.StatusCode == expectedStatus, $"Expected {expectedStatus}, got {(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        Assert.True(json.RootElement.TryGetProperty("traceId", out _));
        return json.RootElement.GetProperty("code").GetString();
    }
}
