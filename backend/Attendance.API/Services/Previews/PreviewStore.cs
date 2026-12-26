using System.Net;
using Attendance.API.Enums;
using Attendance.API.Exceptions;
using Microsoft.Extensions.Caching.Memory;

namespace Attendance.API.Services.Previews;

public record PreviewEvent(string AttendanceCode, long DeviceId, DateTime EventTime);

/// <summary>What the device looked like when a manual preview was taken; a commit requires it unchanged.</summary>
public record DeviceSnapshot(long DeviceId, IPAddress IpAddress, int Port, long DeviceTypeId);

/// <summary>Immutable batch the server validated. Commits read only this, never rows or counts sent by the client.</summary>
public record PreviewBatch(
    Guid Id, SyncType Type, DateTime ExpiresAt, IReadOnlyList<PreviewEvent> Events,
    int FailedCount, int SkippedCount, DeviceSnapshot? Device);

/// <summary>Single-instance memory store. Previews are lost on restart and simply have to be taken again.</summary>
public sealed class PreviewStore(TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    // The unit is one row. Each entry costs at least 100, which also caps the number of previews at 2,000.
    private const int Capacity = 200_000;
    private const int MinimumEntrySize = 100;

    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = Capacity });

    public PreviewBatch Add(SyncType type, IReadOnlyList<PreviewEvent> events, int failed, int skipped, DeviceSnapshot? device)
    {
        var batch = new PreviewBatch(Guid.NewGuid(), type, clock.GetUtcNow().UtcDateTime + Lifetime, events, failed, skipped, device);
        _cache.Set(batch.Id, batch, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = Lifetime,
            Size = Math.Max(MinimumEntrySize, events.Count),
        });
        // A full cache drops the new entry silently, so check rather than hand out a dead token.
        return _cache.TryGetValue(batch.Id, out _)
            ? batch
            : throw new AppException(503, "PREVIEW_CAPACITY", "Hệ thống đang bận", "Có quá nhiều bản xem trước. Vui lòng thử lại sau ít phút.");
    }

    public PreviewBatch? Find(Guid id) =>
        _cache.TryGetValue(id, out PreviewBatch? batch) && batch!.ExpiresAt > clock.GetUtcNow().UtcDateTime ? batch : null;

    public void Remove(Guid id) => _cache.Remove(id);

    public void Dispose() => _cache.Dispose();
}
