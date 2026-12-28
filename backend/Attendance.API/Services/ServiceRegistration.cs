using Attendance.API.Integrations.AttendanceDevices;
using Attendance.API.Integrations.AttendanceDevices.ZkTeco;
using Attendance.API.Services.Implementations;
using Attendance.API.Services.Interfaces;
using Attendance.API.Services.Previews;

namespace Attendance.API.Services;

public static class ServiceRegistration
{
    public static IServiceCollection AddAttendanceServices(this IServiceCollection services)
    {
        services.AddSingleton<ICurrentUser, DemoCurrentUser>();
        services.AddScoped<IDeviceService, DeviceService>();
        services.AddScoped<ISyncConfigurationService, SyncConfigurationService>();
        services.AddSingleton<PreviewStore>();
        services.AddScoped<ISyncHistoryService, SyncHistoryService>();
        services.AddScoped<IAttendanceRecordService, AttendanceRecordService>();
        services.AddScoped<IAttendanceImportService, AttendanceImportService>();
        services.AddScoped<IAttendancePersistenceService, AttendancePersistenceService>();
        services.AddScoped<IManualSyncService, ManualSyncService>();
        services.AddSingleton<MockAttendanceDeviceReader>();
        services.AddSingleton<ZkTecoDeviceReader>();
        services.AddSingleton<IAttendanceDeviceReader, AttendanceDeviceReaderRouter>();
        return services;
    }
}
