using System;
using System.Collections.Generic;
using BookingHotel.Bookings;
using BookingHotel.PublicHotels;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Bookings;

public class CustomerBookingDomainServiceTests
{
    private readonly CustomerBookingDomainService _service = new();

    [Fact]
    public void DetermineInitialBookingStatus_Should_Return_PendingConfirmation_For_PayAtHotel()
    {
        _service.DetermineInitialBookingStatus(BookingPaymentPolicy.PayAtHotel)
            .ShouldBe(BookingStatus.PendingConfirmation);
    }

    [Theory]
    [InlineData(BookingPaymentPolicy.PayOnline)]
    [InlineData(BookingPaymentPolicy.PayDeposit)]
    [InlineData(BookingPaymentPolicy.PayFullAmount)]
    public void DetermineInitialBookingStatus_Should_Return_PendingPayment_For_UpfrontPolicies(BookingPaymentPolicy policy)
    {
        _service.DetermineInitialBookingStatus(policy)
            .ShouldBe(BookingStatus.PendingPayment);
    }

    [Fact]
    public void CalculateExpectedPaymentAmount_Should_Compute_30Percent_Rounded_To_1000_For_PayDeposit()
    {
        // 1,255,000 * 0.30 = 376,500 -> rounded away from zero to nearest 1,000 = 377,000
        _service.CalculateExpectedPaymentAmount(1_255_000m, BookingPaymentPolicy.PayDeposit)
            .ShouldBe(377_000m);

        // PayAtHotel / PayOnline / PayFullAmount => full total
        _service.CalculateExpectedPaymentAmount(1_255_000m, BookingPaymentPolicy.PayAtHotel)
            .ShouldBe(1_255_000m);
        _service.CalculateExpectedPaymentAmount(1_255_000m, BookingPaymentPolicy.PayFullAmount)
            .ShouldBe(1_255_000m);
    }

    [Fact]
    public void ResolveAndValidateRoomGuests_Should_Default_Room2_To_Booker_When_SelfStaying_And_Blank()
    {
        var resolved = _service.ResolveAndValidateRoomGuests(
            roomsCount: 2,
            bookerFullName: "Nguyen Van A",
            bookerCountry: "Vietnam",
            bookerPhone: "0901234567",
            isBookingForSomeoneElse: false,
            declaredGuests: new List<RoomGuestDeclaration>
            {
                new() { RoomIndex = 1, GuestFullName = "", IsSameAsBooker = true },
                new() { RoomIndex = 2, GuestFullName = "", IsSameAsBooker = true }
            });

        resolved.Count.ShouldBe(2);
        resolved[0].RoomIndex.ShouldBe(1);
        resolved[0].GuestFullName.ShouldBe("Nguyen Van A");
        resolved[0].IsSameAsBooker.ShouldBeTrue();

        resolved[1].RoomIndex.ShouldBe(2);
        resolved[1].GuestFullName.ShouldBe("Nguyen Van A");
        resolved[1].IsSameAsBooker.ShouldBeTrue();
    }

    [Fact]
    public void ResolveAndValidateRoomGuests_Should_Require_Room1_When_BookingForSomeoneElse()
    {
        var ex = Should.Throw<BusinessException>(() =>
            _service.ResolveAndValidateRoomGuests(
                roomsCount: 2,
                bookerFullName: "Nguyen Van A",
                bookerCountry: "Vietnam",
                bookerPhone: "0901234567",
                isBookingForSomeoneElse: true,
                declaredGuests: new List<RoomGuestDeclaration>
                {
                    new() { RoomIndex = 1, GuestFullName = "   " },
                    new() { RoomIndex = 2, GuestFullName = "Tran Van C" }
                }));

        ex.Code.ShouldBe("BookingHotel:PrimaryGuestNameRequired");
    }

    [Fact]
    public void ResolveAndValidateRoomGuests_Should_Preserve_Distinct_Guests_Per_Room()
    {
        var resolved = _service.ResolveAndValidateRoomGuests(
            roomsCount: 3,
            bookerFullName: "Nguyen Van A",
            bookerCountry: "Vietnam",
            bookerPhone: "0901234567",
            isBookingForSomeoneElse: true,
            declaredGuests: new List<RoomGuestDeclaration>
            {
                new() { RoomIndex = 1, GuestFullName = "Tran Van B", GuestNationality = "Vietnam" },
                new() { RoomIndex = 2, GuestFullName = "Le Thi C", GuestNationality = "Japan" },
                new() { RoomIndex = 3, GuestFullName = "" } // defaults to primary guest Tran Van B
            });

        resolved.Count.ShouldBe(3);
        resolved[0].GuestFullName.ShouldBe("Tran Van B");
        resolved[1].GuestFullName.ShouldBe("Le Thi C");
        resolved[1].GuestNationality.ShouldBe("Japan");
        resolved[2].GuestFullName.ShouldBe("Tran Van B");
    }

    [Fact]
    public void PublicHotelDiscovery_Should_Subtract_RoomsCount_And_PendingPayment_Bookings()
    {
        var discovery = new PublicHotelDiscoveryDomainService(new RoomPricingDomainService());
        var hotelId = Guid.NewGuid();
        var roomTypeId = Guid.NewGuid();
        var roomType = new RoomType(roomTypeId, hotelId, "Deluxe", 500_000m, 2, 2, 28, "Desc");

        var rooms = new List<Room>
        {
            new(Guid.NewGuid(), hotelId, roomTypeId, "101", 1),
            new(Guid.NewGuid(), hotelId, roomTypeId, "102", 1),
            new(Guid.NewGuid(), hotelId, roomTypeId, "103", 1)
        };

        var checkIn = new DateTime(2026, 12, 10);
        var checkOut = new DateTime(2026, 12, 12);

        var activeBooking = new Booking(
            Guid.NewGuid(),
            hotelId,
            "BH-20261201-AAA111",
            "Guest A",
            "0901234567",
            "a@test.com",
            checkIn,
            checkOut,
            2_000_000m,
            0m,
            BookingStatus.PendingPayment,
            PaymentStatus.Unpaid,
            RoomAssignmentStatus.Unassigned,
            false,
            null,
            null,
            null,
            null,
            roomTypeId)
        {
            RoomsCount = 2
        };

        var window = discovery.NormalizeStayWindow(checkIn, checkOut, 2, new DateTime(2026, 12, 1), 1);
        var availability = discovery.CalculateAvailableRoomCount(
            roomType,
            window,
            rooms,
            Array.Empty<RoomClosure>(),
            new[] { activeBooking },
            Array.Empty<RoomAssignment>());

        availability.TotalActiveRoomCount.ShouldBe(3);
        availability.AvailableRoomCount.ShouldBe(1);
    }

    [Fact]
    public void CanCustomerCancel_And_ValidateCustomerCancel_Should_EnforceRules()
    {
        var hotelToday = new DateTime(2026, 11, 30);

        Booking CreateSample(BookingStatus status, DateTime checkIn) => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BH-20261130-TEST01",
            "Khách hàng A",
            "0901234567",
            "a@example.com",
            checkIn,
            checkIn.AddDays(2),
            1_000_000m,
            0m,
            status,
            PaymentStatus.Unpaid,
            RoomAssignmentStatus.Unassigned);

        var pending = CreateSample(BookingStatus.PendingConfirmation, new DateTime(2026, 11, 30));
        var confirmed = CreateSample(BookingStatus.Confirmed, new DateTime(2026, 12, 5));
        var pendingPayment = CreateSample(BookingStatus.PendingPayment, new DateTime(2026, 12, 1));
        var checkedIn = CreateSample(BookingStatus.CheckedIn, new DateTime(2026, 11, 30));
        var pastConfirmed = CreateSample(BookingStatus.Confirmed, new DateTime(2026, 11, 29));

        _service.CanCustomerCancel(pending, hotelToday).ShouldBeTrue();
        _service.CanCustomerCancel(confirmed, hotelToday).ShouldBeTrue();
        _service.CanCustomerCancel(pendingPayment, hotelToday).ShouldBeTrue();
        _service.CanCustomerCancel(checkedIn, hotelToday).ShouldBeFalse();
        _service.CanCustomerCancel(pastConfirmed, hotelToday).ShouldBeFalse();

        _service.ValidateCustomerCancel(pending, hotelToday, "  Thay đổi kế hoạch  ")
            .ShouldBe("Thay đổi kế hoạch");

        Should.Throw<BusinessException>(() => _service.ValidateCustomerCancel(checkedIn, hotelToday, "Đổi ý"))
            .Code.ShouldBe("BookingHotel:CustomerCancelNotAllowed");

        Should.Throw<BusinessException>(() => _service.ValidateCustomerCancel(pastConfirmed, hotelToday, "Đổi ý"))
            .Code.ShouldBe("BookingHotel:CustomerCancelPastCheckIn");

        Should.Throw<BusinessException>(() => _service.ValidateCustomerCancel(confirmed, hotelToday, "ab"))
            .Code.ShouldBe("BookingHotel:CustomerCancelReasonRequired");
    }

    [Fact]
    public void EvaluateCancellationRefund_Should_Handle_NonRefundable_Refundable_PastCutoff_And_Unpaid()
    {
        var booking = new Booking(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BH-20261201-REF001",
            "Khách hàng B",
            "0901234567",
            "b@example.com",
            new DateTime(2026, 12, 10),
            new DateTime(2026, 12, 12),
            1_200_000m,
            1_200_000m,
            BookingStatus.Confirmed,
            PaymentStatus.Paid,
            RoomAssignmentStatus.Unassigned);

        var stdCheckIn = new TimeSpan(14, 0, 0);

        // 1. Unpaid booking -> FreeUnpaid, 0 refund
        var unpaid = CustomerBookingDomainService.EvaluateCancellationRefund(
            booking, isRefundable: false, cancellationCutoffHours: 0, stdCheckIn,
            hotelNow: new DateTime(2026, 12, 5, 10, 0, 0), totalPaidAmount: 0m);
        unpaid.PolicyOutcome.ShouldBe(CustomerBookingDomainService.CancellationPolicyOutcomeFreeUnpaid);
        unpaid.RefundDueAmount.ShouldBe(0m);

        // 2. Non-Refundable paid booking -> NonRefundable, 0 refund
        var nonRef = CustomerBookingDomainService.EvaluateCancellationRefund(
            booking, isRefundable: false, cancellationCutoffHours: 0, stdCheckIn,
            hotelNow: new DateTime(2026, 12, 5, 10, 0, 0), totalPaidAmount: 1_200_000m);
        nonRef.PolicyOutcome.ShouldBe(CustomerBookingDomainService.CancellationPolicyOutcomeNonRefundable);
        nonRef.RefundDueAmount.ShouldBe(0m);

        // 3. Refundable within 24h cutoff (deadline = 2026-12-09 14:00) -> Refundable, full paid refund
        var withinCutoff = CustomerBookingDomainService.EvaluateCancellationRefund(
            booking, isRefundable: true, cancellationCutoffHours: 24, stdCheckIn,
            hotelNow: new DateTime(2026, 12, 9, 13, 0, 0), totalPaidAmount: 1_200_000m);
        withinCutoff.PolicyOutcome.ShouldBe(CustomerBookingDomainService.CancellationPolicyOutcomeRefundable);
        withinCutoff.RefundDueAmount.ShouldBe(1_200_000m);

        // 4. Refundable past 24h cutoff -> PastCutoff, 0 refund
        var pastCutoff = CustomerBookingDomainService.EvaluateCancellationRefund(
            booking, isRefundable: true, cancellationCutoffHours: 24, stdCheckIn,
            hotelNow: new DateTime(2026, 12, 9, 15, 0, 0), totalPaidAmount: 1_200_000m);
        pastCutoff.PolicyOutcome.ShouldBe(CustomerBookingDomainService.CancellationPolicyOutcomePastCutoff);
        pastCutoff.RefundDueAmount.ShouldBe(0m);
    }
}
