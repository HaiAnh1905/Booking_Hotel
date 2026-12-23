using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Promotions;

public class Promotion : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; set; }
    public Guid HotelId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public PromotionDiscountType DiscountType { get; private set; }
    public decimal DiscountValue { get; private set; }
    public decimal? MaxDiscountAmount { get; private set; }
    public DateTime StartDate { get; private set; }
    public DateTime EndDate { get; private set; }
    public decimal? MinOrderAmount { get; private set; }
    public int? MinNights { get; private set; }
    public int? MaxUsageCount { get; private set; }
    public int? MaxUsagePerCustomer { get; private set; }
    public int UsedCount { get; private set; }
    public PromotionScopeType ScopeType { get; private set; }
    public string? TargetIdsJson { get; private set; }
    public bool IsActive { get; private set; }

    protected Promotion()
    {
    }

    public Promotion(
        Guid id,
        Guid? tenantId,
        Guid hotelId,
        string code,
        string name,
        string? description,
        PromotionDiscountType discountType,
        decimal discountValue,
        decimal? maxDiscountAmount,
        DateTime startDate,
        DateTime endDate,
        decimal? minOrderAmount,
        int? minNights,
        int? maxUsageCount,
        int? maxUsagePerCustomer,
        PromotionScopeType scopeType,
        string? targetIdsJson,
        bool isActive = true)
        : base(id)
    {
        TenantId = tenantId;
        HotelId = hotelId;
        Code = code;
        Name = name;
        Description = description;
        DiscountType = discountType;
        DiscountValue = discountValue;
        MaxDiscountAmount = discountType == PromotionDiscountType.Percentage ? maxDiscountAmount : null;
        StartDate = DateTime.SpecifyKind(startDate.Date, DateTimeKind.Unspecified);
        EndDate = DateTime.SpecifyKind(endDate.Date, DateTimeKind.Unspecified);
        MinOrderAmount = minOrderAmount;
        MinNights = minNights;
        MaxUsageCount = maxUsageCount;
        MaxUsagePerCustomer = maxUsagePerCustomer;
        UsedCount = 0;
        ScopeType = scopeType;
        TargetIdsJson = scopeType == PromotionScopeType.AllRooms ? null : targetIdsJson;
        IsActive = isActive;
    }

    public void UpdateDetails(
        string code,
        string name,
        string? description,
        PromotionDiscountType discountType,
        decimal discountValue,
        decimal? maxDiscountAmount,
        DateTime startDate,
        DateTime endDate,
        decimal? minOrderAmount,
        int? minNights,
        int? maxUsageCount,
        int? maxUsagePerCustomer,
        PromotionScopeType scopeType,
        string? targetIdsJson,
        bool isActive)
    {
        if (UsedCount > 0 &&
            (!string.Equals(Code, code, StringComparison.OrdinalIgnoreCase) || DiscountType != discountType))
        {
            throw new BusinessException("BookingHotel:PromotionImmutableFieldWhenUsed");
        }

        Code = code;
        Name = name;
        Description = description;
        DiscountType = discountType;
        DiscountValue = discountValue;
        MaxDiscountAmount = discountType == PromotionDiscountType.Percentage ? maxDiscountAmount : null;
        StartDate = DateTime.SpecifyKind(startDate.Date, DateTimeKind.Unspecified);
        EndDate = DateTime.SpecifyKind(endDate.Date, DateTimeKind.Unspecified);
        MinOrderAmount = minOrderAmount;
        MinNights = minNights;
        MaxUsageCount = maxUsageCount;
        MaxUsagePerCustomer = maxUsagePerCustomer;
        ScopeType = scopeType;
        TargetIdsJson = scopeType == PromotionScopeType.AllRooms ? null : targetIdsJson;
        IsActive = isActive;
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
    }

    public void IncrementUsedCount(int delta = 1)
    {
        if (delta <= 0)
        {
            return;
        }

        UsedCount += delta;
    }

    public void DecrementUsedCount(int delta = 1)
    {
        if (delta <= 0)
        {
            return;
        }

        UsedCount = Math.Max(0, UsedCount - delta);
    }

    public void EnsureCanDelete()
    {
        if (UsedCount > 0)
        {
            throw new BusinessException("BookingHotel:PromotionInUseCannotDelete");
        }
    }
}
