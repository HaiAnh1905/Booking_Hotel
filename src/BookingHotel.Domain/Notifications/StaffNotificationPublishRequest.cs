using System;
using System.Collections.Generic;

namespace BookingHotel.Notifications;

public sealed class StaffNotificationPublishRequest
{
    public StaffNotificationTargetRole TargetRole { get; init; }
    public Guid? TenantId { get; init; }
    public Guid? HotelId { get; init; }
    public Guid? TargetUserId { get; init; }
    public Guid? ActorUserId { get; init; }
    public StaffNotificationCategory Category { get; init; }
    public StaffNotificationEventType EventType { get; init; }
    public StaffNotificationSeverity Severity { get; init; } = StaffNotificationSeverity.Info;
    public string TitleKey { get; init; } = string.Empty;
    public string MessageKey { get; init; } = string.Empty;
    public Dictionary<string, string?> Parameters { get; init; } = new();
    public string? ActionUrl { get; init; }
    public Guid? RelatedEntityId { get; init; }
    public string? DeduplicationKey { get; init; }
}
