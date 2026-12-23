using System;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Manager.Promotions;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace BookingHotel.HttpApi.Controllers.Manager;

[RemoteService(Name = "ManagerPromotion")]
[Area("app")]
[Route("api/app/manager/promotions")]
public class ManagerPromotionController : BookingHotelController, IManagerPromotionAppService
{
    private readonly IManagerPromotionAppService _promotionAppService;

    public ManagerPromotionController(IManagerPromotionAppService promotionAppService)
    {
        _promotionAppService = promotionAppService;
    }

    [HttpGet]
    public Task<ManagerPromotionListResultDto> GetListAsync([FromQuery] GetManagerPromotionsInput input)
    {
        return _promotionAppService.GetListAsync(input);
    }

    [HttpGet("{id:guid}")]
    public Task<ManagerPromotionDto> GetAsync(Guid id)
    {
        return _promotionAppService.GetAsync(id);
    }

    [HttpGet("scope-options")]
    public Task<PromotionScopeOptionsDto> GetScopeOptionsAsync([FromQuery] Guid hotelId)
    {
        return _promotionAppService.GetScopeOptionsAsync(hotelId);
    }

    [HttpPost]
    public Task<ManagerPromotionDto> CreateAsync([FromBody] CreateUpdatePromotionDto input)
    {
        return _promotionAppService.CreateAsync(input);
    }

    [HttpPut("{id:guid}")]
    public Task<ManagerPromotionDto> UpdateAsync(Guid id, [FromBody] CreateUpdatePromotionDto input)
    {
        return _promotionAppService.UpdateAsync(id, input);
    }

    [HttpPost("{id:guid}/toggle-active")]
    public Task<ManagerPromotionDto> ToggleActiveAsync(Guid id)
    {
        return _promotionAppService.ToggleActiveAsync(id);
    }

    [HttpDelete("{id:guid}")]
    public Task DeleteAsync(Guid id)
    {
        return _promotionAppService.DeleteAsync(id);
    }
}
