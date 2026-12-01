namespace BookingHotel.Payments;

public class VnPayOptions
{
    public const string SectionName = "VnPay";

    public string TmnCode { get; set; } = string.Empty;

    public string HashSecret { get; set; } = string.Empty;

    public string PaymentUrl { get; set; } = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";

    public string ReturnUrl { get; set; } = "http://localhost:4200/booking/payment/return";

    public string SimulatedSecret { get; set; } = "BookingHotel_Simulated_HMAC_Secret_2026_DefaultKey";

    public string Version { get; set; } = "2.1.0";

    public string Command { get; set; } = "pay";

    public string CurrCode { get; set; } = "VND";

    public string Locale { get; set; } = "vn";

    public bool IsVnPayConfigured =>
        !string.IsNullOrWhiteSpace(TmnCode) &&
        !string.IsNullOrWhiteSpace(HashSecret);

    public string EffectiveSigningSecret =>
        IsVnPayConfigured ? HashSecret.Trim() : SimulatedSecret.Trim();
}
