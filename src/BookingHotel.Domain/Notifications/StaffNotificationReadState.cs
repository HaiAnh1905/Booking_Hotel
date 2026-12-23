using System;
using Volo.Abp.Domain.Entities;

namespace BookingHotel.Notifications;

/// <summary>
/// Per-user read state for a StaffNotification (BR-002).
/// Allows multiple staff members sharing the same role/hotel to track read status independently.
/// </summary>
public class StaffNotificationReadState : Entity<Guid>
{
    public Guid NotificationId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime ReadAt { get; private set; }

    protected StaffNotificationReadState()
    {
    }

    public StaffNotificationReadState(Guid id, Guid notificationId, Guid userId, DateTime readAt)
        : base(id)
    {
        if (notificationId == Guid.Empty)
        {
            throw new ArgumentException("NotificationId cannot be empty.", nameof(notificationId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        }

        NotificationId = notificationId;
        UserId = userId;
        ReadAt = readAt;
    }
}
