using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.PublicHotels.Dtos;
using BookingHotel.Reviews;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.TenantManagement;

namespace BookingHotel.PublicHotels;

[RemoteService(IsEnabled = false)]
[AllowAnonymous]
public class PublicHotelAppService : ApplicationService, IPublicHotelAppService
{
    private readonly IRepository<Tenant, Guid> _tenantRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<HotelImage, Guid> _hotelImageRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RoomClosure, Guid> _roomClosureRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IRepository<RoomPriceOverride, Guid> _priceOverrideRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly PublicHotelDiscoveryDomainService _discoveryDomainService;
    private readonly IRepository<Review, Guid>? _reviewRepository;
    private readonly IRepository<RoomInventoryHold, Guid>? _roomInventoryHoldRepository;

    public PublicHotelAppService(
        IRepository<Tenant, Guid> tenantRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<HotelImage, Guid> hotelImageRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<RoomClosure, Guid> roomClosureRepository,
        IRepository<RatePlan, Guid> ratePlanRepository,
        IRepository<HotelRatePlan, Guid> hotelRatePlanRepository,
        IRepository<RoomPriceOverride, Guid> priceOverrideRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        PublicHotelDiscoveryDomainService discoveryDomainService,
        IRepository<Review, Guid>? reviewRepository = null,
        IRepository<RoomInventoryHold, Guid>? roomInventoryHoldRepository = null)
    {
        _tenantRepository = tenantRepository;
        _hotelRepository = hotelRepository;
        _hotelImageRepository = hotelImageRepository;
        _roomTypeRepository = roomTypeRepository;
        _roomRepository = roomRepository;
        _roomClosureRepository = roomClosureRepository;
        _ratePlanRepository = ratePlanRepository;
        _hotelRatePlanRepository = hotelRatePlanRepository;
        _priceOverrideRepository = priceOverrideRepository;
        _bookingRepository = bookingRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _discoveryDomainService = discoveryDomainService;
        _reviewRepository = reviewRepository;
        _roomInventoryHoldRepository = roomInventoryHoldRepository;
    }

    public async Task<PublicFeaturedHotelsDto> GetFeaturedAsync(int maxCount = 6, string? city = null)
    {
        var takeCount = Math.Clamp(maxCount, 1, 12);
        var normalizedCityFilter = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
        var stayWindow = _discoveryDomainService.NormalizeStayWindow(null, null, null, Clock.Now.Date);

        using (DataFilter.Disable<IMultiTenant>())
        {
            var operatingHotels = await GetActiveOperatingHotelsAsync();
            var distinctCitiesCount = operatingHotels
                .Where(h => !string.IsNullOrWhiteSpace(h.City))
                .Select(h => h.City.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            if (operatingHotels.Count == 0)
            {
                return new PublicFeaturedHotelsDto
                {
                    Hotels = new List<PublicHotelSummaryDto>(),
                    PopularDestinations = new List<PublicPopularDestinationDto>(),
                    TotalActiveHotelsCount = 0,
                    TotalCitiesCount = 0,
                    CheckInDate = stayWindow.CheckInDate,
                    CheckOutDate = stayWindow.CheckOutDate,
                    Nights = stayWindow.Nights
                };
            }

            var summaries = await BuildHotelSummariesAsync(operatingHotels, stayWindow);
            var hotelCreationLookup = operatingHotels.ToDictionary(h => h.Id, h => h.CreationTime);

            // RM-044 (Q2: A / F2): Always aggregate PopularDestinations from all active operating hotels
            var popularDestinations = summaries
                .Where(h => !string.IsNullOrWhiteSpace(h.City))
                .GroupBy(h => h.City.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    var priced = g
                        .Where(x => x.StartingNightlyPrice.HasValue)
                        .Select(x => x.StartingNightlyPrice!.Value)
                        .ToList();

                    var representativeThumb = g
                        .OrderByDescending(x => !string.IsNullOrWhiteSpace(x.ThumbnailUrl))
                        .ThenByDescending(x => x.ReviewScore ?? 0)
                        .ThenByDescending(x => x.StarRating)
                        .Select(x => x.ThumbnailUrl)
                        .FirstOrDefault(u => !string.IsNullOrWhiteSpace(u));

                    return new PublicPopularDestinationDto
                    {
                        City = g.First().City.Trim(),
                        HotelCount = g.Count(),
                        StartingNightlyPrice = priced.Count > 0 ? priced.Min() : null,
                        ThumbnailUrl = representativeThumb
                    };
                })
                .OrderByDescending(d => d.HotelCount)
                .ThenBy(d => d.City, StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();

            IEnumerable<PublicHotelSummaryDto> filteredSummaries = summaries;
            if (!string.IsNullOrEmpty(normalizedCityFilter))
            {
                filteredSummaries = filteredSummaries.Where(h =>
                    !string.IsNullOrWhiteSpace(h.City) &&
                    string.Equals(h.City.Trim(), normalizedCityFilter, StringComparison.OrdinalIgnoreCase));
            }

            // RM-044 (Q3: A): Prioritize bookable hotels & highest guest review scores
            var featured = filteredSummaries
                .OrderByDescending(h => h.HasBookableRooms)
                .ThenByDescending(h => h.ReviewScore ?? 0)
                .ThenByDescending(h => h.ReviewCount)
                .ThenByDescending(h => h.StarRating)
                .ThenByDescending(h => hotelCreationLookup.GetValueOrDefault(h.Id))
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
                .Take(takeCount)
                .ToList();

            return new PublicFeaturedHotelsDto
            {
                Hotels = featured,
                PopularDestinations = popularDestinations,
                TotalActiveHotelsCount = operatingHotels.Count,
                TotalCitiesCount = distinctCitiesCount,
                CheckInDate = stayWindow.CheckInDate,
                CheckOutDate = stayWindow.CheckOutDate,
                Nights = stayWindow.Nights
            };
        }
    }

    public async Task<List<string>> GetCitiesAsync()
    {
        using (DataFilter.Disable<IMultiTenant>())
        {
            var operatingHotels = await GetActiveOperatingHotelsAsync();
            return ExtractSortedCities(operatingHotels);
        }
    }

    public async Task<PublicHotelListResultDto> GetListAsync(GetPublicHotelsInput input)
    {
        if (input.MinPrice.HasValue && input.MaxPrice.HasValue && input.MinPrice.Value > input.MaxPrice.Value)
        {
            throw new BusinessException("BookingHotel:PublicInvalidPriceRange");
        }

        if (input.MinStarRating.HasValue && input.MaxStarRating.HasValue && input.MinStarRating.Value > input.MaxStarRating.Value)
        {
            throw new BusinessException("BookingHotel:PublicInvalidStarRange");
        }

        var stayWindow = _discoveryDomainService.NormalizeStayWindow(
            input.CheckInDate,
            input.CheckOutDate,
            input.Guests,
            Clock.Now.Date,
            input.Rooms);

        var maxResultCount = Math.Clamp(input.MaxResultCount <= 0 ? 9 : input.MaxResultCount, 1, 50);
        var skipCount = Math.Max(0, input.SkipCount);

        using (DataFilter.Disable<IMultiTenant>())
        {
            var operatingHotels = await GetActiveOperatingHotelsAsync();
            var availableCities = ExtractSortedCities(operatingHotels);
            var availableAmenities = operatingHotels
                .SelectMany(h => _discoveryDomainService.ParseAmenitiesJson(h.GetProperty<string>("AmenitiesJson")))
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
                .ToList();

            IEnumerable<Hotel> candidateHotels = operatingHotels;

            if (input.HotelIds != null)
            {
                var idSet = new HashSet<Guid>(input.HotelIds);
                candidateHotels = candidateHotels.Where(h => idSet.Contains(h.Id));
            }

            if (!string.IsNullOrWhiteSpace(input.Keyword))
            {
                var kw = input.Keyword.Trim();
                candidateHotels = candidateHotels.Where(h =>
                    h.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    h.City.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    h.Address.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    h.Code.Contains(kw, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(input.City))
            {
                var cityFilter = input.City.Trim();
                candidateHotels = candidateHotels.Where(h =>
                    string.Equals(h.City.Trim(), cityFilter, StringComparison.OrdinalIgnoreCase));
            }

            var preStarCandidates = candidateHotels.ToList();
            var starFacetCounts = new Dictionary<int, int>
            {
                [5] = 0,
                [4] = 0,
                [3] = 0,
                [2] = 0,
                [1] = 0
            };
            foreach (var h in preStarCandidates)
            {
                var star = Math.Clamp(h.StarRating, 1, 5);
                starFacetCounts[star] = starFacetCounts.GetValueOrDefault(star) + 1;
            }

            IEnumerable<Hotel> starFiltered = preStarCandidates;
            var requestedStars = input.StarRatings?
                .Where(s => s >= 1 && s <= 5)
                .Distinct()
                .ToList();

            if (requestedStars != null && requestedStars.Count > 0)
            {
                var starSet = new HashSet<int>(requestedStars);
                starFiltered = starFiltered.Where(h => starSet.Contains(h.StarRating));
            }
            else
            {
                if (input.MinStarRating.HasValue)
                {
                    starFiltered = starFiltered.Where(h => h.StarRating >= input.MinStarRating.Value);
                }

                if (input.MaxStarRating.HasValue)
                {
                    starFiltered = starFiltered.Where(h => h.StarRating <= input.MaxStarRating.Value);
                }
            }

            var filteredHotels = starFiltered.ToList();
            if (filteredHotels.Count == 0)
            {
                return new PublicHotelListResultDto
                {
                    TotalCount = 0,
                    Items = new List<PublicHotelSummaryDto>(),
                    CheckInDate = stayWindow.CheckInDate,
                    CheckOutDate = stayWindow.CheckOutDate,
                    Nights = stayWindow.Nights,
                    Guests = stayWindow.Guests,
                    Rooms = stayWindow.Rooms,
                    AvailableCities = availableCities,
                    AvailableAmenities = availableAmenities,
                    StarFacetCounts = starFacetCounts
                };
            }

            var summaries = await BuildHotelSummariesAsync(filteredHotels, stayWindow);

            IEnumerable<PublicHotelSummaryDto> postFiltered = summaries;
            if (input.MinPrice.HasValue)
            {
                postFiltered = postFiltered.Where(h =>
                    h.StartingNightlyPrice.HasValue && h.StartingNightlyPrice.Value >= input.MinPrice.Value);
            }

            if (input.MaxPrice.HasValue)
            {
                postFiltered = postFiltered.Where(h =>
                    h.StartingNightlyPrice.HasValue && h.StartingNightlyPrice.Value <= input.MaxPrice.Value);
            }

            var requestedAmenities = input.Amenities?
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (requestedAmenities != null && requestedAmenities.Count > 0)
            {
                postFiltered = postFiltered.Where(h =>
                {
                    var hotelAmenitySet = new HashSet<string>(h.Amenities, StringComparer.OrdinalIgnoreCase);
                    return requestedAmenities.All(req => hotelAmenitySet.Contains(req));
                });
            }

            if (input.FreeCancellationOnly == true)
            {
                postFiltered = postFiltered.Where(h => h.HasFreeCancellation);
            }

            if (input.BreakfastIncludedOnly == true)
            {
                postFiltered = postFiltered.Where(h => h.HasBreakfastIncluded);
            }

            if (input.PayAtHotelOnly == true)
            {
                postFiltered = postFiltered.Where(h => h.HasPayAtHotel);
            }

            var sorted = ApplySorting(postFiltered, input.SortBy).ToList();
            var totalCount = sorted.Count;
            var pagedItems = sorted.Skip(skipCount).Take(maxResultCount).ToList();

            return new PublicHotelListResultDto
            {
                TotalCount = totalCount,
                Items = pagedItems,
                CheckInDate = stayWindow.CheckInDate,
                CheckOutDate = stayWindow.CheckOutDate,
                Nights = stayWindow.Nights,
                Guests = stayWindow.Guests,
                Rooms = stayWindow.Rooms,
                AvailableCities = availableCities,
                AvailableAmenities = availableAmenities,
                StarFacetCounts = starFacetCounts
            };
        }
    }

    public async Task<PublicHotelDetailDto> GetDetailAsync(Guid id, GetPublicHotelDetailInput input)
    {
        var stayWindow = _discoveryDomainService.NormalizeStayWindow(
            input.CheckInDate,
            input.CheckOutDate,
            input.Guests,
            Clock.Now.Date,
            input.Rooms);

        using (DataFilter.Disable<IMultiTenant>())
        {
            var hotel = await _hotelRepository.FirstOrDefaultAsync(h => h.Id == id);
            if (hotel == null || hotel.Status != HotelStatus.Operating)
            {
                throw new EntityNotFoundException(typeof(Hotel), id);
            }

            if (hotel.TenantId.HasValue)
            {
                var tenantExists = await _tenantRepository.AnyAsync(t => t.Id == hotel.TenantId.Value);
                if (!tenantExists)
                {
                    throw new EntityNotFoundException(typeof(Hotel), id);
                }
            }

            var roomTypes = (await _roomTypeRepository.GetListAsync(rt => rt.HotelId == hotel.Id))
                .OrderBy(rt => rt.BasePrice)
                .ThenBy(rt => rt.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var rooms = await _roomRepository.GetListAsync(r => r.HotelId == hotel.Id);
            var closures = await _roomClosureRepository.GetListAsync(c =>
                c.HotelId == hotel.Id &&
                (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
                c.StartDate < stayWindow.CheckOutDate &&
                (!c.EndDate.HasValue || c.EndDate.Value > stayWindow.CheckInDate));

            var activeBookings = await _bookingRepository.GetListAsync(b =>
                b.HotelId == hotel.Id &&
                BookingStatusExtensions.InventoryOccupyingStatuses.Contains(b.BookingStatus) &&
                b.CheckInDate < stayWindow.CheckOutDate &&
                b.CheckOutDate > stayWindow.CheckInDate);

            var activeBookingIds = activeBookings.Select(b => b.Id).ToList();
            var activeAssignments = activeBookingIds.Count > 0
                ? await _roomAssignmentRepository.GetListAsync(a =>
                    a.IsActive &&
                    activeBookingIds.Contains(a.BookingId) &&
                    a.FromDate < stayWindow.CheckOutDate &&
                    a.ToDate > stayWindow.CheckInDate)
                : new List<RoomAssignment>();

            var utcNow = DateTime.UtcNow;
            var activeHolds = _roomInventoryHoldRepository != null
                ? await _roomInventoryHoldRepository.GetListAsync(h =>
                    h.HotelId == hotel.Id &&
                    h.Status == RoomInventoryHoldStatus.Active &&
                    h.ExpiresAtUtc > utcNow &&
                    h.CheckInDate < stayWindow.CheckOutDate &&
                    h.CheckOutDate > stayWindow.CheckInDate)
                : new List<RoomInventoryHold>();
            var viewerUserId = CurrentUser.IsAuthenticated ? CurrentUser.Id : null;

            // Strictly isolate master RatePlans to this hotel's TenantId
            var masterRatePlans = await _ratePlanRepository.GetListAsync(rp => rp.TenantId == hotel.TenantId);
            var hotelRatePlans = await _hotelRatePlanRepository.GetListAsync(hp => hp.HotelId == hotel.Id);
            var priceOverrides = await _priceOverrideRepository.GetListAsync(o =>
                o.HotelId == hotel.Id &&
                o.StartDate <= stayWindow.CheckOutDate &&
                o.EndDate >= stayWindow.CheckInDate);

            var roomTypeDtos = new List<PublicRoomTypeDetailDto>();
            var allHotelQuotes = new List<PublicRatePlanQuoteResult>();
            var totalAvailableRoomCount = 0;

            foreach (var rt in roomTypes)
            {
                var rtRooms = rooms.Where(r => r.RoomTypeId == rt.Id).ToList();
                var ownHoldId = viewerUserId.HasValue
                    ? activeHolds.FirstOrDefault(h =>
                        h.UserId == viewerUserId.Value &&
                        h.RoomTypeId == rt.Id &&
                        h.CheckInDate.Date == stayWindow.CheckInDate.Date &&
                        h.CheckOutDate.Date == stayWindow.CheckOutDate.Date)?.Id
                    : null;
                var availability = _discoveryDomainService.CalculateAvailableRoomCount(
                    rt,
                    stayWindow,
                    rtRooms,
                    closures,
                    activeBookings,
                    activeAssignments,
                    activeHolds,
                    ownHoldId,
                    utcNow);

                var quotes = _discoveryDomainService.BuildRatePlanQuotes(
                    hotel.TenantId,
                    rt,
                    availability,
                    stayWindow,
                    masterRatePlans,
                    hotelRatePlans,
                    priceOverrides);

                // RM-031 Q1: Ẩn hạng phòng chưa có gói giá mở bán phù hợp khỏi danh sách đặt công khai.
                if (quotes.Count == 0)
                {
                    continue;
                }

                if (availability.IsCapacitySufficient)
                {
                    totalAvailableRoomCount += availability.AvailableRoomCount;
                }

                allHotelQuotes.AddRange(quotes);

                roomTypeDtos.Add(new PublicRoomTypeDetailDto
                {
                    Id = rt.Id,
                    Name = rt.Name,
                    Description = rt.Description,
                    SizeSquareMeters = rt.SizeSquareMeters,
                    StandardOccupancy = rt.StandardOccupancy,
                    MaxOccupancy = rt.MaxOccupancy,
                    Amenities = _discoveryDomainService.ParseAmenitiesJson(rt.AmenitiesJson),
                    TotalActiveRoomCount = availability.TotalActiveRoomCount,
                    AvailableRoomCount = availability.AvailableRoomCount,
                    IsCapacitySufficient = availability.IsCapacitySufficient,
                    StartingNightlyPrice = _discoveryDomainService.ComputeStartingNightlyPrice(quotes),
                    RatePlans = quotes.Select(MapQuoteDto).ToList()
                });
            }

            var description = hotel.GetProperty<string>("Description");
            var amenitiesJson = hotel.GetProperty<string>("AmenitiesJson");
            var houseRules = hotel.GetProperty<string>("HouseRules");
            var hotelImages = (await _hotelImageRepository.GetListAsync(img => img.HotelId == hotel.Id))
                .OrderByDescending(img => img.IsPrimary)
                .ThenBy(img => img.SortOrder)
                .ThenBy(img => img.CreationTime)
                .Select(img => new PublicHotelImageDto
                {
                    Id = img.Id,
                    Url = img.Url,
                    Caption = img.Caption,
                    IsPrimary = img.IsPrimary,
                    SortOrder = img.SortOrder
                })
                .ToList();

            return new PublicHotelDetailDto
            {
                Id = hotel.Id,
                Name = hotel.Name,
                Code = hotel.Code,
                StarRating = hotel.StarRating,
                Address = hotel.Address,
                City = hotel.City,
                Phone = hotel.Phone,
                Email = hotel.Email,
                StandardCheckInTime = FormatTimeSpan(hotel.StandardCheckInTime),
                StandardCheckOutTime = FormatTimeSpan(hotel.StandardCheckOutTime),
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                Amenities = _discoveryDomainService.ParseAmenitiesJson(amenitiesJson),
                HouseRules = string.IsNullOrWhiteSpace(houseRules) ? null : houseRules.Trim(),
                CheckInDate = stayWindow.CheckInDate,
                CheckOutDate = stayWindow.CheckOutDate,
                Nights = stayWindow.Nights,
                Guests = stayWindow.Guests,
                Rooms = stayWindow.Rooms,
                StartingNightlyPrice = _discoveryDomainService.ComputeStartingNightlyPrice(allHotelQuotes),
                TotalAvailableRoomCount = totalAvailableRoomCount,
                ThumbnailUrl = hotelImages.FirstOrDefault()?.Url,
                Images = hotelImages,
                RoomTypes = roomTypeDtos
            };
        }
    }

    public async Task<PublicRateSelectionVerificationDto> VerifySelectionAsync(Guid id, VerifyPublicRateSelectionInput input)
    {
        var detail = await GetDetailAsync(id, input);
        var roomType = detail.RoomTypes.FirstOrDefault(rt => rt.Id == input.RoomTypeId);
        if (roomType == null)
        {
            return new PublicRateSelectionVerificationDto
            {
                IsValid = false,
                UnavailableReason = PublicRateUnavailableReason.SoldOut,
                HotelId = detail.Id,
                HotelName = detail.Name,
                HotelStarRating = detail.StarRating,
                HotelAddress = detail.Address,
                HotelCity = detail.City,
                RoomTypeId = input.RoomTypeId,
                CheckInDate = detail.CheckInDate,
                CheckOutDate = detail.CheckOutDate,
                Nights = detail.Nights,
                Guests = detail.Guests,
                Rooms = detail.Rooms
            };
        }

        var quote = input.RatePlanId.HasValue
            ? roomType.RatePlans.FirstOrDefault(q => q.RatePlanId == input.RatePlanId.Value)
            : roomType.RatePlans.FirstOrDefault(q => q.IsStandardBaseRate);

        if (quote == null)
        {
            return new PublicRateSelectionVerificationDto
            {
                IsValid = false,
                UnavailableReason = PublicRateUnavailableReason.SoldOut,
                HotelId = detail.Id,
                HotelName = detail.Name,
                HotelStarRating = detail.StarRating,
                HotelAddress = detail.Address,
                HotelCity = detail.City,
                RoomTypeId = roomType.Id,
                RoomTypeName = roomType.Name,
                SizeSquareMeters = roomType.SizeSquareMeters,
                StandardOccupancy = roomType.StandardOccupancy,
                MaxOccupancy = roomType.MaxOccupancy,
                AvailableRoomCount = roomType.AvailableRoomCount,
                CheckInDate = detail.CheckInDate,
                CheckOutDate = detail.CheckOutDate,
                Nights = detail.Nights,
                Guests = detail.Guests,
                Rooms = detail.Rooms
            };
        }

        return new PublicRateSelectionVerificationDto
        {
            IsValid = quote.IsAvailableForSelection,
            UnavailableReason = quote.UnavailableReason,
            HotelId = detail.Id,
            HotelName = detail.Name,
            HotelStarRating = detail.StarRating,
            HotelAddress = detail.Address,
            HotelCity = detail.City,
            RoomTypeId = roomType.Id,
            RoomTypeName = roomType.Name,
            SizeSquareMeters = roomType.SizeSquareMeters,
            StandardOccupancy = roomType.StandardOccupancy,
            MaxOccupancy = roomType.MaxOccupancy,
            AvailableRoomCount = roomType.AvailableRoomCount,
            CheckInDate = detail.CheckInDate,
            CheckOutDate = detail.CheckOutDate,
            Nights = detail.Nights,
            Guests = detail.Guests,
            Rooms = detail.Rooms,
            VerifiedQuote = quote
        };
    }

    private async Task<List<Hotel>> GetActiveOperatingHotelsAsync()
    {
        var tenantQuery = await _tenantRepository.GetQueryableAsync();
        var activeTenantIds = new HashSet<Guid>(
            await AsyncExecuter.ToListAsync(tenantQuery.Select(t => t.Id)));

        var roomQuery = await _roomRepository.GetQueryableAsync();
        var activeRoomTypePairs = await AsyncExecuter.ToListAsync(
            roomQuery
                .Where(r => r.IsActive && r.OperationalStatus == RoomOperationalStatus.Active)
                .Select(r => new { r.HotelId, r.RoomTypeId })
                .Distinct());

        var activeHotelPlanQuery = await _hotelRatePlanRepository.GetQueryableAsync();
        var ratePlanQuery = await _ratePlanRepository.GetQueryableAsync();
        var activeRatePlanIds = new HashSet<Guid>(
            await AsyncExecuter.ToListAsync(ratePlanQuery.Select(rp => rp.Id)));

        var activeLinkedPairs = await AsyncExecuter.ToListAsync(
            activeHotelPlanQuery
                .Where(hp => hp.IsActive)
                .Select(hp => new { hp.HotelId, hp.RoomTypeId, hp.RatePlanId }));

        var sellableRoomTypesByHotel = new HashSet<(Guid HotelId, Guid RoomTypeId)>(
            activeLinkedPairs
                .Where(hp => activeRatePlanIds.Contains(hp.RatePlanId))
                .Select(hp => (hp.HotelId, hp.RoomTypeId)));

        var sellableHotelIds = new HashSet<Guid>(
            activeRoomTypePairs
                .Where(p => sellableRoomTypesByHotel.Contains((p.HotelId, p.RoomTypeId)))
                .Select(p => p.HotelId));

        var hotels = await _hotelRepository.GetListAsync(h => h.Status == HotelStatus.Operating);

        return hotels
            .Where(h =>
                (!h.TenantId.HasValue || activeTenantIds.Contains(h.TenantId.Value)) &&
                sellableHotelIds.Contains(h.Id))
            .ToList();
    }

    private async Task<List<PublicHotelSummaryDto>> BuildHotelSummariesAsync(
        IReadOnlyList<Hotel> hotels,
        NormalizedStayWindow stayWindow)
    {
        var hotelIds = hotels.Select(h => h.Id).ToList();
        var tenantIds = hotels
            .Where(h => h.TenantId.HasValue)
            .Select(h => h.TenantId!.Value)
            .Distinct()
            .ToList();
        var includeHostRatePlans = hotels.Any(h => !h.TenantId.HasValue);

        // Batched queries across all candidate hotels (zero N+1)
        var allHotelImages = await _hotelImageRepository.GetListAsync(img => hotelIds.Contains(img.HotelId));
        var allRoomTypes = await _roomTypeRepository.GetListAsync(rt => hotelIds.Contains(rt.HotelId));
        var allRooms = await _roomRepository.GetListAsync(r => hotelIds.Contains(r.HotelId));
        var allClosures = await _roomClosureRepository.GetListAsync(c =>
            hotelIds.Contains(c.HotelId) &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
            c.StartDate < stayWindow.CheckOutDate &&
            (!c.EndDate.HasValue || c.EndDate.Value > stayWindow.CheckInDate));

        var allActiveBookings = await _bookingRepository.GetListAsync(b =>
            hotelIds.Contains(b.HotelId) &&
            BookingStatusExtensions.InventoryOccupyingStatuses.Contains(b.BookingStatus) &&
            b.CheckInDate < stayWindow.CheckOutDate &&
            b.CheckOutDate > stayWindow.CheckInDate);

        var activeBookingIds = allActiveBookings.Select(b => b.Id).ToList();
        var allActiveAssignments = activeBookingIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a =>
                a.IsActive &&
                activeBookingIds.Contains(a.BookingId) &&
                a.FromDate < stayWindow.CheckOutDate &&
                a.ToDate > stayWindow.CheckInDate)
            : new List<RoomAssignment>();

        var utcNow = DateTime.UtcNow;
        var allActiveHolds = _roomInventoryHoldRepository != null
            ? await _roomInventoryHoldRepository.GetListAsync(h =>
                hotelIds.Contains(h.HotelId) &&
                h.Status == RoomInventoryHoldStatus.Active &&
                h.ExpiresAtUtc > utcNow &&
                h.CheckInDate < stayWindow.CheckOutDate &&
                h.CheckOutDate > stayWindow.CheckInDate)
            : new List<RoomInventoryHold>();
        var viewerUserId = CurrentUser.IsAuthenticated ? CurrentUser.Id : null;

        var allMasterRatePlans = await _ratePlanRepository.GetListAsync(rp =>
            (rp.TenantId.HasValue && tenantIds.Contains(rp.TenantId.Value)) ||
            (includeHostRatePlans && !rp.TenantId.HasValue));

        var allHotelRatePlans = await _hotelRatePlanRepository.GetListAsync(hp => hotelIds.Contains(hp.HotelId));
        var allPriceOverrides = await _priceOverrideRepository.GetListAsync(o =>
            hotelIds.Contains(o.HotelId) &&
            o.StartDate <= stayWindow.CheckOutDate &&
            o.EndDate >= stayWindow.CheckInDate);

        // RM-033 + RM-036: Batch query real visible reviews (Zero N+1)
        var reviewStatsByHotel = new Dictionary<Guid, (double AverageScore, int Count)>();
        if (_reviewRepository != null && hotelIds.Count > 0)
        {
            var visibleReviews = await _reviewRepository.GetListAsync(r =>
                hotelIds.Contains(r.HotelId) && !r.IsHidden);

            foreach (var grp in visibleReviews.GroupBy(r => r.HotelId))
            {
                var count = grp.Count();
                if (count > 0)
                {
                    var avg = Math.Round(grp.Average(r => r.OverallScore), 1, MidpointRounding.AwayFromZero);
                    reviewStatsByHotel[grp.Key] = (avg, count);
                }
            }
        }

        var imagesByHotel = allHotelImages.GroupBy(img => img.HotelId).ToDictionary(g => g.Key, g => g.ToList());
        var thumbnailByHotel = imagesByHotel.ToDictionary(
            kv => kv.Key,
            kv => kv.Value
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.SortOrder)
                .ThenBy(i => i.CreationTime)
                .First().Url);
        var roomTypesByHotel = allRoomTypes.GroupBy(rt => rt.HotelId).ToDictionary(g => g.Key, g => g.ToList());
        var roomsByHotel = allRooms.GroupBy(r => r.HotelId).ToDictionary(g => g.Key, g => g.ToList());
        var closuresByHotel = allClosures.GroupBy(c => c.HotelId).ToDictionary(g => g.Key, g => g.ToList());
        var bookingsByHotel = allActiveBookings.GroupBy(b => b.HotelId).ToDictionary(g => g.Key, g => g.ToList());
        var bookingHotelMap = allActiveBookings.ToDictionary(b => b.Id, b => b.HotelId);
        var assignmentsByHotel = allActiveAssignments
            .Where(a => bookingHotelMap.ContainsKey(a.BookingId))
            .GroupBy(a => bookingHotelMap[a.BookingId])
            .ToDictionary(g => g.Key, g => g.ToList());
        var hotelPlansByHotel = allHotelRatePlans.GroupBy(hp => hp.HotelId).ToDictionary(g => g.Key, g => g.ToList());
        var overridesByHotel = allPriceOverrides.GroupBy(o => o.HotelId).ToDictionary(g => g.Key, g => g.ToList());
        var holdsByHotel = allActiveHolds.GroupBy(h => h.HotelId).ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<PublicHotelSummaryDto>(hotels.Count);

        foreach (var hotel in hotels)
        {
            var rtList = roomTypesByHotel.GetValueOrDefault(hotel.Id) ?? new List<RoomType>();
            var hotelRooms = roomsByHotel.GetValueOrDefault(hotel.Id) ?? new List<Room>();
            var hotelClosures = closuresByHotel.GetValueOrDefault(hotel.Id) ?? new List<RoomClosure>();
            var hotelBookings = bookingsByHotel.GetValueOrDefault(hotel.Id) ?? new List<Booking>();
            var hotelAssignments = assignmentsByHotel.GetValueOrDefault(hotel.Id) ?? new List<RoomAssignment>();
            var hotelPlans = hotelPlansByHotel.GetValueOrDefault(hotel.Id) ?? new List<HotelRatePlan>();
            var hotelOverrides = overridesByHotel.GetValueOrDefault(hotel.Id) ?? new List<RoomPriceOverride>();
            var hotelHolds = holdsByHotel.GetValueOrDefault(hotel.Id) ?? new List<RoomInventoryHold>();

            var allQuotes = new List<PublicRatePlanQuoteResult>();
            var quotedRoomPairs = new List<(RoomType RoomType, PublicRatePlanQuoteResult Quote)>();
            var roomPreviews = new List<PublicHotelRoomPreviewDto>();
            var availableRoomCount = 0;
            var totalAvailableCapacity = 0;
            var hasUnblockedPositiveQuoteOnAvailableRoom = false;

            foreach (var rt in rtList)
            {
                var rtRooms = hotelRooms.Where(r => r.RoomTypeId == rt.Id).ToList();
                var ownHoldId = viewerUserId.HasValue
                    ? hotelHolds.FirstOrDefault(h =>
                        h.UserId == viewerUserId.Value &&
                        h.RoomTypeId == rt.Id &&
                        h.CheckInDate.Date == stayWindow.CheckInDate.Date &&
                        h.CheckOutDate.Date == stayWindow.CheckOutDate.Date)?.Id
                    : null;
                var availability = _discoveryDomainService.CalculateAvailableRoomCount(
                    rt,
                    stayWindow,
                    rtRooms,
                    hotelClosures,
                    hotelBookings,
                    hotelAssignments,
                    hotelHolds,
                    ownHoldId,
                    utcNow);

                var quotes = _discoveryDomainService.BuildRatePlanQuotes(
                    hotel.TenantId,
                    rt,
                    availability,
                    stayWindow,
                    allMasterRatePlans,
                    hotelPlans,
                    hotelOverrides);

                // RM-031 Q1: Chỉ tính phòng trống & giá khởi điểm từ các hạng phòng có gói giá mở bán tường minh.
                if (quotes.Count == 0)
                {
                    continue;
                }

                if (availability.IsCapacitySufficient && availability.AvailableRoomCount > 0)
                {
                    availableRoomCount += availability.AvailableRoomCount;
                    totalAvailableCapacity += availability.AvailableRoomCount * rt.MaxOccupancy;

                    if (quotes.Any(q => !q.IsBlockedByCta && !q.IsBlockedByCtd && q.AverageNightlyPrice > 0m))
                    {
                        hasUnblockedPositiveQuoteOnAvailableRoom = true;
                    }
                }

                allQuotes.AddRange(quotes);
                foreach (var q in quotes)
                {
                    quotedRoomPairs.Add((rt, q));
                }

                var bedTypes = rtRooms
                    .Where(r => r.IsActive && !string.IsNullOrWhiteSpace(r.BedType))
                    .Select(r => r.BedType!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(2)
                    .ToList();

                roomPreviews.Add(new PublicHotelRoomPreviewDto
                {
                    RoomTypeId = rt.Id,
                    RoomTypeName = rt.Name,
                    BedTypeSummary = bedTypes.Count > 0 ? string.Join(" / ", bedTypes) : null,
                    MaxOccupancy = rt.MaxOccupancy,
                    SizeSquareMeters = rt.SizeSquareMeters,
                    AvailableRoomCount = availability.AvailableRoomCount,
                    StartingNightlyPrice = _discoveryDomainService.ComputeStartingNightlyPrice(quotes)
                });
            }

            var bestPair = quotedRoomPairs
                .Where(p => p.Quote.IsAvailableForSelection && p.Quote.AverageNightlyPrice > 0m)
                .OrderBy(p => p.Quote.AverageNightlyPrice)
                .ThenBy(p => p.Quote.TotalPayableAmount)
                .FirstOrDefault();

            if (bestPair.Quote == null)
            {
                bestPair = quotedRoomPairs
                    .Where(p => p.Quote.AverageNightlyPrice > 0m)
                    .OrderBy(p => p.Quote.AverageNightlyPrice)
                    .ThenBy(p => p.Quote.TotalPayableAmount)
                    .FirstOrDefault();
            }

            var startingPrice = bestPair.Quote?.AverageNightlyPrice
                ?? _discoveryDomainService.ComputeStartingNightlyPrice(allQuotes);
            var startingTotalStayPrice = bestPair.Quote?.TotalPayableAmount;
            var cheapestRoomTypeName = bestPair.RoomType?.Name;
            var isTaxAndFeeIncluded = bestPair.Quote?.IsTaxAndFeeIncluded ?? true;

            var hasBookableRooms =
                availableRoomCount >= stayWindow.Rooms &&
                totalAvailableCapacity >= stayWindow.Guests &&
                hasUnblockedPositiveQuoteOnAvailableRoom;
            var description = hotel.GetProperty<string>("Description");
            var amenitiesJson = hotel.GetProperty<string>("AmenitiesJson");
            var fullAmenities = _discoveryDomainService.ParseAmenitiesJson(amenitiesJson);
            var hasReviewStats = reviewStatsByHotel.TryGetValue(hotel.Id, out var revStats);

            var topRoomPreviews = roomPreviews
                .OrderByDescending(rp => rp.AvailableRoomCount > 0)
                .ThenBy(rp => rp.StartingNightlyPrice ?? decimal.MaxValue)
                .ThenBy(rp => rp.RoomTypeName, StringComparer.OrdinalIgnoreCase)
                .Take(3)
                .ToList();

            result.Add(new PublicHotelSummaryDto
            {
                Id = hotel.Id,
                Name = hotel.Name,
                Code = hotel.Code,
                City = hotel.City,
                Address = hotel.Address,
                StarRating = hotel.StarRating,
                ThumbnailUrl = thumbnailByHotel.GetValueOrDefault(hotel.Id),
                PhotoCount = imagesByHotel.GetValueOrDefault(hotel.Id)?.Count ?? 0,
                ShortDescription = _discoveryDomainService.BuildShortDescription(description),
                Amenities = fullAmenities,
                RoomTypeCount = rtList.Count,
                AvailableRoomCount = availableRoomCount,
                CheapestRoomTypeName = cheapestRoomTypeName,
                StartingNightlyPrice = startingPrice,
                StartingTotalStayPrice = startingTotalStayPrice,
                IsTaxAndFeeIncluded = isTaxAndFeeIncluded,
                HasBookableRooms = hasBookableRooms,
                HasFreeCancellation = allQuotes.Any(q => q.IsRefundable),
                HasBreakfastIncluded = allQuotes.Any(q => q.IncludesBreakfast),
                HasPayAtHotel = allQuotes.Any(q => q.PaymentPolicy == PublicRatePaymentPolicy.PayAtHotel),
                ReviewScore = hasReviewStats ? revStats.AverageScore : null,
                ReviewCount = hasReviewStats ? revStats.Count : 0,
                RoomPreviews = topRoomPreviews
            });
        }

        return result;
    }

    private static IEnumerable<PublicHotelSummaryDto> ApplySorting(
        IEnumerable<PublicHotelSummaryDto> source,
        PublicHotelSortBy sortBy)
    {
        return sortBy switch
        {
            PublicHotelSortBy.PriceAsc => source
                .OrderByDescending(h => h.StartingNightlyPrice.HasValue)
                .ThenBy(h => h.StartingNightlyPrice ?? decimal.MaxValue)
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase),

            PublicHotelSortBy.PriceDesc => source
                .OrderByDescending(h => h.StartingNightlyPrice.HasValue)
                .ThenByDescending(h => h.StartingNightlyPrice ?? 0m)
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase),

            PublicHotelSortBy.StarRatingDesc => source
                .OrderByDescending(h => h.StarRating)
                .ThenByDescending(h => h.StartingNightlyPrice.HasValue)
                .ThenBy(h => h.StartingNightlyPrice ?? decimal.MaxValue)
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase),

            PublicHotelSortBy.ReviewScoreDesc => source
                .OrderByDescending(h => h.ReviewCount > 0)
                .ThenByDescending(h => h.ReviewScore ?? 0d)
                .ThenByDescending(h => h.ReviewCount)
                .ThenByDescending(h => h.StarRating)
                .ThenBy(h => h.StartingNightlyPrice ?? decimal.MaxValue)
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase),

            _ => source
                .OrderByDescending(h => h.HasBookableRooms)
                .ThenByDescending(h => h.StarRating)
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
        };
    }

    private static List<string> ExtractSortedCities(IEnumerable<Hotel> hotels)
    {
        return hotels
            .Where(h => !string.IsNullOrWhiteSpace(h.City))
            .Select(h => h.City.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static PublicRatePlanQuoteDto MapQuoteDto(PublicRatePlanQuoteResult q)
    {
        return new PublicRatePlanQuoteDto
        {
            RatePlanId = q.RatePlanId,
            RatePlanName = q.RatePlanName,
            RatePlanCode = q.RatePlanCode,
            Description = q.Description,
            IsStandardBaseRate = q.IsStandardBaseRate,
            IsRefundable = q.IsRefundable,
            IncludesBreakfast = q.IncludesBreakfast,
            BreakfastGuestCount = q.BreakfastGuestCount,
            CancellationCutoffHours = q.CancellationCutoffHours,
            PaymentPolicy = q.PaymentPolicy,
            AverageNightlyPrice = q.AverageNightlyPrice,
            MinNightlyPrice = q.MinNightlyPrice,
            MaxNightlyPrice = q.MaxNightlyPrice,
            HasVaryingNightlyPrices = q.HasVaryingNightlyPrices,
            DailyPrices = q.DailyPrices.Select(dp => new PublicDailyPriceDto
            {
                Date = dp.Date,
                Price = dp.Price
            }).ToList(),
            PerRoomStayPrice = q.PerRoomStayPrice,
            TotalStayPrice = q.TotalStayPrice,
            IsTaxAndFeeIncluded = q.IsTaxAndFeeIncluded,
            TaxAndFeeAmount = q.TaxAndFeeAmount,
            TotalPayableAmount = q.TotalPayableAmount,
            Nights = q.Nights,
            RoomsCount = q.RoomsCount,
            MinNights = q.MinNights,
            MaxNights = q.MaxNights,
            IsBlockedByCta = q.IsBlockedByCta,
            IsBlockedByCtd = q.IsBlockedByCtd,
            IsAvailableForSelection = q.IsAvailableForSelection,
            UnavailableReason = q.UnavailableReason
        };
    }

    private static string FormatTimeSpan(TimeSpan time)
    {
        return $"{time.Hours:00}:{time.Minutes:00}";
    }
}
