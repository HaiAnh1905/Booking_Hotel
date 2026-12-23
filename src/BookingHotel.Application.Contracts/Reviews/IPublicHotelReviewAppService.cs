using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace BookingHotel.Reviews;

public interface IPublicHotelReviewAppService : IApplicationService
{
    Task<PublicHotelReviewsResultDto> GetHotelReviewsAsync(Guid hotelId, GetPublicHotelReviewsInput input);
}
