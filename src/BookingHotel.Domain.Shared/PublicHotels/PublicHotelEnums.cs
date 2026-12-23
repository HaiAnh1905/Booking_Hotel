namespace BookingHotel.PublicHotels;

public enum PublicHotelSortBy
{
    Default = 0,
    PriceAsc = 1,
    PriceDesc = 2,
    StarRatingDesc = 3,
    ReviewScoreDesc = 4
}

public enum PublicRateUnavailableReason
{
    None = 0,
    SoldOut = 1,
    ExceedsMaxOccupancy = 2,
    ClosedToArrival = 3,
    ClosedToDeparture = 4,
    ClosedToArrivalAndDeparture = 5,
    InsufficientRooms = 6
}

public enum PublicRatePaymentPolicy
{
    PayAtHotel = 1,
    PrepayBeforeCheckIn = 2
}
