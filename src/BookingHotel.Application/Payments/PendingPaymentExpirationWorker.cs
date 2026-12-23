using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Concurrency;
using BookingHotel.Hotels;
using BookingHotel.Notifications;
using BookingHotel.Promotions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace BookingHotel.Payments;

public class PendingPaymentExpirationWorker : BackgroundService
{
    private const int DefaultExpirationMinutes = 15;
    private const int DefaultCheckIntervalMinutes = 1;

    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PendingPaymentExpirationWorker> _logger;

    public PendingPaymentExpirationWorker(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<PendingPaymentExpirationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var expirationMinutes = Math.Max(1, _configuration.GetValue<int>("VnPay:PendingPaymentExpirationMinutes", DefaultExpirationMinutes));
        var intervalMinutes = Math.Max(1, _configuration.GetValue<int>("VnPay:ExpirationCheckIntervalMinutes", DefaultCheckIntervalMinutes));

        _logger.LogInformation(
            "PendingPaymentExpirationWorker started. ExpirationMinutes={ExpirationMinutes}, IntervalMinutes={IntervalMinutes}.",
            expirationMinutes,
            intervalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CancelExpiredPendingPaymentsAsync(expirationMinutes, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred executing PendingPaymentExpirationWorker.");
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

    public async Task<int> CancelExpiredPendingPaymentsAsync(
        int expirationMinutes = DefaultExpirationMinutes,
        CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        var bookingRepo = scope.ServiceProvider.GetRequiredService<IRepository<Booking, Guid>>();
        var paymentRepo = scope.ServiceProvider.GetRequiredService<IRepository<PaymentTransaction, Guid>>();
        var roomAssignmentRepo = scope.ServiceProvider.GetRequiredService<IRepository<RoomAssignment, Guid>>();
        var paymentDomainService = scope.ServiceProvider.GetRequiredService<BookingPaymentDomainService>();
        var lockProvider = scope.ServiceProvider.GetRequiredService<IStayInventoryLockProvider>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var hotelRepo = scope.ServiceProvider.GetService<IRepository<Hotel, Guid>>();
        var promotionRepo = scope.ServiceProvider.GetService<IRepository<Promotion, Guid>>();
        var platformPromotionRepo = scope.ServiceProvider.GetService<IRepository<PlatformPromotion, Guid>>();
        var currentTenant = scope.ServiceProvider.GetService<ICurrentTenant>();
        var notificationPublisher = scope.ServiceProvider.GetService<ICustomerNotificationPublisher>();

        var cutoff = clock.Now.AddMinutes(-Math.Max(1, expirationMinutes));
        List<Guid> candidateBookingIds;

        using (dataFilter.Disable<IMultiTenant>())
        using (var queryUow = uowManager.Begin(requiresNew: true))
        {
            var expiredList = await bookingRepo.GetListAsync(
                b => b.BookingStatus == BookingStatus.PendingPayment && b.CreationTime <= cutoff,
                cancellationToken: cancellationToken);

            candidateBookingIds = expiredList.Select(b => b.Id).ToList();
            await queryUow.CompleteAsync(cancellationToken);
        }

        if (candidateBookingIds.Count == 0)
        {
            return 0;
        }

        var cancelledCount = 0;
        var cancelReason = $"Auto-cancelled: payment not completed within {expirationMinutes} minutes.";

        foreach (var bookingId in candidateBookingIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var bookingLock = await lockProvider.AcquireBookingLockAsync(bookingId, cancellationToken);
                using (dataFilter.Disable<IMultiTenant>())
                using (var uow = uowManager.Begin(requiresNew: true))
                {
                    var booking = await bookingRepo.FindAsync(bookingId, cancellationToken: cancellationToken);
                    if (booking == null ||
                        booking.BookingStatus != BookingStatus.PendingPayment ||
                        booking.CreationTime > cutoff)
                    {
                        await uow.CompleteAsync(cancellationToken);
                        continue;
                    }

                    var transactions = await paymentRepo.GetListAsync(
                        t => t.BookingId == booking.Id,
                        cancellationToken: cancellationToken);

                    if (transactions.Any(t => t.Status == PaymentTransactionStatus.Succeeded))
                    {
                        await uow.CompleteAsync(cancellationToken);
                        continue;
                    }

                    var pendingTxs = transactions
                        .Where(t => t.Status == PaymentTransactionStatus.Pending)
                        .ToList();

                    if (pendingTxs.Count > 0)
                    {
                        paymentDomainService.CancelPendingTransactionsForBooking(pendingTxs, cancelReason);
                        foreach (var tx in pendingTxs)
                        {
                            await paymentRepo.UpdateAsync(tx, cancellationToken: cancellationToken);
                        }
                    }

                    var activeAssignments = await roomAssignmentRepo.GetListAsync(
                        a => a.BookingId == booking.Id && a.IsActive,
                        cancellationToken: cancellationToken);

                    foreach (var assignment in activeAssignments)
                    {
                        assignment.IsActive = false;
                        await roomAssignmentRepo.UpdateAsync(assignment, cancellationToken: cancellationToken);
                    }

                    var previousStatus = booking.BookingStatus;
                    booking.BookingStatus = BookingStatus.Cancelled;
                    booking.RoomAssignmentStatus = RoomAssignmentStatus.Unassigned;
                    booking.CancellationReason = cancelReason;
                    await bookingRepo.UpdateAsync(booking, cancellationToken: cancellationToken);

                    // Q2 (RM-039): Hoàn 1 lượt dùng khuyến mãi Khách sạn khi đơn quá hạn thanh toán
                    if (previousStatus != BookingStatus.Cancelled &&
                        previousStatus != BookingStatus.Rejected &&
                        booking.PromotionId.HasValue &&
                        promotionRepo != null)
                    {
                        var usedPromo = await promotionRepo.FindAsync(booking.PromotionId.Value, cancellationToken: cancellationToken);
                        if (usedPromo != null)
                        {
                            usedPromo.DecrementUsedCount(1);
                            await promotionRepo.UpdateAsync(usedPromo, cancellationToken: cancellationToken);
                        }
                    }

                    // RM-041 (F1): Hoàn 1 lượt dùng Ưu đãi Nền tảng (Host DB) khi đơn quá hạn thanh toán
                    if (previousStatus != BookingStatus.Cancelled &&
                        previousStatus != BookingStatus.Rejected &&
                        booking.PlatformPromotionId.HasValue &&
                        platformPromotionRepo != null)
                    {
                        using (currentTenant?.Change(null))
                        {
                            var usedPlatformPromo = await platformPromotionRepo.FindAsync(booking.PlatformPromotionId.Value, cancellationToken: cancellationToken);
                            if (usedPlatformPromo != null)
                            {
                                usedPlatformPromo.DecrementUsedCount(1);
                                await platformPromotionRepo.UpdateAsync(usedPlatformPromo, cancellationToken: cancellationToken);
                            }
                        }
                    }

                    await uow.CompleteAsync(cancellationToken);
                    cancelledCount++;

                    if (notificationPublisher != null && booking.GuestId.HasValue)
                    {
                        var hotelName = hotelRepo != null
                            ? (await hotelRepo.FindAsync(booking.HotelId, cancellationToken: cancellationToken))?.Name ?? "Booking Hotel"
                            : "Booking Hotel";
                        await notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
                        {
                            CustomerUserId = booking.GuestId,
                            EventType = CustomerNotificationEventType.BookingCancelledPaymentExpired,
                            BookingId = booking.Id,
                            BookingCode = booking.BookingCode,
                            HotelTenantId = booking.TenantId,
                            HotelId = booking.HotelId,
                            DeduplicationKey = CustomerNotificationDomainService.BuildBookingStatusDedupKey(
                                CustomerNotificationEventType.BookingCancelledPaymentExpired, booking.Id),
                            Parameters = new Dictionary<string, string>
                            {
                                ["bookingCode"] = booking.BookingCode,
                                ["hotelName"] = hotelName
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to auto-cancel expired PendingPayment booking {BookingId}.", bookingId);
            }
        }

        if (cancelledCount > 0)
        {
            _logger.LogWarning(
                "PendingPaymentExpirationWorker auto-cancelled {Count} expired PendingPayment booking(s) older than {Minutes} minutes.",
                cancelledCount,
                expirationMinutes);
        }

        return cancelledCount;
    }
}
