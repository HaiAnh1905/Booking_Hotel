using System;
using System.Collections.Generic;
using System.Net.Mail;
using BookingHotel.Bookings;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Notifications;

public class CustomerEmailDomainService : DomainService
{
    /// <summary>
    /// Events intentionally excluded from email delivery (In-App only in RM-022)
    /// to avoid noisy inbox alerts (Clarifications Q1 / FR-001).
    /// </summary>
    private static readonly HashSet<CustomerNotificationEventType> ExcludedEmailEvents = new()
    {
        CustomerNotificationEventType.OnlinePaymentFailed,
        CustomerNotificationEventType.CheckedInStandard,
        CustomerNotificationEventType.ReviewRepliedByHotel
    };

    public bool IsEmailEligible(CustomerNotificationEventType eventType)
    {
        return !ExcludedEmailEvents.Contains(eventType);
    }

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var trimmed = email.Trim();
        if (trimmed.Length > CustomerEmailLog.MaxRecipientEmailLength || !trimmed.Contains('@'))
        {
            return false;
        }

        try
        {
            var addr = new MailAddress(trimmed);
            return string.Equals(addr.Address, trimmed, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static TimeSpan GetRetryDelay(int retryAttemptNumber)
    {
        return retryAttemptNumber switch
        {
            <= 1 => TimeSpan.FromMinutes(1),
            2 => TimeSpan.FromMinutes(5),
            _ => TimeSpan.FromMinutes(15)
        };
    }

    public static string? BuildEmailDeduplicationKey(string? baseDedupKey)
    {
        if (string.IsNullOrWhiteSpace(baseDedupKey))
        {
            return null;
        }

        var trimmed = baseDedupKey.Trim();
        var key = trimmed.StartsWith("email:", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : $"email:{trimmed}";

        return key.Length <= CustomerEmailLog.MaxDeduplicationKeyLength
            ? key
            : key.Substring(0, CustomerEmailLog.MaxDeduplicationKeyLength);
    }

    public static bool IsReminderEvent(CustomerNotificationEventType eventType)
    {
        return eventType is
            CustomerNotificationEventType.ReminderPaymentExpiringSoon or
            CustomerNotificationEventType.ReminderUpcomingCheckIn or
            CustomerNotificationEventType.ReminderUpcomingCheckOut;
    }

    /// <summary>
    /// EC-05: Checks whether a queued reminder email is now stale because the booking status changed.
    /// </summary>
    public static bool ShouldSkipStaleReminder(
        CustomerNotificationEventType eventType,
        BookingStatus currentBookingStatus)
    {
        return eventType switch
        {
            CustomerNotificationEventType.ReminderPaymentExpiringSoon =>
                currentBookingStatus != BookingStatus.PendingPayment,
            CustomerNotificationEventType.ReminderUpcomingCheckIn =>
                currentBookingStatus != BookingStatus.Confirmed,
            CustomerNotificationEventType.ReminderUpcomingCheckOut =>
                currentBookingStatus != BookingStatus.CheckedIn,
            _ => false
        };
    }
}
