using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Promotions;
using BookingHotel.PublicPromotions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace BookingHotel.HttpApi.Controllers.PublicPromotions;

[RemoteService(Name = "CustomerPlatformPromotion")]
[Area("app")]
[Route("api/app/public/platform-promotions")]
public class CustomerPlatformPromotionController : BookingHotelController, ICustomerPlatformPromotionAppService
{
    private readonly ICustomerPlatformPromotionAppService _appService;

    public CustomerPlatformPromotionController(ICustomerPlatformPromotionAppService appService)
    {
        _appService = appService;
    }

    [HttpGet]
    [AllowAnonymous]
    public Task<List<PublicPlatformPromotionDto>> GetPublicListAsync([FromQuery] int? take = null)
    {
        return _appService.GetPublicListAsync(take);
    }

    [HttpPost("{platformPromotionId:guid}/claim")]
    [Authorize]
    public Task<ClaimPlatformPromotionResultDto> ClaimAsync(Guid platformPromotionId)
    {
        return _appService.ClaimAsync(platformPromotionId);
    }

    [HttpGet("my-wallet")]
    [Authorize]
    public Task<CustomerVoucherWalletDto> GetMyWalletAsync([FromQuery] CustomerWalletVoucherStatus? status = null)
    {
        return _appService.GetMyWalletAsync(status);
    }
}
