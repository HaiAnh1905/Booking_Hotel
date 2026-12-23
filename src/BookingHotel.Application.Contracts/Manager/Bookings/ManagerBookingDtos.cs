using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;
using BookingHotel.Frontdesk;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.Manager.Bookings;

public class ManagerBookingDto
{
    public Guid Id { get; set; }
    public Guid HotelId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string GuestFullName { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public string GuestEmail { get; set; } = string.Empty;
    public string GuestIdentityNumberMasked { get; set; } = string.Empty;
    public string RoomTypeName { get; set; } = string.Empty;
    public string? AssignedRoomNumber { get; set; }
    public int RoomsCount { get; set; } = 1;
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public DateTime? ActualCheckInTime { get; set; }
    public DateTime? ActualCheckOutTime { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DepositAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public RoomAssignmentStatus RoomAssignmentStatus { get; set; }
    public bool CanMarkNoShow { get; set; }
    public bool IsDirectBooking { get; set; }
    public string? ContractNotes { get; set; }
    public string? SpecialRequests { get; set; }
    public string? RejectionReason { get; set; }
    public string? WaivePenaltyReason { get; set; }
    public decimal PenaltyAmount { get; set; }
    public string? OutstandingCheckoutReason { get; set; }
    public string? OutstandingCheckoutApprovedByUserName { get; set; }
    public DateTime? OutstandingCheckoutTime { get; set; }
    public decimal? OutstandingAmountAtCheckout { get; set; }
    public bool IsEarlyCheckIn { get; set; }
    public int EarlyCheckInMinutes { get; set; }
    public decimal EarlyCheckInFee { get; set; }
    public decimal EarlyCheckInOriginalFee { get; set; }
    public bool EarlyCheckInWaived { get; set; }
    public string? EarlyCheckInWaivedReason { get; set; }
    public string? EarlyCheckInWaivedByUserName { get; set; }
    public Guid? EarlyCheckInApprovalTicketId { get; set; }
    public bool IsEarlyCheckOut { get; set; }
    public DateTime? OriginalCheckOutDate { get; set; }
    public int EarlyCheckOutReleasedNights { get; set; }
    public decimal EarlyCheckOutPenaltyAmount { get; set; }
    public decimal EarlyCheckOutOriginalPenaltyAmount { get; set; }
    public bool EarlyCheckOutPenaltyWaived { get; set; }
    public string? EarlyCheckOutPenaltyWaivedReason { get; set; }
    public string? EarlyCheckOutPenaltyWaivedByUserName { get; set; }
    public Guid? EarlyCheckOutApprovalTicketId { get; set; }
    public decimal EarlyCheckOutRefundDueAmount { get; set; }
    public BookingRefundStatus EarlyCheckOutRefundStatus { get; set; }
    public DateTime? EarlyCheckOutRefundedAt { get; set; }
    public string? EarlyCheckOutRefundedByUserName { get; set; }
    public string? EarlyCheckOutRefundMethod { get; set; }
    public string? EarlyCheckOutRefundNotes { get; set; }
    public bool IsLateCheckOut { get; set; }
    public string? ApprovedLateCheckOutTime { get; set; }
    public int LateCheckOutMinutes { get; set; }
    public decimal LateCheckOutFee { get; set; }
    public decimal LateCheckOutOriginalFee { get; set; }
    public bool LateCheckOutWaived { get; set; }
    public string? LateCheckOutWaivedReason { get; set; }
    public string? LateCheckOutWaivedByUserName { get; set; }
    public Guid? LateCheckOutApprovalTicketId { get; set; }
    public DateTime CreationTime { get; set; }
    public Guid? ParentBookingId { get; set; }
    public string? ParentBookingCode { get; set; }
    public List<LinkedStayBookingSummaryDto> LinkedBookings { get; set; } = new();
    public List<BookingRoomAdditionDto> RoomAdditions { get; set; } = new();
    public List<BookingStayExtensionDto> StayExtensions { get; set; } = new();
    public List<StayOperationAuditLogDto> StayAuditLogs { get; set; } = new();
}

public class GetManagerBookingsInputDto : PagedAndSortedResultRequestDto
{
    [Required]
    public Guid HotelId { get; set; }

    public string? BookingCode { get; set; }

    public string? GuestKeyword { get; set; }

    public BookingStatus? BookingStatus { get; set; }

    public PaymentStatus? PaymentStatus { get; set; }

    public DateTime? FromDate { get; set; }

    public DateTime? ToDate { get; set; }
}

public class CreateDirectBookingDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    [StringLength(128)]
    public string GuestFullName { get; set; } = string.Empty;

    [Required]
    [StringLength(32)]
    public string GuestPhone { get; set; } = string.Empty;

    [StringLength(128)]
    public string? GuestEmail { get; set; }

    [StringLength(32)]
    public string? GuestIdentityNumber { get; set; }

    [Required]
    public Guid RoomTypeId { get; set; }

    [Required]
    public DateTime CheckInDate { get; set; }

    [Required]
    public DateTime CheckOutDate { get; set; }

    [Range(1, 50)]
    public int NumberOfRooms { get; set; } = 1;

    [Range(0, 1000000000)]
    public decimal AgreedRatePerNight { get; set; }

    [Range(0, 1000000000)]
    public decimal DepositAmountReceived { get; set; }

    [StringLength(2000)]
    public string? ContractNotes { get; set; }

    [StringLength(2000)]
    public string? SpecialRequests { get; set; }
}

public class RejectBookingDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    [StringLength(1000)]
    public string Reason { get; set; } = string.Empty;
}

public class MarkNoShowDto
{
    [Required]
    public Guid HotelId { get; set; }

    public bool WaivePenalty { get; set; }

    public decimal? PenaltyAmountOverride { get; set; }

    [StringLength(1000)]
    public string? WaivePenaltyReason { get; set; }
}

public class NoShowResultDto
{
    public Guid BookingId { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal PenaltyAmountApplied { get; set; }
    public decimal RefundAmountInitiated { get; set; }
    public List<string> ReleasedRoomNumbers { get; set; } = new();
    public string? AuditMessage { get; set; }
}

public class DirectBookingAvailabilityDto
{
    public Guid RoomTypeId { get; set; }
    public int TotalActiveRooms { get; set; }
    public int AvailableRooms { get; set; }
}

public class ManagerAvailableRoomDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public decimal BasePrice { get; set; }
    public bool IsSameRoomType { get; set; }
    public bool IsUpgrade { get; set; }
}

public class ManagerReassignRoomDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid NewRoomId { get; set; }

    public Guid? CurrentRoomId { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }
}
