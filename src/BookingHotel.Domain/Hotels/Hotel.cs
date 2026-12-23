using System;
using System.Collections.Generic;
using BookingHotel.Bookings;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Hotels;

public class Hotel : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual string Name { get; set; } = string.Empty;

    public virtual string Code { get; set; } = string.Empty;

    public virtual string Address { get; set; } = string.Empty;

    public virtual string City { get; set; } = string.Empty;

    public virtual string Phone { get; set; } = string.Empty;

    public virtual string Email { get; set; } = string.Empty;

    public virtual int StarRating { get; set; } = 5;

    public virtual int RoomCount { get; set; } = 50;

    public virtual string ManagerName { get; set; } = string.Empty;

    public virtual HotelStatus Status { get; set; } = HotelStatus.Operating;

    public virtual TimeSpan StandardCheckInTime { get; set; } = new(14, 0, 0);

    public virtual TimeSpan StandardCheckOutTime { get; set; } = new(12, 0, 0);

    public virtual int TurnoverBufferMinutes { get; set; } = 60;

    public virtual string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";

    public virtual int BookingCutoffDays { get; set; } = 14;

    public virtual bool AllowEarlyCheckIn { get; set; } = true;

    public virtual TimeSpan EarliestAllowedCheckInTime { get; set; } = new(6, 0, 0);

    public virtual string? EarlyCheckInTiersJson { get; set; }

    public virtual int CheckOutGraceMinutes { get; set; } = 15;

    public virtual int CheckOutAlertLeadMinutes { get; set; } = 60;

    public virtual bool AllowLateCheckOut { get; set; } = true;

    public virtual TimeSpan LatestAllowedCheckOutTime { get; set; } = new(21, 0, 0);

    public virtual string? LateCheckOutTiersJson { get; set; }

    public virtual EarlyCheckOutPenaltyType EarlyCheckOutPenaltyType { get; set; } = EarlyCheckOutPenaltyType.Free;

    public virtual decimal EarlyCheckOutPenaltyValue { get; set; }

    public virtual bool AutoNoShowEnabled { get; set; } = true;

    public virtual TimeSpan NoShowCutoffTime { get; set; } = new(23, 59, 0);

    public virtual bool NoShowCutoffNextDay { get; set; }

    public virtual ICollection<HotelSuspensionRecord> SuspensionRecords { get; set; } = new List<HotelSuspensionRecord>();

    public virtual ICollection<HotelImage> Images { get; set; } = new List<HotelImage>();

    protected Hotel()
    {
    }

    public Hotel(
        Guid id,
        string name,
        string code,
        string address,
        string city,
        string phone,
        string email,
        int starRating,
        int roomCount,
        string managerName,
        HotelStatus status = HotelStatus.Operating,
        Guid? tenantId = null,
        TimeSpan? standardCheckInTime = null,
        TimeSpan? standardCheckOutTime = null,
        int bookingCutoffDays = 14,
        int turnoverBufferMinutes = 60)
        : base(id)
    {
        Name = name;
        Code = code;
        Address = address;
        City = city;
        Phone = phone;
        Email = email;
        StarRating = starRating;
        RoomCount = roomCount;
        ManagerName = managerName;
        Status = status;
        TenantId = tenantId;
        StandardCheckInTime = standardCheckInTime ?? new TimeSpan(14, 0, 0);
        StandardCheckOutTime = standardCheckOutTime ?? new TimeSpan(12, 0, 0);
        BookingCutoffDays = bookingCutoffDays;
        TurnoverBufferMinutes = turnoverBufferMinutes;

        var defaultPolicy = EarlyCheckInDomainService.BuildDefaultPolicy(StandardCheckInTime);
        AllowEarlyCheckIn = defaultPolicy.AllowEarlyCheckIn;
        EarliestAllowedCheckInTime = defaultPolicy.EarliestAllowedCheckInTime;
        EarlyCheckInTiersJson = EarlyCheckInDomainService.SerializeTiers(defaultPolicy.Tiers);

        var defaultCheckOutPolicy = CheckOutPolicyDomainService.BuildDefaultPolicy(StandardCheckOutTime);
        CheckOutGraceMinutes = defaultCheckOutPolicy.CheckOutGraceMinutes;
        CheckOutAlertLeadMinutes = defaultCheckOutPolicy.CheckOutAlertLeadMinutes;
        AllowLateCheckOut = defaultCheckOutPolicy.AllowLateCheckOut;
        LatestAllowedCheckOutTime = defaultCheckOutPolicy.LatestAllowedCheckOutTime;
        LateCheckOutTiersJson = CheckOutPolicyDomainService.SerializeTiers(defaultCheckOutPolicy.LateCheckOutTiers);
        EarlyCheckOutPenaltyType = defaultCheckOutPolicy.EarlyCheckOutPenaltyType;
        EarlyCheckOutPenaltyValue = defaultCheckOutPolicy.EarlyCheckOutPenaltyValue;
    }
}
