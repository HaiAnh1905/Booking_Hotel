using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Profile;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace BookingHotel.Frontdesk.Profile;

public interface IFrontdeskProfileAppService : IApplicationService
{
    Task<FrontdeskProfileDto> GetAsync();
    Task<FrontdeskProfileDto> UpdateAsync(UpdateFrontdeskProfileDto input);
    Task<UploadAvatarResultDto> UploadAvatarAsync(IRemoteStreamContent file);
    Task DeleteAvatarAsync();

    Task<ChangePasswordResultDto> ChangePasswordAsync(CustomerChangePasswordDto input);
    Task<List<ActiveSessionDto>> GetActiveSessionsAsync();
    Task RevokeSessionAsync(Guid tokenFamilyId);
    Task LogoutAllDevicesAsync();
}
