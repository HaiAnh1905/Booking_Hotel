using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Folios.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.Folios;

public interface IManagerExtraServiceAppService : IApplicationService
{
    Task<List<HotelExtraServiceDto>> GetListAsync(GetManagerExtraServicesInput input);
    Task<HotelExtraServiceDto> CreateAsync(CreateUpdateHotelExtraServiceDto input);
    Task<HotelExtraServiceDto> UpdateAsync(Guid id, CreateUpdateHotelExtraServiceDto input);
    Task<HotelExtraServiceDto> ToggleActiveAsync(Guid id, Guid hotelId);
}
