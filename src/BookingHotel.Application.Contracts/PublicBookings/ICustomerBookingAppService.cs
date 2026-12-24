using System;
using System.Threading.Tasks;
using BookingHotel.PublicBookings.Dtos;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace BookingHotel.PublicBookings;

public interface ICustomerBookingAppService : IApplicationService
{
    Task<CustomerBookingCheckoutContextDto> PrepareAsync(PrepareCustomerBookingInput input);
    Task<CustomerBookingCheckoutContextDto> ReacquireHoldAsync(PrepareCustomerBookingInput input);
    Task ReleaseHoldAsync(ReleaseRoomHoldInput input);
    Task<CustomerPromotionPreviewDto> PreviewPromotionAsync(PreviewCustomerPromotionInput input);
    Task<CustomerBookingDetailDto> CreateAsync(CreateCustomerBookingInput input);
    Task<PagedResultDto<CustomerBookingSummaryDto>> GetMyBookingsAsync(GetMyBookingsInput input);
    Task<CustomerBookingDetailDto> GetDetailAsync(Guid id);
    Task<CustomerBookingDetailDto> CancelAsync(Guid id, CancelCustomerBookingInput input);
}
