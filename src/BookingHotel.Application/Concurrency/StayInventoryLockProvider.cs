using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace BookingHotel.Concurrency;

public interface IStayInventoryLockProvider
{
    Task<IDisposable> AcquireRoomTypeLockAsync(Guid hotelId, Guid roomTypeId, CancellationToken cancellationToken = default);
    Task<IDisposable> AcquireBookingLockAsync(Guid bookingId, CancellationToken cancellationToken = default);
    Task<IDisposable> AcquireRoomTypeAndBookingLockAsync(Guid hotelId, Guid roomTypeId, Guid bookingId, CancellationToken cancellationToken = default);
}

public class StayInventoryLockProvider : IStayInventoryLockProvider, ISingletonDependency
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _roomTypeLocks = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _bookingLocks = new();

    public async Task<IDisposable> AcquireRoomTypeLockAsync(Guid hotelId, Guid roomTypeId, CancellationToken cancellationToken = default)
    {
        var sem = _roomTypeLocks.GetOrAdd($"{hotelId:N}:{roomTypeId:N}", _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(cancellationToken);
        return new Releaser(sem);
    }

    public async Task<IDisposable> AcquireBookingLockAsync(Guid bookingId, CancellationToken cancellationToken = default)
    {
        var sem = _bookingLocks.GetOrAdd(bookingId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(cancellationToken);
        return new Releaser(sem);
    }

    public async Task<IDisposable> AcquireRoomTypeAndBookingLockAsync(
        Guid hotelId,
        Guid roomTypeId,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        // Always acquire in deterministic order: RoomType -> Booking to prevent deadlocks
        var roomTypeLock = await AcquireRoomTypeLockAsync(hotelId, roomTypeId, cancellationToken);
        try
        {
            var bookingLock = await AcquireBookingLockAsync(bookingId, cancellationToken);
            return new CompositeReleaser(bookingLock, roomTypeLock);
        }
        catch
        {
            roomTypeLock.Dispose();
            throw;
        }
    }

    private sealed class Releaser : IDisposable
    {
        private SemaphoreSlim? _semaphore;

        public Releaser(SemaphoreSlim semaphore)
        {
            _semaphore = semaphore;
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _semaphore, null)?.Release();
        }
    }

    private sealed class CompositeReleaser : IDisposable
    {
        private readonly IDisposable _inner;
        private readonly IDisposable _outer;
        private int _disposed;

        public CompositeReleaser(IDisposable inner, IDisposable outer)
        {
            _inner = inner;
            _outer = outer;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                try
                {
                    _inner.Dispose();
                }
                finally
                {
                    _outer.Dispose();
                }
            }
        }
    }
}
