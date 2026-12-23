using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Reviews;

public class ReviewReport : CreationAuditedEntity<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid ReviewId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual Guid ReporterUserId { get; set; }

    public virtual string Reason { get; set; } = string.Empty;

    protected ReviewReport()
    {
    }

    public ReviewReport(
        Guid id,
        Guid reviewId,
        Guid hotelId,
        Guid reporterUserId,
        string reason,
        Guid? tenantId = null)
        : base(id)
    {
        ReviewId = reviewId;
        HotelId = hotelId;
        ReporterUserId = reporterUserId;
        Reason = reason;
        TenantId = tenantId;
    }
}
