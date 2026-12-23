using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Payments;
using BookingHotel.Permissions;
using BookingHotel.Rooms;
using BookingHotel.TenantDashboard.Dtos;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace BookingHotel.TenantDashboard;

[RemoteService(IsEnabled = false)]
[Authorize]
public class TenantDashboardAppService : ApplicationService, ITenantDashboardAppService
{
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<BookingRoomGuest, Guid> _bookingRoomGuestRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly BookingPaymentDomainService _bookingPaymentDomainService;

    public TenantDashboardAppService(
        IRepository<IdentityUser, Guid> userRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<BookingRoomGuest, Guid> bookingRoomGuestRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        BookingPaymentDomainService bookingPaymentDomainService)
    {
        _userRepository = userRepository;
        _hotelRepository = hotelRepository;
        _bookingRepository = bookingRepository;
        _roomTypeRepository = roomTypeRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _roomRepository = roomRepository;
        _bookingRoomGuestRepository = bookingRoomGuestRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _bookingPaymentDomainService = bookingPaymentDomainService;
    }

    [Authorize(BookingHotelPermissions.Reports.Consolidated)]
    public async Task<TenantDashboardOverviewDto> GetOverviewAsync(GetTenantDashboardInput input)
    {
        if (!CurrentTenant.Id.HasValue)
        {
            throw new BusinessException("BookingHotel:TenantOnlyAccess");
        }

        var now = Clock.Now;
        var startDate = (input.StartDate ?? new DateTime(now.Year, now.Month, 1)).Date;
        var endDate = (input.EndDate ?? startDate.AddMonths(1).AddDays(-1)).Date;
        if (endDate < startDate)
        {
            endDate = startDate;
        }

        var totalDays = Math.Max(1, (endDate - startDate).Days + 1);
        var endDateExclusive = endDate.AddDays(1);

        var hotelQuery = await _hotelRepository.GetQueryableAsync();
        var totalHotelCount = await AsyncExecuter.CountAsync(hotelQuery);
        var operatingCount = await AsyncExecuter.CountAsync(hotelQuery.Where(h => h.Status == HotelStatus.Operating));
        var suspendedCount = await AsyncExecuter.CountAsync(hotelQuery.Where(h =>
            h.Status == HotelStatus.ScheduledSuspended ||
            h.Status == HotelStatus.EmergencySuspended));
        // Chỉ đếm nhân sự vận hành cơ sở (HotelManager / Receptionist), loại trừ tài khoản Tenant Admin
        var staffCount = 0;
        var identityUserRepo = LazyServiceProvider?.LazyGetService<IIdentityUserRepository>();
        if (identityUserRepo != null)
        {
            var managers = await identityUserRepo.GetListByNormalizedRoleNameAsync(BookingHotelRoleConsts.HotelManager.ToUpperInvariant());
            var receptionists = await identityUserRepo.GetListByNormalizedRoleNameAsync(BookingHotelRoleConsts.Receptionist.ToUpperInvariant());
            staffCount = managers.Select(u => u.Id).Concat(receptionists.Select(u => u.Id)).Distinct().Count();
        }
        else
        {
            staffCount = (int)await _userRepository.GetCountAsync();
        }

        var hotelSnapshots = await AsyncExecuter.ToListAsync(
            hotelQuery.Select(h => new
            {
                h.Id,
                h.Name,
                h.Code,
                h.RoomCount
            }));

        var roomQuery = await _roomRepository.GetQueryableAsync();
        var roomStatsByHotel = (await AsyncExecuter.ToListAsync(
            roomQuery
                .GroupBy(r => r.HotelId)
                .Select(g => new
                {
                    HotelId = g.Key,
                    PhysicalRooms = g.Count(),
                    OosRooms = g.Count(r => r.OperationalStatus == RoomOperationalStatus.OutOfService)
                })))
            .ToDictionary(x => x.HotelId);

        var bookingQuery = await _bookingRepository.GetQueryableAsync();
        var totalBookingCount = await AsyncExecuter.CountAsync(bookingQuery);

        var periodBookings = await AsyncExecuter.ToListAsync(
            bookingQuery
                .Where(b =>
                    (b.BookingStatus == BookingStatus.Confirmed ||
                     b.BookingStatus == BookingStatus.CheckedIn ||
                     b.BookingStatus == BookingStatus.Completed) &&
                    b.CheckInDate < endDateExclusive &&
                    b.CheckOutDate > startDate)
                .Select(b => new
                {
                    b.HotelId,
                    b.CheckInDate,
                    b.CheckOutDate,
                    b.RoomsCount
                }));
        var periodBookingsByHotel = periodBookings.GroupBy(b => b.HotelId).ToDictionary(g => g.Key, g => g.ToList());

        var txQuery = await _paymentTransactionRepository.GetQueryableAsync();
        var refundedTxBookingIdsQuery = txQuery
            .Where(t => t.Status == PaymentTransactionStatus.Refunded)
            .Select(t => t.BookingId);

        var cancelRefundsByHotel = (await AsyncExecuter.ToListAsync(
            bookingQuery
                .Where(b =>
                    b.CancellationRefundStatus == BookingRefundStatus.Refunded &&
                    b.CancellationRefundDueAmount > 0m &&
                    !refundedTxBookingIdsQuery.Contains(b.Id) &&
                    (b.CancellationRefundedAt ?? b.LastModificationTime ?? b.CreationTime) >= startDate &&
                    (b.CancellationRefundedAt ?? b.LastModificationTime ?? b.CreationTime) < endDateExclusive)
                .GroupBy(b => b.HotelId)
                .Select(g => new
                {
                    HotelId = g.Key,
                    Total = g.Sum(x => x.CancellationRefundDueAmount)
                })))
            .ToDictionary(x => x.HotelId, x => x.Total);

        var earlyCheckoutRefundsByHotel = (await AsyncExecuter.ToListAsync(
            bookingQuery
                .Where(b =>
                    b.EarlyCheckOutRefundStatus == BookingRefundStatus.Refunded &&
                    b.EarlyCheckOutRefundDueAmount > 0m &&
                    !refundedTxBookingIdsQuery.Contains(b.Id) &&
                    (b.EarlyCheckOutRefundedAt ?? b.LastModificationTime ?? b.CreationTime) >= startDate &&
                    (b.EarlyCheckOutRefundedAt ?? b.LastModificationTime ?? b.CreationTime) < endDateExclusive)
                .GroupBy(b => b.HotelId)
                .Select(g => new
                {
                    HotelId = g.Key,
                    Total = g.Sum(x => x.EarlyCheckOutRefundDueAmount)
                })))
            .ToDictionary(x => x.HotelId, x => x.Total);

        var txAggregates = await AsyncExecuter.ToListAsync(
            txQuery
                .Where(t =>
                    (t.Status == PaymentTransactionStatus.Succeeded || t.Status == PaymentTransactionStatus.Refunded) &&
                    (t.PaidAt ?? t.CreationTime) >= startDate &&
                    (t.PaidAt ?? t.CreationTime) < endDateExclusive)
                .GroupBy(t => new { t.HotelId, t.Status })
                .Select(g => new
                {
                    g.Key.HotelId,
                    g.Key.Status,
                    Total = g.Sum(x => x.Amount)
                }));

        var grossCollectedByHotel = txAggregates
            .Where(x => x.Status == PaymentTransactionStatus.Succeeded)
            .ToDictionary(x => x.HotelId, x => x.Total);
        var txRefundedByHotel = txAggregates
            .Where(x => x.Status == PaymentTransactionStatus.Refunded)
            .ToDictionary(x => x.HotelId, x => x.Total);

        var branches = new List<TenantBranchMetricDto>();
        var totalAvailableNights = 0;
        var totalSoldNights = 0;
        var totalCashRevenue = 0m;

        foreach (var hotel in hotelSnapshots)
        {
            var hasRooms = roomStatsByHotel.TryGetValue(hotel.Id, out var rStat);
            var physicalRooms = hasRooms && rStat!.PhysicalRooms > 0 ? rStat.PhysicalRooms : hotel.RoomCount;
            var oosRooms = hasRooms ? rStat!.OosRooms : 0;
            var availableNights = Math.Max(0, (physicalRooms - oosRooms) * totalDays);

            var soldNights = 0;
            if (periodBookingsByHotel.TryGetValue(hotel.Id, out var hotelPeriodBookings))
            {
                foreach (var booking in hotelPeriodBookings)
                {
                    var stayStart = booking.CheckInDate.Date < startDate ? startDate : booking.CheckInDate.Date;
                    var stayEnd = booking.CheckOutDate.Date > endDateExclusive ? endDateExclusive : booking.CheckOutDate.Date;
                    var nights = Math.Max(1, (stayEnd - stayStart).Days);
                    soldNights += nights * Math.Max(1, booking.RoomsCount);
                }
            }

            var grossCollected = grossCollectedByHotel.GetValueOrDefault(hotel.Id, 0m);
            var txRefunded = txRefundedByHotel.GetValueOrDefault(hotel.Id, 0m);
            var manualCancellationRefunded = cancelRefundsByHotel.GetValueOrDefault(hotel.Id, 0m);
            var manualEarlyCheckOutRefunded = earlyCheckoutRefundsByHotel.GetValueOrDefault(hotel.Id, 0m);

            var branchCashRevenue = Math.Max(
                0m,
                grossCollected - txRefunded - manualCancellationRefunded - manualEarlyCheckOutRefunded);

            var occupancy = availableNights > 0
                ? Math.Round(Math.Min(100.0, (double)soldNights / availableNights * 100.0), 1)
                : 0.0;

            var adr = soldNights > 0 ? Math.Round(branchCashRevenue / soldNights, 0) : 0m;
            var revPar = availableNights > 0 ? Math.Round(branchCashRevenue / availableNights, 0) : 0m;

            totalAvailableNights += availableNights;
            totalSoldNights += soldNights;
            totalCashRevenue += branchCashRevenue;

            branches.Add(new TenantBranchMetricDto
            {
                HotelId = hotel.Id,
                Name = hotel.Name,
                Code = hotel.Code,
                Rooms = physicalRooms,
                OccupancyPercent = occupancy,
                MonthlyRevenue = branchCashRevenue,
                Adr = adr,
                RevPar = revPar,
                Rank = 0
            });
        }

        branches = branches
            .OrderByDescending(b => b.RevPar)
            .ThenByDescending(b => b.MonthlyRevenue)
            .ThenByDescending(b => b.OccupancyPercent)
            .ThenBy(b => b.Name)
            .ToList();

        for (var i = 0; i < branches.Count; i++)
        {
            branches[i].Rank = i + 1;
        }

        var avgOccupancy = totalAvailableNights > 0
            ? Math.Round(Math.Min(100.0, (double)totalSoldNights / totalAvailableNights * 100.0), 1)
            : 0.0;
        var avgAdr = totalSoldNights > 0 ? Math.Round(totalCashRevenue / totalSoldNights, 0) : 0m;
        var avgRevPar = totalAvailableNights > 0 ? Math.Round(totalCashRevenue / totalAvailableNights, 0) : 0m;

        return new TenantDashboardOverviewDto
        {
            ChainName = CurrentTenant.Name ?? "Booking Hotel Chain",
            TotalHotelCount = totalHotelCount,
            OperatingBranchCount = operatingCount,
            SuspendedBranchCount = suspendedCount,
            TotalStaffCount = staffCount,
            TotalBookingCount = totalBookingCount,
            MonthlyCashRevenue = totalCashRevenue,
            AverageOccupancyPercent = avgOccupancy,
            AverageRevPar = avgRevPar,
            AverageAdr = avgAdr,
            Branches = branches
        };
    }

    [Authorize(BookingHotelPermissions.Bookings.Default)]
    public async Task<PagedResultDto<TenantBookingSurveillanceDto>> GetSurveillanceBookingsAsync(GetBookingSurveillanceInput input)
    {
        if (!CurrentTenant.Id.HasValue)
        {
            throw new BusinessException("BookingHotel:TenantOnlyAccess");
        }

        var bookingQuery = await _bookingRepository.GetQueryableAsync();
        if (input.HotelId.HasValue)
        {
            bookingQuery = bookingQuery.Where(b => b.HotelId == input.HotelId.Value);
        }

        if (input.FromDate.HasValue)
        {
            var fromDate = input.FromDate.Value.Date;
            bookingQuery = bookingQuery.Where(b => b.CheckInDate >= fromDate);
        }

        if (input.ToDate.HasValue)
        {
            var toDateExclusive = input.ToDate.Value.Date.AddDays(1);
            bookingQuery = bookingQuery.Where(b => b.CheckInDate < toDateExclusive);
        }

        if (!string.IsNullOrWhiteSpace(input.Status) &&
            Enum.TryParse<BookingStatus>(input.Status.Trim(), ignoreCase: true, out var parsedStatus))
        {
            bookingQuery = bookingQuery.Where(b => b.BookingStatus == parsedStatus);
        }

        var bookings = await AsyncExecuter.ToListAsync(bookingQuery);
        if (bookings.Count == 0)
        {
            return new PagedResultDto<TenantBookingSurveillanceDto>(0, new List<TenantBookingSurveillanceDto>());
        }

        var hotelIds = bookings.Select(b => b.HotelId).Distinct().ToList();
        var roomTypeIds = bookings.Select(b => b.RoomTypeId).Distinct().ToList();
        var bookingIds = bookings.Select(b => b.Id).ToList();

        var hotels = (await _hotelRepository.GetListAsync(h => hotelIds.Contains(h.Id))).ToDictionary(h => h.Id);
        var roomTypes = (await _roomTypeRepository.GetListAsync(rt => roomTypeIds.Contains(rt.Id))).ToDictionary(rt => rt.Id);

        var activeAssignments = await _roomAssignmentRepository.GetListAsync(a => a.IsActive && bookingIds.Contains(a.BookingId));
        var roomIds = activeAssignments.Select(a => a.RoomId)
            .Distinct()
            .ToList();
        var rooms = roomIds.Count > 0
            ? (await _roomRepository.GetListAsync(r => roomIds.Contains(r.Id))).ToDictionary(r => r.Id)
            : new Dictionary<Guid, Room>();

        var assignments = activeAssignments
            .GroupBy(a => a.BookingId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var roomGuests = (await _bookingRoomGuestRepository.GetListAsync(g => bookingIds.Contains(g.BookingId)))
            .GroupBy(g => g.BookingId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.RoomIndex).ToList());

        var transactions = (await _paymentTransactionRepository.GetListAsync(t => bookingIds.Contains(t.BookingId)))
            .GroupBy(t => t.BookingId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var mapped = bookings
            .Select(b => MapSurveillanceDto(b, hotels, roomTypes, rooms, assignments, roomGuests, transactions))
            .AsEnumerable();

        if (input.HotelId.HasValue)
        {
            mapped = mapped.Where(x => x.HotelId == input.HotelId.Value);
        }

        if (input.FromDate.HasValue)
        {
            var fromDate = input.FromDate.Value.Date;
            mapped = mapped.Where(x => x.CheckInDate.Date >= fromDate);
        }

        if (input.ToDate.HasValue)
        {
            var toDate = input.ToDate.Value.Date;
            mapped = mapped.Where(x => x.CheckInDate.Date <= toDate);
        }

        if (!string.IsNullOrWhiteSpace(input.Status))
        {
            var normalizedStatus = input.Status.Trim();
            mapped = mapped.Where(x => string.Equals(x.Status, normalizedStatus, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(input.PaymentStatus))
        {
            var normalizedPayment = NormalizePaymentFilter(input.PaymentStatus);
            mapped = mapped.Where(x => string.Equals(x.PaymentStatus, normalizedPayment, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(input.Filter))
        {
            var keyword = input.Filter.Trim();
            mapped = mapped.Where(x =>
                (!string.IsNullOrEmpty(x.BookingCode) && x.BookingCode.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.CustomerName) && x.CustomerName.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.CustomerPhone) && x.CustomerPhone.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.HotelName) && x.HotelName.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.HotelCode) && x.HotelCode.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(x.RoomNumber) && x.RoomNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        }

        var filteredList = mapped
            .OrderByDescending(x => x.CreationTime)
            .ToList();

        var totalCount = filteredList.Count;
        var skipCount = Math.Max(0, input.SkipCount);
        var maxResultCount = input.MaxResultCount > 0 ? input.MaxResultCount : 100;

        var pageItems = filteredList
            .Skip(skipCount)
            .Take(maxResultCount)
            .ToList();

        return new PagedResultDto<TenantBookingSurveillanceDto>(totalCount, pageItems);
    }

    [Authorize(BookingHotelPermissions.Bookings.Default)]
    public async Task<TenantBookingSurveillanceDto> GetSurveillanceBookingDetailAsync(Guid bookingId)
    {
        if (!CurrentTenant.Id.HasValue)
        {
            throw new BusinessException("BookingHotel:TenantOnlyAccess");
        }

        var booking = await _bookingRepository.FindAsync(bookingId);
        if (booking == null)
        {
            throw new EntityNotFoundException(typeof(Booking), bookingId);
        }

        var hotels = (await _hotelRepository.GetListAsync(h => h.Id == booking.HotelId)).ToDictionary(h => h.Id);
        var roomTypes = booking.RoomTypeId.HasValue
            ? (await _roomTypeRepository.GetListAsync(rt => rt.Id == booking.RoomTypeId.Value)).ToDictionary(rt => rt.Id)
            : new Dictionary<Guid, RoomType>();
        var bookingAssignments = await _roomAssignmentRepository.GetListAsync(a => a.IsActive && a.BookingId == booking.Id);
        var roomIds = bookingAssignments.Select(a => a.RoomId).Distinct().ToList();
        var rooms = roomIds.Count > 0
            ? (await _roomRepository.GetListAsync(r => roomIds.Contains(r.Id))).ToDictionary(r => r.Id)
            : new Dictionary<Guid, Room>();
        var bookingGuests = await _bookingRoomGuestRepository.GetListAsync(g => g.BookingId == booking.Id);
        var bookingTxs = await _paymentTransactionRepository.GetListAsync(t => t.BookingId == booking.Id);

        return MapSurveillanceDto(
            booking,
            hotels,
            roomTypes,
            rooms,
            new Dictionary<Guid, List<RoomAssignment>> { [booking.Id] = bookingAssignments },
            new Dictionary<Guid, List<BookingRoomGuest>> { [booking.Id] = bookingGuests.OrderBy(g => g.RoomIndex).ToList() },
            new Dictionary<Guid, List<PaymentTransaction>> { [booking.Id] = bookingTxs });
    }

    private TenantBookingSurveillanceDto MapSurveillanceDto(
        Booking booking,
        Dictionary<Guid, Hotel> hotels,
        Dictionary<Guid, RoomType> roomTypes,
        Dictionary<Guid, Room> rooms,
        Dictionary<Guid, List<RoomAssignment>> assignments,
        Dictionary<Guid, List<BookingRoomGuest>> roomGuests,
        Dictionary<Guid, List<PaymentTransaction>> transactions)
    {
        hotels.TryGetValue(booking.HotelId, out var hotel);

        RoomType? roomType = null;
        if (booking.RoomTypeId.HasValue)
        {
            roomTypes.TryGetValue(booking.RoomTypeId.Value, out roomType);
        }

        var roomNumberText = string.Empty;
        if (assignments.TryGetValue(booking.Id, out var bookingAssignments) && bookingAssignments.Count > 0)
        {
            var numbers = bookingAssignments
                .Select(a => rooms.TryGetValue(a.RoomId, out var room) ? room.RoomNumber : null)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct()
                .OrderBy(n => n)
                .ToList();
            roomNumberText = string.Join(", ", numbers);
        }

        var customerName = booking.GuestFullName;
        if (booking.IsBookingForSomeoneElse &&
            roomGuests.TryGetValue(booking.Id, out var guests) &&
            guests.Count > 0)
        {
            var stayingGuest = guests.FirstOrDefault(g => !g.IsSameAsBooker && !string.IsNullOrWhiteSpace(g.GuestFullName));
            if (stayingGuest != null)
            {
                customerName = stayingGuest.GuestFullName;
            }
        }

        transactions.TryGetValue(booking.Id, out var bookingTxs);
        var effectivePaymentStatus = ResolveEffectivePaymentStatus(booking, bookingTxs);

        return new TenantBookingSurveillanceDto
        {
            Id = booking.Id,
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            HotelId = booking.HotelId,
            HotelName = hotel?.Name ?? string.Empty,
            HotelCode = hotel?.Code ?? string.Empty,
            CustomerName = customerName,
            CustomerPhone = booking.GuestPhone,
            CheckInDate = booking.CheckInDate,
            CheckOutDate = booking.CheckOutDate,
            RoomTypeName = roomType?.Name ?? string.Empty,
            RoomNumber = roomNumberText,
            Status = booking.BookingStatus.ToString(),
            PaymentStatus = FormatPaymentStatus(effectivePaymentStatus),
            TotalAmount = booking.TotalAmount,
            CreationTime = booking.CreationTime
        };
    }

    private PaymentStatus ResolveEffectivePaymentStatus(Booking booking, List<PaymentTransaction>? bookingTxs)
    {
        if (booking.PaymentStatus == PaymentStatus.Refunded ||
            booking.CancellationRefundStatus == BookingRefundStatus.Refunded)
        {
            return PaymentStatus.Refunded;
        }

        if (bookingTxs != null && bookingTxs.Count > 0)
        {
            var summary = _bookingPaymentDomainService.CalculatePaymentSummary(booking.TotalAmount, bookingTxs);
            return summary.DerivedPaymentStatus;
        }

        return booking.PaymentStatus;
    }

    private static string FormatPaymentStatus(PaymentStatus status)
    {
        return status == PaymentStatus.Paid ? "FullyPaid" : status.ToString();
    }

    private static string NormalizePaymentFilter(string rawFilter)
    {
        var trimmed = rawFilter.Trim();
        if (string.Equals(trimmed, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            return "FullyPaid";
        }

        return trimmed;
    }

    private static bool IsRevenueBookingStatus(BookingStatus status)
    {
        return status == BookingStatus.Confirmed ||
               status == BookingStatus.CheckedIn ||
               status == BookingStatus.Completed;
    }
}
