using System;

namespace BookingHotel.Profile;

[Serializable]
public class ProfileVerificationOtpCacheItem
{
    public Guid UserId { get; set; }
    public string Channel { get; set; } = string.Empty;
    public string TargetValue { get; set; } = string.Empty;
    public string OtpHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime LastSentAtUtc { get; set; }
    public int AttemptCount { get; set; }
}
