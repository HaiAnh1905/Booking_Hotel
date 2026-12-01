using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Manager.Hotels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Content;

namespace BookingHotel.HttpApi.Controllers.Manager;

[RemoteService]
[Route("api/app/manager/hotel-profile")]
public class ManagerHotelProfileController : BookingHotelController
{
    private readonly IManagerHotelProfileAppService _profileAppService;

    public ManagerHotelProfileController(IManagerHotelProfileAppService profileAppService)
    {
        _profileAppService = profileAppService;
    }

    [HttpGet]
    public Task<ManagerHotelProfileDto> GetAsync([FromQuery] Guid hotelId)
    {
        return _profileAppService.GetAsync(hotelId);
    }

    [HttpPut]
    public Task<ManagerHotelProfileDto> UpdateAsync([FromBody] UpdateManagerHotelProfileDto input)
    {
        return _profileAppService.UpdateAsync(input);
    }

    [HttpPost("images")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<HotelImageDto> UploadImageAsync(
        [FromForm] Guid hotelId,
        IFormFile file,
        [FromForm] string? caption = null,
        [FromForm] bool isPrimary = false)
    {
        if (file == null || file.Length == 0)
        {
            throw new UserFriendlyException("Vui lòng chọn tệp ảnh hợp lệ.");
        }

        await using var stream = file.OpenReadStream();
        var content = new RemoteStreamContent(stream, file.FileName, file.ContentType);
        return await _profileAppService.UploadImageAsync(hotelId, content, caption, isPrimary);
    }

    [HttpPut("images/{imageId:guid}")]
    public Task<HotelImageDto> UpdateImageAsync(
        [FromQuery] Guid hotelId,
        Guid imageId,
        [FromBody] UpdateHotelImageDto input)
    {
        return _profileAppService.UpdateImageAsync(hotelId, imageId, input);
    }

    [HttpPut("images/{imageId:guid}/file")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<HotelImageDto> ReplaceImageAsync(
        [FromForm] Guid hotelId,
        Guid imageId,
        IFormFile file,
        [FromForm] string? caption = null,
        [FromForm] bool? isPrimary = null)
    {
        if (file == null || file.Length == 0)
        {
            throw new UserFriendlyException("Vui lòng chọn tệp ảnh hợp lệ.");
        }

        await using var stream = file.OpenReadStream();
        var content = new RemoteStreamContent(stream, file.FileName, file.ContentType);
        return await _profileAppService.ReplaceImageAsync(hotelId, imageId, content, caption, isPrimary);
    }

    [HttpDelete("images/{imageId:guid}")]
    public Task DeleteImageAsync([FromQuery] Guid hotelId, Guid imageId)
    {
        return _profileAppService.DeleteImageAsync(hotelId, imageId);
    }

    [HttpPut("images/reorder")]
    public Task<List<HotelImageDto>> ReorderImagesAsync([FromBody] ReorderHotelImagesDto input)
    {
        return _profileAppService.ReorderImagesAsync(input);
    }

    [HttpGet("checkout-policy")]
    public Task<HotelCheckOutPolicyDto> GetCheckOutPolicyAsync([FromQuery] Guid hotelId)
    {
        return _profileAppService.GetCheckOutPolicyAsync(hotelId);
    }

    [HttpPut("checkout-policy")]
    public Task<HotelCheckOutPolicyDto> UpdateCheckOutPolicyAsync([FromQuery] Guid hotelId, [FromBody] UpdateHotelCheckOutPolicyDto input)
    {
        return _profileAppService.UpdateCheckOutPolicyAsync(hotelId, input);
    }
}
