using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace BookingHotel.HttpApi.Controllers.Payments;

[RemoteService(Name = "BookingPayments")]
[Area("app")]
[Route("api/app/booking-payments")]
public class BookingPaymentController : BookingHotelController
{
    private readonly IBookingPaymentAppService _service;

    public BookingPaymentController(IBookingPaymentAppService service)
    {
        _service = service;
    }

    [HttpPost("initiate")]
    [Authorize]
    public Task<InitiateBookingPaymentResultDto> InitiateOnlinePaymentAsync([FromBody] InitiateBookingPaymentDto input)
    {
        return _service.InitiateOnlinePaymentAsync(input);
    }

    [HttpPost("simulated-complete")]
    [Authorize]
    public Task<CompleteSimulatedPaymentResultDto> CompleteSimulatedPaymentAsync([FromBody] CompleteSimulatedPaymentDto input)
    {
        return _service.CompleteSimulatedPaymentAsync(input);
    }

    [HttpPost("verify-return")]
    [AllowAnonymous]
    public Task<VerifyPaymentReturnResultDto> VerifyReturnAsync([FromBody] VerifyPaymentReturnDto input)
    {
        return _service.VerifyReturnAsync(input);
    }

    [HttpGet("vnpay-ipn")]
    [AllowAnonymous]
    public Task<VnPayIpnResponseDto> HandleVnPayIpnAsync()
    {
        var query = Request.Query.ToDictionary(kv => kv.Key, kv => kv.Value.ToString());
        return _service.HandleVnPayIpnAsync(query);
    }

    [HttpGet("by-booking/{bookingId}")]
    [Authorize]
    public Task<List<BookingPaymentTransactionDto>> GetByBookingAsync(Guid bookingId)
    {
        return _service.GetByBookingAsync(bookingId);
    }
}
