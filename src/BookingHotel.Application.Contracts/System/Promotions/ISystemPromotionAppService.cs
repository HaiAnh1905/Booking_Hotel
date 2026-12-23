using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace BookingHotel.SystemPromotions;

public interface ISystemPromotionAppService : IApplicationService
{
    Task<SystemPromotionListResultDto> GetListAsync(GetSystemPromotionsInput input);
    Task<SystemPromotionDto> GetAsync(Guid id);
    Task<SystemPromotionDto> CreateAsync(CreateUpdateSystemPromotionDto input);
    Task<SystemPromotionDto> UpdateAsync(Guid id, CreateUpdateSystemPromotionDto input);
    Task<SystemPromotionDto> ToggleActiveAsync(Guid id);
    Task DeleteAsync(Guid id);
}
