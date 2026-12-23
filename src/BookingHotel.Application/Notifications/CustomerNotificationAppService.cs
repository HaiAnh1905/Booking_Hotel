using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Localization;
using BookingHotel.Notifications.Dtos;
using BookingHotel.Payments;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Authorization;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;

namespace BookingHotel.Notifications;

[RemoteService(IsEnabled = false)]
[Authorize]
public class CustomerNotificationAppService : ApplicationService, ICustomerNotificationAppService
{
    private readonly IRepository<CustomerNotification, Guid> _notificationRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly CustomerNotificationDomainService _domainService;
    private readonly ICustomerNotificationPublisher _publisher;
    private readonly IDataFilter _dataFilter;
    private readonly IStringLocalizer<BookingHotelResource> _localizer;
    private readonly int _pendingPaymentExpirationMinutes;

    public CustomerNotificationAppService(
        IRepository<CustomerNotification, Guid> notificationRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<Room, Guid> roomRepository,
        CustomerNotificationDomainService domainService,
        ICustomerNotificationPublisher publisher,
        IDataFilter dataFilter,
        IStringLocalizer<BookingHotelResource> localizer,
        IOptions<VnPayOptions>? vnPayOptions = null)
    {
        _notificationRepository = notificationRepository;
        _bookingRepository = bookingRepository;
        _hotelRepository = hotelRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _roomRepository = roomRepository;
        _domainService = domainService;
        _publisher = publisher;
        _dataFilter = dataFilter;
        _localizer = localizer;
        _pendingPaymentExpirationMinutes = Math.Max(1, vnPayOptions?.Value?.PendingPaymentExpirationMinutes ?? 15);
    }

    public async Task<CustomerNotificationListResultDto> GetListAsync(GetCustomerNotificationsInput input)
    {
        var userId = CurrentUser.GetId();

        if (input.EvaluateReminders)
        {
            await EvaluateAndPublishRemindersAsync(userId);
        }

        var queryable = await _notificationRepository.GetQueryableAsync();
        var userBaseQuery = queryable.Where(x => x.CustomerUserId == userId);

        var unreadCount = await AsyncExecuter.CountAsync(userBaseQuery.Where(x => !x.IsRead));

        var filtered = userBaseQuery;
        if (input.Category.HasValue)
        {
            filtered = filtered.Where(x => x.Category == input.Category.Value);
        }

        if (input.IsRead.HasValue)
        {
            filtered = filtered.Where(x => x.IsRead == input.IsRead.Value);
        }

        var totalCount = await AsyncExecuter.LongCountAsync(filtered);
        var items = await AsyncExecuter.ToListAsync(
            filtered
                .OrderByDescending(x => x.CreationTime)
                .Skip(Math.Max(0, input.SkipCount))
                .Take(Math.Clamp(input.MaxResultCount, 1, 50)));

        return new CustomerNotificationListResultDto
        {
            TotalCount = totalCount,
            UnreadCount = unreadCount,
            Items = items.Select(MapToDto).ToList()
        };
    }

    public async Task<CustomerNotificationUnreadCountDto> GetUnreadCountAsync()
    {
        var userId = CurrentUser.GetId();
        await EvaluateAndPublishRemindersAsync(userId);

        var queryable = await _notificationRepository.GetQueryableAsync();
        var unreadCount = await AsyncExecuter.CountAsync(
            queryable.Where(x => x.CustomerUserId == userId && !x.IsRead));

        return new CustomerNotificationUnreadCountDto
        {
            UnreadCount = unreadCount
        };
    }

    public async Task<MarkNotificationReadResultDto> MarkAsReadAsync(Guid id)
    {
        var userId = CurrentUser.GetId();
        var notification = await _notificationRepository.FindAsync(id);
        if (notification == null)
        {
            throw new EntityNotFoundException(typeof(CustomerNotification), id);
        }

        // BR-001: Strict anti-IDOR ownership check
        if (notification.CustomerUserId != userId)
        {
            throw new AbpAuthorizationException("You do not have permission to access this notification.");
        }

        if (notification.MarkAsRead(Clock.Now))
        {
            await _notificationRepository.UpdateAsync(notification, autoSave: true);
        }

        var queryable = await _notificationRepository.GetQueryableAsync();
        var unreadCount = await AsyncExecuter.CountAsync(
            queryable.Where(x => x.CustomerUserId == userId && !x.IsRead));

        return new MarkNotificationReadResultDto
        {
            Id = notification.Id,
            IsRead = notification.IsRead,
            ReadAt = notification.ReadAt,
            UnreadCount = unreadCount
        };
    }

    public async Task<MarkAllNotificationsReadResultDto> MarkAllAsReadAsync(MarkAllCustomerNotificationsReadInput? input = null)
    {
        var userId = CurrentUser.GetId();
        var queryable = await _notificationRepository.GetQueryableAsync();

        var unreadQuery = queryable.Where(x => x.CustomerUserId == userId && !x.IsRead);
        if (input?.Category.HasValue == true)
        {
            var cat = input.Category.Value;
            unreadQuery = unreadQuery.Where(x => x.Category == cat);
        }

        var unreadItems = await AsyncExecuter.ToListAsync(unreadQuery);
        var now = Clock.Now;
        var markedCount = 0;

        foreach (var item in unreadItems)
        {
            if (item.MarkAsRead(now))
            {
                markedCount++;
            }
        }

        if (markedCount > 0)
        {
            await _notificationRepository.UpdateManyAsync(unreadItems, autoSave: true);
        }

        var remainingUnread = await AsyncExecuter.CountAsync(
            queryable.Where(x => x.CustomerUserId == userId && !x.IsRead));

        return new MarkAllNotificationsReadResultDto
        {
            MarkedCount = markedCount,
            UnreadCount = remainingUnread
        };
    }

    private CustomerNotificationDto MapToDto(CustomerNotification entity)
    {
        var titleTemplate = _localizer[entity.TitleKey].Value;
        var messageTemplate = _localizer[entity.MessageKey].Value;

        return new CustomerNotificationDto
        {
            Id = entity.Id,
            BookingId = entity.BookingId,
            BookingCode = entity.BookingCode,
            Category = entity.Category,
            EventType = entity.EventType,
            Severity = entity.Severity,
            Title = CustomerNotificationDomainService.FormatTemplate(titleTemplate, entity.ParametersJson),
            Message = CustomerNotificationDomainService.FormatTemplate(messageTemplate, entity.ParametersJson),
            IsRead = entity.IsRead,
            ReadAt = entity.ReadAt,
            CreationTime = entity.CreationTime
        };
    }

    private async Task EvaluateAndPublishRemindersAsync(Guid userId)
    {
        try
        {
            List<CustomerNotificationReminderBookingSnapshot> snapshots;
            using (_dataFilter.Disable<IMultiTenant>())
            {
                var bookingQueryable = await _bookingRepository.GetQueryableAsync();
                var activeBookings = await AsyncExecuter.ToListAsync(
                    bookingQueryable.Where(b =>
                        b.GuestId == userId &&
                        (b.BookingStatus == BookingStatus.PendingPayment ||
                         b.BookingStatus == BookingStatus.Confirmed ||
                         b.BookingStatus == BookingStatus.CheckedIn)));

                if (activeBookings.Count == 0)
                {
                    return;
                }

                var hotelIds = activeBookings.Select(b => b.HotelId).Distinct().ToList();
                var hotelQueryable = await _hotelRepository.GetQueryableAsync();
                var hotels = (await AsyncExecuter.ToListAsync(
                    hotelQueryable.Where(h => hotelIds.Contains(h.Id))))
                    .ToDictionary(h => h.Id);

                var checkedInBookingIds = activeBookings
                    .Where(b => b.BookingStatus == BookingStatus.CheckedIn)
                    .Select(b => b.Id)
                    .ToList();

                var roomNumbersByBooking = new Dictionary<Guid, string>();
                if (checkedInBookingIds.Count > 0)
                {
                    var assignQueryable = await _roomAssignmentRepository.GetQueryableAsync();
                    var assignments = await AsyncExecuter.ToListAsync(
                        assignQueryable.Where(a => checkedInBookingIds.Contains(a.BookingId) && a.IsActive));

                    var roomIds = assignments.Select(a => a.RoomId).Distinct().ToList();
                    if (roomIds.Count > 0)
                    {
                        var roomQueryable = await _roomRepository.GetQueryableAsync();
                        var roomDict = (await AsyncExecuter.ToListAsync(
                            roomQueryable.Where(r => roomIds.Contains(r.Id))))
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

                snapshots = new List<CustomerNotificationReminderBookingSnapshot>(activeBookings.Count);
                foreach (var b in activeBookings)
                {
                    if (!hotels.TryGetValue(b.HotelId, out var hotel))
                    {
                        continue;
                    }

                    roomNumbersByBooking.TryGetValue(b.Id, out var roomNums);
                    snapshots.Add(new CustomerNotificationReminderBookingSnapshot(
                        BookingId: b.Id,
                        BookingCode: b.BookingCode,
                        CustomerUserId: userId,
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
                            ? b.CreationTime.AddMinutes(_pendingPaymentExpirationMinutes)
                            : null,
                        ExpectedPaymentAmount: b.ExpectedPaymentAmount,
                        ApprovedLateCheckOutTime: b.IsLateCheckOut ? b.ApprovedLateCheckOutTime : null,
                        RoomNumbers: roomNums));
                }
            }

            var reminders = _domainService.EvaluateReminders(snapshots, Clock.Now.ToUniversalTime());
            foreach (var reminder in reminders)
            {
                await _publisher.PublishSafeAsync(reminder);
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Reminder evaluation failed for customer {UserId}.", userId);
        }
    }
}
