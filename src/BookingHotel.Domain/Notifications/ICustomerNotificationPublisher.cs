using System.Threading.Tasks;

namespace BookingHotel.Notifications;

/// <summary>
/// Non-blocking publisher contract for customer in-app notifications.
/// Implementations MUST swallow delivery failures and run in an isolated unit of work
/// so core booking, payment, and frontdesk operations are never blocked or rolled back (BR-006).
/// </summary>
public interface ICustomerNotificationPublisher
{
    Task PublishSafeAsync(CustomerNotificationPublishRequest request);
}
