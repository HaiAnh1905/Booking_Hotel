using System;
using System.Threading.Tasks;
using BookingHotel.Notifications.Dtos;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.Notifications;

public interface IStaffNotificationAppService : IApplicationService
{
    Task<PagedResultDto<StaffNotificationDto>> GetListAsync(GetStaffNotificationsInputDto input);

    Task<StaffNotificationUnreadCountDto> GetUnreadCountAsync(StaffNotificationTargetRole targetRole, Guid? hotelId = null);

    Task MarkAsReadAsync(Guid id);

    Task<int> MarkAllAsReadAsync(MarkAllStaffNotificationsReadInputDto input);
}
