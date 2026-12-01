using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Bookings;

public class BookingRoomAddition : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual Guid ParentBookingId { get; set; }

    public virtual Guid? LinkedBookingId { get; set; }

    public virtual string? LinkedBookingCode { get; set; }

    public virtual BookingRoomAdditionMode Mode { get; set; }

    public virtual Guid RoomTypeId { get; set; }

    public virtual string RoomTypeNameSnapshot { get; set; } = string.Empty;

    public virtual Guid? AppliedRatePlanId { get; set; }

    public virtual string RatePlanCodeSnapshot { get; set; } = string.Empty;

    public virtual string RatePlanNameSnapshot { get; set; } = string.Empty;

    public virtual DateTime CheckInDate { get; set; }

    public virtual DateTime CheckOutDate { get; set; }

    public virtual int Nights { get; set; }

    public virtual int AddedRoomsCount { get; set; } = 1;

    public virtual string? AssignedRoomNumbersSnapshot { get; set; }

    public virtual string DailyBreakdownJson { get; set; } = "[]";

    public virtual decimal AdditionalAmount { get; set; }

    public virtual string? Notes { get; set; }

    public virtual Guid? ProcessedByUserId { get; set; }

    public virtual string? ProcessedByUserName { get; set; }

    protected BookingRoomAddition()
    {
    }

    public BookingRoomAddition(
        Guid id,
        Guid? tenantId,
        Guid hotelId,
        Guid parentBookingId,
        Guid? linkedBookingId,
        string? linkedBookingCode,
        BookingRoomAdditionMode mode,
        Guid roomTypeId,
        string roomTypeNameSnapshot,
        Guid? appliedRatePlanId,
        string ratePlanCodeSnapshot,
        string ratePlanNameSnapshot,
        DateTime checkInDate,
        DateTime checkOutDate,
        int nights,
        int addedRoomsCount,
        string? assignedRoomNumbersSnapshot,
        string dailyBreakdownJson,
        decimal additionalAmount,
        string? notes = null,
        Guid? processedByUserId = null,
        string? processedByUserName = null)
        : base(id)
    {
        TenantId = tenantId;
        HotelId = hotelId;
        ParentBookingId = parentBookingId;
        LinkedBookingId = linkedBookingId;
        LinkedBookingCode = string.IsNullOrWhiteSpace(linkedBookingCode) ? null : linkedBookingCode.Trim();
        Mode = mode;
        RoomTypeId = roomTypeId;
        RoomTypeNameSnapshot = Check.NotNullOrWhiteSpace(roomTypeNameSnapshot, nameof(roomTypeNameSnapshot), 256);
        AppliedRatePlanId = appliedRatePlanId;
        RatePlanCodeSnapshot = Check.NotNullOrWhiteSpace(ratePlanCodeSnapshot, nameof(ratePlanCodeSnapshot), 32);
        RatePlanNameSnapshot = ratePlanNameSnapshot?.Trim() ?? string.Empty;
        CheckInDate = checkInDate.Date;
        CheckOutDate = checkOutDate.Date;
        Nights = Math.Max(1, nights);
        AddedRoomsCount = Math.Max(1, addedRoomsCount);
        AssignedRoomNumbersSnapshot = string.IsNullOrWhiteSpace(assignedRoomNumbersSnapshot)
            ? null
            : assignedRoomNumbersSnapshot.Trim();
        DailyBreakdownJson = string.IsNullOrWhiteSpace(dailyBreakdownJson) ? "[]" : dailyBreakdownJson;
        AdditionalAmount = Math.Max(0m, additionalAmount);
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        ProcessedByUserId = processedByUserId;
        ProcessedByUserName = string.IsNullOrWhiteSpace(processedByUserName) ? null : processedByUserName.Trim();
    }
}
