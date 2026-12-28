using System.ComponentModel.DataAnnotations;
using Attendance.API.DTOs.Common;

namespace Attendance.API.DTOs.ManualSync;

public class ManualConnectRequest : IValidatableObject
{
    public long? DeviceId { get; set; }

    [Required(ErrorMessage = "Loại thiết bị là bắt buộc.")]
    public long? DeviceTypeId { get; set; }

    [Required(ErrorMessage = "Địa chỉ IP là bắt buộc.")]
    public string? IpAddress { get; set; }

    [Required(ErrorMessage = "Cổng mạng là bắt buộc.")]
    [Range(1, 65535, ErrorMessage = "Cổng mạng phải từ 1 đến 65535.")]
    public int? Port { get; set; }

    /// <summary>Device connection password. Used for this request only; it must never be stored or logged.</summary>
    [StringLength(20, ErrorMessage = "Mật khẩu tối đa 20 ký tự.")]
    public string? Password { get; set; }

    [StringLength(50, ErrorMessage = "Mã chấm công tối đa 50 ký tự.")]
    public string? AttendanceCode { get; set; }

    /// <summary>Both dates are optional for real devices, where an open bound means everything on the device.</summary>
    public DateOnly? FromDate { get; set; }

    public DateOnly? ToDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IpAddressParser.TryParse(IpAddress, out _)) yield return new("Địa chỉ IP không hợp lệ.", [nameof(IpAddress)]);
        if (AttendanceCode?.Any(char.IsControl) == true) yield return new("Mã chấm công có ký tự không hợp lệ.", [nameof(AttendanceCode)]);
        if (FromDate is { } from && !VietnamTime.IsSupported(from)) yield return new("Ngày nằm ngoài khoảng hỗ trợ.", [nameof(FromDate)]);
        else if (ToDate is { } to && !VietnamTime.IsSupported(to)) yield return new("Ngày nằm ngoài khoảng hỗ trợ.", [nameof(ToDate)]);
        else if (FromDate > ToDate) yield return new("Từ ngày phải trước hoặc bằng đến ngày.", [nameof(FromDate)]);
    }
}

public record ManualPreviewItemDto(long DeviceId, DateTime EventTime, string IpAddress, int Port, string? SerialNumber,
    string DeviceUserId, DateOnly RecordDate, TimeOnly RecordTime);

/// <param name="Items">Only the latest rows of a large log; <paramref name="TotalRecords"/> is what a commit saves.</param>
public record ManualPreviewDto(Guid PreviewId, bool IsSimulated, DateTime ExpiresAt, int TotalRecords, IReadOnlyList<ManualPreviewItemDto> Items);
