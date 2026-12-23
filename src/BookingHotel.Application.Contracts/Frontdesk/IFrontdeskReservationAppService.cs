using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Frontdesk.Dtos;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.Frontdesk;

public interface IFrontdeskReservationAppService : IApplicationService
{
    Task<PagedResultDto<FrontdeskReservationListItemDto>> GetListAsync(GetFrontdeskReservationsInputDto input);
    Task<FrontdeskReservationDetailDto> GetAsync(Guid id, Guid hotelId);
    Task<List<FrontdeskAvailableRoomDto>> GetAvailableRoomsAsync(
        Guid id,
        Guid hotelId,
        bool? forCheckIn = null,
        Guid? excludeRoomId = null);
    Task<FrontdeskReservationDetailDto> ConfirmAsync(Guid id, ConfirmFrontdeskReservationDto input);
    Task<FrontdeskReservationDetailDto> AssignRoomAsync(Guid id, AssignFrontdeskRoomDto input);
    Task<FrontdeskReservationDetailDto> AssignRoomsAsync(Guid id, AssignFrontdeskRoomsDto input);
    Task<FrontdeskReservationDetailDto> ReassignRoomAsync(Guid id, ReassignFrontdeskRoomDto input);
    Task<FrontdeskReservationDetailDto> UpdateAsync(Guid id, UpdateFrontdeskReservationDto input);
    Task<FrontdeskReservationDetailDto> CancelAsync(Guid id, CancelFrontdeskReservationDto input);
    Task<FrontdeskReservationDetailDto> MarkNoShowAsync(Guid id, MarkFrontdeskNoShowDto input);
    Task<FrontdeskNoShowPreviewDto> PreviewNoShowAsync(Guid id, Guid hotelId);
    Task<FrontdeskReservationDetailDto> SetLateArrivalHoldAsync(Guid id, SetLateArrivalHoldInput input);
    Task<ReinstateNoShowPreviewDto> PreviewReinstateNoShowAsync(Guid id, Guid hotelId);
    Task<ReinstateNoShowResultDto> ReinstateNoShowAsync(Guid id, ReinstateNoShowInput input);
    Task<FrontdeskReservationDetailDto> MarkPaidAsync(Guid id, MarkFrontdeskBookingPaidDto input);
    Task<PreviewFrontdeskCheckInResultDto> PreviewCheckInAsync(Guid id, PreviewFrontdeskCheckInInputDto input);
    Task<FrontdeskReservationDetailDto> CheckInAsync(Guid id, FrontdeskCheckInDto input);
    Task<FrontdeskCheckOutPreviewDto> PreviewCheckOutAsync(Guid id, Guid hotelId);
    Task<FrontdeskReservationDetailDto> CheckOutAsync(Guid id, FrontdeskCheckOutDto input);
    Task<FrontdeskReservationDetailDto> ConfirmEarlyCheckOutRefundAsync(Guid id, Guid hotelId, ConfirmEarlyCheckOutRefundInputDto input);
    Task<FrontdeskReservationDetailDto> ConfirmCancellationRefundAsync(Guid id, Guid hotelId, ConfirmEarlyCheckOutRefundInputDto input);
    Task<FrontdeskLateCheckOutPreviewDto> PreviewLateCheckOutAsync(Guid id, Guid hotelId, FrontdeskLateCheckOutPreviewInputDto input);
    Task<FrontdeskReservationDetailDto> ApproveLateCheckOutAsync(Guid id, Guid hotelId, FrontdeskApproveLateCheckOutInputDto input);
    Task<FrontdeskReservationDetailDto> CancelLateCheckOutAsync(Guid id, Guid hotelId);
    Task<FrontdeskStayAlertsDto> GetStayAlertsAsync(Guid hotelId);
    Task<PreviewExtendStayResultDto> PreviewExtendStayAsync(Guid id, PreviewExtendStayInputDto input);
    Task<FrontdeskReservationDetailDto> ExtendStayAsync(Guid id, ConfirmExtendStayInputDto input);
    Task<List<BookingStayExtensionDto>> GetStayExtensionsAsync(Guid id, Guid hotelId);
    Task<PreviewAddRoomResultDto> PreviewAddRoomAsync(Guid id, PreviewAddRoomInputDto input);
    Task<ConfirmAddRoomResultDto> ConfirmAddRoomAsync(Guid id, ConfirmAddRoomInputDto input);
    Task<List<BookingRoomAdditionDto>> GetRoomAdditionsAsync(Guid id, Guid hotelId);
}
