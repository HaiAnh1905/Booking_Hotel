using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace BookingHotel.Promotions;

/// <summary>
/// Chương trình ưu đãi & mã giảm giá Toàn Nền tảng (Host-only, AllPlatform — RM-040).
/// Tách bạch hoàn toàn với Promotion cấp cơ sở (RM-038) để sẵn sàng cộng dồn 1 mã Nền tảng + 1 mã Khách sạn.
/// </summary>
public class PlatformPromotion : FullAuditedAggregateRoot<Guid>
{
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
    public bool IsActive { get; private set; }

    protected PlatformPromotion()
    {
    }

    public PlatformPromotion(
        Guid id,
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
        bool isActive = true)
        : base(id)
    {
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
