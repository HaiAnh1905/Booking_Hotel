using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Frontdesk;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace BookingHotel.HttpApi.Controllers.Frontdesk;

[RemoteService(Name = "Frontdesk")]
[Area("app")]
[Route("api/app/frontdesk/room-timeline")]
public class FrontdeskRoomTimelineController : BookingHotelController, IFrontdeskRoomTimelineAppService
{
    private readonly IFrontdeskRoomTimelineAppService _service;

    public FrontdeskRoomTimelineController(IFrontdeskRoomTimelineAppService service)
    {
        _service = service;
    }

    [HttpGet]
    public Task<RoomTimelineDto> GetTimelineAsync([FromQuery] GetRoomTimelineInputDto input)
    {
        return _service.GetTimelineAsync(input);
    }

    [HttpPost("check-time-conflict")]
    public Task<CheckTimelineTimeConflictResultDto> CheckTimeConflictAsync([FromBody] CheckTimelineTimeConflictInputDto input)
    {
        return _service.CheckTimeConflictAsync(input);
    }

    [HttpPut("turnover-buffer")]
    public Task<HotelTurnoverBufferResultDto> UpdateTurnoverBufferAsync([FromBody] UpdateHotelTurnoverBufferDto input)
    {
        return _service.UpdateTurnoverBufferAsync(input);
    }
}
