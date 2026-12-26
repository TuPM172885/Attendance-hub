namespace Attendance.API.Enums;

public enum DeviceStatus : short { Inactive = 0, Active = 1 }

public enum SyncStatus : short { Success = 1, Partial = 2, Failed = 3 }

public enum SyncType : short { Auto = 1, Manual = 2, Import = 3 }

public enum ImportStatus : short { Pending = 0, Imported = 1 }

public enum AttendanceSource : short { Demo = 0, Auto = 1, Manual = 2, Import = 3 }

/// <summary>Derived value for the API only. None means the device has no Auto/Manual history yet.</summary>
public enum LatestSyncStatus { None = 0, Success = 1, Partial = 2, Failed = 3 }

public enum ImportRowStatus { Valid, Error, Duplicate }
