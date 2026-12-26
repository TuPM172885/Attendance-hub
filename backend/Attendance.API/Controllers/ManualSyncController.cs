using Attendance.API.DTOs.Common;
using Attendance.API.DTOs.ManualSync;
using Attendance.API.Enums;
using Attendance.API.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Attendance.API.Controllers;

[ApiController]
[Route("api/manual-sync")]
public class ManualSyncController(IManualSyncService service, IAttendancePersistenceService persistence) : ControllerBase
{
    [HttpPost("connect")]
    public Task<ManualPreviewDto> Connect(ManualConnectRequest request, CancellationToken ct) => service.ConnectAsync(request, ct);

    [HttpPost("execute")]
    public Task<BatchResultDto> Execute(PreviewCommitRequest request, CancellationToken ct) =>
        persistence.CommitAsync(request.PreviewId!.Value, SyncType.Manual, ct);
}
