using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Payments;
using BookingHotel.Rooms;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace BookingHotel.Notifications;

/// <summary>
/// Background proactive reminder scanner (RM-023, FR-005, BR-006):
/// Runs every 5 minutes to evaluate active bookings across all tenants using each hotel's local timezone
/// and enqueues idempotent reminder emails (#401, #402, #403) even when customers are offline.
/// </summary>
public class CustomerEmailReminderWorker : BackgroundService
{
    private const int DefaultIntervalMinutes = 5;
    private const int CheckInReminderRecentCreationGuardHours = 2;

    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CustomerEmailReminderWorker> _logger;

    public CustomerEmailReminderWorker(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<CustomerEmailReminderWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = Math.Max(1, _configuration.GetValue<int>("CustomerEmail:ReminderIntervalMinutes", DefaultIntervalMinutes));

        _logger.LogInformation(
            "CustomerEmailReminderWorker started. IntervalMinutes={IntervalMinutes}.",
            intervalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            if (_configuration.GetValue<bool>("CustomerEmail:Enabled", true))
            {
                try
                {
                    await EvaluateAndEnqueueRemindersAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred executing CustomerEmailReminderWorker.");
                }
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

    public async Task<int> EvaluateAndEnqueueRemindersAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        var bookingRepo = scope.ServiceProvider.GetRequiredService<IRepository<Booking, Guid>>();
        var hotelRepo = scope.ServiceProvider.GetRequiredService<IRepository<Hotel, Guid>>();
        var assignRepo = scope.ServiceProvider.GetRequiredService<IRepository<RoomAssignment, Guid>>();
        var roomRepo = scope.ServiceProvider.GetRequiredService<IRepository<Room, Guid>>();
        var notificationDomainService = scope.ServiceProvider.GetRequiredService<CustomerNotificationDomainService>();
        var emailService = scope.ServiceProvider.GetRequiredService<ICustomerEmailNotificationService>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var vnPayOptions = scope.ServiceProvider.GetService<IOptions<VnPayOptions>>()?.Value;
        var expirationMinutes = Math.Max(1, vnPayOptions?.PendingPaymentExpirationMinutes ?? 15);

        var nowUtc = clock.Now.ToUniversalTime();
        var snapshots = new List<CustomerNotificationReminderBookingSnapshot>();
        var bookingMeta = new Dictionary<Guid, (string? Email, DateTime CreationTimeUtc)>();

        using (dataFilter.Disable<IMultiTenant>())
        using (var queryUow = uowManager.Begin(requiresNew: true))
        {
            var activeBookings = await bookingRepo.GetListAsync(
                b => (b.BookingStatus == BookingStatus.PendingPayment ||
                      b.BookingStatus == BookingStatus.Confirmed ||
                      b.BookingStatus == BookingStatus.CheckedIn) &&
                     (b.GuestId != null || !string.IsNullOrEmpty(b.GuestEmail)),
                cancellationToken: cancellationToken);

            if (activeBookings.Count == 0)
            {
                await queryUow.CompleteAsync(cancellationToken);
                return 0;
            }

            var hotelIds = activeBookings.Select(b => b.HotelId).Distinct().ToList();
            var hotels = (await hotelRepo.GetListAsync(h => hotelIds.Contains(h.Id), cancellationToken: cancellationToken))
                .ToDictionary(h => h.Id);

            var checkedInIds = activeBookings
                .Where(b => b.BookingStatus == BookingStatus.CheckedIn)
                .Select(b => b.Id)
                .ToList();

            var roomNumbersByBooking = new Dictionary<Guid, string>();
            if (checkedInIds.Count > 0)
            {
                var assignments = await assignRepo.GetListAsync(
                    a => checkedInIds.Contains(a.BookingId) && a.IsActive,
                    cancellationToken: cancellationToken);

                var roomIds = assignments.Select(a => a.RoomId).Distinct().ToList();
                if (roomIds.Count > 0)
                {
                    var roomDict = (await roomRepo.GetListAsync(r => roomIds.Contains(r.Id), cancellationToken: cancellationToken))
                        .ToDictionary(r => r.Id, r => r.RoomNumber);

                    foreach (var grp in assignments.GroupBy(a => a.BookingId))
                    {
                        var nums = grp
                            .Select(a => roomDict.TryGetValue(a.RoomId, out var num) ? num : null)
                            .Where(n => !string.IsNullOrWhiteSpace(n))
                            .Distinct()
                            .OrderBy(n => n);
                        roomNumbersByBooking[grp.Key] = string.Join(", ", nums);
                    }
                }
            }

            foreach (var b in activeBookings)
            {
                if (!hotels.TryGetValue(b.HotelId, out var hotel))
                {
                    continue;
                }

                // Use GuestId if present, else Booking.Id as synthetic non-empty identifier for EvaluateReminders
                var effectiveUserId = b.GuestId ?? b.Id;
                roomNumbersByBooking.TryGetValue(b.Id, out var roomNums);
                bookingMeta[b.Id] = (b.GuestEmail, b.CreationTime.ToUniversalTime());

                snapshots.Add(new CustomerNotificationReminderBookingSnapshot(
                    BookingId: b.Id,
                    BookingCode: b.BookingCode,
                    CustomerUserId: effectiveUserId,
                    HotelTenantId: b.TenantId,
                    HotelId: b.HotelId,
                    HotelName: hotel.Name,
                    HotelTimeZoneId: hotel.TimeZoneId,
                    StandardCheckInTime: hotel.StandardCheckInTime,
                    StandardCheckOutTime: hotel.StandardCheckOutTime,
                    BookingStatus: b.BookingStatus,
                    CheckInDate: b.CheckInDate,
                    CheckOutDate: b.CheckOutDate,
                    PaymentExpiresAtUtc: b.BookingStatus == BookingStatus.PendingPayment
                        ? b.CreationTime.AddMinutes(expirationMinutes)
                        : null,
                    ExpectedPaymentAmount: b.ExpectedPaymentAmount,
                    ApprovedLateCheckOutTime: b.IsLateCheckOut ? b.ApprovedLateCheckOutTime : null,
                    RoomNumbers: roomNums));
            }

            await queryUow.CompleteAsync(cancellationToken);
        }

        var reminders = notificationDomainService.EvaluateReminders(snapshots, nowUtc);
        var enqueuedCount = 0;

        foreach (var reminder in reminders)
        {
            if (reminder.BookingId.HasValue && bookingMeta.TryGetValue(reminder.BookingId.Value, out var meta))
            {
                // EC-02: Avoid sending a check-in reminder right after the guest just received their booking confirmation
                if (reminder.EventType == CustomerNotificationEventType.ReminderUpcomingCheckIn &&
                    (nowUtc - meta.CreationTimeUtc) < TimeSpan.FromHours(CheckInReminderRecentCreationGuardHours))
                {
                    continue;
                }

                // Clear synthetic CustomerUserId if this was a walk-in booking without an account
                if (reminder.CustomerUserId == reminder.BookingId)
                {
                    reminder.CustomerUserId = null;
                }

                reminder.RecipientEmail = meta.Email;
            }

            await emailService.EnqueueEventSafeAsync(reminder, reminder.RecipientEmail, "vi");
            enqueuedCount++;
        }

        return enqueuedCount;
    }
}
