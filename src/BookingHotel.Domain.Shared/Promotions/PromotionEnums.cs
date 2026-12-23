namespace BookingHotel.Promotions;

public enum PromotionDiscountType
{
    Percentage = 1,
    FixedAmount = 2
}

public enum PromotionScopeType
{
    AllRooms = 1,
    SpecificRoomTypes = 2,
    SpecificRatePlans = 3
}

public enum PromotionStatus
{
    Active = 1,
    Scheduled = 2,
    Paused = 3,
    Expired = 4,
    Exhausted = 5
}

public enum CustomerWalletVoucherStatus
{
    Available = 1,
    Used = 2,
    ExpiredOrExhausted = 3
}

public static class PromotionConsts
{
    public const int MinCodeLength = 3;
    public const int MaxCodeLength = 32;
    public const int MaxNameLength = 150;
    public const int MaxDescriptionLength = 1000;
    public const int MaxTargetIdsJsonLength = 4000;
    public const int MaxMinNights = 30;
    public const decimal MinPayableAmountAfterDiscount = 10_000m;
}
