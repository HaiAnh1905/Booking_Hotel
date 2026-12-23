using System;
using System.Collections.Generic;
using BookingHotel.Notifications;
using Shouldly;
using Xunit;

namespace BookingHotel.Domain.Tests.Notifications;

public class StaffNotificationDomainServiceTests
{
    private readonly StaffNotificationDomainService _service = new();

    [Fact]
    public void Should_Build_Notification_With_Default_Keys_And_Strip_Sensitive_Parameters()
    {
        var hotelId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var entity = _service.BuildNotification(Guid.NewGuid(), new StaffNotificationPublishRequest
        {
            TargetRole = StaffNotificationTargetRole.HotelManager,
            TenantId = tenantId,
            HotelId = hotelId,
            Category = StaffNotificationCategory.Approval,
            EventType = StaffNotificationEventType.ApprovalTicketCreated,
            Severity = StaffNotificationSeverity.Urgent,
            Parameters = new Dictionary<string, string?>
            {
                ["staffName"] = "Lễ tân A",
                ["password"] = "SHOULD_BE_STRIPPED",
                ["refreshToken"] = "SECRET_TOKEN"
            },
            ActionUrl = "/manager/approvals",
            DeduplicationKey = "approval-created:123"
        });

        entity.TitleKey.ShouldBe("StaffNotif:Title:ApprovalTicketCreated");
        entity.MessageKey.ShouldBe("StaffNotif:Msg:ApprovalTicketCreated");
        entity.HotelId.ShouldBe(hotelId);
        entity.TenantId.ShouldBe(tenantId);
        var parsed = _service.ParseParameters(entity.ParametersJson);
        parsed["staffName"].ShouldBe("Lễ tân A");
        entity.ParametersJson.ShouldNotContain("SHOULD_BE_STRIPPED");
        entity.ParametersJson.ShouldNotContain("SECRET_TOKEN");
    }

    [Fact]
    public void Should_Force_Null_TenantId_For_SystemAdmin_Notifications()
    {
        var entity = _service.BuildNotification(Guid.NewGuid(), new StaffNotificationPublishRequest
        {
            TargetRole = StaffNotificationTargetRole.SystemAdmin,
            TenantId = Guid.NewGuid(),
            Category = StaffNotificationCategory.SystemInfrastructure,
            EventType = StaffNotificationEventType.EmailDeliveryFailed,
            Severity = StaffNotificationSeverity.Urgent
        });

        entity.TenantId.ShouldBeNull();
        entity.TargetRole.ShouldBe(StaffNotificationTargetRole.SystemAdmin);
    }

    [Fact]
    public void Should_Require_HotelId_For_HotelManager_And_Receptionist()
    {
        Should.Throw<ArgumentException>(() =>
            _service.BuildNotification(Guid.NewGuid(), new StaffNotificationPublishRequest
            {
                TargetRole = StaffNotificationTargetRole.Receptionist,
                Category = StaffNotificationCategory.Booking,
                EventType = StaffNotificationEventType.NewBookingReceived
            }));
    }

    [Fact]
    public void Should_Format_Localized_Template_Case_Insensitively()
    {
        var parsed = _service.ParseParameters("{\"bookingCode\":\"BK-001\",\"guestName\":\"An\"}");
        var formatted = _service.FormatTemplate("Đơn #{BookingCode} của {guestName}", parsed);
        formatted.ShouldBe("Đơn #BK-001 của An");
    }
}
