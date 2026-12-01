using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.PublicHotels.Dtos;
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
        PublicHotelDiscoveryDomainService discoveryDomainService)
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
    }

    public async Task<PublicFeaturedHotelsDto> GetFeaturedAsync(int maxCount = 6)
    {
        var takeCount = Math.Clamp(maxCount, 1, 12);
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
                    TotalActiveHotelsCount = 0,
                    TotalCitiesCount = 0,
                    CheckInDate = stayWindow.CheckInDate,
                    CheckOutDate = stayWindow.CheckOutDate,
                    Nights = stayWindow.Nights
                };
            }

            var summaries = await BuildHotelSummariesAsync(operatingHotels, stayWindow);
            var hotelCreationLookup = operatingHotels.ToDictionary(h => h.Id, h => h.CreationTime);

            var featured = summaries
                .OrderByDescending(h => h.StarRating)
                .ThenByDescending(h => h.HasBookableRooms)
                .ThenByDescending(h => hotelCreationLookup.GetValueOrDefault(h.Id))
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
                .Take(takeCount)
                .ToList();

            return new PublicFeaturedHotelsDto
            {
                Hotels = featured,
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

            IEnumerable<Hotel> candidateHotels = operatingHotels;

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

            if (input.MinStarRating.HasValue)
            {
                candidateHotels = candidateHotels.Where(h => h.StarRating >= input.MinStarRating.Value);
            }

            if (input.MaxStarRating.HasValue)
            {
                candidateHotels = candidateHotels.Where(h => h.StarRating <= input.MaxStarRating.Value);
            }

            var filteredHotels = candidateHotels.ToList();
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
                    AvailableCities = availableCities
                };
            }

            var summaries = await BuildHotelSummariesAsync(filteredHotels, stayWindow);

            IEnumerable<PublicHotelSummaryDto> priceFiltered = summaries;
            if (input.MinPrice.HasValue)
            {
                priceFiltered = priceFiltered.Where(h =>
                    h.StartingNightlyPrice.HasValue && h.StartingNightlyPrice.Value >= input.MinPrice.Value);
            }

            if (input.MaxPrice.HasValue)
            {
                priceFiltered = priceFiltered.Where(h =>
                    h.StartingNightlyPrice.HasValue && h.StartingNightlyPrice.Value <= input.MaxPrice.Value);
            }

            var sorted = ApplySorting(priceFiltered, input.SortBy).ToList();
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
                AvailableCities = availableCities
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
                (b.BookingStatus == BookingStatus.PendingConfirmation ||
                 b.BookingStatus == BookingStatus.PendingPayment ||
                 b.BookingStatus == BookingStatus.Confirmed ||
                 b.BookingStatus == BookingStatus.CheckedIn) &&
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
                var availability = _discoveryDomainService.CalculateAvailableRoomCount(
                    rt,
                    stayWindow,
                    rtRooms,
                    closures,
                    activeBookings,
                    activeAssignments);

                if (availability.IsCapacitySufficient)
                {
                    totalAvailableRoomCount += availability.AvailableRoomCount;
                }

                var quotes = _discoveryDomainService.BuildRatePlanQuotes(
                    hotel.TenantId,
                    rt,
                    availability,
                    stayWindow,
                    masterRatePlans,
                    hotelRatePlans,
                    priceOverrides);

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

        var hotels = await _hotelRepository.GetListAsync(h => h.Status == HotelStatus.Operating);

        return hotels
            .Where(h => !h.TenantId.HasValue || activeTenantIds.Contains(h.TenantId.Value))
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
            (b.BookingStatus == BookingStatus.PendingConfirmation ||
             b.BookingStatus == BookingStatus.PendingPayment ||
             b.BookingStatus == BookingStatus.Confirmed ||
             b.BookingStatus == BookingStatus.CheckedIn) &&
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

        var allMasterRatePlans = await _ratePlanRepository.GetListAsync(rp =>
            (rp.TenantId.HasValue && tenantIds.Contains(rp.TenantId.Value)) ||
            (includeHostRatePlans && !rp.TenantId.HasValue));

        var allHotelRatePlans = await _hotelRatePlanRepository.GetListAsync(hp => hotelIds.Contains(hp.HotelId));
        var allPriceOverrides = await _priceOverrideRepository.GetListAsync(o =>
            hotelIds.Contains(o.HotelId) &&
            o.StartDate <= stayWindow.CheckOutDate &&
            o.EndDate >= stayWindow.CheckInDate);

        var thumbnailByHotel = allHotelImages
            .GroupBy(img => img.HotelId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(i => i.IsPrimary)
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

            var allQuotes = new List<PublicRatePlanQuoteResult>();
            var availableRoomCount = 0;
            var totalAvailableCapacity = 0;
            var hasUnblockedPositiveQuoteOnAvailableRoom = false;

            foreach (var rt in rtList)
            {
                var rtRooms = hotelRooms.Where(r => r.RoomTypeId == rt.Id).ToList();
                var availability = _discoveryDomainService.CalculateAvailableRoomCount(
                    rt,
                    stayWindow,
                    rtRooms,
                    hotelClosures,
                    hotelBookings,
                    hotelAssignments);

                var quotes = _discoveryDomainService.BuildRatePlanQuotes(
                    hotel.TenantId,
                    rt,
                    availability,
                    stayWindow,
                    allMasterRatePlans,
                    hotelPlans,
                    hotelOverrides);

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
            }

            var startingPrice = _discoveryDomainService.ComputeStartingNightlyPrice(allQuotes);
            var hasBookableRooms =
                availableRoomCount >= stayWindow.Rooms &&
                totalAvailableCapacity >= stayWindow.Guests &&
                hasUnblockedPositiveQuoteOnAvailableRoom;
            var description = hotel.GetProperty<string>("Description");
            var amenitiesJson = hotel.GetProperty<string>("AmenitiesJson");

            result.Add(new PublicHotelSummaryDto
            {
                Id = hotel.Id,
                Name = hotel.Name,
                Code = hotel.Code,
                City = hotel.City,
                Address = hotel.Address,
                StarRating = hotel.StarRating,
                ThumbnailUrl = thumbnailByHotel.GetValueOrDefault(hotel.Id),
                ShortDescription = _discoveryDomainService.BuildShortDescription(description),
                Amenities = _discoveryDomainService.ParseAmenitiesJson(amenitiesJson).Take(5).ToList(),
                RoomTypeCount = rtList.Count,
                AvailableRoomCount = availableRoomCount,
                StartingNightlyPrice = startingPrice,
                HasBookableRooms = hasBookableRooms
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
