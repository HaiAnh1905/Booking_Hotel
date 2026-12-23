using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Promotions;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.Manager.Promotions;

public class GetManagerPromotionsInput : PagedResultRequestDto
{
    [Required]
    public Guid HotelId { get; set; }

    public string? Filter { get; set; }

    public PromotionStatus? Status { get; set; }

    public PromotionDiscountType? DiscountType { get; set; }
}

public class ManagerPromotionSummaryDto
{
    public int TotalCount { get; set; }
    public int ActiveCount { get; set; }
    public int ScheduledCount { get; set; }
    public int InactiveOrExpiredCount { get; set; }
}

public class ManagerPromotionDto : EntityDto<Guid>
{
    public Guid HotelId { get; set; }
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
    public PromotionScopeType ScopeType { get; set; }
    public List<Guid> TargetIds { get; set; } = new();
    public List<string> TargetNames { get; set; } = new();
    public bool IsActive { get; set; }
    public PromotionStatus ComputedStatus { get; set; }
    public bool CanDelete { get; set; }
    public bool IsCodeAndTypeLocked { get; set; }
    public DateTime CreationTime { get; set; }
    public DateTime? LastModificationTime { get; set; }
}

public class ManagerPromotionListResultDto
{
    public ManagerPromotionSummaryDto Summary { get; set; } = new();
    public long TotalCount { get; set; }
    public List<ManagerPromotionDto> Items { get; set; } = new();
}

public class CreateUpdatePromotionDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    [StringLength(PromotionConsts.MaxCodeLength, MinimumLength = PromotionConsts.MinCodeLength)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(PromotionConsts.MaxNameLength)]
    public string Name { get; set; } = string.Empty;

    [StringLength(PromotionConsts.MaxDescriptionLength)]
    public string? Description { get; set; }

    public PromotionDiscountType DiscountType { get; set; } = PromotionDiscountType.Percentage;

    public decimal DiscountValue { get; set; }

    public decimal? MaxDiscountAmount { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public decimal? MinOrderAmount { get; set; }

    public int? MinNights { get; set; }

    public int? MaxUsageCount { get; set; }

    public int? MaxUsagePerCustomer { get; set; }

    public PromotionScopeType ScopeType { get; set; } = PromotionScopeType.AllRooms;

    public List<Guid> TargetIds { get; set; } = new();

    public bool IsActive { get; set; } = true;
}

public class PromotionScopeOptionItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
}

public class PromotionScopeOptionsDto
{
    public List<PromotionScopeOptionItemDto> RoomTypes { get; set; } = new();
    public List<PromotionScopeOptionItemDto> RatePlans { get; set; } = new();
}
