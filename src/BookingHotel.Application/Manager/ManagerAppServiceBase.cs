using System;
using System.Threading.Tasks;
using BookingHotel.Identity;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Manager;

public abstract class ManagerAppServiceBase : HotelScopedAppServiceBase
{
    protected ManagerAppServiceBase(IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository)
        : base(userHotelAssignmentRepository)
    {
    }

    protected virtual Task CheckHotelManagerAccessAsync(Guid hotelId)
        => CheckHotelAccessAsync(hotelId);
}
