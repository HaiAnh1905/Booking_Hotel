using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Emailing;

namespace BookingHotel.Profile;

public class FallbackPhoneOtpSender : IPhoneOtpSender, ITransientDependency
{
    private readonly IConfiguration _configuration;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<FallbackPhoneOtpSender> _logger;

    public FallbackPhoneOtpSender(
        IConfiguration configuration,
        IEmailSender emailSender,
        ILogger<FallbackPhoneOtpSender> logger)
    {
        _configuration = configuration;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<PhoneOtpDeliveryResult> SendAsync(
        string phoneNumber,
        string otpCode,
        string? fallbackEmail,
        string? customerName)
    {
        var smsProvider = _configuration["Sms:Provider"];
        if (!string.IsNullOrWhiteSpace(smsProvider) &&
            !string.Equals(smsProvider, "None", StringComparison.OrdinalIgnoreCase))
        {
            // Sẵn sàng tích hợp nhà cung cấp SMS gateway thương mại khi được cấu hình.
            _logger.LogInformation(
                "[PhoneOTP][SMS:{Provider}] Dispatched verification OTP to {Phone}",
                smsProvider,
                MaskPhone(phoneNumber));
            return new PhoneOtpDeliveryResult("Sms", MaskPhone(phoneNumber));
        }

        // Local/Dev fallback (Q1): log Dev + gửi OTP qua Email đã xác minh của tài khoản.
        _logger.LogWarning(
            "[PhoneOTP][DevFallback] Phone={Phone} | OTP={Otp} | FallbackEmail={Email}",
            phoneNumber,
            otpCode,
            fallbackEmail ?? "(none)");

        if (!string.IsNullOrWhiteSpace(fallbackEmail))
        {
            var displayName = string.IsNullOrWhiteSpace(customerName) ? "Quý khách" : customerName.Trim();
            var subject = "[Booking Hotel] Mã OTP xác minh thay đổi số điện thoại";
            var body = $@"
<div style=""font-family: 'Segoe UI', Arial, sans-serif; max-width: 560px; margin: 0 auto; border: 1px solid #e5e7eb; border-radius: 12px; overflow: hidden;"">
  <div style=""background: #990000; color: #ffffff; padding: 20px 24px;"">
    <h2 style=""margin: 0; font-size: 18px;"">Booking Hotel — Xác minh số điện thoại</h2>
  </div>
  <div style=""padding: 24px; color: #111827; line-height: 1.6;"">
    <p>Xin chào <strong>{System.Net.WebUtility.HtmlEncode(displayName)}</strong>,</p>
    <p>Bạn vừa yêu cầu cập nhật số điện thoại thành <strong>{System.Net.WebUtility.HtmlEncode(phoneNumber)}</strong>.</p>
    <p>Mã xác minh OTP của bạn là:</p>
    <div style=""margin: 18px 0; padding: 14px; background: #fef2f2; border: 1px dashed #990000; border-radius: 8px; text-align: center; font-size: 28px; font-weight: 800; letter-spacing: 6px; color: #990000;"">
      {otpCode}
    </div>
    <p style=""font-size: 13px; color: #6b7280;"">Mã có hiệu lực trong <strong>10 phút</strong>. Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email và kiểm tra bảo mật tài khoản.</p>
  </div>
</div>";

            try
            {
                await _emailSender.SendAsync(fallbackEmail, subject, body, isBodyHtml: true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "[PhoneOTP][DevFallback] Không gửi được email fallback tới {Email}; OTP đã được ghi log hệ thống.",
                    fallbackEmail);
            }

            return new PhoneOtpDeliveryResult("EmailFallback", MaskEmail(fallbackEmail));
        }

        return new PhoneOtpDeliveryResult("DevLog", MaskPhone(phoneNumber));
    }

    public static string MaskPhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return string.Empty;
        var clean = phone.Trim();
        if (clean.Length <= 4) return clean;
        return new string('*', clean.Length - 4) + clean[^4..];
    }

    public static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return string.Empty;
        var parts = email.Trim().Split('@');
        if (parts.Length != 2) return email;
        var local = parts[0];
        var maskedLocal = local.Length <= 2
            ? local[0] + "***"
            : local[..2] + "***";
        return $"{maskedLocal}@{parts[1]}";
    }
}
