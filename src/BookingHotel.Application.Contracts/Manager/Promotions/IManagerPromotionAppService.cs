using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace BookingHotel.Manager.Promotions;

public interface IManagerPromotionAppService : IApplicationService
{
    Task<ManagerPromotionListResultDto> GetListAsync(GetManagerPromotionsInput input);

    Task<ManagerPromotionDto> GetAsync(Guid id);

    Task<PromotionScopeOptionsDto> GetScopeOptionsAsync(Guid hotelId);

    Task<ManagerPromotionDto> CreateAsync(CreateUpdatePromotionDto input);

    Task<ManagerPromotionDto> UpdateAsync(Guid id, CreateUpdatePromotionDto input);

    Task<ManagerPromotionDto> ToggleActiveAsync(Guid id);

    Task DeleteAsync(Guid id);
}
