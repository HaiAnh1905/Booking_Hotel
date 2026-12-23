using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Frontdesk;

namespace BookingHotel.Manager.Hotels;

public class HotelImageDto
{
    public Guid Id { get; set; }
    public Guid HotelId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string PublicId { get; set; } = string.Empty;
    public string? Caption { get; set; }
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
}

public class UpdateHotelImageDto
{
    [StringLength(500)]
    public string? Caption { get; set; }

    public bool IsPrimary { get; set; }

    public int SortOrder { get; set; }
}

public class ReorderHotelImagesDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public List<Guid> ImageIds { get; set; } = new();
}

public class ManagerHotelProfileDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int StarRating { get; set; }
    public int RoomCount { get; set; }
    public string ManagerName { get; set; } = string.Empty;
    public TimeSpan StandardCheckInTime { get; set; }
    public TimeSpan StandardCheckOutTime { get; set; }
    public int TurnoverBufferMinutes { get; set; } = 60;
    public bool AllowEarlyCheckIn { get; set; } = true;
    public TimeSpan EarliestAllowedCheckInTime { get; set; } = new(6, 0, 0);
    public List<EarlyCheckInFeeTierDto> EarlyCheckInTiers { get; set; } = new();
    public bool AutoNoShowEnabled { get; set; } = true;
    public TimeSpan NoShowCutoffTime { get; set; } = new(23, 59, 0);
    public bool NoShowCutoffNextDay { get; set; }
    public string? Description { get; set; }
    public string? AmenitiesJson { get; set; }
    public string? HouseRules { get; set; }
    public List<HotelImageDto> Images { get; set; } = new();
}

public class UpdateManagerHotelProfileDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    [StringLength(512)]
    public string Address { get; set; } = string.Empty;

    [Required]
    [StringLength(128)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    [Required]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    public TimeSpan StandardCheckInTime { get; set; }

    public TimeSpan StandardCheckOutTime { get; set; }

    [Range(0, 240)]
    public int? TurnoverBufferMinutes { get; set; }

    public bool ConfirmExceedStandardGap { get; set; }

    public bool? AllowEarlyCheckIn { get; set; }

    public TimeSpan? EarliestAllowedCheckInTime { get; set; }

    public List<EarlyCheckInFeeTierDto>? EarlyCheckInTiers { get; set; }

    public bool? AutoNoShowEnabled { get; set; }

    public TimeSpan? NoShowCutoffTime { get; set; }

    public bool? NoShowCutoffNextDay { get; set; }

    [StringLength(4000)]
    public string? Description { get; set; }

    [StringLength(4000)]
    public string? AmenitiesJson { get; set; }

    [StringLength(4000)]
    public string? HouseRules { get; set; }
}
