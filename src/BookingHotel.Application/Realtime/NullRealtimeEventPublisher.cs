using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace BookingHotel.Realtime;

[Dependency(TryRegister = true)]
public class NullRealtimeEventPublisher : IRealtimeEventPublisher, ITransientDependency
{
    public Task PublishAsync(IEnumerable<string> groupNames, RealtimeEventMessage message) => Task.CompletedTask;

    public Task PublishToHostAsync(RealtimeEventMessage message) => Task.CompletedTask;

    public Task PublishToTenantAsync(Guid tenantId, RealtimeEventMessage message) => Task.CompletedTask;

    public Task PublishToRoleInTenantAsync(string role, Guid tenantId, RealtimeEventMessage message) => Task.CompletedTask;

    public Task PublishToHotelAsync(Guid hotelId, RealtimeEventMessage message) => Task.CompletedTask;

    public Task PublishToRoleInHotelAsync(string role, Guid hotelId, RealtimeEventMessage message) => Task.CompletedTask;

    public Task PublishToUserAsync(Guid userId, RealtimeEventMessage message) => Task.CompletedTask;
}
