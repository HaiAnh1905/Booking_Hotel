using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BookingHotel.Notifications.Dtos;

public class GetCustomerNotificationsInput
{
    public CustomerNotificationCategory? Category { get; set; }
    public bool? IsRead { get; set; }

    [Range(0, int.MaxValue)]
    public int SkipCount { get; set; } = 0;

    [Range(1, 50)]
    public int MaxResultCount { get; set; } = 10;

    public bool EvaluateReminders { get; set; } = true;
}

public class CustomerNotificationDto
{
    public Guid Id { get; set; }
    public Guid? BookingId { get; set; }
    public string? BookingCode { get; set; }
    public CustomerNotificationCategory Category { get; set; }
    public CustomerNotificationEventType EventType { get; set; }
    public CustomerNotificationSeverity Severity { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime CreationTime { get; set; }
}

public class CustomerNotificationListResultDto
{
    public long TotalCount { get; set; }
    public int UnreadCount { get; set; }
    public List<CustomerNotificationDto> Items { get; set; } = new();
}

public class CustomerNotificationUnreadCountDto
{
    public int UnreadCount { get; set; }
}

public class MarkNotificationReadResultDto
{
    public Guid Id { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public int UnreadCount { get; set; }
}

public class MarkAllCustomerNotificationsReadInput
{
    public CustomerNotificationCategory? Category { get; set; }
}

public class MarkAllNotificationsReadResultDto
{
    public int MarkedCount { get; set; }
    public int UnreadCount { get; set; }
}
