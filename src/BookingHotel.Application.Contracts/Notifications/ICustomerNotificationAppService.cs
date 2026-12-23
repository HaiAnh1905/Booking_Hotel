using System;
using System.Threading.Tasks;
using BookingHotel.Notifications.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.Notifications;

public interface ICustomerNotificationAppService : IApplicationService
{
    Task<CustomerNotificationListResultDto> GetListAsync(GetCustomerNotificationsInput input);
    Task<CustomerNotificationUnreadCountDto> GetUnreadCountAsync();
    Task<MarkNotificationReadResultDto> MarkAsReadAsync(Guid id);
    Task<MarkAllNotificationsReadResultDto> MarkAllAsReadAsync(MarkAllCustomerNotificationsReadInput? input = null);
}
