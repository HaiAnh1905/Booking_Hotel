using System;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.PublicBookings;
using BookingHotel.PublicBookings.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.HttpApi.Controllers.PublicBookings;

[RemoteService(Name = "CustomerBooking")]
[Area("app")]
[Route("api/app/customer-bookings")]
[Authorize]
public class CustomerBookingController : BookingHotelController, ICustomerBookingAppService
{
    private readonly ICustomerBookingAppService _customerBookingAppService;

    public CustomerBookingController(ICustomerBookingAppService customerBookingAppService)
    {
        _customerBookingAppService = customerBookingAppService;
    }

    [HttpPost("prepare")]
    public Task<CustomerBookingCheckoutContextDto> PrepareAsync([FromBody] PrepareCustomerBookingInput input)
    {
        return _customerBookingAppService.PrepareAsync(input);
    }

    [HttpPost("holds/reacquire")]
    public Task<CustomerBookingCheckoutContextDto> ReacquireHoldAsync([FromBody] PrepareCustomerBookingInput input)
    {
        return _customerBookingAppService.ReacquireHoldAsync(input);
    }

    [HttpPost("holds/release")]
    public Task ReleaseHoldAsync([FromBody] ReleaseRoomHoldInput input)
    {
        return _customerBookingAppService.ReleaseHoldAsync(input);
    }

    [HttpPost("preview-promotion")]
    public Task<CustomerPromotionPreviewDto> PreviewPromotionAsync([FromBody] PreviewCustomerPromotionInput input)
    {
        return _customerBookingAppService.PreviewPromotionAsync(input);
    }

    [HttpPost]
    public Task<CustomerBookingDetailDto> CreateAsync([FromBody] CreateCustomerBookingInput input)
    {
        return _customerBookingAppService.CreateAsync(input);
    }

    [HttpGet("my")]
    public Task<PagedResultDto<CustomerBookingSummaryDto>> GetMyBookingsAsync([FromQuery] GetMyBookingsInput input)
    {
        return _customerBookingAppService.GetMyBookingsAsync(input);
    }

    [HttpGet("{id:guid}")]
    public Task<CustomerBookingDetailDto> GetDetailAsync(Guid id)
    {
        return _customerBookingAppService.GetDetailAsync(id);
    }

    [HttpPost("{id:guid}/cancel")]
    public Task<CustomerBookingDetailDto> CancelAsync(Guid id, [FromBody] CancelCustomerBookingInput input)
    {
        return _customerBookingAppService.CancelAsync(id, input);
    }
}
