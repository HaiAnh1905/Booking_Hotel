using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace BookingHotel.Payments;

public interface IBookingPaymentAppService : IApplicationService
{
    Task<InitiateBookingPaymentResultDto> InitiateOnlinePaymentAsync(InitiateBookingPaymentDto input);

    Task<CompleteSimulatedPaymentResultDto> CompleteSimulatedPaymentAsync(CompleteSimulatedPaymentDto input);

    Task<VerifyPaymentReturnResultDto> VerifyReturnAsync(VerifyPaymentReturnDto input);

    Task<VnPayIpnResponseDto> HandleVnPayIpnAsync(Dictionary<string, string> queryParameters);

    Task<List<BookingPaymentTransactionDto>> GetByBookingAsync(Guid bookingId);
}
