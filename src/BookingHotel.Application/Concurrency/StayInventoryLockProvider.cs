using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using Microsoft.Extensions.Configuration;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace BookingHotel.Concurrency;

public interface IStayInventoryLockProvider
{
    Task<IDisposable> AcquireRoomTypeLockAsync(Guid hotelId, Guid roomTypeId, CancellationToken cancellationToken = default);
    Task<IDisposable> AcquireBookingLockAsync(Guid bookingId, CancellationToken cancellationToken = default);
    Task<IDisposable> AcquireRoomTypeAndBookingLockAsync(Guid hotelId, Guid roomTypeId, Guid bookingId, CancellationToken cancellationToken = default);
    Task<IDisposable> AcquirePhysicalRoomsLockAsync(Guid hotelId, IEnumerable<Guid> roomIds, CancellationToken cancellationToken = default);
    Task<IDisposable> AcquireRoomTypeAndPhysicalRoomsLockAsync(Guid hotelId, Guid roomTypeId, IEnumerable<Guid> roomIds, CancellationToken cancellationToken = default);
    Task<IDisposable> AcquireRoomTypePhysicalRoomsAndBookingLockAsync(Guid hotelId, Guid roomTypeId, IEnumerable<Guid> roomIds, Guid bookingId, CancellationToken cancellationToken = default);
}

public class StayInventoryLockProvider : IStayInventoryLockProvider, ISingletonDependency
{
    private readonly IInventoryLockBackend? _lockBackend;
    private readonly TimeSpan _lockTimeout;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _fallbackLocks = new(StringComparer.Ordinal);

    public StayInventoryLockProvider(
        IInventoryLockBackend? lockBackend = null,
        IConfiguration? configuration = null)
    {
        _lockBackend = lockBackend;
        var configuredSeconds = configuration?.GetValue<int?>("RoomHold:LockTimeoutSeconds")
            ?? RoomInventoryHoldConsts.DefaultLockTimeoutSeconds;
        _lockTimeout = TimeSpan.FromSeconds(Math.Clamp(configuredSeconds, 2, 60));
    }

    public Task<IDisposable> AcquireRoomTypeLockAsync(
        Guid hotelId,
        Guid roomTypeId,
        CancellationToken cancellationToken = default)
    {
        return AcquireOrderedKeysAsync(
            new[] { FormatRoomTypeKey(hotelId, roomTypeId) },
            cancellationToken);
    }

    public Task<IDisposable> AcquireBookingLockAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        return AcquireOrderedKeysAsync(
            new[] { FormatBookingKey(bookingId) },
            cancellationToken);
    }

    public Task<IDisposable> AcquireRoomTypeAndBookingLockAsync(
        Guid hotelId,
        Guid roomTypeId,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        return AcquireOrderedKeysAsync(
            new[]
            {
                FormatRoomTypeKey(hotelId, roomTypeId),
                FormatBookingKey(bookingId)
            },
            cancellationToken);
    }

    public Task<IDisposable> AcquirePhysicalRoomsLockAsync(
        Guid hotelId,
        IEnumerable<Guid> roomIds,
        CancellationToken cancellationToken = default)
    {
        var keys = BuildPhysicalRoomKeys(hotelId, roomIds);
        return AcquireOrderedKeysAsync(keys, cancellationToken);
    }

    public Task<IDisposable> AcquireRoomTypeAndPhysicalRoomsLockAsync(
        Guid hotelId,
        Guid roomTypeId,
        IEnumerable<Guid> roomIds,
        CancellationToken cancellationToken = default)
    {
        var keys = new List<string> { FormatRoomTypeKey(hotelId, roomTypeId) };
        keys.AddRange(BuildPhysicalRoomKeys(hotelId, roomIds));
        return AcquireOrderedKeysAsync(keys, cancellationToken);
    }

    public Task<IDisposable> AcquireRoomTypePhysicalRoomsAndBookingLockAsync(
        Guid hotelId,
        Guid roomTypeId,
        IEnumerable<Guid> roomIds,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        var keys = new List<string> { FormatRoomTypeKey(hotelId, roomTypeId) };
        keys.AddRange(BuildPhysicalRoomKeys(hotelId, roomIds));
        if (bookingId != Guid.Empty)
        {
            keys.Add(FormatBookingKey(bookingId));
        }

        return AcquireOrderedKeysAsync(keys, cancellationToken);
    }

    private async Task<IDisposable> AcquireOrderedKeysAsync(
        IEnumerable<string> rawKeys,
        CancellationToken cancellationToken)
    {
        // Thứ tự lấy khóa tất định: 1:rt -> 2:rm (tăng dần) -> 3:bk (chống deadlock 100%)
        var orderedKeys = rawKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();

        if (orderedKeys.Count == 0)
        {
            return NoOpReleaser.Instance;
        }

        if (_lockBackend != null)
        {
            return await _lockBackend.AcquireExclusiveLocksAsync(orderedKeys, _lockTimeout, cancellationToken);
        }

        var acquired = new List<SemaphoreSlim>(orderedKeys.Count);
        try
        {
            foreach (var key in orderedKeys)
            {
                var sem = _fallbackLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
                var entered = await sem.WaitAsync(_lockTimeout, cancellationToken);
                if (!entered)
                {
                    throw new BusinessException("BookingHotel:InventoryLockTimeout");
                }

                acquired.Add(sem);
            }

            return new MultiSemaphoreReleaser(acquired);
        }
        catch
        {
            for (var i = acquired.Count - 1; i >= 0; i--)
            {
                acquired[i].Release();
            }

            throw;
        }
    }

    private static IEnumerable<string> BuildPhysicalRoomKeys(Guid hotelId, IEnumerable<Guid>? roomIds)
    {
        if (roomIds == null)
        {
            return Array.Empty<string>();
        }

        return roomIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Select(id => FormatPhysicalRoomKey(hotelId, id));
    }

    private static string FormatRoomTypeKey(Guid hotelId, Guid roomTypeId) => $"1:rt:{hotelId:N}:{roomTypeId:N}";
    private static string FormatPhysicalRoomKey(Guid hotelId, Guid roomId) => $"2:rm:{hotelId:N}:{roomId:N}";
    private static string FormatBookingKey(Guid bookingId) => $"3:bk:{bookingId:N}";

    private sealed class NoOpReleaser : IDisposable
    {
        public static readonly NoOpReleaser Instance = new();
        public void Dispose() { }
    }

    private sealed class MultiSemaphoreReleaser : IDisposable
    {
        private List<SemaphoreSlim>? _semaphores;

        public MultiSemaphoreReleaser(List<SemaphoreSlim> semaphores)
        {
            _semaphores = semaphores;
        }

        public void Dispose()
        {
            var list = Interlocked.Exchange(ref _semaphores, null);
            if (list == null)
            {
                return;
            }

            for (var i = list.Count - 1; i >= 0; i--)
            {
                list[i].Release();
            }
        }
    }
}
