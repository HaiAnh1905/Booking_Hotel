using System;
using System.Threading.Tasks;
using BookingHotel.Identity;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace BookingHotel;

/// <summary>
/// Shared base class for hotel-scoped application services (Hotel Manager &amp; Frontdesk Receptionist).
/// Enforces active UserHotelAssignment scoping while permitting TenantAdmin chain-wide access.
/// </summary>
public abstract class HotelScopedAppServiceBase : BookingHotelAppService
{
    protected IRepository<UserHotelAssignment, Guid> UserHotelAssignmentRepository { get; }

    protected HotelScopedAppServiceBase(IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository)
    {
        UserHotelAssignmentRepository = userHotelAssignmentRepository;
    }

    protected virtual async Task CheckHotelAccessAsync(Guid hotelId)
    {
        if (CurrentUser.IsInRole(BookingHotelRoleConsts.TenantAdmin))
        {
            return;
        }

        var userId = CurrentUser.GetId();
        var hasAccess = await UserHotelAssignmentRepository.AnyAsync(x =>
            x.UserId == userId &&
            x.HotelId == hotelId &&
            x.IsActive &&
            x.UnassignedAt == null);

        if (!hasAccess)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden")
                .WithData("HotelId", hotelId)
                .WithData("UserId", userId);
        }
    }
}
