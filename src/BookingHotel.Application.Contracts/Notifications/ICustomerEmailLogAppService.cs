using System;
using System.Threading.Tasks;
using BookingHotel.Notifications.Dtos;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.Notifications;

public interface ICustomerEmailLogAppService : IApplicationService
{
    Task<PagedResultDto<CustomerEmailLogDto>> GetListAsync(GetCustomerEmailLogsInput input);
    Task<CustomerEmailLogDto> ResendAsync(Guid id);
}
