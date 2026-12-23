namespace BookingHotel.Notifications;

public enum StaffNotificationTargetRole
{
    SystemAdmin = 1,
    TenantAdmin = 2,
    HotelManager = 3,
    Receptionist = 4
}

public enum StaffNotificationCategory
{
    Booking = 1,
    Payment = 2,
    Approval = 3,
    RoomAndStay = 4,
    ComplaintAndSla = 5,
    HotelOperations = 6,
    StaffAndSecurity = 7,
    SystemInfrastructure = 8
}

public enum StaffNotificationSeverity
{
    Info = 1,
    Warning = 2,
    Urgent = 3
}

public enum StaffNotificationEventType
{
    // Receptionist
    NewBookingReceived = 101,
    BookingOnlinePaid = 102,
    BookingCancelledOrNoShow = 103,
    ApprovalTicketReviewed = 104,

    // Hotel Manager
    ApprovalTicketCreated = 201,
    ManagerBookingActivity = 202,
    ComplaintSlaAlert = 203,
    RoomClosureBookingImpact = 204,
    CustomerReviewSubmitted = 205,
    CustomerReviewReported = 206,

    // Tenant Admin
    HotelStatusChanged = 301,
    StaffAccountLocked = 302,
    RatePlanPolicyChanged = 303,

    // System Admin
    TenantLifecycleChanged = 401,
    EmailDeliveryFailed = 402,
    RefreshTokenReuseDetected = 403
}
