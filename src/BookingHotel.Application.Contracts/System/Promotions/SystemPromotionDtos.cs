using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Promotions;

namespace BookingHotel.SystemPromotions;

public class GetSystemPromotionsInput
{
    public string? Filter { get; set; }
    public PromotionStatus? Status { get; set; }
    public PromotionDiscountType? DiscountType { get; set; }
    public int SkipCount { get; set; } = 0;
    public int MaxResultCount { get; set; } = 10;
}

public class SystemPromotionSummaryDto
{
    public int TotalCount { get; set; }
    public int ActiveCount { get; set; }
    public int ScheduledCount { get; set; }
    public int InactiveOrExpiredCount { get; set; }
}

public class SystemPromotionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PromotionDiscountType DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal? MinOrderAmount { get; set; }
    public int? MinNights { get; set; }
    public int? MaxUsageCount { get; set; }
    public int? MaxUsagePerCustomer { get; set; }
    public int UsedCount { get; set; }
    public bool IsActive { get; set; }
    public PromotionStatus ComputedStatus { get; set; }
    public bool CanDelete { get; set; }
    public bool IsCodeAndTypeLocked { get; set; }
    public DateTime CreationTime { get; set; }
    public DateTime? LastModificationTime { get; set; }
}

public class SystemPromotionListResultDto
{
    public SystemPromotionSummaryDto Summary { get; set; } = new();
    public int TotalCount { get; set; }
    public List<SystemPromotionDto> Items { get; set; } = new();
}

public class CreateUpdateSystemPromotionDto
{
    [Required]
    [StringLength(PromotionConsts.MaxCodeLength, MinimumLength = PromotionConsts.MinCodeLength)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(PromotionConsts.MaxNameLength)]
    public string Name { get; set; } = string.Empty;

    [StringLength(PromotionConsts.MaxDescriptionLength)]
    public string? Description { get; set; }

    [Required]
    public PromotionDiscountType DiscountType { get; set; } = PromotionDiscountType.Percentage;

    [Range(0.01, 1000000000)]
    public decimal DiscountValue { get; set; }

    public decimal? MaxDiscountAmount { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    public decimal? MinOrderAmount { get; set; }

    public int? MinNights { get; set; }

    public int? MaxUsageCount { get; set; }

    public int? MaxUsagePerCustomer { get; set; }

    public bool IsActive { get; set; } = true;
}
