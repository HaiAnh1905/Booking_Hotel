using System;
using System.Collections.Generic;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Bookings;

public class BookingStayExtensionDomainServiceTests
{
    private readonly RoomPricingDomainService _pricingService = new();
    private readonly BookingStayExtensionDomainService _service;

    public BookingStayExtensionDomainServiceTests()
    {
        _service = new BookingStayExtensionDomainService(_pricingService);
    }

    private static (Guid TenantId, Guid HotelId, RoomType RoomType, RatePlan StandardPlan, RatePlan BreakfastPlan) CreateBaseCatalog()
    {
        var tenantId = Guid.NewGuid();
        var hotelId = Guid.NewGuid();
        var roomType = new RoomType(
            Guid.NewGuid(),
            hotelId,
            "Deluxe Double",
            basePrice: 500_000m,
            standardOccupancy: 2,
            maxOccupancy: 3,
            tenantId: tenantId);

        var standardPlan = new RatePlan(
            Guid.NewGuid(),
            "Gói Tiêu Chuẩn",
            "STANDARD",
            "Linh hoạt hủy trước 24h",
            isRefundable: true,
            includesBreakfast: false,
            cancellationCutoffHours: 24,
            defaultPriceAdjustmentPercent: 0m,
            tenantId: tenantId);

        var breakfastPlan = new RatePlan(
            Guid.NewGuid(),
            "Gói Kèm Ăn Sáng",
            "BB",
            "Bao gồm buffet sáng",
            isRefundable: true,
            includesBreakfast: true,
            cancellationCutoffHours: 24,
            defaultPriceAdjustmentPercent: 10m,
            tenantId: tenantId);

        return (tenantId, hotelId, roomType, standardPlan, breakfastPlan);
    }

    private static Booking CreateCheckedInBooking(
        Guid tenantId,
        Guid hotelId,
        Guid roomTypeId,
        Guid? ratePlanId,
        DateTime checkIn,
        DateTime checkOut,
        int roomsCount = 1,
        BookingStatus status = BookingStatus.CheckedIn)
    {
        return new Booking(
            Guid.NewGuid(),
            hotelId,
            "BH-20261127-EXT01",
            "Nguyễn Văn A",
            "0901234567",
            "a@example.com",
            checkIn,
            checkOut,
            1_000_000m,
            0m,
            status,
            PaymentStatus.Paid,
            RoomAssignmentStatus.Assigned,
            tenantId: tenantId,
            roomTypeId: roomTypeId)
        {
            RatePlanId = ratePlanId,
            RatePlanCode = ratePlanId.HasValue ? "STANDARD" : string.Empty,
            RatePlanName = ratePlanId.HasValue ? "Gói Tiêu Chuẩn" : string.Empty,
            RoomsCount = roomsCount
        };
    }

    [Fact]
    public void ValidateEligibility_RejectsNonCheckedInOrMissingRoomAssignment()
    {
        var (tenantId, hotelId, roomType, standardPlan, _) = CreateBaseCatalog();
        var confirmed = CreateCheckedInBooking(
            tenantId, hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 26), new DateTime(2026, 11, 28), status: BookingStatus.Confirmed);
        var assign = new RoomAssignment(
            Guid.NewGuid(), confirmed.Id, Guid.NewGuid(), roomType.Id,
            confirmed.CheckInDate, confirmed.CheckOutDate, true, tenantId);

        Should.Throw<BusinessException>(() => _service.ValidateEligibility(confirmed, new[] { assign }))
            .Code.ShouldBe("BookingHotel:ExtendStayBookingNotCheckedIn");

        var checkedInNoRoom = CreateCheckedInBooking(
            tenantId, hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 26), new DateTime(2026, 11, 28), status: BookingStatus.CheckedIn);

        Should.Throw<BusinessException>(() => _service.ValidateEligibility(checkedInNoRoom, Array.Empty<RoomAssignment>()))
            .Code.ShouldBe("BookingHotel:ExtendStayNoActiveRoomAssignment");
    }

    [Fact]
    public void ValidateAndCalculateAddedNights_EnforcesPositiveAndMax30Nights()
    {
        var current = new DateTime(2026, 11, 28);

        Should.Throw<BusinessException>(() => _service.ValidateAndCalculateAddedNights(current, current))
            .Code.ShouldBe("BookingHotel:ExtendStayInvalidDateRange");

        Should.Throw<BusinessException>(() => _service.ValidateAndCalculateAddedNights(current, current.AddDays(-1)))
            .Code.ShouldBe("BookingHotel:ExtendStayInvalidDateRange");

        Should.Throw<BusinessException>(() => _service.ValidateAndCalculateAddedNights(current, current.AddDays(31)))
            .Code.ShouldBe("BookingHotel:ExtendStayMaxNightsExceeded");

        _service.ValidateAndCalculateAddedNights(current, current.AddDays(30)).ShouldBe(30);
    }

    [Fact]
    public void EvaluateExtension_HappyPathWithDailyPriceOverride_ComputesExactNightlyBreakdown()
    {
        var (tenantId, hotelId, roomType, standardPlan, breakfastPlan) = CreateBaseCatalog();
        var room201 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "201", 2, occupancyStatus: RoomOccupancyStatus.Occupied, tenantId: tenantId);
        var booking = CreateCheckedInBooking(
            tenantId, hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 26), new DateTime(2026, 11, 28));
        var assign = new RoomAssignment(
            Guid.NewGuid(), booking.Id, room201.Id, roomType.Id,
            booking.CheckInDate, booking.CheckOutDate, true, tenantId);

        // Weekend override on 29/11 -> 650,000 VND; 28/11 stays base 500,000 VND
        var weekendOverride = new RoomPriceOverride(
            Guid.NewGuid(), hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 29), new DateTime(2026, 11, 29),
            PriceAdjustmentType.FixedPrice, 650_000m, 650_000m,
            isClosedToArrival: true, // Q2: CTA must be ignored for in-house extension!
            isClosedToDeparture: false,
            creatorName: "Manager",
            tenantId: tenantId);

        var result = _service.EvaluateExtension(
            booking, roomType, tenantId,
            newCheckOutDate: new DateTime(2026, 11, 30),
            selectedRatePlanId: null,
            useStandardBaseRate: false,
            bookingActiveAssignments: new[] { assign },
            roomsForRoomType: new[] { room201 },
            allAssignedRooms: new[] { room201 },
            hotelClosures: Array.Empty<RoomClosure>(),
            hotelInventoryBookings: new[] { booking },
            hotelActiveAssignments: new[] { assign },
            tenantMasterRatePlans: new[] { standardPlan, breakfastPlan },
            hotelRatePlansForRoomType: Array.Empty<HotelRatePlan>(),
            priceOverridesForRoomType: new[] { weekendOverride });

        result.CanConfirm.ShouldBeTrue();
        result.HasConflicts.ShouldBeFalse();
        result.AddedNights.ShouldBe(2);
        result.IsOriginalRatePlanValid.ShouldBeTrue();
        result.AppliedRatePlan.ShouldNotBeNull();
        result.AppliedRatePlan!.RatePlanId.ShouldBe(standardPlan.Id);
        result.DailyPrices.Count.ShouldBe(2);
        result.DailyPrices[0].Date.ShouldBe(new DateTime(2026, 11, 28));
        result.DailyPrices[0].UnitPrice.ShouldBe(500_000m);
        result.DailyPrices[1].Date.ShouldBe(new DateTime(2026, 11, 29));
        result.DailyPrices[1].UnitPrice.ShouldBe(650_000m);
        result.AdditionalAmount.ShouldBe(1_150_000m);
    }

    [Fact]
    public void EvaluateExtension_PhysicalRoomBookedByAnotherGuest_ReportsConflictAndBlocksConfirm()
    {
        var (tenantId, hotelId, roomType, standardPlan, _) = CreateBaseCatalog();
        var room201 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "201", 2, occupancyStatus: RoomOccupancyStatus.Occupied, tenantId: tenantId);
        var room202 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "202", 2, occupancyStatus: RoomOccupancyStatus.Vacant, tenantId: tenantId);

        var bookingA = CreateCheckedInBooking(
            tenantId, hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 26), new DateTime(2026, 11, 28));
        var assignA = new RoomAssignment(
            Guid.NewGuid(), bookingA.Id, room201.Id, roomType.Id,
            bookingA.CheckInDate, bookingA.CheckOutDate, true, tenantId);

        var bookingB = new Booking(
            Guid.NewGuid(), hotelId, "BH-20261128-GUESTB", "Trần Văn B", "0912345678", "b@example.com",
            new DateTime(2026, 11, 28), new DateTime(2026, 11, 29), 500_000m,
            bookingStatus: BookingStatus.Confirmed, tenantId: tenantId, roomTypeId: roomType.Id);
        var assignB = new RoomAssignment(
            Guid.NewGuid(), bookingB.Id, room201.Id, roomType.Id,
            bookingB.CheckInDate, bookingB.CheckOutDate, true, tenantId);

        var result = _service.EvaluateExtension(
            bookingA, roomType, tenantId,
            new DateTime(2026, 11, 30), null, false,
            new[] { assignA },
            new[] { room201, room202 },
            new[] { room201, room202 },
            Array.Empty<RoomClosure>(),
            new[] { bookingA, bookingB },
            new[] { assignA, assignB },
            new[] { standardPlan },
            Array.Empty<HotelRatePlan>(),
            Array.Empty<RoomPriceOverride>());

        result.CanConfirm.ShouldBeFalse();
        result.HasConflicts.ShouldBeTrue();
        result.PhysicalRoomBookingConflicts.Count.ShouldBe(1);
        result.PhysicalRoomBookingConflicts[0].ConflictingBookingCode.ShouldBe("BH-20261128-GUESTB");
        result.PhysicalRoomBookingConflicts[0].RoomNumber.ShouldBe("201");
        result.PhysicalRoomBookingConflicts[0].ConflictStartDate.ShouldBe(new DateTime(2026, 11, 28));
        result.PhysicalRoomBookingConflicts[0].ConflictEndDate.ShouldBe(new DateTime(2026, 11, 29));
        // RoomType still has room202 free, so inventory shortage is empty, only physical conflict!
        result.InventoryShortageDays.ShouldBeEmpty();
    }

    [Fact]
    public void EvaluateExtension_RoomClosureAndMaintenance_BlocksExtension()
    {
        var (tenantId, hotelId, roomType, standardPlan, _) = CreateBaseCatalog();
        var room201 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "201", 2,
            operationalStatus: RoomOperationalStatus.UnderMaintenance,
            occupancyStatus: RoomOccupancyStatus.Occupied,
            tenantId: tenantId)
        {
            MaintenanceReason = "Sửa điều hòa"
        };
        var booking = CreateCheckedInBooking(
            tenantId, hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 26), new DateTime(2026, 11, 28));
        var assign = new RoomAssignment(
            Guid.NewGuid(), booking.Id, room201.Id, roomType.Id,
            booking.CheckInDate, booking.CheckOutDate, true, tenantId);
        var closure = new RoomClosure(
            Guid.NewGuid(), hotelId, room201.Id, RoomClosureType.Planned,
            "Bảo trì ống nước", new DateTime(2026, 11, 29), new DateTime(2026, 12, 1),
            tenantId: tenantId)
        {
            Status = RoomClosureStatus.Pending
        };

        var result = _service.EvaluateExtension(
            booking, roomType, tenantId,
            new DateTime(2026, 11, 30), null, false,
            new[] { assign },
            new[] { room201 },
            new[] { room201 },
            new[] { closure },
            new[] { booking },
            new[] { assign },
            new[] { standardPlan },
            Array.Empty<HotelRatePlan>(),
            Array.Empty<RoomPriceOverride>());

        result.CanConfirm.ShouldBeFalse();
        result.RoomClosureConflicts.Count.ShouldBe(1);
        result.RoomClosureConflicts[0].Reason.ShouldBe("Bảo trì ống nước");
        result.PhysicalRoomUnavailableIssues.Count.ShouldBe(1);
    }

    [Fact]
    public void EvaluateExtension_MultiRoomInventoryShortageOnSpecificNight_PinpointsShortageDay()
    {
        var (tenantId, hotelId, roomType, standardPlan, _) = CreateBaseCatalog();
        var r201 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "201", 2, occupancyStatus: RoomOccupancyStatus.Occupied, tenantId: tenantId);
        var r202 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "202", 2, occupancyStatus: RoomOccupancyStatus.Occupied, tenantId: tenantId);
        var r203 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "203", 2, occupancyStatus: RoomOccupancyStatus.Vacant, tenantId: tenantId);

        // Multi-room booking holding 2 rooms (201 & 202)
        var booking = CreateCheckedInBooking(
            tenantId, hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 26), new DateTime(2026, 11, 28), roomsCount: 2);
        var assign1 = new RoomAssignment(Guid.NewGuid(), booking.Id, r201.Id, roomType.Id, booking.CheckInDate, booking.CheckOutDate, true, tenantId);
        var assign2 = new RoomAssignment(Guid.NewGuid(), booking.Id, r202.Id, roomType.Id, booking.CheckInDate, booking.CheckOutDate, true, tenantId);

        // Unassigned online booking for 2 rooms on night 29/11 -> leaves only 1 room out of 3!
        var unassignedOnline = new Booking(
            Guid.NewGuid(), hotelId, "BH-20261129-UNASS", "Khách Online", "0988888888", "o@example.com",
            new DateTime(2026, 11, 29), new DateTime(2026, 11, 30), 1_000_000m,
            bookingStatus: BookingStatus.Confirmed, tenantId: tenantId, roomTypeId: roomType.Id)
        {
            RoomsCount = 2
        };

        var result = _service.EvaluateExtension(
            booking, roomType, tenantId,
            new DateTime(2026, 11, 30), null, false,
            new[] { assign1, assign2 },
            new[] { r201, r202, r203 },
            new[] { r201, r202, r203 },
            Array.Empty<RoomClosure>(),
            new[] { booking, unassignedOnline },
            new[] { assign1, assign2 },
            new[] { standardPlan },
            Array.Empty<HotelRatePlan>(),
            Array.Empty<RoomPriceOverride>());

        result.CanConfirm.ShouldBeFalse();
        result.InventoryShortageDays.Count.ShouldBe(1);
        result.InventoryShortageDays[0].Date.ShouldBe(new DateTime(2026, 11, 29));
        result.InventoryShortageDays[0].AvailableRooms.ShouldBe(1);
        result.InventoryShortageDays[0].RequiredRooms.ShouldBe(2);
        // Pricing still computed accurately for 2 rooms x 2 nights = 2,000,000
        result.AdditionalAmount.ShouldBe(2_000_000m);
    }

    [Fact]
    public void EvaluateExtension_OriginalRatePlanBlockedByCtd_RequiresExplicitAlternativeSelection()
    {
        var (tenantId, hotelId, roomType, standardPlan, breakfastPlan) = CreateBaseCatalog();
        var r201 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "201", 2, occupancyStatus: RoomOccupancyStatus.Occupied, tenantId: tenantId);
        var booking = CreateCheckedInBooking(
            tenantId, hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 26), new DateTime(2026, 11, 28));
        var assign = new RoomAssignment(Guid.NewGuid(), booking.Id, r201.Id, roomType.Id, booking.CheckInDate, booking.CheckOutDate, true, tenantId);

        // CTD on NewCheckOutDate (30/11) for StandardPlan -> blocks original plan per Q2!
        var ctdOverride = new RoomPriceOverride(
            Guid.NewGuid(), hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 30), new DateTime(2026, 11, 30),
            PriceAdjustmentType.RestrictionsOnly, null, null,
            isClosedToArrival: false, isClosedToDeparture: true,
            creatorName: "Manager", tenantId: tenantId);

        // Step 1: Without selecting alternative -> blocks confirm & offers BreakfastPlan
        var preview1 = _service.EvaluateExtension(
            booking, roomType, tenantId,
            new DateTime(2026, 11, 30), selectedRatePlanId: null, useStandardBaseRate: false,
            new[] { assign }, new[] { r201 }, new[] { r201 },
            Array.Empty<RoomClosure>(), new[] { booking }, new[] { assign },
            new[] { standardPlan, breakfastPlan }, Array.Empty<HotelRatePlan>(), new[] { ctdOverride });

        preview1.IsOriginalRatePlanValid.ShouldBeFalse();
        preview1.OriginalRatePlanIssueReason.ShouldBe(ExtendStayRatePlanIssueReason.ClosedToDeparture);
        preview1.RequiresAlternativeRatePlanSelection.ShouldBeTrue();
        preview1.AppliedRatePlan.ShouldBeNull();
        preview1.CanConfirm.ShouldBeFalse();
        preview1.AlternativeRatePlans.Count.ShouldBe(1);
        preview1.AlternativeRatePlans[0].RatePlanId.ShouldBe(breakfastPlan.Id);

        // Step 2: Receptionist explicitly selects BreakfastPlan (+10% = 550k/night) -> allowed!
        var preview2 = _service.EvaluateExtension(
            booking, roomType, tenantId,
            new DateTime(2026, 11, 30), selectedRatePlanId: breakfastPlan.Id, useStandardBaseRate: false,
            new[] { assign }, new[] { r201 }, new[] { r201 },
            Array.Empty<RoomClosure>(), new[] { booking }, new[] { assign },
            new[] { standardPlan, breakfastPlan }, Array.Empty<HotelRatePlan>(), new[] { ctdOverride });

        preview2.CanConfirm.ShouldBeTrue();
        preview2.RequiresAlternativeRatePlanSelection.ShouldBeFalse();
        preview2.AppliedRatePlan.ShouldNotBeNull();
        preview2.AppliedRatePlan!.RatePlanId.ShouldBe(breakfastPlan.Id);
        preview2.AppliedRatePlan.IsAlternative.ShouldBeTrue();
        preview2.AppliedRatePlan.IncludesBreakfast.ShouldBeTrue();
        preview2.AdditionalAmount.ShouldBe(1_100_000m);
    }

    [Fact]
    public void EvaluateExtension_TurnoverBufferViolationOnNewCheckOutDate_ReportsConflictAndBlocksConfirm()
    {
        var (tenantId, hotelId, roomType, standardPlan, _) = CreateBaseCatalog();
        var room201 = new Room(Guid.NewGuid(), hotelId, roomType.Id, "201", 2, occupancyStatus: RoomOccupancyStatus.Occupied, tenantId: tenantId);

        var bookingA = CreateCheckedInBooking(
            tenantId, hotelId, roomType.Id, standardPlan.Id,
            new DateTime(2026, 11, 26), new DateTime(2026, 11, 28));
        var assignA = new RoomAssignment(
            Guid.NewGuid(), bookingA.Id, room201.Id, roomType.Id,
            bookingA.CheckInDate, bookingA.CheckOutDate, true, tenantId,
            plannedCheckInDateTime: new DateTime(2026, 11, 26, 14, 0, 0),
            plannedCheckOutDateTime: new DateTime(2026, 11, 28, 12, 0, 0));

        // Back-to-back booking B starting on the exact proposed NewCheckOutDate (29/11 14:00)
        var bookingB = new Booking(
            Guid.NewGuid(), hotelId, "BH-20261129-NEXTB", "Lê Văn C", "0933333333", "c@example.com",
            new DateTime(2026, 11, 29), new DateTime(2026, 11, 30), 500_000m,
            bookingStatus: BookingStatus.Confirmed, tenantId: tenantId, roomTypeId: roomType.Id);
        var assignB = new RoomAssignment(
            Guid.NewGuid(), bookingB.Id, room201.Id, roomType.Id,
            bookingB.CheckInDate, bookingB.CheckOutDate, true, tenantId,
            plannedCheckInDateTime: new DateTime(2026, 11, 29, 14, 0, 0),
            plannedCheckOutDateTime: new DateTime(2026, 11, 30, 12, 0, 0));

        // Case 1: Gap 12:00 -> 14:00 (120 min) satisfies 120-min turnover buffer -> ALLOWED
        var okResult = _service.EvaluateExtension(
            bookingA, roomType, tenantId,
            new DateTime(2026, 11, 29), null, false,
            new[] { assignA }, new[] { room201 }, new[] { room201 },
            Array.Empty<RoomClosure>(), new[] { bookingA, bookingB }, new[] { assignA, assignB },
            new[] { standardPlan }, Array.Empty<HotelRatePlan>(), Array.Empty<RoomPriceOverride>(),
            standardCheckInTime: new TimeSpan(14, 0, 0),
            standardCheckOutTime: new TimeSpan(12, 0, 0),
            turnoverBufferMinutes: 120);

        okResult.CanConfirm.ShouldBeTrue();
        okResult.PhysicalRoomBookingConflicts.ShouldBeEmpty();

        // Case 2: Gap 12:00 -> 14:00 (120 min) violates 150-min turnover buffer -> BLOCKED
        var conflictResult = _service.EvaluateExtension(
            bookingA, roomType, tenantId,
            new DateTime(2026, 11, 29), null, false,
            new[] { assignA }, new[] { room201 }, new[] { room201 },
            Array.Empty<RoomClosure>(), new[] { bookingA, bookingB }, new[] { assignA, assignB },
            new[] { standardPlan }, Array.Empty<HotelRatePlan>(), Array.Empty<RoomPriceOverride>(),
            standardCheckInTime: new TimeSpan(14, 0, 0),
            standardCheckOutTime: new TimeSpan(12, 0, 0),
            turnoverBufferMinutes: 150);

        conflictResult.CanConfirm.ShouldBeFalse();
        conflictResult.HasConflicts.ShouldBeTrue();
        conflictResult.PhysicalRoomBookingConflicts.Count.ShouldBe(1);
        conflictResult.PhysicalRoomBookingConflicts[0].ConflictingBookingCode.ShouldBe("BH-20261129-NEXTB");
    }

    [Fact]
    public void HotelTimeZoneHelper_ResolvesVietnamDateFromUtc()
    {
        // 2026-11-27 18:30 UTC is 2026-11-28 01:30 in Asia/Ho_Chi_Minh (UTC+7)
        var utc = new DateTime(2026, 11, 27, 18, 30, 0, DateTimeKind.Utc);
        HotelTimeZoneHelper.GetHotelDate(utc, "Asia/Ho_Chi_Minh").ShouldBe(new DateTime(2026, 11, 28));
        HotelTimeZoneHelper.GetHotelDate(utc, null).ShouldBe(new DateTime(2026, 11, 28));
    }
}
