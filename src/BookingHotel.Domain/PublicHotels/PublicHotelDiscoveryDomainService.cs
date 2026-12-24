using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BookingHotel.Bookings;
using BookingHotel.Rooms;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.PublicHotels;

public sealed class NormalizedStayWindow
{
    public DateTime CheckInDate { get; init; }
    public DateTime CheckOutDate { get; init; }
    public int Nights { get; init; }
    public int Guests { get; init; }
    public int Rooms { get; init; } = 1;
    public int MinRequiredOccupancyPerRoom => (int)Math.Ceiling((double)Guests / Math.Max(1, Rooms));
}

public sealed class PublicRoomTypeAvailabilityResult
{
    public Guid RoomTypeId { get; init; }
    public int TotalActiveRoomCount { get; init; }
    public int AvailableRoomCount { get; init; }
    public bool IsCapacitySufficient { get; init; }
    public bool HasEnoughRooms { get; init; } = true;
}

public sealed class PublicDailyPriceResult
{
    public DateTime Date { get; init; }
    public decimal Price { get; init; }
}

public sealed class PublicRatePlanQuoteResult
{
    public Guid? RatePlanId { get; init; }
    public string RatePlanName { get; init; } = string.Empty;
    public string RatePlanCode { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool IsStandardBaseRate { get; init; }
    public bool IsRefundable { get; init; }
    public bool IncludesBreakfast { get; init; }
    public int BreakfastGuestCount { get; init; }
    public int CancellationCutoffHours { get; init; }
    public PublicRatePaymentPolicy PaymentPolicy { get; init; } = PublicRatePaymentPolicy.PayAtHotel;
    public decimal AverageNightlyPrice { get; init; }
    public decimal MinNightlyPrice { get; init; }
    public decimal MaxNightlyPrice { get; init; }
    public bool HasVaryingNightlyPrices { get; init; }
    public List<PublicDailyPriceResult> DailyPrices { get; init; } = new();
    public decimal PerRoomStayPrice { get; init; }
    public decimal TotalStayPrice { get; init; }
    public bool IsTaxAndFeeIncluded { get; init; } = true;
    public decimal TaxAndFeeAmount { get; init; }
    public decimal TotalPayableAmount { get; init; }
    public int Nights { get; init; }
    public int RoomsCount { get; init; } = 1;
    public int? MinNights { get; init; }
    public int? MaxNights { get; init; }
    public bool IsBlockedByCta { get; init; }
    public bool IsBlockedByCtd { get; init; }
    public bool IsAvailableForSelection { get; init; }
    public PublicRateUnavailableReason UnavailableReason { get; init; }
}

public class PublicHotelDiscoveryDomainService : DomainService
{
    public const int DefaultGuests = 2;
    public const int MinGuests = 1;
    public const int MaxGuests = 20;
    public const int DefaultRooms = 1;
    public const int MinRooms = 1;
    public const int MaxRooms = 10;
    public const int MaxStayNights = 60;
    public const string StandardBaseRateCode = "STANDARD";

    private readonly RoomPricingDomainService _pricingDomainService;

    public PublicHotelDiscoveryDomainService(RoomPricingDomainService pricingDomainService)
    {
        _pricingDomainService = pricingDomainService;
    }

    public NormalizedStayWindow NormalizeStayWindow(
        DateTime? checkInDate,
        DateTime? checkOutDate,
        int? guests,
        DateTime today,
        int? rooms = null)
    {
        var normalizedToday = today.Date;
        var checkIn = checkInDate?.Date ?? normalizedToday;
        var checkOut = checkOutDate?.Date ?? checkIn.AddDays(1);
        var guestCount = guests ?? DefaultGuests;
        var roomCount = rooms ?? DefaultRooms;

        if (checkIn < normalizedToday || checkOut <= checkIn)
        {
            throw new BusinessException("BookingHotel:PublicInvalidStayDates");
        }

        var nights = (checkOut - checkIn).Days;
        if (nights > MaxStayNights)
        {
            throw new BusinessException("BookingHotel:PublicMaxStayNightsExceeded")
                .WithData("MaxNights", MaxStayNights);
        }

        if (guestCount < MinGuests || guestCount > MaxGuests)
        {
            throw new BusinessException("BookingHotel:PublicInvalidGuestCount")
                .WithData("MinGuests", MinGuests)
                .WithData("MaxGuests", MaxGuests);
        }

        if (roomCount < MinRooms || roomCount > MaxRooms || roomCount > guestCount)
        {
            throw new BusinessException("BookingHotel:PublicInvalidRoomCount")
                .WithData("MinRooms", MinRooms)
                .WithData("MaxRooms", MaxRooms);
        }

        return new NormalizedStayWindow
        {
            CheckInDate = checkIn,
            CheckOutDate = checkOut,
            Nights = nights,
            Guests = guestCount,
            Rooms = roomCount
        };
    }

    public PublicRoomTypeAvailabilityResult CalculateAvailableRoomCount(
        RoomType roomType,
        NormalizedStayWindow stayWindow,
        IReadOnlyList<Room> roomsForRoomType,
        IReadOnlyList<RoomClosure> roomClosures,
        IReadOnlyList<Booking> activeBookingsForHotel,
        IReadOnlyList<RoomAssignment> activeAssignmentsForHotel,
        IReadOnlyList<RoomInventoryHold>? activeHoldsForHotel = null,
        Guid? excludeHoldId = null,
        DateTime? utcNow = null)
    {
        var checkIn = stayWindow.CheckInDate;
        var checkOut = stayWindow.CheckOutDate;

        var eligibleRooms = roomsForRoomType
            .Where(r =>
                r.RoomTypeId == roomType.Id &&
                r.IsActive &&
                r.OperationalStatus != RoomOperationalStatus.UnderMaintenance &&
                r.OperationalStatus != RoomOperationalStatus.OutOfService &&
                r.OccupancyStatus != RoomOccupancyStatus.Blocked)
            .ToList();

        var totalActiveCount = eligibleRooms.Count;
        var eligibleRoomIds = new HashSet<Guid>(eligibleRooms.Select(r => r.Id));

        // 1. Exclude physical rooms overlapping an active or pending closure
        var closedRoomIds = new HashSet<Guid>(
            roomClosures
                .Where(c =>
                    eligibleRoomIds.Contains(c.RoomId) &&
                    (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
                    c.StartDate.Date < checkOut &&
                    (!c.EndDate.HasValue || c.EndDate.Value.Date > checkIn))
                .Select(c => c.RoomId));

        // 2. Identify active bookings overlapping [checkIn, checkOut)
        // RM-020 / RM-013: Khách đang CheckedIn nhưng quá hạn trả phòng (overstay) vẫn chiếm phòng trong ngày hôm nay cho tới khi Check-out thực tế.
        var effectiveToday = DateTime.UtcNow.Date;
        var overlappingBookings = activeBookingsForHotel
            .Where(b =>
            {
                if (!IsActiveInventoryBooking(b.BookingStatus))
                {
                    return false;
                }

                var effectiveCheckOut = b.BookingStatus == BookingStatus.CheckedIn && b.CheckOutDate.Date <= effectiveToday
                    ? effectiveToday.AddDays(1)
                    : b.CheckOutDate.Date;

                return b.CheckInDate.Date < checkOut && effectiveCheckOut > checkIn;
            })
            .ToList();

        var overlappingBookingIds = new HashSet<Guid>(overlappingBookings.Select(b => b.Id));
        var overstayedCheckedInBookingIds = new HashSet<Guid>(
            overlappingBookings
                .Where(b => b.BookingStatus == BookingStatus.CheckedIn && b.CheckOutDate.Date <= effectiveToday)
                .Select(b => b.Id));

        // 3. Exclude specific physical rooms held by active overlapping RoomAssignments
        var overlappingAssignments = activeAssignmentsForHotel
            .Where(a =>
            {
                if (!a.IsActive || !overlappingBookingIds.Contains(a.BookingId))
                {
                    return false;
                }

                var effectiveToDate = overstayedCheckedInBookingIds.Contains(a.BookingId) && a.ToDate.Date <= effectiveToday
                    ? effectiveToday.AddDays(1)
                    : a.ToDate.Date;

                return a.FromDate.Date < checkOut && effectiveToDate > checkIn;
            })
            .ToList();

        var assignedBusyRoomIds = new HashSet<Guid>(
            overlappingAssignments
                .Where(a => eligibleRoomIds.Contains(a.RoomId))
                .Select(a => a.RoomId));

        var assignedCountByBookingId = overlappingAssignments
            .GroupBy(a => a.BookingId)
            .ToDictionary(g => g.Key, g => g.Select(a => a.RoomId).Distinct().Count());

        // Combine physical rooms unavailable due to closure OR assignment (no double subtraction)
        var unavailablePhysicalRoomIds = new HashSet<Guid>(closedRoomIds);
        unavailablePhysicalRoomIds.UnionWith(assignedBusyRoomIds);

        var remainingPhysicalCount = Math.Max(0, totalActiveCount - unavailablePhysicalRoomIds.Count);

        // 4. Subtract unassigned & partially-assigned remaining rooms of active overlapping bookings targeting this RoomType
        var unassignedOverlappingCount = overlappingBookings
            .Where(b => b.RoomTypeId == roomType.Id)
            .Sum(b =>
            {
                var requiredRooms = Math.Max(1, b.RoomsCount);
                var assignedCount = assignedCountByBookingId.GetValueOrDefault(b.Id, 0);
                return Math.Max(0, requiredRooms - assignedCount);
            });

        // 5. RM-042: Subtract active unexpired RoomInventoryHolds targeting this RoomType (excluding caller's own hold if specified)
        var heldOverlappingCount = 0;
        if (activeHoldsForHotel != null && activeHoldsForHotel.Count > 0)
        {
            var effectiveNowUtc = utcNow ?? DateTime.UtcNow;
            heldOverlappingCount = activeHoldsForHotel
                .Where(h =>
                    h.RoomTypeId == roomType.Id &&
                    h.Status == RoomInventoryHoldStatus.Active &&
                    h.ExpiresAtUtc > effectiveNowUtc &&
                    (!excludeHoldId.HasValue || h.Id != excludeHoldId.Value) &&
                    h.CheckInDate.Date < checkOut &&
                    h.CheckOutDate.Date > checkIn)
                .Sum(h => Math.Max(1, h.RoomsCount));
        }

        var availableCount = Math.Max(0, remainingPhysicalCount - unassignedOverlappingCount - heldOverlappingCount);

        return new PublicRoomTypeAvailabilityResult
        {
            RoomTypeId = roomType.Id,
            TotalActiveRoomCount = totalActiveCount,
            AvailableRoomCount = availableCount,
            IsCapacitySufficient = roomType.MaxOccupancy >= stayWindow.MinRequiredOccupancyPerRoom,
            HasEnoughRooms = availableCount >= stayWindow.Rooms
        };
    }

    public List<PublicRatePlanQuoteResult> BuildRatePlanQuotes(
        Guid? hotelTenantId,
        RoomType roomType,
        PublicRoomTypeAvailabilityResult availability,
        NormalizedStayWindow stayWindow,
        IReadOnlyList<RatePlan> masterRatePlans,
        IReadOnlyList<HotelRatePlan> hotelRatePlansForRoomType,
        IReadOnlyList<RoomPriceOverride> overridesForRoomType)
    {
        var quotes = new List<PublicRatePlanQuoteResult>();

        // Strictly isolate master RatePlans to the hotel's own TenantId (prevents cross-tenant rate-plan leakage)
        var tenantMasterPlans = masterRatePlans
            .Where(rp => rp.TenantId == hotelTenantId)
            .OrderBy(rp => rp.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var hotelPlanLookup = hotelRatePlansForRoomType
            .Where(hp => hp.RoomTypeId == roomType.Id)
            .GroupBy(hp => hp.RatePlanId)
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var master in tenantMasterPlans)
        {
            // RM-031 Q1: Chỉ mở bán các gói giá đã được liên kết tường minh (HotelRatePlan) và đang mở bán (IsActive = true).
            if (!hotelPlanLookup.TryGetValue(master.Id, out var branchConfig) || !branchConfig.IsActive)
            {
                continue;
            }

            // RM-031 Q2: Ẩn gói giá không thỏa điều kiện số đêm tối thiểu/tối đa.
            if (!_pricingDomainService.IsStayLengthSatisfied(stayWindow.Nights, branchConfig.MinNights, branchConfig.MaxNights))
            {
                continue;
            }

            if (roomType.BasePrice <= 0m && !branchConfig.CustomBasePrice.HasValue)
            {
                continue;
            }

            var branchBasePrice = _pricingDomainService.ResolveBranchBasePrice(
                roomType.BasePrice,
                master.DefaultPriceAdjustmentPercent,
                branchConfig.CustomBasePrice);

            var planOverrides = overridesForRoomType
                .Where(o => o.RoomTypeId == roomType.Id && o.RatePlanId == master.Id)
                .ToList();

            var dailyPrices = new List<PublicDailyPriceResult>(stayWindow.Nights);
            var perRoomStayPrice = 0m;
            for (var d = stayWindow.CheckInDate; d < stayWindow.CheckOutDate; d = d.AddDays(1))
            {
                var overrideOnDay = planOverrides.FirstOrDefault(o => o.ContainsDate(d));
                var nightPrice = _pricingDomainService.ResolveDailyEffectivePrice(branchBasePrice, overrideOnDay);
                dailyPrices.Add(new PublicDailyPriceResult { Date = d, Price = nightPrice });
                perRoomStayPrice += nightPrice;
            }

            var minNightlyPrice = dailyPrices.Min(x => x.Price);
            var maxNightlyPrice = dailyPrices.Max(x => x.Price);
            var averageNightlyPrice = Math.Round(perRoomStayPrice / stayWindow.Nights, 0, MidpointRounding.AwayFromZero);
            var totalStayPrice = perRoomStayPrice * stayWindow.Rooms;
            var restriction = _pricingDomainService.ValidateStayRestrictions(
                stayWindow.CheckInDate,
                stayWindow.CheckOutDate,
                planOverrides);

            var unavailableReason = ResolveUnavailableReason(
                availability.AvailableRoomCount,
                stayWindow.Rooms,
                availability.IsCapacitySufficient,
                restriction.IsBlockedByCta,
                restriction.IsBlockedByCtd);

            var paymentPolicy = ResolvePaymentPolicy(master.IsRefundable, master.Description);

            quotes.Add(new PublicRatePlanQuoteResult
            {
                RatePlanId = master.Id,
                RatePlanName = master.Name,
                RatePlanCode = master.Code,
                Description = master.Description,
                IsStandardBaseRate = false,
                IsRefundable = master.IsRefundable,
                IncludesBreakfast = master.IncludesBreakfast,
                BreakfastGuestCount = master.IncludesBreakfast ? Math.Max(1, roomType.StandardOccupancy) : 0,
                CancellationCutoffHours = master.CancellationCutoffHours,
                PaymentPolicy = paymentPolicy,
                AverageNightlyPrice = averageNightlyPrice,
                MinNightlyPrice = minNightlyPrice,
                MaxNightlyPrice = maxNightlyPrice,
                HasVaryingNightlyPrices = minNightlyPrice != maxNightlyPrice,
                DailyPrices = dailyPrices,
                PerRoomStayPrice = perRoomStayPrice,
                TotalStayPrice = totalStayPrice,
                IsTaxAndFeeIncluded = true,
                TaxAndFeeAmount = 0m,
                TotalPayableAmount = totalStayPrice,
                Nights = stayWindow.Nights,
                RoomsCount = stayWindow.Rooms,
                MinNights = branchConfig.MinNights,
                MaxNights = branchConfig.MaxNights,
                IsBlockedByCta = restriction.IsBlockedByCta,
                IsBlockedByCtd = restriction.IsBlockedByCtd,
                IsAvailableForSelection = unavailableReason == PublicRateUnavailableReason.None,
                UnavailableReason = unavailableReason
            });
        }

        // RM-031 Q1: Không fallback sang Standard Base Rate khi hạng phòng chưa có gói giá liên kết tường minh.
        return quotes
            .OrderByDescending(q => q.IsAvailableForSelection)
            .ThenBy(q => q.AverageNightlyPrice)
            .ToList();
    }

    public decimal? ComputeStartingNightlyPrice(IEnumerable<PublicRatePlanQuoteResult> quotes)
    {
        var positiveQuotes = quotes.Where(q => q.AverageNightlyPrice > 0m).ToList();
        if (positiveQuotes.Count == 0)
        {
            return null;
        }

        var bookableQuotes = positiveQuotes.Where(q => q.IsAvailableForSelection).ToList();
        if (bookableQuotes.Count > 0)
        {
            return bookableQuotes.Min(q => q.AverageNightlyPrice);
        }

        return positiveQuotes.Min(q => q.AverageNightlyPrice);
    }

    public List<string> ParseAmenitiesJson(string? rawAmenities)
    {
        if (string.IsNullOrWhiteSpace(rawAmenities))
        {
            return new List<string>();
        }

        var trimmed = rawAmenities.Trim();
        if (trimmed.StartsWith('['))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<List<string>>(trimmed);
                if (parsed != null)
                {
                    return parsed
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
            }
            catch (JsonException)
            {
                // Fall back to comma/newline splitting below
            }
        }

        return trimmed
            .Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim().Trim('"', '[', ']'))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public string? BuildShortDescription(string? fullDescription, int maxLength = 180)
    {
        if (string.IsNullOrWhiteSpace(fullDescription))
        {
            return null;
        }

        var cleaned = fullDescription.Trim();
        if (cleaned.Length <= maxLength)
        {
            return cleaned;
        }

        var slice = cleaned[..maxLength];
        var lastSpace = slice.LastIndexOf(' ');
        if (lastSpace > maxLength / 2)
        {
            slice = slice[..lastSpace];
        }

        return slice.TrimEnd('.', ',', ';', ' ') + "...";
    }

    private static PublicRatePaymentPolicy ResolvePaymentPolicy(bool isRefundable, string? description)
    {
        if (!isRefundable)
        {
            return PublicRatePaymentPolicy.PrepayBeforeCheckIn;
        }

        if (!string.IsNullOrWhiteSpace(description))
        {
            var lower = description.ToLowerInvariant();
            if (lower.Contains("thanh toán trước") || lower.Contains("prepay") || lower.Contains("pay in advance"))
            {
                return PublicRatePaymentPolicy.PrepayBeforeCheckIn;
            }
        }

        return PublicRatePaymentPolicy.PayAtHotel;
    }

    private static bool IsActiveInventoryBooking(BookingStatus status)
        => status.IsInventoryOccupying();

    private static PublicRateUnavailableReason ResolveUnavailableReason(
        int availableRoomCount,
        int requiredRooms,
        bool isCapacitySufficient,
        bool isBlockedByCta,
        bool isBlockedByCtd)
    {
        if (availableRoomCount <= 0)
        {
            return PublicRateUnavailableReason.SoldOut;
        }

        if (availableRoomCount < requiredRooms)
        {
            return PublicRateUnavailableReason.InsufficientRooms;
        }

        if (!isCapacitySufficient)
        {
            return PublicRateUnavailableReason.ExceedsMaxOccupancy;
        }

        if (isBlockedByCta && isBlockedByCtd)
        {
            return PublicRateUnavailableReason.ClosedToArrivalAndDeparture;
        }

        if (isBlockedByCta)
        {
            return PublicRateUnavailableReason.ClosedToArrival;
        }

        if (isBlockedByCtd)
        {
            return PublicRateUnavailableReason.ClosedToDeparture;
        }

        return PublicRateUnavailableReason.None;
    }
}
