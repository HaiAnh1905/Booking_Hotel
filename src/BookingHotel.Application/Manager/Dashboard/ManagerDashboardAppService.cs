using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Complaints;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Payments;
using BookingHotel.Permissions;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Manager.Dashboard;

[Authorize(BookingHotelPermissions.Reports.HotelPerformance)]
public class ManagerDashboardAppService : ManagerAppServiceBase, IManagerDashboardAppService
{
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<Complaint, Guid> _complaintRepository;

    public ManagerDashboardAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<Complaint, Guid> complaintRepository)
        : base(userHotelAssignmentRepository)
    {
        _hotelRepository = hotelRepository;
        _roomRepository = roomRepository;
        _roomTypeRepository = roomTypeRepository;
        _bookingRepository = bookingRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _complaintRepository = complaintRepository;
    }

    public async Task<ManagerDashboardOverviewDto> GetKpisAsync(Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var hotel = await _hotelRepository.FindAsync(hotelId);
        var rooms = await _roomRepository.GetListAsync(r => r.HotelId == hotelId);

        // Đồng bộ 100% mô hình 2 chiều RM-010 (OccupancyStatus + OperationalStatus) khớp với ManagerRoomAppService
        var totalRooms = rooms.Count;
        var occupiedRooms = rooms.Count(r => r.OccupancyStatus == RoomOccupancyStatus.Occupied);
        var reservedRooms = rooms.Count(r => r.OccupancyStatus == RoomOccupancyStatus.Reserved);
        var availableRooms = rooms.Count(r =>
            r.OccupancyStatus == RoomOccupancyStatus.Vacant &&
            r.OperationalStatus == RoomOperationalStatus.Active &&
            r.IsActive);
        var maintenanceRooms = rooms.Count(r => r.OperationalStatus == RoomOperationalStatus.UnderMaintenance);
        var outOfServiceRooms = rooms.Count(r => r.OperationalStatus == RoomOperationalStatus.OutOfService || !r.IsActive);

        var availableInventory = Math.Max(0, totalRooms - outOfServiceRooms);
        var occupancyRate = availableInventory > 0
            ? Math.Round((double)occupiedRooms / availableInventory * 100, 1)
            : 0.0;

        var today = GetHotelToday(hotel);
        var tomorrow = today.AddDays(1);
        var startOfWeek = today.AddDays(-7);
        var startOfMonth = today.AddDays(-30);

        var bookings = await _bookingRepository.GetListAsync(b => b.HotelId == hotelId);

        var todayArrivals = bookings.Count(b => b.CheckInDate.Date == today &&
            (b.BookingStatus == BookingStatus.Confirmed || b.BookingStatus == BookingStatus.CheckedIn || b.BookingStatus == BookingStatus.PendingConfirmation));
        var todayDepartures = bookings.Count(b => b.CheckOutDate.Date == today &&
            (b.BookingStatus == BookingStatus.CheckedIn || b.BookingStatus == BookingStatus.Completed));

        // Chỉ tính doanh thu từ các đơn hợp lệ (không tính Cancelled / Rejected / NoShow)
        var validBookings = bookings
            .Where(b =>
                b.BookingStatus == BookingStatus.Confirmed ||
                b.BookingStatus == BookingStatus.CheckedIn ||
                b.BookingStatus == BookingStatus.Completed)
            .ToList();

        // Doanh thu tiền phòng thuần hôm nay: phân bổ theo từng đêm của các lưu trú đang diễn ra hôm nay
        var todayRoomRevenue = validBookings
            .Where(b => b.CheckInDate.Date <= today && b.CheckOutDate.Date > today)
            .Sum(b =>
            {
                var nights = Math.Max(1, (b.CheckOutDate.Date - b.CheckInDate.Date).Days);
                return Math.Round(b.TotalAmount / nights, 0, MidpointRounding.AwayFromZero);
            });

        // Doanh thu thực thu hôm nay: đọc giao dịch thanh toán thực (Success - Refunded) trong ngày theo múi giờ khách sạn
        var todayCollectedRevenue = 0m;
        var paymentRepo = LazyServiceProvider?.LazyGetService<IRepository<PaymentTransaction, Guid>>();
        if (paymentRepo != null)
        {
            var hotelPayments = await paymentRepo.GetListAsync(t =>
                t.HotelId == hotelId &&
                (t.Status == PaymentTransactionStatus.Succeeded || t.Status == PaymentTransactionStatus.Refunded));

            foreach (var tx in hotelPayments)
            {
                var txLocalDate = ToHotelLocalDate(tx.PaidAt ?? tx.CreationTime, hotel);
                if (txLocalDate != today)
                {
                    continue;
                }

                todayCollectedRevenue += tx.Status == PaymentTransactionStatus.Refunded
                    ? -tx.Amount
                    : tx.Amount;
            }
        }

        // Tổng doanh thu hóa đơn 7 ngày & 30 ngày: đồng bộ logic với ManagerReportAppService
        var weekRoomRevenue = validBookings
            .Where(b => b.CheckInDate.Date < tomorrow && b.CheckOutDate.Date > startOfWeek)
            .Sum(b => b.TotalAmount);

        var monthRoomRevenue = validBookings
            .Where(b => b.CheckInDate.Date < tomorrow && b.CheckOutDate.Date > startOfMonth)
            .Sum(b => b.TotalAmount);

        var actionItems = await GetActionItemsAsync(hotelId);
        var actionItemsCount = actionItems.PendingConfirmationBookings +
                               actionItems.UnassignedArrivalsToday +
                               actionItems.OverdueHousekeepingRooms +
                               actionItems.OpenComplaintsNearSla;

        return new ManagerDashboardOverviewDto
        {
            HotelId = hotelId,
            HotelName = hotel?.Name ?? string.Empty,
            HotelCode = hotel?.Code ?? string.Empty,
            TotalRooms = totalRooms,
            AvailableRooms = availableRooms,
            OccupiedRooms = occupiedRooms,
            ReservedRooms = reservedRooms,
            MaintenanceRooms = maintenanceRooms,
            OutOfServiceRooms = outOfServiceRooms,
            AvailableInventory = availableInventory,
            OccupancyRate = occupancyRate,
            TodayArrivalsCount = todayArrivals,
            TodayDeparturesCount = todayDepartures,
            ActionItemsCount = actionItemsCount,
            TodayRoomRevenue = todayRoomRevenue,
            TodayCollectedRevenue = Math.Max(0m, todayCollectedRevenue),
            WeekRoomRevenue = weekRoomRevenue,
            MonthRoomRevenue = monthRoomRevenue
        };
    }

    public async Task<List<TodayArrivalDto>> GetTodayArrivalsAsync(Guid hotelId, int maxResultCount = 10)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var hotel = await _hotelRepository.FindAsync(hotelId);
        var today = GetHotelToday(hotel);
        var defaultCheckInTime = hotel != null
            ? $"{hotel.StandardCheckInTime.Hours:00}:{hotel.StandardCheckInTime.Minutes:00}"
            : "14:00";

        var bookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == hotelId &&
            b.CheckInDate.Date == today &&
            (b.BookingStatus == BookingStatus.Confirmed || b.BookingStatus == BookingStatus.PendingConfirmation || b.BookingStatus == BookingStatus.CheckedIn));

        var pagedBookings = bookings.Take(maxResultCount).ToList();
        var bookingIds = pagedBookings.Select(b => b.Id).ToList();
        var assignments = bookingIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => bookingIds.Contains(a.BookingId) && a.IsActive)
            : new List<RoomAssignment>();
        var assignedRoomIds = assignments.Select(a => a.RoomId).Distinct().ToList();
        var rooms = assignedRoomIds.Count > 0
            ? await _roomRepository.GetListAsync(r => assignedRoomIds.Contains(r.Id))
            : new List<Room>();

        var roomTypeIds = pagedBookings
            .Where(b => b.RoomTypeId.HasValue)
            .Select(b => b.RoomTypeId!.Value)
            .Concat(assignments.Select(a => a.RoomTypeId))
            .Distinct()
            .ToList();
        var roomTypes = roomTypeIds.Count > 0
            ? await _roomTypeRepository.GetListAsync(rt => roomTypeIds.Contains(rt.Id))
            : new List<RoomType>();

        var result = new List<TodayArrivalDto>();
        foreach (var b in pagedBookings)
        {
            var bookingAssignments = assignments.Where(a => a.BookingId == b.Id).ToList();
            var assignedNumbers = bookingAssignments
                .Select(a => rooms.FirstOrDefault(r => r.Id == a.RoomId)?.RoomNumber)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct()
                .ToList();
            var roomType = roomTypes.FirstOrDefault(rt => rt.Id == b.RoomTypeId)
                ?? (bookingAssignments.Count > 0
                    ? roomTypes.FirstOrDefault(rt => rt.Id == bookingAssignments[0].RoomTypeId)
                    : null);

            result.Add(new TodayArrivalDto
            {
                BookingId = b.Id,
                BookingCode = b.BookingCode,
                GuestFullName = b.GuestFullName,
                GuestPhone = b.GuestPhone,
                RoomTypeName = roomType?.Name ?? string.Empty,
                AssignedRoomNumber = assignedNumbers.Count > 0 ? string.Join(", ", assignedNumbers) : null,
                PaymentStatus = (int)b.PaymentStatus,
                EstimatedArrivalTime = defaultCheckInTime,
                SpecialRequests = b.SpecialRequests
            });
        }

        return result;
    }

    public async Task<ManagerActionItemsDto> GetActionItemsAsync(Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var hotel = await _hotelRepository.FindAsync(hotelId);
        var today = GetHotelToday(hotel);

        var pendingConfirmation = await _bookingRepository.CountAsync(b =>
            b.HotelId == hotelId &&
            b.BookingStatus == BookingStatus.PendingConfirmation);

        var unassignedArrivals = await _bookingRepository.CountAsync(b =>
            b.HotelId == hotelId &&
            b.CheckInDate.Date == today &&
            b.RoomAssignmentStatus == RoomAssignmentStatus.Unassigned &&
            b.BookingStatus == BookingStatus.Confirmed);

        var overdueHousekeeping = await _roomRepository.CountAsync(r =>
            r.HotelId == hotelId &&
            r.IsActive &&
            r.OperationalStatus == RoomOperationalStatus.Active &&
            r.HousekeepingStatus == HousekeepingStatus.Dirty);

        var slaThreshold = Clock.Now.AddHours(12);
        var openComplaintsNearSla = await _complaintRepository.CountAsync(c =>
            c.HotelId == hotelId &&
            c.Status != ComplaintStatus.Resolved &&
            c.SlaDeadline <= slaThreshold);

        return new ManagerActionItemsDto
        {
            PendingConfirmationBookings = (int)pendingConfirmation,
            UnassignedArrivalsToday = (int)unassignedArrivals,
            OverdueHousekeepingRooms = (int)overdueHousekeeping,
            OpenComplaintsNearSla = (int)openComplaintsNearSla
        };
    }

    private DateTime GetHotelToday(Hotel? hotel)
        => ToHotelLocalDate(Clock.Now, hotel);

    private static DateTime ToHotelLocalDate(DateTime dateTime, Hotel? hotel)
    {
        var tzId = string.IsNullOrWhiteSpace(hotel?.TimeZoneId) ? "Asia/Ho_Chi_Minh" : hotel!.TimeZoneId;
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
            var utc = dateTime.Kind == DateTimeKind.Utc
                ? dateTime
                : DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
            return TimeZoneInfo.ConvertTimeFromUtc(utc, tz).Date;
        }
        catch
        {
            return dateTime.Date;
        }
    }
}
