using System.Text;

namespace Attendance.API.Services;

public static class Csv
{
    /// <summary>UTF-8 with BOM, every field quoted. Text that a spreadsheet could run as a formula is prefixed with '.</summary>
    public static byte[] Write(IEnumerable<IEnumerable<object?>> rows)
    {
        var text = string.Concat(rows.Select(row => string.Join(',', row.Select(Field)) + "\r\n"));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];
    }

    private static string Field(object? value)
    {
        var text = value?.ToString() ?? "";
        if (value is string && (text.StartsWith('\t') || text.StartsWith('\r') || text.TrimStart() is ['=' or '+' or '-' or '@', ..]))
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
