using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Content;

namespace BookingHotel.HttpApi.Controllers.Reviews;

[RemoteService(Name = "CustomerReviews")]
[Area("app")]
[Route("api/app/customer/reviews")]
[Authorize]
public class CustomerReviewController : BookingHotelController
{
    private readonly ICustomerReviewAppService _service;

    public CustomerReviewController(ICustomerReviewAppService service)
    {
        _service = service;
    }

    [HttpGet("my")]
    public Task<List<CustomerReviewDto>> GetMyReviewsAsync()
    {
        return _service.GetMyReviewsAsync();
    }

    [HttpPost]
    public Task<CustomerReviewDto> CreateAsync([FromBody] CreateCustomerReviewDto input)
    {
        return _service.CreateAsync(input);
    }

    [HttpPut("{id:guid}")]
    public Task<CustomerReviewDto> UpdateAsync(Guid id, [FromBody] UpdateCustomerReviewDto input)
    {
        return _service.UpdateAsync(id, input);
    }

    [HttpDelete("{id:guid}")]
    public Task DeleteAsync(Guid id)
    {
        return _service.DeleteAsync(id);
    }

    [HttpPost("photos")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<UploadReviewPhotoResultDto> UploadPhotoAsync(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            throw new UserFriendlyException("Vui lòng chọn tệp ảnh hợp lệ.");
        }

        await using var stream = file.OpenReadStream();
        var content = new RemoteStreamContent(stream, file.FileName, file.ContentType, file.Length);
        return await _service.UploadPhotoAsync(content);
    }

    [HttpPost("{reviewId:guid}/report")]
    public Task<ReportReviewResultDto> ReportAsync(Guid reviewId, [FromBody] ReportReviewDto input)
    {
        return _service.ReportAsync(reviewId, input);
    }
}
