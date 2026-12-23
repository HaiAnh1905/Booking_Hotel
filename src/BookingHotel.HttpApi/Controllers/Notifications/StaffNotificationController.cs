using System;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Notifications;
using BookingHotel.Notifications.Dtos;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.HttpApi.Controllers.Notifications;

[RemoteService]
[Route("api/app/staff-notifications")]
public class StaffNotificationController : BookingHotelController, IStaffNotificationAppService
{
    private readonly IStaffNotificationAppService _appService;

    public StaffNotificationController(IStaffNotificationAppService appService)
    {
        _appService = appService;
    }

    [HttpGet]
    public Task<PagedResultDto<StaffNotificationDto>> GetListAsync([FromQuery] GetStaffNotificationsInputDto input)
    {
        return _appService.GetListAsync(input);
    }

    [HttpGet("unread-count")]
    public Task<StaffNotificationUnreadCountDto> GetUnreadCountAsync(
        [FromQuery] StaffNotificationTargetRole targetRole,
        [FromQuery] Guid? hotelId = null)
    {
        return _appService.GetUnreadCountAsync(targetRole, hotelId);
    }

    [HttpPost("{id}/mark-as-read")]
    public Task MarkAsReadAsync(Guid id)
    {
        return _appService.MarkAsReadAsync(id);
    }

    [HttpPost("mark-all-as-read")]
    public Task<int> MarkAllAsReadAsync([FromBody] MarkAllStaffNotificationsReadInputDto input)
    {
        return _appService.MarkAllAsReadAsync(input);
    }
}
