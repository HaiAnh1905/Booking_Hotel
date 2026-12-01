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
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Frontdesk;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Bookings.Default)]
public class FrontdeskRoomTimelineAppService : FrontdeskAppServiceBase, IFrontdeskRoomTimelineAppService
{
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<BookingRoomGuest, Guid> _bookingRoomGuestRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<RoomClosure, Guid> _roomClosureRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly FrontdeskStayDomainService _stayDomainService;
    private readonly BookingPaymentDomainService _paymentDomainService;

    public FrontdeskRoomTimelineAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<BookingRoomGuest, Guid> bookingRoomGuestRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<RoomClosure, Guid> roomClosureRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        FrontdeskStayDomainService stayDomainService,
        BookingPaymentDomainService paymentDomainService)
        : base(userHotelAssignmentRepository)
    {
        _hotelRepository = hotelRepository;
        _roomRepository = roomRepository;
        _roomTypeRepository = roomTypeRepository;
        _bookingRepository = bookingRepository;
        _bookingRoomGuestRepository = bookingRoomGuestRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _roomClosureRepository = roomClosureRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _stayDomainService = stayDomainService;
        _paymentDomainService = paymentDomainService;
    }

    public async Task<RoomTimelineDto> GetTimelineAsync(GetRoomTimelineInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        var hotelToday = HotelTimeZoneHelper.GetHotelDate(Clock.Now, hotel.TimeZoneId);

        var fromDate = input.FromDate.Date;
        var toDate = input.ToDate.Date;
        if (toDate < fromDate)
        {
            throw new BusinessException("BookingHotel:InvalidDateRange");
        }
        if ((toDate - fromDate).Days > 31)
        {
            toDate = fromDate.AddDays(31);
        }

        var windowStart = fromDate;
        var windowEndExclusive = toDate.AddDays(1);
        var includeCompleted = input.IncludeCompleted ?? (fromDate < hotelToday);

        var allRooms = await _roomRepository.GetListAsync(r => r.HotelId == input.HotelId);
        var roomTypes = await _roomTypeRepository.GetListAsync(rt => rt.HotelId == input.HotelId);
        var roomTypeDict = roomTypes.ToDictionary(rt => rt.Id);
        var roomDict = allRooms.ToDictionary(r => r.Id);

        var hotelBookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == input.HotelId &&
            b.BookingStatus != BookingStatus.Cancelled &&
            b.BookingStatus != BookingStatus.Rejected &&
            b.BookingStatus != BookingStatus.NoShow &&
            b.CheckInDate < windowEndExclusive &&
            b.CheckOutDate >= windowStart);

        var visibleBookings = hotelBookings
            .Where(b => b.BookingStatus != BookingStatus.Completed || includeCompleted)
            .ToList();

        var bookingIds = visibleBookings.Select(b => b.Id).ToList();
        var bookingDict = visibleBookings.ToDictionary(b => b.Id);

        var allAssignments = bookingIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => bookingIds.Contains(a.BookingId))
            : new List<RoomAssignment>();
        var assignmentsByBooking = allAssignments
            .GroupBy(a => a.BookingId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var roomGuests = bookingIds.Count > 0
            ? await _bookingRoomGuestRepository.GetListAsync(g => bookingIds.Contains(g.BookingId))
            : new List<BookingRoomGuest>();
        var primaryGuestByBooking = roomGuests
            .GroupBy(g => g.BookingId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.RoomIndex).First());

        var paymentTxs = bookingIds.Count > 0
            ? await _paymentTransactionRepository.GetListAsync(p => bookingIds.Contains(p.BookingId))
            : new List<PaymentTransaction>();
        var paymentsByBooking = paymentTxs
            .GroupBy(p => p.BookingId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var allClosures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == input.HotelId &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
            c.StartDate < windowEndExclusive &&
            (!c.EndDate.HasValue || c.EndDate.Value > windowStart));
        var closuresByRoom = allClosures
            .GroupBy(c => c.RoomId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.StartDate).ToList());

        // Fallback cho các phòng đã được chuyển sang UnderMaintenance / OutOfService trước khi đồng bộ RoomClosure
        foreach (var room in allRooms)
        {
            if (room.OperationalStatus != RoomOperationalStatus.UnderMaintenance &&
                room.OperationalStatus != RoomOperationalStatus.OutOfService)
            {
                continue;
            }

            if (closuresByRoom.TryGetValue(room.Id, out var existingRoomClosures) && existingRoomClosures.Count > 0)
            {
                continue;
            }

            var isMaintenance = room.OperationalStatus == RoomOperationalStatus.UnderMaintenance;
            var rawReason = isMaintenance ? room.MaintenanceReason : room.OutOfServiceReason;
            var rawEnd = isMaintenance ? room.MaintenanceEndDate : room.OutOfServiceEndDate;
            var fallbackStart = (room.LastModificationTime ?? room.CreationTime).Date;
            if (rawEnd.HasValue && rawEnd.Value.Date < fallbackStart)
            {
                fallbackStart = rawEnd.Value.Date;
            }

            DateTime? fallbackEnd = null;
            if (rawEnd.HasValue)
            {
                var endDate = rawEnd.Value.Date;
                fallbackEnd = endDate <= fallbackStart ? fallbackStart.AddDays(1) : endDate;
            }

            if (fallbackStart < windowEndExclusive && (!fallbackEnd.HasValue || fallbackEnd.Value > windowStart))
            {
                var syntheticClosure = new RoomClosure(
                    room.Id,
                    room.HotelId,
                    room.Id,
                    isMaintenance ? RoomClosureType.Planned : RoomClosureType.Emergency,
                    rawReason ?? string.Empty,
                    fallbackStart,
                    fallbackEnd,
                    null,
                    fallbackEnd,
                    room.TenantId)
                {
                    Status = RoomClosureStatus.Active
                };
                closuresByRoom[room.Id] = new List<RoomClosure> { syntheticClosure };
            }
        }

        // Build per-room display assignment bars
        var barsByRoom = new Dictionary<Guid, List<RoomTimelineAssignmentBarDto>>();
        var unassignedList = new List<RoomTimelineUnassignedBookingDto>();
        var activeBookingsInRangeIds = new HashSet<Guid>();

        foreach (var b in visibleBookings)
        {
            assignmentsByBooking.TryGetValue(b.Id, out var bAssigns);
            var displayAssigns = _stayDomainService.ResolveDisplayAssignments(b, bAssigns);
            var activeAssigns = bAssigns?.Where(a => a.IsActive).ToList() ?? new List<RoomAssignment>();
            var roomsCount = Math.Max(1, b.RoomsCount);

            primaryGuestByBooking.TryGetValue(b.Id, out var primaryGuest);
            var guestName = primaryGuest != null && !string.IsNullOrWhiteSpace(primaryGuest.GuestFullName)
                ? primaryGuest.GuestFullName.Trim()
                : b.GuestFullName;
            var guestPhone = b.IsBookingForSomeoneElse && !string.IsNullOrWhiteSpace(primaryGuest?.GuestContactInfo)
                ? primaryGuest!.GuestContactInfo!
                : b.GuestPhone;

            paymentsByBooking.TryGetValue(b.Id, out var bPayments);
            var paymentSummary = _paymentDomainService.CalculatePaymentSummary(b.TotalAmount, bPayments);

            var resolvedRtId = b.RoomTypeId ?? displayAssigns.FirstOrDefault()?.RoomTypeId;
            var rtName = resolvedRtId.HasValue && roomTypeDict.TryGetValue(resolvedRtId.Value, out var rt)
                ? rt.Name
                : string.Empty;

            var assignedRoomIds = displayAssigns.Select(a => a.RoomId).Distinct().ToList();
            var assignedRoomNumbers = assignedRoomIds
                .Select(rid => roomDict.TryGetValue(rid, out var rm) ? rm.RoomNumber : null)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var effectiveAssignStatus = b.BookingStatus == BookingStatus.Completed
                ? (assignedRoomIds.Count > 0 ? RoomAssignmentStatus.Assigned : RoomAssignmentStatus.Unassigned)
                : _stayDomainService.ResolveRoomAssignmentStatus(roomsCount, activeAssigns.Count);

            if (b.BookingStatus != BookingStatus.Completed)
            {
                activeBookingsInRangeIds.Add(b.Id);
            }

            // Collect Unassigned / PartiallyAssigned bookings for queue panel
            var eligibleForQueue = b.BookingStatus == BookingStatus.Confirmed ||
                (input.IncludePendingUnassigned &&
                 (b.BookingStatus == BookingStatus.PendingConfirmation || b.BookingStatus == BookingStatus.PendingPayment));
            if (eligibleForQueue && activeAssigns.Count < roomsCount)
            {
                var (plannedIn, plannedOut) = _stayDomainService.ResolvePlannedWindow(b.CheckInDate, b.CheckOutDate, hotel);
                unassignedList.Add(new RoomTimelineUnassignedBookingDto
                {
                    BookingId = b.Id,
                    BookingCode = b.BookingCode,
                    GuestFullName = guestName,
                    GuestPhone = guestPhone,
                    RoomTypeId = resolvedRtId,
                    RoomTypeName = rtName,
                    RoomsCount = roomsCount,
                    AssignedRoomsCount = activeAssigns.Count,
                    AssignedRoomIds = activeAssigns.Select(a => a.RoomId).Distinct().ToList(),
                    AssignedRoomNumbers = assignedRoomNumbers,
                    CheckInDate = b.CheckInDate,
                    CheckOutDate = b.CheckOutDate,
                    PlannedCheckInDateTime = plannedIn,
                    PlannedCheckOutDateTime = plannedOut,
                    BookingStatus = b.BookingStatus,
                    RoomAssignmentStatus = effectiveAssignStatus
                });
            }

            foreach (var assign in displayAssigns)
            {
                var (plannedIn, plannedOut) = _stayDomainService.GetEffectivePlannedWindow(assign, hotel);
                if (plannedOut <= windowStart || plannedIn >= windowEndExclusive)
                {
                    continue;
                }

                closuresByRoom.TryGetValue(assign.RoomId, out var rClosures);
                var hasClosureConflict = assign.IsActive &&
                    rClosures != null &&
                    _stayDomainService.HasOverlapWithClosures(plannedIn, plannedOut, rClosures);

                if (!barsByRoom.TryGetValue(assign.RoomId, out var roomBars))
                {
                    roomBars = new List<RoomTimelineAssignmentBarDto>();
                    barsByRoom[assign.RoomId] = roomBars;
                }

                roomBars.Add(new RoomTimelineAssignmentBarDto
                {
                    AssignmentId = assign.Id,
                    BookingId = b.Id,
                    BookingCode = b.BookingCode,
                    GuestFullName = guestName,
                    GuestPhone = guestPhone,
                    RoomTypeId = resolvedRtId,
                    RoomTypeName = rtName,
                    BookingStatus = b.BookingStatus,
                    PaymentStatus = b.PaymentStatus,
                    RoomAssignmentStatus = effectiveAssignStatus,
                    RoomsCount = roomsCount,
                    AssignedRoomsCount = assignedRoomIds.Count,
                    AssignedRoomIds = assignedRoomIds,
                    AssignedRoomNumbers = assignedRoomNumbers,
                    FromDate = assign.FromDate,
                    ToDate = assign.ToDate,
                    PlannedCheckInDateTime = plannedIn,
                    PlannedCheckOutDateTime = plannedOut,
                    IsActive = assign.IsActive,
                    IsHistoricalCompleted = b.BookingStatus == BookingStatus.Completed,
                    IsEarlyCheckIn = b.IsEarlyCheckIn,
                    HasClosureConflict = hasClosureConflict,
                    TotalAmount = b.TotalAmount,
                    TotalPaidAmount = paymentSummary.TotalPaidAmount,
                    OutstandingAmount = paymentSummary.OutstandingAmount
                });
            }
        }

        // Apply filters on rooms
        var keyword = input.Keyword?.Trim();
        var filteredRooms = allRooms.AsEnumerable();
        if (input.RoomTypeId.HasValue)
        {
            filteredRooms = filteredRooms.Where(r => r.RoomTypeId == input.RoomTypeId.Value);
        }
        if (input.Floor.HasValue)
        {
            filteredRooms = filteredRooms.Where(r => r.Floor == input.Floor.Value);
        }

        var rowDtos = new List<RoomTimelineRowDto>();
        var totalBufferWarnings = 0;
        var totalClosures = 0;

        foreach (var room in filteredRooms
            .OrderBy(r => roomTypeDict.TryGetValue(r.RoomTypeId, out var rt) ? rt.Name : string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber, StringComparer.OrdinalIgnoreCase))
        {
            barsByRoom.TryGetValue(room.Id, out var rBars);
            var orderedBars = (rBars ?? new List<RoomTimelineAssignmentBarDto>())
                .OrderBy(x => x.PlannedCheckInDateTime)
                .ThenBy(x => x.PlannedCheckOutDateTime)
                .ToList();

            closuresByRoom.TryGetValue(room.Id, out var rClosures);
            var closureDtos = (rClosures ?? new List<RoomClosure>())
                .Select(c => new RoomTimelineClosureBlockDto
                {
                    ClosureId = c.Id,
                    ClosureType = c.ClosureType,
                    Status = c.Status,
                    Reason = c.Reason,
                    StartDate = c.StartDate,
                    EndDate = c.EndDate ?? c.EstimatedRecoveryTime
                })
                .ToList();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var roomMatches = room.RoomNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase);
                var barMatches = orderedBars.Any(bar =>
                    bar.BookingCode.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    bar.GuestFullName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    bar.GuestPhone.Contains(keyword, StringComparison.OrdinalIgnoreCase));
                if (!roomMatches && !barMatches)
                {
                    continue;
                }
            }

            // Compute adjacent turnover gaps between consecutive active stays on this room
            var turnoverGaps = new List<RoomTimelineTurnoverGapDto>();
            var activeBars = orderedBars.Where(x => x.IsActive).ToList();
            for (var i = 0; i < activeBars.Count - 1; i++)
            {
                var prev = activeBars[i];
                var next = activeBars[i + 1];
                if (prev.BookingId == next.BookingId)
                {
                    continue;
                }

                // Show turnover badge whenever two consecutive bookings hand off on the same day or overlap
                var gapEval = _stayDomainService.ComputeTurnoverGap(
                    prev.PlannedCheckOutDateTime,
                    next.PlannedCheckInDateTime,
                    hotel.TurnoverBufferMinutes);

                var sameDayOrOverlap = prev.PlannedCheckOutDateTime.Date == next.PlannedCheckInDateTime.Date ||
                    gapEval.Status != TimelineTurnoverStatus.Valid;
                if (!sameDayOrOverlap)
                {
                    continue;
                }

                if (gapEval.Status != TimelineTurnoverStatus.Valid)
                {
                    totalBufferWarnings++;
                }

                turnoverGaps.Add(new RoomTimelineTurnoverGapDto
                {
                    PreviousBookingId = prev.BookingId,
                    PreviousBookingCode = prev.BookingCode,
                    PreviousCheckOutDateTime = prev.PlannedCheckOutDateTime,
                    NextBookingId = next.BookingId,
                    NextBookingCode = next.BookingCode,
                    NextCheckInDateTime = next.PlannedCheckInDateTime,
                    GapMinutes = gapEval.GapMinutes,
                    RequiredBufferMinutes = hotel.TurnoverBufferMinutes,
                    Status = gapEval.Status
                });
            }

            totalClosures += closureDtos.Count;
            roomTypeDict.TryGetValue(room.RoomTypeId, out var roomType);

            rowDtos.Add(new RoomTimelineRowDto
            {
                RoomId = room.Id,
                RoomNumber = room.RoomNumber,
                Floor = room.Floor,
                Building = room.Building,
                RoomTypeId = room.RoomTypeId,
                RoomTypeName = roomType?.Name ?? string.Empty,
                RackStatus = _stayDomainService.ComputeRoomRackStatus(room),
                OccupancyStatus = room.OccupancyStatus,
                OperationalStatus = room.OperationalStatus,
                HousekeepingStatus = room.HousekeepingStatus,
                Assignments = orderedBars,
                Closures = closureDtos,
                TurnoverGaps = turnoverGaps
            });
        }

        // Filter unassigned bookings by roomType & keyword too
        var filteredUnassigned = unassignedList.AsEnumerable();
        if (input.RoomTypeId.HasValue)
        {
            filteredUnassigned = filteredUnassigned.Where(u => u.RoomTypeId == input.RoomTypeId.Value);
        }
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            filteredUnassigned = filteredUnassigned.Where(u =>
                u.BookingCode.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                u.GuestFullName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                u.GuestPhone.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        var orderedUnassigned = filteredUnassigned
            .OrderBy(u => u.CheckInDate)
            .ThenBy(u => u.BookingCode, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var canEditBuffer = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Hotels.Default);
        var standardGapMinutes = Math.Max(0, (int)Math.Floor((hotel.StandardCheckInTime - hotel.StandardCheckOutTime).TotalMinutes));

        return new RoomTimelineDto
        {
            HotelId = hotel.Id,
            HotelName = hotel.Name,
            TimeZoneId = hotel.TimeZoneId,
            StandardCheckInTime = hotel.StandardCheckInTime,
            StandardCheckOutTime = hotel.StandardCheckOutTime,
            TurnoverBufferMinutes = hotel.TurnoverBufferMinutes,
            StandardGapMinutes = standardGapMinutes,
            CanEditTurnoverBuffer = canEditBuffer,
            FromDate = fromDate,
            ToDate = toDate,
            HotelToday = hotelToday,
            RoomTypes = roomTypes
                .OrderBy(rt => rt.Name, StringComparer.OrdinalIgnoreCase)
                .Select(rt => new RoomTimelineRoomTypeOptionDto { Id = rt.Id, Name = rt.Name })
                .ToList(),
            Floors = allRooms.Select(r => r.Floor).Distinct().OrderBy(f => f).ToList(),
            Summary = new RoomTimelineSummaryDto
            {
                TotalRooms = rowDtos.Count,
                ActiveBookingsInRange = activeBookingsInRangeIds.Count,
                UnassignedBookingsCount = orderedUnassigned.Count(u => u.RoomAssignmentStatus == RoomAssignmentStatus.Unassigned),
                PartiallyAssignedBookingsCount = orderedUnassigned.Count(u => u.RoomAssignmentStatus == RoomAssignmentStatus.PartiallyAssigned),
                BufferWarningCount = totalBufferWarnings,
                ClosureCount = totalClosures
            },
            Rooms = rowDtos,
            UnassignedBookings = orderedUnassigned
        };
    }

    public async Task<CheckTimelineTimeConflictResultDto> CheckTimeConflictAsync(CheckTimelineTimeConflictInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        var booking = await _bookingRepository.GetAsync(input.BookingId);
        if (booking.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        var bookingActiveAssigns = await _roomAssignmentRepository.GetListAsync(a =>
            a.BookingId == booking.Id && a.IsActive);

        var targetAssigns = input.RoomId.HasValue
            ? bookingActiveAssigns.Where(a => a.RoomId == input.RoomId.Value).ToList()
            : bookingActiveAssigns;

        var (defaultStart, defaultEnd) = targetAssigns.Count > 0
            ? _stayDomainService.GetEffectivePlannedWindow(targetAssigns[0], hotel)
            : _stayDomainService.ResolvePlannedWindow(booking.CheckInDate, booking.CheckOutDate, hotel);

        var proposedStart = input.ProposedCheckInDateTime ?? defaultStart;
        var proposedEnd = input.ProposedCheckOutDateTime ?? defaultEnd;
        if (proposedEnd <= proposedStart)
        {
            throw new BusinessException("BookingHotel:InvalidDateRange");
        }

        var allHotelRooms = await _roomRepository.GetListAsync(r => r.HotelId == input.HotelId);
        var roomDict = allHotelRooms.ToDictionary(r => r.Id);
        var roomTypes = await _roomTypeRepository.GetListAsync(rt => rt.HotelId == input.HotelId);
        var roomTypeDict = roomTypes.ToDictionary(rt => rt.Id);

        var targetRoomIds = targetAssigns.Select(a => a.RoomId).Distinct().ToList();
        var hotelActiveAssignments = await _roomAssignmentRepository.GetListAsync(a => a.IsActive);
        var hotelRoomIdsSet = allHotelRooms.Select(r => r.Id).ToHashSet();
        hotelActiveAssignments = hotelActiveAssignments.Where(a => hotelRoomIdsSet.Contains(a.RoomId)).ToList();

        var hotelClosures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == input.HotelId &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active));

        var assignmentsByRoom = hotelActiveAssignments.GroupBy(a => a.RoomId).ToDictionary(g => g.Key, g => g.ToList());
        var closuresByRoom = hotelClosures.GroupBy(c => c.RoomId).ToDictionary(g => g.Key, g => g.ToList());

        var otherBookingIds = hotelActiveAssignments
            .Where(a => targetRoomIds.Contains(a.RoomId) && a.BookingId != booking.Id)
            .Select(a => a.BookingId)
            .Distinct()
            .ToList();
        var otherBookings = otherBookingIds.Count > 0
            ? await _bookingRepository.GetListAsync(b => otherBookingIds.Contains(b.Id))
            : new List<Booking>();
        var otherBookingDict = otherBookings.ToDictionary(b => b.Id);

        var bookingConflicts = new List<TimelineBookingConflictItemDto>();
        var closureConflicts = new List<TimelineClosureConflictItemDto>();

        foreach (var roomId in targetRoomIds)
        {
            var roomNumber = roomDict.TryGetValue(roomId, out var rm) ? rm.RoomNumber : roomId.ToString();

            if (closuresByRoom.TryGetValue(roomId, out var rClosures))
            {
                foreach (var c in rClosures.Where(c => _stayDomainService.HasOverlapWithClosures(proposedStart, proposedEnd, new[] { c })))
                {
                    closureConflicts.Add(new TimelineClosureConflictItemDto
                    {
                        RoomId = roomId,
                        RoomNumber = roomNumber,
                        ClosureId = c.Id,
                        Reason = c.Reason,
                        StartDate = c.StartDate,
                        EndDate = c.EndDate
                    });
                }
            }

            if (!assignmentsByRoom.TryGetValue(roomId, out var rAssigns))
            {
                continue;
            }

            foreach (var otherAssign in rAssigns.Where(a => a.BookingId != booking.Id && a.IsActive))
            {
                var conflict = _stayDomainService.FindConflictingAssignment(
                    proposedStart,
                    proposedEnd,
                    new[] { otherAssign },
                    booking.Id,
                    hotel.TurnoverBufferMinutes,
                    hotel);

                if (conflict == null)
                {
                    continue;
                }

                if (!otherBookingDict.TryGetValue(otherAssign.BookingId, out var conflictingBooking))
                {
                    continue;
                }

                if (conflictingBooking.BookingStatus is BookingStatus.Cancelled or BookingStatus.Rejected or BookingStatus.NoShow or BookingStatus.Completed)
                {
                    continue;
                }

                var canReassign = conflictingBooking.BookingStatus is
                    BookingStatus.PendingConfirmation or
                    BookingStatus.PendingPayment or
                    BookingStatus.Confirmed or
                    BookingStatus.CheckedIn;

                var suggestedAlternatives = new List<FrontdeskAvailableRoomDto>();
                if (canReassign)
                {
                    var requireCleanNow = conflictingBooking.BookingStatus == BookingStatus.CheckedIn;
                    var conflictRoomTypeId = conflictingBooking.RoomTypeId ?? otherAssign.RoomTypeId;
                    var (cStart, cEnd) = _stayDomainService.GetEffectivePlannedWindow(otherAssign, hotel);

                    var candidateRooms = allHotelRooms
                        .Where(r =>
                            r.Id != roomId &&
                            r.RoomTypeId == conflictRoomTypeId &&
                            r.IsActive &&
                            r.OperationalStatus == RoomOperationalStatus.Active &&
                            r.OccupancyStatus != RoomOccupancyStatus.Blocked &&
                            (!requireCleanNow || (r.OccupancyStatus != RoomOccupancyStatus.Occupied &&
                                                  r.HousekeepingStatus != HousekeepingStatus.Dirty &&
                                                  r.HousekeepingStatus != HousekeepingStatus.Cleaning)))
                        .OrderBy(r => r.Floor)
                        .ThenBy(r => r.RoomNumber, StringComparer.OrdinalIgnoreCase);

                    foreach (var cand in candidateRooms)
                    {
                        if (assignmentsByRoom.TryGetValue(cand.Id, out var candAssigns) &&
                            _stayDomainService.HasDateTimeOverlapWithBuffer(cStart, cEnd, candAssigns, conflictingBooking.Id, hotel.TurnoverBufferMinutes, hotel))
                        {
                            continue;
                        }

                        if (closuresByRoom.TryGetValue(cand.Id, out var candClosures) &&
                            _stayDomainService.HasOverlapWithClosures(cStart, cEnd, candClosures))
                        {
                            continue;
                        }

                        var isReadyNow = cand.OccupancyStatus != RoomOccupancyStatus.Occupied &&
                            cand.HousekeepingStatus != HousekeepingStatus.Dirty &&
                            cand.HousekeepingStatus != HousekeepingStatus.Cleaning;

                        suggestedAlternatives.Add(new FrontdeskAvailableRoomDto
                        {
                            RoomId = cand.Id,
                            RoomNumber = cand.RoomNumber,
                            Floor = cand.Floor,
                            Building = cand.Building,
                            RoomTypeId = cand.RoomTypeId,
                            RoomTypeName = roomTypeDict.TryGetValue(cand.RoomTypeId, out var crt) ? crt.Name : string.Empty,
                            OccupancyStatus = cand.OccupancyStatus,
                            HousekeepingStatus = cand.HousekeepingStatus,
                            IsReadyForImmediateCheckIn = isReadyNow,
                            IsCurrentlyAssignedToThisBooking = false
                        });
                    }
                }

                bookingConflicts.Add(new TimelineBookingConflictItemDto
                {
                    RoomId = roomId,
                    RoomNumber = roomNumber,
                    ConflictingBookingId = conflictingBooking.Id,
                    ConflictingBookingCode = conflictingBooking.BookingCode,
                    ConflictingGuestName = conflictingBooking.GuestFullName,
                    ConflictingGuestPhone = conflictingBooking.GuestPhone,
                    ConflictingBookingStatus = conflictingBooking.BookingStatus,
                    ConflictingCheckInDateTime = conflict.ExistingStart,
                    ConflictingCheckOutDateTime = conflict.ExistingEnd,
                    Direction = conflict.Direction,
                    GapMinutes = conflict.GapMinutes,
                    ShortfallMinutes = conflict.ShortfallMinutes,
                    TurnoverStatus = conflict.Status,
                    CanReassignConflictingBooking = canReassign,
                    SuggestedAlternativeRooms = suggestedAlternatives
                });
            }
        }

        return new CheckTimelineTimeConflictResultDto
        {
            CanAccommodate = bookingConflicts.Count == 0 && closureConflicts.Count == 0,
            TurnoverBufferMinutes = hotel.TurnoverBufferMinutes,
            CurrentCheckInDateTime = defaultStart,
            CurrentCheckOutDateTime = defaultEnd,
            ProposedCheckInDateTime = proposedStart,
            ProposedCheckOutDateTime = proposedEnd,
            BookingConflicts = bookingConflicts,
            ClosureConflicts = closureConflicts
        };
    }

    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<HotelTurnoverBufferResultDto> UpdateTurnoverBufferAsync(UpdateHotelTurnoverBufferDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        var (standardGapMinutes, exceedsStandardGap) = _stayDomainService.ValidateTurnoverBuffer(
            input.TurnoverBufferMinutes,
            hotel.StandardCheckInTime,
            hotel.StandardCheckOutTime,
            input.ConfirmExceedStandardGap);

        hotel.TurnoverBufferMinutes = input.TurnoverBufferMinutes;
        await _hotelRepository.UpdateAsync(hotel, autoSave: true);

        return new HotelTurnoverBufferResultDto
        {
            HotelId = hotel.Id,
            TurnoverBufferMinutes = hotel.TurnoverBufferMinutes,
            StandardCheckInTime = hotel.StandardCheckInTime,
            StandardCheckOutTime = hotel.StandardCheckOutTime,
            StandardGapMinutes = standardGapMinutes,
            ExceedsStandardGap = exceedsStandardGap
        };
    }
}
