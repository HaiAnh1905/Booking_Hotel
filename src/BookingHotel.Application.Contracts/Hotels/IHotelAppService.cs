using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Hotels.Dtos;
using BookingHotel.Manager.Hotels;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace BookingHotel.Hotels;

public interface IHotelAppService : IApplicationService
{
    Task<PagedResultDto<HotelDto>> GetListAsync(GetHotelsInput input);
    Task<List<HotelLookupDto>> GetLookupAsync();
    Task<HotelDto> GetAsync(Guid id);
    Task<HotelDto> CreateAsync(CreateUpdateHotelDto input);
    Task<HotelDto> UpdateAsync(Guid id, CreateUpdateHotelDto input);
    Task DeleteAsync(Guid id);
    Task<HotelSuspensionResultDto> SuspendAsync(Guid id, SuspendHotelInputDto input);
    Task<HotelDto> ActivateAsync(Guid id);
    Task<HotelDto> AssignManagerAsync(Guid id, AssignHotelManagerDto input);
    Task<bool> CheckNameExistsAsync(string name, Guid? excludeId = null);

    Task<List<HotelImageDto>> GetImagesAsync(Guid hotelId);
    Task<HotelImageDto> UploadImageAsync(Guid hotelId, IRemoteStreamContent file, string? caption = null, bool isPrimary = false);
    Task<HotelImageDto> UpdateImageAsync(Guid hotelId, Guid imageId, UpdateHotelImageDto input);
    Task<HotelImageDto> ReplaceImageAsync(Guid hotelId, Guid imageId, IRemoteStreamContent file, string? caption = null, bool? isPrimary = null);
    Task DeleteImageAsync(Guid hotelId, Guid imageId);
}
