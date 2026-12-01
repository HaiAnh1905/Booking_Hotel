using System;
using BookingHotel.Bookings;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Bookings;

public class FrontdeskStayDomainServiceTests
{
    private readonly FrontdeskStayDomainService _service = new();

    [Theory]
    [InlineData("079201001234", "********1234")]
    [InlineData("B1234567", "****4567")]
    [InlineData("079 201 001 234", "********1234")]
    [InlineData("********1234", "********1234")]
    public void MaskIdentityNumber_Should_Mask_And_Preserve_Last_Four_Chars(string input, string expected)
    {
        var masked = _service.MaskIdentityNumber(input);
        masked.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345")]
    public void MaskIdentityNumber_Should_Throw_When_Missing_Or_Too_Short(string? input)
    {
        var ex = Should.Throw<BusinessException>(() => _service.MaskIdentityNumber(input));
        ex.Code.ShouldBe("BookingHotel:FrontdeskIdentityRequired");
    }

    [Fact]
    public void ValidateCanConfirm_Should_Allow_Only_PendingConfirmation()
    {
        var pending = CreateBooking(BookingStatus.PendingConfirmation);
        Should.NotThrow(() => _service.ValidateCanConfirm(pending));

        var confirmed = CreateBooking(BookingStatus.Confirmed);
        var ex = Should.Throw<BusinessException>(() => _service.ValidateCanConfirm(confirmed));
        ex.Code.ShouldBe("BookingHotel:FrontdeskInvalidBookingTransition");
    }

    [Fact]
    public void ValidateCanCancel_Should_Require_Valid_Status_And_Reason()
    {
        var confirmed = CreateBooking(BookingStatus.Confirmed);
        _service.ValidateCanCancel(confirmed, "  Khách đổi lịch trình  ").ShouldBe("Khách đổi lịch trình");

        var exShort = Should.Throw<BusinessException>(() => _service.ValidateCanCancel(confirmed, "Hủy"));
        exShort.Code.ShouldBe("BookingHotel:FrontdeskCancelReasonRequired");

        var checkedIn = CreateBooking(BookingStatus.CheckedIn);
        var exStatus = Should.Throw<BusinessException>(() => _service.ValidateCanCancel(checkedIn, "Lý do hủy hợp lệ"));
        exStatus.Code.ShouldBe("BookingHotel:FrontdeskInvalidBookingTransition");
    }

    [Fact]
    public void ValidateCanCheckIn_And_CheckOut_Should_Enforce_State_Machine()
    {
        var confirmed = CreateBooking(BookingStatus.Confirmed);
        Should.NotThrow(() => _service.ValidateCanCheckIn(confirmed));
        Should.Throw<BusinessException>(() => _service.ValidateCanCheckOut(confirmed))
            .Code.ShouldBe("BookingHotel:FrontdeskInvalidBookingTransition");

        var checkedIn = CreateBooking(BookingStatus.CheckedIn);
        Should.NotThrow(() => _service.ValidateCanCheckOut(checkedIn));
        Should.Throw<BusinessException>(() => _service.ValidateCanCheckIn(checkedIn))
            .Code.ShouldBe("BookingHotel:FrontdeskInvalidBookingTransition");

        // Block check-in before arrival date (e.g. arriving Dec 23 for Dec 24 booking)
        var futureBooking = new Booking(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BK-FUTURE-001",
            "Nguyễn Văn Sớm",
            "0901234567",
            "early@example.com",
            new DateTime(2026, 12, 24),
            new DateTime(2026, 12, 26),
            1_000_000m,
            bookingStatus: BookingStatus.Confirmed);

        Should.Throw<BusinessException>(() => _service.ValidateCanCheckIn(futureBooking, new DateTime(2026, 12, 23, 22, 0, 0)))
            .Code.ShouldBe("BookingHotel:FrontdeskCheckInBeforeArrivalDate");

        // Allow early check-in on the SAME arrival date (e.g. 09:00 AM on Dec 24)
        Should.NotThrow(() => _service.ValidateCanCheckIn(futureBooking, new DateTime(2026, 12, 24, 9, 0, 0)));

        // Block check-in on or after check-out date
        Should.Throw<BusinessException>(() => _service.ValidateCanCheckIn(futureBooking, new DateTime(2026, 12, 26, 10, 0, 0)))
            .Code.ShouldBe("BookingHotel:FrontdeskCheckInAfterCheckOutDate");
    }

    [Fact]
    public void ValidateRoomEligibleForAssignment_Should_Reject_Mismatch_And_Unavailable_Rooms()
    {
        var roomTypeId = Guid.NewGuid();
        var otherRoomTypeId = Guid.NewGuid();

        var readyRoom = new Room(Guid.NewGuid(), Guid.NewGuid(), roomTypeId, "101", 1);
        Should.NotThrow(() => _service.ValidateRoomEligibleForAssignment(readyRoom, roomTypeId, requireReadyHousekeeping: true));

        Should.Throw<BusinessException>(() => _service.ValidateRoomEligibleForAssignment(readyRoom, otherRoomTypeId))
            .Code.ShouldBe("BookingHotel:FrontdeskRoomTypeMismatch");

        var maintRoom = new Room(Guid.NewGuid(), Guid.NewGuid(), roomTypeId, "102", 1,
            operationalStatus: RoomOperationalStatus.UnderMaintenance);
        Should.Throw<BusinessException>(() => _service.ValidateRoomEligibleForAssignment(maintRoom, roomTypeId))
            .Code.ShouldBe("BookingHotel:FrontdeskRoomUnavailable");

        var occupiedRoom = new Room(Guid.NewGuid(), Guid.NewGuid(), roomTypeId, "103", 1,
            occupancyStatus: RoomOccupancyStatus.Occupied);
        Should.Throw<BusinessException>(() => _service.ValidateRoomEligibleForAssignment(occupiedRoom, roomTypeId))
            .Code.ShouldBe("BookingHotel:FrontdeskRoomUnavailable");
    }

    [Fact]
    public void OverlapDetection_Should_Catch_Assignment_And_Closure_Conflicts()
    {
        var bookingA = Guid.NewGuid();
        var bookingB = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var roomTypeId = Guid.NewGuid();

        var existing = new[]
        {
            new RoomAssignment(Guid.NewGuid(), bookingA, roomId, roomTypeId, new DateTime(2026, 11, 25), new DateTime(2026, 11, 27))
        };

        _service.HasOverlapWithAssignments(new DateTime(2026, 11, 26), new DateTime(2026, 11, 28), existing, bookingB).ShouldBeTrue();
        _service.HasOverlapWithAssignments(new DateTime(2026, 11, 27), new DateTime(2026, 11, 29), existing, bookingB).ShouldBeFalse();
        _service.HasOverlapWithAssignments(new DateTime(2026, 11, 26), new DateTime(2026, 11, 28), existing, bookingA).ShouldBeFalse();

        var closures = new[]
        {
            new RoomClosure(Guid.NewGuid(), Guid.NewGuid(), roomId, RoomClosureType.Planned, "Bảo trì",
                new DateTime(2026, 11, 26), new DateTime(2026, 11, 28))
        };
        _service.HasOverlapWithClosures(new DateTime(2026, 11, 25), new DateTime(2026, 11, 27), closures).ShouldBeTrue();
        _service.HasOverlapWithClosures(new DateTime(2026, 11, 28), new DateTime(2026, 11, 30), closures).ShouldBeFalse();
    }

    [Fact]
    public void ComputeRoomRackStatus_And_NormalizeGuestKey_Should_Be_Deterministic()
    {
        var readyRoom = new Room(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "201", 2);
        _service.ComputeRoomRackStatus(readyRoom).ShouldBe(FrontdeskRoomRackStatus.Ready);

        readyRoom.HousekeepingStatus = HousekeepingStatus.Dirty;
        _service.ComputeRoomRackStatus(readyRoom).ShouldBe(FrontdeskRoomRackStatus.NotReady);

        readyRoom.OccupancyStatus = RoomOccupancyStatus.Occupied;
        _service.ComputeRoomRackStatus(readyRoom).ShouldBe(FrontdeskRoomRackStatus.Occupied);

        readyRoom.OperationalStatus = RoomOperationalStatus.OutOfService;
        _service.ComputeRoomRackStatus(readyRoom).ShouldBe(FrontdeskRoomRackStatus.Unavailable);

        var guestGuid = Guid.NewGuid();
        _service.NormalizeGuestKey(guestGuid, "+84 901-234-567", Guid.NewGuid()).ShouldBe($"id:{guestGuid:N}");
        _service.NormalizeGuestKey(null, "+84 901-234-567", Guid.NewGuid()).ShouldBe("phone:84901234567");
    }

    [Fact]
    public void ValidateOutstandingCheckoutReason_RequiresAtLeast5Chars()
    {
        Should.Throw<BusinessException>(() => _service.ValidateOutstandingCheckoutReason(null))
            .Code.ShouldBe("BookingHotel:CheckoutOutstandingReasonRequired");
        Should.Throw<BusinessException>(() => _service.ValidateOutstandingCheckoutReason("   abc  "))
            .Code.ShouldBe("BookingHotel:CheckoutOutstandingReasonRequired");

        _service.ValidateOutstandingCheckoutReason("  Công ty ABC cam kết thanh toán sau 3 ngày  ")
            .ShouldBe("Công ty ABC cam kết thanh toán sau 3 ngày");
    }

    [Fact]
    public void ResolveDisplayAssignments_Should_Return_FinalCheckoutRooms_ForCompletedBooking()
    {
        var booking = CreateBooking(BookingStatus.Completed);
        var room201 = Guid.NewGuid();
        var room202 = Guid.NewGuid();
        var room301 = Guid.NewGuid();
        var roomTypeId = Guid.NewGuid();

        var a1 = CreateHistoricalAssignment(booking.Id, room201, roomTypeId,
            new DateTime(2026, 11, 26, 15, 2, 0), new DateTime(2026, 11, 26, 15, 10, 0));
        var a2 = CreateHistoricalAssignment(booking.Id, room202, roomTypeId,
            new DateTime(2026, 11, 26, 15, 10, 0), new DateTime(2026, 11, 26, 15, 16, 0));
        var a3 = CreateHistoricalAssignment(booking.Id, room301, roomTypeId,
            new DateTime(2026, 11, 26, 15, 16, 0), new DateTime(2026, 11, 26, 15, 20, 0));
        var aFinal = CreateHistoricalAssignment(booking.Id, room201, roomTypeId,
            new DateTime(2026, 11, 26, 15, 20, 0), new DateTime(2026, 11, 30, 8, 47, 1));

        var resolved = _service.ResolveDisplayAssignments(booking, new[] { a1, a2, a3, aFinal });
        resolved.Count.ShouldBe(1);
        resolved[0].RoomId.ShouldBe(room201);
        resolved[0].Id.ShouldBe(aFinal.Id);
    }

    [Fact]
    public void ResolveDisplayAssignments_Should_Handle_MultiRoomCheckout_And_NonCompletedStatuses()
    {
        var completedMulti = CreateBooking(BookingStatus.Completed);
        completedMulti.RoomsCount = 2;
        var room201 = Guid.NewGuid();
        var room202 = Guid.NewGuid();
        var roomOld = Guid.NewGuid();
        var roomTypeId = Guid.NewGuid();
        var checkoutTime = new DateTime(2026, 11, 30, 11, 0, 0);

        var oldTransfer = CreateHistoricalAssignment(completedMulti.Id, roomOld, roomTypeId,
            new DateTime(2026, 11, 28, 14, 0, 0), new DateTime(2026, 11, 28, 14, 30, 0));
        var final1 = CreateHistoricalAssignment(completedMulti.Id, room201, roomTypeId,
            new DateTime(2026, 11, 28, 14, 0, 0), checkoutTime);
        var final2 = CreateHistoricalAssignment(completedMulti.Id, room202, roomTypeId,
            new DateTime(2026, 11, 28, 14, 30, 0), checkoutTime.AddSeconds(1));

        var resolvedMulti = _service.ResolveDisplayAssignments(completedMulti, new[] { oldTransfer, final1, final2 });
        resolvedMulti.Count.ShouldBe(2);
        resolvedMulti.ShouldContain(x => x.RoomId == room201);
        resolvedMulti.ShouldContain(x => x.RoomId == room202);
        resolvedMulti.ShouldNotContain(x => x.RoomId == roomOld);

        // Cancelled & Confirmed bookings with only inactive historical assignments must remain unassigned
        var cancelled = CreateBooking(BookingStatus.Cancelled);
        _service.ResolveDisplayAssignments(cancelled, new[] { final1 }).ShouldBeEmpty();

        var confirmed = CreateBooking(BookingStatus.Confirmed);
        _service.ResolveDisplayAssignments(confirmed, new[] { oldTransfer }).ShouldBeEmpty();
    }

    [Fact]
    public void DateTimeOverlapWithBuffer_Should_Allow_ValidBackToBack_And_Block_InsufficientBufferOrDirectOverlap()
    {
        var bookingA = Guid.NewGuid();
        var bookingB = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var roomTypeId = Guid.NewGuid();

        var assignA = new RoomAssignment(
            Guid.NewGuid(),
            bookingA,
            roomId,
            roomTypeId,
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 3),
            isActive: true,
            plannedCheckInDateTime: new DateTime(2026, 12, 1, 14, 0, 0),
            plannedCheckOutDateTime: new DateTime(2026, 12, 3, 12, 0, 0));

        // 1. Standard back-to-back: 12:00 -> 14:00 = 120 min >= 60 min buffer -> VALID
        var validGap = _service.ComputeTurnoverGap(
            new DateTime(2026, 12, 3, 12, 0, 0),
            new DateTime(2026, 12, 3, 14, 0, 0),
            60);
        validGap.Status.ShouldBe(TimelineTurnoverStatus.Valid);
        validGap.GapMinutes.ShouldBe(120);
        validGap.ShortfallMinutes.ShouldBe(0);

        _service.HasDateTimeOverlapWithBuffer(
            new DateTime(2026, 12, 3, 14, 0, 0),
            new DateTime(2026, 12, 5, 12, 0, 0),
            new[] { assignA },
            bookingB,
            60).ShouldBeFalse();

        // 2. Exact boundary: 12:00 -> 13:00 = 60 min == 60 min buffer -> VALID
        _service.HasDateTimeOverlapWithBuffer(
            new DateTime(2026, 12, 3, 13, 0, 0),
            new DateTime(2026, 12, 5, 12, 0, 0),
            new[] { assignA },
            bookingB,
            60).ShouldBeFalse();

        // 3. Insufficient buffer: 12:00 -> 12:45 = 45 min < 60 min -> CONFLICT (InsufficientBuffer)
        var bufferConflict = _service.FindConflictingAssignment(
            new DateTime(2026, 12, 3, 12, 45, 0),
            new DateTime(2026, 12, 5, 12, 0, 0),
            new[] { assignA },
            bookingB,
            60);
        bufferConflict.ShouldNotBeNull();
        bufferConflict!.Status.ShouldBe(TimelineTurnoverStatus.InsufficientBuffer);
        bufferConflict.GapMinutes.ShouldBe(45);
        bufferConflict.ShortfallMinutes.ShouldBe(15);
        bufferConflict.Direction.ShouldBe("Previous");

        // 4. Buffer > standard gap (150 min > 120 min) blocks standard 12:00 -> 14:00 back-to-back
        var strictBufferConflict = _service.FindConflictingAssignment(
            new DateTime(2026, 12, 3, 14, 0, 0),
            new DateTime(2026, 12, 5, 12, 0, 0),
            new[] { assignA },
            bookingB,
            150);
        strictBufferConflict.ShouldNotBeNull();
        strictBufferConflict!.Status.ShouldBe(TimelineTurnoverStatus.InsufficientBuffer);
        strictBufferConflict.ShortfallMinutes.ShouldBe(30);

        // 5. Direct overlap: 11:00 < 12:00 -> DirectOverlap
        var directOverlap = _service.FindConflictingAssignment(
            new DateTime(2026, 12, 3, 11, 0, 0),
            new DateTime(2026, 12, 5, 12, 0, 0),
            new[] { assignA },
            bookingB,
            60);
        directOverlap.ShouldNotBeNull();
        directOverlap!.Status.ShouldBe(TimelineTurnoverStatus.DirectOverlap);
        directOverlap.Direction.ShouldBe("Overlap");

        // 6. Same booking excluded from self-conflict
        _service.HasDateTimeOverlapWithBuffer(
            new DateTime(2026, 12, 1, 14, 0, 0),
            new DateTime(2026, 12, 3, 12, 0, 0),
            new[] { assignA },
            bookingA,
            60).ShouldBeFalse();
    }

    [Fact]
    public void ResolveRoomAssignmentStatus_And_ValidateTurnoverBuffer_Should_EnforceRules()
    {
        _service.ResolveRoomAssignmentStatus(2, 0).ShouldBe(RoomAssignmentStatus.Unassigned);
        _service.ResolveRoomAssignmentStatus(2, 1).ShouldBe(RoomAssignmentStatus.PartiallyAssigned);
        _service.ResolveRoomAssignmentStatus(2, 2).ShouldBe(RoomAssignmentStatus.Assigned);
        _service.ResolveRoomAssignmentStatus(1, 1).ShouldBe(RoomAssignmentStatus.Assigned);

        // Buffer range validation (0..240)
        Should.Throw<BusinessException>(() =>
            _service.ValidateTurnoverBuffer(-1, new TimeSpan(14, 0, 0), new TimeSpan(12, 0, 0), false))
            .Code.ShouldBe("BookingHotel:TurnoverBufferOutOfRange");

        Should.Throw<BusinessException>(() =>
            _service.ValidateTurnoverBuffer(241, new TimeSpan(14, 0, 0), new TimeSpan(12, 0, 0), false))
            .Code.ShouldBe("BookingHotel:TurnoverBufferOutOfRange");

        // Standard gap = 120 min (12:00 -> 14:00)
        var ok = _service.ValidateTurnoverBuffer(90, new TimeSpan(14, 0, 0), new TimeSpan(12, 0, 0), false);
        ok.StandardGapMinutes.ShouldBe(120);
        ok.ExceedsStandardGap.ShouldBeFalse();

        // Exceeds standard gap without confirmation -> throws
        Should.Throw<BusinessException>(() =>
            _service.ValidateTurnoverBuffer(150, new TimeSpan(14, 0, 0), new TimeSpan(12, 0, 0), false))
            .Code.ShouldBe("BookingHotel:TurnoverBufferExceedsStandardGapConfirmationRequired");

        // Exceeds standard gap WITH confirmation -> succeeds
        var confirmed = _service.ValidateTurnoverBuffer(150, new TimeSpan(14, 0, 0), new TimeSpan(12, 0, 0), true);
        confirmed.StandardGapMinutes.ShouldBe(120);
        confirmed.ExceedsStandardGap.ShouldBeTrue();
    }

    private static RoomAssignment CreateHistoricalAssignment(
        Guid bookingId,
        Guid roomId,
        Guid roomTypeId,
        DateTime createdAt,
        DateTime modifiedAt)
    {
        var assignment = new RoomAssignment(
            Guid.NewGuid(),
            bookingId,
            roomId,
            roomTypeId,
            DateTime.Today,
            DateTime.Today.AddDays(2),
            isActive: false)
        {
            LastModificationTime = modifiedAt
        };
        typeof(RoomAssignment)
            .GetProperty(nameof(RoomAssignment.CreationTime))!
            .SetValue(assignment, createdAt);
        return assignment;
    }

    private static Booking CreateBooking(BookingStatus status) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BK-TEST-001",
            "Nguyễn Văn Khách",
            "0901234567",
            "guest@example.com",
            DateTime.Today,
            DateTime.Today.AddDays(2),
            1_000_000m,
            bookingStatus: status);
}
