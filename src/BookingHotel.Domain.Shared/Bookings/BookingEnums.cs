namespace BookingHotel.Bookings;

public enum BookingStatus
{
    PendingConfirmation = 1,
    Confirmed = 2,
    CheckedIn = 3,
    Completed = 4,
    Rejected = 5,
    Cancelled = 6,
    NoShow = 7,
    PendingPayment = 8
}

public enum PaymentStatus
{
    Unpaid = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Refunded = 4
}

public enum BookingPaymentPolicy
{
    PayAtHotel = 1,
    PayOnline = 2,
    PayDeposit = 3,
    PayFullAmount = 4
}

public enum RoomAssignmentStatus
{
    Unassigned = 1,
    Assigned = 2,
    PartiallyAssigned = 3
}

public enum StayOperationAuditActionType
{
    PreviewExtendStay = 1,
    ConfirmExtendStay = 2,
    SelectAlternativeRatePlan = 3,
    CheckoutWithOutstandingBalance = 4,
    AssignRooms = 5,
    ReassignRoom = 6,
    EarlyCheckIn = 7,
    EarlyCheckInFeeWaived = 8,
    EarlyCheckOut = 9,
    EarlyCheckOutPenaltyWaived = 10,
    EarlyCheckOutRefundConfirmed = 11,
    LateCheckOutApproved = 12,
    LateCheckOutCancelled = 13,
    LateCheckOutCompleted = 14,
    LateCheckOutFeeWaived = 15,
    CancellationRefundConfirmed = 16,
    AddRoomInHouse = 17,
    ManualNoShow = 18,
    AutoNoShow = 19,
    LateArrivalHoldRecorded = 20,
    NoShowReinstated = 21
}

public enum EarlyCheckInFeeType
{
    Free = 0,
    PercentageOfFirstNight = 1,
    FixedPerRoom = 2
}

public enum FrontdeskCheckInMode
{
    Standard = 0,
    EarlyCheckIn = 1
}

public enum EarlyCheckInBlockReason
{
    None = 0,
    BeforeArrivalDate = 1,
    AfterCheckOutDate = 2,
    InvalidBookingStatus = 3,
    PolicyDisabled = 4,
    BeforeEarliestAllowedTime = 5,
    NoMatchingFeeTier = 6,
    InsufficientCleanRooms = 7
}

public enum CheckInRoomUnavailabilityReason
{
    None = 0,
    RoomInactiveOrClosed = 1,
    RoomOccupied = 2,
    RoomNotClean = 3,
    RoomClosureOverlap = 4,
    SameDayBookingConflict = 5,
    RoomTypeMismatch = 6
}

public enum TimelineTurnoverStatus
{
    Valid = 1,
    InsufficientBuffer = 2,
    DirectOverlap = 3
}

public enum ExtendStayRatePlanIssueReason
{
    None = 0,
    MissingOriginalRatePlan = 1,
    RatePlanDeleted = 2,
    RatePlanInactive = 3,
    ClosedToDeparture = 4
}

public enum FrontdeskCheckOutMode
{
    Standard = 0,
    EarlyCheckOut = 1,
    LateCheckOut = 2
}

public enum LateCheckOutFeeType
{
    Free = 0,
    PercentageOfLastNight = 1,
    FixedPerRoom = 2
}

public enum EarlyCheckOutPenaltyType
{
    Free = 0,
    PercentageOfUnusedNights = 1,
    OneUnusedNight = 2
}

public enum BookingRefundStatus
{
    None = 0,
    PendingRefund = 1,
    Refunded = 2
}

public enum FrontdeskStayAlertType
{
    OverdueCheckOut = 1,
    UpcomingCheckOut = 2,
    NoShowRisk = 3
}

public enum FrontdeskStayAlertSeverity
{
    Info = 0,
    Warning = 1,
    High = 2,
    Critical = 3
}

public enum BookingRoomAdditionMode
{
    SameBookingMerge = 1,
    LinkedBooking = 2
}
