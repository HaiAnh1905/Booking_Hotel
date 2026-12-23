using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Uow;

namespace BookingHotel.HttpApi.Realtime;

public class SignalRRealtimeEventPublisher : IRealtimeEventPublisher, ITransientDependency
{
    private readonly IHubContext<BookingHotelRealtimeHub> _hubContext;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILogger<SignalRRealtimeEventPublisher> _logger;

    public SignalRRealtimeEventPublisher(
        IHubContext<BookingHotelRealtimeHub> hubContext,
        IUnitOfWorkManager unitOfWorkManager,
        ILogger<SignalRRealtimeEventPublisher> logger)
    {
        _hubContext = hubContext;
        _unitOfWorkManager = unitOfWorkManager;
        _logger = logger;
    }

    public Task PublishAsync(IEnumerable<string> groupNames, RealtimeEventMessage message)
    {
        var distinctGroups = groupNames
            .Where(g => !string.IsNullOrWhiteSpace(g))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (distinctGroups.Count == 0 || message == null)
        {
            return Task.CompletedTask;
        }

        if (message.OccurredAtUtc == default)
        {
            message.OccurredAtUtc = DateTime.UtcNow;
        }

        var currentUow = _unitOfWorkManager.Current;
        if (currentUow != null && !currentUow.IsCompleted && !currentUow.IsDisposed)
        {
            currentUow.OnCompleted(() => DispatchSafeAsync(distinctGroups, message));
            return Task.CompletedTask;
        }

        return DispatchSafeAsync(distinctGroups, message);
    }

    public Task PublishToHostAsync(RealtimeEventMessage message) =>
        PublishAsync([RealtimeGroupNames.Host], message);

    public Task PublishToTenantAsync(Guid tenantId, RealtimeEventMessage message) =>
        tenantId == Guid.Empty ? Task.CompletedTask : PublishAsync([RealtimeGroupNames.Tenant(tenantId)], message);

    public Task PublishToRoleInTenantAsync(string role, Guid tenantId, RealtimeEventMessage message) =>
        tenantId == Guid.Empty ? Task.CompletedTask : PublishAsync([RealtimeGroupNames.RoleInTenant(role, tenantId)], message);

    public Task PublishToHotelAsync(Guid hotelId, RealtimeEventMessage message) =>
        hotelId == Guid.Empty ? Task.CompletedTask : PublishAsync([RealtimeGroupNames.Hotel(hotelId)], message);

    public Task PublishToRoleInHotelAsync(string role, Guid hotelId, RealtimeEventMessage message) =>
        hotelId == Guid.Empty ? Task.CompletedTask : PublishAsync([RealtimeGroupNames.RoleInHotel(role, hotelId)], message);

    public Task PublishToUserAsync(Guid userId, RealtimeEventMessage message) =>
        userId == Guid.Empty ? Task.CompletedTask : PublishAsync([RealtimeGroupNames.User(userId)], message);

    private async Task DispatchSafeAsync(IReadOnlyList<string> groupNames, RealtimeEventMessage message)
    {
        try
        {
            await _hubContext.Clients
                .Groups(groupNames)
                .SendAsync(BookingHotelRealtimeHub.ClientEventMethodName, message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "[RM-029] Failed to dispatch realtime event {EventType} ({Module}) to {GroupCount} group(s).",
                message.EventType,
                message.Module,
                groupNames.Count);
        }
    }
}
