using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;
using BookingHotel.Folios;
using BookingHotel.Payments;
using BookingHotel.Promotions;
using BookingHotel.PublicHotels;
using BookingHotel.PublicHotels.Dtos;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.PublicBookings.Dtos;

public class PrepareCustomerBookingInput
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid RoomTypeId { get; set; }

    public Guid? RatePlanId { get; set; }

    [Required]
    public DateTime CheckInDate { get; set; }

    [Required]
    public DateTime CheckOutDate { get; set; }

    [Range(1, 20)]
    public int Adults { get; set; } = 2;

    [Range(0, 10)]
    public int Children { get; set; }

    [Range(1, 10)]
    public int Rooms { get; set; } = 1;

    /// <summary>RM-042: HoldId hiện tại của khách hàng (nếu có) để tái sử dụng/cập nhật khi đổi ngày hoặc đổi gói giá.</summary>
    public Guid? ExistingHoldId { get; set; }

    /// <summary>RM-042 (FR-007): Khi đổi ngày trên /booking, nếu ngày mới hết phòng thì bảo toàn Hold cũ thay vì nhả.</summary>
    public bool PreserveExistingHoldOnFailure { get; set; }

    /// <summary>RM-042 (F2): Chỉ đọc ngữ cảnh & ưu đãi (không cấp mới/thay thế/gia hạn Hold), dùng cho đồng bộ ngầm.</summary>
    public bool SkipHoldMutation { get; set; }
}

public class RoomInventoryHoldDto
{
    public Guid HoldId { get; set; }
    public Guid HotelId { get; set; }
    public Guid RoomTypeId { get; set; }
    public Guid? RatePlanId { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int RoomsCount { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public int RemainingSeconds { get; set; }
    public int HoldDurationMinutes { get; set; } = RoomInventoryHoldConsts.DefaultHoldDurationMinutes;
}

public class ReleaseRoomHoldInput
{
    [Required]
    public Guid HoldId { get; set; }

    [StringLength(RoomInventoryHoldConsts.MaxReleaseReasonLength)]
    public string? Reason { get; set; }
}

public class PrefillBookerDto
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
}

public class CustomerBookingCheckoutContextDto
{
    public bool IsAvailable { get; set; }
    public PublicRateUnavailableReason UnavailableReason { get; set; }
    public Guid HotelId { get; set; }
    public string HotelName { get; set; } = string.Empty;
    public string HotelCode { get; set; } = string.Empty;
    public int HotelStarRating { get; set; }
    public string HotelAddress { get; set; } = string.Empty;
    public string HotelCity { get; set; } = string.Empty;
    public string HotelPhone { get; set; } = string.Empty;
    public string HotelEmail { get; set; } = string.Empty;
    public string? HotelThumbnailUrl { get; set; }
    public string StandardCheckInTime { get; set; } = "14:00";
    public string StandardCheckOutTime { get; set; } = "12:00";
    public string? HouseRules { get; set; }
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public double SizeSquareMeters { get; set; }
    public int MaxOccupancy { get; set; }
    public int AvailableRoomCount { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public int Adults { get; set; }
    public int Children { get; set; }
    public int Guests { get; set; }
    public int Rooms { get; set; }
    public PublicRatePlanQuoteDto? Quote { get; set; }
    public BookingPaymentPolicy PaymentPolicy { get; set; } = BookingPaymentPolicy.PayAtHotel;
    public decimal ExpectedPaymentAmount { get; set; }
    public PrefillBookerDto PrefillBooker { get; set; } = new();
    public List<CustomerAvailablePromotionDto> AvailablePromotions { get; set; } = new();
    public List<CustomerClaimedCheckoutPromotionDto> ClaimedPlatformPromotions { get; set; } = new();
    public DateTime ServerNowUtc { get; set; }
    public RoomInventoryHoldDto? ActiveHold { get; set; }
}

public class CustomerClaimedCheckoutPromotionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PromotionDiscountType DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal? MinOrderAmount { get; set; }
    public int? MinNights { get; set; }
    public int? MaxUsageCount { get; set; }
    public int UsedCount { get; set; }
    public int? MaxUsagePerCustomer { get; set; }
    public int CustomerUsedCount { get; set; }
    public DateTime ClaimedAt { get; set; }
    public decimal EstimatedDiscountAmount { get; set; }
    public decimal FinalTotalAmount { get; set; }
    public bool IsEligible { get; set; } = true;
    public string? IneligibleReasonCode { get; set; }
}

public class CustomerAvailablePromotionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PromotionDiscountType DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal? MinOrderAmount { get; set; }
    public int? MinNights { get; set; }
    public int? MaxUsageCount { get; set; }
    public int UsedCount { get; set; }
    public int? MaxUsagePerCustomer { get; set; }
    public PromotionScopeType ScopeType { get; set; } = PromotionScopeType.AllRooms;
    public List<string> TargetNames { get; set; } = new();
    public decimal EstimatedDiscountAmount { get; set; }
    public decimal FinalTotalAmount { get; set; }
    public bool IsEligible { get; set; } = true;
    public string? IneligibleReasonCode { get; set; }
}

public class PreviewCustomerPromotionInput : PrepareCustomerBookingInput
{
    [StringLength(PromotionConsts.MaxCodeLength)]
    public string? PromotionCode { get; set; }

    [StringLength(PromotionConsts.MaxCodeLength)]
    public string? PlatformPromotionCode { get; set; }
}

public class CustomerPromotionPreviewDto
{
    public Guid? PromotionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public PromotionDiscountType? DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public decimal OriginalTotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal AfterHotelAmount { get; set; }
    public Guid? PlatformPromotionId { get; set; }
    public string? PlatformCode { get; set; }
    public string? PlatformName { get; set; }
    public PromotionDiscountType? PlatformDiscountType { get; set; }
    public decimal PlatformDiscountValue { get; set; }
    public decimal? PlatformMaxDiscountAmount { get; set; }
    public decimal PlatformDiscountAmount { get; set; }
    public decimal TotalDiscountAmount { get; set; }
    public decimal FinalTotalAmount { get; set; }
    public decimal ExpectedPaymentAmount { get; set; }
}

public class BookerInfoInput
{
    [Required]
    [StringLength(128)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(128)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    [StringLength(128)]
    public string? Country { get; set; }
}

public class BookingRoomGuestInput
{
    [Range(1, 10)]
    public int RoomIndex { get; set; } = 1;

    [StringLength(128)]
    public string? GuestFullName { get; set; }

    [StringLength(128)]
    public string? GuestNationality { get; set; }

    [StringLength(128)]
    public string? GuestContactInfo { get; set; }

    public bool IsSameAsBooker { get; set; } = true;
}

public class BookingSpecialRequestsInput
{
    public bool ExtraBed { get; set; }
    public bool NonSmokingRoom { get; set; }
    public bool EarlyCheckIn { get; set; }

    [StringLength(32)]
    public string? EstimatedArrivalTime { get; set; }

    [StringLength(1500)]
    public string? Notes { get; set; }
}

public class CreateCustomerBookingInput
{
    [StringLength(64)]
    public string? IdempotencyKey { get; set; }

    /// <summary>RM-042: Mã phiên giữ phòng tạm thời cần chuyển đổi nguyên tử sang Booking.</summary>
    public Guid? HoldId { get; set; }

    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid RoomTypeId { get; set; }

    public Guid? RatePlanId { get; set; }

    [Required]
    public DateTime CheckInDate { get; set; }

    [Required]
    public DateTime CheckOutDate { get; set; }

    [Range(1, 20)]
    public int Adults { get; set; } = 2;

    [Range(0, 10)]
    public int Children { get; set; }

    [Range(1, 10)]
    public int Rooms { get; set; } = 1;

    public decimal? ExpectedTotalAmount { get; set; }

    [StringLength(PromotionConsts.MaxCodeLength)]
    public string? PromotionCode { get; set; }

    [StringLength(PromotionConsts.MaxCodeLength)]
    public string? PlatformPromotionCode { get; set; }

    [Required]
    public BookerInfoInput Booker { get; set; } = new();

    public bool IsBookingForSomeoneElse { get; set; }

    public List<BookingRoomGuestInput> RoomGuests { get; set; } = new();

    public BookingSpecialRequestsInput? SpecialRequests { get; set; }

    public bool AcceptedBookingTerms { get; set; }

    public bool AcceptedCancellationAndPaymentPolicy { get; set; }
}

public class BookingRoomGuestDto
{
    public int RoomIndex { get; set; }
    public string GuestFullName { get; set; } = string.Empty;
    public string? GuestNationality { get; set; }
    public string? GuestContactInfo { get; set; }
    public bool IsSameAsBooker { get; set; }
}

public class CustomerBookingSummaryDto
{
    public Guid Id { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public Guid HotelId { get; set; }
    public string HotelName { get; set; } = string.Empty;
    public string HotelCity { get; set; } = string.Empty;
    public int HotelStarRating { get; set; }
    public string? HotelThumbnailUrl { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public string RatePlanName { get; set; } = string.Empty;
    public string RatePlanCode { get; set; } = string.Empty;
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public int RoomsCount { get; set; }
    public int AdultsCount { get; set; }
    public int ChildrenCount { get; set; }
    public decimal TotalAmount { get; set; }
    public string? PromotionCode { get; set; }
    public decimal OriginalTotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? PlatformPromotionCode { get; set; }
    public decimal PlatformDiscountAmount { get; set; }
    public decimal ExpectedPaymentAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public BookingPaymentPolicy PaymentPolicy { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public Guid? ParentBookingId { get; set; }
    public string? ParentBookingCode { get; set; }
    public bool CanCancel { get; set; }
    public string? CancellationReason { get; set; }
    public bool IsRefundable { get; set; }
    public int CancellationCutoffHours { get; set; }
    public string CancellationPolicyOutcome { get; set; } = string.Empty;
    public decimal EstimatedCancellationRefundAmount { get; set; }
    public decimal CancellationRefundDueAmount { get; set; }
    public BookingRefundStatus CancellationRefundStatus { get; set; }
    public bool IsEarlyCheckIn { get; set; }
    public decimal EarlyCheckInFee { get; set; }
    public bool IsEarlyCheckOut { get; set; }
    public decimal EarlyCheckOutPenaltyAmount { get; set; }
    public decimal EarlyCheckOutRefundDueAmount { get; set; }
    public BookingRefundStatus EarlyCheckOutRefundStatus { get; set; }
    public bool IsLateCheckOut { get; set; }
    public string? ApprovedLateCheckOutTime { get; set; }
    public decimal LateCheckOutFee { get; set; }
    public DateTime CreationTime { get; set; }

    public DateTime? PaymentExpiresAt { get; set; }
}

public class CancelCustomerBookingInput
{
    [Required]
    [StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class CustomerBookingStayExtensionDto
{
    public Guid Id { get; set; }
    public DateTime PreviousCheckOutDate { get; set; }
    public DateTime NewCheckOutDate { get; set; }
    public int AddedNights { get; set; }
    public string RatePlanNameSnapshot { get; set; } = string.Empty;
    public decimal AdditionalAmount { get; set; }
    public decimal NewTotalAmount { get; set; }
    public DateTime CreationTime { get; set; }

    public DateTime? PaymentExpiresAt { get; set; }
}

public class CustomerBookingDetailDto : CustomerBookingSummaryDto
{
    public string HotelAddress { get; set; } = string.Empty;
    public string HotelPhone { get; set; } = string.Empty;
    public string HotelEmail { get; set; } = string.Empty;
    public string StandardCheckInTime { get; set; } = "14:00";
    public string StandardCheckOutTime { get; set; } = "12:00";
    public DateTime? ActualCheckInTime { get; set; }
    public DateTime? ActualCheckOutTime { get; set; }
    public bool EarlyCheckInWaived { get; set; }
    public DateTime? OriginalCheckOutDate { get; set; }
    public int EarlyCheckOutReleasedNights { get; set; }
    public bool EarlyCheckOutPenaltyWaived { get; set; }
    public bool LateCheckOutWaived { get; set; }
    public string? HouseRules { get; set; }
    public DateTime? CancellationRefundedAt { get; set; }
    public string? CancellationRefundMethod { get; set; }
    public bool IncludesBreakfast { get; set; }
    public string BookerFullName { get; set; } = string.Empty;
    public string BookerEmail { get; set; } = string.Empty;
    public string BookerPhone { get; set; } = string.Empty;
    public string? BookerCountry { get; set; }
    public bool IsBookingForSomeoneElse { get; set; }
    public string? SpecialRequests { get; set; }
    public List<BookingRoomGuestDto> RoomGuests { get; set; } = new();
    public List<PublicDailyPriceDto> DailyPrices { get; set; } = new();
    public List<BookingPaymentTransactionDto> PaymentTransactions { get; set; } = new();
    public List<CustomerBookingStayExtensionDto> StayExtensions { get; set; } = new();
    public List<CustomerLinkedBookingSummaryDto> LinkedBookings { get; set; } = new();
    public List<CustomerBookingRoomAdditionDto> RoomAdditions { get; set; } = new();
    public List<CustomerBookingServiceChargeDto> ServiceCharges { get; set; } = new();
}

public class CustomerBookingServiceChargeDto
{
    public string DescriptionVi { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public ExtraServiceCategory? Category { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public DateTime ServiceDate { get; set; }
}

public class CustomerLinkedBookingSummaryDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public bool IsParent { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public int RoomsCount { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
}

public class CustomerBookingRoomAdditionDto
{
    public Guid Id { get; set; }
    public Guid? LinkedBookingId { get; set; }
    public string? LinkedBookingCode { get; set; }
    public BookingRoomAdditionMode Mode { get; set; }
    public string RoomTypeNameSnapshot { get; set; } = string.Empty;
    public string RatePlanNameSnapshot { get; set; } = string.Empty;
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public int AddedRoomsCount { get; set; }
    public string? AssignedRoomNumbersSnapshot { get; set; }
    public decimal AdditionalAmount { get; set; }
    public DateTime CreationTime { get; set; }

    public DateTime? PaymentExpiresAt { get; set; }
}

public class GetMyBookingsInput : PagedResultRequestDto
{
    public BookingStatus? BookingStatus { get; set; }
}
