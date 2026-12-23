using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BookingHotel.Realtime;

public class RealtimeScopeAuthorizationResult
{
    public bool IsAuthorized { get; set; }

    public Guid? HotelTenantId { get; set; }

    public List<string> AuthorizedHotelRoles { get; set; } = new();
}

public interface IRealtimeScopeAuthorizer
{
    Task<RealtimeScopeAuthorizationResult> AuthorizeHotelScopeAsync(Guid hotelId);
}
