using Attendance.API.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace Attendance.API.Middlewares;

/// <summary>Turns every exception into ProblemDetails without leaking stack traces or connection details.</summary>
public class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested) return true;

        var error = exception as AppException ?? Translate(exception);
        if (error.Status >= 500) logger.LogError(exception, "Request failed with {Code}", error.Code);

        ProblemDetails problem = error.Errors is null
            ? new ProblemDetails()
            : new HttpValidationProblemDetails(error.Errors);
        problem.Type = "about:blank";
        problem.Title = error.Title;
        problem.Status = error.Status;
        problem.Detail = error.Message;
        problem.Extensions["code"] = error.Code;

        context.Response.StatusCode = error.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
    }

    private static AppException Translate(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case BadHttpRequestException { StatusCode: 413 }:
                    return new(413, "FILE_TOO_LARGE", "Tệp quá lớn", "Dữ liệu gửi lên vượt dung lượng cho phép.");
                case BadHttpRequestException bad:
                    return new(bad.StatusCode, "BAD_REQUEST", "Yêu cầu không hợp lệ", "Yêu cầu không đúng định dạng.");
                case PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ix_devices_device_number" }:
                    return AppException.Conflict("DEVICE_NUMBER_EXISTS", "Số máy đã tồn tại", "Số máy đã được dùng cho thiết bị khác.");
                case PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ix_devices_ip_address_port" }:
                    return AppException.Conflict("DEVICE_ENDPOINT_EXISTS", "Địa chỉ kết nối đã tồn tại", "Địa chỉ IP và cổng đã được dùng cho thiết bị khác.");
                case PostgresException { SqlState: PostgresErrorCodes.CharacterNotInRepertoire or PostgresErrorCodes.UntranslatableCharacter }:
                    return new(400, "INVALID_TEXT", "Dữ liệu không hợp lệ", "Nội dung có ký tự không được hỗ trợ.");
                case PostgresException postgres when !postgres.IsTransient:
                    return new(500, "INTERNAL_ERROR", "Lỗi hệ thống", "Không thể xử lý yêu cầu. Vui lòng thử lại sau.");
                case NpgsqlException:
                    return new(503, "DATABASE_UNAVAILABLE", "Cơ sở dữ liệu chưa sẵn sàng", "Không thể truy cập cơ sở dữ liệu. Vui lòng thử lại sau.");
            }
        }
        return new(500, "INTERNAL_ERROR", "Lỗi hệ thống", "Không thể xử lý yêu cầu. Vui lòng thử lại sau.");
    }
}
