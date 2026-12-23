using System;
using System.Threading.Tasks;
using BookingHotel.Notifications;
using BookingHotel.Notifications.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;

namespace BookingHotel.Controllers.Notifications;

[RemoteService(Name = "Default")]
[Area("app")]
[Route("api/app/customer-notifications")]
[Authorize]
public class CustomerNotificationController : AbpControllerBase, ICustomerNotificationAppService
{
    private readonly ICustomerNotificationAppService _appService;

    public CustomerNotificationController(ICustomerNotificationAppService appService)
    {
        _appService = appService;
    }

    [HttpGet]
    public Task<CustomerNotificationListResultDto> GetListAsync([FromQuery] GetCustomerNotificationsInput input)
    {
        return _appService.GetListAsync(input);
    }

    [HttpGet("unread-count")]
    public Task<CustomerNotificationUnreadCountDto> GetUnreadCountAsync()
    {
        return _appService.GetUnreadCountAsync();
    }

    [HttpPost("{id:guid}/read")]
    public Task<MarkNotificationReadResultDto> MarkAsReadAsync(Guid id)
    {
        return _appService.MarkAsReadAsync(id);
    }

    [HttpPost("read-all")]
    public Task<MarkAllNotificationsReadResultDto> MarkAllAsReadAsync([FromBody] MarkAllCustomerNotificationsReadInput? input = null)
    {
        return _appService.MarkAllAsReadAsync(input);
    }
}
