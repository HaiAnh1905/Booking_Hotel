using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Promotions;

public class PromotionDomainService : DomainService
{
    private static readonly Regex ValidCodeRegex = new(
        "^[A-Z0-9_-]{3,32}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string NormalizeAndValidateCode(string? rawCode)
    {
        var normalized = (rawCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!ValidCodeRegex.IsMatch(normalized))
        {
            throw new BusinessException("BookingHotel:PromotionCodeInvalid");
        }

        return normalized;
    }

    public string NormalizeAndValidateName(string? rawName)
    {
        var normalized = (rawName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > PromotionConsts.MaxNameLength)
        {
            throw new BusinessException("BookingHotel:PromotionNameRequired");
        }

        return normalized;
    }

    public string? NormalizeDescription(string? rawDescription)
    {
        if (string.IsNullOrWhiteSpace(rawDescription))
        {
            return null;
        }

        var trimmed = rawDescription.Trim();
        return trimmed.Length > PromotionConsts.MaxDescriptionLength
            ? trimmed[..PromotionConsts.MaxDescriptionLength]
            : trimmed;
    }

    public void ValidateRules(
        PromotionDiscountType discountType,
        decimal discountValue,
        decimal? maxDiscountAmount,
        DateTime startDate,
        DateTime endDate,
        decimal? minOrderAmount,
        int? minNights,
        int? maxUsageCount,
        int? maxUsagePerCustomer,
        int currentUsedCount = 0)
    {
        if (!Enum.IsDefined(typeof(PromotionDiscountType), discountType))
        {
            throw new BusinessException("BookingHotel:PromotionDiscountValueInvalid");
        }

        if (discountValue <= 0m || (discountType == PromotionDiscountType.Percentage && discountValue > 100m))
        {
            throw new BusinessException("BookingHotel:PromotionDiscountValueInvalid");
        }

        if (discountType == PromotionDiscountType.Percentage &&
            maxDiscountAmount.HasValue &&
            maxDiscountAmount.Value <= 0m)
        {
            throw new BusinessException("BookingHotel:PromotionMaxDiscountInvalid");
        }

        if (endDate.Date < startDate.Date)
        {
            throw new BusinessException("BookingHotel:PromotionInvalidDateRange");
        }

        if (minOrderAmount.HasValue && minOrderAmount.Value < 0m)
        {
            throw new BusinessException("BookingHotel:PromotionMinOrderInvalid");
        }

        if (minNights.HasValue && (minNights.Value < 1 || minNights.Value > PromotionConsts.MaxMinNights))
        {
            throw new BusinessException("BookingHotel:PromotionMinNightsInvalid");
        }

        if (maxUsageCount.HasValue)
        {
            if (maxUsageCount.Value < 1 || maxUsageCount.Value < currentUsedCount)
            {
                throw new BusinessException("BookingHotel:PromotionMaxUsageBelowUsedCount")
                    .WithData("UsedCount", currentUsedCount);
            }
        }

        if (maxUsagePerCustomer.HasValue && maxUsagePerCustomer.Value < 1)
        {
            throw new BusinessException("BookingHotel:PromotionPerCustomerUsageInvalid");
        }

        if (maxUsageCount.HasValue &&
            maxUsagePerCustomer.HasValue &&
            maxUsagePerCustomer.Value > maxUsageCount.Value)
        {
            throw new BusinessException("BookingHotel:PromotionPerCustomerExceedsTotalUsage");
        }
    }

    public string? SerializeTargetIds(PromotionScopeType scopeType, IEnumerable<Guid>? targetIds)
    {
        if (scopeType == PromotionScopeType.AllRooms)
        {
            return null;
        }

        var distinct = (targetIds ?? Enumerable.Empty<Guid>())
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (distinct.Count == 0)
        {
            throw new BusinessException("BookingHotel:PromotionScopeTargetsRequired");
        }

        var json = JsonSerializer.Serialize(distinct);
        if (json.Length > PromotionConsts.MaxTargetIdsJsonLength)
        {
            throw new BusinessException("BookingHotel:PromotionInvalidScopeTargets");
        }

        return json;
    }

    public List<Guid> ParseTargetIds(string? targetIdsJson)
    {
        if (string.IsNullOrWhiteSpace(targetIdsJson))
        {
            return new List<Guid>();
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<Guid>>(targetIdsJson);
            return list?.Where(id => id != Guid.Empty).Distinct().ToList() ?? new List<Guid>();
        }
        catch
        {
            return new List<Guid>();
        }
    }

    public PromotionStatus ComputeStatus(Promotion promotion, DateTime hotelToday)
    {
        return ComputeStatusCore(
            promotion.IsActive,
            promotion.StartDate,
            promotion.EndDate,
            promotion.MaxUsageCount,
            promotion.UsedCount,
            hotelToday);
    }

    public PromotionStatus ComputeStatus(PlatformPromotion promotion, DateTime platformToday)
    {
        return ComputeStatusCore(
            promotion.IsActive,
            promotion.StartDate,
            promotion.EndDate,
            promotion.MaxUsageCount,
            promotion.UsedCount,
            platformToday);
    }

    private static PromotionStatus ComputeStatusCore(
        bool isActive,
        DateTime startDate,
        DateTime endDate,
        int? maxUsageCount,
        int usedCount,
        DateTime referenceToday)
    {
        var today = referenceToday.Date;

        if (!isActive)
        {
            return PromotionStatus.Paused;
        }

        if (today > endDate.Date)
        {
            return PromotionStatus.Expired;
        }

        if (maxUsageCount.HasValue && usedCount >= maxUsageCount.Value)
        {
            return PromotionStatus.Exhausted;
        }

        if (today < startDate.Date)
        {
            return PromotionStatus.Scheduled;
        }

        return PromotionStatus.Active;
    }

    public PromotionEvaluationResult EvaluateAndCalculateDiscount(
        Promotion? promotion,
        Guid hotelId,
        Guid roomTypeId,
        Guid? ratePlanId,
        DateTime checkInDate,
        DateTime checkOutDate,
        int nights,
        decimal originalTotalAmount,
        DateTime hotelToday,
        int customerUsedCount)
    {
        if (promotion == null || promotion.IsDeleted || promotion.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:PromotionNotFound");
        }

        if (!promotion.IsActive)
        {
            throw new BusinessException("BookingHotel:PromotionNotActive");
        }

        var today = hotelToday.Date;
        if (today > promotion.EndDate.Date)
        {
            throw new BusinessException("BookingHotel:PromotionExpired");
        }

        var stayStart = checkInDate.Date;
        var lastStayNight = checkOutDate.Date > stayStart ? checkOutDate.Date.AddDays(-1) : stayStart;

        if (lastStayNight < promotion.StartDate.Date)
        {
            throw new BusinessException("BookingHotel:PromotionNotStarted");
        }

        if (stayStart > promotion.EndDate.Date)
        {
            throw new BusinessException("BookingHotel:PromotionStayDateOutOfRange")
                .WithData("StartDate", promotion.StartDate.ToString("dd/MM/yyyy"))
                .WithData("EndDate", promotion.EndDate.ToString("dd/MM/yyyy"));
        }

        if (promotion.MaxUsageCount.HasValue && promotion.UsedCount >= promotion.MaxUsageCount.Value)
        {
            throw new BusinessException("BookingHotel:PromotionExhausted");
        }

        if (promotion.MaxUsagePerCustomer.HasValue && customerUsedCount >= promotion.MaxUsagePerCustomer.Value)
        {
            throw new BusinessException("BookingHotel:PromotionCustomerLimitReached");
        }

        if (promotion.ScopeType == PromotionScopeType.SpecificRoomTypes)
        {
            var targets = ParseTargetIds(promotion.TargetIdsJson);
            if (!targets.Contains(roomTypeId))
            {
                throw new BusinessException("BookingHotel:PromotionNotApplicableToRoomType");
            }
        }
        else if (promotion.ScopeType == PromotionScopeType.SpecificRatePlans)
        {
            var targets = ParseTargetIds(promotion.TargetIdsJson);
            if (!ratePlanId.HasValue || !targets.Contains(ratePlanId.Value))
            {
                throw new BusinessException("BookingHotel:PromotionNotApplicableToRatePlan");
            }
        }

        if (promotion.MinNights.HasValue && nights < promotion.MinNights.Value)
        {
            throw new BusinessException("BookingHotel:PromotionMinNightsNotMet")
                .WithData("MinNights", promotion.MinNights.Value);
        }

        if (promotion.MinOrderAmount.HasValue && originalTotalAmount < promotion.MinOrderAmount.Value)
        {
            throw new BusinessException("BookingHotel:PromotionMinOrderNotMet")
                .WithData("MinOrderAmount", promotion.MinOrderAmount.Value.ToString("N0"));
        }

        decimal discountAmount;
        if (promotion.DiscountType == PromotionDiscountType.Percentage)
        {
            discountAmount = Math.Round(
                originalTotalAmount * (promotion.DiscountValue / 100m),
                0,
                MidpointRounding.AwayFromZero);

            if (promotion.MaxDiscountAmount.HasValue && discountAmount > promotion.MaxDiscountAmount.Value)
            {
                discountAmount = Math.Round(promotion.MaxDiscountAmount.Value, 0, MidpointRounding.AwayFromZero);
            }
        }
        else
        {
            discountAmount = Math.Round(promotion.DiscountValue, 0, MidpointRounding.AwayFromZero);
        }

        if (discountAmount <= 0m)
        {
            throw new BusinessException("BookingHotel:PromotionDiscountValueInvalid");
        }

        var finalTotalAmount = originalTotalAmount - discountAmount;
        if (finalTotalAmount < PromotionConsts.MinPayableAmountAfterDiscount)
        {
            throw new BusinessException("BookingHotel:PromotionFinalAmountBelowMinimum");
        }

        return new PromotionEvaluationResult
        {
            Promotion = promotion,
            OriginalTotalAmount = originalTotalAmount,
            DiscountAmount = discountAmount,
            FinalTotalAmount = finalTotalAmount
        };
    }

    public PromotionEvaluationResult? TryEvaluateDiscount(
        Promotion? promotion,
        Guid hotelId,
        Guid roomTypeId,
        Guid? ratePlanId,
        DateTime checkInDate,
        DateTime checkOutDate,
        int nights,
        decimal originalTotalAmount,
        DateTime hotelToday,
        int customerUsedCount)
    {
        try
        {
            return EvaluateAndCalculateDiscount(
                promotion,
                hotelId,
                roomTypeId,
                ratePlanId,
                checkInDate,
                checkOutDate,
                nights,
                originalTotalAmount,
                hotelToday,
                customerUsedCount);
        }
        catch (BusinessException)
        {
            return null;
        }
    }

    /// <summary>
    /// RM-041 (Q1: B &amp; Q2: Custom): Thẩm định &amp; tính giảm giá Ưu đãi Toàn Nền tảng nối tiếp trên phần còn lại sau giảm giá Khách sạn.
    /// - Bắt buộc khách hàng đã bấm "Nhận ưu đãi" vào Ví (isClaimedInWallet == true).
    /// - MinOrderAmount kiểm tra trên originalTotalAmount (giá phòng gốc trước mọi mã giảm giá).
    /// - PlatformDiscount tính trên afterHotelAmount = originalTotalAmount - hotelDiscountAmount.
    /// - Không tự cắt giảm voucher; chặn cứng nếu finalTotalAmount &lt; 10.000 VND.
    /// </summary>
    public PlatformPromotionEvaluationResult EvaluatePlatformDiscount(
        PlatformPromotion? promotion,
        bool isClaimedInWallet,
        DateTime checkInDate,
        DateTime checkOutDate,
        int nights,
        decimal originalTotalAmount,
        decimal hotelDiscountAmount,
        DateTime platformToday,
        int customerUsedCount)
    {
        if (promotion == null || promotion.IsDeleted)
        {
            throw new BusinessException("BookingHotel:PlatformPromotionNotFound");
        }

        if (!isClaimedInWallet)
        {
            throw new BusinessException("BookingHotel:PlatformPromotionNotClaimed");
        }

        if (!promotion.IsActive)
        {
            throw new BusinessException("BookingHotel:PromotionNotActive");
        }

        var today = platformToday.Date;
        if (today > promotion.EndDate.Date)
        {
            throw new BusinessException("BookingHotel:PromotionExpired");
        }

        var stayStart = checkInDate.Date;
        var lastStayNight = checkOutDate.Date > stayStart ? checkOutDate.Date.AddDays(-1) : stayStart;

        if (lastStayNight < promotion.StartDate.Date)
        {
            throw new BusinessException("BookingHotel:PromotionNotStarted");
        }

        if (stayStart > promotion.EndDate.Date)
        {
            throw new BusinessException("BookingHotel:PromotionStayDateOutOfRange")
                .WithData("StartDate", promotion.StartDate.ToString("dd/MM/yyyy"))
                .WithData("EndDate", promotion.EndDate.ToString("dd/MM/yyyy"));
        }

        if (promotion.MaxUsageCount.HasValue && promotion.UsedCount >= promotion.MaxUsageCount.Value)
        {
            throw new BusinessException("BookingHotel:PromotionExhausted");
        }

        if (promotion.MaxUsagePerCustomer.HasValue && customerUsedCount >= promotion.MaxUsagePerCustomer.Value)
        {
            throw new BusinessException("BookingHotel:PromotionCustomerLimitReached");
        }

        if (promotion.MinNights.HasValue && nights < promotion.MinNights.Value)
        {
            throw new BusinessException("BookingHotel:PromotionMinNightsNotMet")
                .WithData("MinNights", promotion.MinNights.Value);
        }

        // Q2 Custom: Kiểm tra MinOrderAmount trên giá phòng gốc ban đầu trước mọi giảm giá
        if (promotion.MinOrderAmount.HasValue && originalTotalAmount < promotion.MinOrderAmount.Value)
        {
            throw new BusinessException("BookingHotel:PromotionMinOrderNotMet")
                .WithData("MinOrderAmount", promotion.MinOrderAmount.Value.ToString("N0"));
        }

        var afterHotelAmount = originalTotalAmount - hotelDiscountAmount;
        if (afterHotelAmount <= 0m)
        {
            throw new BusinessException(hotelDiscountAmount > 0m
                ? "BookingHotel:PromotionStackFinalAmountBelowMinimum"
                : "BookingHotel:PromotionFinalAmountBelowMinimum");
        }

        // Q2 Custom: Tính giảm giá nền tảng nối tiếp trên afterHotelAmount
        decimal platformDiscountAmount;
        if (promotion.DiscountType == PromotionDiscountType.Percentage)
        {
            platformDiscountAmount = Math.Round(
                afterHotelAmount * (promotion.DiscountValue / 100m),
                0,
                MidpointRounding.AwayFromZero);

            if (promotion.MaxDiscountAmount.HasValue && platformDiscountAmount > promotion.MaxDiscountAmount.Value)
            {
                platformDiscountAmount = Math.Round(promotion.MaxDiscountAmount.Value, 0, MidpointRounding.AwayFromZero);
            }
        }
        else
        {
            platformDiscountAmount = Math.Round(promotion.DiscountValue, 0, MidpointRounding.AwayFromZero);
        }

        if (platformDiscountAmount <= 0m)
        {
            throw new BusinessException("BookingHotel:PromotionDiscountValueInvalid");
        }

        var finalTotalAmount = afterHotelAmount - platformDiscountAmount;
        if (finalTotalAmount < PromotionConsts.MinPayableAmountAfterDiscount)
        {
            throw new BusinessException(hotelDiscountAmount > 0m
                ? "BookingHotel:PromotionStackFinalAmountBelowMinimum"
                : "BookingHotel:PromotionFinalAmountBelowMinimum");
        }

        return new PlatformPromotionEvaluationResult
        {
            Promotion = promotion,
            OriginalTotalAmount = originalTotalAmount,
            HotelDiscountAmount = hotelDiscountAmount,
            AfterHotelAmount = afterHotelAmount,
            PlatformDiscountAmount = platformDiscountAmount,
            FinalTotalAmount = finalTotalAmount
        };
    }

    public PlatformPromotionEvaluationResult? TryEvaluatePlatformDiscount(
        PlatformPromotion? promotion,
        bool isClaimedInWallet,
        DateTime checkInDate,
        DateTime checkOutDate,
        int nights,
        decimal originalTotalAmount,
        decimal hotelDiscountAmount,
        DateTime platformToday,
        int customerUsedCount)
    {
        try
        {
            return EvaluatePlatformDiscount(
                promotion,
                isClaimedInWallet,
                checkInDate,
                checkOutDate,
                nights,
                originalTotalAmount,
                hotelDiscountAmount,
                platformToday,
                customerUsedCount);
        }
        catch (BusinessException)
        {
            return null;
        }
    }
}

public class PromotionEvaluationResult
{
    public Promotion Promotion { get; set; } = null!;
    public decimal OriginalTotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FinalTotalAmount { get; set; }
}

public class PlatformPromotionEvaluationResult
{
    public PlatformPromotion Promotion { get; set; } = null!;
    public decimal OriginalTotalAmount { get; set; }
    public decimal HotelDiscountAmount { get; set; }
    public decimal AfterHotelAmount { get; set; }
    public decimal PlatformDiscountAmount { get; set; }
    public decimal FinalTotalAmount { get; set; }
}
