using System;
using Volo.Abp.Domain.Entities;

namespace BookingHotel.Identity;

public class UserRefreshToken : Entity<Guid>
{
    public const int MaxTokenHashLength = 128;
    public const int MaxRevokedReasonLength = 128;
    public const int MaxIpAddressLength = 64;
    public const int MaxUserAgentLength = 512;

    public Guid UserId { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid TokenFamilyId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public bool IsRememberMe { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    public string? CreatedByIp { get; private set; }
    public string? UserAgent { get; private set; }

    protected UserRefreshToken()
    {
    }

    public UserRefreshToken(
        Guid id,
        Guid userId,
        Guid? tenantId,
        Guid tokenFamilyId,
        string tokenHash,
        bool isRememberMe,
        DateTime createdAt,
        DateTime expiresAt,
        string? createdByIp = null,
        string? userAgent = null)
        : base(id)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId must not be empty.", nameof(userId));
        }

        if (tokenFamilyId == Guid.Empty)
        {
            throw new ArgumentException("TokenFamilyId must not be empty.", nameof(tokenFamilyId));
        }

        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new ArgumentException("TokenHash must not be empty.", nameof(tokenHash));
        }

        UserId = userId;
        TenantId = tenantId;
        TokenFamilyId = tokenFamilyId;
        TokenHash = tokenHash.Trim();
        IsRememberMe = isRememberMe;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        CreatedByIp = Truncate(createdByIp, MaxIpAddressLength);
        UserAgent = Truncate(userAgent, MaxUserAgentLength);
    }

    public bool IsRevoked => RevokedAt.HasValue;

    public bool IsExpired(DateTime utcNow) => ExpiresAt <= utcNow;

    public bool IsActive(DateTime utcNow) => !IsRevoked && !IsExpired(utcNow);

    public void Revoke(DateTime utcNow, string reason, string? replacedByTokenHash = null)
    {
        if (RevokedAt.HasValue)
        {
            return;
        }

        RevokedAt = utcNow;
        RevokedReason = Truncate(reason, MaxRevokedReasonLength);
        ReplacedByTokenHash = Truncate(replacedByTokenHash, MaxTokenHashLength);
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
