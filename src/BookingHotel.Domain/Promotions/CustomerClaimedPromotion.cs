using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace BookingHotel.Promotions;

/// <summary>
/// Bản ghi lưu trữ ưu đãi Toàn Nền tảng mà Khách hàng đã bấm "Nhận ưu đãi" vào Ví cá nhân (Host-level, RM-041).
/// </summary>
public class CustomerClaimedPromotion : CreationAuditedEntity<Guid>
{
    public Guid UserId { get; private set; }
    public Guid PlatformPromotionId { get; private set; }

    protected CustomerClaimedPromotion()
    {
    }

    public CustomerClaimedPromotion(Guid id, Guid userId, Guid platformPromotionId)
        : base(id)
    {
        UserId = userId;
        PlatformPromotionId = platformPromotionId;
    }
}
