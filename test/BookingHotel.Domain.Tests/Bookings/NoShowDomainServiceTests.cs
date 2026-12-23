using System;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using Shouldly;
using Xunit;

namespace BookingHotel.Domain.Tests.Bookings;

public class NoShowDomainServiceTests
{
    private readonly NoShowDomainService _service = new();

    private static Hotel CreateHotel(
        bool autoEnabled = true,
        TimeSpan? cutoffTime = null,
        bool nextDay = false)
    {
        var hotel = new Hotel(
            Guid.NewGuid(),
            "Test Hotel",
            "TH01",
            "123 Street",
            "HCMC",
            "0901234567",
            "test@hotel.com",
            4,
            20,
            "Manager");
        hotel.AutoNoShowEnabled = autoEnabled;
        hotel.NoShowCutoffTime = cutoffTime ?? new TimeSpan(23, 59, 0);
        hotel.NoShowCutoffNextDay = nextDay;
        return hotel;
    }

    private static Booking CreateBooking(
        DateTime checkIn,
        DateTime checkOut,
        decimal totalAmount = 3_000_000m,
        BookingStatus status = BookingStatus.Confirmed,
        string? pricingSnapshotJson = null)
    {
        return new Booking(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BH-TEST-001",
            "Guest A",
            "0901234567",
            "guest@example.com",
            checkIn,
            checkOut,
            totalAmount,
            0m)
        {
            BookingStatus = status,
            RoomsCount = 1,
            PricingSnapshotJson = pricingSnapshotJson
        };
    }

    [Fact]
    public void Should_Evaluate_SameDay_And_NextDay_Cutoffs_Correctly()
    {
        var checkIn = new DateTime(2026, 12, 9);
        var checkOut = new DateTime(2026, 12, 12);
        var booking = CreateBooking(checkIn, checkOut);

        var sameDayHotel = CreateHotel(true, new TimeSpan(23, 59, 0), nextDay: false);
        _service.IsPastAutoNoShowCutoff(booking, sameDayHotel, new DateTime(2026, 12, 9, 23, 30, 0)).ShouldBeFalse();
        _service.IsPastAutoNoShowCutoff(booking, sameDayHotel, new DateTime(2026, 12, 10, 0, 1, 0)).ShouldBeTrue();

        var nextDayHotel = CreateHotel(true, new TimeSpan(6, 0, 0), nextDay: true);
        _service.IsPastAutoNoShowCutoff(booking, nextDayHotel, new DateTime(2026, 12, 10, 5, 59, 0)).ShouldBeFalse();
        _service.IsPastAutoNoShowCutoff(booking, nextDayHotel, new DateTime(2026, 12, 10, 6, 0, 0)).ShouldBeTrue();
    }

    [Fact]
    public void Should_Respect_LateArrivalHold_Over_Default_Cutoff()
    {
        var hotel = CreateHotel(true, new TimeSpan(22, 0, 0), nextDay: false);
        var booking = CreateBooking(new DateTime(2026, 12, 9), new DateTime(2026, 12, 12));
        booking.IsLateArrivalGuaranteed = true;
        booking.LateArrivalHoldUntil = new DateTime(2026, 12, 10, 2, 0, 0);

        _service.IsPastAutoNoShowCutoff(booking, hotel, new DateTime(2026, 12, 9, 23, 0, 0)).ShouldBeFalse();
        _service.IsPastAutoNoShowCutoff(booking, hotel, new DateTime(2026, 12, 10, 1, 59, 0)).ShouldBeFalse();
        _service.IsPastAutoNoShowCutoff(booking, hotel, new DateTime(2026, 12, 10, 2, 0, 0)).ShouldBeTrue();
    }

    [Fact]
    public void Should_Allow_Manual_NoShow_After_StandardCheckInTime_With_BeforeCutoff_Warning()
    {
        var hotel = CreateHotel(true, new TimeSpan(23, 59, 0), nextDay: false);
        var booking = CreateBooking(new DateTime(2026, 12, 9), new DateTime(2026, 12, 12));

        // Before StandardCheckInTime (14:00) -> blocked
        var early = _service.EvaluateManualNoShowEligibility(booking, hotel, new DateTime(2026, 12, 9, 13, 0, 0));
        early.CanMarkNoShow.ShouldBeFalse();
        early.BlockReasonCode.ShouldBe("BookingHotel:CannotMarkNoShowBeforeCheckInTime");

        // Between 14:00 and 23:59 -> allowed with warning
        var beforeCutoff = _service.EvaluateManualNoShowEligibility(booking, hotel, new DateTime(2026, 12, 9, 18, 0, 0));
        beforeCutoff.CanMarkNoShow.ShouldBeTrue();
        beforeCutoff.IsBeforeCutoff.ShouldBeTrue();

        // Already CheckedIn -> blocked
        booking.BookingStatus = BookingStatus.CheckedIn;
        var checkedIn = _service.EvaluateManualNoShowEligibility(booking, hotel, new DateTime(2026, 12, 10, 10, 0, 0));
        checkedIn.CanMarkNoShow.ShouldBeFalse();
    }

    [Fact]
    public void Should_Calculate_Penalty_By_RatePlan_Snapshot_Refundable_Vs_NonRefundable()
    {
        var refundableJson = """{"isRefundable":true,"ratePlanName":"Flexible","dailyPrices":[{"finalPrice":950000},{"finalPrice":1050000},{"finalPrice":1000000}]}""";
        var refBooking = CreateBooking(new DateTime(2026, 12, 9), new DateTime(2026, 12, 12), 3_000_000m, BookingStatus.Confirmed, refundableJson);

        var refEval = _service.CalculateNoShowPenalty(refBooking, totalPaidAmount: 3_000_000m);
        refEval.IsRefundable.ShouldBeTrue();
        refEval.PenaltyAmount.ShouldBe(950_000m);
        refEval.RefundDueAmount.ShouldBe(2_050_000m);

        var nonRefJson = """{"isRefundable":false,"ratePlanName":"Non-Refundable","dailyPrices":[{"finalPrice":900000}]}""";
        var nonRefBooking = CreateBooking(new DateTime(2026, 12, 9), new DateTime(2026, 12, 12), 2_700_000m, BookingStatus.Confirmed, nonRefJson);

        var nonRefEval = _service.CalculateNoShowPenalty(nonRefBooking, totalPaidAmount: 2_700_000m);
        nonRefEval.IsRefundable.ShouldBeFalse();
        nonRefEval.PenaltyAmount.ShouldBe(2_700_000m);
        nonRefEval.RefundDueAmount.ShouldBe(0m);
    }

    [Fact]
    public void Should_Evaluate_Reinstate_Eligibility_For_NextDay_Arrival()
    {
        var booking = CreateBooking(new DateTime(2026, 12, 9), new DateTime(2026, 12, 12), status: BookingStatus.NoShow);

        // Arrives 10/12 -> remaining stay 10/12 -> 12/12
        var ok = _service.EvaluateReinstateDateEligibility(booking, new DateTime(2026, 12, 10));
        ok.CanReinstate.ShouldBeTrue();
        ok.RemainingFromDate.ShouldBe(new DateTime(2026, 12, 10));
        ok.RemainingToDate.ShouldBe(new DateTime(2026, 12, 12));

        // Arrives 12/12 (on/after checkout date) -> blocked
        var expired = _service.EvaluateReinstateDateEligibility(booking, new DateTime(2026, 12, 12));
        expired.CanReinstate.ShouldBeFalse();
        expired.BlockReasonCode.ShouldBe("BookingHotel:CannotReinstateAfterCheckOutDate");
    }
}
