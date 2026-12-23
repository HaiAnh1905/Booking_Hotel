using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Folios;

public class HotelExtraService : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public const int MaxNameLength = 160;
    public const int MaxUnitLength = 40;
    public const int MaxDescriptionLength = 500;

    public Guid? TenantId { get; set; }
    public Guid HotelId { get; private set; }
    public string NameVi { get; private set; } = string.Empty;
    public string NameEn { get; private set; } = string.Empty;
    public ExtraServiceCategory Category { get; private set; }
    public string UnitVi { get; private set; } = string.Empty;
    public string UnitEn { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;

    protected HotelExtraService()
    {
    }

    public HotelExtraService(
        Guid id,
        Guid? tenantId,
        Guid hotelId,
        string nameVi,
        string nameEn,
        ExtraServiceCategory category,
        string unitVi,
        string unitEn,
        decimal unitPrice,
        string? description = null,
        bool isActive = true)
        : base(id)
    {
        TenantId = tenantId;
        HotelId = hotelId;
        UpdateDetails(nameVi, nameEn, category, unitVi, unitEn, unitPrice, description);
        IsActive = isActive;
    }

    public void UpdateDetails(
        string nameVi,
        string nameEn,
        ExtraServiceCategory category,
        string unitVi,
        string unitEn,
        decimal unitPrice,
        string? description)
    {
        if (unitPrice < 0m)
        {
            throw new BusinessException("BookingHotel:InvalidServiceUnitPrice");
        }

        NameVi = Check.NotNullOrWhiteSpace(nameVi, nameof(nameVi), MaxNameLength).Trim();
        NameEn = Check.NotNullOrWhiteSpace(nameEn, nameof(nameEn), MaxNameLength).Trim();
        Category = category;
        UnitVi = Check.NotNullOrWhiteSpace(unitVi, nameof(unitVi), MaxUnitLength).Trim();
        UnitEn = Check.NotNullOrWhiteSpace(unitEn, nameof(unitEn), MaxUnitLength).Trim();
        UnitPrice = Math.Round(unitPrice, 0, MidpointRounding.AwayFromZero);
        Description = string.IsNullOrWhiteSpace(description)
            ? null
            : Check.Length(description.Trim(), nameof(description), MaxDescriptionLength);
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
    }
}
