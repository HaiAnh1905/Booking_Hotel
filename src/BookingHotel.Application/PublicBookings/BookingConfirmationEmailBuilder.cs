using System;
using System.Globalization;
using System.Net;
using System.Text;
using BookingHotel.Localization;
using BookingHotel.PublicBookings.Dtos;
using Microsoft.Extensions.Localization;
using Volo.Abp.DependencyInjection;

namespace BookingHotel.PublicBookings;

public class BookingConfirmationEmailBuilder : ITransientDependency
{
    private readonly IStringLocalizer<BookingHotelResource> _localizer;

    public BookingConfirmationEmailBuilder(IStringLocalizer<BookingHotelResource> localizer)
    {
        _localizer = localizer;
    }

    public (string Subject, string HtmlBody) Build(CustomerBookingDetailDto booking, string? bookingDetailUrl = null)
    {
        var subject = $"[Booking Hotel] {_localizer["CustomerBooking:ConfirmationTitle"]} - {booking.BookingCode}";
        var amountFormatted = booking.TotalAmount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
        var bookingStatusLabel = _localizer[$"CustomerBooking:BookingStatus:{booking.BookingStatus}"];
        var paymentStatusLabel = _localizer[$"CustomerBooking:PaymentStatus:{booking.PaymentStatus}"];
        var paymentPolicyLabel = _localizer[$"CustomerBooking:PaymentPolicy:{booking.PaymentPolicy}"];

        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html><body style=\"font-family:Segoe UI,Arial,sans-serif;background:#f8fafc;padding:24px;color:#0f172a;\">");
        sb.Append("<div style=\"max-width:620px;margin:0 auto;background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid #e2e8f0;\">");
        sb.Append("<div style=\"background:#990000;color:#ffffff;padding:20px 24px;\">");
        sb.Append("<h2 style=\"margin:0;font-size:20px;\">Booking Hotel</h2>");
        sb.Append($"<p style=\"margin:6px 0 0 0;font-size:14px;opacity:0.92;\">{WebUtility.HtmlEncode(_localizer["CustomerBooking:ConfirmationTitle"])}</p>");
        sb.Append("</div>");
        sb.Append("<div style=\"padding:24px;\">");
        sb.Append($"<p style=\"margin-top:0;\"><strong>{WebUtility.HtmlEncode(_localizer["CustomerBooking:BookingCodeLabel"])}:</strong> <span style=\"color:#990000;font-size:16px;font-weight:700;\">{WebUtility.HtmlEncode(booking.BookingCode)}</span></p>");
        sb.Append($"<p><strong>{WebUtility.HtmlEncode(booking.HotelName)}</strong><br/>{WebUtility.HtmlEncode(booking.HotelAddress)}, {WebUtility.HtmlEncode(booking.HotelCity)}</p>");
        sb.Append("<table style=\"width:100%;border-collapse:collapse;font-size:14px;margin:16px 0;\">");
        sb.Append($"<tr><td style=\"padding:8px 0;color:#64748b;\">{WebUtility.HtmlEncode(_localizer["PublicDiscovery:SummaryRoomTypeLabel"])}</td><td style=\"padding:8px 0;text-align:right;font-weight:600;\">{WebUtility.HtmlEncode(booking.RoomTypeName)} ({booking.RoomsCount})</td></tr>");
        sb.Append($"<tr><td style=\"padding:8px 0;color:#64748b;\">{WebUtility.HtmlEncode(_localizer["PublicDiscovery:SummaryRatePlanLabel"])}</td><td style=\"padding:8px 0;text-align:right;font-weight:600;\">{WebUtility.HtmlEncode(booking.RatePlanName)}</td></tr>");
        var isEnglish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase);
        var dateFormat = isEnglish ? "MM/dd/yyyy" : "dd/MM/yyyy";
        sb.Append($"<tr><td style=\"padding:8px 0;color:#64748b;\">{WebUtility.HtmlEncode(_localizer["PublicDiscovery:SummaryStayDatesLabel"])}</td><td style=\"padding:8px 0;text-align:right;font-weight:600;\">{booking.CheckInDate.ToString(dateFormat, CultureInfo.InvariantCulture)} ({WebUtility.HtmlEncode(booking.StandardCheckInTime)}) → {booking.CheckOutDate.ToString(dateFormat, CultureInfo.InvariantCulture)} ({WebUtility.HtmlEncode(booking.StandardCheckOutTime)})</td></tr>");
        sb.Append($"<tr><td style=\"padding:8px 0;color:#64748b;\">{WebUtility.HtmlEncode(_localizer["CustomerBooking:BookingStatusLabel"])}</td><td style=\"padding:8px 0;text-align:right;font-weight:600;\">{WebUtility.HtmlEncode(bookingStatusLabel)}</td></tr>");
        sb.Append($"<tr><td style=\"padding:8px 0;color:#64748b;\">{WebUtility.HtmlEncode(_localizer["CustomerBooking:PaymentPolicyTitle"])}</td><td style=\"padding:8px 0;text-align:right;font-weight:600;\">{WebUtility.HtmlEncode(paymentPolicyLabel)}</td></tr>");
        sb.Append($"<tr><td style=\"padding:8px 0;color:#64748b;\">{WebUtility.HtmlEncode(_localizer["CustomerBooking:PaymentStatusLabel"])}</td><td style=\"padding:8px 0;text-align:right;font-weight:600;\">{WebUtility.HtmlEncode(paymentStatusLabel)}</td></tr>");
        sb.Append($"<tr style=\"border-top:1px solid #e2e8f0;\"><td style=\"padding:12px 0;font-weight:700;\">{WebUtility.HtmlEncode(_localizer["PublicDiscovery:TotalPayableLabel"])}</td><td style=\"padding:12px 0;text-align:right;font-size:18px;font-weight:700;color:#990000;\">{amountFormatted} ₫</td></tr>");
        sb.Append("</table>");

        if (!string.IsNullOrWhiteSpace(booking.SpecialRequests))
        {
            sb.Append($"<p style=\"font-size:13px;background:#f8fafc;padding:10px 12px;border-radius:8px;\"><strong>{WebUtility.HtmlEncode(_localizer["CustomerBooking:SpecialRequestsTitle"])}:</strong> {WebUtility.HtmlEncode(booking.SpecialRequests)}<br/><span style=\"color:#64748b;\">{WebUtility.HtmlEncode(_localizer["CustomerBooking:SpecialRequestsNotice"])}</span></p>");
        }

        if (!string.IsNullOrWhiteSpace(bookingDetailUrl))
        {
            sb.Append("<div style=\"margin:22px 0;\">");
            sb.Append($"<a href=\"{WebUtility.HtmlEncode(bookingDetailUrl)}\" style=\"display:inline-block;background:#990000;color:#ffffff;text-decoration:none;font-weight:600;font-size:14px;padding:12px 22px;border-radius:8px;\">{WebUtility.HtmlEncode(_localizer["CustomerEmail:ViewBookingCta"])}</a>");
            sb.Append("</div>");
        }

        sb.Append("<p style=\"font-size:12px;color:#64748b;margin-bottom:0;\">© Booking Hotel</p>");
        sb.Append("</div></div></body></html>");

        return (subject, sb.ToString());
    }
}
