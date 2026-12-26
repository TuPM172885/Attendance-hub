using Attendance.API.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Attendance.API.Middlewares;

/// <summary>Rejects an oversized upload with 413 before the body is read; model binding would report it as a plain 400.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MaxUploadAttribute(int maxFileBytes) : Attribute, IResourceFilter
{
    private const int MultipartOverhead = 64 * 1024;

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (context.HttpContext.Request.ContentLength > maxFileBytes + MultipartOverhead) throw TooLarge(maxFileBytes);
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }

    public static AppException TooLarge(int maxFileBytes) =>
        new(413, "FILE_TOO_LARGE", "Tệp quá lớn", $"Tệp vượt quá {maxFileBytes / 1024 / 1024} MB.");
}
