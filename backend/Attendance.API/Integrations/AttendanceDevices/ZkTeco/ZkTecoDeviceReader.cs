using System.Globalization;
using System.Net.Sockets;
using Attendance.API.DTOs.Common;
using Attendance.API.Exceptions;

namespace Attendance.API.Integrations.AttendanceDevices.ZkTeco;

/// <summary>Reads the attendance log of a ZKTeco device over TCP. The device clock is taken to be Vietnam time.</summary>
public class ZkTecoDeviceReader(ILogger<ZkTecoDeviceReader> logger) : IAttendanceDeviceReader
{
    public const string DeviceTypeCode = "ZKTECO";

    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Covers the whole read and stays below the 60 seconds the web client waits.</summary>
    public TimeSpan ReadTimeout { get; init; } = TimeSpan.FromSeconds(45);

    public async Task<DeviceReadResult> ReadAsync(
        DeviceConnectionInfo connection, AttendanceReadFilter filter, CancellationToken cancellationToken)
    {
        var password = ParsePassword(connection.Password);
        try
        {
            using var client = await ConnectAsync(connection, cancellationToken);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ReadTimeout);
            await client.LoginAsync(password, timeout.Token);
            var (logs, unreadable) = await client.ReadAttendanceAsync(timeout.Token);
            await LogoutAsync(client, timeout.Token);

            if (unreadable > 0) logger.LogWarning("Device {Device} returned {Count} unreadable attendance records", connection, unreadable);
            return new DeviceReadResult(IsSimulated: false, Select(logs, filter));
        }
        catch (ZkAuthenticationException e)
        {
            throw new AppException(422, "DEVICE_AUTH_FAILED", "Thiết bị từ chối đăng nhập", e.PasswordMissing
                ? "Thiết bị yêu cầu mật khẩu kết nối. Vui lòng nhập mật khẩu."
                : "Mật khẩu kết nối thiết bị không đúng.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AppException(504, "DEVICE_TIMEOUT", "Thiết bị không phản hồi",
                "Thiết bị phản hồi quá lâu. Kiểm tra địa chỉ IP, cổng và kết nối mạng rồi thử lại.");
        }
        catch (Exception e) when (e is SocketException or IOException)
        {
            logger.LogWarning(e, "Connection to device {Device} failed", connection);
            throw new AppException(502, "DEVICE_UNREACHABLE", "Không kết nối được thiết bị",
                "Không kết nối được thiết bị hoặc kết nối bị ngắt giữa chừng. Kiểm tra thiết bị đang bật và mạng thông suốt.");
        }
        catch (ZkProtocolException e)
        {
            logger.LogWarning(e, "Device {Device} sent unexpected data", connection);
            throw new AppException(502, "DEVICE_PROTOCOL_ERROR", "Dữ liệu thiết bị không hợp lệ",
                "Thiết bị trả về dữ liệu không đúng định dạng được hỗ trợ.");
        }
    }

    private async Task<ZkClient> ConnectAsync(DeviceConnectionInfo connection, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ConnectTimeout);
        return await ZkClient.ConnectAsync(connection.IpAddress, connection.Port, timeout.Token);
    }

    /// <summary>The data is already complete here, so a failed goodbye must not fail the read.</summary>
    private static async Task LogoutAsync(ZkClient client, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(1));
        try { await client.LogoutAsync(timeout.Token); }
        catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ZkProtocolException) { }
    }

    private static uint? ParsePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password)) return null;
        return uint.TryParse(password.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw AppException.Validation("password", "Mật khẩu thiết bị ZKTeco chỉ gồm chữ số.");
    }

    private static List<DeviceAttendanceEvent> Select(List<ZkAttendanceLog> logs, AttendanceReadFilter filter) => logs
        .Where(l => filter.FromDate is not { } from || DateOnly.FromDateTime(l.LocalTime) >= from)
        .Where(l => filter.ToDate is not { } to || DateOnly.FromDateTime(l.LocalTime) <= to)
        .Where(l => filter.AttendanceCode is null || l.UserId == filter.AttendanceCode)
        .OrderBy(l => l.LocalTime).ThenBy(l => l.UserId, StringComparer.Ordinal)
        .Select(l => new DeviceAttendanceEvent(l.UserId,
            VietnamTime.ToUtc(DateOnly.FromDateTime(l.LocalTime), TimeOnly.FromDateTime(l.LocalTime))))
        .ToList();
}
