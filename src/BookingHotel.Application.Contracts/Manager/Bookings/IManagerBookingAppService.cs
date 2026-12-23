using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Frontdesk;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.Manager.Bookings;

public interface IManagerBookingAppService : IApplicationService
{
    Task<PagedResultDto<ManagerBookingDto>> GetListAsync(GetManagerBookingsInputDto input);
    Task<ManagerBookingDto> GetAsync(Guid id, Guid hotelId);
    Task<DirectBookingAvailabilityDto> GetDirectBookingAvailabilityAsync(Guid hotelId, Guid roomTypeId, DateTime checkInDate, DateTime checkOutDate);
    Task<ManagerBookingDto> CreateDirectBookingAsync(CreateDirectBookingDto input);
    Task<ManagerBookingDto> ConfirmAsync(Guid id, Guid hotelId);
    Task<ManagerBookingDto> RejectAsync(Guid id, RejectBookingDto input);
    Task<NoShowResultDto> MarkNoShowAsync(Guid id, MarkNoShowDto input);
    Task<List<ManagerAvailableRoomDto>> GetAvailableRoomsAsync(Guid id, Guid hotelId);
    Task<ManagerBookingDto> ReassignRoomAsync(Guid id, ManagerReassignRoomDto input);
    Task<PagedResultDto<StayOperationAuditLogDto>> GetStayAuditLogsAsync(GetStayOperationAuditLogsInputDto input);
}
