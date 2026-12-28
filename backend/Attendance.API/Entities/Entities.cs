using System.Net;
using Attendance.API.Enums;

namespace Attendance.API.Entities;

public class Organization
{
    public long Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Location
{
    public long Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
}

public class DeviceType
{
    public long Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
}

public class Device
{
    public long Id { get; set; }
    public int DeviceNumber { get; set; }
    public string DeviceName { get; set; } = "";
    public IPAddress IpAddress { get; set; } = IPAddress.None;
    public int Port { get; set; }
    public long DeviceTypeId { get; set; }
    public DeviceType DeviceType { get; set; } = null!;
    public long? LocationId { get; set; }
    public Location? Location { get; set; }
    public long? OrganizationId { get; set; }
    public Organization? Organization { get; set; }
    public DeviceStatus Status { get; set; }
    public string? Note { get; set; }
    public string? SerialNumber { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public SyncConfiguration SyncConfiguration { get; set; } = null!;
}

public class SyncConfiguration
{
    public long Id { get; set; }
    public long DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public bool IsEnabled { get; set; }
    /// <summary>Display-only text. Nothing in Phase 1 parses or executes it.</summary>
    public string? Schedule { get; set; }
    public DateTime? LastConnectedAt { get; set; }
    public string? LastConnectionInfo { get; set; }
    public DateTime? NextSyncAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class SyncHistory
{
    public long Id { get; set; }
    public long? DeviceId { get; set; }
    public Device? Device { get; set; }
    public required string SourceName { get; set; }
    public SyncStatus Status { get; set; }
    public required string Message { get; set; }
    public int TotalRecords { get; set; }
    public int SuccessRecords { get; set; }
    public int FailedRecords { get; set; }
    public int SkippedRecords { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime CompletedAt { get; set; }
    public SyncType SyncType { get; set; }
    public required string ExecutedBy { get; set; }
    public bool IsSimulated { get; set; }
    public Guid OperationId { get; set; }
}

public class AttendanceRecord
{
    public long Id { get; set; }
    public required string AttendanceCode { get; set; }
    public long DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public DateTime EventTime { get; set; }
    /// <summary>1, 2, 3… for punches of one person that a device logged in the same second; otherwise 1.</summary>
    public int Occurrence { get; set; } = 1;
    public ImportStatus ImportStatus { get; set; }
    public required string ImportedBy { get; set; }
    public DateTime ImportedAt { get; set; }
    public long? SyncHistoryId { get; set; }
    public SyncHistory? SyncHistory { get; set; }
    public AttendanceSource Source { get; set; }
    public DateTime CreatedAt { get; set; }
}
