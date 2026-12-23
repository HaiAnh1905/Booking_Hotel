using System;
using System.Collections.Generic;

namespace BookingHotel.Realtime;

public class RealtimeEventMessage
{
    public RealtimeEventType EventType { get; set; }

    public string Module { get; set; } = string.Empty;

    public Guid? TenantId { get; set; }

    public Guid? HotelId { get; set; }

    public Guid? EntityId { get; set; }

    public string? TargetRole { get; set; }

    public Guid? ActorUserId { get; set; }

    public string? Action { get; set; }

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    public Dictionary<string, string> Metadata { get; set; } = new();
}
