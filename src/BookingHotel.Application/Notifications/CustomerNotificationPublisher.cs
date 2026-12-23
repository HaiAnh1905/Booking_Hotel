using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Hotels;
using BookingHotel.Realtime;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace BookingHotel.Notifications;

/// <summary>
/// Non-blocking, deduplicated publisher for customer notifications.
/// Runs inside a RequiresNew unit of work and swallows any persistence error
/// so core booking, payment, and frontdesk transactions are never disrupted (BR-006).
/// </summary>
public class CustomerNotificationPublisher : ICustomerNotificationPublisher, ITransientDependency
{
    private readonly IRepository<CustomerNotification, Guid> _notificationRepository;
    private readonly CustomerNotificationDomainService _domainService;
    private readonly ICustomerEmailNotificationService? _emailNotificationService;
    private readonly IStaffNotificationPublisher? _staffNotificationPublisher;
    private readonly IRepository<Hotel, Guid>? _hotelRepository;
    private readonly IDataFilter? _dataFilter;
    private readonly IRealtimeEventPublisher? _realtimePublisher;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILogger<CustomerNotificationPublisher> _logger;

    public CustomerNotificationPublisher(
        IRepository<CustomerNotification, Guid> notificationRepository,
        CustomerNotificationDomainService domainService,
        IUnitOfWorkManager unitOfWorkManager,
        ILogger<CustomerNotificationPublisher> logger,
        ICustomerEmailNotificationService? emailNotificationService = null,
        IStaffNotificationPublisher? staffNotificationPublisher = null,
        IRepository<Hotel, Guid>? hotelRepository = null,
        IDataFilter? dataFilter = null,
        IRealtimeEventPublisher? realtimePublisher = null)
    {
        _notificationRepository = notificationRepository;
        _domainService = domainService;
        _emailNotificationService = emailNotificationService;
        _staffNotificationPublisher = staffNotificationPublisher;
        _hotelRepository = hotelRepository;
        _dataFilter = dataFilter;
        _realtimePublisher = realtimePublisher;
        _unitOfWorkManager = unitOfWorkManager;
        _logger = logger;
    }

    public async Task PublishSafeAsync(CustomerNotificationPublishRequest request)
    {
        if (request == null)
        {
            return;
        }

        // 1. In-App Notification (only for bookings linked to a CustomerUserId, BR-007 RM-022)
        if (request.CustomerUserId.HasValue && request.CustomerUserId.Value != Guid.Empty)
        {
            try
            {
                using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);

                if (!string.IsNullOrWhiteSpace(request.DeduplicationKey))
                {
                    var dedupKey = request.DeduplicationKey.Trim();
                    var userId = request.CustomerUserId.Value;
                    var exists = await _notificationRepository.AnyAsync(x =>
                        x.CustomerUserId == userId && x.DeduplicationKey == dedupKey);
                    if (exists)
                    {
                        goto EnqueueEmail;
                    }
                }

                var entity = _domainService.CreateNotification(request);
                await _notificationRepository.InsertAsync(entity, autoSave: true);
                await uow.CompleteAsync();

                if (_realtimePublisher != null)
                {
                    await _realtimePublisher.PublishToUserAsync(
                        request.CustomerUserId.Value,
                        new RealtimeEventMessage
                        {
                            EventType = RealtimeEventType.CustomerNotificationCreated,
                            Module = RealtimeModules.Notifications,
                            HotelId = request.HotelId,
                            EntityId = entity.Id,
                            Action = request.EventType.ToString()
                        });
                }
            }
            catch (Exception ex)
            {
                // BR-006: Never block or roll back core business transactions on notification failure.
                _logger.LogWarning(
                    ex,
                    "Failed to publish customer notification {EventType} for user {CustomerUserId} (booking {BookingId}).",
                    request.EventType,
                    request.CustomerUserId,
                    request.BookingId);
            }
        }

    EnqueueEmail:
        // 2. Transactional Email Outbox (RM-023: supports both authenticated customers and walk-in guests with valid email)
        if (_emailNotificationService != null)
        {
            await _emailNotificationService.EnqueueEventSafeAsync(request, request.RecipientEmail);
        }

        // 3. Bridge key customer/booking lifecycle events to Frontdesk & Hotel Manager staff notifications (RM-028)
        if (_staffNotificationPublisher != null && request.HotelId.HasValue)
        {
            await BridgeToStaffNotificationsAsync(request);
        }

        // 4. Emit operational realtime event for Bookings / StayOperations / Dashboard (RM-029)
        if (_realtimePublisher != null)
        {
            await EmitOperationalRealtimeEventAsync(request);
        }
    }

    private async Task EmitOperationalRealtimeEventAsync(CustomerNotificationPublishRequest request)
    {
        var (rtEventType, rtModule) = request.EventType switch
        {
            CustomerNotificationEventType.BookingConfirmedCreated
                or CustomerNotificationEventType.BookingPendingPaymentCreated
                or CustomerNotificationEventType.BookingConfirmedByHotel
                => (RealtimeEventType.BookingCreated, RealtimeModules.Bookings),

            CustomerNotificationEventType.BookingCancelledByCustomer
                or CustomerNotificationEventType.BookingCancelledByHotel
                or CustomerNotificationEventType.BookingCancelledPaymentExpired
                => (RealtimeEventType.BookingCancelled, RealtimeModules.Bookings),

            CustomerNotificationEventType.BookingMarkedNoShow
                => (RealtimeEventType.BookingStatusChanged, RealtimeModules.Bookings),

            CustomerNotificationEventType.OnlinePaymentSucceeded
                or CustomerNotificationEventType.OnlinePaymentFailed
                or CustomerNotificationEventType.FrontdeskPaymentSettled
                or CustomerNotificationEventType.RefundPendingRecorded
                or CustomerNotificationEventType.RefundCompleted
                => (RealtimeEventType.BookingPaymentUpdated, RealtimeModules.Bookings),

            CustomerNotificationEventType.CheckedInStandard
                or CustomerNotificationEventType.CheckedInEarly
                => (RealtimeEventType.BookingCheckedIn, RealtimeModules.StayOperations),

            CustomerNotificationEventType.CheckedOutCompleted
                => (RealtimeEventType.BookingCheckedOut, RealtimeModules.StayOperations),

            CustomerNotificationEventType.StayExtended
                => (RealtimeEventType.BookingStayExtended, RealtimeModules.StayOperations),

            CustomerNotificationEventType.RoomAddedSameBooking
                or CustomerNotificationEventType.RoomAddedLinkedBooking
                => (RealtimeEventType.BookingRoomAdded, RealtimeModules.StayOperations),

            CustomerNotificationEventType.RoomReassigned
                => (RealtimeEventType.BookingRoomChanged, RealtimeModules.StayOperations),

            CustomerNotificationEventType.LateCheckOutApproved
                or CustomerNotificationEventType.LateCheckOutCancelled
                => (RealtimeEventType.LateCheckoutUpdated, RealtimeModules.StayOperations),

            _ => (RealtimeEventType.BookingStatusChanged, RealtimeModules.Bookings)
        };

        Guid? tenantId = request.HotelTenantId;
        if (!tenantId.HasValue && request.HotelId.HasValue && _hotelRepository != null)
        {
            try
            {
                using (_dataFilter?.Disable<IMultiTenant>())
                {
                    var hotel = await _hotelRepository.FindAsync(request.HotelId.Value);
                    tenantId = hotel?.TenantId;
                }
            }
            catch
            {
                // Non-blocking
            }
        }

        var groups = new List<string>();
        if (request.HotelId.HasValue && request.HotelId.Value != Guid.Empty)
        {
            groups.Add(RealtimeGroupNames.Hotel(request.HotelId.Value));
        }
        if (tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            groups.Add(RealtimeGroupNames.Tenant(tenantId.Value));
        }
        if (request.CustomerUserId.HasValue && request.CustomerUserId.Value != Guid.Empty)
        {
            groups.Add(RealtimeGroupNames.User(request.CustomerUserId.Value));
        }

        if (groups.Count > 0)
        {
            await _realtimePublisher!.PublishAsync(
                groups,
                new RealtimeEventMessage
                {
                    EventType = rtEventType,
                    Module = rtModule,
                    TenantId = tenantId,
                    HotelId = request.HotelId,
                    EntityId = request.BookingId,
                    Action = request.EventType.ToString()
                });
        }
    }

    private async Task BridgeToStaffNotificationsAsync(CustomerNotificationPublishRequest request)
    {
        var bookingCode = request.BookingCode ?? "—";
        var hotelId = request.HotelId!.Value;
        var tenantId = request.HotelTenantId;
        if (!tenantId.HasValue && _hotelRepository != null)
        {
            try
            {
                using (_dataFilter?.Disable<IMultiTenant>())
                {
                    var hotel = await _hotelRepository.FindAsync(hotelId);
                    tenantId = hotel?.TenantId;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not resolve HotelTenantId for HotelId={HotelId}.", hotelId);
            }
        }
        var frontdeskUrl = request.BookingId.HasValue
            ? $"/frontdesk/reservations?bookingId={request.BookingId.Value}"
            : "/frontdesk/reservations";
        var baseDedup = !string.IsNullOrWhiteSpace(request.DeduplicationKey)
            ? request.DeduplicationKey.Trim()
            : $"{request.EventType}:{request.BookingId}";

        string GetParam(string key, string fallback = "—")
        {
            if (request.Parameters != null && request.Parameters.TryGetValue(key, out var val) && val != null)
            {
                var str = val.ToString();
                if (!string.IsNullOrWhiteSpace(str)) return str;
            }
            return fallback;
        }

        switch (request.EventType)
        {
            case CustomerNotificationEventType.BookingConfirmedCreated:
            case CustomerNotificationEventType.BookingPendingPaymentCreated:
            case CustomerNotificationEventType.BookingConfirmedByHotel:
                var createdParams = new Dictionary<string, string?>
                {
                    ["bookingCode"] = bookingCode,
                    ["guestName"] = GetParam("guestName", "Khách hàng"),
                    ["roomsCount"] = GetParam("roomsCount", "1"),
                    ["checkIn"] = GetParam("checkInDate"),
                    ["checkOut"] = GetParam("checkOutDate"),
                    ["hotelName"] = GetParam("hotelName")
                };
                await _staffNotificationPublisher!.PublishAsync(new StaffNotificationPublishRequest
                {
                    TargetRole = StaffNotificationTargetRole.Receptionist,
                    TenantId = tenantId,
                    HotelId = hotelId,
                    Category = StaffNotificationCategory.Booking,
                    EventType = StaffNotificationEventType.NewBookingReceived,
                    Severity = StaffNotificationSeverity.Info,
                    Parameters = createdParams,
                    ActionUrl = frontdeskUrl,
                    RelatedEntityId = request.BookingId,
                    DeduplicationKey = $"staff-rcp:{baseDedup}"
                });
                await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
                {
                    TargetRole = StaffNotificationTargetRole.HotelManager,
                    TenantId = tenantId,
                    HotelId = hotelId,
                    Category = StaffNotificationCategory.Booking,
                    EventType = StaffNotificationEventType.ManagerBookingActivity,
                    Severity = StaffNotificationSeverity.Info,
                    Parameters = new Dictionary<string, string?>
                    {
                        ["bookingCode"] = bookingCode,
                        ["guestName"] = GetParam("guestName", "Khách hàng"),
                        ["action"] = "New booking / Đơn mới",
                        ["detail"] = $"{GetParam("checkInDate")} → {GetParam("checkOutDate")}"
                    },
                    ActionUrl = "/manager/bookings",
                    RelatedEntityId = request.BookingId,
                    DeduplicationKey = $"staff-mgr:{baseDedup}"
                });
                break;

            case CustomerNotificationEventType.OnlinePaymentSucceeded:
                await _staffNotificationPublisher!.PublishAsync(new StaffNotificationPublishRequest
                {
                    TargetRole = StaffNotificationTargetRole.Receptionist,
                    TenantId = tenantId,
                    HotelId = hotelId,
                    Category = StaffNotificationCategory.Payment,
                    EventType = StaffNotificationEventType.BookingOnlinePaid,
                    Severity = StaffNotificationSeverity.Info,
                    Parameters = new Dictionary<string, string?>
                    {
                        ["bookingCode"] = bookingCode,
                        ["guestName"] = GetParam("guestName", "Khách hàng"),
                        ["amount"] = GetParam("amount", "0")
                    },
                    ActionUrl = frontdeskUrl,
                    RelatedEntityId = request.BookingId,
                    DeduplicationKey = $"staff-rcp:{baseDedup}"
                });
                break;

            case CustomerNotificationEventType.BookingCancelledByCustomer:
            case CustomerNotificationEventType.BookingMarkedNoShow:
                var statusText = request.EventType == CustomerNotificationEventType.BookingMarkedNoShow ? "No-Show" : "Cancelled";
                var cancelParams = new Dictionary<string, string?>
                {
                    ["bookingCode"] = bookingCode,
                    ["guestName"] = GetParam("guestName", "Khách hàng"),
                    ["status"] = statusText,
                    ["reason"] = GetParam("reason", statusText)
                };
                await _staffNotificationPublisher!.PublishAsync(new StaffNotificationPublishRequest
                {
                    TargetRole = StaffNotificationTargetRole.Receptionist,
                    TenantId = tenantId,
                    HotelId = hotelId,
                    Category = StaffNotificationCategory.Booking,
                    EventType = StaffNotificationEventType.BookingCancelledOrNoShow,
                    Severity = StaffNotificationSeverity.Warning,
                    Parameters = cancelParams,
                    ActionUrl = frontdeskUrl,
                    RelatedEntityId = request.BookingId,
                    DeduplicationKey = $"staff-rcp:{baseDedup}"
                });
                await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
                {
                    TargetRole = StaffNotificationTargetRole.HotelManager,
                    TenantId = tenantId,
                    HotelId = hotelId,
                    Category = StaffNotificationCategory.Booking,
                    EventType = StaffNotificationEventType.ManagerBookingActivity,
                    Severity = StaffNotificationSeverity.Warning,
                    Parameters = new Dictionary<string, string?>
                    {
                        ["bookingCode"] = bookingCode,
                        ["guestName"] = GetParam("guestName", "Khách hàng"),
                        ["action"] = statusText,
                        ["detail"] = GetParam("reason", statusText)
                    },
                    ActionUrl = "/manager/bookings",
                    RelatedEntityId = request.BookingId,
                    DeduplicationKey = $"staff-mgr:{baseDedup}"
                });
                break;
        }
    }
}
