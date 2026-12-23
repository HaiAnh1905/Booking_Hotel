using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Frontdesk.Profile;
using BookingHotel.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Content;

namespace BookingHotel.HttpApi.Controllers.Frontdesk;

[RemoteService(Name = "FrontdeskProfile")]
[Area("app")]
[Route("api/app/frontdesk/profile")]
[Authorize(Roles = "Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin")]
public class FrontdeskProfileController : BookingHotelController
{
    private readonly IFrontdeskProfileAppService _profileAppService;

    public FrontdeskProfileController(IFrontdeskProfileAppService profileAppService)
    {
        _profileAppService = profileAppService;
    }

    [HttpGet]
    public Task<FrontdeskProfileDto> GetAsync()
    {
        return _profileAppService.GetAsync();
    }

    [HttpPut]
    public Task<FrontdeskProfileDto> UpdateAsync([FromBody] UpdateFrontdeskProfileDto input)
    {
        return _profileAppService.UpdateAsync(input);
    }

    [HttpPost("avatar")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<UploadAvatarResultDto> UploadAvatarAsync(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            throw new UserFriendlyException(L["Profile:AvatarFileRequired"]);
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

        // F3: Kiểm tra whitelist phần mở rộng ảnh hợp lệ.
        var ext = Path.GetExtension(safeFileName).ToLowerInvariant();
        var contentType = ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };
        if (contentType == null)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(CustomerAvatarConsts.GetAvatarsDirectoryPath(), safeFileName);
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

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
