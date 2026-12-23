using System;
using BookingHotel.Auth;
using BookingHotel.Payments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Volo.Abp.Modularity;

namespace BookingHotel;

[DependsOn(
    typeof(BookingHotelApplicationModule),
    typeof(BookingHotelDomainTestModule)
)]
public class BookingHotelApplicationTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.Configure<VnPayOptions>(options =>
        {
            options.SimulatedSecret = "TestSimulatedSecretKey2026_BookingHotel!";
        });

        context.Services.AddSingleton<IHostEnvironment>(new TestHostEnvironment());

        var testCookieService = new InMemoryTestRefreshTokenCookieService();
        context.Services.Replace(ServiceDescriptor.Singleton<IRefreshTokenCookieService>(testCookieService));
        context.Services.AddSingleton(testCookieService);
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "BookingHotel.Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

public sealed class InMemoryTestRefreshTokenCookieService : IRefreshTokenCookieService
{
    public string? CurrentCookieToken { get; set; }
    public DateTime? LastExpiresAtUtc { get; private set; }
    public bool LastIsRememberMe { get; private set; }
    public int ClearCount { get; private set; }

    public string? GetRefreshToken() => CurrentCookieToken;

    public void SetRefreshToken(string rawToken, DateTime expiresAtUtc, bool isRememberMe)
    {
        CurrentCookieToken = rawToken;
        LastExpiresAtUtc = expiresAtUtc;
        LastIsRememberMe = isRememberMe;
    }

    public void ClearRefreshToken()
    {
        CurrentCookieToken = null;
        ClearCount++;
    }

    public string? GetClientIpAddress() => "127.0.0.1";

    public string? GetUserAgent() => "BookingHotel.TestAgent/1.0";

    public void Reset()
    {
        CurrentCookieToken = null;
        LastExpiresAtUtc = null;
        LastIsRememberMe = false;
        ClearCount = 0;
    }
}
