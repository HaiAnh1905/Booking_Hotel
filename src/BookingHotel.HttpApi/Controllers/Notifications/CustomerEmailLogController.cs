using System;
using System.Threading.Tasks;
using BookingHotel.Notifications;
using BookingHotel.Notifications.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.AspNetCore.Mvc;

namespace BookingHotel.Controllers.Notifications;

[RemoteService(Name = "Default")]
[Area("app")]
[Route("api/app/admin/customer-email-logs")]
[Authorize(Roles = "admin,SystemAdmin")]
public class CustomerEmailLogController : AbpControllerBase, ICustomerEmailLogAppService
{
    private readonly ICustomerEmailLogAppService _appService;

    public CustomerEmailLogController(ICustomerEmailLogAppService appService)
    {
        _appService = appService;
    }

    [HttpGet]
    public Task<PagedResultDto<CustomerEmailLogDto>> GetListAsync([FromQuery] GetCustomerEmailLogsInput input)
    {
        return _appService.GetListAsync(input);
    }

    [HttpPost("{id:guid}/resend")]
    public Task<CustomerEmailLogDto> ResendAsync(Guid id)
    {
        return _appService.ResendAsync(id);
    }
}
