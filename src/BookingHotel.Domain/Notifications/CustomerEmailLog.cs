using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace BookingHotel.Notifications;

/// <summary>
/// Host-level Transactional Outbox & Delivery Log for customer notification emails (RM-023).
/// Intentionally does not implement IMultiTenant or ISoftDelete so delivery audit logs
/// are unified across all hotel chains and preserved for support reconciliation.
/// </summary>
public class CustomerEmailLog : CreationAuditedAggregateRoot<Guid>
{
    public const int MaxRecipientEmailLength = 256;
    public const int MaxBookingCodeLength = 64;
    public const int MaxLanguageLength = 10;
    public const int MaxSubjectLength = 256;
    public const int MaxDeduplicationKeyLength = 200;
    public const int MaxLastErrorLength = 1000;
    public const int MaxRetryCount = 3;

    public Guid? CustomerUserId { get; private set; }
    public string RecipientEmail { get; private set; } = string.Empty;
    public Guid? BookingId { get; private set; }
    public string? BookingCode { get; private set; }
    public Guid? HotelTenantId { get; private set; }
    public Guid? HotelId { get; private set; }
    public CustomerNotificationEventType EventType { get; private set; }
    public string Language { get; private set; } = "vi";
    public string Subject { get; private set; } = string.Empty;
    public string HtmlBody { get; private set; } = string.Empty;
    public string? DeduplicationKey { get; private set; }
    public CustomerEmailDeliveryStatus Status { get; private set; } = CustomerEmailDeliveryStatus.Pending;
    public int RetryCount { get; private set; }
    public DateTime? NextAttemptAt { get; private set; }
    public DateTime? SentAt { get; private set; }
    public string? LastError { get; private set; }

    protected CustomerEmailLog()
    {
    }

    public CustomerEmailLog(
        Guid id,
        string recipientEmail,
        CustomerNotificationEventType eventType,
        string language,
        string subject,
        string htmlBody,
        DateTime nextAttemptAtUtc,
        Guid? customerUserId = null,
        Guid? bookingId = null,
        string? bookingCode = null,
        Guid? hotelTenantId = null,
        Guid? hotelId = null,
        string? deduplicationKey = null)
        : base(id)
    {
        RecipientEmail = Check.NotNullOrWhiteSpace(recipientEmail, nameof(recipientEmail), MaxRecipientEmailLength).Trim();
        EventType = eventType;
        Language = string.IsNullOrWhiteSpace(language)
            ? "vi"
            : Check.Length(language.Trim().ToLowerInvariant(), nameof(language), MaxLanguageLength) ?? "vi";
        Subject = Check.NotNullOrWhiteSpace(subject, nameof(subject), MaxSubjectLength).Trim();
        HtmlBody = Check.NotNullOrWhiteSpace(htmlBody, nameof(htmlBody));
        CustomerUserId = customerUserId;
        BookingId = bookingId;
        BookingCode = string.IsNullOrWhiteSpace(bookingCode)
            ? null
            : Check.Length(bookingCode.Trim(), nameof(bookingCode), MaxBookingCodeLength);
        HotelTenantId = hotelTenantId;
        HotelId = hotelId;
        DeduplicationKey = string.IsNullOrWhiteSpace(deduplicationKey)
            ? null
            : Check.Length(deduplicationKey.Trim(), nameof(deduplicationKey), MaxDeduplicationKeyLength);

        Status = CustomerEmailDeliveryStatus.Pending;
        RetryCount = 0;
        NextAttemptAt = nextAttemptAtUtc;
        SentAt = null;
        LastError = null;
    }

    public void MarkSent(DateTime utcNow)
    {
        Status = CustomerEmailDeliveryStatus.Sent;
        SentAt = utcNow;
        NextAttemptAt = null;
        LastError = null;
    }

    public void MarkSkipped(string reason)
    {
        Status = CustomerEmailDeliveryStatus.Skipped;
        NextAttemptAt = null;
        LastError = TruncateError(reason);
    }

    /// <summary>
    /// Increments RetryCount and schedules next retry using 1m -> 5m -> 15m backoff.
    /// Transitions permanently to Failed once MaxRetryCount (3) attempts are exhausted.
    /// </summary>
    public void MarkRetryOrFailed(string errorMessage, DateTime utcNow)
    {
        RetryCount++;
        LastError = TruncateError(errorMessage);

        if (RetryCount >= MaxRetryCount)
        {
            Status = CustomerEmailDeliveryStatus.Failed;
            NextAttemptAt = null;
            return;
        }

        Status = CustomerEmailDeliveryStatus.Pending;
        NextAttemptAt = utcNow.Add(CustomerEmailDomainService.GetRetryDelay(RetryCount));
    }

    public void ResetForResend(DateTime utcNow)
    {
        if (Status != CustomerEmailDeliveryStatus.Failed)
        {
            throw new BusinessException("BookingHotel:EmailLogNotFailed");
        }

        Status = CustomerEmailDeliveryStatus.Pending;
        RetryCount = 0;
        NextAttemptAt = utcNow;
        LastError = null;
    }

    private static string? TruncateError(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        var trimmed = message.Trim();
        return trimmed.Length <= MaxLastErrorLength
            ? trimmed
            : trimmed.Substring(0, MaxLastErrorLength);
    }
}
