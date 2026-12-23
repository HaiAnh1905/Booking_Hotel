using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace BookingHotel.Realtime;

public class RealtimeScopeAuthorizer : IRealtimeScopeAuthorizer, ITransientDependency
{
    private readonly ICurrentUser _currentUser;
    private readonly ICurrentTenant _currentTenant;
    private readonly IDataFilter _dataFilter;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<UserHotelAssignment, Guid> _assignmentRepository;

    public RealtimeScopeAuthorizer(
        ICurrentUser currentUser,
        ICurrentTenant currentTenant,
        IDataFilter dataFilter,
        IUnitOfWorkManager unitOfWorkManager,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<UserHotelAssignment, Guid> assignmentRepository)
    {
        _currentUser = currentUser;
        _currentTenant = currentTenant;
        _dataFilter = dataFilter;
        _unitOfWorkManager = unitOfWorkManager;
        _hotelRepository = hotelRepository;
        _assignmentRepository = assignmentRepository;
    }

    public async Task<RealtimeScopeAuthorizationResult> AuthorizeHotelScopeAsync(Guid hotelId)
    {
        if (hotelId == Guid.Empty || !_currentUser.Id.HasValue || _currentUser.Id.Value == Guid.Empty)
        {
            return new RealtimeScopeAuthorizationResult { IsAuthorized = false };
        }

        using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false);

        var userId = _currentUser.Id.Value;
        var isHost = !_currentTenant.Id.HasValue;
        var isHostSystemAdmin = isHost && (_currentUser.IsInRole("SystemAdmin") || _currentUser.IsInRole("admin"));
        var isTenantAdmin = !isHost && (_currentUser.IsInRole("TenantAdmin") || _currentUser.IsInRole("admin"));
        var isHotelManager = _currentUser.IsInRole("HotelManager");
        var isReceptionist = _currentUser.IsInRole("Receptionist");

        Hotel? hotel;
        if (isHostSystemAdmin)
        {
            using (_dataFilter.Disable<IMultiTenant>())
            {
                hotel = await _hotelRepository.FindAsync(hotelId);
            }
        }
        else
        {
            hotel = await _hotelRepository.FindAsync(hotelId);
        }

        if (hotel == null)
        {
            return new RealtimeScopeAuthorizationResult { IsAuthorized = false };
        }

        if (!isHostSystemAdmin && hotel.TenantId != _currentTenant.Id)
        {
            return new RealtimeScopeAuthorizationResult { IsAuthorized = false };
        }

        var roles = new List<string>();
        if (isHostSystemAdmin || isTenantAdmin)
        {
            roles.Add("HotelManager");
            roles.Add("Receptionist");
            return new RealtimeScopeAuthorizationResult
            {
                IsAuthorized = true,
                HotelTenantId = hotel.TenantId,
                AuthorizedHotelRoles = roles
            };
        }

        var hasAssignment = await _assignmentRepository.AnyAsync(a => a.UserId == userId && a.HotelId == hotelId);
        if (!hasAssignment)
        {
            return new RealtimeScopeAuthorizationResult { IsAuthorized = false };
        }

        if (isHotelManager)
        {
            roles.Add("HotelManager");
            roles.Add("Receptionist");
        }
        else if (isReceptionist)
        {
            roles.Add("Receptionist");
        }

        if (roles.Count == 0)
        {
            return new RealtimeScopeAuthorizationResult { IsAuthorized = false };
        }

        return new RealtimeScopeAuthorizationResult
        {
            IsAuthorized = true,
            HotelTenantId = hotel.TenantId,
            AuthorizedHotelRoles = roles
        };
    }
}
