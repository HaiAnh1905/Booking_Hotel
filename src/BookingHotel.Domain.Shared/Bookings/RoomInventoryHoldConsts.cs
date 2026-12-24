namespace BookingHotel.Bookings;

public static class RoomInventoryHoldConsts
{
    public const int DefaultHoldDurationMinutes = 10;
    public const int WarningThresholdSeconds = 120;
    public const int DefaultLockTimeoutSeconds = 10;
    public const int DefaultCleanupIntervalSeconds = 30;
    public const int MaxReleaseReasonLength = 256;
}

public enum RoomInventoryHoldStatus
{
    Active = 1,
    Converted = 2,
    Released = 3,
    Expired = 4
}
