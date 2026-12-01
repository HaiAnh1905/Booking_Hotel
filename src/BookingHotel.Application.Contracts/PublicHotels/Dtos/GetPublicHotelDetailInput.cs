using System;
using System.ComponentModel.DataAnnotations;

namespace BookingHotel.PublicHotels.Dtos;

public class GetPublicHotelDetailInput
{
    public DateTime? CheckInDate { get; set; }

    public DateTime? CheckOutDate { get; set; }

    [Range(1, 20)]
    public int? Guests { get; set; }

    [Range(1, 10)]
    public int? Rooms { get; set; }
}
