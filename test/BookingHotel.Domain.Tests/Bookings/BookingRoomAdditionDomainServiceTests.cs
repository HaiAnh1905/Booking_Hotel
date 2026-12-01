using System;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Bookings;

public class BookingRoomAdditionDomainServiceTests
{
    private readonly BookingRoomAdditionDomainService _service = new();

    private static Booking CreateCheckedInBooking(
        Guid roomTypeId,
        Guid? ratePlanId,
        DateTime checkIn,
        DateTime checkOut,
        BookingStatus status = BookingStatus.CheckedIn)
    {
        return new Booking(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BH-20261201-ADD001",
            "Nguyễn Văn A",
            "0901234567",
            "a@example.com",
            checkIn,
            checkOut,
            2_000_000m,
            2_000_000m,
            status,
            PaymentStatus.Paid,
            RoomAssignmentStatus.Assigned,
            roomTypeId: roomTypeId)
        {
            RatePlanId = ratePlanId,
            RatePlanCode = "FLEX",
            RatePlanName = "Gói linh hoạt"
        };
    }

    [Fact]
    public void ResolveAdditionMode_Should_Merge_Only_When_SameRoomType_SameCheckInToday_SameCheckOut_SameRatePlan()
    {
        var roomTypeId = Guid.NewGuid();
        var otherRoomTypeId = Guid.NewGuid();
        var ratePlanId = Guid.NewGuid();
        var otherRatePlanId = Guid.NewGuid();
        var today = new DateTime(2026, 12, 1);
        var checkOut = new DateTime(2026, 12, 4);

        var parent = CreateCheckedInBooking(roomTypeId, ratePlanId, today, checkOut);

        // 1. Exact match on check-in day -> SameBookingMerge
        _service.ResolveAdditionMode(parent, roomTypeId, today, checkOut, ratePlanId, false, today)
            .ShouldBe(BookingRoomAdditionMode.SameBookingMerge);

        // 2. Mid-stay addition (checkIn > parent.CheckInDate) -> LinkedBooking (Clarify Q1)
        var midStayToday = new DateTime(2026, 12, 2);
        _service.ResolveAdditionMode(parent, roomTypeId, midStayToday, checkOut, ratePlanId, false, midStayToday)
            .ShouldBe(BookingRoomAdditionMode.LinkedBooking);

        // 3. Different room type -> LinkedBooking
        _service.ResolveAdditionMode(parent, otherRoomTypeId, today, checkOut, ratePlanId, false, today)
            .ShouldBe(BookingRoomAdditionMode.LinkedBooking);

        // 4. Different check-out date -> LinkedBooking
        _service.ResolveAdditionMode(parent, roomTypeId, today, checkOut.AddDays(1), ratePlanId, false, today)
            .ShouldBe(BookingRoomAdditionMode.LinkedBooking);

        // 5. Different rate plan or standard base rate -> LinkedBooking
        _service.ResolveAdditionMode(parent, roomTypeId, today, checkOut, otherRatePlanId, false, today)
            .ShouldBe(BookingRoomAdditionMode.LinkedBooking);
        _service.ResolveAdditionMode(parent, roomTypeId, today, checkOut, null, true, today)
            .ShouldBe(BookingRoomAdditionMode.LinkedBooking);
    }

    [Fact]
    public void ValidateAdditionInputs_Should_Enforce_Status_DateRange_And_RoomsCount()
    {
        var roomTypeId = Guid.NewGuid();
        var today = new DateTime(2026, 12, 1);

        var confirmed = CreateCheckedInBooking(roomTypeId, null, today, today.AddDays(2), BookingStatus.Confirmed);
        Should.Throw<BusinessException>(() => _service.ValidateAdditionInputs(confirmed, today, today.AddDays(2), 1, today))
            .Code.ShouldBe("BookingHotel:AddRoomRequiresCheckedIn");

        var checkedIn = CreateCheckedInBooking(roomTypeId, null, today, today.AddDays(3));
        _service.ValidateAdditionInputs(checkedIn, today, today.AddDays(2), 2, today).ShouldBe(2);

        Should.Throw<BusinessException>(() => _service.ValidateAdditionInputs(checkedIn, today.AddDays(-1), today.AddDays(1), 1, today))
            .Code.ShouldBe("BookingHotel:AddRoomInvalidDateRange");

        Should.Throw<BusinessException>(() => _service.ValidateAdditionInputs(checkedIn, today, today.AddDays(31), 1, today))
            .Code.ShouldBe("BookingHotel:AddRoomInvalidDateRange");

        Should.Throw<BusinessException>(() => _service.ValidateAdditionInputs(checkedIn, today, today.AddDays(2), 11, today))
            .Code.ShouldBe("BookingHotel:AddRoomInvalidRoomsCount");
    }

    [Fact]
    public void ValidatePhysicalRoomSelection_Should_Require_ExactCount_When_Immediate_And_Allow_Zero_When_Future()
    {
        var r1 = Guid.NewGuid();
        var r2 = Guid.NewGuid();

        // Immediate check-in requires exact distinct count
        _service.ValidatePhysicalRoomSelection(true, 2, new[] { r1, r2 });
        Should.Throw<BusinessException>(() => _service.ValidatePhysicalRoomSelection(true, 2, new[] { r1 }))
            .Code.ShouldBe("BookingHotel:AddRoomImmediateRoomsRequired");
        Should.Throw<BusinessException>(() => _service.ValidatePhysicalRoomSelection(true, 2, new[] { r1, r1 }))
            .Code.ShouldBe("BookingHotel:AddRoomImmediateRoomsRequired");

        // Future check-in allows 0..N
        _service.ValidatePhysicalRoomSelection(false, 2, Array.Empty<Guid>());
        _service.ValidatePhysicalRoomSelection(false, 2, new[] { r1 });
        Should.Throw<BusinessException>(() => _service.ValidatePhysicalRoomSelection(false, 1, new[] { r1, r2 }))
            .Code.ShouldBe("BookingHotel:AddRoomSelectedRoomsExceedCount");
    }

    [Fact]
    public void ValidateConfirmationGuards_And_CalculateAdditionalAmount_Should_Enforce_PriceDrift_And_RoundToThousand()
    {
        // Pure nightly sum without Early Check-in fee, rounded to 1,000 VND
        _service.CalculateAdditionalAmount(new[] { 550_400m, 550_400m }, 2)
            .ShouldBe(2_202_000m);

        _service.ValidateConfirmationGuards(true, 2_202_000m, 2_202_000m);

        Should.Throw<BusinessException>(() => _service.ValidateConfirmationGuards(false, 2_202_000m, 2_202_000m))
            .Code.ShouldBe("BookingHotel:AddRoomGuestAgreementRequired");

        Should.Throw<BusinessException>(() => _service.ValidateConfirmationGuards(true, 2_300_000m, 2_202_000m))
            .Code.ShouldBe("BookingHotel:AddRoomPriceChanged");
    }
}
