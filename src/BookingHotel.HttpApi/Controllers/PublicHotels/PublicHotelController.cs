using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.PublicHotels;
using BookingHotel.PublicHotels.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace BookingHotel.HttpApi.Controllers.PublicHotels;

[RemoteService(Name = "PublicHotels")]
[Area("app")]
[Route("api/app/public/hotels")]
[AllowAnonymous]
public class PublicHotelController : BookingHotelController, IPublicHotelAppService
{
    private readonly IPublicHotelAppService _service;

    public PublicHotelController(IPublicHotelAppService service)
    {
        _service = service;
    }

    [HttpGet("featured")]
    public Task<PublicFeaturedHotelsDto> GetFeaturedAsync([FromQuery] int maxCount = 6, [FromQuery] string? city = null)
    {
        return _service.GetFeaturedAsync(maxCount, city);
    }

    [HttpGet("cities")]
    public Task<List<string>> GetCitiesAsync()
    {
        return _service.GetCitiesAsync();
    }

    [HttpGet]
    public Task<PublicHotelListResultDto> GetListAsync([FromQuery] GetPublicHotelsInput input)
    {
        return _service.GetListAsync(input);
    }

    [HttpGet("{id:guid}")]
    public Task<PublicHotelDetailDto> GetDetailAsync(Guid id, [FromQuery] GetPublicHotelDetailInput input)
    {
        return _service.GetDetailAsync(id, input);
    }

    [HttpGet("{id:guid}/verify-selection")]
    public Task<PublicRateSelectionVerificationDto> VerifySelectionAsync(Guid id, [FromQuery] VerifyPublicRateSelectionInput input)
    {
        return _service.VerifySelectionAsync(id, input);
    }
}
