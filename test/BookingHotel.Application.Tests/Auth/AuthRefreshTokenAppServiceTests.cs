using System;
using System.Threading.Tasks;
using BookingHotel.Auth;
using BookingHotel.Auth.Dtos;
using Microsoft.AspNetCore.Identity;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Xunit;

namespace BookingHotel.Auth;

public abstract class AuthRefreshTokenAppServiceTests<TStartupModule> : BookingHotelApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IAuthAppService _authAppService;
    private readonly IdentityUserManager _userManager;
    private readonly InMemoryTestRefreshTokenCookieService _cookieService;

    protected AuthRefreshTokenAppServiceTests()
    {
        _authAppService = GetRequiredService<IAuthAppService>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _cookieService = GetRequiredService<InMemoryTestRefreshTokenCookieService>();
    }

    [Fact]
    public async Task Login_Issues_ShortLived_AccessToken_And_Rotates_RefreshToken_With_ReuseDetection()
    {
        _cookieService.Reset();
        var email = $"rt_user_{Guid.NewGuid():N}@bookinghotel.test";
        await CreateTestUserAsync(email, "Pass@12345!");

        // 1. Login -> short-lived Access Token (15m = 900s) + Refresh Cookie set
        var loginRes = await _authAppService.LoginWithEmailAsync(new LoginWithEmailDto
        {
            Email = email,
            Password = "Pass@12345!",
            RememberMe = false
        });

        loginRes.IsSuccess.ShouldBeTrue();
        loginRes.AccessToken.ShouldNotBeNullOrWhiteSpace();
        loginRes.ExpiresIn.ShouldBe(900);
        var rt1 = _cookieService.CurrentCookieToken;
        rt1.ShouldNotBeNullOrWhiteSpace();

        // 2. Refresh -> rotates RT-1 to RT-2
        var refreshRes = await _authAppService.RefreshAsync();
        refreshRes.IsSuccess.ShouldBeTrue();
        refreshRes.AccessToken.ShouldNotBeNullOrWhiteSpace();
        refreshRes.ExpiresIn.ShouldBe(900);
        var rt2 = _cookieService.CurrentCookieToken;
        rt2.ShouldNotBeNullOrWhiteSpace();
        rt2.ShouldNotBe(rt1);

        // 3. Reuse Detection -> replaying RT-1 throws 401 and revokes RT-2 as well
        _cookieService.CurrentCookieToken = rt1;
        await Should.ThrowAsync<AbpAuthorizationException>(() => _authAppService.RefreshAsync());
        _cookieService.CurrentCookieToken.ShouldBeNull();

        _cookieService.CurrentCookieToken = rt2;
        await Should.ThrowAsync<AbpAuthorizationException>(() => _authAppService.RefreshAsync());
    }

    [Fact]
    public async Task Logout_Revokes_Session_And_Clears_Cookie()
    {
        _cookieService.Reset();
        var email = $"logout_user_{Guid.NewGuid():N}@bookinghotel.test";
        await CreateTestUserAsync(email, "Pass@12345!");

        await _authAppService.LoginWithEmailAsync(new LoginWithEmailDto
        {
            Email = email,
            Password = "Pass@12345!"
        });
        var rt = _cookieService.CurrentCookieToken;
        rt.ShouldNotBeNullOrWhiteSpace();

        await _authAppService.LogoutAsync();
        _cookieService.CurrentCookieToken.ShouldBeNull();

        // Replaying logged-out token fails with 401
        _cookieService.CurrentCookieToken = rt;
        await Should.ThrowAsync<AbpAuthorizationException>(() => _authAppService.RefreshAsync());
    }

    [Fact]
    public async Task Deactivated_User_Cannot_Refresh_Session()
    {
        _cookieService.Reset();
        var email = $"inactive_user_{Guid.NewGuid():N}@bookinghotel.test";
        var user = await CreateTestUserAsync(email, "Pass@12345!");

        await _authAppService.LoginWithEmailAsync(new LoginWithEmailDto
        {
            Email = email,
            Password = "Pass@12345!"
        });
        _cookieService.CurrentCookieToken.ShouldNotBeNullOrWhiteSpace();

        // Deactivate account
        await WithUnitOfWorkAsync(async () =>
        {
            var fresh = await _userManager.FindByIdAsync(user.Id.ToString());
            fresh!.SetIsActive(false);
            await _userManager.UpdateAsync(fresh);
        });

        await Should.ThrowAsync<AbpAuthorizationException>(() => _authAppService.RefreshAsync());
        _cookieService.CurrentCookieToken.ShouldBeNull();
    }

    private async Task<IdentityUser> CreateTestUserAsync(string email, string password)
    {
        IdentityUser? created = null;
        await WithUnitOfWorkAsync(async () =>
        {
            var user = new IdentityUser(Guid.NewGuid(), email.Split('@')[0], email);
            user.SetIsActive(true);
            (await _userManager.CreateAsync(user, password)).CheckErrors();
            created = user;
        });
        return created!;
    }
}
