using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Approvals;
using BookingHotel.Bookings;
using BookingHotel.Payments;
using BookingHotel.Rooms;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.Frontdesk;

public class GetFrontdeskReservationsInputDto : PagedResultRequestDto
{
    [Required]
    public Guid HotelId { get; set; }
    [StringLength(128)]
    public string? Keyword { get; set; }
    public BookingStatus? BookingStatus { get; set; }
    public RoomAssignmentStatus? RoomAssignmentStatus { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public bool? ArrivalTodayOnly { get; set; }
    public bool? DepartureTodayOnly { get; set; }
}

public class FrontdeskReservationListItemDto
{
    public Guid Id { get; set; }
    public Guid HotelId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string GuestFullName { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public string GuestEmail { get; set; } = string.Empty;
    public bool IsBookingForSomeoneElse { get; set; }
    public string? BookerFullName { get; set; }
    public string GuestIdentityNumberMasked { get; set; } = string.Empty;
    public bool IsIdentityVerified { get; set; }
    public Guid? RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public Guid? AssignedRoomId { get; set; }
    public string? AssignedRoomNumber { get; set; }
    public List<Guid> AssignedRoomIds { get; set; } = new();
    public List<string> AssignedRoomNumbers { get; set; } = new();
    public List<FrontdeskAssignedRoomItemDto> AssignedRooms { get; set; } = new();
    public int? AssignedRoomFloor { get; set; }
    public bool AssignedRoomIsReady { get; set; }
    public int RoomsCount { get; set; } = 1;
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public DateTime? PlannedCheckInDateTime { get; set; }
    public DateTime? PlannedCheckOutDateTime { get; set; }
    public DateTime? ActualCheckInTime { get; set; }
    public DateTime? ActualCheckOutTime { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public RoomAssignmentStatus RoomAssignmentStatus { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DepositAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public bool IsEarlyCheckIn { get; set; }
    public int EarlyCheckInMinutes { get; set; }
    public decimal EarlyCheckInFee { get; set; }
    public bool EarlyCheckInWaived { get; set; }
    public bool IsEarlyCheckOut { get; set; }
    public DateTime? OriginalCheckOutDate { get; set; }
    public int EarlyCheckOutReleasedNights { get; set; }
    public decimal EarlyCheckOutPenaltyAmount { get; set; }
    public bool EarlyCheckOutPenaltyWaived { get; set; }
    public decimal EarlyCheckOutRefundDueAmount { get; set; }
    public BookingRefundStatus EarlyCheckOutRefundStatus { get; set; }
    public bool IsLateCheckOut { get; set; }
    public string? ApprovedLateCheckOutTime { get; set; }
    public int LateCheckOutMinutes { get; set; }
    public decimal LateCheckOutFee { get; set; }
    public bool LateCheckOutWaived { get; set; }
    public decimal CancellationRefundDueAmount { get; set; }
    public BookingRefundStatus CancellationRefundStatus { get; set; }
    public DateTime CreationTime { get; set; }
}

public class FrontdeskBookingRoomGuestDto
{
    public int RoomIndex { get; set; }
    public string GuestFullName { get; set; } = string.Empty;
    public string? GuestNationality { get; set; }
    public string? GuestContactInfo { get; set; }
    public bool IsSameAsBooker { get; set; }
}

public class FrontdeskReservationDetailDto : FrontdeskReservationListItemDto
{
    public Guid? GuestId { get; set; }
    public string GuestKey { get; set; } = string.Empty;
    public string? BookerPhone { get; set; }
    public string? BookerEmail { get; set; }
    public List<FrontdeskBookingRoomGuestDto> RoomGuests { get; set; } = new();
    public string? SpecialRequests { get; set; }
    public string? FrontdeskNotes { get; set; }
    public string? CancellationReason { get; set; }
    public bool IsRefundable { get; set; }
    public int CancellationCutoffHours { get; set; }
    public string CancellationPolicyOutcome { get; set; } = string.Empty;
    public decimal EstimatedCancellationRefundAmount { get; set; }
    public DateTime? CancellationRefundedAt { get; set; }
    public string? CancellationRefundedByUserName { get; set; }
    public string? CancellationRefundMethod { get; set; }
    public string? CancellationRefundNotes { get; set; }
    public string? RejectionReason { get; set; }
    public string? OutstandingCheckoutReason { get; set; }
    public string? OutstandingCheckoutApprovedByUserName { get; set; }
    public DateTime? OutstandingCheckoutTime { get; set; }
    public decimal? OutstandingAmountAtCheckout { get; set; }
    public bool CanCheckoutWithOutstandingBalance { get; set; }
    public decimal EarlyCheckInOriginalFee { get; set; }
    public string? EarlyCheckInWaivedReason { get; set; }
    public string? EarlyCheckInWaivedByUserName { get; set; }
    public Guid? EarlyCheckInApprovalTicketId { get; set; }
    public decimal EarlyCheckOutOriginalPenaltyAmount { get; set; }
    public string? EarlyCheckOutPenaltyWaivedReason { get; set; }
    public string? EarlyCheckOutPenaltyWaivedByUserName { get; set; }
    public Guid? EarlyCheckOutApprovalTicketId { get; set; }
    public DateTime? EarlyCheckOutRefundedAt { get; set; }
    public string? EarlyCheckOutRefundedByUserName { get; set; }
    public string? EarlyCheckOutRefundMethod { get; set; }
    public string? EarlyCheckOutRefundNotes { get; set; }
    public decimal LateCheckOutOriginalFee { get; set; }
    public string? LateCheckOutWaivedReason { get; set; }
    public string? LateCheckOutWaivedByUserName { get; set; }
    public Guid? LateCheckOutApprovalTicketId { get; set; }
    public DateTime? LastModificationTime { get; set; }
    public List<BookingPaymentTransactionDto> PaymentTransactions { get; set; } = new();
    public List<BookingStayExtensionDto> StayExtensions { get; set; } = new();
    public List<StayOperationAuditLogDto> StayAuditLogs { get; set; } = new();
    public Guid? ParentBookingId { get; set; }
    public string? ParentBookingCode { get; set; }
    public List<LinkedStayBookingSummaryDto> LinkedBookings { get; set; } = new();
    public List<BookingRoomAdditionDto> RoomAdditions { get; set; } = new();
}

public class FrontdeskAssignedRoomItemDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public bool IsReadyForCheckIn { get; set; }
    public DateTime PlannedCheckInDateTime { get; set; }
    public DateTime PlannedCheckOutDateTime { get; set; }
}

public class FrontdeskAvailableRoomDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public string? Building { get; set; }
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public RoomOccupancyStatus OccupancyStatus { get; set; }
    public HousekeepingStatus HousekeepingStatus { get; set; }
    public bool IsReadyForImmediateCheckIn { get; set; }
    public bool IsCurrentlyAssignedToThisBooking { get; set; }
}

public class ConfirmFrontdeskReservationDto
{
    [Required]
    public Guid HotelId { get; set; }
}

public class AssignFrontdeskRoomDto
{
    [Required]
    public Guid HotelId { get; set; }
    [Required]
    public Guid RoomId { get; set; }
}

public class AssignFrontdeskRoomsDto
{
    [Required]
    public Guid HotelId { get; set; }
    [Required]
    public List<Guid> RoomIds { get; set; } = new();
    [StringLength(500)]
    public string? Reason { get; set; }
}

public class ReassignFrontdeskRoomDto
{
    [Required]
    public Guid HotelId { get; set; }
    [Required]
    public Guid FromRoomId { get; set; }
    [Required]
    public Guid ToRoomId { get; set; }
    [StringLength(500)]
    public string? Reason { get; set; }
}

public class UpdateFrontdeskReservationDto
{
    [Required]
    public Guid HotelId { get; set; }
    [Required]
    [StringLength(128, MinimumLength = 2)]
    public string GuestFullName { get; set; } = string.Empty;
    [Required]
    [StringLength(20, MinimumLength = 8)]
    public string GuestPhone { get; set; } = string.Empty;
    [EmailAddress]
    [StringLength(128)]
    public string? GuestEmail { get; set; }
    [StringLength(2000)]
    public string? SpecialRequests { get; set; }
    [StringLength(2000)]
    public string? FrontdeskNotes { get; set; }
}

public class CancelFrontdeskReservationDto
{
    [Required]
    public Guid HotelId { get; set; }
    [Required]
    [StringLength(1000, MinimumLength = 5)]
    public string Reason { get; set; } = string.Empty;
}

public class MarkFrontdeskNoShowDto
{
    [Required]
    public Guid HotelId { get; set; }
    [StringLength(1000)]
    public string? Reason { get; set; }
}

public class FrontdeskCheckInDto
{
    [Required]
    public Guid HotelId { get; set; }
    public Guid? RoomId { get; set; }
    public List<Guid>? RoomIds { get; set; }
    [Required]
    [StringLength(128, MinimumLength = 2)]
    public string GuestFullName { get; set; } = string.Empty;
    [Required]
    [StringLength(20, MinimumLength = 8)]
    public string GuestPhone { get; set; } = string.Empty;
    [EmailAddress]
    [StringLength(128)]
    public string? GuestEmail { get; set; }
    [Required]
    [StringLength(32, MinimumLength = 6)]
    public string IdentityNumber { get; set; } = string.Empty;
    [StringLength(2000)]
    public string? FrontdeskNotes { get; set; }
    public decimal? ExpectedEarlyCheckInFee { get; set; }
    public bool GuestAgreedToEarlyCheckInFee { get; set; }
    public bool WaiveEarlyCheckInFee { get; set; }
    [StringLength(1000)]
    public string? EarlyCheckInWaiveReason { get; set; }
    public Guid? ApprovalTicketId { get; set; }
}

public class EarlyCheckInFeeTierDto
{
    [Required]
    [StringLength(8)]
    public string FromTime { get; set; } = "06:00";

    [Required]
    [StringLength(8)]
    public string ToTime { get; set; } = "14:00";

    public EarlyCheckInFeeType FeeType { get; set; } = EarlyCheckInFeeType.PercentageOfFirstNight;

    [Range(0, 100000000)]
    public decimal FeeValue { get; set; }
}

public class PreviewFrontdeskCheckInInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    public List<Guid>? RoomIds { get; set; }
}

public class CheckInRoomCandidateDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public string? Building { get; set; }
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public RoomOperationalStatus OperationalStatus { get; set; }
    public RoomOccupancyStatus OccupancyStatus { get; set; }
    public HousekeepingStatus HousekeepingStatus { get; set; }
    public bool IsAssignedToThisBooking { get; set; }
    public bool IsEligibleForCheckIn { get; set; }
    public CheckInRoomUnavailabilityReason UnavailabilityReason { get; set; }
    public string? ConflictingBookingCode { get; set; }
    public string? ConflictingGuestName { get; set; }
    public DateTime? ConflictingPlannedCheckOutTime { get; set; }
}

public class EarlyCheckInApprovalTicketSummaryDto
{
    public Guid Id { get; set; }
    public ApprovalTicketStatus Status { get; set; }
    public decimal? Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string RequestedByStaffName { get; set; } = string.Empty;
    public string? ReviewedByManagerName { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreationTime { get; set; }
}

public class PreviewFrontdeskCheckInResultDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string HotelTimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
    public DateTime HotelNow { get; set; }
    public string StandardCheckInTime { get; set; } = "14:00";
    public string EarliestAllowedCheckInTime { get; set; } = "06:00";
    public bool AllowEarlyCheckIn { get; set; }
    public FrontdeskCheckInMode CheckInMode { get; set; }
    public bool IsEarlyCheckIn { get; set; }
    public int EarlyCheckInMinutes { get; set; }
    public bool CanProceed { get; set; }
    public EarlyCheckInBlockReason BlockReason { get; set; }
    public List<EarlyCheckInFeeTierDto> PolicyTiers { get; set; } = new();
    public EarlyCheckInFeeTierDto? MatchedTier { get; set; }
    public int RoomsCount { get; set; } = 1;
    public decimal FirstNightUnitPrice { get; set; }
    public decimal FeePerRoom { get; set; }
    public decimal CalculatedEarlyCheckInFee { get; set; }
    public decimal EffectiveEarlyCheckInFee { get; set; }
    public decimal CurrentTotalAmount { get; set; }
    public decimal ProjectedTotalAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal CurrentOutstandingAmount { get; set; }
    public decimal ProjectedOutstandingAmount { get; set; }
    public PaymentStatus ProjectedPaymentStatus { get; set; }
    public bool CanWaiveEarlyCheckInFee { get; set; }
    public bool HasApprovedWaiverTicket { get; set; }
    public EarlyCheckInApprovalTicketSummaryDto? ApprovalTicket { get; set; }
    public int EligibleRoomCount { get; set; }
    public List<CheckInRoomCandidateDto> RoomCandidates { get; set; } = new();
}

public class FrontdeskCheckOutDto
{
    [Required]
    public Guid HotelId { get; set; }
    [StringLength(2000)]
    public string? FrontdeskNotes { get; set; }
    public bool AllowWithOutstandingBalance { get; set; }
    [StringLength(1000)]
    public string? OutstandingBalanceReason { get; set; }
    public decimal? ExpectedFeeOrPenaltyAmount { get; set; }
    public decimal? ExpectedProjectedTotalAmount { get; set; }
    public bool GuestConfirmedFeeOrPenalty { get; set; }
    public bool WaiveFeeOrPenalty { get; set; }
    [StringLength(500)]
    public string? WaiveReason { get; set; }
    public Guid? ApprovalTicketId { get; set; }
}

public class MarkFrontdeskBookingPaidDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

    [Range(0.01, 1000000000000)]
    public decimal? Amount { get; set; }

    [StringLength(128)]
    public string? ReferenceCode { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Khi thu tiền bổ sung ngay từ luồng Check-out muộn quá hạn, tự động chốt khoản phụ thu trả phòng muộn vào TotalAmount trước khi ghi nhận thanh toán.
    /// </summary>
    public bool IncludePendingLateCheckOutFee { get; set; }
}
