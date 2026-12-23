using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace BookingHotel.Profile;

public interface ICustomerProfileAppService : IApplicationService
{
    Task<CustomerProfileDto> GetAsync();
    Task<CustomerProfileDto> UpdateAsync(UpdateCustomerProfileDto input);
    Task<UploadAvatarResultDto> UploadAvatarAsync(IRemoteStreamContent file);
    Task DeleteAvatarAsync();

    Task<RequestOtpResultDto> RequestEmailChangeAsync(RequestEmailChangeDto input);
    Task<CustomerProfileDto> ConfirmEmailChangeAsync(ConfirmEmailChangeDto input);

    Task<RequestOtpResultDto> RequestPhoneChangeAsync(RequestPhoneChangeDto input);
    Task<CustomerProfileDto> ConfirmPhoneChangeAsync(ConfirmPhoneChangeDto input);

    Task<ChangePasswordResultDto> ChangePasswordAsync(CustomerChangePasswordDto input);
    Task<List<ActiveSessionDto>> GetActiveSessionsAsync();
    Task RevokeSessionAsync(Guid tokenFamilyId);
    Task LogoutAllDevicesAsync();

    Task<CustomerProfileDto> LinkGoogleAsync(LinkGoogleAccountDto input);
    Task<CustomerProfileDto> UnlinkGoogleAsync();
}
