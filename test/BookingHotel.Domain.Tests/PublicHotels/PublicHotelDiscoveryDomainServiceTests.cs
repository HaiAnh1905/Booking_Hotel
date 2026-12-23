using System;
using System.Collections.Generic;
using BookingHotel.Bookings;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.PublicHotels;

public class PublicHotelDiscoveryDomainServiceTests
{
    private readonly PublicHotelDiscoveryDomainService _service = new(new RoomPricingDomainService());
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _otherTenantId = Guid.NewGuid();
    private readonly Guid _hotelId = Guid.NewGuid();
    private readonly DateTime _today = new(2026, 11, 25);

    [Fact]
    public void Should_Default_StayWindow_To_One_Night_And_Two_Guests()
    {
        var window = _service.NormalizeStayWindow(null, null, null, _today);

        window.CheckInDate.ShouldBe(_today);
        window.CheckOutDate.ShouldBe(_today.AddDays(1));
        window.Nights.ShouldBe(1);
        window.Guests.ShouldBe(2);
    }

    [Fact]
    public void Should_Reject_Past_CheckIn_And_Invalid_CheckOut()
    {
        var pastEx = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today.AddDays(-1), _today.AddDays(1), 2, _today));
        pastEx.Code.ShouldBe("BookingHotel:PublicInvalidStayDates");

        var sameDayEx = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today.AddDays(1), _today.AddDays(1), 2, _today));
        sameDayEx.Code.ShouldBe("BookingHotel:PublicInvalidStayDates");

        var reversedEx = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today.AddDays(3), _today.AddDays(2), 2, _today));
        reversedEx.Code.ShouldBe("BookingHotel:PublicInvalidStayDates");
    }

    [Fact]
    public void Should_Reject_Exceeding_Max_Nights_And_Invalid_Guests()
    {
        var nightsEx = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today, _today.AddDays(61), 2, _today));
        nightsEx.Code.ShouldBe("BookingHotel:PublicMaxStayNightsExceeded");

        var lowGuestEx = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today, _today.AddDays(2), 0, _today));
        lowGuestEx.Code.ShouldBe("BookingHotel:PublicInvalidGuestCount");

        var highGuestEx = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today, _today.AddDays(2), 25, _today));
        highGuestEx.Code.ShouldBe("BookingHotel:PublicInvalidGuestCount");
    }

    [Fact]
    public void Should_Calculate_Available_Rooms_Excluding_Maintenance_Closures_And_Bookings()
    {
        var roomType = new RoomType(Guid.NewGuid(), _hotelId, "Deluxe", 1_200_000m, 2, 3, 35, tenantId: _tenantId);
        var window = _service.NormalizeStayWindow(_today.AddDays(1), _today.AddDays(3), 2, _today);

        // 5 total rooms:
        // R1: Active & free
        // R2: Active & free
        // R3: UnderMaintenance (excluded from TotalActiveRoomCount)
        // R4: Active, has overlapping Active RoomClosure
        // R5: Active, has overlapping Confirmed Booking + active RoomAssignment
        var r1 = new Room(Guid.NewGuid(), _hotelId, roomType.Id, "101", 1, RoomOperationalStatus.Active, tenantId: _tenantId);
        var r2 = new Room(Guid.NewGuid(), _hotelId, roomType.Id, "102", 1, RoomOperationalStatus.Active, tenantId: _tenantId);
        var r3 = new Room(Guid.NewGuid(), _hotelId, roomType.Id, "103", 1, RoomOperationalStatus.UnderMaintenance, tenantId: _tenantId);
        var r4 = new Room(Guid.NewGuid(), _hotelId, roomType.Id, "104", 1, RoomOperationalStatus.Active, tenantId: _tenantId);
        var r5 = new Room(Guid.NewGuid(), _hotelId, roomType.Id, "105", 1, RoomOperationalStatus.Active, tenantId: _tenantId);

        var closureOnR4 = new RoomClosure(
            Guid.NewGuid(), _hotelId, r4.Id, RoomClosureType.Planned, "Repair AC",
            _today.AddDays(2), _today.AddDays(4), tenantId: _tenantId);

        var assignedBooking = new Booking(
            Guid.NewGuid(), _hotelId, "BK-001", "Guest A", "0901111111", "a@test.com",
            _today.AddDays(1), _today.AddDays(2), 1_200_000m,
            bookingStatus: BookingStatus.Confirmed,
            roomAssignmentStatus: RoomAssignmentStatus.Assigned,
            roomTypeId: roomType.Id,
            tenantId: _tenantId);

        var assignmentOnR5 = new RoomAssignment(
            Guid.NewGuid(), assignedBooking.Id, r5.Id, roomType.Id,
            _today.AddDays(1), _today.AddDays(2), isActive: true, tenantId: _tenantId);

        var unassignedBooking = new Booking(
            Guid.NewGuid(), _hotelId, "BK-002", "Guest B", "0902222222", "b@test.com",
            _today.AddDays(2), _today.AddDays(4), 2_400_000m,
            bookingStatus: BookingStatus.PendingConfirmation,
            roomAssignmentStatus: RoomAssignmentStatus.Unassigned,
            roomTypeId: roomType.Id,
            tenantId: _tenantId);

        // Cancelled booking MUST NOT consume inventory
        var cancelledBooking = new Booking(
            Guid.NewGuid(), _hotelId, "BK-003", "Guest C", "0903333333", "c@test.com",
            _today.AddDays(1), _today.AddDays(3), 2_400_000m,
            bookingStatus: BookingStatus.Cancelled,
            roomAssignmentStatus: RoomAssignmentStatus.Unassigned,
            roomTypeId: roomType.Id,
            tenantId: _tenantId);

        var result = _service.CalculateAvailableRoomCount(
            roomType,
            window,
            new List<Room> { r1, r2, r3, r4, r5 },
            new List<RoomClosure> { closureOnR4 },
            new List<Booking> { assignedBooking, unassignedBooking, cancelledBooking },
            new List<RoomAssignment> { assignmentOnR5 });

        // 4 active rooms (r1,r2,r4,r5) - r4 (closure) - r5 (assigned) - 1 unassigned booking = 1 available
        result.TotalActiveRoomCount.ShouldBe(4);
        result.AvailableRoomCount.ShouldBe(1);
        result.IsCapacitySufficient.ShouldBeTrue();
    }

    [Fact]
    public void Should_Isolate_Master_RatePlans_By_Tenant_And_Apply_Daily_Overrides_And_Restrictions()
    {
        var roomType = new RoomType(Guid.NewGuid(), _hotelId, "Suite", 2_000_000m, 2, 4, 50, tenantId: _tenantId);
        var window = _service.NormalizeStayWindow(_today.AddDays(1), _today.AddDays(3), 2, _today);
        var availability = new PublicRoomTypeAvailabilityResult
        {
            RoomTypeId = roomType.Id,
            TotalActiveRoomCount = 3,
            AvailableRoomCount = 2,
            IsCapacitySufficient = true
        };

        var ownFlexPlan = new RatePlan(Guid.NewGuid(), "Flexible BB", "FLEX-BB", "Free cancel", true, true, 24, 10m, _tenantId);
        var ownDisabledPlan = new RatePlan(Guid.NewGuid(), "Promo Off", "PROMO-OFF", "", false, false, 0, -10m, _tenantId);
        var foreignTenantPlan = new RatePlan(Guid.NewGuid(), "Other Chain Plan", "FOREIGN", "", true, true, 24, -50m, _otherTenantId);

        var hotelPlans = new List<HotelRatePlan>
        {
            new(Guid.NewGuid(), _hotelId, roomType.Id, ownFlexPlan.Id, isActive: true, customBasePrice: 2_200_000m, tenantId: _tenantId),
            new(Guid.NewGuid(), _hotelId, roomType.Id, ownDisabledPlan.Id, isActive: false, customBasePrice: 1_800_000m, tenantId: _tenantId)
        };

        // Night 1 (_today+1) overridden to 2,500,000 + CTA true; Night 2 (_today+2) stays 2,200,000
        var dailyOverride = new RoomPriceOverride(
            Guid.NewGuid(), _hotelId, roomType.Id, ownFlexPlan.Id,
            _today.AddDays(1), _today.AddDays(1),
            PriceAdjustmentType.FixedPrice, 2_500_000m, 2_500_000m,
            isClosedToArrival: true, isClosedToDeparture: false,
            creatorName: "Manager", tenantId: _tenantId);

        var quotes = _service.BuildRatePlanQuotes(
            _tenantId,
            roomType,
            availability,
            window,
            new List<RatePlan> { ownFlexPlan, ownDisabledPlan, foreignTenantPlan },
            hotelPlans,
            new List<RoomPriceOverride> { dailyOverride });

        // Foreign tenant plan & disabled plan MUST be excluded
        quotes.Count.ShouldBe(1);
        var q = quotes[0];
        q.RatePlanId.ShouldBe(ownFlexPlan.Id);
        q.IsStandardBaseRate.ShouldBeFalse();
        q.TotalStayPrice.ShouldBe(4_700_000m); // 2,500,000 + 2,200,000
        q.AverageNightlyPrice.ShouldBe(2_350_000m);
        q.IsBlockedByCta.ShouldBeTrue();
        q.IsAvailableForSelection.ShouldBeFalse();
        q.UnavailableReason.ShouldBe(PublicRateUnavailableReason.ClosedToArrival);
    }

    [Fact]
    public void Should_Return_Empty_Quotes_When_No_Explicit_Active_HotelRatePlan_Exists()
    {
        var roomType = new RoomType(Guid.NewGuid(), _hotelId, "Superior", 1_500_000m, 2, 2, 28, tenantId: _tenantId);
        var window = _service.NormalizeStayWindow(_today.AddDays(1), _today.AddDays(4), 2, _today);
        var availability = new PublicRoomTypeAvailabilityResult
        {
            RoomTypeId = roomType.Id,
            TotalActiveRoomCount = 2,
            AvailableRoomCount = 2,
            IsCapacitySufficient = true
        };

        var unlinkedMasterPlan = new RatePlan(Guid.NewGuid(), "Unlinked Flex", "FLEX", "Not linked", true, true, 24, 0m, _tenantId);

        // RM-031 Q1: Unlinked master plan & empty HotelRatePlan must NOT produce any fallback Standard Base Rate quote
        var quotes = _service.BuildRatePlanQuotes(
            _tenantId,
            roomType,
            availability,
            window,
            new List<RatePlan> { unlinkedMasterPlan },
            Array.Empty<HotelRatePlan>(),
            Array.Empty<RoomPriceOverride>());

        quotes.ShouldBeEmpty();
    }

    [Fact]
    public void Should_Hide_RatePlans_Violating_MinNights_Or_MaxNights_And_Expose_Constraints()
    {
        var roomType = new RoomType(Guid.NewGuid(), _hotelId, "Deluxe", 1_200_000m, 2, 2, 30, tenantId: _tenantId);
        var windowTwoNights = _service.NormalizeStayWindow(_today.AddDays(1), _today.AddDays(3), 2, _today);
        var availability = new PublicRoomTypeAvailabilityResult
        {
            RoomTypeId = roomType.Id,
            TotalActiveRoomCount = 2,
            AvailableRoomCount = 2,
            IsCapacitySufficient = true
        };

        var longStayPlan = new RatePlan(Guid.NewGuid(), "Long Stay", "LONG3", "", true, false, 24, -15m, _tenantId);
        var weekendPlan = new RatePlan(Guid.NewGuid(), "Weekend Deal", "WKND", "", true, true, 24, 0m, _tenantId);

        var hotelPlans = new List<HotelRatePlan>
        {
            new(Guid.NewGuid(), _hotelId, roomType.Id, longStayPlan.Id, isActive: true, customBasePrice: 1_000_000m, tenantId: _tenantId)
            {
                MinNights = 3
            },
            new(Guid.NewGuid(), _hotelId, roomType.Id, weekendPlan.Id, isActive: true, customBasePrice: 1_200_000m, tenantId: _tenantId)
            {
                MinNights = 2,
                MaxNights = 4
            }
        };

        // RM-031 Q2: 2-night stay hides LONG3 (MinNights = 3) and returns WKND with MinNights=2, MaxNights=4
        var quotes = _service.BuildRatePlanQuotes(
            _tenantId,
            roomType,
            availability,
            windowTwoNights,
            new List<RatePlan> { longStayPlan, weekendPlan },
            hotelPlans,
            Array.Empty<RoomPriceOverride>());

        quotes.Count.ShouldBe(1);
        quotes[0].RatePlanCode.ShouldBe("WKND");
        quotes[0].MinNights.ShouldBe(2);
        quotes[0].MaxNights.ShouldBe(4);
    }

    [Fact]
    public void Should_Flag_ExceedsMaxOccupancy_And_SoldOut_Correctly()
    {
        var roomType = new RoomType(Guid.NewGuid(), _hotelId, "Twin", 900_000m, 2, 2, 25, tenantId: _tenantId);
        var window = _service.NormalizeStayWindow(_today.AddDays(1), _today.AddDays(2), 4, _today);
        var stdPlan = new RatePlan(Guid.NewGuid(), "Standard", "STD", "", true, false, 24, 0m, _tenantId);
        var hotelPlans = new List<HotelRatePlan>
        {
            new(Guid.NewGuid(), _hotelId, roomType.Id, stdPlan.Id, isActive: true, customBasePrice: null, tenantId: _tenantId)
        };

        var overCapacity = new PublicRoomTypeAvailabilityResult
        {
            RoomTypeId = roomType.Id,
            TotalActiveRoomCount = 2,
            AvailableRoomCount = 2,
            IsCapacitySufficient = false
        };

        var capQuotes = _service.BuildRatePlanQuotes(
            _tenantId, roomType, overCapacity, window,
            new List<RatePlan> { stdPlan }, hotelPlans, Array.Empty<RoomPriceOverride>());

        capQuotes[0].IsAvailableForSelection.ShouldBeFalse();
        capQuotes[0].UnavailableReason.ShouldBe(PublicRateUnavailableReason.ExceedsMaxOccupancy);

        var soldOut = new PublicRoomTypeAvailabilityResult
        {
            RoomTypeId = roomType.Id,
            TotalActiveRoomCount = 2,
            AvailableRoomCount = 0,
            IsCapacitySufficient = true
        };

        var soldOutQuotes = _service.BuildRatePlanQuotes(
            _tenantId, roomType, soldOut, window,
            new List<RatePlan> { stdPlan }, hotelPlans, Array.Empty<RoomPriceOverride>());

        soldOutQuotes[0].IsAvailableForSelection.ShouldBeFalse();
        soldOutQuotes[0].UnavailableReason.ShouldBe(PublicRateUnavailableReason.SoldOut);
    }

    [Fact]
    public void Should_Parse_Amenities_From_Json_And_Comma_Fallback()
    {
        var fromJson = _service.ParseAmenitiesJson("[\"Wifi\", \"Pool\", \"Wifi\", \"\"]");
        fromJson.ShouldBe(new List<string> { "Wifi", "Pool" });

        var fromCsv = _service.ParseAmenitiesJson("Gym, Spa; Parking");
        fromCsv.ShouldBe(new List<string> { "Gym", "Spa", "Parking" });

        _service.ParseAmenitiesJson(null).ShouldBeEmpty();
    }

    [Fact]
    public void Should_Validate_Rooms_And_Split_Occupancy_Per_Room()
    {
        var invalidZero = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today, _today.AddDays(1), 2, _today, rooms: 0));
        invalidZero.Code.ShouldBe("BookingHotel:PublicInvalidRoomCount");

        var invalidMoreThanGuests = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today, _today.AddDays(1), 2, _today, rooms: 3));
        invalidMoreThanGuests.Code.ShouldBe("BookingHotel:PublicInvalidRoomCount");

        var invalidTooMany = Should.Throw<BusinessException>(() =>
            _service.NormalizeStayWindow(_today, _today.AddDays(1), 15, _today, rooms: 11));
        invalidTooMany.Code.ShouldBe("BookingHotel:PublicInvalidRoomCount");

        // 4 guests across 2 rooms -> each room only needs MaxOccupancy >= 2
        var multiRoomWindow = _service.NormalizeStayWindow(_today.AddDays(1), _today.AddDays(2), 4, _today, rooms: 2);
        multiRoomWindow.Rooms.ShouldBe(2);
        multiRoomWindow.MinRequiredOccupancyPerRoom.ShouldBe(2);

        var roomType = new RoomType(Guid.NewGuid(), _hotelId, "Deluxe", 1_000_000m, 2, 2, 30, tenantId: _tenantId);
        var r1 = new Room(Guid.NewGuid(), _hotelId, roomType.Id, "201", 2, RoomOperationalStatus.Active, tenantId: _tenantId);
        var r2 = new Room(Guid.NewGuid(), _hotelId, roomType.Id, "202", 2, RoomOperationalStatus.Active, tenantId: _tenantId);

        var twoAvailable = _service.CalculateAvailableRoomCount(
            roomType, multiRoomWindow, new List<Room> { r1, r2 },
            Array.Empty<RoomClosure>(), Array.Empty<Booking>(), Array.Empty<RoomAssignment>());

        twoAvailable.IsCapacitySufficient.ShouldBeTrue();
        twoAvailable.HasEnoughRooms.ShouldBeTrue();

        var onlyOneAvailable = _service.CalculateAvailableRoomCount(
            roomType, multiRoomWindow, new List<Room> { r1 },
            Array.Empty<RoomClosure>(), Array.Empty<Booking>(), Array.Empty<RoomAssignment>());

        onlyOneAvailable.IsCapacitySufficient.ShouldBeTrue();
        onlyOneAvailable.HasEnoughRooms.ShouldBeFalse();

        var stdPlan = new RatePlan(Guid.NewGuid(), "Standard", "STD", "", true, false, 24, 0m, _tenantId);
        var hotelPlans = new List<HotelRatePlan>
        {
            new(Guid.NewGuid(), _hotelId, roomType.Id, stdPlan.Id, isActive: true, customBasePrice: null, tenantId: _tenantId)
        };

        var insufficientQuotes = _service.BuildRatePlanQuotes(
            _tenantId, roomType, onlyOneAvailable, multiRoomWindow,
            new List<RatePlan> { stdPlan }, hotelPlans, Array.Empty<RoomPriceOverride>());

        insufficientQuotes[0].IsAvailableForSelection.ShouldBeFalse();
        insufficientQuotes[0].UnavailableReason.ShouldBe(PublicRateUnavailableReason.InsufficientRooms);
    }

    [Fact]
    public void Should_Compute_MultiRoom_Total_Daily_Breakdown_And_Policies()
    {
        var roomType = new RoomType(Guid.NewGuid(), _hotelId, "Suite Family", 1_000_000m, 4, 5, 32, tenantId: _tenantId);
        var window = _service.NormalizeStayWindow(_today.AddDays(1), _today.AddDays(3), 4, _today, rooms: 2);
        var availability = new PublicRoomTypeAvailabilityResult
        {
            RoomTypeId = roomType.Id,
            TotalActiveRoomCount = 3,
            AvailableRoomCount = 3,
            IsCapacitySufficient = true,
            HasEnoughRooms = true
        };

        var nonRefundPlan = new RatePlan(Guid.NewGuid(), "Non-refundable", "NON_REFUND", "Prepay before check-in", false, false, 0, -10m, _tenantId);
        var bbPlan = new RatePlan(Guid.NewGuid(), "Breakfast Included", "BB", "Free cancel 24h", true, true, 24, 10m, _tenantId);

        // Day 1 override for bbPlan = 1,300,000; Day 2 remains base 1,100,000 -> varying nightly prices!
        var day1Override = new RoomPriceOverride(
            Guid.NewGuid(), _hotelId, roomType.Id, bbPlan.Id,
            _today.AddDays(1), _today.AddDays(1),
            PriceAdjustmentType.FixedPrice, 1_300_000m, 1_300_000m,
            false, false, "Manager", _tenantId);

        var hotelPlans = new List<HotelRatePlan>
        {
            new(Guid.NewGuid(), _hotelId, roomType.Id, nonRefundPlan.Id, isActive: true, customBasePrice: null, tenantId: _tenantId),
            new(Guid.NewGuid(), _hotelId, roomType.Id, bbPlan.Id, isActive: true, customBasePrice: null, tenantId: _tenantId)
        };

        var quotes = _service.BuildRatePlanQuotes(
            _tenantId,
            roomType,
            availability,
            window,
            new List<RatePlan> { nonRefundPlan, bbPlan },
            hotelPlans,
            new List<RoomPriceOverride> { day1Override });

        var nr = quotes.Find(q => q.RatePlanCode == "NON_REFUND")!;
        nr.PaymentPolicy.ShouldBe(PublicRatePaymentPolicy.PrepayBeforeCheckIn);
        nr.BreakfastGuestCount.ShouldBe(0);
        nr.PerRoomStayPrice.ShouldBe(1_800_000m); // 900k * 2 nights
        nr.TotalStayPrice.ShouldBe(3_600_000m);   // 2 rooms
        nr.TotalPayableAmount.ShouldBe(3_600_000m);
        nr.HasVaryingNightlyPrices.ShouldBeFalse();

        var bb = quotes.Find(q => q.RatePlanCode == "BB")!;
        bb.PaymentPolicy.ShouldBe(PublicRatePaymentPolicy.PayAtHotel);
        bb.BreakfastGuestCount.ShouldBe(4);
        bb.HasVaryingNightlyPrices.ShouldBeTrue();
        bb.MinNightlyPrice.ShouldBe(1_100_000m);
        bb.MaxNightlyPrice.ShouldBe(1_300_000m);
        bb.DailyPrices.Count.ShouldBe(2);
        bb.PerRoomStayPrice.ShouldBe(2_400_000m); // 1,300k + 1,100k
        bb.TotalStayPrice.ShouldBe(4_800_000m);   // 2 rooms
        bb.TotalPayableAmount.ShouldBe(4_800_000m);
    }
}
