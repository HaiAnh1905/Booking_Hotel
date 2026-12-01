using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace BookingHotel.Frontdesk;

public interface IFrontdeskRoomTimelineAppService : IApplicationService
{
    Task<RoomTimelineDto> GetTimelineAsync(GetRoomTimelineInputDto input);

    Task<CheckTimelineTimeConflictResultDto> CheckTimeConflictAsync(CheckTimelineTimeConflictInputDto input);

    Task<HotelTurnoverBufferResultDto> UpdateTurnoverBufferAsync(UpdateHotelTurnoverBufferDto input);
}
