using System;

namespace BookingHotel.Auth;

public interface IRefreshTokenCookieService
{
    string? GetRefreshToken();
    void SetRefreshToken(string rawToken, DateTime expiresAtUtc, bool isRememberMe);
    void ClearRefreshToken();
    string? GetClientIpAddress();
    string? GetUserAgent();
}
