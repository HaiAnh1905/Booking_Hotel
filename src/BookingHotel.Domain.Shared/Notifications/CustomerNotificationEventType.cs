namespace BookingHotel.Notifications;

public enum CustomerNotificationEventType
{
    // Group 1: Booking & Confirmation (101..107)
    BookingConfirmedCreated = 101,
    BookingPendingPaymentCreated = 102,
    BookingConfirmedByHotel = 103,
    BookingCancelledPaymentExpired = 104,
    BookingCancelledByCustomer = 105,
    BookingCancelledByHotel = 106,
    BookingMarkedNoShow = 107,

    // Group 2: Payment, Balance & Refund (201..205)
    OnlinePaymentSucceeded = 201,
    OnlinePaymentFailed = 202,
    FrontdeskPaymentSettled = 203,
    RefundPendingRecorded = 204,
    RefundCompleted = 205,

    // Group 3: Stay Lifecycle Changes (301..309)
    CheckedInStandard = 301,
    CheckedInEarly = 302,
    RoomReassigned = 303,
    StayExtended = 304,
    RoomAddedSameBooking = 305,
    RoomAddedLinkedBooking = 306,
    LateCheckOutApproved = 307,
    LateCheckOutCancelled = 308,
    CheckedOutCompleted = 309,

    // Group 4: Proactive Real-Time Reminders (401..403)
    ReminderPaymentExpiringSoon = 401,
    ReminderUpcomingCheckIn = 402,
    ReminderUpcomingCheckOut = 403,

    // Group 5: Reviews & Feedback (501)
    ReviewRepliedByHotel = 501
}
