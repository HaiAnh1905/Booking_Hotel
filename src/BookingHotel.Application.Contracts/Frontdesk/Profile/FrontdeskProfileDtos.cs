using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BookingHotel.Frontdesk.Profile;

public class FrontdeskAssignedHotelDto
{
    public Guid HotelId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? City { get; set; }
    public string? Address { get; set; }
    public bool IsOperating { get; set; }
    public bool IsPrimary { get; set; }
}

public class FrontdeskProfileStatsDto
{
    public int HandledStayOperationsCount { get; set; }
    public int SubmittedApprovalsCount { get; set; }
    public int RecordedPaymentsCount { get; set; }
}

public class FrontdeskProfileDto
{
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Address { get; set; }
    public DateTime CreationTime { get; set; }
    public bool IsActive { get; set; }
    public bool HasPassword { get; set; }
    public string? TenantName { get; set; }
    public List<string> Roles { get; set; } = new();
    public FrontdeskAssignedHotelDto? AssignedHotel { get; set; }
    public DateTime? LastProfileUpdatedAt { get; set; }
    public DateTime? LastPasswordChangedAt { get; set; }
    public FrontdeskProfileStatsDto Stats { get; set; } = new();
}

public class UpdateFrontdeskProfileDto
{
    [Required]
    [StringLength(64)]
    public string FirstName { get; set; } = string.Empty;

    [StringLength(64)]
    public string? LastName { get; set; }

    [StringLength(32)]
    public string? PhoneNumber { get; set; }

    [StringLength(32)]
    public string? DateOfBirth { get; set; }

    [StringLength(32)]
    public string? Gender { get; set; }

    [StringLength(512)]
    public string? Address { get; set; }
}
