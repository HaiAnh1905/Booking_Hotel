using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookingHotel.Concurrency;
using BookingHotel.Realtime;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace BookingHotel.Bookings;

/// <summary>
/// RM-042: Background Worker định kỳ quét &amp; chuyển các phiên giữ phòng tạm thời quá hạn (Soft Hold 10 phút)
/// sang trạng thái Expired và phát tín hiệu SignalR cập nhật tồn kho cho cả nhân sự &amp; khách hàng.
/// </summary>
public class RoomInventoryHoldExpirationWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RoomInventoryHoldExpirationWorker> _logger;

    public RoomInventoryHoldExpirationWorker(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<RoomInventoryHoldExpirationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalSeconds = Math.Clamp(
            _configuration.GetValue<int?>("RoomHold:ExpirationCheckIntervalSeconds")
                ?? RoomInventoryHoldConsts.DefaultCleanupIntervalSeconds,
            10,
            300);

        _logger.LogInformation(
            "[RM-042] RoomInventoryHoldExpirationWorker started. IntervalSeconds={IntervalSeconds}.",
            intervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ExpireOverdueHoldsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[RM-042] Error occurred in RoomInventoryHoldExpirationWorker.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public async Task<int> ExpireOverdueHoldsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var holdRepository = scope.ServiceProvider.GetRequiredService<IRepository<RoomInventoryHold, Guid>>();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        var lockProvider = scope.ServiceProvider.GetRequiredService<IStayInventoryLockProvider>();
        var realtimePublisher = scope.ServiceProvider.GetService<IRealtimeEventPublisher>();

        var utcNow = DateTime.UtcNow;
        List<(Guid HoldId, Guid HotelId, Guid? TenantId, Guid RoomTypeId, int RoomsCount)> candidates;

        using (var readUow = uowManager.Begin(requiresNew: true))
        using (dataFilter.Disable<IMultiTenant>())
        {
            var overdue = await holdRepository.GetListAsync(
                h => h.Status == RoomInventoryHoldStatus.Active && h.ExpiresAtUtc <= utcNow,
                cancellationToken: cancellationToken);

            candidates = overdue
                .Select(h => (h.Id, h.HotelId, h.TenantId, h.RoomTypeId, h.RoomsCount))
                .ToList();

            await readUow.CompleteAsync(cancellationToken);
        }

        if (candidates.Count == 0)
        {
            return 0;
        }

        var expiredCount = 0;
        var realtimeToNotify = new List<(Guid HotelId, Guid? TenantId, Guid RoomTypeId, int RoomsCount)>();

        foreach (var group in candidates.GroupBy(c => (c.HotelId, c.RoomTypeId)))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using (await lockProvider.AcquireRoomTypeLockAsync(group.Key.HotelId, group.Key.RoomTypeId, cancellationToken))
                {
                    using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
                    using (dataFilter.Disable<IMultiTenant>())
                    {
                        var holdIds = group.Select(x => x.HoldId).ToList();
                        var holds = await holdRepository.GetListAsync(
                            h => holdIds.Contains(h.Id),
                            cancellationToken: cancellationToken);

                        var nowCheck = DateTime.UtcNow;
                        foreach (var hold in holds)
                        {
                            if (hold.Status != RoomInventoryHoldStatus.Active || hold.ExpiresAtUtc > nowCheck)
                            {
                                continue;
                            }

                            hold.MarkExpired(nowCheck);
                            await holdRepository.UpdateAsync(hold, autoSave: true, cancellationToken: cancellationToken);
                            expiredCount++;
                            realtimeToNotify.Add((hold.HotelId, hold.TenantId, hold.RoomTypeId, hold.RoomsCount));
                        }
                    }

                    await uow.CompleteAsync(cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "[RM-042] Failed to expire overdue holds for Hotel={HotelId}, RoomType={RoomTypeId}.",
                    group.Key.HotelId,
                    group.Key.RoomTypeId);
            }
        }

        if (realtimePublisher != null && realtimeToNotify.Count > 0)
        {
            foreach (var item in realtimeToNotify.GroupBy(x => (x.HotelId, x.TenantId, x.RoomTypeId)))
            {
                try
                {
                    var groups = new List<string>
                    {
                        RealtimeGroupNames.Hotel(item.Key.HotelId),
                        RealtimeGroupNames.PublicHotel(item.Key.HotelId)
                    };
                    if (item.Key.TenantId.HasValue)
                    {
                        groups.Add(RealtimeGroupNames.Tenant(item.Key.TenantId.Value));
                    }

                    await realtimePublisher.PublishAsync(
                        groups,
                        new RealtimeEventMessage
                        {
                            EventType = RealtimeEventType.RoomInventoryHoldChanged,
                            Module = RealtimeModules.Rooms,
                            TenantId = item.Key.TenantId,
                            HotelId = item.Key.HotelId,
                            EntityId = item.Key.RoomTypeId,
                            Action = "HoldExpired",
                            OccurredAtUtc = DateTime.UtcNow,
                            Metadata = new Dictionary<string, string>
                            {
                                ["roomTypeId"] = item.Key.RoomTypeId.ToString("D"),
                                ["roomsCount"] = item.Sum(x => x.RoomsCount).ToString()
                            }
                        });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[RM-042] Failed to broadcast HoldExpired for Hotel={HotelId}.", item.Key.HotelId);
                }
            }
        }

        if (expiredCount > 0)
        {
            _logger.LogInformation("[RM-042] Expired {Count} overdue RoomInventoryHold(s).", expiredCount);
        }

        return expiredCount;
    }
}
