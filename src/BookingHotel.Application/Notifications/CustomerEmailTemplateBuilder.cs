using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using BookingHotel.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;

namespace BookingHotel.Notifications;

public class CustomerEmailTemplateBuilder : ITransientDependency
{
    private readonly IStringLocalizer<BookingHotelResource> _localizer;
    private readonly CustomerNotificationDomainService _notificationDomainService;
    private readonly string _clientBaseUrl;

    public CustomerEmailTemplateBuilder(
        IStringLocalizer<BookingHotelResource> localizer,
        CustomerNotificationDomainService notificationDomainService,
        IConfiguration configuration)
    {
        _localizer = localizer;
        _notificationDomainService = notificationDomainService;
        _clientBaseUrl = (configuration["App:ClientUrl"] ?? "http://localhost:4200").TrimEnd('/');
    }

    public string BuildBookingDetailUrl(Guid? bookingId)
    {
        return bookingId.HasValue && bookingId.Value != Guid.Empty
            ? $"{_clientBaseUrl}/my-bookings?bookingId={bookingId.Value:D}"
            : $"{_clientBaseUrl}/my-bookings";
    }

    public (string Subject, string HtmlBody) Build(
        CustomerNotificationEventType eventType,
        Guid? bookingId,
        string? bookingCode,
        IDictionary<string, string>? rawParameters,
        string? language = null)
    {
        var normalizedLang = NormalizeLanguage(language);
        using (CultureHelper.Use(normalizedLang))
        {
            var (_, severity, titleKey, messageKey) = _notificationDomainService.GetMetadata(eventType);
            var sanitized = _notificationDomainService.SanitizeParameters(rawParameters);
            var paramsJson = JsonSerializer.Serialize(sanitized);

            var title = CustomerNotificationDomainService.FormatTemplate(_localizer[titleKey].Value, paramsJson);
            var message = CustomerNotificationDomainService.FormatTemplate(_localizer[messageKey].Value, paramsJson);

            var subjectCodeSuffix = string.IsNullOrWhiteSpace(bookingCode) ? string.Empty : $" - {bookingCode.Trim()}";
            var subject = $"[Booking Hotel] {title}{subjectCodeSuffix}";
            if (subject.Length > CustomerEmailLog.MaxSubjectLength)
            {
                subject = subject.Substring(0, CustomerEmailLog.MaxSubjectLength);
            }

            var accentColor = severity switch
            {
                CustomerNotificationSeverity.Critical => "#990000",
                CustomerNotificationSeverity.Warning => "#b45309",
                _ => "#990000"
            };

            var ctaUrl = BuildBookingDetailUrl(bookingId);
            var ctaLabel = _localizer["CustomerEmail:ViewBookingCta"].Value;
            var bookingCodeLabel = _localizer["CustomerEmail:BookingCodeLabel"].Value;
            var automatedNotice = _localizer["CustomerEmail:AutomatedNotice"].Value;
            var footerCopyright = _localizer["CustomerEmail:FooterCopyright"].Value;

            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html><body style=\"margin:0;padding:24px;background:#f8fafc;font-family:Segoe UI,Arial,sans-serif;color:#111111;\">");
            sb.Append("<div style=\"max-width:620px;margin:0 auto;background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid #e5e7eb;\">");

            // Brand Header (#990000 + Booking Hotel spaced)
            sb.Append($"<div style=\"background:{accentColor};color:#ffffff;padding:22px 24px;\">");
            sb.Append("<div style=\"font-size:20px;font-weight:700;letter-spacing:0.3px;\">Booking Hotel</div>");
            sb.Append($"<div style=\"margin-top:6px;font-size:15px;opacity:0.95;\">{WebUtility.HtmlEncode(title)}</div>");
            sb.Append("</div>");

            // Body
            sb.Append("<div style=\"padding:24px;\">");
            if (!string.IsNullOrWhiteSpace(bookingCode))
            {
                sb.Append($"<p style=\"margin:0 0 14px 0;font-size:14px;color:#4b5563;\">{WebUtility.HtmlEncode(bookingCodeLabel)}: <strong style=\"color:#990000;font-size:15px;\">{WebUtility.HtmlEncode(bookingCode.Trim())}</strong></p>");
            }

            sb.Append($"<p style=\"margin:0 0 22px 0;font-size:15px;line-height:1.6;color:#111111;\">{WebUtility.HtmlEncode(message)}</p>");

            // Primary CTA Button
            sb.Append("<div style=\"margin:24px 0;\">");
            sb.Append($"<a href=\"{WebUtility.HtmlEncode(ctaUrl)}\" style=\"display:inline-block;background:#990000;color:#ffffff;text-decoration:none;font-weight:600;font-size:14px;padding:12px 22px;border-radius:8px;\">{WebUtility.HtmlEncode(ctaLabel)}</a>");
            sb.Append("</div>");

            // Footer
            sb.Append("<hr style=\"border:0;border-top:1px solid #e5e7eb;margin:24px 0 14px 0;\"/>");
            sb.Append($"<p style=\"margin:0 0 6px 0;font-size:12px;color:#6b7280;\">{WebUtility.HtmlEncode(automatedNotice)}</p>");
            sb.Append($"<p style=\"margin:0;font-size:12px;color:#111111;font-weight:600;\">{WebUtility.HtmlEncode(footerCopyright)}</p>");
            sb.Append("</div></div></body></html>");

            return (subject, sb.ToString());
        }
    }

    public static string NormalizeLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            var current = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return string.Equals(current, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";
        }

        return language.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";
    }
}
