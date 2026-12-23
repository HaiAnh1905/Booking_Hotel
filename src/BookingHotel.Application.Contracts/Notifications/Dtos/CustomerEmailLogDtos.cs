using System;
using System.ComponentModel.DataAnnotations;

namespace BookingHotel.Notifications.Dtos;

public class GetCustomerEmailLogsInput
{
    public Guid? BookingId { get; set; }
    public string? BookingCode { get; set; }
    public string? RecipientEmail { get; set; }
    public CustomerEmailDeliveryStatus? Status { get; set; }
    public CustomerNotificationEventType? EventType { get; set; }

    [Range(0, int.MaxValue)]
    public int SkipCount { get; set; } = 0;

    [Range(1, 100)]
    public int MaxResultCount { get; set; } = 20;
}

public class CustomerEmailLogDto
{
    public Guid Id { get; set; }
    public Guid? CustomerUserId { get; set; }
    public string RecipientEmail { get; set; } = string.Empty;
    public Guid? BookingId { get; set; }
    public string? BookingCode { get; set; }
    public CustomerNotificationEventType EventType { get; set; }
    public string Language { get; set; } = "vi";
    public string Subject { get; set; } = string.Empty;
    public CustomerEmailDeliveryStatus Status { get; set; }
    public int RetryCount { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? LastError { get; set; }
    public DateTime CreationTime { get; set; }
}
