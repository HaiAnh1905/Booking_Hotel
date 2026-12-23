using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Localization;
using BookingHotel.Realtime;
using Volo.Abp.Application.Services;

namespace BookingHotel;

/* Inherit your application services from this class.
 */
public abstract class BookingHotelAppService : ApplicationService
{
    protected IRealtimeEventPublisher? RealtimePublisher =>
        LazyServiceProvider?.LazyGetService<IRealtimeEventPublisher>();

    protected BookingHotelAppService()
    {
        LocalizationResource = typeof(BookingHotelResource);
    }

    protected Task PublishHotelRealtimeAsync(
        Guid hotelId,
        RealtimeEventType eventType,
        string module,
        Guid? entityId = null,
        string? action = null,
        Dictionary<string, string>? metadata = null,
        bool includeTenant = false)
    {
        if (RealtimePublisher == null || hotelId == Guid.Empty)
        {
            return Task.CompletedTask;
        }

        var groups = new List<string> { RealtimeGroupNames.Hotel(hotelId) };
        if (includeTenant && CurrentTenant.Id.HasValue)
        {
            groups.Add(RealtimeGroupNames.Tenant(CurrentTenant.Id.Value));
        }

        return RealtimePublisher.PublishAsync(
            groups,
            new RealtimeEventMessage
            {
                EventType = eventType,
                Module = module,
                TenantId = CurrentTenant.Id,
                HotelId = hotelId,
                EntityId = entityId,
                ActorUserId = CurrentUser.Id,
                Action = action,
                Metadata = metadata ?? new Dictionary<string, string>()
            });
    }

    protected Task PublishTenantRealtimeAsync(
        RealtimeEventType eventType,
        string module,
        Guid? entityId = null,
        string? action = null,
        Dictionary<string, string>? metadata = null,
        bool includeHost = false)
    {
        if (RealtimePublisher == null)
        {
            return Task.CompletedTask;
        }

        var groups = new List<string>();
        if (CurrentTenant.Id.HasValue)
        {
            groups.Add(RealtimeGroupNames.Tenant(CurrentTenant.Id.Value));
        }
        if (includeHost || !CurrentTenant.Id.HasValue)
        {
            groups.Add(RealtimeGroupNames.Host);
        }

        if (groups.Count == 0)
        {
            return Task.CompletedTask;
        }

        return RealtimePublisher.PublishAsync(
            groups,
            new RealtimeEventMessage
            {
                EventType = eventType,
                Module = module,
                TenantId = CurrentTenant.Id,
                EntityId = entityId,
                ActorUserId = CurrentUser.Id,
                Action = action,
                Metadata = metadata ?? new Dictionary<string, string>()
            });
    }

    protected Task PublishStaffRealtimeAsync(
        Guid targetUserId,
        RealtimeEventType eventType,
        string? action = null,
        Dictionary<string, string>? metadata = null)
    {
        if (RealtimePublisher == null)
        {
            return Task.CompletedTask;
        }

        var groups = new List<string>();
        if (targetUserId != Guid.Empty)
        {
            groups.Add(RealtimeGroupNames.User(targetUserId));
        }
        if (CurrentTenant.Id.HasValue)
        {
            groups.Add(RealtimeGroupNames.Tenant(CurrentTenant.Id.Value));
        }
        groups.Add(RealtimeGroupNames.Host);

        return RealtimePublisher.PublishAsync(
            groups,
            new RealtimeEventMessage
            {
                EventType = eventType,
                Module = RealtimeModules.Staff,
                TenantId = CurrentTenant.Id,
                EntityId = targetUserId,
                ActorUserId = CurrentUser.Id,
                Action = action,
                Metadata = metadata ?? new Dictionary<string, string>()
            });
    }
}
