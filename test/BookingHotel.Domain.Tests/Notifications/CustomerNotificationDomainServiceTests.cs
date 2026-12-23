using System;
using System.Collections.Generic;
using System.Linq;
using BookingHotel.Bookings;
using BookingHotel.Notifications;
using Shouldly;
using Xunit;

namespace BookingHotel.Domain.Tests.Notifications;

public class CustomerNotificationDomainServiceTests
{
    private readonly CustomerNotificationDomainService _service = new();

    [Fact]
    public void MarkAsRead_Should_Be_Idempotent_And_Preserve_First_ReadAt()
    {
        var firstTime = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
        var secondTime = firstTime.AddMinutes(15);

        var entity = new CustomerNotification(
            Guid.NewGuid(),
            Guid.NewGuid(),
            CustomerNotificationCategory.Booking,
            CustomerNotificationEventType.BookingConfirmedCreated,
            CustomerNotificationSeverity.Info,
            "CustomerNotification:Title:BookingConfirmedCreated",
            "CustomerNotification:Message:BookingConfirmedCreated",
            "{}");

        entity.IsRead.ShouldBeFalse();
        entity.ReadAt.ShouldBeNull();

        entity.MarkAsRead(firstTime).ShouldBeTrue();
        entity.IsRead.ShouldBeTrue();
        entity.ReadAt.ShouldBe(firstTime);

        entity.MarkAsRead(secondTime).ShouldBeFalse();
        entity.ReadAt.ShouldBe(firstTime);
    }

    [Fact]
    public void SanitizeParameters_Should_Strip_Internal_Staff_Fields()
    {
        var raw = new Dictionary<string, string>
        {
            ["bookingCode"] = "BK-20261208-0001",
            ["hotelName"] = "Booking Hotel Sai Gon",
            ["internalNotes"] = "VIP guest — do not expose",
            ["staffName"] = "Nguyen Van A",
            ["waiverReason"] = "Manager approved silently",
            ["approvalTicketId"] = Guid.NewGuid().ToString()
        };

        var sanitized = _service.SanitizeParameters(raw);

        sanitized.Keys.ShouldContain("bookingCode");
        sanitized.Keys.ShouldContain("hotelName");
        sanitized.Keys.ShouldNotContain("internalNotes");
        sanitized.Keys.ShouldNotContain("staffName");
        sanitized.Keys.ShouldNotContain("waiverReason");
        sanitized.Keys.ShouldNotContain("approvalTicketId");
    }

    [Fact]
    public void GetMetadata_Should_Cover_All_25_Canonical_EventTypes()
    {
        var allEvents = Enum.GetValues<CustomerNotificationEventType>();
        allEvents.Length.ShouldBe(25);

        foreach (var evt in allEvents)
        {
            var meta = _service.GetMetadata(evt);
            meta.TitleKey.ShouldStartWith("CustomerNotification:Title:");
            meta.MessageKey.ShouldStartWith("CustomerNotification:Message:");
        }
    }

    [Fact]
    public void FormatTemplate_Should_Replace_Named_Placeholders_CaseInsensitively()
    {
        var json = "{\"bookingCode\":\"BK-100\",\"hotelName\":\"Booking Hotel Da Nang\",\"amount\":\"1.200.000 ₫\"}";
        var formatted = CustomerNotificationDomainService.FormatTemplate(
            "Đơn {bookingCode} tại {hotelName} cần thanh toán {amount}.",
            json);

        formatted.ShouldBe("Đơn BK-100 tại Booking Hotel Da Nang cần thanh toán 1.200.000 ₫.");
    }

    [Fact]
    public void FormatTemplate_Should_Format_Dates_As_DDMMYYYY_In_VI_And_MMDDYYYY_In_EN()
    {
        var json = "{\"checkInDate\":\"08/12/2026\",\"effectiveCheckOutTime\":\"14:00 10/12/2026\"}";
        var vi = CustomerNotificationDomainService.FormatTemplate(
            "In {checkInDate}, out {effectiveCheckOutTime}",
            json,
            new System.Globalization.CultureInfo("vi"));
        var en = CustomerNotificationDomainService.FormatTemplate(
            "In {checkInDate}, out {effectiveCheckOutTime}",
            json,
            new System.Globalization.CultureInfo("en"));

        vi.ShouldBe("In 08/12/2026, out 14:00 10/12/2026");
        en.ShouldBe("In 12/08/2026, out 14:00 12/10/2026");
    }

    [Fact]
    public void EvaluateReminders_Should_Emit_All_Three_Reminder_Types_Within_Windows()
    {
        var userId = Guid.NewGuid();
        var hotelId = Guid.NewGuid();
        // 2026-12-08 03:30 UTC == 2026-12-08 10:30 in SE Asia Standard Time (+07:00)
        var utcNow = new DateTime(2026, 12, 8, 3, 30, 0, DateTimeKind.Utc);

        var snapshots = new List<CustomerNotificationReminderBookingSnapshot>
        {
            // #401: PendingPayment expiring in 20 minutes (<= 30m)
            new(
                BookingId: Guid.NewGuid(),
                BookingCode: "BK-PAY-01",
                CustomerUserId: userId,
                HotelTenantId: null,
                HotelId: hotelId,
                HotelName: "Booking Hotel Ha Noi",
                HotelTimeZoneId: "SE Asia Standard Time",
                StandardCheckInTime: new TimeSpan(14, 0, 0),
                StandardCheckOutTime: new TimeSpan(12, 0, 0),
                BookingStatus: BookingStatus.PendingPayment,
                CheckInDate: new DateTime(2026, 12, 10),
                CheckOutDate: new DateTime(2026, 12, 12),
                PaymentExpiresAtUtc: utcNow.AddMinutes(20),
                ExpectedPaymentAmount: 1500000m,
                ApprovedLateCheckOutTime: null,
                RoomNumbers: null),

            // #402: Confirmed check-in today at 14:00 local (3.5 hours away <= 24h)
            new(
                BookingId: Guid.NewGuid(),
                BookingCode: "BK-IN-01",
                CustomerUserId: userId,
                HotelTenantId: null,
                HotelId: hotelId,
                HotelName: "Booking Hotel Ha Noi",
                HotelTimeZoneId: "SE Asia Standard Time",
                StandardCheckInTime: new TimeSpan(14, 0, 0),
                StandardCheckOutTime: new TimeSpan(12, 0, 0),
                BookingStatus: BookingStatus.Confirmed,
                CheckInDate: new DateTime(2026, 12, 8),
                CheckOutDate: new DateTime(2026, 12, 10),
                PaymentExpiresAtUtc: null,
                ExpectedPaymentAmount: 0m,
                ApprovedLateCheckOutTime: null,
                RoomNumbers: null),

            // #403: CheckedIn check-out today at 12:00 local (1.5 hours away <= 2h)
            new(
                BookingId: Guid.NewGuid(),
                BookingCode: "BK-OUT-01",
                CustomerUserId: userId,
                HotelTenantId: null,
                HotelId: hotelId,
                HotelName: "Booking Hotel Ha Noi",
                HotelTimeZoneId: "SE Asia Standard Time",
                StandardCheckInTime: new TimeSpan(14, 0, 0),
                StandardCheckOutTime: new TimeSpan(12, 0, 0),
                BookingStatus: BookingStatus.CheckedIn,
                CheckInDate: new DateTime(2026, 12, 6),
                CheckOutDate: new DateTime(2026, 12, 8),
                PaymentExpiresAtUtc: null,
                ExpectedPaymentAmount: 0m,
                ApprovedLateCheckOutTime: null,
                RoomNumbers: "201")
        };

        var reminders = _service.EvaluateReminders(snapshots, utcNow);

        reminders.Count.ShouldBe(3);
        reminders.ShouldContain(r => r.EventType == CustomerNotificationEventType.ReminderPaymentExpiringSoon && r.BookingCode == "BK-PAY-01");
        reminders.ShouldContain(r => r.EventType == CustomerNotificationEventType.ReminderUpcomingCheckIn && r.BookingCode == "BK-IN-01");
        reminders.ShouldContain(r => r.EventType == CustomerNotificationEventType.ReminderUpcomingCheckOut && r.BookingCode == "BK-OUT-01");
    }

    [Fact]
    public void EvaluateReminders_Should_Use_New_DedupKey_After_LateCheckOut_Approval()
    {
        var bookingId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var hotelId = Guid.NewGuid();

        // Standard checkout 12:00 local -> at 10:30 local (03:30 UTC), triggers standard reminder
        var standardNowUtc = new DateTime(2026, 12, 8, 3, 30, 0, DateTimeKind.Utc);
        var standardSnapshot = new CustomerNotificationReminderBookingSnapshot(
            bookingId, "BK-LATE-01", userId, null, hotelId, "Booking Hotel", "SE Asia Standard Time",
            new TimeSpan(14, 0, 0), new TimeSpan(12, 0, 0), BookingStatus.CheckedIn,
            new DateTime(2026, 12, 6), new DateTime(2026, 12, 8), null, 0m, null, "305");

        var firstReminders = _service.EvaluateReminders(new[] { standardSnapshot }, standardNowUtc);
        firstReminders.Count.ShouldBe(1);

        // Late checkout approved until 16:00 local -> at 14:30 local (07:30 UTC), triggers NEW reminder with distinct DedupKey (EC-07)
        var lateNowUtc = new DateTime(2026, 12, 8, 7, 30, 0, DateTimeKind.Utc);
        var lateSnapshot = standardSnapshot with { ApprovedLateCheckOutTime = new TimeSpan(16, 0, 0) };

        var secondReminders = _service.EvaluateReminders(new[] { lateSnapshot }, lateNowUtc);
        secondReminders.Count.ShouldBe(1);
        secondReminders[0].DeduplicationKey.ShouldNotBe(firstReminders[0].DeduplicationKey);
    }

    [Fact]
    public void EvaluateReminders_Should_Skip_Cancelled_And_Completed_Bookings()
    {
        var userId = Guid.NewGuid();
        var hotelId = Guid.NewGuid();
        var utcNow = new DateTime(2026, 12, 8, 3, 30, 0, DateTimeKind.Utc);

        var snapshots = new List<CustomerNotificationReminderBookingSnapshot>
        {
            new(Guid.NewGuid(), "BK-CAN", userId, null, hotelId, "Booking Hotel", "SE Asia Standard Time",
                new TimeSpan(14, 0, 0), new TimeSpan(12, 0, 0), BookingStatus.Cancelled,
                new DateTime(2026, 12, 8), new DateTime(2026, 12, 10), utcNow.AddMinutes(10), 1000000m, null, null),
            new(Guid.NewGuid(), "BK-DONE", userId, null, hotelId, "Booking Hotel", "SE Asia Standard Time",
                new TimeSpan(14, 0, 0), new TimeSpan(12, 0, 0), BookingStatus.Completed,
                new DateTime(2026, 12, 6), new DateTime(2026, 12, 8), null, 0m, null, "101")
        };

        var reminders = _service.EvaluateReminders(snapshots, utcNow);
        reminders.ShouldBeEmpty();
    }
}
