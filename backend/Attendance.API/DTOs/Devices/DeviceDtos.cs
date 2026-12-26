using System.ComponentModel.DataAnnotations;
using Attendance.API.DTOs.Common;
using Attendance.API.Enums;

namespace Attendance.API.DTOs.Devices;

public class DeviceQuery : PagedQuery
{
    public string? Q { get; set; }
    public DeviceStatus? Status { get; set; }
    public long? DeviceTypeId { get; set; }
    public long? OrganizationId { get; set; }
    public long? LocationId { get; set; }
}

public class DeviceRequest
{
    [Required(ErrorMessage = "Số máy là bắt buộc.")]
    [Range(1, int.MaxValue, ErrorMessage = "Số máy phải lớn hơn 0.")]
    public int? DeviceNumber { get; set; }

    [Required(ErrorMessage = "Tên thiết bị không được để trống.")]
    [StringLength(255, ErrorMessage = "Tên thiết bị tối đa 255 ký tự.")]
    public string? DeviceName { get; set; }

    [Required(ErrorMessage = "Địa chỉ IP là bắt buộc.")]
    public string? IpAddress { get; set; }

    [Required(ErrorMessage = "Cổng mạng là bắt buộc.")]
    [Range(1, 65535, ErrorMessage = "Cổng mạng phải từ 1 đến 65535.")]
    public int? Port { get; set; }

    [Required(ErrorMessage = "Loại thiết bị là bắt buộc.")]
    public long? DeviceTypeId { get; set; }

    public long? OrganizationId { get; set; }
    public long? LocationId { get; set; }

    [Required(ErrorMessage = "Trạng thái máy là bắt buộc.")]
    public DeviceStatus? Status { get; set; }

    [StringLength(4000, ErrorMessage = "Ghi chú tối đa 4000 ký tự.")]
    public string? Note { get; set; }

    [StringLength(100, ErrorMessage = "Số serial tối đa 100 ký tự.")]
    public string? SerialNumber { get; set; }
}

public record DeviceDto(
    long Id, int DeviceNumber, string DeviceName, string IpAddress, int Port,
    long DeviceTypeId, string DeviceTypeName,
    long? OrganizationId, string? OrganizationCode, string? OrganizationName,
    long? LocationId, string? LocationCode, string? LocationName,
    DeviceStatus Status, string? Note, string? SerialNumber, DateTime CreatedAt, DateTime? UpdatedAt);

public record DeviceStatsDto(int Total, int Active, int Inactive);
