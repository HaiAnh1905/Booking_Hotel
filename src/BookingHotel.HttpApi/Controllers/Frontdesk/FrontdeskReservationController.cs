using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Frontdesk;
using BookingHotel.Frontdesk.Dtos;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.HttpApi.Controllers.Frontdesk;

[RemoteService(Name = "Frontdesk")]
[Area("app")]
[Route("api/app/frontdesk/reservations")]
public class FrontdeskReservationController : BookingHotelController, IFrontdeskReservationAppService
{
    private readonly IFrontdeskReservationAppService _service;

    public FrontdeskReservationController(IFrontdeskReservationAppService service)
    {
        _service = service;
    }

    [HttpGet]
    public Task<PagedResultDto<FrontdeskReservationListItemDto>> GetListAsync([FromQuery] GetFrontdeskReservationsInputDto input)
    {
        return _service.GetListAsync(input);
    }

    [HttpGet("stay-alerts")]
    public Task<FrontdeskStayAlertsDto> GetStayAlertsAsync([FromQuery] Guid hotelId)
    {
        return _service.GetStayAlertsAsync(hotelId);
    }

    [HttpGet("{id:guid}")]
    public Task<FrontdeskReservationDetailDto> GetAsync(Guid id, [FromQuery] Guid hotelId)
    {
        return _service.GetAsync(id, hotelId);
    }

    [HttpGet("{id}/available-rooms")]
    public Task<List<FrontdeskAvailableRoomDto>> GetAvailableRoomsAsync(
        Guid id,
        [FromQuery] Guid hotelId,
        [FromQuery] bool? forCheckIn = null,
        [FromQuery] Guid? excludeRoomId = null)
    {
        return _service.GetAvailableRoomsAsync(id, hotelId, forCheckIn, excludeRoomId);
    }

    [HttpPost("{id}/confirm")]
    public Task<FrontdeskReservationDetailDto> ConfirmAsync(Guid id, [FromBody] ConfirmFrontdeskReservationDto input)
    {
        return _service.ConfirmAsync(id, input);
    }

    [HttpPost("{id}/assign-room")]
    public Task<FrontdeskReservationDetailDto> AssignRoomAsync(Guid id, [FromBody] AssignFrontdeskRoomDto input)
    {
        return _service.AssignRoomAsync(id, input);
    }

    [HttpPost("{id}/assign-rooms")]
    public Task<FrontdeskReservationDetailDto> AssignRoomsAsync(Guid id, [FromBody] AssignFrontdeskRoomsDto input)
    {
        return _service.AssignRoomsAsync(id, input);
    }

    [HttpPost("{id}/reassign-room")]
    public Task<FrontdeskReservationDetailDto> ReassignRoomAsync(Guid id, [FromBody] ReassignFrontdeskRoomDto input)
    {
        return _service.ReassignRoomAsync(id, input);
    }

    [HttpPut("{id}")]
    public Task<FrontdeskReservationDetailDto> UpdateAsync(Guid id, [FromBody] UpdateFrontdeskReservationDto input)
    {
        return _service.UpdateAsync(id, input);
    }

    [HttpPost("{id}/cancel")]
    public Task<FrontdeskReservationDetailDto> CancelAsync(Guid id, [FromBody] CancelFrontdeskReservationDto input)
    {
        return _service.CancelAsync(id, input);
    }

    [HttpPost("{id}/mark-no-show")]
    public Task<FrontdeskReservationDetailDto> MarkNoShowAsync(Guid id, [FromBody] MarkFrontdeskNoShowDto input)
    {
        return _service.MarkNoShowAsync(id, input);
    }

    [HttpGet("{id}/noshow-preview")]
    public Task<FrontdeskNoShowPreviewDto> PreviewNoShowAsync(Guid id, [FromQuery] Guid hotelId)
    {
        return _service.PreviewNoShowAsync(id, hotelId);
    }

    [HttpPost("{id}/late-arrival-hold")]
    public Task<FrontdeskReservationDetailDto> SetLateArrivalHoldAsync(Guid id, [FromBody] SetLateArrivalHoldInput input)
    {
        return _service.SetLateArrivalHoldAsync(id, input);
    }

    [HttpGet("{id}/reinstate-preview")]
    public Task<ReinstateNoShowPreviewDto> PreviewReinstateNoShowAsync(Guid id, [FromQuery] Guid hotelId)
    {
        return _service.PreviewReinstateNoShowAsync(id, hotelId);
    }

    [HttpPost("{id}/reinstate-noshow")]
    public Task<ReinstateNoShowResultDto> ReinstateNoShowAsync(Guid id, [FromBody] ReinstateNoShowInput input)
    {
        return _service.ReinstateNoShowAsync(id, input);
    }

    [HttpPost("{id:guid}/confirm-cancellation-refund")]
    public Task<FrontdeskReservationDetailDto> ConfirmCancellationRefundAsync(
        Guid id,
        [FromQuery] Guid hotelId,
        [FromBody] ConfirmEarlyCheckOutRefundInputDto input)
    {
        return _service.ConfirmCancellationRefundAsync(id, hotelId, input);
    }

    [HttpPost("{id}/mark-paid")]
    public Task<FrontdeskReservationDetailDto> MarkPaidAsync(Guid id, [FromBody] MarkFrontdeskBookingPaidDto input)
    {
        return _service.MarkPaidAsync(id, input);
    }

    [HttpPost("{id}/check-in/preview")]
    public Task<PreviewFrontdeskCheckInResultDto> PreviewCheckInAsync(Guid id, [FromBody] PreviewFrontdeskCheckInInputDto input)
    {
        return _service.PreviewCheckInAsync(id, input);
    }

    [HttpPost("{id}/check-in")]
    public Task<FrontdeskReservationDetailDto> CheckInAsync(Guid id, [FromBody] FrontdeskCheckInDto input)
    {
        return _service.CheckInAsync(id, input);
    }

    [HttpPost("{id}/check-out/preview")]
    public Task<FrontdeskCheckOutPreviewDto> PreviewCheckOutAsync(Guid id, [FromQuery] Guid hotelId)
    {
        return _service.PreviewCheckOutAsync(id, hotelId);
    }

    [HttpPost("{id}/check-out")]
    public Task<FrontdeskReservationDetailDto> CheckOutAsync(Guid id, [FromBody] FrontdeskCheckOutDto input)
    {
        return _service.CheckOutAsync(id, input);
    }

    [HttpPost("{id}/confirm-refund")]
    public Task<FrontdeskReservationDetailDto> ConfirmEarlyCheckOutRefundAsync(
        Guid id,
        [FromQuery] Guid hotelId,
        [FromBody] ConfirmEarlyCheckOutRefundInputDto input)
    {
        return _service.ConfirmEarlyCheckOutRefundAsync(id, hotelId, input);
    }

    [HttpPost("{id}/late-check-out/preview")]
    public Task<FrontdeskLateCheckOutPreviewDto> PreviewLateCheckOutAsync(
        Guid id,
        [FromQuery] Guid hotelId,
        [FromBody] FrontdeskLateCheckOutPreviewInputDto input)
    {
        return _service.PreviewLateCheckOutAsync(id, hotelId, input);
    }

    [HttpPost("{id}/late-check-out/approve")]
    public Task<FrontdeskReservationDetailDto> ApproveLateCheckOutAsync(
        Guid id,
        [FromQuery] Guid hotelId,
        [FromBody] FrontdeskApproveLateCheckOutInputDto input)
    {
        return _service.ApproveLateCheckOutAsync(id, hotelId, input);
    }

    [HttpPost("{id}/late-check-out/cancel")]
    public Task<FrontdeskReservationDetailDto> CancelLateCheckOutAsync(Guid id, [FromQuery] Guid hotelId)
    {
        return _service.CancelLateCheckOutAsync(id, hotelId);
    }

    [HttpPost("{id}/extend-stay/preview")]
    public Task<PreviewExtendStayResultDto> PreviewExtendStayAsync(Guid id, [FromBody] PreviewExtendStayInputDto input)
    {
        return _service.PreviewExtendStayAsync(id, input);
    }

    [HttpPost("{id}/extend-stay")]
    public Task<FrontdeskReservationDetailDto> ExtendStayAsync(Guid id, [FromBody] ConfirmExtendStayInputDto input)
    {
        return _service.ExtendStayAsync(id, input);
    }

    [HttpGet("{id}/extensions")]
    public Task<List<BookingStayExtensionDto>> GetStayExtensionsAsync(Guid id, [FromQuery] Guid hotelId)
    {
        return _service.GetStayExtensionsAsync(id, hotelId);
    }

    [HttpPost("{id:guid}/add-room/preview")]
    public Task<PreviewAddRoomResultDto> PreviewAddRoomAsync(Guid id, [FromBody] PreviewAddRoomInputDto input)
    {
        return _service.PreviewAddRoomAsync(id, input);
    }

    [HttpPost("{id:guid}/add-room")]
    public Task<ConfirmAddRoomResultDto> ConfirmAddRoomAsync(Guid id, [FromBody] ConfirmAddRoomInputDto input)
    {
        return _service.ConfirmAddRoomAsync(id, input);
    }

    [HttpGet("{id:guid}/room-additions")]
    public Task<List<BookingRoomAdditionDto>> GetRoomAdditionsAsync(Guid id, [FromQuery] Guid hotelId)
    {
        return _service.GetRoomAdditionsAsync(id, hotelId);
    }
}
