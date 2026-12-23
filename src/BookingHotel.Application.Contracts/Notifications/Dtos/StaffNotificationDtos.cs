using System;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.Notifications.Dtos;

public class StaffNotificationDto
{
    public Guid Id { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? HotelId { get; set; }
    public StaffNotificationTargetRole TargetRole { get; set; }
    public StaffNotificationCategory Category { get; set; }
    public StaffNotificationEventType EventType { get; set; }
    public StaffNotificationSeverity Severity { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime CreationTime { get; set; }
}

public class GetStaffNotificationsInputDto : PagedResultRequestDto
{
    [Required]
    public StaffNotificationTargetRole TargetRole { get; set; }

    public Guid? HotelId { get; set; }

    public bool? IsRead { get; set; }

    public StaffNotificationCategory? Category { get; set; }

    public StaffNotificationSeverity? Severity { get; set; }

    public string? Keyword { get; set; }
}

public class StaffNotificationUnreadCountDto
{
    public int UnreadCount { get; set; }
    public int UrgentUnreadCount { get; set; }
}

public class MarkAllStaffNotificationsReadInputDto
{
    [Required]
    public StaffNotificationTargetRole TargetRole { get; set; }

    public Guid? HotelId { get; set; }
}
