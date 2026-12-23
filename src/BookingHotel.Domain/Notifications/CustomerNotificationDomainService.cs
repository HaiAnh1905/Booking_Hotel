using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using BookingHotel.Bookings;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Notifications;

public record CustomerNotificationReminderBookingSnapshot(
    Guid BookingId,
    string BookingCode,
    Guid CustomerUserId,
    Guid? HotelTenantId,
    Guid HotelId,
    string HotelName,
    string? HotelTimeZoneId,
    TimeSpan StandardCheckInTime,
    TimeSpan StandardCheckOutTime,
    BookingStatus BookingStatus,
    DateTime CheckInDate,
    DateTime CheckOutDate,
    DateTime? PaymentExpiresAtUtc,
    decimal ExpectedPaymentAmount,
    TimeSpan? ApprovedLateCheckOutTime,
    string? RoomNumbers);

public class CustomerNotificationDomainService : DomainService
{
    public const int PaymentExpiringSoonThresholdMinutes = 30;
    public const int UpcomingCheckInThresholdHours = 24;
    public const int UpcomingCheckOutThresholdHours = 2;

    /// <summary>
    /// Strict whitelist of customer-safe public placeholder keys (BR-002).
    /// Any staff/internal keys (e.g., internalNotes, staffName, waiverReason) are stripped.
    /// </summary>
    private static readonly HashSet<string> AllowedPublicParameterKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "bookingCode",
        "hotelName",
        "hotelAddress",
        "roomTypeName",
        "roomNumbers",
        "oldRoomNumber",
        "newRoomNumber",
        "checkInDate",
        "checkOutDate",
        "newCheckOutDate",
        "standardCheckInTime",
        "effectiveCheckOutTime",
        "nightsCount",
        "roomsCount",
        "amount",
        "outstandingAmount",
        "refundAmount",
        "paymentExpiresAt",
        "linkedBookingCode",
        "publicReason"
    };

    private static readonly Dictionary<CustomerNotificationEventType, (CustomerNotificationCategory Category, CustomerNotificationSeverity Severity, string KeySuffix)> EventMetadata = new()
    {
        // Group 1: Booking & Confirmation
        [CustomerNotificationEventType.BookingConfirmedCreated] = (CustomerNotificationCategory.Booking, CustomerNotificationSeverity.Info, "BookingConfirmedCreated"),
        [CustomerNotificationEventType.BookingPendingPaymentCreated] = (CustomerNotificationCategory.Booking, CustomerNotificationSeverity.Warning, "BookingPendingPaymentCreated"),
        [CustomerNotificationEventType.BookingConfirmedByHotel] = (CustomerNotificationCategory.Booking, CustomerNotificationSeverity.Info, "BookingConfirmedByHotel"),
        [CustomerNotificationEventType.BookingCancelledPaymentExpired] = (CustomerNotificationCategory.Booking, CustomerNotificationSeverity.Critical, "BookingCancelledPaymentExpired"),
        [CustomerNotificationEventType.BookingCancelledByCustomer] = (CustomerNotificationCategory.Booking, CustomerNotificationSeverity.Info, "BookingCancelledByCustomer"),
        [CustomerNotificationEventType.BookingCancelledByHotel] = (CustomerNotificationCategory.Booking, CustomerNotificationSeverity.Critical, "BookingCancelledByHotel"),
        [CustomerNotificationEventType.BookingMarkedNoShow] = (CustomerNotificationCategory.Booking, CustomerNotificationSeverity.Critical, "BookingMarkedNoShow"),

        // Group 2: Payment, Balance & Refund
        [CustomerNotificationEventType.OnlinePaymentSucceeded] = (CustomerNotificationCategory.Payment, CustomerNotificationSeverity.Info, "OnlinePaymentSucceeded"),
        [CustomerNotificationEventType.OnlinePaymentFailed] = (CustomerNotificationCategory.Payment, CustomerNotificationSeverity.Warning, "OnlinePaymentFailed"),
        [CustomerNotificationEventType.FrontdeskPaymentSettled] = (CustomerNotificationCategory.Payment, CustomerNotificationSeverity.Info, "FrontdeskPaymentSettled"),
        [CustomerNotificationEventType.RefundPendingRecorded] = (CustomerNotificationCategory.Payment, CustomerNotificationSeverity.Info, "RefundPendingRecorded"),
        [CustomerNotificationEventType.RefundCompleted] = (CustomerNotificationCategory.Payment, CustomerNotificationSeverity.Info, "RefundCompleted"),

        // Group 3: Stay Lifecycle
        [CustomerNotificationEventType.CheckedInStandard] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "CheckedInStandard"),
        [CustomerNotificationEventType.CheckedInEarly] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "CheckedInEarly"),
        [CustomerNotificationEventType.RoomReassigned] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "RoomReassigned"),
        [CustomerNotificationEventType.StayExtended] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "StayExtended"),
        [CustomerNotificationEventType.RoomAddedSameBooking] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "RoomAddedSameBooking"),
        [CustomerNotificationEventType.RoomAddedLinkedBooking] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "RoomAddedLinkedBooking"),
        [CustomerNotificationEventType.LateCheckOutApproved] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "LateCheckOutApproved"),
        [CustomerNotificationEventType.LateCheckOutCancelled] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Warning, "LateCheckOutCancelled"),
        [CustomerNotificationEventType.CheckedOutCompleted] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "CheckedOutCompleted"),

        // Group 4: Proactive Reminders
        [CustomerNotificationEventType.ReminderPaymentExpiringSoon] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Critical, "ReminderPaymentExpiringSoon"),
        [CustomerNotificationEventType.ReminderUpcomingCheckIn] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Info, "ReminderUpcomingCheckIn"),
        [CustomerNotificationEventType.ReminderUpcomingCheckOut] = (CustomerNotificationCategory.Stay, CustomerNotificationSeverity.Warning, "ReminderUpcomingCheckOut"),

        // Group 5: Reviews & Feedback
        [CustomerNotificationEventType.ReviewRepliedByHotel] = (CustomerNotificationCategory.Booking, CustomerNotificationSeverity.Info, "ReviewRepliedByHotel")
    };

    public (CustomerNotificationCategory Category, CustomerNotificationSeverity Severity, string TitleKey, string MessageKey)
        GetMetadata(CustomerNotificationEventType eventType)
    {
        if (!EventMetadata.TryGetValue(eventType, out var meta))
        {
            throw new ArgumentOutOfRangeException(nameof(eventType), eventType, "Unsupported customer notification event type.");
        }

        return (
            meta.Category,
            meta.Severity,
            $"CustomerNotification:Title:{meta.KeySuffix}",
            $"CustomerNotification:Message:{meta.KeySuffix}");
    }

    public Dictionary<string, string> SanitizeParameters(IDictionary<string, string>? rawParameters)
    {
        var clean = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (rawParameters == null || rawParameters.Count == 0)
        {
            return clean;
        }

        foreach (var kv in rawParameters)
        {
            if (string.IsNullOrWhiteSpace(kv.Key) || !AllowedPublicParameterKeys.Contains(kv.Key))
            {
                continue;
            }

            clean[kv.Key] = (kv.Value ?? string.Empty).Trim();
        }

        return clean;
    }

    public CustomerNotification CreateNotification(CustomerNotificationPublishRequest request)
    {
        if (!request.CustomerUserId.HasValue || request.CustomerUserId.Value == Guid.Empty)
        {
            throw new ArgumentException("CustomerUserId is required to create a notification.", nameof(request));
        }

        var (category, severity, titleKey, messageKey) = GetMetadata(request.EventType);
        var sanitized = SanitizeParameters(request.Parameters);
        var json = JsonSerializer.Serialize(sanitized);

        return new CustomerNotification(
            GuidGenerator.Create(),
            request.CustomerUserId.Value,
            category,
            request.EventType,
            severity,
            titleKey,
            messageKey,
            json,
            request.BookingId,
            request.BookingCode,
            request.HotelTenantId,
            request.HotelId,
            request.DeduplicationKey);
    }

    private static readonly HashSet<string> DateParameterKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "checkInDate",
        "checkOutDate",
        "newCheckOutDate",
        "paymentExpiresAt",
        "effectiveCheckOutTime"
    };

    public static string FormatTemplate(string template, string? parametersJson, CultureInfo? culture = null)
    {
        if (string.IsNullOrEmpty(template) || string.IsNullOrWhiteSpace(parametersJson))
        {
            return template;
        }

        Dictionary<string, string>? dict;
        try
        {
            dict = JsonSerializer.Deserialize<Dictionary<string, string>>(parametersJson);
        }
        catch
        {
            return template;
        }

        if (dict == null || dict.Count == 0)
        {
            return template;
        }

        var effectiveCulture = culture ?? CultureInfo.CurrentUICulture;
        var isEnglish = effectiveCulture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase);

        var result = template;
        foreach (var kv in dict)
        {
            var val = kv.Value ?? string.Empty;
            if (isEnglish && DateParameterKeys.Contains(kv.Key))
            {
                val = ConvertVietnameseDateStringToUs(val);
            }

            result = result.Replace("{" + kv.Key + "}", val, StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    private static string ConvertVietnameseDateStringToUs(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var trimmed = value.Trim();
        if (DateTime.TryParseExact(trimmed, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateOnly))
        {
            return dateOnly.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture);
        }

        if (DateTime.TryParseExact(trimmed, "HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var timeFirst))
        {
            return timeFirst.ToString("HH:mm MM/dd/yyyy", CultureInfo.InvariantCulture);
        }

        if (DateTime.TryParseExact(trimmed, "dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateFirst))
        {
            return dateFirst.ToString("MM/dd/yyyy HH:mm", CultureInfo.InvariantCulture);
        }

        return value;
    }

    public static string FormatVnd(decimal amount)
    {
        return string.Format(CultureInfo.GetCultureInfo("vi-VN"), "{0:N0} ₫", Math.Max(0m, amount));
    }

    public static string BuildBookingCreatedDedupKey(Guid bookingId) => $"booking-created:{bookingId:N}";
    public static string BuildBookingStatusDedupKey(CustomerNotificationEventType eventType, Guid bookingId) => $"booking-status:{(int)eventType}:{bookingId:N}";
    public static string BuildPaymentTxDedupKey(CustomerNotificationEventType eventType, Guid transactionId) => $"payment-tx:{(int)eventType}:{transactionId:N}";
    public static string BuildFrontdeskPaidDedupKey(Guid bookingId, Guid transactionId) => $"frontdesk-paid:{bookingId:N}:{transactionId:N}";
    public static string BuildRefundDedupKey(CustomerNotificationEventType eventType, Guid bookingId, decimal amount) => $"refund:{(int)eventType}:{bookingId:N}:{Math.Round(amount, 0)}";
    public static string BuildStayLifecycleDedupKey(CustomerNotificationEventType eventType, Guid bookingId) => $"stay-lifecycle:{(int)eventType}:{bookingId:N}";
    public static string BuildRoomReassignedDedupKey(Guid bookingId, string oldRoom, string newRoom, DateTime utcNow) => $"room-reassigned:{bookingId:N}:{oldRoom}:{newRoom}:{utcNow:yyyyMMddHHmmss}";
    public static string BuildStayExtendedDedupKey(Guid bookingId, Guid extensionId) => $"stay-extended:{bookingId:N}:{extensionId:N}";
    public static string BuildRoomAddedDedupKey(Guid bookingId, Guid additionId) => $"room-added:{bookingId:N}:{additionId:N}";
    public static string BuildLateCheckOutDedupKey(CustomerNotificationEventType eventType, Guid bookingId, string timeTag) => $"late-checkout:{(int)eventType}:{bookingId:N}:{timeTag}";

    /// <summary>
    /// Evaluates active bookings for proactive real-time reminders (FR-005, BR-003, BR-005, EC-07):
    /// - #401 PendingPaymentExpiringSoon: <= 30 minutes before PaymentExpiresAtUtc
    /// - #402 UpcomingCheckIn: <= 24 hours before hotel-local StandardCheckInTime on CheckInDate
    /// - #403 UpcomingCheckOut: <= 2 hours before hotel-local (ApprovedLateCheckOutTime ?? StandardCheckOutTime) on CheckOutDate
    /// </summary>
    public List<CustomerNotificationPublishRequest> EvaluateReminders(
        IEnumerable<CustomerNotificationReminderBookingSnapshot> bookings,
        DateTime utcNow)
    {
        var results = new List<CustomerNotificationPublishRequest>();
        var normalizedUtcNow = utcNow.Kind == DateTimeKind.Utc
            ? utcNow
            : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);

        foreach (var b in bookings)
        {
            if (b.CustomerUserId == Guid.Empty)
            {
                continue;
            }

            var tz = ResolveTimeZone(b.HotelTimeZoneId);
            var hotelNow = TimeZoneInfo.ConvertTimeFromUtc(normalizedUtcNow, tz);

            // 1. Reminder #401: PendingPayment expiring soon (<= 30 minutes)
            if (b.BookingStatus == BookingStatus.PendingPayment && b.PaymentExpiresAtUtc.HasValue)
            {
                var expUtc = b.PaymentExpiresAtUtc.Value.Kind == DateTimeKind.Utc
                    ? b.PaymentExpiresAtUtc.Value
                    : DateTime.SpecifyKind(b.PaymentExpiresAtUtc.Value, DateTimeKind.Utc);

                var remaining = expUtc - normalizedUtcNow;
                if (remaining > TimeSpan.Zero && remaining <= TimeSpan.FromMinutes(PaymentExpiringSoonThresholdMinutes))
                {
                    var expLocal = TimeZoneInfo.ConvertTimeFromUtc(expUtc, tz);
                    results.Add(new CustomerNotificationPublishRequest
                    {
                        CustomerUserId = b.CustomerUserId,
                        EventType = CustomerNotificationEventType.ReminderPaymentExpiringSoon,
                        BookingId = b.BookingId,
                        BookingCode = b.BookingCode,
                        HotelTenantId = b.HotelTenantId,
                        HotelId = b.HotelId,
                        DeduplicationKey = $"rem-pay-exp:{b.BookingId:N}:{expUtc:yyyyMMddHHmm}",
                        Parameters = new Dictionary<string, string>
                        {
                            ["bookingCode"] = b.BookingCode,
                            ["hotelName"] = b.HotelName,
                            ["paymentExpiresAt"] = expLocal.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture),
                            ["amount"] = FormatVnd(b.ExpectedPaymentAmount)
                        }
                    });
                }
            }

            // 2. Reminder #402: Confirmed booking upcoming check-in (<= 24 hours in hotel timezone)
            if (b.BookingStatus == BookingStatus.Confirmed)
            {
                var checkInLocal = b.CheckInDate.Date.Add(b.StandardCheckInTime);
                var untilCheckIn = checkInLocal - hotelNow;
                if (untilCheckIn > TimeSpan.Zero && untilCheckIn <= TimeSpan.FromHours(UpcomingCheckInThresholdHours))
                {
                    results.Add(new CustomerNotificationPublishRequest
                    {
                        CustomerUserId = b.CustomerUserId,
                        EventType = CustomerNotificationEventType.ReminderUpcomingCheckIn,
                        BookingId = b.BookingId,
                        BookingCode = b.BookingCode,
                        HotelTenantId = b.HotelTenantId,
                        HotelId = b.HotelId,
                        DeduplicationKey = $"rem-checkin:{b.BookingId:N}:{b.CheckInDate:yyyyMMdd}",
                        Parameters = new Dictionary<string, string>
                        {
                            ["bookingCode"] = b.BookingCode,
                            ["hotelName"] = b.HotelName,
                            ["checkInDate"] = b.CheckInDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                            ["standardCheckInTime"] = b.StandardCheckInTime.ToString(@"hh\:mm", CultureInfo.InvariantCulture)
                        }
                    });
                }
            }

            // 3. Reminder #403: CheckedIn booking upcoming check-out (<= 2 hours in hotel timezone)
            if (b.BookingStatus == BookingStatus.CheckedIn)
            {
                var effectiveCheckOutTime = b.ApprovedLateCheckOutTime ?? b.StandardCheckOutTime;
                var checkOutLocal = b.CheckOutDate.Date.Add(effectiveCheckOutTime);
                var untilCheckOut = checkOutLocal - hotelNow;
                if (untilCheckOut > TimeSpan.Zero && untilCheckOut <= TimeSpan.FromHours(UpcomingCheckOutThresholdHours))
                {
                    results.Add(new CustomerNotificationPublishRequest
                    {
                        CustomerUserId = b.CustomerUserId,
                        EventType = CustomerNotificationEventType.ReminderUpcomingCheckOut,
                        BookingId = b.BookingId,
                        BookingCode = b.BookingCode,
                        HotelTenantId = b.HotelTenantId,
                        HotelId = b.HotelId,
                        DeduplicationKey = $"rem-checkout:{b.BookingId:N}:{checkOutLocal:yyyyMMddHHmm}",
                        Parameters = new Dictionary<string, string>
                        {
                            ["bookingCode"] = b.BookingCode,
                            ["hotelName"] = b.HotelName,
                            ["roomNumbers"] = string.IsNullOrWhiteSpace(b.RoomNumbers) ? "-" : b.RoomNumbers!,
                            ["effectiveCheckOutTime"] = checkOutLocal.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture)
                        }
                    });
                }
            }
        }

        return results;
    }

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
            }
            catch
            {
                // Fallback to Vietnam / SE Asia Standard Time
            }
        }

        foreach (var fallbackId in new[] { "SE Asia Standard Time", "Asia/Ho_Chi_Minh" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(fallbackId);
            }
            catch
            {
                // try next
            }
        }

        return TimeZoneInfo.Utc;
    }
}
