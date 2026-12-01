using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Approvals;
using BookingHotel.Bookings;

namespace BookingHotel.Frontdesk.Dtos;

public class CheckOutApprovalTicketSummaryDto
{
    public Guid TicketId { get; set; }
    public ApprovalTicketType TicketType { get; set; }
    public ApprovalTicketStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? ReviewedByManagerName { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }
}

public class FrontdeskCheckOutPreviewDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public FrontdeskCheckOutMode Mode { get; set; }
    public DateTime HotelNow { get; set; }
    public string StandardCheckOutTime { get; set; } = "12:00";
    public DateTime EffectiveCheckOutDeadline { get; set; }
    public int GraceMinutes { get; set; }
    public int OverdueMinutes { get; set; }
    public int OverdueDays { get; set; }
    public int RoomsCount { get; set; }
    public DateTime OriginalCheckOutDate { get; set; }
    public DateTime EffectiveCheckOutDate { get; set; }
    public int StayedNights { get; set; }
    public int ReleasedNights { get; set; }
    public bool IsNonRefundableRatePlan { get; set; }
    public decimal StayedNightsAmount { get; set; }
    public decimal UnusedNightsAmount { get; set; }
    public decimal EarlyCheckInFee { get; set; }
    public decimal CalculatedEarlyCheckOutPenalty { get; set; }
    public decimal ExistingLateCheckOutFee { get; set; }
    public decimal CalculatedLateCheckOutTotalFee { get; set; }
    public decimal CalculatedLateCheckOutDeltaFee { get; set; }
    public decimal CurrentTotalAmount { get; set; }
    public decimal ProjectedTotalAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal ProjectedOutstandingAmount { get; set; }
    public decimal ProjectedRefundDueAmount { get; set; }
    public bool CanWaiveFeeOrPenalty { get; set; }
    public bool CanCheckoutWithOutstandingBalance { get; set; }
    public CheckOutApprovalTicketSummaryDto? LatestApprovalTicket { get; set; }
    public List<LinkedStayBookingSummaryDto> LinkedGroupBookings { get; set; } = new();
}

public class FrontdeskLateCheckOutPreviewInputDto
{
    [Required]
    [StringLength(8)]
    public string RequestedCheckOutTime { get; set; } = "15:00";
}

public class LateCheckOutReplacementRoomDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string Floor { get; set; } = string.Empty;
    public string HousekeepingStatus { get; set; } = string.Empty;
}

public class LateCheckOutRoomConflictDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public string ConflictType { get; set; } = "NextBooking";
    public Guid? NextBookingId { get; set; }
    public string? NextBookingCode { get; set; }
    public string? NextGuestFullName { get; set; }
    public DateTime? NextPlannedCheckInDateTime { get; set; }
    public string? ClosureReason { get; set; }
    public List<LateCheckOutReplacementRoomDto> ReplacementRooms { get; set; } = new();
}

public class FrontdeskLateCheckOutPreviewDto
{
    public Guid BookingId { get; set; }
    public bool CanApprove { get; set; }
    public string? BlockReason { get; set; }
    public DateTime RequestedCheckOutDateTime { get; set; }
    public string StandardCheckOutTime { get; set; } = "12:00";
    public string LatestAllowedCheckOutTime { get; set; } = "21:00";
    public bool AllowLateCheckOut { get; set; }
    public int TurnoverBufferMinutes { get; set; }
    public decimal LastNightUnitRate { get; set; }
    public int RoomsCount { get; set; }
    public decimal ExistingLateCheckOutFee { get; set; }
    public decimal CalculatedTotalLateCheckOutFee { get; set; }
    public decimal CalculatedDeltaFee { get; set; }
    public decimal ProjectedTotalAmount { get; set; }
    public decimal ProjectedOutstandingAmount { get; set; }
    public bool CanWaiveFee { get; set; }
    public bool CanCancelExistingLateCheckOut { get; set; }
    public string? ApprovedLateCheckOutTime { get; set; }
    public CheckOutApprovalTicketSummaryDto? LatestApprovalTicket { get; set; }
    public List<LateCheckOutRoomConflictDto> Conflicts { get; set; } = new();
}

public class FrontdeskApproveLateCheckOutInputDto
{
    [Required]
    [StringLength(8)]
    public string RequestedCheckOutTime { get; set; } = "15:00";

    [Range(0, 1_000_000_000)]
    public decimal ExpectedDeltaFee { get; set; }

    public bool GuestConfirmedFee { get; set; }

    public bool WaiveFee { get; set; }

    [StringLength(500)]
    public string? WaiveReason { get; set; }
}

public class ConfirmEarlyCheckOutRefundInputDto
{
    [Required]
    [StringLength(128)]
    public string RefundMethod { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Notes { get; set; }
}

public class FrontdeskStayAlertItemDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string GuestFullName { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public List<string> RoomNumbers { get; set; } = new();
    public FrontdeskStayAlertType AlertType { get; set; }
    public FrontdeskStayAlertSeverity Severity { get; set; }
    public DateTime DeadlineDateTime { get; set; }
    public int MinutesDelta { get; set; }
    public bool HasSameDayNextBooking { get; set; }
    public string? NextBookingCode { get; set; }
    public bool HasApprovedLateCheckOut { get; set; }
}

public class FrontdeskStayAlertsDto
{
    public Guid HotelId { get; set; }
    public DateTime HotelNow { get; set; }
    public int TotalCount { get; set; }
    public int CriticalCount { get; set; }
    public int OverdueCount { get; set; }
    public int UpcomingCount { get; set; }
    public int NoShowRiskCount { get; set; }
    public List<FrontdeskStayAlertItemDto> Items { get; set; } = new();
}
