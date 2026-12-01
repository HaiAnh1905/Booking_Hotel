using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Hotels;

public class HotelImage : FullAuditedEntity<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual string Url { get; set; } = string.Empty;

    public virtual string PublicId { get; set; } = string.Empty;

    public virtual string? Caption { get; set; }

    public virtual bool IsPrimary { get; set; }

    public virtual int SortOrder { get; set; }

    protected HotelImage()
    {
    }

    public HotelImage(
        Guid id,
        Guid hotelId,
        string url,
        string publicId,
        string? caption = null,
        bool isPrimary = false,
        int sortOrder = 0,
        Guid? tenantId = null)
        : base(id)
    {
        HotelId = hotelId;
        Url = url;
        PublicId = publicId;
        Caption = caption;
        IsPrimary = isPrimary;
        SortOrder = sortOrder;
        TenantId = tenantId;
    }
}
