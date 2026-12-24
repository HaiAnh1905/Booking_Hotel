using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.PublicHotels.Dtos;

public class PublicHotelImageDto
{
    public Guid Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? Caption { get; set; }
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
}

public class PublicHotelRoomPreviewDto
{
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public string? BedTypeSummary { get; set; }
    public int MaxOccupancy { get; set; }
    public double SizeSquareMeters { get; set; }
    public int AvailableRoomCount { get; set; }
    public decimal? StartingNightlyPrice { get; set; }
}

public class PublicHotelSummaryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public int StarRating { get; set; }
    public string? ThumbnailUrl { get; set; }
    public int PhotoCount { get; set; }
    public string? ShortDescription { get; set; }
    public List<string> Amenities { get; set; } = new();
    public int RoomTypeCount { get; set; }
    public int AvailableRoomCount { get; set; }
    public string? CheapestRoomTypeName { get; set; }
    public decimal? StartingNightlyPrice { get; set; }
    public decimal? StartingTotalStayPrice { get; set; }
    public bool IsTaxAndFeeIncluded { get; set; } = true;
    public bool HasBookableRooms { get; set; }
    public bool HasFreeCancellation { get; set; }
    public bool HasBreakfastIncluded { get; set; }
    public bool HasPayAtHotel { get; set; }
    public double? ReviewScore { get; set; }
    public int ReviewCount { get; set; }
    public List<PublicHotelRoomPreviewDto> RoomPreviews { get; set; } = new();
}

public class PublicPopularDestinationDto
{
    public string City { get; set; } = string.Empty;
    public int HotelCount { get; set; }
    public decimal? StartingNightlyPrice { get; set; }
    public string? ThumbnailUrl { get; set; }
}

public class PublicFeaturedHotelsDto
{
    public List<PublicHotelSummaryDto> Hotels { get; set; } = new();
    public List<PublicPopularDestinationDto> PopularDestinations { get; set; } = new();
    public int TotalActiveHotelsCount { get; set; }
    public int TotalCitiesCount { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
}

public class PublicHotelListResultDto : PagedResultDto<PublicHotelSummaryDto>
{
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public int Guests { get; set; }
    public int Rooms { get; set; } = 1;
    public List<string> AvailableCities { get; set; } = new();
    public List<string> AvailableAmenities { get; set; } = new();
    public Dictionary<int, int> StarFacetCounts { get; set; } = new();
}

public class PublicHotelDetailDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int StarRating { get; set; }
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string StandardCheckInTime { get; set; } = "14:00";
    public string StandardCheckOutTime { get; set; } = "12:00";
    public string? Description { get; set; }
    public List<string> Amenities { get; set; } = new();
    public string? HouseRules { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public int Guests { get; set; }
    public int Rooms { get; set; } = 1;
    public decimal? StartingNightlyPrice { get; set; }
    public int TotalAvailableRoomCount { get; set; }
    public string? ThumbnailUrl { get; set; }
    public List<PublicHotelImageDto> Images { get; set; } = new();
    public List<PublicRoomTypeDetailDto> RoomTypes { get; set; } = new();
}

public class PublicRoomTypeDetailDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double SizeSquareMeters { get; set; }
    public int StandardOccupancy { get; set; }
    public int MaxOccupancy { get; set; }
    public List<string> Amenities { get; set; } = new();
    public int TotalActiveRoomCount { get; set; }
    public int AvailableRoomCount { get; set; }
    public bool IsCapacitySufficient { get; set; }
    public decimal? StartingNightlyPrice { get; set; }
    public List<PublicRatePlanQuoteDto> RatePlans { get; set; } = new();
}

public class PublicDailyPriceDto
{
    public DateTime Date { get; set; }
    public decimal Price { get; set; }
}

public class PublicRatePlanQuoteDto
{
    public Guid? RatePlanId { get; set; }
    public string RatePlanName { get; set; } = string.Empty;
    public string RatePlanCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsStandardBaseRate { get; set; }
    public bool IsRefundable { get; set; }
    public bool IncludesBreakfast { get; set; }
    public int BreakfastGuestCount { get; set; }
    public int CancellationCutoffHours { get; set; }
    public PublicRatePaymentPolicy PaymentPolicy { get; set; } = PublicRatePaymentPolicy.PayAtHotel;
    public decimal AverageNightlyPrice { get; set; }
    public decimal MinNightlyPrice { get; set; }
    public decimal MaxNightlyPrice { get; set; }
    public bool HasVaryingNightlyPrices { get; set; }
    public List<PublicDailyPriceDto> DailyPrices { get; set; } = new();
    public decimal PerRoomStayPrice { get; set; }
    public decimal TotalStayPrice { get; set; }
    public bool IsTaxAndFeeIncluded { get; set; } = true;
    public decimal TaxAndFeeAmount { get; set; }
    public decimal TotalPayableAmount { get; set; }
    public int Nights { get; set; }
    public int RoomsCount { get; set; } = 1;
    public int? MinNights { get; set; }
    public int? MaxNights { get; set; }
    public bool IsBlockedByCta { get; set; }
    public bool IsBlockedByCtd { get; set; }
    public bool IsAvailableForSelection { get; set; }
    public PublicRateUnavailableReason UnavailableReason { get; set; }
}

public class VerifyPublicRateSelectionInput : GetPublicHotelDetailInput
{
    public Guid RoomTypeId { get; set; }
    public Guid? RatePlanId { get; set; }
}

public class PublicRateSelectionVerificationDto
{
    public bool IsValid { get; set; }
    public PublicRateUnavailableReason UnavailableReason { get; set; }
    public Guid HotelId { get; set; }
    public string HotelName { get; set; } = string.Empty;
    public int HotelStarRating { get; set; }
    public string HotelAddress { get; set; } = string.Empty;
    public string HotelCity { get; set; } = string.Empty;
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public double SizeSquareMeters { get; set; }
    public int StandardOccupancy { get; set; }
    public int MaxOccupancy { get; set; }
    public int AvailableRoomCount { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public int Guests { get; set; }
    public int Rooms { get; set; }
    public PublicRatePlanQuoteDto? VerifiedQuote { get; set; }
}
