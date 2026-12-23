using System;
using System.Collections.Generic;

namespace BookingHotel.Notifications;

public class CustomerNotificationPublishRequest
{
    public Guid? CustomerUserId { get; set; }
    public string? RecipientEmail { get; set; }
    public CustomerNotificationEventType EventType { get; set; }
    public Guid? BookingId { get; set; }
    public string? BookingCode { get; set; }
    public Guid? HotelTenantId { get; set; }
    public Guid? HotelId { get; set; }
    public string? DeduplicationKey { get; set; }
    public Dictionary<string, string> Parameters { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
