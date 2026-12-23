using System;
using System.Collections.Generic;
using System.Text.Json;
using BookingHotel.Hotels;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Bookings;

public class NoShowPenaltyEvaluation
{
    public bool IsRefundable { get; set; }
    public string RatePlanName { get; set; } = string.Empty;
    public decimal FirstNightPrice { get; set; }
    public decimal PenaltyAmount { get; set; }
    public decimal RefundDueAmount { get; set; }
}

public class ManualNoShowEligibilityResult
{
    public bool CanMarkNoShow { get; set; }
    public string? BlockReasonCode { get; set; }
    public bool IsBeforeCutoff { get; set; }
    public DateTime EffectiveCutoffLocal { get; set; }
}

public class ReinstateDateEligibilityResult
{
    public bool CanReinstate { get; set; }
    public string? BlockReasonCode { get; set; }
    public DateTime RemainingFromDate { get; set; }
    public DateTime RemainingToDate { get; set; }
}

/// <summary>
/// Pure domain service governing No-Show cut-off evaluation, Rate Plan snapshot penalty calculation,
/// manual Receptionist eligibility, and controlled No-Show reinstatement guards.
/// </summary>
public class NoShowDomainService : DomainService
{
    public static DateTime CalculateHotelCutoffLocal(
        DateTime checkInDate,
        TimeSpan noShowCutoffTime,
        bool noShowCutoffNextDay)
    {
        var baseDate = checkInDate.Date;
        if (noShowCutoffNextDay)
        {
            baseDate = baseDate.AddDays(1);
        }

        return baseDate.Add(noShowCutoffTime);
    }

    public static DateTime CalculateEffectiveCutoffLocal(
        DateTime checkInDate,
        TimeSpan noShowCutoffTime,
        bool noShowCutoffNextDay,
        bool isLateArrivalGuaranteed,
        DateTime? lateArrivalHoldUntil)
    {
        var hotelCutoff = CalculateHotelCutoffLocal(checkInDate, noShowCutoffTime, noShowCutoffNextDay);
        if (isLateArrivalGuaranteed && lateArrivalHoldUntil.HasValue && lateArrivalHoldUntil.Value > hotelCutoff)
        {
            return lateArrivalHoldUntil.Value;
        }

        return hotelCutoff;
    }

    public bool IsPastAutoNoShowCutoff(Booking booking, Hotel hotel, DateTime hotelNowLocal)
    {
        if (!hotel.AutoNoShowEnabled)
        {
            return false;
        }

        if (booking.BookingStatus != BookingStatus.Confirmed || booking.ActualCheckInTime.HasValue)
        {
            return false;
        }

        var effectiveCutoff = CalculateEffectiveCutoffLocal(
            booking.CheckInDate,
            hotel.NoShowCutoffTime,
            hotel.NoShowCutoffNextDay,
            booking.IsLateArrivalGuaranteed,
            booking.LateArrivalHoldUntil);

        return hotelNowLocal >= effectiveCutoff;
    }

    public ManualNoShowEligibilityResult EvaluateManualNoShowEligibility(
        Booking booking,
        Hotel hotel,
        DateTime hotelNowLocal)
    {
        var effectiveCutoff = CalculateEffectiveCutoffLocal(
            booking.CheckInDate,
            hotel.NoShowCutoffTime,
            hotel.NoShowCutoffNextDay,
            booking.IsLateArrivalGuaranteed,
            booking.LateArrivalHoldUntil);

        if (booking.BookingStatus != BookingStatus.Confirmed || booking.ActualCheckInTime.HasValue)
        {
            return new ManualNoShowEligibilityResult
            {
                CanMarkNoShow = false,
                BlockReasonCode = "BookingHotel:CanOnlyMarkNoShowForConfirmedBooking",
                IsBeforeCutoff = hotelNowLocal < effectiveCutoff,
                EffectiveCutoffLocal = effectiveCutoff
            };
        }

        var earliestManualTime = booking.CheckInDate.Date.Add(hotel.StandardCheckInTime);
        if (hotelNowLocal < earliestManualTime)
        {
            return new ManualNoShowEligibilityResult
            {
                CanMarkNoShow = false,
                BlockReasonCode = "BookingHotel:CannotMarkNoShowBeforeCheckInTime",
                IsBeforeCutoff = true,
                EffectiveCutoffLocal = effectiveCutoff
            };
        }

        return new ManualNoShowEligibilityResult
        {
            CanMarkNoShow = true,
            IsBeforeCutoff = hotelNowLocal < effectiveCutoff,
            EffectiveCutoffLocal = effectiveCutoff
        };
    }

    public NoShowPenaltyEvaluation CalculateNoShowPenalty(
        Booking booking,
        decimal totalPaidAmount)
    {
        var nights = Math.Max(1, (booking.CheckOutDate.Date - booking.CheckInDate.Date).Days);
        var isRefundable = true;
        var ratePlanName = booking.RatePlanName ?? string.Empty;
        decimal firstNightPrice = Math.Round(booking.TotalAmount / nights, 0, MidpointRounding.AwayFromZero);

        if (!string.IsNullOrWhiteSpace(booking.PricingSnapshotJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(booking.PricingSnapshotJson);
                var root = doc.RootElement;

                if (TryGetPropertyCaseInsensitive(root, "isRefundable", out var refProp) &&
                    (refProp.ValueKind == JsonValueKind.True || refProp.ValueKind == JsonValueKind.False))
                {
                    isRefundable = refProp.GetBoolean();
                }

                if (TryGetPropertyCaseInsensitive(root, "ratePlanName", out var rpProp) &&
                    rpProp.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(rpProp.GetString()))
                {
                    ratePlanName = rpProp.GetString()!;
                }

                if (TryGetPropertyCaseInsensitive(root, "dailyPrices", out var dpProp) &&
                    dpProp.ValueKind == JsonValueKind.Array &&
                    dpProp.GetArrayLength() > 0)
                {
                    var firstDay = dpProp[0];
                    decimal nightUnit = 0m;
                    if (TryGetPropertyCaseInsensitive(firstDay, "finalPrice", out var fpProp) && fpProp.TryGetDecimal(out var fp))
                    {
                        nightUnit = fp;
                    }
                    else if (TryGetPropertyCaseInsensitive(firstDay, "price", out var pProp) && pProp.TryGetDecimal(out var p))
                    {
                        nightUnit = p;
                    }

                    if (nightUnit > 0m)
                    {
                        firstNightPrice = Math.Min(booking.TotalAmount, nightUnit * Math.Max(1, booking.RoomsCount));
                    }
                }
            }
            catch
            {
                // Fallback safely to average per-night calculation
            }
        }

        decimal penalty = isRefundable
            ? Math.Min(booking.TotalAmount, Math.Max(0m, firstNightPrice))
            : Math.Max(0m, booking.TotalAmount);

        var paid = Math.Max(0m, totalPaidAmount);
        var refundDue = Math.Max(0m, paid - penalty);

        return new NoShowPenaltyEvaluation
        {
            IsRefundable = isRefundable,
            RatePlanName = ratePlanName,
            FirstNightPrice = firstNightPrice,
            PenaltyAmount = penalty,
            RefundDueAmount = refundDue
        };
    }

    public ReinstateDateEligibilityResult EvaluateReinstateDateEligibility(
        Booking booking,
        DateTime hotelToday)
    {
        if (booking.BookingStatus != BookingStatus.NoShow)
        {
            return new ReinstateDateEligibilityResult
            {
                CanReinstate = false,
                BlockReasonCode = "BookingHotel:CannotReinstateNonNoShowBooking"
            };
        }

        var today = hotelToday.Date;
        var checkOutDate = booking.CheckOutDate.Date;
        if (today >= checkOutDate)
        {
            return new ReinstateDateEligibilityResult
            {
                CanReinstate = false,
                BlockReasonCode = "BookingHotel:CannotReinstateAfterCheckOutDate",
                RemainingFromDate = today,
                RemainingToDate = checkOutDate
            };
        }

        var fromDate = today > booking.CheckInDate.Date ? today : booking.CheckInDate.Date;
        return new ReinstateDateEligibilityResult
        {
            CanReinstate = true,
            RemainingFromDate = fromDate,
            RemainingToDate = checkOutDate
        };
    }

    private static bool TryGetPropertyCaseInsensitive(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }
}
