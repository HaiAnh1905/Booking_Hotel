using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BookingHotel.Concurrency;

/// <summary>
/// RM-042 (Q3: A): Abstraction tầng Domain cho backend khóa độc quyền theo danh sách tài nguyên đã sắp xếp.
/// Triển khai mặc định dùng SQL Server sp_getapplock (xuyên tiến trình) tại BookingHotel.EntityFrameworkCore
/// và tự động fallback sang SemaphoreSlim có timeout cho môi trường test SQLite in-memory.
/// </summary>
public interface IInventoryLockBackend
{
    Task<IDisposable> AcquireExclusiveLocksAsync(
        IReadOnlyList<string> orderedResourceKeys,
        TimeSpan timeout,
        CancellationToken cancellationToken = default);
}
