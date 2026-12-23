using System.Threading.Tasks;

namespace BookingHotel.Profile;

public sealed record PhoneOtpDeliveryResult(
    string DeliveryChannel,
    string MaskedDestination);

public interface IPhoneOtpSender
{
    Task<PhoneOtpDeliveryResult> SendAsync(
        string phoneNumber,
        string otpCode,
        string? fallbackEmail,
        string? customerName);
}
