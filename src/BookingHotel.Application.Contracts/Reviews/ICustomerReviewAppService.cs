using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace BookingHotel.Reviews;

public interface ICustomerReviewAppService : IApplicationService
{
    Task<List<CustomerReviewDto>> GetMyReviewsAsync();
    Task<CustomerReviewDto> CreateAsync(CreateCustomerReviewDto input);
    Task<CustomerReviewDto> UpdateAsync(Guid id, UpdateCustomerReviewDto input);
    Task DeleteAsync(Guid id);
    Task<UploadReviewPhotoResultDto> UploadPhotoAsync(IRemoteStreamContent file);
    Task<ReportReviewResultDto> ReportAsync(Guid reviewId, ReportReviewDto input);
}
