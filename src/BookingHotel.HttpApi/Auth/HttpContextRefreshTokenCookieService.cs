using System;
using BookingHotel.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Volo.Abp.DependencyInjection;

namespace BookingHotel.HttpApi.Auth;

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IRefreshTokenCookieService))]
public class HttpContextRefreshTokenCookieService : IRefreshTokenCookieService, ITransientDependency
{
    public const string RefreshTokenCookieName = "bh_refresh_token";
    public const string RefreshTokenCookiePath = "/api/app/auth";

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _hostEnvironment;

    public HttpContextRefreshTokenCookieService(
        IHttpContextAccessor httpContextAccessor,
        IConfiguration configuration,
        IHostEnvironment hostEnvironment)
    {
        _httpContextAccessor = httpContextAccessor;
        _configuration = configuration;
        _hostEnvironment = hostEnvironment;
    }

    public string? GetRefreshToken()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context == null)
        {
            return null;
        }

        return context.Request.Cookies.TryGetValue(RefreshTokenCookieName, out var token)
            ? token
            : null;
    }

    public void SetRefreshToken(string rawToken, DateTime expiresAtUtc, bool isRememberMe)
    {
        var context = _httpContextAccessor.HttpContext;
        if (context == null || string.IsNullOrWhiteSpace(rawToken))
        {
            return;
        }

        var options = BuildBaseCookieOptions();
        options.Expires = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc));

        context.Response.Cookies.Append(RefreshTokenCookieName, rawToken, options);
    }

    public void ClearRefreshToken()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context == null)
        {
            return;
        }

        var options = BuildBaseCookieOptions();
        options.Expires = DateTimeOffset.UnixEpoch;
        context.Response.Cookies.Delete(RefreshTokenCookieName, options);
    }

    public string? GetClientIpAddress()
    {
        var context = _httpContextAccessor.HttpContext;
        return context?.Connection.RemoteIpAddress?.ToString();
    }

    public string? GetUserAgent()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context == null)
        {
            return null;
        }

        return context.Request.Headers.TryGetValue("User-Agent", out var ua)
            ? ua.ToString()
            : null;
    }

    private CookieOptions BuildBaseCookieOptions()
    {
        var configuredSameSite = _configuration["AuthServer:RefreshTokenCookieSameSite"];
        var sameSite = ResolveSameSiteMode(configuredSameSite, _hostEnvironment.IsDevelopment());

        var configuredSecure = _configuration.GetValue<bool?>("AuthServer:RefreshTokenCookieSecure");
        var secure = configuredSecure ?? true;

        // Browsers require Secure=true whenever SameSite=None
        if (sameSite == SameSiteMode.None)
        {
            secure = true;
        }

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = RefreshTokenCookiePath,
            IsEssential = true
        };
    }

    private static SameSiteMode ResolveSameSiteMode(string? configured, bool isDevelopment)
    {
        if (!string.IsNullOrWhiteSpace(configured) &&
            Enum.TryParse<SameSiteMode>(configured.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return isDevelopment ? SameSiteMode.None : SameSiteMode.Lax;
    }
}
