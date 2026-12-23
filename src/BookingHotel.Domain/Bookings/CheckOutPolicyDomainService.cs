using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using BookingHotel.Hotels;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Bookings;

public sealed record LateCheckOutFeeTier(
    TimeSpan FromTime,
    TimeSpan ToTime,
    LateCheckOutFeeType FeeType,
    decimal FeeValue);

public sealed record HotelCheckOutPolicy(
    TimeSpan StandardCheckOutTime,
    int CheckOutGraceMinutes,
    int CheckOutAlertLeadMinutes,
    bool AllowLateCheckOut,
    TimeSpan LatestAllowedCheckOutTime,
    IReadOnlyList<LateCheckOutFeeTier> LateCheckOutTiers,
    EarlyCheckOutPenaltyType EarlyCheckOutPenaltyType,
    decimal EarlyCheckOutPenaltyValue);

public sealed record CheckOutTimingEvaluation(
    FrontdeskCheckOutMode Mode,
    DateTime HotelNow,
    DateTime EffectiveDeadline,
    int GraceMinutes,
    int OverdueMinutes,
    int OverdueDays);

public sealed record EarlyCheckOutCalculation(
    DateTime OriginalCheckOutDate,
    DateTime EffectiveCheckOutDate,
    int StayedNights,
    int ReleasedNights,
    decimal StayedNightsAmount,
    decimal UnusedNightsAmount,
    decimal EarlyCheckInFee,
    decimal PenaltyAmount,
    decimal ProjectedTotalAmount,
    decimal ProjectedOutstandingAmount,
    decimal ProjectedRefundDueAmount);

public sealed record LateCheckOutFeeCalculation(
    LateCheckOutFeeTier? MatchedTier,
    decimal LastNightUnitRate,
    decimal FeePerRoom,
    decimal TotalLateCheckOutFee,
    decimal DeltaFee);

public class CheckOutPolicyDomainService : DomainService
{
    public const int DefaultGraceMinutes = 15;
    public const int MinGraceMinutes = 0;
    public const int MaxGraceMinutes = 60;

    public const int DefaultAlertLeadMinutes = 60;
    public const int MinAlertLeadMinutes = 15;
    public const int MaxAlertLeadMinutes = 180;

    public const int NoShowRiskHoursAfterStandardCheckIn = 4;

    public static readonly TimeSpan DefaultLatestAllowedTime = new(21, 0, 0);
    public static readonly TimeSpan DefaultTier1End = new(15, 0, 0);
    public static readonly TimeSpan DefaultTier2End = new(18, 0, 0);
    public const decimal DefaultTier1Percent = 30m;
    public const decimal DefaultTier2Percent = 50m;
    public const decimal DefaultTier3Percent = 100m;
    public const decimal MaxFixedFeePerRoom = 100_000_000m;
    public const int MaxTiersCount = 12;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static HotelCheckOutPolicy BuildDefaultPolicy(TimeSpan standardCheckOutTime)
    {
        var std = NormalizeTimeOfDay(standardCheckOutTime);
        if (std >= DefaultLatestAllowedTime)
        {
            return new HotelCheckOutPolicy(
                StandardCheckOutTime: std,
                CheckOutGraceMinutes: DefaultGraceMinutes,
                CheckOutAlertLeadMinutes: DefaultAlertLeadMinutes,
                AllowLateCheckOut: false,
                LatestAllowedCheckOutTime: std,
                LateCheckOutTiers: Array.Empty<LateCheckOutFeeTier>(),
                EarlyCheckOutPenaltyType: EarlyCheckOutPenaltyType.Free,
                EarlyCheckOutPenaltyValue: 0m);
        }

        var tiers = new List<LateCheckOutFeeTier>();
        if (std < DefaultTier1End)
        {
            tiers.Add(new LateCheckOutFeeTier(std, DefaultTier1End, LateCheckOutFeeType.PercentageOfLastNight, DefaultTier1Percent));
            tiers.Add(new LateCheckOutFeeTier(DefaultTier1End, DefaultTier2End, LateCheckOutFeeType.PercentageOfLastNight, DefaultTier2Percent));
            tiers.Add(new LateCheckOutFeeTier(DefaultTier2End, DefaultLatestAllowedTime, LateCheckOutFeeType.PercentageOfLastNight, DefaultTier3Percent));
        }
        else if (std < DefaultTier2End)
        {
            tiers.Add(new LateCheckOutFeeTier(std, DefaultTier2End, LateCheckOutFeeType.PercentageOfLastNight, DefaultTier2Percent));
            tiers.Add(new LateCheckOutFeeTier(DefaultTier2End, DefaultLatestAllowedTime, LateCheckOutFeeType.PercentageOfLastNight, DefaultTier3Percent));
        }
        else
        {
            tiers.Add(new LateCheckOutFeeTier(std, DefaultLatestAllowedTime, LateCheckOutFeeType.PercentageOfLastNight, DefaultTier3Percent));
        }

        return new HotelCheckOutPolicy(
            StandardCheckOutTime: std,
            CheckOutGraceMinutes: DefaultGraceMinutes,
            CheckOutAlertLeadMinutes: DefaultAlertLeadMinutes,
            AllowLateCheckOut: true,
            LatestAllowedCheckOutTime: DefaultLatestAllowedTime,
            LateCheckOutTiers: tiers,
            EarlyCheckOutPenaltyType: EarlyCheckOutPenaltyType.Free,
            EarlyCheckOutPenaltyValue: 0m);
    }

    public static HotelCheckOutPolicy ResolveHotelPolicy(Hotel hotel)
    {
        var std = NormalizeTimeOfDay(hotel.StandardCheckOutTime);
        var latest = NormalizeTimeOfDay(hotel.LatestAllowedCheckOutTime);
        var tiers = DeserializeTiers(hotel.LateCheckOutTiersJson);

        if (hotel.AllowLateCheckOut)
        {
            if (tiers.Count == 0 || latest <= std)
            {
                return BuildDefaultPolicy(std);
            }

            // Re-align legacy/backfilled or post-StandardCheckOutTime-edit tiers so they stay valid
            var ordered = tiers.OrderBy(t => t.FromTime).ToList();
            if (ordered[0].FromTime != std || ordered[^1].ToTime != latest)
            {
                var filtered = ordered.Where(t => t.ToTime > std && t.FromTime < latest).ToList();
                if (filtered.Count == 0)
                {
                    return BuildDefaultPolicy(std);
                }

                filtered[0] = filtered[0] with { FromTime = std };
                filtered[^1] = filtered[^1] with { ToTime = latest };
                tiers = filtered;
            }
        }

        return new HotelCheckOutPolicy(
            StandardCheckOutTime: std,
            CheckOutGraceMinutes: Math.Clamp(hotel.CheckOutGraceMinutes, MinGraceMinutes, MaxGraceMinutes),
            CheckOutAlertLeadMinutes: Math.Clamp(hotel.CheckOutAlertLeadMinutes, MinAlertLeadMinutes, MaxAlertLeadMinutes),
            AllowLateCheckOut: hotel.AllowLateCheckOut,
            LatestAllowedCheckOutTime: latest,
            LateCheckOutTiers: tiers,
            EarlyCheckOutPenaltyType: hotel.EarlyCheckOutPenaltyType,
            EarlyCheckOutPenaltyValue: hotel.EarlyCheckOutPenaltyType == EarlyCheckOutPenaltyType.PercentageOfUnusedNights
                ? Math.Clamp(hotel.EarlyCheckOutPenaltyValue, 0m, 100m)
                : 0m);
    }

    public void ValidatePolicy(HotelCheckOutPolicy policy)
    {
        if (policy.CheckOutGraceMinutes < MinGraceMinutes || policy.CheckOutGraceMinutes > MaxGraceMinutes)
        {
            throw new BusinessException("BookingHotel:InvalidCheckOutGraceMinutes")
                .WithData("Min", MinGraceMinutes)
                .WithData("Max", MaxGraceMinutes);
        }

        if (policy.CheckOutAlertLeadMinutes < MinAlertLeadMinutes || policy.CheckOutAlertLeadMinutes > MaxAlertLeadMinutes)
        {
            throw new BusinessException("BookingHotel:InvalidCheckOutAlertLeadMinutes")
                .WithData("Min", MinAlertLeadMinutes)
                .WithData("Max", MaxAlertLeadMinutes);
        }

        if (policy.EarlyCheckOutPenaltyType == EarlyCheckOutPenaltyType.PercentageOfUnusedNights)
        {
            if (policy.EarlyCheckOutPenaltyValue < 0m || policy.EarlyCheckOutPenaltyValue > 100m)
            {
                throw new BusinessException("BookingHotel:InvalidEarlyCheckOutPenaltyPercent");
            }
        }
        else if (policy.EarlyCheckOutPenaltyValue != 0m)
        {
            throw new BusinessException("BookingHotel:EarlyCheckOutPenaltyValueMustBeZero");
        }

        if (!policy.AllowLateCheckOut)
        {
            return;
        }

        var std = NormalizeTimeOfDay(policy.StandardCheckOutTime);
        var latest = NormalizeTimeOfDay(policy.LatestAllowedCheckOutTime);
        if (latest <= std || latest > new TimeSpan(23, 59, 0))
        {
            throw new BusinessException("BookingHotel:InvalidLatestAllowedCheckOutTime");
        }

        if (policy.LateCheckOutTiers == null || policy.LateCheckOutTiers.Count == 0 || policy.LateCheckOutTiers.Count > MaxTiersCount)
        {
            throw new BusinessException("BookingHotel:LateCheckOutTiersRequired");
        }

        var sorted = policy.LateCheckOutTiers.OrderBy(t => t.FromTime).ToList();
        if (sorted[0].FromTime != std)
        {
            throw new BusinessException("BookingHotel:LateCheckOutTiersMustStartAtStandardTime");
        }

        if (sorted[^1].ToTime != latest)
        {
            throw new BusinessException("BookingHotel:LateCheckOutTiersMustEndAtLatestAllowedTime");
        }

        for (var i = 0; i < sorted.Count; i++)
        {
            var tier = sorted[i];
            if (tier.FromTime >= tier.ToTime)
            {
                throw new BusinessException("BookingHotel:LateCheckOutTierInvalidRange");
            }

            if (i > 0 && sorted[i - 1].ToTime != tier.FromTime)
            {
                throw new BusinessException("BookingHotel:LateCheckOutTiersOverlapOrGap");
            }

            switch (tier.FeeType)
            {
                case LateCheckOutFeeType.Free:
                    if (tier.FeeValue != 0m)
                    {
                        throw new BusinessException("BookingHotel:LateCheckOutFreeTierMustBeZero");
                    }
                    break;
                case LateCheckOutFeeType.PercentageOfLastNight:
                    if (tier.FeeValue < 0m || tier.FeeValue > 100m)
                    {
                        throw new BusinessException("BookingHotel:LateCheckOutPercentOutOfRange");
                    }
                    break;
                case LateCheckOutFeeType.FixedPerRoom:
                    if (tier.FeeValue < 0m || tier.FeeValue > MaxFixedFeePerRoom)
                    {
                        throw new BusinessException("BookingHotel:LateCheckOutFixedFeeOutOfRange");
                    }
                    break;
                default:
                    throw new BusinessException("BookingHotel:InvalidLateCheckOutFeeType");
            }
        }
    }

    public CheckOutTimingEvaluation EvaluateCheckOutTiming(
        DateTime bookingCheckOutDate,
        TimeSpan? approvedLateCheckOutTime,
        HotelCheckOutPolicy policy,
        DateTime hotelNow)
    {
        var checkOutDate = bookingCheckOutDate.Date;
        var hotelToday = hotelNow.Date;
        var effectiveTime = approvedLateCheckOutTime ?? NormalizeTimeOfDay(policy.StandardCheckOutTime);
        var effectiveDeadline = checkOutDate.Add(effectiveTime);
        var graceLimit = effectiveDeadline.AddMinutes(policy.CheckOutGraceMinutes);

        if (hotelToday < checkOutDate)
        {
            return new CheckOutTimingEvaluation(
                Mode: FrontdeskCheckOutMode.EarlyCheckOut,
                HotelNow: hotelNow,
                EffectiveDeadline: effectiveDeadline,
                GraceMinutes: policy.CheckOutGraceMinutes,
                OverdueMinutes: 0,
                OverdueDays: 0);
        }

        if (hotelToday == checkOutDate && hotelNow <= graceLimit)
        {
            return new CheckOutTimingEvaluation(
                Mode: FrontdeskCheckOutMode.Standard,
                HotelNow: hotelNow,
                EffectiveDeadline: effectiveDeadline,
                GraceMinutes: policy.CheckOutGraceMinutes,
                OverdueMinutes: 0,
                OverdueDays: 0);
        }

        var overdueMinutes = (int)Math.Max(1, Math.Ceiling((hotelNow - effectiveDeadline).TotalMinutes));
        var overdueDays = Math.Max(0, (hotelToday - checkOutDate).Days);

        return new CheckOutTimingEvaluation(
            Mode: FrontdeskCheckOutMode.LateCheckOut,
            HotelNow: hotelNow,
            EffectiveDeadline: effectiveDeadline,
            GraceMinutes: policy.CheckOutGraceMinutes,
            OverdueMinutes: overdueMinutes,
            OverdueDays: overdueDays);
    }

    public EarlyCheckOutCalculation CalculateEarlyCheckOut(
        Booking booking,
        bool isNonRefundableRatePlan,
        HotelCheckOutPolicy policy,
        DateTime hotelNow,
        decimal totalPaidAmount,
        bool waivePenalty = false)
    {
        var checkInDate = booking.CheckInDate.Date;
        var originalCheckOutDate = booking.CheckOutDate.Date;
        var hotelToday = hotelNow.Date;

        var totalScheduledNights = Math.Max(1, (originalCheckOutDate - checkInDate).Days);
        var effectiveCheckOutDate = hotelToday <= checkInDate ? checkInDate.AddDays(1) : hotelToday;
        if (effectiveCheckOutDate > originalCheckOutDate)
        {
            effectiveCheckOutDate = originalCheckOutDate;
        }

        var stayedNights = Math.Max(1, (effectiveCheckOutDate - checkInDate).Days);
        var releasedNights = Math.Max(0, totalScheduledNights - stayedNights);

        var nightlyRoomTotals = ExtractNightlyRoomTotals(booking, totalScheduledNights);
        var stayedAmount = RoundToThousand(nightlyRoomTotals.Take(stayedNights).Sum());
        var unusedAmount = RoundToThousand(nightlyRoomTotals.Skip(stayedNights).Take(releasedNights).Sum());

        decimal rawPenalty;
        if (releasedNights <= 0)
        {
            rawPenalty = 0m;
        }
        else if (isNonRefundableRatePlan)
        {
            rawPenalty = unusedAmount;
        }
        else
        {
            rawPenalty = policy.EarlyCheckOutPenaltyType switch
            {
                EarlyCheckOutPenaltyType.Free => 0m,
                EarlyCheckOutPenaltyType.PercentageOfUnusedNights =>
                    RoundToThousand(unusedAmount * (policy.EarlyCheckOutPenaltyValue / 100m)),
                EarlyCheckOutPenaltyType.OneUnusedNight =>
                    RoundToThousand(nightlyRoomTotals.Skip(stayedNights).FirstOrDefault()),
                _ => 0m
            };
        }

        rawPenalty = Math.Min(rawPenalty, unusedAmount);
        var appliedPenalty = waivePenalty ? 0m : rawPenalty;

        var earlyCheckInFee = Math.Max(0m, booking.EarlyCheckInFee);
        var projectedTotal = RoundToThousand(stayedAmount + appliedPenalty + earlyCheckInFee);
        var projectedOutstanding = Math.Max(0m, projectedTotal - totalPaidAmount);
        var projectedRefundDue = Math.Max(0m, totalPaidAmount - projectedTotal);

        return new EarlyCheckOutCalculation(
            OriginalCheckOutDate: originalCheckOutDate,
            EffectiveCheckOutDate: effectiveCheckOutDate,
            StayedNights: stayedNights,
            ReleasedNights: releasedNights,
            StayedNightsAmount: stayedAmount,
            UnusedNightsAmount: unusedAmount,
            EarlyCheckInFee: earlyCheckInFee,
            PenaltyAmount: appliedPenalty,
            ProjectedTotalAmount: projectedTotal,
            ProjectedOutstandingAmount: projectedOutstanding,
            ProjectedRefundDueAmount: projectedRefundDue);
    }

    public LateCheckOutFeeCalculation CalculateLateCheckOutFee(
        Booking booking,
        HotelCheckOutPolicy policy,
        TimeSpan targetCheckOutTime,
        int overdueDays = 0,
        bool waiveFee = false)
    {
        var roomsCount = Math.Max(1, booking.RoomsCount);
        var lastNightUnitRate = ExtractLastNightUnitRate(booking);
        var std = NormalizeTimeOfDay(policy.StandardCheckOutTime);
        var normalizedTarget = NormalizeTimeOfDay(targetCheckOutTime);

        LateCheckOutFeeTier? matchedTier = null;
        decimal sameDayFeePerRoom = 0m;

        if (overdueDays > 0)
        {
            // Q3 Option A: full 100% of last night per overdue day + same-day tier if past standard + grace on current day
            var fullDaysFeePerRoom = overdueDays * lastNightUnitRate;
            var currentDayGraceLimit = std.Add(TimeSpan.FromMinutes(policy.CheckOutGraceMinutes));
            if (normalizedTarget > currentDayGraceLimit)
            {
                (matchedTier, var extraTierFee) = ResolveTierFeePerRoom(policy, normalizedTarget, lastNightUnitRate);
                sameDayFeePerRoom = fullDaysFeePerRoom + extraTierFee;
            }
            else
            {
                sameDayFeePerRoom = fullDaysFeePerRoom;
            }
        }
        else if (normalizedTarget > std)
        {
            (matchedTier, sameDayFeePerRoom) = ResolveTierFeePerRoom(policy, normalizedTarget, lastNightUnitRate);
        }

        var feePerRoom = RoundToThousand(sameDayFeePerRoom);
        var totalFee = waiveFee ? 0m : RoundToThousand(feePerRoom * roomsCount);
        var existingFee = Math.Max(0m, booking.LateCheckOutFee);
        var deltaFee = waiveFee ? 0m : Math.Max(0m, totalFee - existingFee);

        return new LateCheckOutFeeCalculation(
            MatchedTier: matchedTier,
            LastNightUnitRate: lastNightUnitRate,
            FeePerRoom: feePerRoom,
            TotalLateCheckOutFee: waiveFee ? existingFee : Math.Max(existingFee, totalFee),
            DeltaFee: deltaFee);
    }

    public bool HasSameDayConflictWithNextBooking(
        DateTime requestedLateCheckOutDateTime,
        int turnoverBufferMinutes,
        DateTime nextPlannedCheckInDateTime)
    {
        var requiredHandoverTime = requestedLateCheckOutDateTime.AddMinutes(Math.Max(0, turnoverBufferMinutes));
        return requiredHandoverTime > nextPlannedCheckInDateTime;
    }

    public bool HasConflictWithClosure(
        DateTime standardCheckOutDateTime,
        DateTime requestedLateCheckOutDateTime,
        int turnoverBufferMinutes,
        DateTime closureStartDateTime,
        DateTime closureEndDateTime)
    {
        var windowEnd = requestedLateCheckOutDateTime.AddMinutes(Math.Max(0, turnoverBufferMinutes));
        return closureStartDateTime < windowEnd && closureEndDateTime > standardCheckOutDateTime;
    }

    public decimal ExtractLastNightUnitRate(Booking booking)
    {
        var totalNights = Math.Max(1, (booking.CheckOutDate.Date - booking.CheckInDate.Date).Days);
        var roomsCount = Math.Max(1, booking.RoomsCount);
        var nightlyTotals = ExtractNightlyRoomTotals(booking, totalNights);
        if (nightlyTotals.Count > 0 && nightlyTotals[^1] > 0m)
        {
            return RoundToThousand(nightlyTotals[^1] / roomsCount);
        }

        var roomPortion = Math.Max(0m, booking.TotalAmount - booking.EarlyCheckInFee - booking.LateCheckOutFee);
        return RoundToThousand(roomPortion / (totalNights * roomsCount));
    }

    private static (LateCheckOutFeeTier? MatchedTier, decimal FeePerRoom) ResolveTierFeePerRoom(
        HotelCheckOutPolicy policy,
        TimeSpan targetTime,
        decimal lastNightUnitRate)
    {
        var sorted = policy.LateCheckOutTiers.OrderBy(t => t.FromTime).ToList();
        if (sorted.Count == 0)
        {
            // Fallback when hotel disabled Late Check-out or has no tiers: 0m on policy-disabled
            return (null, 0m);
        }

        // Match tier covering targetTime: (FromTime, ToTime] so e.g. 15:00 matches 12:00-15:00 tier
        var matched = sorted.FirstOrDefault(t => targetTime > t.FromTime && targetTime <= t.ToTime);
        if (matched == null)
        {
            // Past LatestAllowedCheckOutTime (EC-03 / Q3): apply 100% of last night
            return (sorted[^1], lastNightUnitRate);
        }

        var fee = matched.FeeType switch
        {
            LateCheckOutFeeType.Free => 0m,
            LateCheckOutFeeType.PercentageOfLastNight => lastNightUnitRate * (matched.FeeValue / 100m),
            LateCheckOutFeeType.FixedPerRoom => matched.FeeValue,
            _ => 0m
        };

        return (matched, fee);
    }

    private static List<decimal> ExtractNightlyRoomTotals(Booking booking, int totalNights)
    {
        var roomsCount = Math.Max(1, booking.RoomsCount);
        if (!string.IsNullOrWhiteSpace(booking.PricingSnapshotJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(booking.PricingSnapshotJson);
                if (doc.RootElement.TryGetProperty("dailyPrices", out var dailyArr) && dailyArr.ValueKind == JsonValueKind.Array)
                {
                    var prices = new List<decimal>();
                    foreach (var item in dailyArr.EnumerateArray())
                    {
                        decimal unitPrice = 0m;
                        if (item.TryGetProperty("price", out var p) && p.TryGetDecimal(out var decP))
                        {
                            unitPrice = decP;
                        }
                        else if (item.TryGetProperty("effectivePrice", out var ep) && ep.TryGetDecimal(out var decEp))
                        {
                            unitPrice = decEp;
                        }
                        else if (item.TryGetProperty("nightlyRate", out var nr) && nr.TryGetDecimal(out var decNr))
                        {
                            unitPrice = decNr;
                        }

                        if (unitPrice > 0m)
                        {
                            prices.Add(unitPrice * roomsCount);
                        }
                    }

                    if (prices.Count >= totalNights)
                    {
                        return prices.Take(totalNights).ToList();
                    }
                }
            }
            catch
            {
                // Fallback to average below
            }
        }

        var roomTotal = Math.Max(0m, booking.TotalAmount - booking.EarlyCheckInFee - booking.LateCheckOutFee);
        var perNightTotal = totalNights > 0 ? roomTotal / totalNights : roomTotal;
        return Enumerable.Repeat(perNightTotal, totalNights).ToList();
    }

    public static string SerializeTiers(IReadOnlyList<LateCheckOutFeeTier> tiers)
    {
        var list = tiers
            .OrderBy(t => t.FromTime)
            .Select(t => new SerializedLateTier
            {
                FromTime = FormatHm(t.FromTime),
                ToTime = FormatHm(t.ToTime),
                FeeType = t.FeeType,
                FeeValue = t.FeeType == LateCheckOutFeeType.Free ? 0m : t.FeeValue
            })
            .ToList();

        return JsonSerializer.Serialize(list, JsonOptions);
    }

    public static IReadOnlyList<LateCheckOutFeeTier> DeserializeTiers(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<LateCheckOutFeeTier>();
        }

        try
        {
            var raw = JsonSerializer.Deserialize<List<SerializedLateTier>>(json, JsonOptions);
            if (raw == null || raw.Count == 0)
            {
                return Array.Empty<LateCheckOutFeeTier>();
            }

            var result = new List<LateCheckOutFeeTier>(raw.Count);
            foreach (var item in raw)
            {
                if (TryParseTime(item.FromTime, out var from) && TryParseTime(item.ToTime, out var to))
                {
                    result.Add(new LateCheckOutFeeTier(
                        from,
                        to,
                        item.FeeType,
                        item.FeeType == LateCheckOutFeeType.Free ? 0m : item.FeeValue));
                }
            }

            return result.OrderBy(t => t.FromTime).ToList();
        }
        catch
        {
            return Array.Empty<LateCheckOutFeeTier>();
        }
    }

    public static bool TryParseTime(string? value, out TimeSpan result)
    {
        result = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var formats = new[] { @"hh\:mm", @"h\:mm", @"hh\:mm\:ss" };
        return TimeSpan.TryParseExact(value.Trim(), formats, CultureInfo.InvariantCulture, out result);
    }

    public static string FormatHm(TimeSpan time)
    {
        var normalized = NormalizeTimeOfDay(time);
        return $"{normalized.Hours:D2}:{normalized.Minutes:D2}";
    }

    public static TimeSpan NormalizeTimeOfDay(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        if (time >= TimeSpan.FromHours(24))
        {
            return new TimeSpan(23, 59, 0);
        }

        return new TimeSpan(time.Hours, time.Minutes, 0);
    }

    public static decimal RoundToThousand(decimal amount)
    {
        return Math.Round(amount / 1000m, 0, MidpointRounding.AwayFromZero) * 1000m;
    }

    private sealed class SerializedLateTier
    {
        public string FromTime { get; set; } = string.Empty;
        public string ToTime { get; set; } = string.Empty;
        public LateCheckOutFeeType FeeType { get; set; }
        public decimal FeeValue { get; set; }
    }
}
