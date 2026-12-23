using System;
using System.Linq;
using BookingHotel.Bookings;
using BookingHotel.Notifications;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Domain.Tests.Notifications;

public class CustomerEmailDomainServiceTests
{
    private readonly CustomerEmailDomainService _service = new();

    [Fact]
    public void IsEmailEligible_Should_Enable_Exactly_22_Critical_Events_And_Exclude_3()
    {
        var allEvents = Enum.GetValues<CustomerNotificationEventType>();
        allEvents.Length.ShouldBe(25);

        var eligibleCount = allEvents.Count(e => _service.IsEmailEligible(e));
        eligibleCount.ShouldBe(22);

        _service.IsEmailEligible(CustomerNotificationEventType.OnlinePaymentFailed).ShouldBeFalse();
        _service.IsEmailEligible(CustomerNotificationEventType.CheckedInStandard).ShouldBeFalse();
        _service.IsEmailEligible(CustomerNotificationEventType.ReviewRepliedByHotel).ShouldBeFalse();

        _service.IsEmailEligible(CustomerNotificationEventType.BookingConfirmedCreated).ShouldBeTrue();
        _service.IsEmailEligible(CustomerNotificationEventType.OnlinePaymentSucceeded).ShouldBeTrue();
        _service.IsEmailEligible(CustomerNotificationEventType.StayExtended).ShouldBeTrue();
        _service.IsEmailEligible(CustomerNotificationEventType.ReminderPaymentExpiringSoon).ShouldBeTrue();
    }

    [Theory]
    [InlineData("guest@example.com", true)]
    [InlineData("user.name+tag@domain.vn", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("not-an-email", false)]
    [InlineData("missing@", false)]
    public void IsValidEmail_Should_Validate_Email_Format(string email, bool expected)
    {
        CustomerEmailDomainService.IsValidEmail(email).ShouldBe(expected);
    }

    [Fact]
    public void MarkRetryOrFailed_Should_Backoff_1m_5m_15m_And_Fail_After_3_Attempts()
    {
        var t0 = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
        var log = new CustomerEmailLog(
            Guid.NewGuid(),
            "guest@example.com",
            CustomerNotificationEventType.StayExtended,
            "vi",
            "[Booking Hotel] Gia hạn lưu trú",
            "<p>Body</p>",
            t0);

        log.Status.ShouldBe(CustomerEmailDeliveryStatus.Pending);
        log.RetryCount.ShouldBe(0);

        // Attempt 1 fails -> RetryCount = 1, NextAttemptAt = +1m
        log.MarkRetryOrFailed("SMTP timeout 1", t0);
        log.Status.ShouldBe(CustomerEmailDeliveryStatus.Pending);
        log.RetryCount.ShouldBe(1);
        log.NextAttemptAt.ShouldBe(t0.AddMinutes(1));

        // Attempt 2 fails -> RetryCount = 2, NextAttemptAt = +5m
        var t1 = t0.AddMinutes(1);
        log.MarkRetryOrFailed("SMTP timeout 2", t1);
        log.Status.ShouldBe(CustomerEmailDeliveryStatus.Pending);
        log.RetryCount.ShouldBe(2);
        log.NextAttemptAt.ShouldBe(t1.AddMinutes(5));

        // Attempt 3 fails -> Failed permanently
        var t2 = t1.AddMinutes(5);
        log.MarkRetryOrFailed("SMTP auth rejected", t2);
        log.Status.ShouldBe(CustomerEmailDeliveryStatus.Failed);
        log.RetryCount.ShouldBe(3);
        log.NextAttemptAt.ShouldBeNull();
        log.LastError.ShouldBe("SMTP auth rejected");

        // Admin manual resend -> resets to Pending
        var t3 = t2.AddMinutes(10);
        log.ResetForResend(t3);
        log.Status.ShouldBe(CustomerEmailDeliveryStatus.Pending);
        log.RetryCount.ShouldBe(0);
        log.NextAttemptAt.ShouldBe(t3);
        log.LastError.ShouldBeNull();
    }

    [Fact]
    public void ResetForResend_Should_Throw_When_Log_Is_Not_Failed()
    {
        var now = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
        var log = new CustomerEmailLog(
            Guid.NewGuid(),
            "guest@example.com",
            CustomerNotificationEventType.OnlinePaymentSucceeded,
            "en",
            "[Booking Hotel] Payment OK",
            "<p>Paid</p>",
            now);
        log.MarkSent(now);

        Should.Throw<BusinessException>(() => log.ResetForResend(now.AddMinutes(1)))
            .Code.ShouldBe("BookingHotel:EmailLogNotFailed");
    }

    [Fact]
    public void ShouldSkipStaleReminder_Should_Detect_Changed_Booking_Status()
    {
        CustomerEmailDomainService.ShouldSkipStaleReminder(
            CustomerNotificationEventType.ReminderPaymentExpiringSoon,
            BookingStatus.PendingPayment).ShouldBeFalse();

        CustomerEmailDomainService.ShouldSkipStaleReminder(
            CustomerNotificationEventType.ReminderPaymentExpiringSoon,
            BookingStatus.Confirmed).ShouldBeTrue();

        CustomerEmailDomainService.ShouldSkipStaleReminder(
            CustomerNotificationEventType.ReminderUpcomingCheckIn,
            BookingStatus.Cancelled).ShouldBeTrue();

        CustomerEmailDomainService.ShouldSkipStaleReminder(
            CustomerNotificationEventType.ReminderUpcomingCheckOut,
            BookingStatus.Completed).ShouldBeTrue();
    }
}
