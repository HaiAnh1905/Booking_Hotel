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
        IReadOnlyList<RoomAssignment> activeAssignmentsForHotel)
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
        var overlappingBookings = activeBookingsForHotel
            .Where(b =>
                IsActiveInventoryBooking(b.BookingStatus) &&
                b.CheckInDate.Date < checkOut &&
                b.CheckOutDate.Date > checkIn)
            .ToList();

        var overlappingBookingIds = new HashSet<Guid>(overlappingBookings.Select(b => b.Id));

        // 3. Exclude specific physical rooms held by active overlapping RoomAssignments
        var overlappingAssignments = activeAssignmentsForHotel
            .Where(a =>
                a.IsActive &&
                overlappingBookingIds.Contains(a.BookingId) &&
                a.FromDate.Date < checkOut &&
                a.ToDate.Date > checkIn)
            .ToList();

        var assignedBusyRoomIds = new HashSet<Guid>(
            overlappingAssignments
                .Where(a => eligibleRoomIds.Contains(a.RoomId))
                .Select(a => a.RoomId));

        var bookingIdsWithActiveAssignment = new HashSet<Guid>(
            overlappingAssignments.Select(a => a.BookingId));

        // Combine physical rooms unavailable due to closure OR assignment (no double subtraction)
        var unavailablePhysicalRoomIds = new HashSet<Guid>(closedRoomIds);
        unavailablePhysicalRoomIds.UnionWith(assignedBusyRoomIds);

        var remainingPhysicalCount = Math.Max(0, totalActiveCount - unavailablePhysicalRoomIds.Count);

        // 4. Subtract unassigned active overlapping bookings targeting this RoomType (accounting for multi-room bookings)
        var unassignedOverlappingCount = overlappingBookings
            .Where(b =>
                b.RoomTypeId == roomType.Id &&
                !bookingIdsWithActiveAssignment.Contains(b.Id))
            .Sum(b => Math.Max(1, b.RoomsCount));

        var availableCount = Math.Max(0, remainingPhysicalCount - unassignedOverlappingCount);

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
            hotelPlanLookup.TryGetValue(master.Id, out var branchConfig);
            var isActive = branchConfig?.IsActive ?? true;
            if (!isActive)
            {
                continue;
            }

            if (roomType.BasePrice <= 0m && (!branchConfig?.CustomBasePrice.HasValue ?? true))
            {
                continue;
            }

            var branchBasePrice = _pricingDomainService.ResolveBranchBasePrice(
                roomType.BasePrice,
                master.DefaultPriceAdjustmentPercent,
                branchConfig?.CustomBasePrice);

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
                IsBlockedByCta = restriction.IsBlockedByCta,
                IsBlockedByCtd = restriction.IsBlockedByCtd,
                IsAvailableForSelection = unavailableReason == PublicRateUnavailableReason.None,
                UnavailableReason = unavailableReason
            });
        }

        // Clarification Q3 (Option A): Fallback to Standard Base Rate when no active RatePlans exist and BasePrice > 0
        if (quotes.Count == 0 && roomType.BasePrice > 0m)
        {
            var unavailableReason = ResolveUnavailableReason(
                availability.AvailableRoomCount,
                stayWindow.Rooms,
                availability.IsCapacitySufficient,
                isBlockedByCta: false,
                isBlockedByCtd: false);

            var dailyPrices = new List<PublicDailyPriceResult>(stayWindow.Nights);
            for (var d = stayWindow.CheckInDate; d < stayWindow.CheckOutDate; d = d.AddDays(1))
            {
                dailyPrices.Add(new PublicDailyPriceResult { Date = d, Price = roomType.BasePrice });
            }

            var perRoomStayPrice = roomType.BasePrice * stayWindow.Nights;
            var totalStayPrice = perRoomStayPrice * stayWindow.Rooms;

            quotes.Add(new PublicRatePlanQuoteResult
            {
                RatePlanId = null,
                RatePlanName = string.Empty,
                RatePlanCode = StandardBaseRateCode,
                Description = string.Empty,
                IsStandardBaseRate = true,
                IsRefundable = true,
                IncludesBreakfast = false,
                BreakfastGuestCount = 0,
                CancellationCutoffHours = 24,
                PaymentPolicy = PublicRatePaymentPolicy.PayAtHotel,
                AverageNightlyPrice = roomType.BasePrice,
                MinNightlyPrice = roomType.BasePrice,
                MaxNightlyPrice = roomType.BasePrice,
                HasVaryingNightlyPrices = false,
                DailyPrices = dailyPrices,
                PerRoomStayPrice = perRoomStayPrice,
                TotalStayPrice = totalStayPrice,
                IsTaxAndFeeIncluded = true,
                TaxAndFeeAmount = 0m,
                TotalPayableAmount = totalStayPrice,
                Nights = stayWindow.Nights,
                RoomsCount = stayWindow.Rooms,
                IsBlockedByCta = false,
                IsBlockedByCtd = false,
                IsAvailableForSelection = unavailableReason == PublicRateUnavailableReason.None,
                UnavailableReason = unavailableReason
            });
        }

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
    {
        return status == BookingStatus.PendingConfirmation ||
               status == BookingStatus.PendingPayment ||
               status == BookingStatus.Confirmed ||
               status == BookingStatus.CheckedIn;
    }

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
