using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Bookings;

public class BookingRoomGuest : FullAuditedEntity<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid BookingId { get; set; }

    public virtual int RoomIndex { get; set; }

    public virtual string GuestFullName { get; set; } = string.Empty;

    public virtual string? GuestNationality { get; set; }

    public virtual string? GuestContactInfo { get; set; }

    public virtual bool IsSameAsBooker { get; set; } = true;

    protected BookingRoomGuest()
    {
    }

    public BookingRoomGuest(
        Guid id,
        Guid bookingId,
        int roomIndex,
        string guestFullName,
        bool isSameAsBooker = true,
        string? guestNationality = null,
        string? guestContactInfo = null,
        Guid? tenantId = null)
        : base(id)
    {
        BookingId = bookingId;
        RoomIndex = roomIndex;
        GuestFullName = guestFullName;
        IsSameAsBooker = isSameAsBooker;
        GuestNationality = guestNationality;
        GuestContactInfo = guestContactInfo;
        TenantId = tenantId;
    }
}
