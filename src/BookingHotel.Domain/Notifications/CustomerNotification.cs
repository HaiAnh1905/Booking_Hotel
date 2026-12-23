using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace BookingHotel.Notifications;

/// <summary>
/// Host-level persistent customer notification aggregating booking, payment, and stay updates
/// across all hotel chains for a single authenticated customer user.
/// Intentionally does not implement IMultiTenant or ISoftDelete to ensure unified cross-chain
/// visibility (BR-001) and immutable transaction/stay audit history (FR-007).
/// </summary>
public class CustomerNotification : CreationAuditedAggregateRoot<Guid>
{
    public const int MaxBookingCodeLength = 64;
    public const int MaxLocalizationKeyLength = 128;
    public const int MaxParametersJsonLength = 2000;
    public const int MaxDeduplicationKeyLength = 200;

    public Guid CustomerUserId { get; private set; }
    public Guid? BookingId { get; private set; }
    public string? BookingCode { get; private set; }
    public Guid? HotelTenantId { get; private set; }
    public Guid? HotelId { get; private set; }
    public CustomerNotificationCategory Category { get; private set; }
    public CustomerNotificationEventType EventType { get; private set; }
    public CustomerNotificationSeverity Severity { get; private set; }
    public string TitleKey { get; private set; } = string.Empty;
    public string MessageKey { get; private set; } = string.Empty;
    public string ParametersJson { get; private set; } = "{}";
    public string? DeduplicationKey { get; private set; }
    public bool IsRead { get; private set; }
    public DateTime? ReadAt { get; private set; }

    protected CustomerNotification()
    {
    }

    public CustomerNotification(
        Guid id,
        Guid customerUserId,
        CustomerNotificationCategory category,
        CustomerNotificationEventType eventType,
        CustomerNotificationSeverity severity,
        string titleKey,
        string messageKey,
        string parametersJson,
        Guid? bookingId = null,
        string? bookingCode = null,
        Guid? hotelTenantId = null,
        Guid? hotelId = null,
        string? deduplicationKey = null)
        : base(id)
    {
        if (customerUserId == Guid.Empty)
        {
            throw new ArgumentException("CustomerUserId cannot be empty.", nameof(customerUserId));
        }

        CustomerUserId = customerUserId;
        Category = category;
        EventType = eventType;
        Severity = severity;
        TitleKey = Check.NotNullOrWhiteSpace(titleKey, nameof(titleKey), MaxLocalizationKeyLength);
        MessageKey = Check.NotNullOrWhiteSpace(messageKey, nameof(messageKey), MaxLocalizationKeyLength);
        ParametersJson = string.IsNullOrWhiteSpace(parametersJson)
            ? "{}"
            : (Check.Length(parametersJson, nameof(parametersJson), MaxParametersJsonLength) ?? "{}");
        BookingId = bookingId;
        BookingCode = string.IsNullOrWhiteSpace(bookingCode)
            ? null
            : Check.Length(bookingCode.Trim(), nameof(bookingCode), MaxBookingCodeLength);
        HotelTenantId = hotelTenantId;
        HotelId = hotelId;
        DeduplicationKey = string.IsNullOrWhiteSpace(deduplicationKey)
            ? null
            : Check.Length(deduplicationKey.Trim(), nameof(deduplicationKey), MaxDeduplicationKeyLength);
        IsRead = false;
        ReadAt = null;
    }

    /// <summary>
    /// Idempotently marks the notification as read. Calling again preserves the original ReadAt timestamp.
    /// </summary>
    public bool MarkAsRead(DateTime utcNow)
    {
        if (IsRead)
        {
            return false;
        }

        IsRead = true;
        ReadAt = utcNow;
        return true;
    }
}
