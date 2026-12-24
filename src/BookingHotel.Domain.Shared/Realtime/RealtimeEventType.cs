namespace BookingHotel.Realtime;

public static class RealtimeModules
{
    public const string Bookings = "Bookings";
    public const string Rooms = "Rooms";
    public const string StayOperations = "StayOperations";
    public const string Pricing = "Pricing";
    public const string Guests = "Guests";
    public const string Notifications = "Notifications";
    public const string Dashboard = "Dashboard";
    public const string Staff = "Staff";
}

public enum RealtimeEventType
{
    // 1. Bookings
    BookingCreated = 101,
    BookingCancelled = 102,
    BookingStatusChanged = 103,
    BookingPaymentUpdated = 104,

    // 2. Rooms
    RoomStatusChanged = 201,
    RoomClosureChanged = 202,
    RoomInventoryHoldChanged = 203,

    // 3. Stay Operations (Check-in / Check-out)
    BookingCheckedIn = 301,
    BookingCheckedOut = 302,
    BookingStayExtended = 303,
    BookingRoomAdded = 304,
    BookingRoomChanged = 305,
    LateCheckoutUpdated = 306,

    // 4. Pricing & Rate Plans
    RoomPriceUpdated = 401,
    RatePlanUpdated = 402,
    HotelRatePlanUpdated = 403,

    // 5. Guests
    GuestProfileUpdated = 501,

    // 6. Notifications
    StaffNotificationCreated = 601,
    CustomerNotificationCreated = 602,
    StayAlertUpdated = 603,

    // 7. Dashboard
    DashboardMetricsChanged = 701,

    // 8. Staff & Session Security
    StaffRolesOrHotelsChanged = 801,
    StaffAccountLockChanged = 802
}
