using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Attendance.API.Middlewares;
using Attendance.API.Services.Implementations;
using Attendance.API.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Attendance.API.Controllers;

[ApiController]
[Route("api/attendance-records")]
public class AttendanceRecordsController(
    IAttendanceRecordService records, IAttendanceImportService imports, IAttendancePersistenceService persistence) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AttendanceRecordDto>> List([FromQuery] AttendanceRecordQuery query, CancellationToken ct) => records.ListAsync(query, ct);

    [HttpGet("stats")]
    public Task<AttendanceStatsDto> Stats(CancellationToken ct) => records.StatsAsync(ct);

    [HttpGet("{id:long}")]
    public Task<AttendanceRecordDto> Get(long id, CancellationToken ct) => records.GetAsync(id, ct);

    [HttpGet("import/template")]
    public async Task<FileContentResult> Template(CancellationToken ct) =>
        File(await imports.TemplateAsync(ct), "text/csv; charset=utf-8", "attendance-template.csv");

    [HttpPost("import/preview")]
    [Consumes("multipart/form-data")]
    [MaxUpload(AttendanceImportService.MaxFileBytes)]
    public async Task<ImportPreviewDto> Preview(IFormFile? file, CancellationToken ct)
    {
        if (file is null) throw AppException.Validation("file", "Vui lòng chọn tệp CSV.");
        if (file.Length > AttendanceImportService.MaxFileBytes) throw MaxUploadAttribute.TooLarge(AttendanceImportService.MaxFileBytes);
        await using var stream = file.OpenReadStream();
        return await imports.PreviewAsync(stream, ct);
    }

    [HttpPost("import/commit")]
    public Task<BatchResultDto> Commit(PreviewCommitRequest request, CancellationToken ct) =>
        persistence.CommitAsync(request.PreviewId!.Value, SyncType.Import, ct);
}
