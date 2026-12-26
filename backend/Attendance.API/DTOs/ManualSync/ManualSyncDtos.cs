using System.ComponentModel.DataAnnotations;
using Attendance.API.DTOs.Common;

namespace Attendance.API.DTOs.ManualSync;

/// <summary>Has no password field on purpose: the mock needs none, and it must not be received, stored or logged.</summary>
public class ManualConnectRequest : IValidatableObject
{
    private const int MaxDays = 31;

    public long? DeviceId { get; set; }

    [Required(ErrorMessage = "Loại thiết bị là bắt buộc.")]
    public long? DeviceTypeId { get; set; }

    [Required(ErrorMessage = "Địa chỉ IP là bắt buộc.")]
    public string? IpAddress { get; set; }

    [Required(ErrorMessage = "Cổng mạng là bắt buộc.")]
    [Range(1, 65535, ErrorMessage = "Cổng mạng phải từ 1 đến 65535.")]
    public int? Port { get; set; }

    [StringLength(50, ErrorMessage = "Mã chấm công tối đa 50 ký tự.")]
    public string? AttendanceCode { get; set; }

    [Required(ErrorMessage = "Từ ngày là bắt buộc.")]
    public DateOnly? FromDate { get; set; }

    [Required(ErrorMessage = "Đến ngày là bắt buộc.")]
    public DateOnly? ToDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IpAddressParser.TryParse(IpAddress, out _)) yield return new("Địa chỉ IP không hợp lệ.", [nameof(IpAddress)]);
        if (AttendanceCode?.Any(char.IsControl) == true) yield return new("Mã chấm công có ký tự không hợp lệ.", [nameof(AttendanceCode)]);
        if (FromDate is not { } from || ToDate is not { } to) yield break;
        if (!VietnamTime.IsSupported(from) || !VietnamTime.IsSupported(to)) yield return new("Ngày nằm ngoài khoảng hỗ trợ.", [nameof(FromDate)]);
        else if (from > to) yield return new("Từ ngày phải trước hoặc bằng đến ngày.", [nameof(FromDate)]);
        else if (to.DayNumber - from.DayNumber >= MaxDays) yield return new($"Khoảng truy vấn tối đa {MaxDays} ngày.", [nameof(ToDate)]);
    }
}

public record ManualPreviewItemDto(long DeviceId, DateTime EventTime, string IpAddress, int Port, string? SerialNumber,
    string DeviceUserId, DateOnly RecordDate, TimeOnly RecordTime);

public record ManualPreviewDto(Guid PreviewId, bool IsSimulated, DateTime ExpiresAt, int TotalRecords, IReadOnlyList<ManualPreviewItemDto> Items);
