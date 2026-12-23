using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;

namespace BookingHotel.Auth;

public class GoogleTokenInfo
{
    [JsonPropertyName("sub")]
    public string Subject { get; set; } = default!;

    [JsonPropertyName("email")]
    public string Email { get; set; } = default!;

    [JsonPropertyName("aud")]
    public string? Audience { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("email_verified")]
    public string? EmailVerifiedString { get; set; }

    public bool IsEmailVerified => bool.TryParse(EmailVerifiedString, out var v) && v;
}

public interface IGoogleTokenValidator
{
    Task<GoogleTokenInfo?> ValidateAsync(string idToken);
}

public class GoogleTokenValidator : IGoogleTokenValidator, ITransientDependency
{
    private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly IConfiguration _configuration;
    private readonly ILogger<GoogleTokenValidator> _logger;
    private readonly IHostEnvironment? _hostEnvironment;

    public GoogleTokenValidator(
        IConfiguration configuration,
        ILogger<GoogleTokenValidator> logger,
        IHostEnvironment? hostEnvironment = null)
    {
        _configuration = configuration;
        _logger = logger;
        _hostEnvironment = hostEnvironment;
    }

    public async Task<GoogleTokenInfo?> ValidateAsync(string idToken)
    {
        if (string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        // 1. Chỉ cho phép bypass khi đang ở môi trường Development VÀ cờ BypassInDevelopment = true
        var isDevelopment = _hostEnvironment?.IsDevelopment() == true;
        var bypass = isDevelopment && _configuration.GetValue<bool>("Authentication:Google:BypassInDevelopment", false);
        if (bypass)
        {
            _logger.LogWarning("Google ID token validation bypassed in Development environment.");
            return ParseJwtClaimsForDevelopment(idToken);
        }

        var expectedClientId = _configuration["Authentication:Google:ClientId"]?.Trim();
        if (string.IsNullOrWhiteSpace(expectedClientId))
        {
            _logger.LogError("Authentication:Google:ClientId is not configured. Rejecting Google ID token.");
            return null;
        }

        try
        {
            // 2. Xác thực online qua Google tokeninfo endpoint (fail-closed, không fallback)
            var url = $"https://oauth2.googleapis.com/tokeninfo?id_token={Uri.EscapeDataString(idToken)}";
            var response = await HttpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google tokeninfo validation failed with status {StatusCode}.", response.StatusCode);
                return null;
            }

            var tokenInfo = await response.Content.ReadFromJsonAsync<GoogleTokenInfo>();
            if (tokenInfo == null ||
                string.IsNullOrWhiteSpace(tokenInfo.Subject) ||
                string.IsNullOrWhiteSpace(tokenInfo.Email))
            {
                _logger.LogWarning("Google tokeninfo payload missing required sub/email claims.");
                return null;
            }

            if (!string.Equals(tokenInfo.Audience?.Trim(), expectedClientId, StringComparison.Ordinal))
            {
                _logger.LogWarning("Google ID token audience mismatch. Expected ClientId does not match token aud.");
                return null;
            }

            if (!tokenInfo.IsEmailVerified)
            {
                _logger.LogWarning("Google ID token rejected because email_verified is not true.");
                return null;
            }

            return tokenInfo;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception when validating Google ID Token. Rejecting token.");
            return null;
        }
    }

    private GoogleTokenInfo? ParseJwtClaimsForDevelopment(string idToken)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            if (!handler.CanReadToken(idToken))
            {
                return null;
            }

            var token = handler.ReadJwtToken(idToken);
            var sub = token.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub || c.Type == ClaimTypes.NameIdentifier)?.Value;
            var email = token.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Email || c.Type == ClaimTypes.Email)?.Value;
            var name = token.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Name || c.Type == ClaimTypes.Name)?.Value;
            var aud = token.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Aud)?.Value;
            var emailVerified = token.Claims.FirstOrDefault(c => c.Type == "email_verified")?.Value;

            if (string.IsNullOrWhiteSpace(sub) || string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            return new GoogleTokenInfo
            {
                Subject = sub,
                Email = email,
                Audience = aud,
                Name = name,
                EmailVerifiedString = emailVerified ?? "true"
            };
        }
        catch
        {
            return null;
        }
    }
}

