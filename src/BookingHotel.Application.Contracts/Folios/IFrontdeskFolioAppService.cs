using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Folios.Dtos;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.Folios;

public interface IFrontdeskFolioAppService : IApplicationService
{
    Task<PagedResultDto<FrontdeskFolioListItemDto>> GetListAsync(GetFrontdeskFoliosInput input);
    Task<FrontdeskFolioDetailDto> GetAsync(Guid id, Guid hotelId);
    Task<FrontdeskFolioDetailDto> GetByBookingAsync(Guid bookingId, Guid hotelId);
    Task<List<HotelExtraServiceDto>> GetActiveServicesAsync(Guid hotelId);
    Task<FrontdeskFolioDetailDto> AddServiceChargeAsync(Guid id, AddFolioServiceChargeDto input);
    Task<FolioActionResultDto> VoidLineItemAsync(Guid id, Guid lineItemId, VoidFolioLineItemDto input);
    Task<FolioActionResultDto> RequestAdjustmentAsync(Guid id, RequestFolioAdjustmentDto input);
    Task<FrontdeskFolioDetailDto> SettlePaymentAsync(Guid id, SettleFolioPaymentDto input);
    Task<FrontdeskFolioDetailDto> RecordRefundAsync(Guid id, RecordFolioRefundDto input);
}
