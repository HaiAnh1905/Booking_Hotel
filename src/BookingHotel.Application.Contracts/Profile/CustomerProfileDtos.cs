using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BookingHotel.Profile;

public class CustomerProfileStatsDto
{
    public int TotalBookings { get; set; }
    public int CompletedBookings { get; set; }
    public int ActiveBookings { get; set; }
    public int TotalStayedNights { get; set; }
}

public class CustomerProfileDto
{
    public Guid CustomerId { get; set; }
    public string? AvatarUrl { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool EmailConfirmed { get; set; }
    public string? PhoneNumber { get; set; }
    public bool PhoneNumberConfirmed { get; set; }
    public string? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Nationality { get; set; }
    public string? Address { get; set; }
    public DateTime CreationTime { get; set; }
    public bool IsActive { get; set; }
    public bool HasPassword { get; set; }
    public bool IsGoogleLinked { get; set; }
    public string? GoogleEmail { get; set; }
    public List<string> LoginMethods { get; set; } = new();
    public DateTime? LastProfileUpdatedAt { get; set; }
    public DateTime? NextProfileUpdateAllowedAt { get; set; }
    public DateTime? LastPasswordChangedAt { get; set; }
    public DateTime? NextPasswordChangeAllowedAt { get; set; }
    public CustomerProfileStatsDto Stats { get; set; } = new();
}

public class UpdateCustomerProfileDto
{
    [Required]
    [StringLength(64)]
    public string FirstName { get; set; } = string.Empty;

    [StringLength(64)]
    public string? LastName { get; set; }

    [StringLength(32)]
    public string? DateOfBirth { get; set; }

    [StringLength(32)]
    public string? Gender { get; set; }

    [StringLength(64)]
    public string? Nationality { get; set; }

    [StringLength(512)]
    public string? Address { get; set; }
}

public class UploadAvatarResultDto
{
    public string AvatarUrl { get; set; } = string.Empty;
}

public class RequestEmailChangeDto
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string NewEmail { get; set; } = string.Empty;
}

public class ConfirmEmailChangeDto
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string NewEmail { get; set; } = string.Empty;

    [Required]
    [StringLength(10)]
    public string OtpCode { get; set; } = string.Empty;
}

public class RequestPhoneChangeDto
{
    [Required]
    [StringLength(32)]
    public string NewPhoneNumber { get; set; } = string.Empty;
}

public class ConfirmPhoneChangeDto
{
    [Required]
    [StringLength(32)]
    public string NewPhoneNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(10)]
    public string OtpCode { get; set; } = string.Empty;
}

public class RequestOtpResultDto
{
    public int ExpiresInSeconds { get; set; }
    public int CooldownSeconds { get; set; }
    public string DeliveryChannel { get; set; } = string.Empty;
    public string MaskedDestination { get; set; } = string.Empty;
}

public class CustomerChangePasswordDto
{
    [StringLength(128)]
    public string? CurrentPassword { get; set; }

    [Required]
    [StringLength(128, MinimumLength = 6)]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 6)]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ChangePasswordResultDto
{
    public int RevokedOtherSessionsCount { get; set; }
}

public class ActiveSessionDto
{
    public Guid TokenFamilyId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string? UserAgent { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsCurrentSession { get; set; }
}

public class LinkGoogleAccountDto
{
    [Required]
    public string IdToken { get; set; } = string.Empty;
}
