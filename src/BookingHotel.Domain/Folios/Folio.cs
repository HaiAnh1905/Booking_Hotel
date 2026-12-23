using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Folios;

public class Folio : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public const int MaxFolioNumberLength = 64;

    public Guid? TenantId { get; set; }
    public Guid HotelId { get; private set; }
    public Guid BookingId { get; private set; }
    public string FolioNumber { get; private set; } = string.Empty;
    public FolioStatus Status { get; set; } = FolioStatus.Open;
    public decimal RoomChargesTotal { get; set; }
    public decimal ServiceChargesTotal { get; set; }
    public decimal FeeChargesTotal { get; set; }
    public decimal AdjustmentTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public DateTime? SettledAt { get; set; }

    protected Folio()
    {
    }

    public Folio(
        Guid id,
        Guid? tenantId,
        Guid hotelId,
        Guid bookingId,
        string folioNumber)
        : base(id)
    {
        TenantId = tenantId;
        HotelId = hotelId;
        BookingId = bookingId;
        FolioNumber = Check.NotNullOrWhiteSpace(folioNumber, nameof(folioNumber), MaxFolioNumberLength).Trim();
        Status = FolioStatus.Open;
    }
}
