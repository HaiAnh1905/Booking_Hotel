using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Hotels;
using BookingHotel.Hotels.Dtos;
using BookingHotel.Manager.Hotels;
using BookingHotel.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Content;

namespace BookingHotel.Controllers;

[RemoteService(Name = "Hotel")]
[Area("app")]
[Route("api/app/hotels")]
[Route("api/app/hotel")]
[Authorize]
public class HotelController : BookingHotelController
{
    private readonly IHotelAppService _hotelAppService;

    public HotelController(IHotelAppService hotelAppService)
    {
        _hotelAppService = hotelAppService;
    }

    [HttpGet]
    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public Task<PagedResultDto<HotelDto>> GetListAsync(GetHotelsInput input)
    {
        return _hotelAppService.GetListAsync(input);
    }

    [HttpGet]
    [Route("lookup")]
    [Authorize]
    public Task<List<HotelLookupDto>> GetLookupAsync()
    {
        return _hotelAppService.GetLookupAsync();
    }

    [HttpGet]
    [Route("{id}")]
    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public Task<HotelDto> GetAsync(Guid id)
    {
        return _hotelAppService.GetAsync(id);
    }

    [HttpPost]
    [Authorize(BookingHotelPermissions.Hotels.Create)]
    public Task<HotelDto> CreateAsync(CreateUpdateHotelDto input)
    {
        return _hotelAppService.CreateAsync(input);
    }

    [HttpPut]
    [Route("{id}")]
    [Authorize(BookingHotelPermissions.Hotels.Edit)]
    public Task<HotelDto> UpdateAsync(Guid id, CreateUpdateHotelDto input)
    {
        return _hotelAppService.UpdateAsync(id, input);
    }

    [HttpDelete]
    [Route("{id}")]
    [Authorize(BookingHotelPermissions.Hotels.Delete)]
    public Task DeleteAsync(Guid id)
    {
        return _hotelAppService.DeleteAsync(id);
    }

    [HttpPost]
    [Route("{id}/suspend")]
    [Authorize(BookingHotelPermissions.Hotels.ManageBranches)]
    public Task<HotelSuspensionResultDto> SuspendAsync(Guid id, SuspendHotelInputDto input)
    {
        return _hotelAppService.SuspendAsync(id, input);
    }

    [HttpPost]
    [Route("{id}/activate")]
    [Authorize(BookingHotelPermissions.Hotels.ManageBranches)]
    public Task<HotelDto> ActivateAsync(Guid id)
    {
        return _hotelAppService.ActivateAsync(id);
    }

    [HttpPost]
    [Route("{id}/assign-manager")]
    [Authorize(BookingHotelPermissions.Hotels.AssignStaff)]
    public Task<HotelDto> AssignManagerAsync(Guid id, AssignHotelManagerDto input)
    {
        return _hotelAppService.AssignManagerAsync(id, input);
    }

    [HttpGet]
    [Route("check-name")]
    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public Task<bool> CheckNameExistsAsync([FromQuery] string name, [FromQuery] Guid? excludeId = null)
    {
        return _hotelAppService.CheckNameExistsAsync(name, excludeId);
    }

    [HttpGet]
    [Route("{id:guid}/images")]
    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public Task<List<HotelImageDto>> GetImagesAsync(Guid id)
    {
        return _hotelAppService.GetImagesAsync(id);
    }

    [HttpPost]
    [Route("{id:guid}/images")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<HotelImageDto> UploadImageAsync(
        Guid id,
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
        return await _hotelAppService.UploadImageAsync(id, content, caption, isPrimary);
    }

    [HttpPut]
    [Route("{id:guid}/images/{imageId:guid}")]
    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public Task<HotelImageDto> UpdateImageAsync(
        Guid id,
        Guid imageId,
        [FromBody] UpdateHotelImageDto input)
    {
        return _hotelAppService.UpdateImageAsync(id, imageId, input);
    }

    [HttpPut]
    [Route("{id:guid}/images/{imageId:guid}/file")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<HotelImageDto> ReplaceImageAsync(
        Guid id,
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
        return await _hotelAppService.ReplaceImageAsync(id, imageId, content, caption, isPrimary);
    }

    [HttpDelete]
    [Route("{id:guid}/images/{imageId:guid}")]
    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public Task DeleteImageAsync(Guid id, Guid imageId)
    {
        return _hotelAppService.DeleteImageAsync(id, imageId);
    }
}
