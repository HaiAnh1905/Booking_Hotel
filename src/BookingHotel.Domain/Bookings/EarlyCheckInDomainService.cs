using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using BookingHotel.Hotels;
using BookingHotel.Rooms;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Bookings;

public sealed record EarlyCheckInFeeTier(
    TimeSpan FromTime,
    TimeSpan ToTime,
    EarlyCheckInFeeType FeeType,
    decimal FeeValue);

public sealed record HotelEarlyCheckInPolicy(
    bool AllowEarlyCheckIn,
    TimeSpan EarliestAllowedCheckInTime,
    TimeSpan StandardCheckInTime,
    IReadOnlyList<EarlyCheckInFeeTier> Tiers);

public sealed record CheckInTimingEvaluation(
    FrontdeskCheckInMode Mode,
    bool IsEarlyCheckIn,
    DateTime HotelNow,
    TimeSpan HotelNowTime,
    TimeSpan StandardCheckInTime,
    int EarlyCheckInMinutes,
    EarlyCheckInBlockReason BlockReason);

public sealed record EarlyCheckInFeeCalculation(
    bool CanProceed,
    EarlyCheckInBlockReason BlockReason,
    EarlyCheckInFeeTier? MatchedTier,
    decimal FirstNightUnitPrice,
    decimal FeePerRoom,
    decimal TotalFee);

public sealed record CheckInRoomCandidateEvaluation(
    bool IsEligible,
    CheckInRoomUnavailabilityReason UnavailabilityReason,
    Guid? ConflictingBookingId,
    DateTime? ConflictingPlannedCheckOutTime);

public class EarlyCheckInDomainService : DomainService
{
    public static readonly TimeSpan DefaultEarliestAllowedTime = new(6, 0, 0);
    public static readonly TimeSpan DefaultMidTierSplitTime = new(10, 0, 0);
    public const decimal DefaultEarlyTierPercent = 50m;
    public const decimal DefaultLateTierPercent = 25m;
    public const decimal MaxFixedFeePerRoom = 100_000_000m;
    public const int MaxTiersCount = 12;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static HotelEarlyCheckInPolicy BuildDefaultPolicy(TimeSpan standardCheckInTime)
    {
        var normalizedStandard = NormalizeTimeOfDay(standardCheckInTime);
        if (normalizedStandard <= DefaultEarliestAllowedTime)
        {
            return new HotelEarlyCheckInPolicy(
                AllowEarlyCheckIn: false,
                EarliestAllowedCheckInTime: TimeSpan.Zero,
                StandardCheckInTime: normalizedStandard,
                Tiers: Array.Empty<EarlyCheckInFeeTier>());
        }

        if (normalizedStandard <= DefaultMidTierSplitTime)
        {
            return new HotelEarlyCheckInPolicy(
                AllowEarlyCheckIn: true,
                EarliestAllowedCheckInTime: DefaultEarliestAllowedTime,
                StandardCheckInTime: normalizedStandard,
                Tiers: new[]
                {
                    new EarlyCheckInFeeTier(
                        DefaultEarliestAllowedTime,
                        normalizedStandard,
                        EarlyCheckInFeeType.PercentageOfFirstNight,
                        DefaultLateTierPercent)
                });
        }

        return new HotelEarlyCheckInPolicy(
            AllowEarlyCheckIn: true,
            EarliestAllowedCheckInTime: DefaultEarliestAllowedTime,
            StandardCheckInTime: normalizedStandard,
            Tiers: new[]
            {
                new EarlyCheckInFeeTier(
                    DefaultEarliestAllowedTime,
                    DefaultMidTierSplitTime,
                    EarlyCheckInFeeType.PercentageOfFirstNight,
                    DefaultEarlyTierPercent),
                new EarlyCheckInFeeTier(
                    DefaultMidTierSplitTime,
                    normalizedStandard,
                    EarlyCheckInFeeType.PercentageOfFirstNight,
                    DefaultLateTierPercent)
            });
    }

    public static string SerializeTiers(IReadOnlyList<EarlyCheckInFeeTier> tiers)
    {
        var dtoList = tiers
            .OrderBy(t => t.FromTime)
            .Select(t => new SerializedTier
            {
                FromTime = FormatHm(t.FromTime),
                ToTime = FormatHm(t.ToTime),
                FeeType = t.FeeType,
                FeeValue = t.FeeType == EarlyCheckInFeeType.Free ? 0m : t.FeeValue
            })
            .ToList();

        return JsonSerializer.Serialize(dtoList, JsonOptions);
    }

    public static IReadOnlyList<EarlyCheckInFeeTier> DeserializeTiers(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<EarlyCheckInFeeTier>();
        }

        try
        {
            var raw = JsonSerializer.Deserialize<List<SerializedTier>>(json, JsonOptions);
            if (raw == null || raw.Count == 0)
            {
                return Array.Empty<EarlyCheckInFeeTier>();
            }

            var result = new List<EarlyCheckInFeeTier>(raw.Count);
            foreach (var item in raw)
            {
                if (!TryParseTime(item.FromTime, out var from) || !TryParseTime(item.ToTime, out var to))
                {
                    continue;
                }

                result.Add(new EarlyCheckInFeeTier(
                    from,
                    to,
                    item.FeeType,
                    item.FeeType == EarlyCheckInFeeType.Free ? 0m : item.FeeValue));
            }

            return result.OrderBy(t => t.FromTime).ToList();
        }
        catch
        {
            return Array.Empty<EarlyCheckInFeeTier>();
        }
    }

    public HotelEarlyCheckInPolicy ResolveEffectivePolicy(Hotel hotel)
    {
        var standardCheckIn = NormalizeTimeOfDay(hotel.StandardCheckInTime);
        if (!hotel.AllowEarlyCheckIn)
        {
            var storedDisabledTiers = DeserializeTiers(hotel.EarlyCheckInTiersJson);
            return new HotelEarlyCheckInPolicy(
                AllowEarlyCheckIn: false,
                EarliestAllowedCheckInTime: NormalizeTimeOfDay(hotel.EarliestAllowedCheckInTime),
                StandardCheckInTime: standardCheckIn,
                Tiers: storedDisabledTiers);
        }

        var storedTiers = DeserializeTiers(hotel.EarlyCheckInTiersJson);
        if (storedTiers.Count == 0)
        {
            return BuildDefaultPolicy(standardCheckIn);
        }

        var earliest = NormalizeTimeOfDay(hotel.EarliestAllowedCheckInTime);
        if (earliest >= standardCheckIn)
        {
            return BuildDefaultPolicy(standardCheckIn);
        }

        return new HotelEarlyCheckInPolicy(
            AllowEarlyCheckIn: true,
            EarliestAllowedCheckInTime: earliest,
            StandardCheckInTime: standardCheckIn,
            Tiers: storedTiers);
    }

    public (bool AllowEarlyCheckIn, TimeSpan EarliestAllowedCheckInTime, string SerializedTiersJson, IReadOnlyList<EarlyCheckInFeeTier> NormalizedTiers)
        ValidateAndNormalizePolicy(
            bool allowEarlyCheckIn,
            TimeSpan earliestAllowedTime,
            TimeSpan standardCheckInTime,
            IReadOnlyList<EarlyCheckInFeeTier>? tiers)
    {
        var normalizedStandard = NormalizeTimeOfDay(standardCheckInTime);
        var normalizedEarliest = NormalizeTimeOfDay(earliestAllowedTime);

        if (!allowEarlyCheckIn)
        {
            var sanitized = (tiers ?? Array.Empty<EarlyCheckInFeeTier>())
                .Where(t => NormalizeTimeOfDay(t.FromTime) < NormalizeTimeOfDay(t.ToTime))
                .Select(t => new EarlyCheckInFeeTier(
                    NormalizeTimeOfDay(t.FromTime),
                    NormalizeTimeOfDay(t.ToTime),
                    t.FeeType,
                    t.FeeType == EarlyCheckInFeeType.Free ? 0m : Math.Max(0m, t.FeeValue)))
                .OrderBy(t => t.FromTime)
                .ToList();

            return (false, normalizedEarliest, SerializeTiers(sanitized), sanitized);
        }

        if (normalizedEarliest < TimeSpan.Zero || normalizedEarliest >= normalizedStandard)
        {
            throw new BusinessException("BookingHotel:EarlyCheckInEarliestTimeInvalid")
                .WithData("StandardCheckInTime", FormatHm(normalizedStandard));
        }

        if (tiers == null || tiers.Count == 0 || tiers.Count > MaxTiersCount)
        {
            throw new BusinessException("BookingHotel:EarlyCheckInTiersRequired");
        }

        var ordered = tiers
            .Select(t => new EarlyCheckInFeeTier(
                NormalizeTimeOfDay(t.FromTime),
                NormalizeTimeOfDay(t.ToTime),
                t.FeeType,
                t.FeeValue))
            .OrderBy(t => t.FromTime)
            .ThenBy(t => t.ToTime)
            .ToList();

        if (ordered[0].FromTime != normalizedEarliest || ordered[^1].ToTime != normalizedStandard)
        {
            throw new BusinessException("BookingHotel:EarlyCheckInTiersContiguityInvalid")
                .WithData("EarliestAllowedTime", FormatHm(normalizedEarliest))
                .WithData("StandardCheckInTime", FormatHm(normalizedStandard));
        }

        for (var i = 0; i < ordered.Count; i++)
        {
            var tier = ordered[i];
            if (tier.FromTime >= tier.ToTime)
            {
                throw new BusinessException("BookingHotel:EarlyCheckInTiersContiguityInvalid")
                    .WithData("EarliestAllowedTime", FormatHm(normalizedEarliest))
                    .WithData("StandardCheckInTime", FormatHm(normalizedStandard));
            }

            if (i > 0 && ordered[i - 1].ToTime != tier.FromTime)
            {
                throw new BusinessException("BookingHotel:EarlyCheckInTiersContiguityInvalid")
                    .WithData("EarliestAllowedTime", FormatHm(normalizedEarliest))
                    .WithData("StandardCheckInTime", FormatHm(normalizedStandard));
            }

            switch (tier.FeeType)
            {
                case EarlyCheckInFeeType.Free:
                    if (tier.FeeValue != 0m)
                    {
                        throw new BusinessException("BookingHotel:EarlyCheckInTierFeeInvalid");
                    }
                    break;
                case EarlyCheckInFeeType.PercentageOfFirstNight:
                    if (tier.FeeValue < 0m || tier.FeeValue > 100m)
                    {
                        throw new BusinessException("BookingHotel:EarlyCheckInTierFeeInvalid");
                    }
                    break;
                case EarlyCheckInFeeType.FixedPerRoom:
                    if (tier.FeeValue < 0m || tier.FeeValue > MaxFixedFeePerRoom)
                    {
                        throw new BusinessException("BookingHotel:EarlyCheckInTierFeeInvalid");
                    }
                    break;
                default:
                    throw new BusinessException("BookingHotel:EarlyCheckInTierFeeInvalid");
            }
        }

        return (true, normalizedEarliest, SerializeTiers(ordered), ordered);
    }

    public CheckInTimingEvaluation EvaluateCheckInTiming(Booking booking, Hotel hotel, DateTime utcOrLocalNow)
    {
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(utcOrLocalNow, hotel.TimeZoneId);
        var hotelToday = hotelNow.Date;
        var hotelNowTime = hotelNow.TimeOfDay;
        var standardCheckIn = NormalizeTimeOfDay(hotel.StandardCheckInTime);

        if (booking.BookingStatus != BookingStatus.Confirmed)
        {
            return new CheckInTimingEvaluation(
                FrontdeskCheckInMode.Standard,
                false,
                hotelNow,
                hotelNowTime,
                standardCheckIn,
                0,
                EarlyCheckInBlockReason.InvalidBookingStatus);
        }

        if (hotelToday < booking.CheckInDate.Date)
        {
            return new CheckInTimingEvaluation(
                FrontdeskCheckInMode.Standard,
                false,
                hotelNow,
                hotelNowTime,
                standardCheckIn,
                0,
                EarlyCheckInBlockReason.BeforeArrivalDate);
        }

        if (hotelToday >= booking.CheckOutDate.Date)
        {
            return new CheckInTimingEvaluation(
                FrontdeskCheckInMode.Standard,
                false,
                hotelNow,
                hotelNowTime,
                standardCheckIn,
                0,
                EarlyCheckInBlockReason.AfterCheckOutDate);
        }

        // Arriving on day 2+ of stay or at/after StandardCheckInTime on CheckInDate -> Standard Check-in
        if (hotelToday > booking.CheckInDate.Date || hotelNowTime >= standardCheckIn)
        {
            return new CheckInTimingEvaluation(
                FrontdeskCheckInMode.Standard,
                false,
                hotelNow,
                hotelNowTime,
                standardCheckIn,
                0,
                EarlyCheckInBlockReason.None);
        }

        var earlyMinutes = Math.Max(1, (int)Math.Ceiling((standardCheckIn - hotelNowTime).TotalMinutes));
        return new CheckInTimingEvaluation(
            FrontdeskCheckInMode.EarlyCheckIn,
            true,
            hotelNow,
            hotelNowTime,
            standardCheckIn,
            earlyMinutes,
            EarlyCheckInBlockReason.None);
    }

    public decimal ResolveFirstNightUnitPrice(Booking booking, RoomType? roomType)
    {
        if (!string.IsNullOrWhiteSpace(booking.PricingSnapshotJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(booking.PricingSnapshotJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (string.Equals(prop.Name, "DailyPrices", StringComparison.OrdinalIgnoreCase) &&
                            prop.Value.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in prop.Value.EnumerateArray())
                            {
                                if (item.ValueKind != JsonValueKind.Object)
                                {
                                    continue;
                                }

                                foreach (var field in item.EnumerateObject())
                                {
                                    if (string.Equals(field.Name, "Price", StringComparison.OrdinalIgnoreCase) &&
                                        field.Value.ValueKind == JsonValueKind.Number &&
                                        field.Value.TryGetDecimal(out var snapshotPrice) &&
                                        snapshotPrice > 0m)
                                    {
                                        return snapshotPrice;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Fallback safely to average nightly calculation below (EC-06)
            }
        }

        var nights = Math.Max(1, (booking.CheckOutDate.Date - booking.CheckInDate.Date).Days);
        var roomsCount = Math.Max(1, booking.RoomsCount);
        if (booking.TotalAmount > 0m)
        {
            return Math.Round(booking.TotalAmount / (nights * roomsCount), 2, MidpointRounding.AwayFromZero);
        }

        return roomType != null && roomType.BasePrice > 0m ? roomType.BasePrice : 0m;
    }

    public EarlyCheckInFeeCalculation CalculateEarlyCheckInFee(
        HotelEarlyCheckInPolicy policy,
        TimeSpan hotelNowTime,
        decimal firstNightUnitPrice,
        int roomsCount)
    {
        var normalizedRooms = Math.Max(1, roomsCount);
        var normalizedFirstNight = Math.Max(0m, firstNightUnitPrice);

        if (!policy.AllowEarlyCheckIn)
        {
            return new EarlyCheckInFeeCalculation(
                CanProceed: false,
                BlockReason: EarlyCheckInBlockReason.PolicyDisabled,
                MatchedTier: null,
                FirstNightUnitPrice: normalizedFirstNight,
                FeePerRoom: 0m,
                TotalFee: 0m);
        }

        if (hotelNowTime < policy.EarliestAllowedCheckInTime)
        {
            return new EarlyCheckInFeeCalculation(
                CanProceed: false,
                BlockReason: EarlyCheckInBlockReason.BeforeEarliestAllowedTime,
                MatchedTier: null,
                FirstNightUnitPrice: normalizedFirstNight,
                FeePerRoom: 0m,
                TotalFee: 0m);
        }

        var matched = policy.Tiers.FirstOrDefault(t => hotelNowTime >= t.FromTime && hotelNowTime < t.ToTime);
        if (matched == null)
        {
            return new EarlyCheckInFeeCalculation(
                CanProceed: false,
                BlockReason: EarlyCheckInBlockReason.NoMatchingFeeTier,
                MatchedTier: null,
                FirstNightUnitPrice: normalizedFirstNight,
                FeePerRoom: 0m,
                TotalFee: 0m);
        }

        var rawPerRoom = matched.FeeType switch
        {
            EarlyCheckInFeeType.Free => 0m,
            EarlyCheckInFeeType.PercentageOfFirstNight => normalizedFirstNight * (matched.FeeValue / 100m),
            EarlyCheckInFeeType.FixedPerRoom => matched.FeeValue,
            _ => 0m
        };

        var feePerRoom = RoundToNearestThousandVnd(rawPerRoom);
        var totalFee = feePerRoom * normalizedRooms;

        return new EarlyCheckInFeeCalculation(
            CanProceed: true,
            BlockReason: EarlyCheckInBlockReason.None,
            MatchedTier: matched,
            FirstNightUnitPrice: normalizedFirstNight,
            FeePerRoom: feePerRoom,
            TotalFee: totalFee);
    }

    public CheckInRoomCandidateEvaluation EvaluateRoomCandidateForCheckIn(
        Room room,
        Guid? requiredRoomTypeId,
        Booking booking,
        Hotel hotel,
        DateTime effectiveCheckInStart,
        DateTime plannedCheckOut,
        IEnumerable<RoomAssignment> activeAssignmentsForRoom,
        IEnumerable<RoomClosure> activeClosuresForRoom)
    {
        if (requiredRoomTypeId.HasValue && room.RoomTypeId != requiredRoomTypeId.Value)
        {
            return new CheckInRoomCandidateEvaluation(false, CheckInRoomUnavailabilityReason.RoomTypeMismatch, null, null);
        }

        if (!room.IsActive ||
            room.OperationalStatus == RoomOperationalStatus.UnderMaintenance ||
            room.OperationalStatus == RoomOperationalStatus.OutOfService ||
            room.OccupancyStatus == RoomOccupancyStatus.Blocked)
        {
            return new CheckInRoomCandidateEvaluation(false, CheckInRoomUnavailabilityReason.RoomInactiveOrClosed, null, null);
        }

        if (room.OccupancyStatus == RoomOccupancyStatus.Occupied)
        {
            return new CheckInRoomCandidateEvaluation(false, CheckInRoomUnavailabilityReason.RoomOccupied, null, null);
        }

        if (room.HousekeepingStatus == HousekeepingStatus.Dirty ||
            room.HousekeepingStatus == HousekeepingStatus.Cleaning)
        {
            return new CheckInRoomCandidateEvaluation(false, CheckInRoomUnavailabilityReason.RoomNotClean, null, null);
        }

        var hasClosureOverlap = activeClosuresForRoom.Any(c =>
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
            c.StartDate < plannedCheckOut &&
            (!c.EndDate.HasValue || c.EndDate.Value > effectiveCheckInStart));
        if (hasClosureOverlap)
        {
            return new CheckInRoomCandidateEvaluation(false, CheckInRoomUnavailabilityReason.RoomClosureOverlap, null, null);
        }

        // BR-004: Only active (not-yet-checked-out) assignments on this physical room create a same-day/stay conflict.
        // Completed bookings have IsActive == false, so once Housekeeping marks Clean/Inspected, early check-in is allowed immediately.
        var requiredBuffer = Math.Clamp(
            hotel.TurnoverBufferMinutes,
            FrontdeskStayDomainService.MinTurnoverBufferMinutes,
            FrontdeskStayDomainService.MaxTurnoverBufferMinutes);

        foreach (var other in activeAssignmentsForRoom)
        {
            if (!other.IsActive || other.BookingId == booking.Id)
            {
                continue;
            }

            var (otherStart, otherEnd) = ResolveAssignmentWindow(other, hotel);
            if (effectiveCheckInStart < otherEnd.AddMinutes(requiredBuffer) &&
                otherStart < plannedCheckOut.AddMinutes(requiredBuffer))
            {
                return new CheckInRoomCandidateEvaluation(
                    false,
                    CheckInRoomUnavailabilityReason.SameDayBookingConflict,
                    other.BookingId,
                    otherEnd);
            }
        }

        return new CheckInRoomCandidateEvaluation(true, CheckInRoomUnavailabilityReason.None, null, null);
    }

    public string ValidateWaiveReason(string? reason)
    {
        var trimmed = reason?.Trim() ?? string.Empty;
        if (trimmed.Length < 5)
        {
            throw new BusinessException("BookingHotel:EarlyCheckInWaiveReasonRequired");
        }

        return trimmed.Length > 1000 ? trimmed[..1000] : trimmed;
    }

    public static decimal RoundToNearestThousandVnd(decimal amount)
    {
        if (amount <= 0m)
        {
            return 0m;
        }

        return Math.Round(amount / 1000m, 0, MidpointRounding.AwayFromZero) * 1000m;
    }

    public static string FormatHm(TimeSpan time)
    {
        var normalized = NormalizeTimeOfDay(time);
        return $"{normalized.Hours:00}:{normalized.Minutes:00}";
    }

    public static bool TryParseTime(string? value, out TimeSpan result)
    {
        result = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (TimeSpan.TryParseExact(
                trimmed,
                new[] { @"hh\:mm", @"h\:mm", @"hh\:mm\:ss", @"h\:mm\:ss" },
                CultureInfo.InvariantCulture,
                out var parsed) &&
            parsed >= TimeSpan.Zero &&
            parsed < TimeSpan.FromDays(1))
        {
            result = new TimeSpan(parsed.Hours, parsed.Minutes, 0);
            return true;
        }

        return false;
    }

    private static TimeSpan NormalizeTimeOfDay(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        if (time >= TimeSpan.FromDays(1))
        {
            return new TimeSpan(23, 59, 0);
        }

        return new TimeSpan(time.Hours, time.Minutes, 0);
    }

    private static (DateTime Start, DateTime End) ResolveAssignmentWindow(RoomAssignment assignment, Hotel hotel)
    {
        if (assignment.PlannedCheckInDateTime.Year >= 1900 &&
            assignment.PlannedCheckOutDateTime.Year >= 1900 &&
            assignment.PlannedCheckOutDateTime > assignment.PlannedCheckInDateTime)
        {
            return (assignment.PlannedCheckInDateTime, assignment.PlannedCheckOutDateTime);
        }

        var start = assignment.FromDate.Date.Add(hotel.StandardCheckInTime);
        var end = assignment.ToDate.Date.Add(hotel.StandardCheckOutTime);
        if (end <= start)
        {
            end = assignment.ToDate.Date.AddDays(1).Add(hotel.StandardCheckOutTime);
        }

        return (start, end);
    }

    private sealed class SerializedTier
    {
        public string FromTime { get; set; } = string.Empty;
        public string ToTime { get; set; } = string.Empty;
        public EarlyCheckInFeeType FeeType { get; set; }
        public decimal FeeValue { get; set; }
    }
}
