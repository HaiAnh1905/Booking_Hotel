using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookingHotel.Hotels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace BookingHotel.Bookings;

/// <summary>
/// Periodic background worker that automatically transitions overdue Confirmed bookings
/// to No-Show past each hotel's configured No-Show Cut-off time (in hotel local timezone),
/// releasing rooms immediately and notifying guests.
/// </summary>
public class AutoNoShowWorker : BackgroundService
{
    private const int DefaultCheckIntervalMinutes = 5;

    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AutoNoShowWorker> _logger;

    public AutoNoShowWorker(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<AutoNoShowWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = Math.Max(1, _configuration.GetValue<int>("NoShow:CheckIntervalMinutes", DefaultCheckIntervalMinutes));

        _logger.LogInformation(
            "AutoNoShowWorker started. CheckIntervalMinutes={IntervalMinutes}.",
            intervalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOverdueBookingsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred executing AutoNoShowWorker.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(intervalMinutes), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public async Task<int> ProcessOverdueBookingsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        var hotelRepo = scope.ServiceProvider.GetRequiredService<IRepository<Hotel, Guid>>();
        var bookingRepo = scope.ServiceProvider.GetRequiredService<IRepository<Booking, Guid>>();
        var noShowDomainService = scope.ServiceProvider.GetRequiredService<NoShowDomainService>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        var candidates = new List<(Guid BookingId, Guid HotelId, Guid? TenantId)>();

        using (dataFilter.Disable<IMultiTenant>())
        using (var queryUow = uowManager.Begin(requiresNew: true))
        {
            var hotels = await hotelRepo.GetListAsync(
                h => h.Status == HotelStatus.Operating && h.AutoNoShowEnabled,
                cancellationToken: cancellationToken);

            if (hotels.Count > 0)
            {
                var hotelMap = hotels.ToDictionary(h => h.Id);
                var hotelIds = hotelMap.Keys.ToList();
                var utcCutoffUpperBound = clock.Now.ToUniversalTime().Date.AddDays(2);

                var confirmedBookings = await bookingRepo.GetListAsync(
                    b => hotelIds.Contains(b.HotelId) &&
                         b.BookingStatus == BookingStatus.Confirmed &&
                         b.ActualCheckInTime == null &&
                         b.CheckInDate <= utcCutoffUpperBound,
                    cancellationToken: cancellationToken);

                foreach (var booking in confirmedBookings)
                {
                    if (!hotelMap.TryGetValue(booking.HotelId, out var hotel))
                    {
                        continue;
                    }

                    var hotelNow = HotelTimeZoneHelper.GetHotelNow(clock.Now, hotel.TimeZoneId);
                    if (noShowDomainService.IsPastAutoNoShowCutoff(booking, hotel, hotelNow))
                    {
                        candidates.Add((booking.Id, booking.HotelId, booking.TenantId));
                    }
                }
            }

            await queryUow.CompleteAsync(cancellationToken);
        }

        if (candidates.Count == 0)
        {
            return 0;
        }

        var processedCount = 0;
        var currentTenant = scope.ServiceProvider.GetRequiredService<ICurrentTenant>();
        var processingService = scope.ServiceProvider.GetRequiredService<NoShowProcessingService>();

        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using (currentTenant.Change(candidate.TenantId))
                using (var itemUow = uowManager.Begin(requiresNew: true, isTransactional: true))
                {
                    await processingService.ExecuteNoShowAsync(
                        candidate.BookingId,
                        candidate.HotelId,
                        reason: "Auto No-Show after hotel cut-off time.",
                        isAutoNoShow: true,
                        actorUserId: Guid.Empty,
                        actorUserName: "System",
                        enforceStandardCheckInTimeGuard: false);

                    await itemUow.CompleteAsync(cancellationToken);
                    processedCount++;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "AutoNoShowWorker skipped or failed for BookingId={BookingId} in HotelId={HotelId}.",
                    candidate.BookingId,
                    candidate.HotelId);
            }
        }

        if (processedCount > 0)
        {
            _logger.LogInformation("AutoNoShowWorker automatically processed {Count} overdue booking(s) as No-Show.", processedCount);
        }

        return processedCount;
    }
}
