using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Promotions;
using Volo.Abp.Application.Services;

namespace BookingHotel.PublicPromotions;

public interface ICustomerPlatformPromotionAppService : IApplicationService
{
    Task<List<PublicPlatformPromotionDto>> GetPublicListAsync(int? take = null);
    Task<ClaimPlatformPromotionResultDto> ClaimAsync(Guid platformPromotionId);
    Task<CustomerVoucherWalletDto> GetMyWalletAsync(CustomerWalletVoucherStatus? status = null);
}
