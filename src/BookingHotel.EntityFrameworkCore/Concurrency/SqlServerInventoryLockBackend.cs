using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Concurrency;

/// <summary>
/// RM-042 (Q3: A &amp; F3): Khóa độc quyền mức SQL Server dùng sp_getapplock (@LockOwner='Session')
/// trên một SqlConnection chuyên biệt, giải chuỗi kết nối qua IConnectionStringResolver dưới Host (CurrentTenant=null)
/// để Host (Customer) và Tenant (Frontdesk/Manager) luôn dùng chung một lock namespace xuyên nhiều tiến trình.
/// Tự động fallback sang SemaphoreSlim có timeout khi chạy test trên SQLite in-memory.
/// </summary>
public class SqlServerInventoryLockBackend : IInventoryLockBackend, ISingletonDependency
{
    private const int MaxAppLockResourceLength = 255;

    private readonly IConnectionStringResolver _connectionStringResolver;
    private readonly ICurrentTenant _currentTenant;
    private readonly ILogger<SqlServerInventoryLockBackend> _logger;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _inProcessLocks = new(StringComparer.Ordinal);

    public SqlServerInventoryLockBackend(
        IConnectionStringResolver connectionStringResolver,
        ICurrentTenant currentTenant,
        ILogger<SqlServerInventoryLockBackend> logger)
    {
        _connectionStringResolver = connectionStringResolver;
        _currentTenant = currentTenant;
        _logger = logger;
    }

    public async Task<IDisposable> AcquireExclusiveLocksAsync(
        IReadOnlyList<string> orderedResourceKeys,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (orderedResourceKeys == null || orderedResourceKeys.Count == 0)
        {
            return NoOpDisposable.Instance;
        }

        string? connectionString;
        using (_currentTenant.Change(null))
        {
            connectionString = await _connectionStringResolver.ResolveAsync("Default");
        }

        if (!IsSqlServerConnectionString(connectionString))
        {
            return await AcquireInProcessFallbackAsync(orderedResourceKeys, timeout, cancellationToken);
        }

        var connection = new SqlConnection(connectionString);
        var acquiredResources = new List<string>(orderedResourceKeys.Count);
        var timeoutMs = Math.Max(1000, (int)Math.Ceiling(timeout.TotalMilliseconds));

        try
        {
            await connection.OpenAsync(cancellationToken);

            foreach (var rawKey in orderedResourceKeys)
            {
                var resource = NormalizeResourceName(rawKey);
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "sp_getapplock";
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = Math.Max(15, (timeoutMs / 1000) + 10);

                cmd.Parameters.Add(new SqlParameter("@Resource", SqlDbType.NVarChar, MaxAppLockResourceLength)
                {
                    Value = resource
                });
                cmd.Parameters.Add(new SqlParameter("@LockMode", SqlDbType.VarChar, 32)
                {
                    Value = "Exclusive"
                });
                cmd.Parameters.Add(new SqlParameter("@LockOwner", SqlDbType.VarChar, 32)
                {
                    Value = "Session"
                });
                cmd.Parameters.Add(new SqlParameter("@LockTimeout", SqlDbType.Int)
                {
                    Value = timeoutMs
                });
                var returnParam = new SqlParameter("@Result", SqlDbType.Int)
                {
                    Direction = ParameterDirection.ReturnValue
                };
                cmd.Parameters.Add(returnParam);

                await cmd.ExecuteNonQueryAsync(cancellationToken);

                var resultCode = returnParam.Value is int code ? code : -999;
                if (resultCode >= 0)
                {
                    acquiredResources.Add(resource);
                    continue;
                }

                if (resultCode == -1)
                {
                    _logger.LogWarning(
                        "[RM-042] SQL Server sp_getapplock timed out after {TimeoutMs}ms for resource {Resource}.",
                        timeoutMs,
                        resource);
                    throw new BusinessException("BookingHotel:InventoryLockTimeout");
                }

                _logger.LogError(
                    "[RM-042] SQL Server sp_getapplock failed with code {Code} for resource {Resource}.",
                    resultCode,
                    resource);
                throw new BusinessException("BookingHotel:InventoryLockFailed");
            }

            return new SqlAppLockHandle(connection, acquiredResources, _logger);
        }
        catch
        {
            ReleaseSqlLocksBestEffort(connection, acquiredResources, _logger);
            connection.Dispose();
            throw;
        }
    }

    private async Task<IDisposable> AcquireInProcessFallbackAsync(
        IReadOnlyList<string> orderedResourceKeys,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var acquired = new List<SemaphoreSlim>(orderedResourceKeys.Count);
        try
        {
            foreach (var key in orderedResourceKeys)
            {
                var sem = _inProcessLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
                var entered = await sem.WaitAsync(timeout, cancellationToken);
                if (!entered)
                {
                    throw new BusinessException("BookingHotel:InventoryLockTimeout");
                }

                acquired.Add(sem);
            }

            return new InProcessLockHandle(acquired);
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

    private static bool IsSqlServerConnectionString(string? cs)
    {
        if (string.IsNullOrWhiteSpace(cs))
        {
            return false;
        }

        var lower = cs.ToLowerInvariant();
        if (lower.Contains(":memory:") ||
            lower.Contains("mode=memory") ||
            lower.Contains("filename=") ||
            lower.Contains(".sqlite") ||
            lower.Contains(".db;"))
        {
            return false;
        }

        return lower.Contains("server=") ||
               lower.Contains("initial catalog=") ||
               lower.Contains("database=") ||
               lower.Contains("trusted_connection=") ||
               lower.Contains("integrated security=");
    }

    private static string NormalizeResourceName(string rawKey)
    {
        var prefixed = $"bh:inv:{rawKey}";
        return prefixed.Length <= MaxAppLockResourceLength
            ? prefixed
            : prefixed[..MaxAppLockResourceLength];
    }

    private static void ReleaseSqlLocksBestEffort(
        SqlConnection connection,
        List<string> resources,
        ILogger logger)
    {
        if (connection.State != ConnectionState.Open || resources.Count == 0)
        {
            return;
        }

        for (var i = resources.Count - 1; i >= 0; i--)
        {
            try
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "sp_releaseapplock";
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = 5;
                cmd.Parameters.Add(new SqlParameter("@Resource", SqlDbType.NVarChar, MaxAppLockResourceLength)
                {
                    Value = resources[i]
                });
                cmd.Parameters.Add(new SqlParameter("@LockOwner", SqlDbType.VarChar, 32)
                {
                    Value = "Session"
                });
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "[RM-042] Best-effort sp_releaseapplock failed for {Resource}; closing connection will release it.", resources[i]);
            }
        }
    }

    private sealed class NoOpDisposable : IDisposable
    {
        public static readonly NoOpDisposable Instance = new();
        public void Dispose() { }
    }

    private sealed class SqlAppLockHandle : IDisposable
    {
        private SqlConnection? _connection;
        private readonly List<string> _resources;
        private readonly ILogger _logger;

        public SqlAppLockHandle(SqlConnection connection, List<string> resources, ILogger logger)
        {
            _connection = connection;
            _resources = resources;
            _logger = logger;
        }

        public void Dispose()
        {
            var conn = Interlocked.Exchange(ref _connection, null);
            if (conn == null)
            {
                return;
            }

            try
            {
                ReleaseSqlLocksBestEffort(conn, _resources, _logger);
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    private sealed class InProcessLockHandle : IDisposable
    {
        private List<SemaphoreSlim>? _semaphores;

        public InProcessLockHandle(List<SemaphoreSlim> semaphores)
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
