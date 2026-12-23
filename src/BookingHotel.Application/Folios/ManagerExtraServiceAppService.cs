using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Folios.Dtos;
using BookingHotel.Identity;
using BookingHotel.Manager;
using BookingHotel.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Folios;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Hotels.Default)]
public class ManagerExtraServiceAppService : ManagerAppServiceBase, IManagerExtraServiceAppService
{
    private readonly IRepository<HotelExtraService, Guid> _serviceRepository;

    public ManagerExtraServiceAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<HotelExtraService, Guid> serviceRepository)
        : base(userHotelAssignmentRepository)
    {
        _serviceRepository = serviceRepository;
    }

    public async Task<List<HotelExtraServiceDto>> GetListAsync(GetManagerExtraServicesInput input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var query = await _serviceRepository.GetQueryableAsync();
        query = query.Where(x => x.HotelId == input.HotelId);

        if (input.Category.HasValue)
        {
            query = query.Where(x => x.Category == input.Category.Value);
        }

        if (input.IsActive.HasValue)
        {
            query = query.Where(x => x.IsActive == input.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(input.Keyword))
        {
            var kw = input.Keyword.Trim();
            query = query.Where(x => x.NameVi.Contains(kw) || x.NameEn.Contains(kw));
        }

        var list = await AsyncExecuter.ToListAsync(
            query.OrderBy(x => x.Category).ThenBy(x => x.NameVi));

        return list.Select(MapToDto).ToList();
    }

    public async Task<HotelExtraServiceDto> CreateAsync(CreateUpdateHotelExtraServiceDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var entity = new HotelExtraService(
            GuidGenerator.Create(),
            CurrentTenant.Id,
            input.HotelId,
            input.NameVi,
            input.NameEn,
            input.Category,
            input.UnitVi,
            input.UnitEn,
            input.UnitPrice,
            input.Description,
            input.IsActive);

        await _serviceRepository.InsertAsync(entity, autoSave: true);
        return MapToDto(entity);
    }

    public async Task<HotelExtraServiceDto> UpdateAsync(Guid id, CreateUpdateHotelExtraServiceDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var entity = await _serviceRepository.GetAsync(id);
        if (entity.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        entity.UpdateDetails(
            input.NameVi,
            input.NameEn,
            input.Category,
            input.UnitVi,
            input.UnitEn,
            input.UnitPrice,
            input.Description);
        entity.SetActive(input.IsActive);

        await _serviceRepository.UpdateAsync(entity, autoSave: true);
        return MapToDto(entity);
    }

    public async Task<HotelExtraServiceDto> ToggleActiveAsync(Guid id, Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var entity = await _serviceRepository.GetAsync(id);
        if (entity.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        entity.SetActive(!entity.IsActive);
        await _serviceRepository.UpdateAsync(entity, autoSave: true);
        return MapToDto(entity);
    }

    internal static HotelExtraServiceDto MapToDto(HotelExtraService x) => new()
    {
        Id = x.Id,
        HotelId = x.HotelId,
        NameVi = x.NameVi,
        NameEn = x.NameEn,
        Category = x.Category,
        UnitVi = x.UnitVi,
        UnitEn = x.UnitEn,
        UnitPrice = x.UnitPrice,
        Description = x.Description,
        IsActive = x.IsActive
    };
}
