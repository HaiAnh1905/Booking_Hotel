using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;

namespace BookingHotel.Manager.Hotels;

public class LateCheckOutFeeTierDto
{
    [Required]
    [StringLength(8)]
    public string FromTime { get; set; } = string.Empty;

    [Required]
    [StringLength(8)]
    public string ToTime { get; set; } = string.Empty;

    public LateCheckOutFeeType FeeType { get; set; }

    [Range(0, 100_000_000)]
    public decimal FeeValue { get; set; }
}

public class HotelCheckOutPolicyDto
{
    public Guid HotelId { get; set; }
    public string StandardCheckOutTime { get; set; } = "12:00";
    public int CheckOutGraceMinutes { get; set; } = 15;
    public int CheckOutAlertLeadMinutes { get; set; } = 60;
    public bool AllowLateCheckOut { get; set; } = true;
    public string LatestAllowedCheckOutTime { get; set; } = "21:00";
    public List<LateCheckOutFeeTierDto> LateCheckOutTiers { get; set; } = new();
    public EarlyCheckOutPenaltyType EarlyCheckOutPenaltyType { get; set; } = EarlyCheckOutPenaltyType.Free;
    public decimal EarlyCheckOutPenaltyValue { get; set; }
}

public class UpdateHotelCheckOutPolicyDto
{
    [Range(0, 60)]
    public int CheckOutGraceMinutes { get; set; } = 15;

    [Range(15, 180)]
    public int CheckOutAlertLeadMinutes { get; set; } = 60;

    public bool AllowLateCheckOut { get; set; } = true;

    [Required]
    [StringLength(8)]
    public string LatestAllowedCheckOutTime { get; set; } = "21:00";

    [Required]
    public List<LateCheckOutFeeTierDto> LateCheckOutTiers { get; set; } = new();

    public EarlyCheckOutPenaltyType EarlyCheckOutPenaltyType { get; set; } = EarlyCheckOutPenaltyType.Free;

    [Range(0, 100)]
    public decimal EarlyCheckOutPenaltyValue { get; set; }
}
