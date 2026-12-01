using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;
using BookingHotel.Payments;
using BookingHotel.Rooms;

namespace BookingHotel.Frontdesk;

public class GetRoomTimelineInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public DateTime FromDate { get; set; }

    [Required]
    public DateTime ToDate { get; set; }

    public Guid? RoomTypeId { get; set; }

    public int? Floor { get; set; }

    [StringLength(128)]
    public string? Keyword { get; set; }

    public bool? IncludeCompleted { get; set; }

    public bool IncludePendingUnassigned { get; set; }
}

public class RoomTimelineRoomTypeOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class RoomTimelineSummaryDto
{
    public int TotalRooms { get; set; }
    public int ActiveBookingsInRange { get; set; }
    public int UnassignedBookingsCount { get; set; }
    public int PartiallyAssignedBookingsCount { get; set; }
    public int BufferWarningCount { get; set; }
    public int ClosureCount { get; set; }
}

public class RoomTimelineAssignmentBarDto
{
    public Guid AssignmentId { get; set; }
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string GuestFullName { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public Guid? RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public BookingStatus BookingStatus { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public RoomAssignmentStatus RoomAssignmentStatus { get; set; }
    public int RoomsCount { get; set; } = 1;
    public int AssignedRoomsCount { get; set; }
    public List<Guid> AssignedRoomIds { get; set; } = new();
    public List<string> AssignedRoomNumbers { get; set; } = new();
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public DateTime PlannedCheckInDateTime { get; set; }
    public DateTime PlannedCheckOutDateTime { get; set; }
    public bool IsActive { get; set; }
    public bool IsHistoricalCompleted { get; set; }
    public bool IsEarlyCheckIn { get; set; }
    public bool HasClosureConflict { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalPaidAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
}

public class RoomTimelineClosureBlockDto
{
    public Guid ClosureId { get; set; }
    public RoomClosureType ClosureType { get; set; }
    public RoomClosureStatus Status { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class RoomTimelineTurnoverGapDto
{
    public Guid PreviousBookingId { get; set; }
    public string PreviousBookingCode { get; set; } = string.Empty;
    public DateTime PreviousCheckOutDateTime { get; set; }
    public Guid NextBookingId { get; set; }
    public string NextBookingCode { get; set; } = string.Empty;
    public DateTime NextCheckInDateTime { get; set; }
    public int GapMinutes { get; set; }
    public int RequiredBufferMinutes { get; set; }
    public TimelineTurnoverStatus Status { get; set; }
}

public class RoomTimelineRowDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public string? Building { get; set; }
    public Guid RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public FrontdeskRoomRackStatus RackStatus { get; set; }
    public RoomOccupancyStatus OccupancyStatus { get; set; }
    public RoomOperationalStatus OperationalStatus { get; set; }
    public HousekeepingStatus HousekeepingStatus { get; set; }
    public List<RoomTimelineAssignmentBarDto> Assignments { get; set; } = new();
    public List<RoomTimelineClosureBlockDto> Closures { get; set; } = new();
    public List<RoomTimelineTurnoverGapDto> TurnoverGaps { get; set; } = new();
}

public class RoomTimelineUnassignedBookingDto
{
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public string GuestFullName { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public Guid? RoomTypeId { get; set; }
    public string RoomTypeName { get; set; } = string.Empty;
    public int RoomsCount { get; set; } = 1;
    public int AssignedRoomsCount { get; set; }
    public List<Guid> AssignedRoomIds { get; set; } = new();
    public List<string> AssignedRoomNumbers { get; set; } = new();
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public DateTime PlannedCheckInDateTime { get; set; }
    public DateTime PlannedCheckOutDateTime { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public RoomAssignmentStatus RoomAssignmentStatus { get; set; }
}

public class RoomTimelineDto
{
    public Guid HotelId { get; set; }
    public string HotelName { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
    public TimeSpan StandardCheckInTime { get; set; }
    public TimeSpan StandardCheckOutTime { get; set; }
    public int TurnoverBufferMinutes { get; set; }
    public int StandardGapMinutes { get; set; }
    public bool CanEditTurnoverBuffer { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public DateTime HotelToday { get; set; }
    public List<RoomTimelineRoomTypeOptionDto> RoomTypes { get; set; } = new();
    public List<int> Floors { get; set; } = new();
    public RoomTimelineSummaryDto Summary { get; set; } = new();
    public List<RoomTimelineRowDto> Rooms { get; set; } = new();
    public List<RoomTimelineUnassignedBookingDto> UnassignedBookings { get; set; } = new();
}

public class CheckTimelineTimeConflictInputDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid BookingId { get; set; }

    public Guid? RoomId { get; set; }

    public DateTime? ProposedCheckInDateTime { get; set; }

    public DateTime? ProposedCheckOutDateTime { get; set; }
}

public class TimelineBookingConflictItemDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid ConflictingBookingId { get; set; }
    public string ConflictingBookingCode { get; set; } = string.Empty;
    public string ConflictingGuestName { get; set; } = string.Empty;
    public string ConflictingGuestPhone { get; set; } = string.Empty;
    public BookingStatus ConflictingBookingStatus { get; set; }
    public DateTime ConflictingCheckInDateTime { get; set; }
    public DateTime ConflictingCheckOutDateTime { get; set; }
    public string Direction { get; set; } = "Next";
    public int GapMinutes { get; set; }
    public int ShortfallMinutes { get; set; }
    public TimelineTurnoverStatus TurnoverStatus { get; set; }
    public bool CanReassignConflictingBooking { get; set; }
    public List<FrontdeskAvailableRoomDto> SuggestedAlternativeRooms { get; set; } = new();
}

public class TimelineClosureConflictItemDto
{
    public Guid RoomId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public Guid ClosureId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class CheckTimelineTimeConflictResultDto
{
    public bool CanAccommodate { get; set; }
    public int TurnoverBufferMinutes { get; set; }
    public DateTime CurrentCheckInDateTime { get; set; }
    public DateTime CurrentCheckOutDateTime { get; set; }
    public DateTime ProposedCheckInDateTime { get; set; }
    public DateTime ProposedCheckOutDateTime { get; set; }
    public List<TimelineBookingConflictItemDto> BookingConflicts { get; set; } = new();
    public List<TimelineClosureConflictItemDto> ClosureConflicts { get; set; } = new();
}

public class UpdateHotelTurnoverBufferDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Range(0, 240)]
    public int TurnoverBufferMinutes { get; set; }

    public bool ConfirmExceedStandardGap { get; set; }
}

public class HotelTurnoverBufferResultDto
{
    public Guid HotelId { get; set; }
    public int TurnoverBufferMinutes { get; set; }
    public TimeSpan StandardCheckInTime { get; set; }
    public TimeSpan StandardCheckOutTime { get; set; }
    public int StandardGapMinutes { get; set; }
    public bool ExceedsStandardGap { get; set; }
}
