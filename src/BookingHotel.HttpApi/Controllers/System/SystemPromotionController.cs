using System;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.SystemPromotions;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace BookingHotel.HttpApi.Controllers.SystemPromotions;

[RemoteService(Name = "SystemPromotion")]
[Area("app")]
[Route("api/app/system/promotions")]
public class SystemPromotionController : BookingHotelController, ISystemPromotionAppService
{
    private readonly ISystemPromotionAppService _promotionAppService;

    public SystemPromotionController(ISystemPromotionAppService promotionAppService)
    {
        _promotionAppService = promotionAppService;
    }

    [HttpGet]
    public Task<SystemPromotionListResultDto> GetListAsync([FromQuery] GetSystemPromotionsInput input)
    {
        return _promotionAppService.GetListAsync(input);
    }

    [HttpGet("{id:guid}")]
    public Task<SystemPromotionDto> GetAsync(Guid id)
    {
        return _promotionAppService.GetAsync(id);
    }

    [HttpPost]
    public Task<SystemPromotionDto> CreateAsync([FromBody] CreateUpdateSystemPromotionDto input)
    {
        return _promotionAppService.CreateAsync(input);
    }

    [HttpPut("{id:guid}")]
    public Task<SystemPromotionDto> UpdateAsync(Guid id, [FromBody] CreateUpdateSystemPromotionDto input)
    {
        return _promotionAppService.UpdateAsync(id, input);
    }

    [HttpPost("{id:guid}/toggle-active")]
    public Task<SystemPromotionDto> ToggleActiveAsync(Guid id)
    {
        return _promotionAppService.ToggleActiveAsync(id);
    }

    [HttpDelete("{id:guid}")]
    public Task DeleteAsync(Guid id)
    {
        return _promotionAppService.DeleteAsync(id);
    }
}
