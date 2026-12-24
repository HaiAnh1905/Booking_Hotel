using System;
using System.Threading.Tasks;
using BookingHotel.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;

namespace BookingHotel.HttpApi.Realtime;

[Authorize]
public class BookingHotelRealtimeHub : Hub
{
    public const string ClientEventMethodName = "RealtimeEvent";

    private readonly ICurrentUser _currentUser;
    private readonly ICurrentTenant _currentTenant;
    private readonly IRealtimeScopeAuthorizer _scopeAuthorizer;
    private readonly ILogger<BookingHotelRealtimeHub> _logger;

    public BookingHotelRealtimeHub(
        ICurrentUser currentUser,
        ICurrentTenant currentTenant,
        IRealtimeScopeAuthorizer scopeAuthorizer,
        ILogger<BookingHotelRealtimeHub> logger)
    {
        _currentUser = currentUser;
        _currentTenant = currentTenant;
        _scopeAuthorizer = scopeAuthorizer;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        if (_currentUser.Id.HasValue && _currentUser.Id.Value != Guid.Empty)
        {
            var userId = _currentUser.Id.Value;
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroupNames.User(userId));

            var isHost = !_currentTenant.Id.HasValue;
            var isHostSystemAdmin = isHost && (_currentUser.IsInRole("SystemAdmin") || _currentUser.IsInRole("admin"));
            var isTenantAdmin = !isHost && (_currentUser.IsInRole("TenantAdmin") || _currentUser.IsInRole("admin"));

            if (isHostSystemAdmin)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroupNames.Host);
            }

            if (_currentTenant.Id.HasValue)
            {
                var tenantId = _currentTenant.Id.Value;
                await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroupNames.Tenant(tenantId));

                if (isTenantAdmin)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroupNames.RoleInTenant("TenantAdmin", tenantId));
                }
            }
        }

        await base.OnConnectedAsync();
    }

    public async Task<bool> JoinHotelScopeAsync(Guid hotelId)
    {
        var authResult = await _scopeAuthorizer.AuthorizeHotelScopeAsync(hotelId);
        if (!authResult.IsAuthorized)
        {
            _logger.LogWarning(
                "[RM-029] Denied JoinHotelScopeAsync for User={UserId}, Tenant={TenantId}, Hotel={HotelId}",
                _currentUser.Id,
                _currentTenant.Id,
                hotelId);
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroupNames.Hotel(hotelId));
        foreach (var role in authResult.AuthorizedHotelRoles)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroupNames.RoleInHotel(role, hotelId));
        }

        return true;
    }

    public async Task LeaveHotelScopeAsync(Guid hotelId)
    {
        if (hotelId == Guid.Empty)
        {
            return;
        }

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, RealtimeGroupNames.Hotel(hotelId));
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, RealtimeGroupNames.RoleInHotel("HotelManager", hotelId));
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, RealtimeGroupNames.RoleInHotel("Receptionist", hotelId));
    }

    /// <summary>
    /// RM-042 (F1): Nhóm công khai không chứa PII dành cho Khách hàng xem /hotels/:id
    /// chỉ nhận tín hiệu biến động tồn kho (RoomInventoryHoldChanged).
    /// </summary>
    public async Task<bool> JoinPublicHotelAvailabilityAsync(Guid hotelId)
    {
        if (hotelId == Guid.Empty)
        {
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroupNames.PublicHotel(hotelId));
        return true;
    }

    public async Task LeavePublicHotelAvailabilityAsync(Guid hotelId)
    {
        if (hotelId == Guid.Empty)
        {
            return;
        }

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, RealtimeGroupNames.PublicHotel(hotelId));
    }
}
