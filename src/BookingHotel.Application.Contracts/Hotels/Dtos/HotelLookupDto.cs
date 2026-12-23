using System;

namespace BookingHotel.Hotels.Dtos;

public class HotelLookupDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public HotelStatus Status { get; set; }
}
