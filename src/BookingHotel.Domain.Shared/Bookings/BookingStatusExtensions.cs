using System;

namespace BookingHotel.Bookings;

/// <summary>
/// Single source of truth for BookingStatus classifications (e.g., inventory-occupying bookings).
/// </summary>
public static class BookingStatusExtensions
{
    /// <summary>
    /// Booking statuses that actively occupy room inventory (translatable in EF Core LINQ via Contains).
    /// </summary>
    public static readonly BookingStatus[] InventoryOccupyingStatuses =
    {
        BookingStatus.PendingConfirmation,
        BookingStatus.PendingPayment,
        BookingStatus.Confirmed,
        BookingStatus.CheckedIn
    };

    public static bool IsInventoryOccupying(this BookingStatus status)
    {
        return status is BookingStatus.PendingConfirmation
            or BookingStatus.PendingPayment
            or BookingStatus.Confirmed
            or BookingStatus.CheckedIn;
    }
}
