using System.Threading.Tasks;

namespace BookingHotel.Notifications;

/// <summary>
/// Non-blocking outbox enqueue contract for customer transactional & reminder emails (RM-023).
/// </summary>
public interface ICustomerEmailNotificationService
{
    Task EnqueueEventSafeAsync(
        CustomerNotificationPublishRequest request,
        string? recipientEmail = null,
        string? language = null);

    Task EnqueuePrebuiltSafeAsync(CustomerEmailPrebuiltRequest request);
}
