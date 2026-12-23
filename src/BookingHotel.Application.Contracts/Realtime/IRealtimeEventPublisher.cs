using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BookingHotel.Realtime;

public interface IRealtimeEventPublisher
{
    Task PublishAsync(IEnumerable<string> groupNames, RealtimeEventMessage message);

    Task PublishToHostAsync(RealtimeEventMessage message);

    Task PublishToTenantAsync(Guid tenantId, RealtimeEventMessage message);

    Task PublishToRoleInTenantAsync(string role, Guid tenantId, RealtimeEventMessage message);

    Task PublishToHotelAsync(Guid hotelId, RealtimeEventMessage message);

    Task PublishToRoleInHotelAsync(string role, Guid hotelId, RealtimeEventMessage message);

    Task PublishToUserAsync(Guid userId, RealtimeEventMessage message);
}
