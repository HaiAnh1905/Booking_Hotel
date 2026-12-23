using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Folios;
using BookingHotel.Folios.Dtos;
using BookingHotel.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.AspNetCore.Mvc;

namespace BookingHotel.Controllers.Folios;

[RemoteService(Name = "Default")]
[Area("app")]
[Route("api/app/frontdesk/folios")]
[Authorize(BookingHotelPermissions.Folios.View)]
public class FrontdeskFolioController : AbpControllerBase, IFrontdeskFolioAppService
{
    private readonly IFrontdeskFolioAppService _appService;

    public FrontdeskFolioController(IFrontdeskFolioAppService appService)
    {
        _appService = appService;
    }

    [HttpGet]
    public Task<PagedResultDto<FrontdeskFolioListItemDto>> GetListAsync([FromQuery] GetFrontdeskFoliosInput input)
        => _appService.GetListAsync(input);

    [HttpGet("{id:guid}")]
    public Task<FrontdeskFolioDetailDto> GetAsync(Guid id, [FromQuery] Guid hotelId)
        => _appService.GetAsync(id, hotelId);

    [HttpGet("by-booking/{bookingId:guid}")]
    public Task<FrontdeskFolioDetailDto> GetByBookingAsync(Guid bookingId, [FromQuery] Guid hotelId)
        => _appService.GetByBookingAsync(bookingId, hotelId);

    [HttpGet("active-services")]
    public Task<List<HotelExtraServiceDto>> GetActiveServicesAsync([FromQuery] Guid hotelId)
        => _appService.GetActiveServicesAsync(hotelId);

    [HttpPost("{id:guid}/charges")]
    [Authorize(BookingHotelPermissions.Folios.AddCharge)]
    public Task<FrontdeskFolioDetailDto> AddServiceChargeAsync(Guid id, [FromBody] AddFolioServiceChargeDto input)
        => _appService.AddServiceChargeAsync(id, input);

    [HttpPost("{id:guid}/line-items/{lineItemId:guid}/void")]
    public Task<FolioActionResultDto> VoidLineItemAsync(Guid id, Guid lineItemId, [FromBody] VoidFolioLineItemDto input)
        => _appService.VoidLineItemAsync(id, lineItemId, input);

    [HttpPost("{id:guid}/adjustments")]
    public Task<FolioActionResultDto> RequestAdjustmentAsync(Guid id, [FromBody] RequestFolioAdjustmentDto input)
        => _appService.RequestAdjustmentAsync(id, input);

    [HttpPost("{id:guid}/settle")]
    [Authorize(BookingHotelPermissions.Folios.Settle)]
    public Task<FrontdeskFolioDetailDto> SettlePaymentAsync(Guid id, [FromBody] SettleFolioPaymentDto input)
        => _appService.SettlePaymentAsync(id, input);

    [HttpPost("{id:guid}/refund")]
    [Authorize(BookingHotelPermissions.Folios.Refund)]
    public Task<FrontdeskFolioDetailDto> RecordRefundAsync(Guid id, [FromBody] RecordFolioRefundDto input)
        => _appService.RecordRefundAsync(id, input);
}
