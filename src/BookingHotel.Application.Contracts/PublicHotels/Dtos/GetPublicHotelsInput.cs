using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.PublicHotels.Dtos;

public class GetPublicHotelsInput : PagedResultRequestDto
{
    public GetPublicHotelsInput()
    {
        MaxResultCount = 9;
    }

    [StringLength(100)]
    public string? Keyword { get; set; }

    [StringLength(100)]
    public string? City { get; set; }

    [Range(1, 5)]
    public int? MinStarRating { get; set; }

    [Range(1, 5)]
    public int? MaxStarRating { get; set; }

    public List<int>? StarRatings { get; set; }

    public List<string>? Amenities { get; set; }

    public bool? FreeCancellationOnly { get; set; }

    public bool? BreakfastIncludedOnly { get; set; }

    public bool? PayAtHotelOnly { get; set; }

    public List<Guid>? HotelIds { get; set; }

    [Range(0, 1_000_000_000)]
    public decimal? MinPrice { get; set; }

    [Range(0, 1_000_000_000)]
    public decimal? MaxPrice { get; set; }

    public DateTime? CheckInDate { get; set; }

    public DateTime? CheckOutDate { get; set; }

    [Range(1, 20)]
    public int? Guests { get; set; }

    [Range(1, 10)]
    public int? Rooms { get; set; }

    public PublicHotelSortBy SortBy { get; set; } = PublicHotelSortBy.Default;
}
