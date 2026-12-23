using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;
using BookingHotel.Rooms;

namespace BookingHotel.Frontdesk;

public class GetFrontdeskRoomRackInputDto
{
    [Required]
    public Guid HotelId { get; set; }
    public int? Floor { get; set; }
    public Guid? RoomTypeId { get; set; }
    public FrontdeskRoomRackStatus? RackStatus { get; set; }
    [StringLength(128)]
    public string? Search { get; set; }
}

public class FrontdeskRoomBookingSummaryDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string GuestFullName { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DepositAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public int RoomsCount { get; set; } = 1;
    public int GuestCount { get; set; }
    public bool IsIdentityVerified { get; set; }
}

public class FrontdeskRoomRackItemDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public string? Building { get; set; }
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int MaxOccupancy { get; set; }
    public double SizeSquareMeters { get; set; }
    public string? BedType { get; set; }
    public string? Description { get; set; }
    public FrontdeskRoomRackStatus RackStatus { get; set; }
    public RoomOccupancyStatus OccupancyStatus { get; set; }
    public RoomOperationalStatus OperationalStatus { get; set; }
    public bool IsReadyForCheckIn { get; set; }
    public string? UnavailableReason { get; set; }
    public FrontdeskRoomBookingSummaryDto? CurrentBooking { get; set; }
}

public class FrontdeskRoomRackDto
{
    public Guid HotelId { get; set; }
    public int TotalRooms { get; set; }
    public int ReadyCount { get; set; }
    public int ReservedCount { get; set; }
    public int OccupiedCount { get; set; }
    public int NotReadyCount { get; set; }
    public int UnavailableCount { get; set; }
    public List<int> Floors { get; set; } = new();
    public List<FrontdeskRoomRackItemDto> Rooms { get; set; } = new();
}

public class FrontdeskEmergencyCloseRoomInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid RoomId { get; set; }

    [Required]
    [StringLength(512)]
    public string Reason { get; set; } = string.Empty;

    [Required]
    [StringLength(1000)]
    public string IncidentDescription { get; set; } = string.Empty;

    public DateTime? EstimatedRecoveryTime { get; set; }

    /// <summary>
    /// Tùy chọn: nếu phòng đang có khách ở / đặt trước, Lễ tân có thể chuyển khách ngay sang phòng trống này.
    /// </summary>
    public Guid? AlternativeRoomId { get; set; }
}

public class FrontdeskEmergencyCloseRoomResultDto
{
    public Guid ClosureId { get; set; }
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int AffectedBookingsCount { get; set; }
    public bool ReassignedImmediately { get; set; }
    public string? ReassignedToRoomNumber { get; set; }
    public string? ReassignedBookingCode { get; set; }
    public bool IsCustomerNotified { get; set; }
}

public class FrontdeskReopenRoomInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid RoomId { get; set; }

    [StringLength(500)]
    public string? RecoveryNote { get; set; }
}

public class FrontdeskReopenRoomResultDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int ResolvedClosuresCount { get; set; }
    public FrontdeskRoomRackStatus RackStatus { get; set; }
}
