using System;
using System.Collections.Generic;
using BookingHotel.Hotels;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Bookings;

public class CheckOutPolicyDomainServiceTests
{
    private readonly CheckOutPolicyDomainService _service = new();

    private static Booking CreateSampleBooking(
        DateTime checkIn,
        DateTime checkOut,
        decimal totalAmount,
        int roomsCount = 1,
        decimal earlyCheckInFee = 0m,
        decimal lateCheckOutFee = 0m,
        string? pricingSnapshotJson = null)
    {
        var booking = new Booking(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BK-RM020-TEST",
            "Nguyen Van A",
            "0901234567",
            "guest@example.com",
            checkIn,
            checkOut,
            totalAmount,
            bookingStatus: BookingStatus.CheckedIn)
        {
            RoomsCount = roomsCount,
            EarlyCheckInFee = earlyCheckInFee,
            LateCheckOutFee = lateCheckOutFee,
            PricingSnapshotJson = pricingSnapshotJson
        };
        return booking;
    }

    [Fact]
    public void BuildDefaultPolicy_StandardNoon_ShouldCreateThreeTiers30_50_100()
    {
        var policy = CheckOutPolicyDomainService.BuildDefaultPolicy(new TimeSpan(12, 0, 0));

        policy.AllowLateCheckOut.ShouldBeTrue();
        policy.CheckOutGraceMinutes.ShouldBe(15);
        policy.CheckOutAlertLeadMinutes.ShouldBe(60);
        policy.LatestAllowedCheckOutTime.ShouldBe(new TimeSpan(21, 0, 0));
        policy.LateCheckOutTiers.Count.ShouldBe(3);
        policy.LateCheckOutTiers[0].FeeValue.ShouldBe(30m);
        policy.LateCheckOutTiers[1].FeeValue.ShouldBe(50m);
        policy.LateCheckOutTiers[2].FeeValue.ShouldBe(100m);
        policy.EarlyCheckOutPenaltyType.ShouldBe(EarlyCheckOutPenaltyType.Free);
        Should.NotThrow(() => _service.ValidatePolicy(policy));
    }

    [Fact]
    public void ValidatePolicy_OverlappingTiers_ShouldThrow()
    {
        var invalid = new HotelCheckOutPolicy(
            new TimeSpan(12, 0, 0),
            15,
            60,
            true,
            new TimeSpan(18, 0, 0),
            new[]
            {
                new LateCheckOutFeeTier(new TimeSpan(12, 0, 0), new TimeSpan(16, 0, 0), LateCheckOutFeeType.PercentageOfLastNight, 30m),
                new LateCheckOutFeeTier(new TimeSpan(15, 0, 0), new TimeSpan(18, 0, 0), LateCheckOutFeeType.PercentageOfLastNight, 50m)
            },
            EarlyCheckOutPenaltyType.Free,
            0m);

        var ex = Should.Throw<BusinessException>(() => _service.ValidatePolicy(invalid));
        ex.Code.ShouldBe("BookingHotel:LateCheckOutTiersOverlapOrGap");
    }

    [Fact]
    public void EvaluateCheckOutTiming_GracePeriodBoundary_EC01()
    {
        var policy = CheckOutPolicyDomainService.BuildDefaultPolicy(new TimeSpan(12, 0, 0));
        var checkOutDate = new DateTime(2026, 12, 5);

        // Exactly at 12:15:00 -> Standard
        var withinGrace = _service.EvaluateCheckOutTiming(checkOutDate, null, policy, new DateTime(2026, 12, 5, 12, 15, 0));
        withinGrace.Mode.ShouldBe(FrontdeskCheckOutMode.Standard);
        withinGrace.OverdueMinutes.ShouldBe(0);

        // At 12:15:01 -> LateCheckOut
        var pastGrace = _service.EvaluateCheckOutTiming(checkOutDate, null, policy, new DateTime(2026, 12, 5, 12, 15, 1));
        pastGrace.Mode.ShouldBe(FrontdeskCheckOutMode.LateCheckOut);
        pastGrace.OverdueMinutes.ShouldBe(16);
        pastGrace.OverdueDays.ShouldBe(0);

        // Before checkout date -> EarlyCheckOut
        var early = _service.EvaluateCheckOutTiming(checkOutDate, null, policy, new DateTime(2026, 12, 3, 10, 0, 0));
        early.Mode.ShouldBe(FrontdeskCheckOutMode.EarlyCheckOut);
    }

    [Fact]
    public void CalculateEarlyCheckOut_FlexiblePaidInFull_ShouldComputeRefundDueAndPreserveEarlyCheckInFee()
    {
        var policy = CheckOutPolicyDomainService.BuildDefaultPolicy(new TimeSpan(12, 0, 0));
        // 3 nights @ 1,000,000 + EarlyCheckInFee 300,000 = 3,300,000
        var booking = CreateSampleBooking(
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 4),
            totalAmount: 3_300_000m,
            earlyCheckInFee: 300_000m);

        var calc = _service.CalculateEarlyCheckOut(
            booking,
            isNonRefundableRatePlan: false,
            policy,
            hotelNow: new DateTime(2026, 12, 2, 10, 0, 0),
            totalPaidAmount: 3_300_000m);

        calc.StayedNights.ShouldBe(1);
        calc.ReleasedNights.ShouldBe(2);
        calc.StayedNightsAmount.ShouldBe(1_000_000m);
        calc.UnusedNightsAmount.ShouldBe(2_000_000m);
        calc.PenaltyAmount.ShouldBe(0m);
        calc.EarlyCheckInFee.ShouldBe(300_000m);
        calc.ProjectedTotalAmount.ShouldBe(1_300_000m);
        calc.ProjectedRefundDueAmount.ShouldBe(2_000_000m);
        calc.ProjectedOutstandingAmount.ShouldBe(0m);
    }

    [Fact]
    public void CalculateEarlyCheckOut_NonRefundable_ShouldRetainFullUnusedAmount()
    {
        var policy = CheckOutPolicyDomainService.BuildDefaultPolicy(new TimeSpan(12, 0, 0));
        var booking = CreateSampleBooking(new DateTime(2026, 12, 1), new DateTime(2026, 12, 4), totalAmount: 3_000_000m);

        var calc = _service.CalculateEarlyCheckOut(
            booking,
            isNonRefundableRatePlan: true,
            policy,
            hotelNow: new DateTime(2026, 12, 2, 10, 0, 0),
            totalPaidAmount: 3_000_000m);

        calc.ReleasedNights.ShouldBe(2);
        calc.PenaltyAmount.ShouldBe(2_000_000m);
        calc.ProjectedTotalAmount.ShouldBe(3_000_000m);
        calc.ProjectedRefundDueAmount.ShouldBe(0m);
    }

    [Fact]
    public void CalculateEarlyCheckOut_SameDayAsCheckIn_EC02_ShouldChargeMinimumOneNight()
    {
        var policy = CheckOutPolicyDomainService.BuildDefaultPolicy(new TimeSpan(12, 0, 0));
        var booking = CreateSampleBooking(new DateTime(2026, 12, 1), new DateTime(2026, 12, 3), totalAmount: 2_000_000m);

        var calc = _service.CalculateEarlyCheckOut(
            booking,
            isNonRefundableRatePlan: false,
            policy,
            hotelNow: new DateTime(2026, 12, 1, 20, 0, 0),
            totalPaidAmount: 2_000_000m);

        calc.StayedNights.ShouldBe(1);
        calc.ReleasedNights.ShouldBe(1);
        calc.ProjectedTotalAmount.ShouldBe(1_000_000m);
        calc.ProjectedRefundDueAmount.ShouldBe(1_000_000m);
    }

    [Fact]
    public void CalculateLateCheckOutFee_DeltaOverApprovedSlot_ShouldNotDoubleCharge()
    {
        var policy = CheckOutPolicyDomainService.BuildDefaultPolicy(new TimeSpan(12, 0, 0));
        // Already approved 15:00 -> 300,000 recorded
        var booking = CreateSampleBooking(
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 2),
            totalAmount: 1_300_000m,
            lateCheckOutFee: 300_000m);

        // Actual checkout at 16:30 (tier 15:00-18:00 = 50% = 500,000) -> delta should be 200,000
        var calc = _service.CalculateLateCheckOutFee(booking, policy, new TimeSpan(16, 30, 0));

        calc.LastNightUnitRate.ShouldBe(1_000_000m);
        calc.TotalLateCheckOutFee.ShouldBe(500_000m);
        calc.DeltaFee.ShouldBe(200_000m);
    }

    [Fact]
    public void CalculateLateCheckOutFee_MultiDayOverdueAndMultiRoom_Q3()
    {
        var policy = CheckOutPolicyDomainService.BuildDefaultPolicy(new TimeSpan(12, 0, 0));
        // 2 rooms @ 1,000,000/night = 2,000,000
        var booking = CreateSampleBooking(
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 2),
            totalAmount: 2_000_000m,
            roomsCount: 2);

        // Overdue 1 full day, checking out at 14:00 (30% same day) -> (1,000,000 + 300,000) * 2 = 2,600,000
        var calc = _service.CalculateLateCheckOutFee(booking, policy, new TimeSpan(14, 0, 0), overdueDays: 1);

        calc.FeePerRoom.ShouldBe(1_300_000m);
        calc.TotalLateCheckOutFee.ShouldBe(2_600_000m);
        calc.DeltaFee.ShouldBe(2_600_000m);
    }

    [Fact]
    public void HasSameDayConflictWithNextBooking_RespectsTurnoverBuffer()
    {
        var nextCheckIn = new DateTime(2026, 12, 2, 14, 0, 0);

        // 13:00 + 60m = 14:00 <= 14:00 -> NO conflict
        _service.HasSameDayConflictWithNextBooking(new DateTime(2026, 12, 2, 13, 0, 0), 60, nextCheckIn).ShouldBeFalse();

        // 13:30 + 60m = 14:30 > 14:00 -> CONFLICT
        _service.HasSameDayConflictWithNextBooking(new DateTime(2026, 12, 2, 13, 30, 0), 60, nextCheckIn).ShouldBeTrue();
    }
}
