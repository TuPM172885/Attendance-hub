using Attendance.API.DTOs.ManualSync;

namespace Attendance.API.Services.Interfaces;

public interface IManualSyncService
{
    /// <summary>Checks the endpoint against declared devices and previews mock events. Saves no history or records.</summary>
    Task<ManualPreviewDto> ConnectAsync(ManualConnectRequest request, CancellationToken ct);
}
