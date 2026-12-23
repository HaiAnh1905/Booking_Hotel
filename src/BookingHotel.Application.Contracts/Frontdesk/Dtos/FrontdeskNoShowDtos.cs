using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;

namespace BookingHotel.Frontdesk.Dtos;

public class FrontdeskNoShowPreviewDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public BookingStatus BookingStatus { get; set; }
    public bool CanMarkNoShow { get; set; }
    public string? BlockReason { get; set; }
    public bool IsBeforeCutoff { get; set; }
    public DateTime EffectiveCutoffLocal { get; set; }
    public bool IsLateArrivalGuaranteed { get; set; }
    public DateTime? LateArrivalHoldUntil { get; set; }
    public string RatePlanName { get; set; } = string.Empty;
    public bool IsRefundable { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal EstimatedPenaltyAmount { get; set; }
    public decimal EstimatedRefundDueAmount { get; set; }
    public List<string> AssignedRoomNumbersToRelease { get; set; } = new();
}

public class FrontdeskMarkNoShowInput
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    [StringLength(500, MinimumLength = 5)]
    public string Reason { get; set; } = string.Empty;
}

public class NoShowExecutionResultDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public BookingStatus BookingStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal PenaltyAmountApplied { get; set; }
    public decimal RefundDueAmount { get; set; }
    public List<string> ReleasedRoomNumbers { get; set; } = new();
    public DateTime ProcessedAt { get; set; }
    public bool IsAutoNoShow { get; set; }
}

public class SetLateArrivalHoldInput
{
    [Required]
    public Guid HotelId { get; set; }

    public bool IsLateArrivalGuaranteed { get; set; }

    public DateTime? HoldUntil { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}

public class ReinstateNoShowPreviewDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string RoomTypeName { get; set; } = string.Empty;
    public int RoomsCount { get; set; }
    public DateTime OriginalCheckInDate { get; set; }
    public DateTime OriginalCheckOutDate { get; set; }
    public DateTime RemainingFromDate { get; set; }
    public DateTime RemainingToDate { get; set; }
    public bool IsAvailable { get; set; }
    public int AvailableRoomCount { get; set; }
    public bool CanReinstateDirectly { get; set; }
    public bool HasPendingApprovalTicket { get; set; }
    public string? UnavailableReason { get; set; }
}

public class ReinstateNoShowInput
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    [StringLength(500, MinimumLength = 5)]
    public string Reason { get; set; } = string.Empty;
}

public class ReinstateNoShowResultDto
{
    public bool RequiresApproval { get; set; }
    public Guid? ApprovalTicketId { get; set; }
    public bool Reinstated { get; set; }
    public BookingStatus BookingStatus { get; set; }
}
