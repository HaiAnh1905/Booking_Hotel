using System;

namespace BookingHotel.Notifications;

public class CustomerEmailPrebuiltRequest
{
    public Guid? CustomerUserId { get; set; }
    public string RecipientEmail { get; set; } = string.Empty;
    public Guid? BookingId { get; set; }
    public string? BookingCode { get; set; }
    public Guid? HotelTenantId { get; set; }
    public Guid? HotelId { get; set; }
    public CustomerNotificationEventType EventType { get; set; }
    public string Language { get; set; } = "vi";
    public string Subject { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string? DeduplicationKey { get; set; }
}
