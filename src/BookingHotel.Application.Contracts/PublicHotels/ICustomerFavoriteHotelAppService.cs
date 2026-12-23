using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace BookingHotel.PublicHotels;

public class SyncFavoriteHotelsInputDto
{
    public List<Guid> HotelIds { get; set; } = new();
}

public interface ICustomerFavoriteHotelAppService : IApplicationService
{
    Task<List<Guid>> GetFavoriteHotelIdsAsync();
    Task AddAsync(Guid hotelId);
    Task RemoveAsync(Guid hotelId);
    Task ClearAllAsync();
    Task<List<Guid>> SyncAsync(SyncFavoriteHotelsInputDto input);
}
