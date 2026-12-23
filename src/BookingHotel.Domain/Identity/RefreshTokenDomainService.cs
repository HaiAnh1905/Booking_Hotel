using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Identity;

public enum RefreshTokenRotationStatus
{
    Success = 0,
    InvalidToken = 1,
    Expired = 2,
    ReuseDetected = 3
}

public sealed record IssuedRefreshTokenResult(
    UserRefreshToken Entity,
    string RawToken);

public sealed record RotateRefreshTokenResult(
    RefreshTokenRotationStatus Status,
    UserRefreshToken? NewEntity,
    string? NewRawToken,
    Guid? UserId = null,
    Guid? TenantId = null,
    bool IsRememberMe = false);

public class RefreshTokenDomainService : DomainService
{
    public const int DefaultStandardExpirationHours = 24;
    public const int DefaultRememberMeExpirationDays = 15;
    public const int MaxRememberMeExpirationDays = 15; // Hiến pháp Điều IX

    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> FamilyLocks = new();

    private readonly IUserRefreshTokenRepository _repository;
    private readonly IConfiguration _configuration;

    public RefreshTokenDomainService(
        IUserRefreshTokenRepository repository,
        IConfiguration configuration)
    {
        _repository = repository;
        _configuration = configuration;
    }

    public virtual string GenerateRawToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public virtual string ComputeHash(string rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new ArgumentException("Raw token must not be empty.", nameof(rawToken));
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToBase64String(hashBytes);
    }

    public virtual DateTime CalculateExpiresAt(DateTime utcNow, bool rememberMe)
    {
        if (rememberMe)
        {
            var configuredDays = _configuration.GetValue<int?>("AuthServer:RememberMeRefreshTokenExpirationDays")
                ?? DefaultRememberMeExpirationDays;
            var safeDays = Math.Clamp(configuredDays, 1, MaxRememberMeExpirationDays);
            return utcNow.AddDays(safeDays);
        }

        var configuredHours = _configuration.GetValue<int?>("AuthServer:RefreshTokenExpirationHours")
            ?? DefaultStandardExpirationHours;
        var safeHours = Math.Clamp(configuredHours, 1, 24 * 7);
        return utcNow.AddHours(safeHours);
    }

    public virtual async Task<IssuedRefreshTokenResult> IssueAsync(
        Guid userId,
        Guid? tenantId,
        bool rememberMe,
        string? ipAddress = null,
        string? userAgent = null,
        DateTime? utcNowOverride = null,
        CancellationToken cancellationToken = default)
    {
        var utcNow = utcNowOverride ?? DateTime.UtcNow;
        var rawToken = GenerateRawToken();
        var tokenHash = ComputeHash(rawToken);
        var expiresAt = CalculateExpiresAt(utcNow, rememberMe);

        var entity = new UserRefreshToken(
            id: GuidGenerator.Create(),
            userId: userId,
            tenantId: tenantId,
            tokenFamilyId: GuidGenerator.Create(),
            tokenHash: tokenHash,
            isRememberMe: rememberMe,
            createdAt: utcNow,
            expiresAt: expiresAt,
            createdByIp: ipAddress,
            userAgent: userAgent);

        await _repository.InsertAsync(entity, autoSave: true, cancellationToken: cancellationToken);
        return new IssuedRefreshTokenResult(entity, rawToken);
    }

    public virtual async Task<RotateRefreshTokenResult> RotateAsync(
        string rawToken,
        string? ipAddress = null,
        string? userAgent = null,
        DateTime? utcNowOverride = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return new RotateRefreshTokenResult(RefreshTokenRotationStatus.InvalidToken, null, null);
        }

        var utcNow = utcNowOverride ?? DateTime.UtcNow;
        var tokenHash = ComputeHash(rawToken);
        var existing = await _repository.FindByTokenHashAsync(tokenHash, cancellationToken);
        if (existing == null)
        {
            return new RotateRefreshTokenResult(RefreshTokenRotationStatus.InvalidToken, null, null);
        }

        var familyLock = FamilyLocks.GetOrAdd(existing.TokenFamilyId, _ => new SemaphoreSlim(1, 1));
        await familyLock.WaitAsync(cancellationToken);
        try
        {
            // Re-read inside lock to guarantee latest state
            existing = await _repository.FindByTokenHashAsync(tokenHash, cancellationToken);
            if (existing == null)
            {
                return new RotateRefreshTokenResult(RefreshTokenRotationStatus.InvalidToken, null, null);
            }

            if (existing.IsRevoked)
            {
                // Reuse Detection: revoke all remaining active tokens in the same family
                await RevokeFamilyInternalAsync(existing.TokenFamilyId, utcNow, "TokenReuseDetected", cancellationToken);
                return new RotateRefreshTokenResult(
                    RefreshTokenRotationStatus.ReuseDetected,
                    null,
                    null,
                    existing.UserId,
                    existing.TenantId,
                    existing.IsRememberMe);
            }

            if (existing.IsExpired(utcNow))
            {
                existing.Revoke(utcNow, "Expired");
                await _repository.UpdateAsync(existing, autoSave: true, cancellationToken: cancellationToken);
                return new RotateRefreshTokenResult(
                    RefreshTokenRotationStatus.Expired,
                    null,
                    null,
                    existing.UserId,
                    existing.TenantId,
                    existing.IsRememberMe);
            }

            var newRawToken = GenerateRawToken();
            var newTokenHash = ComputeHash(newRawToken);

            // Preserve absolute ExpiresAt of the token family (Hiến pháp Điều IX)
            var nextToken = new UserRefreshToken(
                id: GuidGenerator.Create(),
                userId: existing.UserId,
                tenantId: existing.TenantId,
                tokenFamilyId: existing.TokenFamilyId,
                tokenHash: newTokenHash,
                isRememberMe: existing.IsRememberMe,
                createdAt: utcNow,
                expiresAt: existing.ExpiresAt,
                createdByIp: ipAddress ?? existing.CreatedByIp,
                userAgent: userAgent ?? existing.UserAgent);

            existing.Revoke(utcNow, "Rotated", newTokenHash);

            await _repository.UpdateAsync(existing, autoSave: false, cancellationToken: cancellationToken);
            await _repository.InsertAsync(nextToken, autoSave: true, cancellationToken: cancellationToken);

            return new RotateRefreshTokenResult(
                RefreshTokenRotationStatus.Success,
                nextToken,
                newRawToken,
                nextToken.UserId,
                nextToken.TenantId,
                nextToken.IsRememberMe);
        }
        finally
        {
            familyLock.Release();
        }
    }

    public virtual async Task<UserRefreshToken?> RevokeByRawTokenAsync(
        string? rawToken,
        string reason = "UserLogout",
        bool revokeAllUserSessions = false,
        DateTime? utcNowOverride = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var utcNow = utcNowOverride ?? DateTime.UtcNow;
        var tokenHash = ComputeHash(rawToken);
        var existing = await _repository.FindByTokenHashAsync(tokenHash, cancellationToken);
        if (existing == null)
        {
            return null;
        }

        if (revokeAllUserSessions)
        {
            await RevokeAllForUserAsync(existing.UserId, "LogoutAll", utcNow, cancellationToken);
            return existing;
        }

        await RevokeFamilyInternalAsync(existing.TokenFamilyId, utcNow, reason, cancellationToken);
        return existing;
    }

    public virtual async Task<int> RevokeAllForUserAsync(
        Guid userId,
        string reason,
        DateTime? utcNowOverride = null,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return 0;
        }

        var utcNow = utcNowOverride ?? DateTime.UtcNow;
        var activeTokens = await _repository.GetActiveByUserIdAsync(userId, utcNow, cancellationToken);
        if (activeTokens.Count == 0)
        {
            return 0;
        }

        foreach (var token in activeTokens)
        {
            token.Revoke(utcNow, reason);
        }

        await _repository.UpdateManyAsync(activeTokens, autoSave: true, cancellationToken: cancellationToken);
        return activeTokens.Count;
    }

    private async Task RevokeFamilyInternalAsync(
        Guid tokenFamilyId,
        DateTime utcNow,
        string reason,
        CancellationToken cancellationToken)
    {
        var activeInFamily = await _repository.GetActiveByFamilyIdAsync(tokenFamilyId, cancellationToken);
        if (activeInFamily.Count == 0)
        {
            return;
        }

        foreach (var token in activeInFamily)
        {
            token.Revoke(utcNow, reason);
        }

        await _repository.UpdateManyAsync(activeInFamily, autoSave: true, cancellationToken: cancellationToken);
    }
}
