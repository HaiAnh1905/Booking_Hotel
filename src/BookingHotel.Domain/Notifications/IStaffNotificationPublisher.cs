using System.Threading.Tasks;

namespace BookingHotel.Notifications;

/// <summary>
/// Non-blocking publisher for role-based internal staff notifications (RM-028, BR-005).
/// </summary>
public interface IStaffNotificationPublisher
{
    Task PublishAsync(StaffNotificationPublishRequest request);
}
