using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.PublicHotels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace BookingHotel.HttpApi.Controllers.PublicHotels;

[RemoteService(Name = "CustomerFavoriteHotels")]
[Area("app")]
[Route("api/app/customer/favorite-hotels")]
[Authorize]
public class CustomerFavoriteHotelController : BookingHotelController, ICustomerFavoriteHotelAppService
{
    private readonly ICustomerFavoriteHotelAppService _service;

    public CustomerFavoriteHotelController(ICustomerFavoriteHotelAppService service)
    {
        _service = service;
    }

    [HttpGet]
    public Task<List<Guid>> GetFavoriteHotelIdsAsync()
    {
        return _service.GetFavoriteHotelIdsAsync();
    }

    [HttpPost("{hotelId:guid}")]
    public Task AddAsync(Guid hotelId)
    {
        return _service.AddAsync(hotelId);
    }

    [HttpDelete("{hotelId:guid}")]
    public Task RemoveAsync(Guid hotelId)
    {
        return _service.RemoveAsync(hotelId);
    }

    [HttpDelete]
    public Task ClearAllAsync()
    {
        return _service.ClearAllAsync();
    }

    [HttpPost("sync")]
    public Task<List<Guid>> SyncAsync([FromBody] SyncFavoriteHotelsInputDto input)
    {
        return _service.SyncAsync(input);
    }
}
