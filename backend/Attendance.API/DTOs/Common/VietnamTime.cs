namespace Attendance.API.DTOs.Common;

/// <summary>Conversions between stored UTC instants and the business calendar (Asia/Ho_Chi_Minh).</summary>
public static class VietnamTime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    /// <summary>Keeps conversions inside the DateTime range; also excludes pre-epoch dates, which are always typos here.</summary>
    public static bool IsSupported(DateOnly date) => date.Year is >= 1970 and <= 9998;

    public static DateTime ToUtc(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), Zone);

    public static DateTime StartOfDayUtc(DateOnly date) => ToUtc(date, TimeOnly.MinValue);

    public static DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);

    public static DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc));

    public static TimeOnly TimeOf(DateTime utc) => TimeOnly.FromDateTime(ToLocal(utc));
}
