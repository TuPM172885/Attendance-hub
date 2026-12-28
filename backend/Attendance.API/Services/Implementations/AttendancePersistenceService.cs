using Attendance.API.Data;
using Attendance.API.DTOs.Common;
using Attendance.API.Entities;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Attendance.API.Services.Interfaces;
using Attendance.API.Services.Previews;
using Microsoft.EntityFrameworkCore;

namespace Attendance.API.Services.Implementations;

public class AttendancePersistenceService(AppDbContext db, PreviewStore previews, ICurrentUser user, TimeProvider clock)
    : IAttendancePersistenceService
{
    public async Task<BatchResultDto> CommitAsync(Guid previewId, SyncType type, CancellationToken ct)
    {
        if (await FindCommittedAsync(previewId, type, ct) is { } committed) return committed;

        var batch = previews.Find(previewId);
        if (batch is null)
        {
            // A concurrent request may have committed and dropped the preview since the first lookup.
            return await FindCommittedAsync(previewId, type, ct)
                ?? throw new AppException(410, "PREVIEW_EXPIRED", "Bản xem trước đã hết hạn", "Bản xem trước không còn hiệu lực. Vui lòng xem trước lại.");
        }
        if (batch.Type != type) throw TypeMismatch();
        if (batch.Events.Count == 0)
            throw AppException.Unprocessable("NO_VALID_ROWS", "Không có dòng hợp lệ mới để ghi nhận.");

        var result = await SaveAsync(batch, ct)
            ?? await FindCommittedAsync(previewId, type, ct)
            ?? throw new InvalidOperationException("Operation id conflicted but no committed history was found.");
        previews.Remove(previewId);
        return result;
    }

    /// <summary>Returns null when another request already committed the same operation id.</summary>
    private async Task<BatchResultDto?> SaveAsync(PreviewBatch batch, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Lock devices first, in id order: they cannot change or vanish until this batch is saved.
        var wanted = batch.Events.Select(e => e.DeviceId).Distinct().Order().ToArray();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM devices WHERE id = ANY({wanted}) ORDER BY id FOR SHARE", ct);
        var devices = await db.Devices.AsNoTracking().Where(d => wanted.Contains(d.Id)).ToDictionaryAsync(d => d.Id, ct);
        var events = batch.Events.Where(e => devices.ContainsKey(e.DeviceId)).ToList();
        var deviceIds = events.Select(e => e.DeviceId).Distinct().ToList();
        var singleDevice = deviceIds.Count == 1 ? devices[deviceIds[0]] : null;

        var startedAt = clock.GetUtcNow().UtcDateTime;
        var source = singleDevice?.DeviceName ?? (batch.Type == SyncType.Import ? "Import CSV" : "Đồng bộ thủ công");
        // Reserves the operation id. A concurrent submit waits here for the first transaction, then gets no row.
        var reserved = await db.Database.SqlQuery<long>($"""
            INSERT INTO sync_histories (device_id, source_name, status, message, total_records, success_records, failed_records,
                skipped_records, started_at, completed_at, sync_type, executed_by, is_simulated, operation_id)
            VALUES ({singleDevice?.Id}, {source}, {(short)SyncStatus.Success}, '', 0, 0, 0, 0,
                {startedAt}, {startedAt}, {(short)batch.Type}, {user.Email}, {batch.IsSimulated}, {batch.Id})
            ON CONFLICT (operation_id) DO NOTHING
            RETURNING id AS "Value"
            """).ToListAsync(ct);
        if (reserved.Count == 0) return null;
        var historyId = reserved[0];

        // Checked after the reservation, so a repeated submit still gets the saved result instead of this error.
        if (batch.Device is { } snapshot) EnsureUnchanged(snapshot, devices.GetValueOrDefault(snapshot.DeviceId));

        var codes = events.Select(e => e.AttendanceCode).ToArray();
        var ids = events.Select(e => e.DeviceId).ToArray();
        var times = events.Select(e => e.EventTime).ToArray();
        // Equal punches in one batch are numbered, so each is kept and a repeated sync still finds all of them stored.
        // Ordered so that two overlapping batches take index locks in the same sequence and cannot deadlock.
        var inserted = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO attendance_records (attendance_code, device_id, event_time, import_status, imported_by, imported_at,
                sync_history_id, source, created_at, occurrence)
            SELECT code, device_id, event_time, {(short)ImportStatus.Imported}, {user.Email}, {startedAt},
                {historyId}, {(short)batch.Type}, {startedAt},
                row_number() OVER (PARTITION BY device_id, code, event_time)
            FROM unnest({codes}, {ids}, {times}) AS row(code, device_id, event_time)
            ORDER BY device_id, code, event_time
            ON CONFLICT (device_id, attendance_code, event_time, occurrence) DO NOTHING
            """, ct);

        var failed = batch.FailedCount + (batch.Events.Count - events.Count);
        var skipped = batch.SkippedCount + (events.Count - inserted);
        var history = await db.SyncHistories.SingleAsync(h => h.Id == historyId, ct);
        history.SuccessRecords = inserted;
        history.FailedRecords = failed;
        history.SkippedRecords = skipped;
        history.TotalRecords = inserted + failed + skipped;
        history.Status = Classify(inserted, failed, skipped);
        history.Message = $"Thành công: {inserted} · Lỗi: {failed} · Bỏ qua: {skipped}";
        history.CompletedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ToResult(history);
    }

    public static SyncStatus Classify(int success, int failed, int skipped) =>
        failed == 0 ? SyncStatus.Success : success + skipped == 0 ? SyncStatus.Failed : SyncStatus.Partial;

    private static void EnsureUnchanged(DeviceSnapshot snapshot, Device? device)
    {
        if (device is null || device.Status != DeviceStatus.Active || !device.IpAddress.Equals(snapshot.IpAddress) ||
            device.Port != snapshot.Port || device.DeviceTypeId != snapshot.DeviceTypeId)
            throw AppException.Conflict("PREVIEW_STALE", "Thiết bị đã thay đổi",
                "Thiết bị đã thay đổi hoặc ngừng áp dụng sau khi xem trước. Vui lòng kết nối lại.");
    }

    private async Task<BatchResultDto?> FindCommittedAsync(Guid operationId, SyncType type, CancellationToken ct)
    {
        var history = await db.SyncHistories.AsNoTracking().SingleOrDefaultAsync(h => h.OperationId == operationId, ct);
        if (history is null) return null;
        return history.SyncType == type ? ToResult(history) : throw TypeMismatch();
    }

    private static AppException TypeMismatch() => AppException.Conflict("PREVIEW_TYPE_MISMATCH", "Sai loại bản xem trước",
        "Bản xem trước này thuộc chức năng khác.");

    private static BatchResultDto ToResult(SyncHistory h) => new(h.Id, h.Status, h.TotalRecords, h.SuccessRecords,
        h.FailedRecords, h.SkippedRecords, h.IsSimulated, h.Message);
}
