using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.PublicHotels.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.PublicHotels;

public interface IPublicHotelAppService : IApplicationService
{
    Task<PublicFeaturedHotelsDto> GetFeaturedAsync(int maxCount = 6, string? city = null);

    Task<List<string>> GetCitiesAsync();

    Task<PublicHotelListResultDto> GetListAsync(GetPublicHotelsInput input);

    Task<PublicHotelDetailDto> GetDetailAsync(Guid id, GetPublicHotelDetailInput input);

    Task<PublicRateSelectionVerificationDto> VerifySelectionAsync(Guid id, VerifyPublicRateSelectionInput input);
}
