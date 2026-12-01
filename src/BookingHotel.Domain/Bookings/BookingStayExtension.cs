using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Bookings;

public class BookingStayExtension : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual Guid BookingId { get; set; }

    public virtual DateTime PreviousCheckOutDate { get; set; }

    public virtual DateTime NewCheckOutDate { get; set; }

    public virtual int AddedNights { get; set; }

    public virtual int RoomsCount { get; set; } = 1;

    public virtual Guid? PreviousRatePlanId { get; set; }

    public virtual Guid? AppliedRatePlanId { get; set; }

    public virtual string RatePlanCodeSnapshot { get; set; } = string.Empty;

    public virtual string RatePlanNameSnapshot { get; set; } = string.Empty;

    public virtual bool IsAlternativeRatePlan { get; set; }

    public virtual string DailyBreakdownJson { get; set; } = "[]";

    public virtual decimal PreviousTotalAmount { get; set; }

    public virtual decimal AdditionalAmount { get; set; }

    public virtual decimal NewTotalAmount { get; set; }

    public virtual string? Notes { get; set; }

    public virtual Guid? ProcessedByUserId { get; set; }

    public virtual string? ProcessedByUserName { get; set; }

    protected BookingStayExtension()
    {
    }

    public BookingStayExtension(
        Guid id,
        Guid? tenantId,
        Guid hotelId,
        Guid bookingId,
        DateTime previousCheckOutDate,
        DateTime newCheckOutDate,
        int addedNights,
        int roomsCount,
        Guid? previousRatePlanId,
        Guid? appliedRatePlanId,
        string ratePlanCodeSnapshot,
        string ratePlanNameSnapshot,
        bool isAlternativeRatePlan,
        string dailyBreakdownJson,
        decimal previousTotalAmount,
        decimal additionalAmount,
        decimal newTotalAmount,
        string? notes = null,
        Guid? processedByUserId = null,
        string? processedByUserName = null)
        : base(id)
    {
        TenantId = tenantId;
        HotelId = hotelId;
        BookingId = bookingId;
        PreviousCheckOutDate = previousCheckOutDate.Date;
        NewCheckOutDate = newCheckOutDate.Date;
        AddedNights = addedNights;
        RoomsCount = Math.Max(1, roomsCount);
        PreviousRatePlanId = previousRatePlanId;
        AppliedRatePlanId = appliedRatePlanId;
        RatePlanCodeSnapshot = Check.NotNullOrWhiteSpace(ratePlanCodeSnapshot, nameof(ratePlanCodeSnapshot), 32);
        RatePlanNameSnapshot = ratePlanNameSnapshot?.Trim() ?? string.Empty;
        IsAlternativeRatePlan = isAlternativeRatePlan;
        DailyBreakdownJson = string.IsNullOrWhiteSpace(dailyBreakdownJson) ? "[]" : dailyBreakdownJson;
        PreviousTotalAmount = previousTotalAmount;
        AdditionalAmount = additionalAmount;
        NewTotalAmount = newTotalAmount;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        ProcessedByUserId = processedByUserId;
        ProcessedByUserName = string.IsNullOrWhiteSpace(processedByUserName) ? null : processedByUserName.Trim();
    }
}
