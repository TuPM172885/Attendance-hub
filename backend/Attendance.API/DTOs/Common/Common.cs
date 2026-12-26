using System.ComponentModel.DataAnnotations;

namespace Attendance.API.DTOs.Common;

public record PagedResult<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalRecords)
{
    public int TotalPages => (int)Math.Ceiling(TotalRecords / (double)PageSize);
}

public class PagedQuery
{
    [Range(1, 10_000_000, ErrorMessage = "Số trang phải từ 1 trở lên.")]
    public int PageNumber { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Số dòng mỗi trang phải từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;

    public string? SortBy { get; set; }

    [RegularExpression("(?i)asc|desc", ErrorMessage = "Chiều sắp xếp chỉ nhận asc hoặc desc.")]
    public string? SortDirection { get; set; }
}

public class DateRangeQuery : PagedQuery, IValidatableObject
{
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate is { } from && !VietnamTime.IsSupported(from)) yield return new("Từ ngày nằm ngoài khoảng hỗ trợ.", [nameof(FromDate)]);
        if (ToDate is { } to && !VietnamTime.IsSupported(to)) yield return new("Đến ngày nằm ngoài khoảng hỗ trợ.", [nameof(ToDate)]);
        if (FromDate > ToDate) yield return new("Từ ngày phải trước hoặc bằng đến ngày.", [nameof(FromDate)]);
    }
}

public record OrganizationDto(long Id, string Code, string Name, bool IsActive);
public record LocationDto(long Id, string Code, string Name, string? Address, bool IsActive);
public record DeviceTypeDto(long Id, string Code, string Name, string? Description);

public class PreviewCommitRequest
{
    [Required(ErrorMessage = "Thiếu mã xem trước.")]
    public Guid? PreviewId { get; set; }
}

public record BatchResultDto(
    long HistoryId, Enums.SyncStatus Status, int TotalRecords, int SuccessRecords,
    int FailedRecords, int SkippedRecords, bool IsSimulated, string Message);
