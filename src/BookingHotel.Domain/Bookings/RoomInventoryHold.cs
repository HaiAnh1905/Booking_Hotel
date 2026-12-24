using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Bookings;

/// <summary>
/// RM-042: Phiên giữ phòng tạm thời có thời hạn (Soft Hold — mặc định 10 phút)
/// chống đặt trùng khi nhiều khách hàng cùng thao tác trên những phòng cuối cùng.
/// </summary>
public class RoomInventoryHold : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual Guid RoomTypeId { get; set; }

    public virtual Guid? RatePlanId { get; set; }

    public virtual Guid UserId { get; set; }

    public virtual DateTime CheckInDate { get; set; }

    public virtual DateTime CheckOutDate { get; set; }

    public virtual int RoomsCount { get; set; }

    public virtual RoomInventoryHoldStatus Status { get; set; }

    public virtual DateTime ExpiresAtUtc { get; set; }

    public virtual Guid? ConvertedBookingId { get; set; }

    public virtual DateTime? ReleasedAtUtc { get; set; }

    public virtual string? ReleaseReason { get; set; }

    protected RoomInventoryHold()
    {
    }

    public RoomInventoryHold(
        Guid id,
        Guid? tenantId,
        Guid hotelId,
        Guid roomTypeId,
        Guid? ratePlanId,
        Guid userId,
        DateTime checkInDate,
        DateTime checkOutDate,
        int roomsCount,
        DateTime expiresAtUtc)
        : base(id)
    {
        if (checkOutDate.Date <= checkInDate.Date)
        {
            throw new BusinessException("BookingHotel:PublicInvalidStayDates");
        }

        TenantId = tenantId;
        HotelId = hotelId;
        RoomTypeId = roomTypeId;
        RatePlanId = ratePlanId;
        UserId = userId;
        CheckInDate = checkInDate.Date;
        CheckOutDate = checkOutDate.Date;
        RoomsCount = Math.Max(1, roomsCount);
        Status = RoomInventoryHoldStatus.Active;
        ExpiresAtUtc = expiresAtUtc;
    }

    public bool IsCurrentlyActive(DateTime utcNow)
    {
        return Status == RoomInventoryHoldStatus.Active && ExpiresAtUtc > utcNow;
    }

    public bool MatchesSelection(
        Guid hotelId,
        Guid roomTypeId,
        DateTime checkInDate,
        DateTime checkOutDate,
        int roomsCount)
    {
        return HotelId == hotelId &&
               RoomTypeId == roomTypeId &&
               CheckInDate.Date == checkInDate.Date &&
               CheckOutDate.Date == checkOutDate.Date &&
               RoomsCount == Math.Max(1, roomsCount);
    }

    public void UpdateSelection(
        DateTime checkInDate,
        DateTime checkOutDate,
        int roomsCount,
        Guid? ratePlanId)
    {
        if (checkOutDate.Date <= checkInDate.Date)
        {
            throw new BusinessException("BookingHotel:PublicInvalidStayDates");
        }

        CheckInDate = checkInDate.Date;
        CheckOutDate = checkOutDate.Date;
        RoomsCount = Math.Max(1, roomsCount);
        RatePlanId = ratePlanId;
    }

    public void UpdateRatePlan(Guid? ratePlanId)
    {
        RatePlanId = ratePlanId;
    }

    public void MarkConverted(Guid bookingId, DateTime utcNow)
    {
        Status = RoomInventoryHoldStatus.Converted;
        ConvertedBookingId = bookingId;
        ReleasedAtUtc = utcNow;
        ReleaseReason = "ConvertedToBooking";
    }

    public void MarkReleased(string? reason, DateTime utcNow)
    {
        if (Status != RoomInventoryHoldStatus.Active)
        {
            return;
        }

        Status = RoomInventoryHoldStatus.Released;
        ReleasedAtUtc = utcNow;
        ReleaseReason = string.IsNullOrWhiteSpace(reason)
            ? "CustomerReleased"
            : reason.Trim().Length > RoomInventoryHoldConsts.MaxReleaseReasonLength
                ? reason.Trim()[..RoomInventoryHoldConsts.MaxReleaseReasonLength]
                : reason.Trim();
    }

    public void MarkExpired(DateTime utcNow)
    {
        if (Status != RoomInventoryHoldStatus.Active)
        {
            return;
        }

        Status = RoomInventoryHoldStatus.Expired;
        ReleasedAtUtc = utcNow;
        ReleaseReason = "Expired";
    }
}
