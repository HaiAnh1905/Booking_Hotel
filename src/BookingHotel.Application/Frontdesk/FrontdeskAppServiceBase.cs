using System;
using System.Threading.Tasks;
using BookingHotel.Identity;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Frontdesk;

public abstract class FrontdeskAppServiceBase : HotelScopedAppServiceBase
{
    protected FrontdeskAppServiceBase(IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository)
        : base(userHotelAssignmentRepository)
    {
    }

    protected virtual Task CheckFrontdeskHotelAccessAsync(Guid hotelId)
        => CheckHotelAccessAsync(hotelId);
}
