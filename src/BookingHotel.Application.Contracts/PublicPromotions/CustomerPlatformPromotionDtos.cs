using System;
using System.Collections.Generic;
using BookingHotel.Promotions;

namespace BookingHotel.PublicPromotions;

public class PublicPlatformPromotionDto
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
    public int UsedCount { get; set; }
    public int? RemainingUsageCount { get; set; }
    public int? MaxUsagePerCustomer { get; set; }
    public PromotionStatus ComputedStatus { get; set; }
    public bool IsClaimed { get; set; }
    public DateTime? ClaimedAt { get; set; }
    public int CustomerUsedCount { get; set; }
    public bool IsCustomerLimitReached { get; set; }
    public bool CanClaim { get; set; }
}

public class ClaimPlatformPromotionResultDto
{
    public Guid PlatformPromotionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public bool AlreadyClaimed { get; set; }
    public DateTime ClaimedAt { get; set; }
}

public class CustomerWalletVoucherItemDto
{
    public Guid ClaimId { get; set; }
    public Guid PlatformPromotionId { get; set; }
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
    public int UsedCount { get; set; }
    public int? RemainingUsageCount { get; set; }
    public int? MaxUsagePerCustomer { get; set; }
    public int CustomerUsedCount { get; set; }
    public PromotionStatus ComputedStatus { get; set; }
    public CustomerWalletVoucherStatus WalletStatus { get; set; }
    public DateTime ClaimedAt { get; set; }
}

public class CustomerVoucherWalletDto
{
    public int TotalCount { get; set; }
    public int AvailableCount { get; set; }
    public int UsedCount { get; set; }
    public int ExpiredOrExhaustedCount { get; set; }
    public List<CustomerWalletVoucherItemDto> Items { get; set; } = new();
}
