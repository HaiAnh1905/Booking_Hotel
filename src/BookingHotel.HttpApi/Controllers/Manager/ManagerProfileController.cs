using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Manager.Profile;
using BookingHotel.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Content;

namespace BookingHotel.HttpApi.Controllers.Manager;

[RemoteService(Name = "ManagerProfile")]
[Area("app")]
[Route("api/app/manager/profile")]
[Authorize(Roles = "HotelManager,TenantAdmin,SystemAdmin,admin")]
public class ManagerProfileController : BookingHotelController
{
    private readonly IManagerProfileAppService _profileAppService;

    public ManagerProfileController(IManagerProfileAppService profileAppService)
    {
        _profileAppService = profileAppService;
    }

    [HttpGet]
    public Task<ManagerProfileDto> GetAsync()
    {
        return _profileAppService.GetAsync();
    }

    [HttpPut]
    public Task<ManagerProfileDto> UpdateAsync([FromBody] UpdateManagerProfileDto input)
    {
        return _profileAppService.UpdateAsync(input);
    }

    [HttpPost("avatar")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<UploadAvatarResultDto> UploadAvatarAsync(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            throw new UserFriendlyException("Vui lòng chọn tệp ảnh đại diện hợp lệ.");
        }

        await using var stream = file.OpenReadStream();
        var content = new RemoteStreamContent(stream, file.FileName, file.ContentType, file.Length);
        return await _profileAppService.UploadAvatarAsync(content);
    }

    [HttpDelete("avatar")]
    public Task DeleteAvatarAsync()
    {
        return _profileAppService.DeleteAvatarAsync();
    }

    [HttpGet("avatar/{fileName}")]
    [AllowAnonymous]
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)]
    public IActionResult GetAvatarFile(string fileName)
    {
        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName != fileName)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(CustomerAvatarConsts.GetAvatarsDirectoryPath(), safeFileName);
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        var ext = Path.GetExtension(safeFileName).ToLowerInvariant();
        var contentType = ext switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        return PhysicalFile(fullPath, contentType);
    }

    [HttpPost("security/change-password")]
    public Task<ChangePasswordResultDto> ChangePasswordAsync([FromBody] CustomerChangePasswordDto input)
    {
        return _profileAppService.ChangePasswordAsync(input);
    }

    [HttpGet("security/sessions")]
    public Task<List<ActiveSessionDto>> GetActiveSessionsAsync()
    {
        return _profileAppService.GetActiveSessionsAsync();
    }

    [HttpPost("security/sessions/{tokenFamilyId:guid}/revoke")]
    public Task RevokeSessionAsync(Guid tokenFamilyId)
    {
        return _profileAppService.RevokeSessionAsync(tokenFamilyId);
    }

    [HttpPost("security/logout-all")]
    public Task LogoutAllDevicesAsync()
    {
        return _profileAppService.LogoutAllDevicesAsync();
    }
}
