using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;
using BookingHotel.PublicHotels;
using BookingHotel.Rooms;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.Frontdesk;

public class PreviewExtendStayInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public DateTime NewCheckOutDate { get; set; }

    public Guid? SelectedRatePlanId { get; set; }

    public bool UseStandardBaseRate { get; set; }
}

public class ConfirmExtendStayInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public DateTime ExpectedCurrentCheckOutDate { get; set; }

    [Required]
    public DateTime NewCheckOutDate { get; set; }

    public Guid? SelectedRatePlanId { get; set; }

    public bool UseStandardBaseRate { get; set; }

    [Range(0, double.MaxValue)]
    public decimal ExpectedAdditionalAmount { get; set; }

    public bool GuestAgreedToNewCharges { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}

public class ExtendStayDailyPriceDto
{
    public DateTime Date { get; set; }
    public decimal UnitPrice { get; set; }
    public int RoomsCount { get; set; }
    public decimal LineTotal { get; set; }
}

public class ExtendStayRatePlanOptionDto
{
    public Guid? RatePlanId { get; set; }
    public string RatePlanCode { get; set; } = string.Empty;
    public string RatePlanName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsStandardBaseRate { get; set; }
    public bool IsAlternative { get; set; }
    public bool IncludesBreakfast { get; set; }
    public bool IsRefundable { get; set; }
    public int CancellationCutoffHours { get; set; }
    public PublicRatePaymentPolicy PaymentPolicy { get; set; } = PublicRatePaymentPolicy.PayAtHotel;
    public List<ExtendStayDailyPriceDto> DailyPrices { get; set; } = new();
    public decimal SubTotalAmount { get; set; }
    public decimal ApplicableFees { get; set; }
    public decimal ApplicableDiscounts { get; set; }
    public decimal AdditionalAmount { get; set; }
}

public class ExtendStayRoomBookingConflictDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid ConflictingBookingId { get; set; }
    public string ConflictingBookingCode { get; set; } = string.Empty;
    public string ConflictingGuestName { get; set; } = string.Empty;
    public BookingStatus ConflictingBookingStatus { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public DateTime ConflictStartDate { get; set; }
    public DateTime ConflictEndDate { get; set; }
}

public class ExtendStayRoomClosureConflictDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid ClosureId { get; set; }
    public RoomClosureType ClosureType { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class ExtendStayRoomUnavailableIssueDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public RoomOperationalStatus OperationalStatus { get; set; }
    public RoomOccupancyStatus OccupancyStatus { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class ExtendStayInventoryShortageDayDto
{
    public DateTime Date { get; set; }
    public int AvailableRooms { get; set; }
    public int RequiredRooms { get; set; }
}

public class PreviewExtendStayResultDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string HotelTimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
    public DateTime CurrentCheckOutDate { get; set; }
    public DateTime NewCheckOutDate { get; set; }
    public int AddedNights { get; set; }
    public int RoomsCount { get; set; }
    public Guid? RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public List<string> AssignedRoomNumbers { get; set; } = new();
    public bool CanConfirm { get; set; }
    public bool HasConflicts { get; set; }
    public List<ExtendStayRoomBookingConflictDto> PhysicalRoomBookingConflicts { get; set; } = new();
    public List<ExtendStayRoomClosureConflictDto> RoomClosureConflicts { get; set; } = new();
    public List<ExtendStayRoomUnavailableIssueDto> PhysicalRoomUnavailableIssues { get; set; } = new();
    public List<ExtendStayInventoryShortageDayDto> InventoryShortageDays { get; set; } = new();
    public bool IsOriginalRatePlanValid { get; set; }
    public ExtendStayRatePlanIssueReason OriginalRatePlanIssueReason { get; set; }
    public bool RequiresAlternativeRatePlanSelection { get; set; }
    public ExtendStayRatePlanOptionDto? AppliedRatePlan { get; set; }
    public List<ExtendStayRatePlanOptionDto> AlternativeRatePlans { get; set; } = new();
    public List<ExtendStayDailyPriceDto> DailyPrices { get; set; } = new();
    public decimal SubTotalAmount { get; set; }
    public decimal ApplicableFees { get; set; }
    public decimal ApplicableDiscounts { get; set; }
    public decimal AdditionalAmount { get; set; }
    public decimal CurrentTotalAmount { get; set; }
    public decimal ProjectedTotalAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal CurrentOutstandingAmount { get; set; }
    public decimal ProjectedOutstandingAmount { get; set; }
    public PaymentStatus ProjectedPaymentStatus { get; set; }
}

public class BookingStayExtensionDto
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid HotelId { get; set; }
    public DateTime PreviousCheckOutDate { get; set; }
    public DateTime NewCheckOutDate { get; set; }
    public int AddedNights { get; set; }
    public int RoomsCount { get; set; }
    public Guid? PreviousRatePlanId { get; set; }
    public Guid? AppliedRatePlanId { get; set; }
    public string RatePlanCodeSnapshot { get; set; } = string.Empty;
    public string RatePlanNameSnapshot { get; set; } = string.Empty;
    public bool IsAlternativeRatePlan { get; set; }
    public List<ExtendStayDailyPriceDto> DailyBreakdown { get; set; } = new();
    public decimal PreviousTotalAmount { get; set; }
    public decimal AdditionalAmount { get; set; }
    public decimal NewTotalAmount { get; set; }
    public string? Notes { get; set; }
    public Guid? ProcessedByUserId { get; set; }
    public string? ProcessedByUserName { get; set; }
    public DateTime CreationTime { get; set; }
}

public class StayOperationAuditLogDto
{
    public Guid Id { get; set; }
    public Guid HotelId { get; set; }
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public StayOperationAuditActionType ActionType { get; set; }
    public Guid ActorUserId { get; set; }
    public string ActorUserName { get; set; } = string.Empty;
    public DateTime ActionTime { get; set; }
    public string? BeforeValueJson { get; set; }
    public string? AfterValueJson { get; set; }
    public string? Reason { get; set; }
}

public class GetStayOperationAuditLogsInputDto : PagedResultRequestDto
{
    [Required]
    public Guid HotelId { get; set; }

    public Guid? BookingId { get; set; }

    public StayOperationAuditActionType? ActionType { get; set; }

    public DateTime? FromDate { get; set; }

    public DateTime? ToDate { get; set; }

    [StringLength(128)]
    public string? Keyword { get; set; }
}
