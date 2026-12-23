using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace BookingHotel.Notifications;

/// <summary>
/// Persistent internal notification scoped by TargetRole × TenantId × HotelId (and optional TargetUserId).
/// Intentionally does not implement IMultiTenant or ISoftDelete to support unified Host/Tenant/Hotel
/// role-based querying (BR-001) and immutable operational audit history (BR-003).
/// </summary>
public class StaffNotification : CreationAuditedAggregateRoot<Guid>
{
    public const int MaxLocalizationKeyLength = 128;
    public const int MaxParametersJsonLength = 2000;
    public const int MaxActionUrlLength = 512;
    public const int MaxDeduplicationKeyLength = 200;

    public Guid? TenantId { get; private set; }
    public Guid? HotelId { get; private set; }
    public StaffNotificationTargetRole TargetRole { get; private set; }
    public Guid? TargetUserId { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public StaffNotificationCategory Category { get; private set; }
    public StaffNotificationEventType EventType { get; private set; }
    public StaffNotificationSeverity Severity { get; private set; }
    public string TitleKey { get; private set; } = string.Empty;
    public string MessageKey { get; private set; } = string.Empty;
    public string ParametersJson { get; private set; } = "{}";
    public string? ActionUrl { get; private set; }
    public Guid? RelatedEntityId { get; private set; }
    public string? DeduplicationKey { get; private set; }

    protected StaffNotification()
    {
    }

    public StaffNotification(
        Guid id,
        StaffNotificationTargetRole targetRole,
        StaffNotificationCategory category,
        StaffNotificationEventType eventType,
        StaffNotificationSeverity severity,
        string titleKey,
        string messageKey,
        string parametersJson,
        Guid? tenantId = null,
        Guid? hotelId = null,
        Guid? targetUserId = null,
        Guid? actorUserId = null,
        string? actionUrl = null,
        Guid? relatedEntityId = null,
        string? deduplicationKey = null)
        : base(id)
    {
        if (targetRole == StaffNotificationTargetRole.SystemAdmin && tenantId.HasValue)
        {
            throw new ArgumentException("SystemAdmin notifications must be host-scoped (TenantId = null).", nameof(tenantId));
        }

        if ((targetRole == StaffNotificationTargetRole.HotelManager || targetRole == StaffNotificationTargetRole.Receptionist) &&
            !hotelId.HasValue)
        {
            throw new ArgumentException("HotelManager and Receptionist notifications require a HotelId.", nameof(hotelId));
        }

        TargetRole = targetRole;
        Category = category;
        EventType = eventType;
        Severity = severity;
        TitleKey = Check.NotNullOrWhiteSpace(titleKey, nameof(titleKey), MaxLocalizationKeyLength);
        MessageKey = Check.NotNullOrWhiteSpace(messageKey, nameof(messageKey), MaxLocalizationKeyLength);
        ParametersJson = string.IsNullOrWhiteSpace(parametersJson)
            ? "{}"
            : (Check.Length(parametersJson, nameof(parametersJson), MaxParametersJsonLength) ?? "{}");
        TenantId = tenantId;
        HotelId = hotelId;
        TargetUserId = targetUserId;
        ActorUserId = actorUserId;
        ActionUrl = string.IsNullOrWhiteSpace(actionUrl)
            ? null
            : Check.Length(actionUrl.Trim(), nameof(actionUrl), MaxActionUrlLength);
        RelatedEntityId = relatedEntityId;
        DeduplicationKey = string.IsNullOrWhiteSpace(deduplicationKey)
            ? null
            : Check.Length(deduplicationKey.Trim(), nameof(deduplicationKey), MaxDeduplicationKeyLength);
    }
}
