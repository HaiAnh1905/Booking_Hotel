using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace BookingHotel.Manager.Hotels;

public interface IManagerHotelProfileAppService : IApplicationService
{
    Task<ManagerHotelProfileDto> GetAsync(Guid hotelId);
    Task<ManagerHotelProfileDto> UpdateAsync(UpdateManagerHotelProfileDto input);
    Task<HotelImageDto> UploadImageAsync(Guid hotelId, IRemoteStreamContent file, string? caption = null, bool isPrimary = false);
    Task<HotelImageDto> UpdateImageAsync(Guid hotelId, Guid imageId, UpdateHotelImageDto input);
    Task<HotelImageDto> ReplaceImageAsync(Guid hotelId, Guid imageId, IRemoteStreamContent file, string? caption = null, bool? isPrimary = null);
    Task DeleteImageAsync(Guid hotelId, Guid imageId);
    Task<List<HotelImageDto>> ReorderImagesAsync(ReorderHotelImagesDto input);
    Task<HotelCheckOutPolicyDto> GetCheckOutPolicyAsync(Guid hotelId);
    Task<HotelCheckOutPolicyDto> UpdateCheckOutPolicyAsync(Guid hotelId, UpdateHotelCheckOutPolicyDto input);
}
