using System;
using System.Collections.Generic;
using BookingHotel.Hotels;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Bookings;

public class EarlyCheckInDomainServiceTests
{
    private readonly EarlyCheckInDomainService _service = new();

    [Fact]
    public void BuildDefaultPolicy_Should_Create_Standard_Two_Tiers_When_StandardCheckIn_After_10AM()
    {
        var policy = EarlyCheckInDomainService.BuildDefaultPolicy(new TimeSpan(14, 0, 0));

        policy.AllowEarlyCheckIn.ShouldBeTrue();
        policy.EarliestAllowedCheckInTime.ShouldBe(new TimeSpan(6, 0, 0));
        policy.Tiers.Count.ShouldBe(2);
        policy.Tiers[0].FromTime.ShouldBe(new TimeSpan(6, 0, 0));
        policy.Tiers[0].ToTime.ShouldBe(new TimeSpan(10, 0, 0));
        policy.Tiers[0].FeeType.ShouldBe(EarlyCheckInFeeType.PercentageOfFirstNight);
        policy.Tiers[0].FeeValue.ShouldBe(50m);

        policy.Tiers[1].FromTime.ShouldBe(new TimeSpan(10, 0, 0));
        policy.Tiers[1].ToTime.ShouldBe(new TimeSpan(14, 0, 0));
        policy.Tiers[1].FeeType.ShouldBe(EarlyCheckInFeeType.PercentageOfFirstNight);
        policy.Tiers[1].FeeValue.ShouldBe(25m);
    }

    [Fact]
    public void BuildDefaultPolicy_Should_Fallback_Safely_When_StandardCheckIn_At_Or_Before_10AM_Or_6AM()
    {
        var singleTier = EarlyCheckInDomainService.BuildDefaultPolicy(new TimeSpan(9, 30, 0));
        singleTier.AllowEarlyCheckIn.ShouldBeTrue();
        singleTier.Tiers.Count.ShouldBe(1);
        singleTier.Tiers[0].FromTime.ShouldBe(new TimeSpan(6, 0, 0));
        singleTier.Tiers[0].ToTime.ShouldBe(new TimeSpan(9, 30, 0));
        singleTier.Tiers[0].FeeValue.ShouldBe(25m);

        var disabled = EarlyCheckInDomainService.BuildDefaultPolicy(new TimeSpan(6, 0, 0));
        disabled.AllowEarlyCheckIn.ShouldBeFalse();
        disabled.Tiers.ShouldBeEmpty();
    }

    [Fact]
    public void ValidateAndNormalizePolicy_Should_Accept_Contiguous_MultiTier_Policy()
    {
        var tiers = new List<EarlyCheckInFeeTier>
        {
            new(new TimeSpan(10, 0, 0), new TimeSpan(14, 0, 0), EarlyCheckInFeeType.FixedPerRoom, 200_000m),
            new(new TimeSpan(6, 0, 0), new TimeSpan(10, 0, 0), EarlyCheckInFeeType.PercentageOfFirstNight, 50m)
        };

        var result = _service.ValidateAndNormalizePolicy(
            allowEarlyCheckIn: true,
            earliestAllowedTime: new TimeSpan(6, 0, 0),
            standardCheckInTime: new TimeSpan(14, 0, 0),
            tiers: tiers);

        result.AllowEarlyCheckIn.ShouldBeTrue();
        result.NormalizedTiers.Count.ShouldBe(2);
        result.NormalizedTiers[0].FromTime.ShouldBe(new TimeSpan(6, 0, 0));
        result.NormalizedTiers[1].FromTime.ShouldBe(new TimeSpan(10, 0, 0));
        result.SerializedTiersJson.ShouldContain("06:00");
        result.SerializedTiersJson.ShouldContain("14:00");
    }

    [Fact]
    public void ValidateAndNormalizePolicy_Should_Reject_Invalid_Earliest_Gaps_Overlaps_And_Invalid_FeeValues()
    {
        // Earliest >= StandardCheckInTime
        Should.Throw<BusinessException>(() =>
            _service.ValidateAndNormalizePolicy(
                true,
                new TimeSpan(14, 0, 0),
                new TimeSpan(14, 0, 0),
                new[] { new EarlyCheckInFeeTier(new TimeSpan(14, 0, 0), new TimeSpan(15, 0, 0), EarlyCheckInFeeType.Free, 0m) }))
            .Code.ShouldBe("BookingHotel:EarlyCheckInEarliestTimeInvalid");

        // Empty tiers when enabled
        Should.Throw<BusinessException>(() =>
            _service.ValidateAndNormalizePolicy(
                true,
                new TimeSpan(6, 0, 0),
                new TimeSpan(14, 0, 0),
                Array.Empty<EarlyCheckInFeeTier>()))
            .Code.ShouldBe("BookingHotel:EarlyCheckInTiersRequired");

        // Gap between tiers (06:00-09:00 and 10:00-14:00)
        Should.Throw<BusinessException>(() =>
            _service.ValidateAndNormalizePolicy(
                true,
                new TimeSpan(6, 0, 0),
                new TimeSpan(14, 0, 0),
                new[]
                {
                    new EarlyCheckInFeeTier(new TimeSpan(6, 0, 0), new TimeSpan(9, 0, 0), EarlyCheckInFeeType.PercentageOfFirstNight, 50m),
                    new EarlyCheckInFeeTier(new TimeSpan(10, 0, 0), new TimeSpan(14, 0, 0), EarlyCheckInFeeType.PercentageOfFirstNight, 25m)
                }))
            .Code.ShouldBe("BookingHotel:EarlyCheckInTiersContiguityInvalid");

        // Overlap between tiers (06:00-11:00 and 10:00-14:00)
        Should.Throw<BusinessException>(() =>
            _service.ValidateAndNormalizePolicy(
                true,
                new TimeSpan(6, 0, 0),
                new TimeSpan(14, 0, 0),
                new[]
                {
                    new EarlyCheckInFeeTier(new TimeSpan(6, 0, 0), new TimeSpan(11, 0, 0), EarlyCheckInFeeType.PercentageOfFirstNight, 50m),
                    new EarlyCheckInFeeTier(new TimeSpan(10, 0, 0), new TimeSpan(14, 0, 0), EarlyCheckInFeeType.PercentageOfFirstNight, 25m)
                }))
            .Code.ShouldBe("BookingHotel:EarlyCheckInTiersContiguityInvalid");

        // Percentage > 100
        Should.Throw<BusinessException>(() =>
            _service.ValidateAndNormalizePolicy(
                true,
                new TimeSpan(6, 0, 0),
                new TimeSpan(14, 0, 0),
                new[] { new EarlyCheckInFeeTier(new TimeSpan(6, 0, 0), new TimeSpan(14, 0, 0), EarlyCheckInFeeType.PercentageOfFirstNight, 105m) }))
            .Code.ShouldBe("BookingHotel:EarlyCheckInTierFeeInvalid");

        // Free tier with non-zero FeeValue
        Should.Throw<BusinessException>(() =>
            _service.ValidateAndNormalizePolicy(
                true,
                new TimeSpan(6, 0, 0),
                new TimeSpan(14, 0, 0),
                new[] { new EarlyCheckInFeeTier(new TimeSpan(6, 0, 0), new TimeSpan(14, 0, 0), EarlyCheckInFeeType.Free, 100_000m) }))
            .Code.ShouldBe("BookingHotel:EarlyCheckInTierFeeInvalid");

        // Negative fixed fee
        Should.Throw<BusinessException>(() =>
            _service.ValidateAndNormalizePolicy(
                true,
                new TimeSpan(6, 0, 0),
                new TimeSpan(14, 0, 0),
                new[] { new EarlyCheckInFeeTier(new TimeSpan(6, 0, 0), new TimeSpan(14, 0, 0), EarlyCheckInFeeType.FixedPerRoom, -50_000m) }))
            .Code.ShouldBe("BookingHotel:EarlyCheckInTierFeeInvalid");
    }

    [Fact]
    public void EvaluateCheckInTiming_Should_Classify_Standard_Early_Boundary_Day2_And_Blocked_Dates()
    {
        var hotel = CreateHotel();
        var booking = CreateBooking(new DateTime(2026, 12, 1), new DateTime(2026, 12, 3));

        // 1. Before arrival date (2026-11-30 23:00 VN = 2026-11-30 16:00 UTC)
        var beforeDate = _service.EvaluateCheckInTiming(booking, hotel, new DateTime(2026, 11, 30, 16, 0, 0, DateTimeKind.Utc));
        beforeDate.BlockReason.ShouldBe(EarlyCheckInBlockReason.BeforeArrivalDate);

        // 2. Same-day early check-in at 10:30 VN (03:30 UTC) -> 210 minutes early
        var early = _service.EvaluateCheckInTiming(booking, hotel, new DateTime(2026, 12, 1, 3, 30, 0, DateTimeKind.Utc));
        early.BlockReason.ShouldBe(EarlyCheckInBlockReason.None);
        early.Mode.ShouldBe(FrontdeskCheckInMode.EarlyCheckIn);
        early.IsEarlyCheckIn.ShouldBeTrue();
        early.EarlyCheckInMinutes.ShouldBe(210);

        // 3. EC-01: Exact boundary 14:00:00 VN (07:00:00 UTC) -> Standard Check-in
        var exactBoundary = _service.EvaluateCheckInTiming(booking, hotel, new DateTime(2026, 12, 1, 7, 0, 0, DateTimeKind.Utc));
        exactBoundary.BlockReason.ShouldBe(EarlyCheckInBlockReason.None);
        exactBoundary.Mode.ShouldBe(FrontdeskCheckInMode.Standard);
        exactBoundary.IsEarlyCheckIn.ShouldBeFalse();
        exactBoundary.EarlyCheckInMinutes.ShouldBe(0);

        // 4. EC-05: Day 2 arrival at 09:00 VN (02:00 UTC on Dec 2) -> Standard Check-in
        var day2 = _service.EvaluateCheckInTiming(booking, hotel, new DateTime(2026, 12, 2, 2, 0, 0, DateTimeKind.Utc));
        day2.BlockReason.ShouldBe(EarlyCheckInBlockReason.None);
        day2.Mode.ShouldBe(FrontdeskCheckInMode.Standard);
        day2.IsEarlyCheckIn.ShouldBeFalse();

        // 5. On or after checkout date (Dec 3 09:00 VN = 02:00 UTC) -> Blocked
        var afterCheckout = _service.EvaluateCheckInTiming(booking, hotel, new DateTime(2026, 12, 3, 2, 0, 0, DateTimeKind.Utc));
        afterCheckout.BlockReason.ShouldBe(EarlyCheckInBlockReason.AfterCheckOutDate);
    }

    [Fact]
    public void ResolveFirstNightUnitPrice_Should_Use_Snapshot_Then_Average_Then_BasePrice_Without_Errors()
    {
        var roomType = new RoomType(Guid.NewGuid(), Guid.NewGuid(), "Deluxe", 850_000m, 2, 3, 30, "Desc");

        // From PricingSnapshotJson
        var snapBooking = CreateBooking(new DateTime(2026, 12, 1), new DateTime(2026, 12, 3), totalAmount: 2_500_000m);
        snapBooking.PricingSnapshotJson = """{"DailyPrices":[{"Date":"2026-12-01","Price":1200000},{"Date":"2026-12-02","Price":1300000}]}""";
        _service.ResolveFirstNightUnitPrice(snapBooking, roomType).ShouldBe(1_200_000m);

        // EC-06 Fallback 1: No snapshot -> TotalAmount / (Nights * RoomsCount)
        var legacyBooking = CreateBooking(new DateTime(2026, 12, 1), new DateTime(2026, 12, 3), totalAmount: 3_600_000m, roomsCount: 2);
        legacyBooking.PricingSnapshotJson = "{invalid-json";
        _service.ResolveFirstNightUnitPrice(legacyBooking, roomType).ShouldBe(900_000m);

        // EC-06 Fallback 2: Zero total amount -> RoomType.BasePrice
        var zeroBooking = CreateBooking(new DateTime(2026, 12, 1), new DateTime(2026, 12, 2), totalAmount: 0m);
        _service.ResolveFirstNightUnitPrice(zeroBooking, roomType).ShouldBe(850_000m);
    }

    [Fact]
    public void CalculateEarlyCheckInFee_Should_Enforce_PolicyDisabled_Cutoff_MultiRoom_And_Rounding()
    {
        var defaultPolicy = EarlyCheckInDomainService.BuildDefaultPolicy(new TimeSpan(14, 0, 0));

        // EC-02: Before EarliestAllowedCheckInTime (05:30 < 06:00) -> Hard block
        var beforeCutoff = _service.CalculateEarlyCheckInFee(defaultPolicy, new TimeSpan(5, 30, 0), 1_000_000m, 1);
        beforeCutoff.CanProceed.ShouldBeFalse();
        beforeCutoff.BlockReason.ShouldBe(EarlyCheckInBlockReason.BeforeEarliestAllowedTime);

        // EC-03: Policy disabled -> Hard block
        var disabledPolicy = defaultPolicy with { AllowEarlyCheckIn = false };
        var disabled = _service.CalculateEarlyCheckInFee(disabledPolicy, new TimeSpan(10, 30, 0), 1_000_000m, 1);
        disabled.CanProceed.ShouldBeFalse();
        disabled.BlockReason.ShouldBe(EarlyCheckInBlockReason.PolicyDisabled);

        // Tier 1 (06:00-10:00): 50% of 1,001,000 = 500,500 -> rounds AwayFromZero to 501,000 * 2 rooms = 1,002,000
        var tier1 = _service.CalculateEarlyCheckInFee(defaultPolicy, new TimeSpan(8, 15, 0), 1_001_000m, 2);
        tier1.CanProceed.ShouldBeTrue();
        tier1.FeePerRoom.ShouldBe(501_000m);
        tier1.TotalFee.ShouldBe(1_002_000m);

        // Tier 2 (10:00-14:00): 25% of 1,000,000 = 250,000 * 1 room = 250,000
        var tier2 = _service.CalculateEarlyCheckInFee(defaultPolicy, new TimeSpan(10, 0, 0), 1_000_000m, 1);
        tier2.CanProceed.ShouldBeTrue();
        tier2.FeePerRoom.ShouldBe(250_000m);
        tier2.TotalFee.ShouldBe(250_000m);

        // Fixed per room policy (200,000 * 2 = 400,000)
        var fixedPolicy = new HotelEarlyCheckInPolicy(
            true,
            new TimeSpan(6, 0, 0),
            new TimeSpan(14, 0, 0),
            new[] { new EarlyCheckInFeeTier(new TimeSpan(6, 0, 0), new TimeSpan(14, 0, 0), EarlyCheckInFeeType.FixedPerRoom, 200_000m) });
        var fixedCalc = _service.CalculateEarlyCheckInFee(fixedPolicy, new TimeSpan(10, 0, 0), 1_000_000m, 2);
        fixedCalc.CanProceed.ShouldBeTrue();
        fixedCalc.FeePerRoom.ShouldBe(200_000m);
        fixedCalc.TotalFee.ShouldBe(400_000m);
    }

    [Fact]
    public void EvaluateRoomCandidateForCheckIn_Should_Block_Conflicts_Dirty_Closures_And_Allow_Immediate_After_Completed_Clean()
    {
        var hotel = CreateHotel();
        var roomTypeId = Guid.NewGuid();
        var booking = CreateBooking(new DateTime(2026, 12, 1), new DateTime(2026, 12, 2));
        booking.RoomTypeId = roomTypeId;

        var effectiveStart = new DateTime(2026, 12, 1, 9, 5, 0);
        var plannedOut = new DateTime(2026, 12, 2, 12, 0, 0);

        // 1. BR-004 / EC-04: Previous booking already Completed (assignment IsActive = false), room Clean -> ELIGIBLE immediately!
        var cleanRoom = CreateRoom(hotel.Id, roomTypeId, "201", RoomOccupancyStatus.Vacant, HousekeepingStatus.Clean);
        var completedPrevAssign = new RoomAssignment(
            Guid.NewGuid(),
            Guid.NewGuid(),
            cleanRoom.Id,
            roomTypeId,
            new DateTime(2026, 11, 30),
            new DateTime(2026, 12, 1),
            isActive: false,
            plannedCheckInDateTime: new DateTime(2026, 11, 30, 14, 0, 0),
            plannedCheckOutDateTime: new DateTime(2026, 12, 1, 12, 0, 0));

        var eligibleEval = _service.EvaluateRoomCandidateForCheckIn(
            cleanRoom, roomTypeId, booking, hotel, effectiveStart, plannedOut,
            new[] { completedPrevAssign }, Array.Empty<RoomClosure>());
        eligibleEval.IsEligible.ShouldBeTrue();
        eligibleEval.UnavailabilityReason.ShouldBe(CheckInRoomUnavailabilityReason.None);

        // 2. Room Dirty -> Blocked (RoomNotClean)
        var dirtyRoom = CreateRoom(hotel.Id, roomTypeId, "202", RoomOccupancyStatus.Vacant, HousekeepingStatus.Dirty);
        var dirtyEval = _service.EvaluateRoomCandidateForCheckIn(
            dirtyRoom, roomTypeId, booking, hotel, effectiveStart, plannedOut,
            Array.Empty<RoomAssignment>(), Array.Empty<RoomClosure>());
        dirtyEval.IsEligible.ShouldBeFalse();
        dirtyEval.UnavailabilityReason.ShouldBe(CheckInRoomUnavailabilityReason.RoomNotClean);

        // 3. Another active (not checked out) booking ending at 12:00 today -> Blocked (SameDayBookingConflict)
        var otherBookingId = Guid.NewGuid();
        var activePrevAssign = new RoomAssignment(
            Guid.NewGuid(),
            otherBookingId,
            cleanRoom.Id,
            roomTypeId,
            new DateTime(2026, 11, 30),
            new DateTime(2026, 12, 1),
            isActive: true,
            plannedCheckInDateTime: new DateTime(2026, 11, 30, 14, 0, 0),
            plannedCheckOutDateTime: new DateTime(2026, 12, 1, 12, 0, 0));
        var conflictEval = _service.EvaluateRoomCandidateForCheckIn(
            cleanRoom, roomTypeId, booking, hotel, effectiveStart, plannedOut,
            new[] { activePrevAssign }, Array.Empty<RoomClosure>());
        conflictEval.IsEligible.ShouldBeFalse();
        conflictEval.UnavailabilityReason.ShouldBe(CheckInRoomUnavailabilityReason.SameDayBookingConflict);
        conflictEval.ConflictingBookingId.ShouldBe(otherBookingId);

        // 4. Active RoomClosure overlap -> Blocked (RoomClosureOverlap)
        var closure = new RoomClosure(
            Guid.NewGuid(),
            hotel.Id,
            cleanRoom.Id,
            RoomClosureType.Planned,
            "Periodic maintenance",
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 2))
        {
            Status = RoomClosureStatus.Active
        };
        var closureEval = _service.EvaluateRoomCandidateForCheckIn(
            cleanRoom, roomTypeId, booking, hotel, effectiveStart, plannedOut,
            Array.Empty<RoomAssignment>(), new[] { closure });
        closureEval.IsEligible.ShouldBeFalse();
        closureEval.UnavailabilityReason.ShouldBe(CheckInRoomUnavailabilityReason.RoomClosureOverlap);
    }

    [Fact]
    public void ValidateWaiveReason_Should_Require_At_Least_Five_Chars()
    {
        _service.ValidateWaiveReason("  Khách VIP thân thiết  ").ShouldBe("Khách VIP thân thiết");
        Should.Throw<BusinessException>(() => _service.ValidateWaiveReason("VIP"))
            .Code.ShouldBe("BookingHotel:EarlyCheckInWaiveReasonRequired");
    }

    private static Hotel CreateHotel()
    {
        return new Hotel(
            Guid.NewGuid(),
            "Red Sun Saigon",
            "RSS",
            "8-9 Tran Quoc Hoan",
            "Ho Chi Minh",
            "0981564321",
            "info@redsun.vn",
            4,
            50,
            "Manager",
            standardCheckInTime: new TimeSpan(14, 0, 0),
            standardCheckOutTime: new TimeSpan(12, 0, 0),
            turnoverBufferMinutes: 60);
    }

    private static Booking CreateBooking(
        DateTime checkIn,
        DateTime checkOut,
        decimal totalAmount = 1_000_000m,
        int roomsCount = 1)
    {
        return new Booking(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BH-20261201-EARLY1",
            "Anh Hai",
            "0981190805",
            "hai@example.com",
            checkIn,
            checkOut,
            totalAmount,
            bookingStatus: BookingStatus.Confirmed)
        {
            RoomsCount = roomsCount
        };
    }

    private static Room CreateRoom(
        Guid hotelId,
        Guid roomTypeId,
        string number,
        RoomOccupancyStatus occupancy,
        HousekeepingStatus housekeeping)
    {
        return new Room(Guid.NewGuid(), hotelId, roomTypeId, number, 2)
        {
            IsActive = true,
            OperationalStatus = RoomOperationalStatus.Active,
            OccupancyStatus = occupancy,
            HousekeepingStatus = housekeeping
        };
    }
}
