using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Folios;
using BookingHotel.Folios.Dtos;
using BookingHotel.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;

namespace BookingHotel.Controllers.Folios;

[RemoteService(Name = "Default")]
[Area("app")]
[Route("api/app/manager/extra-services")]
[Authorize(BookingHotelPermissions.Hotels.Default)]
public class ManagerExtraServiceController : AbpControllerBase, IManagerExtraServiceAppService
{
    private readonly IManagerExtraServiceAppService _appService;

    public ManagerExtraServiceController(IManagerExtraServiceAppService appService)
    {
        _appService = appService;
    }

    [HttpGet]
    public Task<List<HotelExtraServiceDto>> GetListAsync([FromQuery] GetManagerExtraServicesInput input)
        => _appService.GetListAsync(input);

    [HttpPost]
    public Task<HotelExtraServiceDto> CreateAsync([FromBody] CreateUpdateHotelExtraServiceDto input)
        => _appService.CreateAsync(input);

    [HttpPut("{id:guid}")]
    public Task<HotelExtraServiceDto> UpdateAsync(Guid id, [FromBody] CreateUpdateHotelExtraServiceDto input)
        => _appService.UpdateAsync(id, input);

    [HttpPost("{id:guid}/toggle-active")]
    public Task<HotelExtraServiceDto> ToggleActiveAsync(Guid id, [FromQuery] Guid hotelId)
        => _appService.ToggleActiveAsync(id, hotelId);
}
