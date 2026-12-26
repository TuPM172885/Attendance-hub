namespace Attendance.API.Exceptions;

/// <summary>Expected business error, returned as ProblemDetails with a stable <see cref="Code"/>.</summary>
public class AppException(int status, string code, string title, string detail) : Exception(detail)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public string Title { get; } = title;
    public IDictionary<string, string[]>? Errors { get; private init; }

    public static AppException Validation(string field, string message) =>
        new(400, "VALIDATION_ERROR", "Dữ liệu không hợp lệ", message)
        {
            Errors = new Dictionary<string, string[]> { [field] = [message] },
        };

    public static AppException NotFound(string what) => new(404, "NOT_FOUND", "Không tìm thấy", $"{what} không tồn tại hoặc đã bị xóa.");

    public static AppException Conflict(string code, string title, string detail) => new(409, code, title, detail);

    public static AppException Unprocessable(string code, string detail) => new(422, code, "Tệp không thể xử lý", detail);

    public static AppException DeviceInUse() => Conflict("DEVICE_IN_USE", "Thiết bị đã có dữ liệu",
        "Không thể xóa thiết bị vì có bản ghi chấm công hoặc lịch sử đồng bộ. Hãy chuyển thiết bị sang ngừng áp dụng.");
}
