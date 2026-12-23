using System;
using BookingHotel.Realtime;
using Shouldly;
using Xunit;

namespace BookingHotel.Realtime;

public class RealtimeGroupNamesTests
{
    [Fact]
    public void GroupNames_Should_Format_Consistently_And_Lowercase_Roles()
    {
        var id = Guid.Parse("11111111-2222-3333-4444-555555555555");

        RealtimeGroupNames.Host.ShouldBe("host");
        RealtimeGroupNames.Tenant(id).ShouldBe($"tenant:{id:D}");
        RealtimeGroupNames.Hotel(id).ShouldBe($"hotel:{id:D}");
        RealtimeGroupNames.User(id).ShouldBe($"user:{id:D}");
        RealtimeGroupNames.RoleInTenant("TenantAdmin", id).ShouldBe($"role:tenantadmin:tenant:{id:D}");
        RealtimeGroupNames.RoleInHotel("HotelManager", id).ShouldBe($"role:hotelmanager:hotel:{id:D}");
        RealtimeGroupNames.RoleInHotel(" Receptionist ", id).ShouldBe($"role:receptionist:hotel:{id:D}");
    }

    [Fact]
    public void RealtimeEventMessage_Should_Default_Metadata_And_OccurredAtUtc()
    {
        var msg = new RealtimeEventMessage
        {
            EventType = RealtimeEventType.BookingCreated,
            Module = RealtimeModules.Bookings,
            HotelId = Guid.NewGuid()
        };

        msg.Metadata.ShouldNotBeNull();
        msg.OccurredAtUtc.ShouldNotBe(default);
        msg.EventType.ShouldBe(RealtimeEventType.BookingCreated);
        msg.Module.ShouldBe("Bookings");
    }
}
