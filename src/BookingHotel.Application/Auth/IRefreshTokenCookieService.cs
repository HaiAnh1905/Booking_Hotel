using System;
using Volo.Abp.DependencyInjection;

namespace BookingHotel.Auth;

/// <summary>
/// Default no-op implementation used in non-HTTP hosts (e.g. Application/EF Core tests).
/// Replaced in HttpApi by HttpContextRefreshTokenCookieService.
/// </summary>
[Dependency(TryRegister = true)]
public class NullRefreshTokenCookieService : IRefreshTokenCookieService, ITransientDependency
{
    public string? GetRefreshToken() => null;

    public void SetRefreshToken(string rawToken, DateTime expiresAtUtc, bool isRememberMe)
    {
    }

    public void ClearRefreshToken()
    {
    }

    public string? GetClientIpAddress() => null;

    public string? GetUserAgent() => null;
}
