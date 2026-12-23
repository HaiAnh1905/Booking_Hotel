namespace BookingHotel.Folios;

public enum ExtraServiceCategory
{
    Minibar = 1,
    Laundry = 2,
    FoodAndBeverage = 3,
    AirportTransfer = 4,
    DamageFee = 5,
    Other = 6
}

public enum FolioStatus
{
    Open = 1,
    Settled = 2,
    Void = 3
}

public enum FolioLineItemType
{
    RoomCharge = 1,
    StayExtension = 2,
    AddedRoom = 3,
    EarlyCheckInFee = 4,
    LateCheckOutFee = 5,
    EarlyCheckOutPenalty = 6,
    ServiceCharge = 7,
    ManualAdjustment = 8
}
