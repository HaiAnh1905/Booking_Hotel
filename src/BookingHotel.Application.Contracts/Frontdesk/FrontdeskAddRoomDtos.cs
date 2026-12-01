using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;
using BookingHotel.Rooms;

namespace BookingHotel.Frontdesk;

public class PreviewAddRoomInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    public Guid? RoomTypeId { get; set; }

    public Guid? SelectedRatePlanId { get; set; }

    public bool UseStandardBaseRate { get; set; }

    [Required]
    public DateTime CheckInDate { get; set; }

    [Required]
    public DateTime CheckOutDate { get; set; }

    [Range(1, 10)]
    public int RoomsCount { get; set; } = 1;
}

public class AddRoomRoomTypeOptionDto
{
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public int MaxOccupancy { get; set; }
    public bool IsParentRoomType { get; set; }
    public int AvailableRoomCount { get; set; }
}

public class AddRoomPhysicalRoomOptionDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public HousekeepingStatus HousekeepingStatus { get; set; }
    public RoomOccupancyStatus OccupancyStatus { get; set; }
    public bool IsSelectable { get; set; }
    public string? UnavailableReasonKey { get; set; }
}

public class PreviewAddRoomResultDto
{
    public Guid ParentBookingId { get; set; }
    public string ParentBookingCode { get; set; } = string.Empty;
    public string HotelTimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
    public DateTime HotelToday { get; set; }
    public bool CanAddRoom { get; set; }
    public string? BlockReasonKey { get; set; }
    public string? BlockReasonMessage { get; set; }
    public BookingRoomAdditionMode Mode { get; set; }
    public bool IsImmediateCheckIn { get; set; }
    public bool RequiresPhysicalRoomSelection { get; set; }
    public Guid SelectedRoomTypeId { get; set; }
    public string SelectedRoomTypeName { get; set; } = string.Empty;
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public int RoomsCount { get; set; }
    public int AvailableInventoryCount { get; set; }
    public Guid? SelectedRatePlanId { get; set; }
    public string SelectedRatePlanCode { get; set; } = string.Empty;
    public string SelectedRatePlanName { get; set; } = string.Empty;
    public bool UseStandardBaseRate { get; set; }
    public List<AddRoomRoomTypeOptionDto> RoomTypeOptions { get; set; } = new();
    public List<ExtendStayRatePlanOptionDto> RatePlanOptions { get; set; } = new();
    public List<AddRoomPhysicalRoomOptionDto> PhysicalRoomOptions { get; set; } = new();
    public List<ExtendStayDailyPriceDto> DailyPrices { get; set; } = new();
    public decimal AdditionalAmount { get; set; }
    public decimal CurrentParentTotalAmount { get; set; }
    public decimal ProjectedTargetTotalAmount { get; set; }
    public decimal ProjectedTargetOutstandingAmount { get; set; }
}

public class AddRoomGuestInputDto
{
    public int RoomIndex { get; set; }

    [StringLength(200)]
    public string? GuestFullName { get; set; }

    [StringLength(200)]
    public string? GuestContactInfo { get; set; }

    [StringLength(100)]
    public string? GuestNationality { get; set; }

    public bool IsSameAsBooker { get; set; } = true;
}

public class ConfirmAddRoomInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid RoomTypeId { get; set; }

    public Guid? SelectedRatePlanId { get; set; }

    public bool UseStandardBaseRate { get; set; }

    [Required]
    public DateTime CheckInDate { get; set; }

    [Required]
    public DateTime CheckOutDate { get; set; }

    [Range(1, 10)]
    public int RoomsCount { get; set; } = 1;

    public List<Guid> SelectedRoomIds { get; set; } = new();

    public List<AddRoomGuestInputDto> RoomGuests { get; set; } = new();

    [Range(0, double.MaxValue)]
    public decimal ExpectedAdditionalAmount { get; set; }

    public bool GuestAgreedToNewCharges { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}

public class BookingRoomAdditionDto
{
    public Guid Id { get; set; }
    public Guid ParentBookingId { get; set; }
    public Guid? LinkedBookingId { get; set; }
    public string? LinkedBookingCode { get; set; }
    public BookingRoomAdditionMode Mode { get; set; }
    public Guid RoomTypeId { get; set; }
    public string RoomTypeNameSnapshot { get; set; } = string.Empty;
    public string RatePlanCodeSnapshot { get; set; } = string.Empty;
    public string RatePlanNameSnapshot { get; set; } = string.Empty;
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public int AddedRoomsCount { get; set; }
    public string? AssignedRoomNumbersSnapshot { get; set; }
    public decimal AdditionalAmount { get; set; }
    public string? Notes { get; set; }
    public string? ProcessedByUserName { get; set; }
    public DateTime CreationTime { get; set; }
}

public class LinkedStayBookingSummaryDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public bool IsParent { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public int RoomsCount { get; set; }
    public string? AssignedRoomNumbers { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
}

public class ConfirmAddRoomResultDto
{
    public BookingRoomAdditionMode Mode { get; set; }
    public BookingRoomAdditionDto AdditionRecord { get; set; } = new();
    public FrontdeskReservationDetailDto ParentBooking { get; set; } = new();
    public FrontdeskReservationDetailDto? LinkedBooking { get; set; }
}
