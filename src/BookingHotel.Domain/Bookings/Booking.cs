using System;
using System.Collections.Generic;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Bookings;

public class Booking : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual Guid? ParentBookingId { get; set; }

    public virtual Guid? RoomTypeId { get; set; }

    public virtual Guid? RatePlanId { get; set; }

    public virtual string RatePlanCode { get; set; } = string.Empty;

    public virtual string RatePlanName { get; set; } = string.Empty;

    public virtual int RoomsCount { get; set; } = 1;

    public virtual int AdultsCount { get; set; } = 2;

    public virtual int ChildrenCount { get; set; }

    public virtual string BookingCode { get; set; } = string.Empty;

    public virtual Guid? GuestId { get; set; }

    public virtual string GuestFullName { get; set; } = string.Empty;

    public virtual string GuestPhone { get; set; } = string.Empty;

    public virtual string GuestEmail { get; set; } = string.Empty;

    public virtual string? BookerCountry { get; set; }

    public virtual bool IsBookingForSomeoneElse { get; set; }

    public virtual string GuestIdentityNumberMasked { get; set; } = string.Empty;

    public virtual bool IsIdentityVerified { get; set; }

    public virtual DateTime CheckInDate { get; set; }

    public virtual DateTime CheckOutDate { get; set; }

    public virtual DateTime? ActualCheckInTime { get; set; }

    public virtual DateTime? ActualCheckOutTime { get; set; }

    public virtual decimal TotalAmount { get; set; }

    public virtual Guid? PromotionId { get; set; }

    public virtual string? PromotionCode { get; set; }

    public virtual decimal OriginalTotalAmount { get; set; }

    public virtual decimal DiscountAmount { get; set; }

    public virtual Guid? PlatformPromotionId { get; set; }

    public virtual string? PlatformPromotionCode { get; set; }

    public virtual decimal PlatformDiscountAmount { get; set; }

    public virtual decimal DepositAmount { get; set; }

    public virtual decimal ExpectedPaymentAmount { get; set; }

    public virtual BookingPaymentPolicy PaymentPolicy { get; set; } = BookingPaymentPolicy.PayAtHotel;

    public virtual BookingStatus BookingStatus { get; set; } = BookingStatus.Confirmed;

    public virtual PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;

    public virtual RoomAssignmentStatus RoomAssignmentStatus { get; set; } = RoomAssignmentStatus.Unassigned;

    public virtual bool IsDirectBooking { get; set; }

    public virtual string? ContractNotes { get; set; }

    public virtual string? WaivePenaltyReason { get; set; }

    public virtual decimal PenaltyAmount { get; set; }

    public virtual string? SpecialRequests { get; set; }

    public virtual string? FrontdeskNotes { get; set; }

    public virtual string? CancellationReason { get; set; }

    public virtual decimal CancellationRefundDueAmount { get; set; }

    public virtual BookingRefundStatus CancellationRefundStatus { get; set; } = BookingRefundStatus.None;

    public virtual DateTime? CancellationRefundedAt { get; set; }

    public virtual Guid? CancellationRefundedByUserId { get; set; }

    public virtual string? CancellationRefundedByUserName { get; set; }

    public virtual string? CancellationRefundMethod { get; set; }

    public virtual string? CancellationRefundNotes { get; set; }

    public virtual string? RejectionReason { get; set; }

    public virtual string? IdempotencyKey { get; set; }

    public virtual string? PricingSnapshotJson { get; set; }

    public virtual string? OutstandingCheckoutReason { get; set; }

    public virtual Guid? OutstandingCheckoutApprovedByUserId { get; set; }

    public virtual string? OutstandingCheckoutApprovedByUserName { get; set; }

    public virtual DateTime? OutstandingCheckoutTime { get; set; }

    public virtual decimal? OutstandingAmountAtCheckout { get; set; }

    public virtual bool IsEarlyCheckIn { get; set; }

    public virtual int EarlyCheckInMinutes { get; set; }

    public virtual decimal EarlyCheckInFee { get; set; }

    public virtual decimal EarlyCheckInOriginalFee { get; set; }

    public virtual bool EarlyCheckInWaived { get; set; }

    public virtual string? EarlyCheckInWaivedReason { get; set; }

    public virtual Guid? EarlyCheckInWaivedByUserId { get; set; }

    public virtual string? EarlyCheckInWaivedByUserName { get; set; }

    public virtual Guid? EarlyCheckInApprovalTicketId { get; set; }

    public virtual bool IsEarlyCheckOut { get; set; }

    public virtual DateTime? OriginalCheckOutDate { get; set; }

    public virtual int EarlyCheckOutReleasedNights { get; set; }

    public virtual decimal EarlyCheckOutPenaltyAmount { get; set; }

    public virtual decimal EarlyCheckOutOriginalPenaltyAmount { get; set; }

    public virtual bool EarlyCheckOutPenaltyWaived { get; set; }

    public virtual string? EarlyCheckOutPenaltyWaivedReason { get; set; }

    public virtual Guid? EarlyCheckOutPenaltyWaivedByUserId { get; set; }

    public virtual string? EarlyCheckOutPenaltyWaivedByUserName { get; set; }

    public virtual Guid? EarlyCheckOutApprovalTicketId { get; set; }

    public virtual decimal EarlyCheckOutRefundDueAmount { get; set; }

    public virtual BookingRefundStatus EarlyCheckOutRefundStatus { get; set; } = BookingRefundStatus.None;

    public virtual DateTime? EarlyCheckOutRefundedAt { get; set; }

    public virtual Guid? EarlyCheckOutRefundedByUserId { get; set; }

    public virtual string? EarlyCheckOutRefundedByUserName { get; set; }

    public virtual string? EarlyCheckOutRefundMethod { get; set; }

    public virtual string? EarlyCheckOutRefundNotes { get; set; }

    public virtual bool IsLateCheckOut { get; set; }

    public virtual TimeSpan? ApprovedLateCheckOutTime { get; set; }

    public virtual int LateCheckOutMinutes { get; set; }

    public virtual decimal LateCheckOutFee { get; set; }

    public virtual decimal LateCheckOutOriginalFee { get; set; }

    public virtual bool LateCheckOutWaived { get; set; }

    public virtual string? LateCheckOutWaivedReason { get; set; }

    public virtual Guid? LateCheckOutWaivedByUserId { get; set; }

    public virtual string? LateCheckOutWaivedByUserName { get; set; }

    public virtual Guid? LateCheckOutApprovalTicketId { get; set; }

    public virtual DateTime? NoShowProcessedAt { get; set; }

    public virtual string? NoShowReason { get; set; }

    public virtual bool IsAutoNoShow { get; set; }

    public virtual bool IsLateArrivalGuaranteed { get; set; }

    public virtual DateTime? LateArrivalHoldUntil { get; set; }

    public virtual string? LateArrivalNotes { get; set; }

    public virtual DateTime? NoShowReinstatedAt { get; set; }

    public virtual ICollection<BookingRoomGuest> RoomGuests { get; set; } = new List<BookingRoomGuest>();

    protected Booking()
    {
    }

    public Booking(
        Guid id,
        Guid hotelId,
        string bookingCode,
        string guestFullName,
        string guestPhone,
        string guestEmail,
        DateTime checkInDate,
        DateTime checkOutDate,
        decimal totalAmount,
        decimal depositAmount = 0m,
        BookingStatus bookingStatus = BookingStatus.Confirmed,
        PaymentStatus paymentStatus = PaymentStatus.Unpaid,
        RoomAssignmentStatus roomAssignmentStatus = RoomAssignmentStatus.Unassigned,
        bool isDirectBooking = false,
        string? guestIdentityNumberMasked = null,
        string? specialRequests = null,
        Guid? guestId = null,
        Guid? tenantId = null,
        Guid? roomTypeId = null)
        : base(id)
    {
        HotelId = hotelId;
        RoomTypeId = roomTypeId;
        BookingCode = bookingCode;
        GuestFullName = guestFullName;
        GuestPhone = guestPhone;
        GuestEmail = guestEmail;
        CheckInDate = checkInDate;
        CheckOutDate = checkOutDate;
        TotalAmount = totalAmount;
        DepositAmount = depositAmount;
        BookingStatus = bookingStatus;
        PaymentStatus = paymentStatus;
        RoomAssignmentStatus = roomAssignmentStatus;
        IsDirectBooking = isDirectBooking;
        GuestIdentityNumberMasked = guestIdentityNumberMasked ?? string.Empty;
        SpecialRequests = specialRequests;
        GuestId = guestId;
        TenantId = tenantId;
    }
}
