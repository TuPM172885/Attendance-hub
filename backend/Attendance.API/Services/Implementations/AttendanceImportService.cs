using System.Globalization;
using System.Text;
using Attendance.API.Data;
using Attendance.API.DTOs.AttendanceRecords;
using Attendance.API.DTOs.Common;
using Attendance.API.Entities;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Attendance.API.Services.Interfaces;
using Attendance.API.Services.Previews;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Services.Implementations;

public class AttendanceImportService(AppDbContext db, PreviewStore previews, TimeProvider clock) : IAttendanceImportService
{
    public const int MaxFileBytes = 2 * 1024 * 1024;
    private const int MaxRows = 10_000;
    private const int SampleSize = 200;
    private const int SampleErrors = 100;
    private static readonly string[] Columns = ["attendance_code", "date", "time", "device_number"];

    public async Task<byte[]> TemplateAsync(CancellationToken ct)
    {
        var device = await db.Devices.OrderBy(d => d.DeviceNumber).Select(d => (int?)d.DeviceNumber).FirstOrDefaultAsync(ct) ?? 101;
        var today = VietnamTime.DateOf(clock.GetUtcNow().UtcDateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return Csv.Write([Columns, ["NV2001", today, "08:30:00", device], ["NV2001", today, "17:30:00", device]]);
    }

    public async Task<ImportPreviewDto> PreviewAsync(Stream file, CancellationToken ct)
    {
        var rows = Parse(await ReadTextAsync(file, ct));
        var numbers = rows.Select(r => r.ParsedDeviceNumber).OfType<int>().Distinct().ToArray();
        var devices = await db.Devices.AsNoTracking().Where(d => numbers.Contains(d.DeviceNumber)).ToDictionaryAsync(d => d.DeviceNumber, ct);

        var seen = new HashSet<PreviewEvent>();
        foreach (var row in rows)
        {
            row.Validate(devices);
            if (row.Event is not null && !seen.Add(row.Event)) row.MarkDuplicate("Trùng với dòng trước trong tệp.");
        }
        await MarkStoredDuplicatesAsync(rows.Where(r => r.Status == ImportRowStatus.Valid).ToList(), ct);

        var valid = rows.Where(r => r.Status == ImportRowStatus.Valid).Select(r => r.Event!).ToList();
        var failed = rows.Count(r => r.Status == ImportRowStatus.Error);
        var skipped = rows.Count - valid.Count - failed;
        var batch = previews.Add(SyncType.Import, valid, failed, skipped, device: null, isSimulated: false);

        // Every status stays visible in the sample even when one of them fills the start of the file.
        var errors = rows.Where(r => r.Status == ImportRowStatus.Error).Take(SampleErrors).ToList();
        var sample = rows.Where(r => r.Status != ImportRowStatus.Error).Take(SampleSize - errors.Count).Concat(errors)
            .OrderBy(r => r.RowNumber).Select(r => r.ToDto()).ToList();
        return new ImportPreviewDto(batch.Id, batch.ExpiresAt, rows.Count, valid.Count, failed, skipped, sample.Count < rows.Count, sample);
    }

    private static async Task<string> ReadTextAsync(Stream file, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        try
        {
            var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            return text.TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            throw AppException.Unprocessable("INVALID_ENCODING", "Tệp phải là CSV mã hóa UTF-8.");
        }
    }

    private static List<Row> Parse(string text)
    {
        // The parser accepts a quote left open until the end of the file and would silently swallow rows.
        if (text.Count(c => c == '"') % 2 != 0) throw Malformed();

        using var csv = new CsvReader(new StringReader(text), new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = ",",
            HasHeaderRecord = true,
            BadDataFound = _ => throw Malformed(),
            MissingFieldFound = null,
        });
        if (!csv.Read() || !csv.ReadHeader()) throw AppException.Unprocessable("EMPTY_FILE", "Tệp không có dữ liệu.");
        var header = csv.HeaderRecord!.Select(h => h.Trim().ToLowerInvariant()).ToList();
        var missing = Columns.Where(c => !header.Contains(c)).ToList();
        if (missing.Count > 0) throw AppException.Unprocessable("MISSING_COLUMNS", $"Thiếu cột bắt buộc: {string.Join(", ", missing)}. Hãy tải tệp mẫu.");
        var repeated = Columns.Where(c => header.Count(h => h == c) > 1).ToList();
        if (repeated.Count > 0) throw AppException.Unprocessable("DUPLICATE_COLUMNS", $"Cột bị lặp: {string.Join(", ", repeated)}.");
        var index = Columns.Select(c => header.IndexOf(c)).ToArray();

        var rows = new List<Row>();
        while (csv.Read())
        {
            if (Enumerable.Range(0, csv.Parser.Count).All(i => string.IsNullOrWhiteSpace(csv.GetField(i)))) continue;
            if (rows.Count == MaxRows) throw AppException.Unprocessable("TOO_MANY_ROWS", $"Tệp vượt quá {MaxRows:N0} dòng dữ liệu.");
            var values = index.Select(i => csv.GetField(i)?.Trim() ?? "").ToArray();
            rows.Add(new Row(csv.Parser.RawRow, values[0], values[1], values[2], values[3]));
        }
        return rows.Count > 0 ? rows : throw AppException.Unprocessable("EMPTY_FILE", "Tệp không có dòng dữ liệu nào.");
    }

    private static AppException Malformed() => AppException.Unprocessable("MALFORMED_CSV", "Tệp CSV bị hỏng hoặc sai dấu ngoặc kép.");

    private async Task MarkStoredDuplicatesAsync(List<Row> rows, CancellationToken ct)
    {
        var codes = rows.Select(r => r.Event!.AttendanceCode).ToArray();
        var ids = rows.Select(r => r.Event!.DeviceId).ToArray();
        var times = rows.Select(r => r.Event!.EventTime).ToArray();
        var stored = await db.Database.SqlQuery<long>($"""
            SELECT input.position AS "Value"
            FROM unnest({codes}, {ids}, {times}) WITH ORDINALITY AS input(code, device_id, event_time, position)
            JOIN attendance_records r ON r.device_id = input.device_id AND r.attendance_code = input.code AND r.event_time = input.event_time
            """).ToListAsync(ct);
        foreach (var position in stored) rows[(int)position - 1].MarkDuplicate("Đã có trong hệ thống.");
    }

    private sealed class Row(int number, string code, string date, string time, string deviceNumber)
    {
        private Device? _device;
        private string? _message;

        public int RowNumber => number;
        public ImportRowStatus Status { get; private set; }
        public PreviewEvent? Event { get; private set; }

        public int? ParsedDeviceNumber { get; } =
            int.TryParse(deviceNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

        public void Validate(IReadOnlyDictionary<int, Device> devices)
        {
            var errors = new List<string>();
            if (code.Length == 0) errors.Add("Thiếu mã chấm công");
            else if (code.Length > 50) errors.Add("Mã chấm công quá 50 ký tự");
            else if (code.Any(char.IsControl)) errors.Add("Mã chấm công có ký tự không hợp lệ");

            var dateValid = DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                && VietnamTime.IsSupported(day);
            if (!dateValid) errors.Add("Ngày không hợp lệ (YYYY-MM-DD)");
            var timeValid = TimeOnly.TryParseExact(time, "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock);
            if (!timeValid) errors.Add("Giờ không hợp lệ (HH:mm:ss)");

            if (ParsedDeviceNumber is null) errors.Add("Số máy không hợp lệ");
            else if (!devices.TryGetValue(ParsedDeviceNumber.Value, out _device)) errors.Add($"Không có thiết bị số {ParsedDeviceNumber}");

            if (errors.Count > 0)
            {
                Status = ImportRowStatus.Error;
                _message = string.Join("; ", errors) + ".";
                return;
            }
            Event = new PreviewEvent(code, _device!.Id, VietnamTime.ToUtc(day, clock));
        }

        public void MarkDuplicate(string message)
        {
            Status = ImportRowStatus.Duplicate;
            _message = message;
        }

        public ImportPreviewItemDto ToDto() => new(number, code, _device?.Id, deviceNumber, _device?.DeviceName, _device?.IpAddress.ToString(),
            _device?.Port, _device?.SerialNumber, Event?.EventTime,
            Event is null ? null : VietnamTime.DateOf(Event.EventTime), Event is null ? null : VietnamTime.TimeOf(Event.EventTime),
            Status, _message);
    }
}
