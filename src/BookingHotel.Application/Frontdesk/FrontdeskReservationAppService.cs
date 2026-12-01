using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BookingHotel.Approvals;
using BookingHotel.Bookings;
using BookingHotel.Concurrency;
using BookingHotel.Frontdesk.Dtos;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Payments;
using BookingHotel.Permissions;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace BookingHotel.Frontdesk;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Bookings.Default)]
public class FrontdeskReservationAppService : FrontdeskAppServiceBase, IFrontdeskReservationAppService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<BookingRoomGuest, Guid> _bookingRoomGuestRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<RoomClosure, Guid> _roomClosureRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IRepository<RoomPriceOverride, Guid> _priceOverrideRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly IRepository<BookingStayExtension, Guid> _stayExtensionRepository;
    private readonly IRepository<BookingRoomAddition, Guid> _roomAdditionRepository;
    private readonly IRepository<StayOperationAuditLog, Guid> _stayAuditLogRepository;
    private readonly IRepository<OperationalApprovalTicket, Guid> _approvalTicketRepository;
    private readonly FrontdeskStayDomainService _stayDomainService;
    private readonly EarlyCheckInDomainService _earlyCheckInDomainService;
    private readonly CheckOutPolicyDomainService _checkOutPolicyDomainService;
    private readonly BookingPaymentDomainService _paymentDomainService;
    private readonly BookingStayExtensionDomainService _extensionDomainService;
    private readonly BookingRoomAdditionDomainService _roomAdditionDomainService;
    private readonly RoomPricingDomainService _pricingDomainService;
    private readonly IStayInventoryLockProvider _lockProvider;

    public FrontdeskReservationAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<BookingRoomGuest, Guid> bookingRoomGuestRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<RoomClosure, Guid> roomClosureRepository,
        IRepository<RatePlan, Guid> ratePlanRepository,
        IRepository<HotelRatePlan, Guid> hotelRatePlanRepository,
        IRepository<RoomPriceOverride, Guid> priceOverrideRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        IRepository<BookingStayExtension, Guid> stayExtensionRepository,
        IRepository<BookingRoomAddition, Guid> roomAdditionRepository,
        IRepository<StayOperationAuditLog, Guid> stayAuditLogRepository,
        IRepository<OperationalApprovalTicket, Guid> approvalTicketRepository,
        FrontdeskStayDomainService stayDomainService,
        EarlyCheckInDomainService earlyCheckInDomainService,
        CheckOutPolicyDomainService checkOutPolicyDomainService,
        BookingPaymentDomainService paymentDomainService,
        BookingStayExtensionDomainService extensionDomainService,
        BookingRoomAdditionDomainService roomAdditionDomainService,
        RoomPricingDomainService pricingDomainService,
        IStayInventoryLockProvider lockProvider)
        : base(userHotelAssignmentRepository)
    {
        _hotelRepository = hotelRepository;
        _bookingRepository = bookingRepository;
        _bookingRoomGuestRepository = bookingRoomGuestRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _roomRepository = roomRepository;
        _roomTypeRepository = roomTypeRepository;
        _roomClosureRepository = roomClosureRepository;
        _ratePlanRepository = ratePlanRepository;
        _hotelRatePlanRepository = hotelRatePlanRepository;
        _priceOverrideRepository = priceOverrideRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _stayExtensionRepository = stayExtensionRepository;
        _roomAdditionRepository = roomAdditionRepository;
        _stayAuditLogRepository = stayAuditLogRepository;
        _approvalTicketRepository = approvalTicketRepository;
        _stayDomainService = stayDomainService;
        _earlyCheckInDomainService = earlyCheckInDomainService;
        _checkOutPolicyDomainService = checkOutPolicyDomainService;
        _paymentDomainService = paymentDomainService;
        _extensionDomainService = extensionDomainService;
        _roomAdditionDomainService = roomAdditionDomainService;
        _pricingDomainService = pricingDomainService;
        _lockProvider = lockProvider;
    }

    public async Task<PagedResultDto<FrontdeskReservationListItemDto>> GetListAsync(GetFrontdeskReservationsInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var hotel = await _hotelRepository.FindAsync(input.HotelId);
        var today = HotelTimeZoneHelper.GetHotelDate(Clock.Now, hotel?.TimeZoneId);

        var bookings = await _bookingRepository.GetListAsync(b => b.HotelId == input.HotelId);
        var filtered = bookings.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(input.Keyword))
        {
            var kw = input.Keyword.Trim();
            filtered = filtered.Where(b =>
                b.BookingCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.GuestFullName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.GuestPhone.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.GuestEmail.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        if (input.BookingStatus.HasValue)
        {
            filtered = filtered.Where(b => b.BookingStatus == input.BookingStatus.Value);
        }

        if (input.RoomAssignmentStatus.HasValue)
        {
            filtered = filtered.Where(b => b.RoomAssignmentStatus == input.RoomAssignmentStatus.Value);
        }

        if (input.FromDate.HasValue)
        {
            var from = input.FromDate.Value.Date;
            filtered = filtered.Where(b => b.CheckOutDate.Date >= from);
        }

        if (input.ToDate.HasValue)
        {
            var to = input.ToDate.Value.Date;
            filtered = filtered.Where(b => b.CheckInDate.Date <= to);
        }

        if (input.ArrivalTodayOnly == true)
        {
            filtered = filtered.Where(b => b.CheckInDate.Date == today);
        }

        if (input.DepartureTodayOnly == true)
        {
            filtered = filtered.Where(b => b.CheckOutDate.Date <= today && b.BookingStatus == BookingStatus.CheckedIn);
        }

        var ordered = filtered
            .OrderByDescending(b => b.BookingStatus == BookingStatus.PendingConfirmation || b.BookingStatus == BookingStatus.PendingPayment)
            .ThenByDescending(b => b.BookingStatus == BookingStatus.CheckedIn)
            .ThenBy(b => b.CheckInDate)
            .ThenByDescending(b => b.CreationTime)
            .ToList();

        var totalCount = ordered.Count;
        var maxCount = input.MaxResultCount > 0 ? input.MaxResultCount : 20;
        var pageItems = ordered.Skip(input.SkipCount).Take(maxCount).ToList();

        var ids = pageItems.Select(b => b.Id).ToList();
        var assignments = ids.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => ids.Contains(a.BookingId))
            : new List<RoomAssignment>();
        var roomGuests = ids.Count > 0
            ? await _bookingRoomGuestRepository.GetListAsync(g => ids.Contains(g.BookingId))
            : new List<BookingRoomGuest>();
        var paymentTransactions = ids.Count > 0
            ? await _paymentTransactionRepository.GetListAsync(p => ids.Contains(p.BookingId))
            : new List<PaymentTransaction>();
        var rooms = await _roomRepository.GetListAsync(r => r.HotelId == input.HotelId);
        var roomTypes = await _roomTypeRepository.GetListAsync(rt => rt.HotelId == input.HotelId);

        var roomDict = rooms.ToDictionary(r => r.Id);
        var roomTypeDict = roomTypes.ToDictionary(rt => rt.Id);
        var assignmentsByBooking = assignments.GroupBy(a => a.BookingId).ToDictionary(g => g.Key, g => g.ToList());
        var roomGuestsByBooking = roomGuests.GroupBy(g => g.BookingId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.RoomIndex).ToList());
        var paymentsByBooking = paymentTransactions.GroupBy(p => p.BookingId).ToDictionary(g => g.Key, g => g.ToList());

        var result = pageItems.Select(b =>
        {
            assignmentsByBooking.TryGetValue(b.Id, out var bAssigns);
            roomGuestsByBooking.TryGetValue(b.Id, out var bGuests);
            paymentsByBooking.TryGetValue(b.Id, out var bPayments);

            var primaryGuest = bGuests?.FirstOrDefault(g => g.RoomIndex == 1) ?? bGuests?.FirstOrDefault();
            var stayingGuestName = ResolveStayingGuestName(b, primaryGuest);

            var activeAssigns = bAssigns?.Where(a => a.IsActive).ToList() ?? new List<RoomAssignment>();
            var activeAssign = activeAssigns.FirstOrDefault();
            var displayAssigns = _stayDomainService.ResolveDisplayAssignments(b, bAssigns);
            var primaryDisplayAssign = displayAssigns.FirstOrDefault();
            var latestAssign = primaryDisplayAssign ?? bAssigns?.OrderByDescending(a => a.LastModificationTime ?? a.CreationTime).FirstOrDefault();
            Room? activeRoom = activeAssign != null && roomDict.TryGetValue(activeAssign.RoomId, out var rActive) ? rActive : null;
            Room? assignedRoom = primaryDisplayAssign != null && roomDict.TryGetValue(primaryDisplayAssign.RoomId, out var rDisplay) ? rDisplay : null;
            var assignedRoomItems = displayAssigns
                .Select(a =>
                {
                    if (!roomDict.TryGetValue(a.RoomId, out var rm))
                    {
                        return null;
                    }
                    var (pIn, pOut) = _stayDomainService.GetEffectivePlannedWindow(a, hotel);
                    var rmReady = _stayDomainService.ComputeRoomRackStatus(rm) is FrontdeskRoomRackStatus.Ready or FrontdeskRoomRackStatus.Reserved;
                    return new FrontdeskAssignedRoomItemDto
                    {
                        RoomId = rm.Id,
                        RoomNumber = rm.RoomNumber,
                        Floor = rm.Floor,
                        IsReadyForCheckIn = rmReady,
                        PlannedCheckInDateTime = pIn,
                        PlannedCheckOutDateTime = pOut
                    };
                })
                .Where(x => x != null)
                .Select(x => x!)
                .GroupBy(x => x.RoomId)
                .Select(g => g.First())
                .OrderBy(x => x.RoomNumber, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var assignedRoomIds = assignedRoomItems.Select(x => x.RoomId).ToList();
            var assignedRoomNumbers = assignedRoomItems.Select(x => x.RoomNumber).ToList();
            var (plannedIn, plannedOut) = primaryDisplayAssign != null
                ? _stayDomainService.GetEffectivePlannedWindow(primaryDisplayAssign, hotel)
                : _stayDomainService.ResolvePlannedWindow(b.CheckInDate, b.CheckOutDate, hotel);

            var resolvedRoomTypeId = b.RoomTypeId ?? latestAssign?.RoomTypeId ?? assignedRoom?.RoomTypeId;
            var roomTypeName = resolvedRoomTypeId.HasValue && roomTypeDict.TryGetValue(resolvedRoomTypeId.Value, out var rt)
                ? rt.Name
                : string.Empty;

            var isReady = b.BookingStatus != BookingStatus.Completed &&
                activeAssigns.Count >= Math.Max(1, b.RoomsCount) &&
                activeAssigns.All(a => roomDict.TryGetValue(a.RoomId, out var rm) &&
                    (_stayDomainService.ComputeRoomRackStatus(rm) is FrontdeskRoomRackStatus.Ready or FrontdeskRoomRackStatus.Reserved));

            var isForSomeoneElse = b.IsBookingForSomeoneElse || (primaryGuest != null && !primaryGuest.IsSameAsBooker);
            var (stayingPhone, stayingEmail) = ResolveStayingGuestContact(b, primaryGuest, isForSomeoneElse);
            var paymentSummary = _paymentDomainService.CalculatePaymentSummary(b.TotalAmount, bPayments);

            return new FrontdeskReservationListItemDto
            {
                Id = b.Id,
                HotelId = b.HotelId,
                BookingCode = b.BookingCode,
                GuestFullName = stayingGuestName,
                GuestPhone = stayingPhone,
                GuestEmail = stayingEmail,
                IsBookingForSomeoneElse = isForSomeoneElse,
                BookerFullName = b.GuestFullName,
                GuestIdentityNumberMasked = b.GuestIdentityNumberMasked,
                IsIdentityVerified = b.IsIdentityVerified,
                RoomTypeId = resolvedRoomTypeId,
                RoomTypeName = roomTypeName,
                AssignedRoomId = assignedRoom?.Id,
                AssignedRoomNumber = assignedRoom?.RoomNumber,
                AssignedRoomIds = assignedRoomIds,
                AssignedRoomNumbers = assignedRoomNumbers,
                AssignedRooms = assignedRoomItems,
                AssignedRoomFloor = assignedRoom?.Floor,
                AssignedRoomIsReady = isReady,
                RoomsCount = Math.Max(1, b.RoomsCount),
                CheckInDate = b.CheckInDate,
                CheckOutDate = b.CheckOutDate,
                PlannedCheckInDateTime = plannedIn,
                PlannedCheckOutDateTime = plannedOut,
                ActualCheckInTime = b.ActualCheckInTime,
                ActualCheckOutTime = b.ActualCheckOutTime,
                BookingStatus = b.BookingStatus,
                PaymentStatus = b.PaymentStatus,
                RoomAssignmentStatus = b.RoomAssignmentStatus,
                TotalAmount = b.TotalAmount,
                DepositAmount = b.DepositAmount,
                TotalPaidAmount = paymentSummary.TotalPaidAmount,
                OutstandingAmount = paymentSummary.OutstandingAmount,
                IsEarlyCheckIn = b.IsEarlyCheckIn,
                EarlyCheckInMinutes = b.EarlyCheckInMinutes,
                EarlyCheckInFee = b.EarlyCheckInFee,
                EarlyCheckInWaived = b.EarlyCheckInWaived,
                IsEarlyCheckOut = b.IsEarlyCheckOut,
                OriginalCheckOutDate = b.OriginalCheckOutDate,
                EarlyCheckOutReleasedNights = b.EarlyCheckOutReleasedNights,
                EarlyCheckOutPenaltyAmount = b.EarlyCheckOutPenaltyAmount,
                EarlyCheckOutPenaltyWaived = b.EarlyCheckOutPenaltyWaived,
                EarlyCheckOutRefundDueAmount = b.EarlyCheckOutRefundDueAmount,
                EarlyCheckOutRefundStatus = b.EarlyCheckOutRefundStatus,
                IsLateCheckOut = b.IsLateCheckOut,
                ApprovedLateCheckOutTime = b.ApprovedLateCheckOutTime.HasValue
                    ? CheckOutPolicyDomainService.FormatHm(b.ApprovedLateCheckOutTime.Value)
                    : null,
                LateCheckOutMinutes = b.LateCheckOutMinutes,
                LateCheckOutFee = b.LateCheckOutFee,
                LateCheckOutWaived = b.LateCheckOutWaived,
                CancellationRefundDueAmount = b.CancellationRefundDueAmount,
                CancellationRefundStatus = b.CancellationRefundStatus,
                CreationTime = b.CreationTime
            };
        }).ToList();

        return new PagedResultDto<FrontdeskReservationListItemDto>(totalCount, result);
    }

    public async Task<FrontdeskReservationDetailDto> GetAsync(Guid id, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var booking = await GetVerifiedBookingAsync(id, hotelId);
        return await BuildDetailDtoAsync(booking);
    }

    public async Task<List<FrontdeskAvailableRoomDto>> GetAvailableRoomsAsync(
        Guid id,
        Guid hotelId,
        bool? forCheckIn = null,
        Guid? excludeRoomId = null)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var booking = await GetVerifiedBookingAsync(id, hotelId);
        var hotel = await _hotelRepository.GetAsync(hotelId);

        var requiredRoomTypeId = await ResolveBookingRoomTypeIdAsync(booking);
        var rooms = await _roomRepository.GetListAsync(r => r.HotelId == hotelId && r.IsActive);
        var roomTypes = await _roomTypeRepository.GetListAsync(rt => rt.HotelId == hotelId);
        var roomTypeDict = roomTypes.ToDictionary(rt => rt.Id);

        var bookingActiveAssigns = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var currentlyAssignedRoomIds = bookingActiveAssigns.Select(a => a.RoomId).ToHashSet();

        var requireImmediateReadiness = forCheckIn == true || booking.BookingStatus == BookingStatus.CheckedIn;
        var (plannedIn, plannedOut) = bookingActiveAssigns.Count > 0
            ? _stayDomainService.GetEffectivePlannedWindow(bookingActiveAssigns[0], hotel)
            : _stayDomainService.ResolvePlannedWindow(booking.CheckInDate, booking.CheckOutDate, hotel);

        var candidateRooms = rooms.Where(r =>
            (!excludeRoomId.HasValue || r.Id != excludeRoomId.Value) &&
            (!requiredRoomTypeId.HasValue || r.RoomTypeId == requiredRoomTypeId.Value) &&
            r.OperationalStatus == RoomOperationalStatus.Active &&
            r.OccupancyStatus != RoomOccupancyStatus.Blocked &&
            (!requireImmediateReadiness ||
             (currentlyAssignedRoomIds.Contains(r.Id) && booking.BookingStatus == BookingStatus.CheckedIn) ||
             (r.OccupancyStatus != RoomOccupancyStatus.Occupied &&
              r.HousekeepingStatus != HousekeepingStatus.Dirty &&
              r.HousekeepingStatus != HousekeepingStatus.Cleaning))).ToList();

        if (candidateRooms.Count == 0)
        {
            return new List<FrontdeskAvailableRoomDto>();
        }

        var candidateRoomIds = candidateRooms.Select(r => r.Id).ToList();
        var activeAssignments = await _roomAssignmentRepository.GetListAsync(a =>
            candidateRoomIds.Contains(a.RoomId) && a.IsActive);
        var closures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == hotelId &&
            candidateRoomIds.Contains(c.RoomId) &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active));

        var assignmentsByRoom = activeAssignments.GroupBy(a => a.RoomId).ToDictionary(g => g.Key, g => g.ToList());
        var closuresByRoom = closures.GroupBy(c => c.RoomId).ToDictionary(g => g.Key, g => g.ToList());

        var available = new List<FrontdeskAvailableRoomDto>();
        foreach (var room in candidateRooms
            .OrderByDescending(r => currentlyAssignedRoomIds.Contains(r.Id))
            .ThenByDescending(r =>
                r.OccupancyStatus != RoomOccupancyStatus.Occupied &&
                r.HousekeepingStatus != HousekeepingStatus.Dirty &&
                r.HousekeepingStatus != HousekeepingStatus.Cleaning)
            .ThenBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber, StringComparer.OrdinalIgnoreCase))
        {
            if (assignmentsByRoom.TryGetValue(room.Id, out var rAssigns) &&
                _stayDomainService.HasDateTimeOverlapWithBuffer(
                    plannedIn,
                    plannedOut,
                    rAssigns,
                    booking.Id,
                    hotel.TurnoverBufferMinutes,
                    hotel))
            {
                continue;
            }

            if (closuresByRoom.TryGetValue(room.Id, out var rClosures) &&
                _stayDomainService.HasOverlapWithClosures(plannedIn, plannedOut, rClosures))
            {
                continue;
            }

            var isReadyNow = room.OccupancyStatus != RoomOccupancyStatus.Occupied &&
                room.HousekeepingStatus != HousekeepingStatus.Dirty &&
                room.HousekeepingStatus != HousekeepingStatus.Cleaning;

            available.Add(new FrontdeskAvailableRoomDto
            {
                RoomId = room.Id,
                RoomNumber = room.RoomNumber,
                Floor = room.Floor,
                Building = room.Building,
                RoomTypeId = room.RoomTypeId,
                RoomTypeName = roomTypeDict.TryGetValue(room.RoomTypeId, out var rt) ? rt.Name : string.Empty,
                OccupancyStatus = room.OccupancyStatus,
                HousekeepingStatus = room.HousekeepingStatus,
                IsReadyForImmediateCheckIn = isReadyNow,
                IsCurrentlyAssignedToThisBooking = currentlyAssignedRoomIds.Contains(room.Id)
            });
        }

        return available;
    }

    public async Task<FrontdeskReservationDetailDto> ConfirmAsync(Guid id, ConfirmFrontdeskReservationDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var booking = await GetVerifiedBookingAsync(id, input.HotelId);

        _stayDomainService.ValidateCanConfirm(booking);

        var requiredRoomTypeId = await ResolveBookingRoomTypeIdAsync(booking);
        if (requiredRoomTypeId.HasValue)
        {
            var activeTypeRooms = await _roomRepository.GetListAsync(r =>
                r.HotelId == input.HotelId &&
                r.RoomTypeId == requiredRoomTypeId.Value &&
                r.IsActive &&
                r.OperationalStatus == RoomOperationalStatus.Active &&
                r.OccupancyStatus != RoomOccupancyStatus.Blocked);

            var roomIds = activeTypeRooms.Select(r => r.Id).ToList();
            var closures = roomIds.Count > 0
                ? await _roomClosureRepository.GetListAsync(c =>
                    c.HotelId == input.HotelId &&
                    roomIds.Contains(c.RoomId) &&
                    (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active))
                : new List<RoomClosure>();

            var closedRoomIds = closures
                .Where(c => _stayDomainService.HasOverlapWithClosures(booking.CheckInDate, booking.CheckOutDate, new[] { c }))
                .Select(c => c.RoomId)
                .ToHashSet();

            var sellableCount = activeTypeRooms.Count(r => !closedRoomIds.Contains(r.Id));

            var overlappingBookings = await _bookingRepository.GetListAsync(b =>
                b.HotelId == input.HotelId &&
                b.Id != booking.Id &&
                b.RoomTypeId == requiredRoomTypeId.Value &&
                (b.BookingStatus == BookingStatus.Confirmed || b.BookingStatus == BookingStatus.CheckedIn) &&
                b.CheckInDate < booking.CheckOutDate &&
                b.CheckOutDate > booking.CheckInDate);

            if (sellableCount <= overlappingBookings.Count)
            {
                throw new BusinessException("BookingHotel:FrontdeskNoAvailableInventory");
            }
        }

        booking.BookingStatus = BookingStatus.Confirmed;
        await _bookingRepository.UpdateAsync(booking, autoSave: true);

        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> AssignRoomAsync(Guid id, AssignFrontdeskRoomDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var booking = await GetVerifiedBookingAsync(id, input.HotelId);

        if (booking.BookingStatus == BookingStatus.CheckedIn)
        {
            var existing = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
            if (existing.Count == 1 && existing[0].RoomId != input.RoomId)
            {
                return await ReassignRoomAsync(id, new ReassignFrontdeskRoomDto
                {
                    HotelId = input.HotelId,
                    FromRoomId = existing[0].RoomId,
                    ToRoomId = input.RoomId
                });
            }
            if (existing.Any(a => a.RoomId == input.RoomId))
            {
                return await BuildDetailDtoAsync(booking);
            }
            throw new BusinessException("BookingHotel:CheckedInBookingMustUseReassign");
        }

        if (booking.BookingStatus != BookingStatus.PendingConfirmation &&
            booking.BookingStatus != BookingStatus.PendingPayment &&
            booking.BookingStatus != BookingStatus.Confirmed)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition");
        }

        var roomsCount = Math.Max(1, booking.RoomsCount);
        var currentActive = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        List<Guid> targetIds;
        if (roomsCount == 1)
        {
            targetIds = new List<Guid> { input.RoomId };
        }
        else if (currentActive.Any(a => a.RoomId == input.RoomId))
        {
            targetIds = currentActive.Select(a => a.RoomId).Distinct().ToList();
        }
        else if (currentActive.Count < roomsCount)
        {
            targetIds = currentActive.Select(a => a.RoomId).Append(input.RoomId).Distinct().ToList();
        }
        else
        {
            targetIds = currentActive.Take(roomsCount - 1).Select(a => a.RoomId).Append(input.RoomId).Distinct().ToList();
        }

        return await AssignRoomsAsync(id, new AssignFrontdeskRoomsDto
        {
            HotelId = input.HotelId,
            RoomIds = targetIds
        });
    }

    public async Task<FrontdeskReservationDetailDto> AssignRoomsAsync(Guid id, AssignFrontdeskRoomsDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var preBooking = await GetVerifiedBookingAsync(id, input.HotelId);

        if (preBooking.BookingStatus == BookingStatus.CheckedIn)
        {
            throw new BusinessException("BookingHotel:CheckedInBookingMustUseReassign");
        }

        if (preBooking.BookingStatus != BookingStatus.PendingConfirmation &&
            preBooking.BookingStatus != BookingStatus.PendingPayment &&
            preBooking.BookingStatus != BookingStatus.Confirmed)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition");
        }

        var requestedRoomIds = input.RoomIds ?? new List<Guid>();
        if (requestedRoomIds.Distinct().Count() != requestedRoomIds.Count)
        {
            throw new BusinessException("BookingHotel:DuplicateRoomAssignmentRequested");
        }

        var requiredRoomsCount = Math.Max(1, preBooking.RoomsCount);
        if (requestedRoomIds.Count > requiredRoomsCount)
        {
            throw new BusinessException("BookingHotel:AssignedRoomsExceedBookingCount")
                .WithData("RoomsCount", requiredRoomsCount);
        }

        var lockRoomTypeId = await ResolveBookingRoomTypeIdAsync(preBooking)
            ?? (requestedRoomIds.Count > 0 ? (await _roomRepository.GetAsync(requestedRoomIds[0])).RoomTypeId : Guid.Empty);

        using var _ = lockRoomTypeId != Guid.Empty
            ? await _lockProvider.AcquireRoomTypeAndBookingLockAsync(input.HotelId, lockRoomTypeId, id)
            : await _lockProvider.AcquireBookingLockAsync(id);

        var booking = await GetVerifiedBookingAsync(id, input.HotelId);
        if (booking.BookingStatus == BookingStatus.CheckedIn)
        {
            throw new BusinessException("BookingHotel:CheckedInBookingMustUseReassign");
        }

        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        await AssignRoomsInternalAsync(
            booking,
            hotel,
            requestedRoomIds,
            requireReadyHousekeeping: false,
            auditReason: input.Reason,
            recordAudit: true);

        await _bookingRepository.UpdateAsync(booking, autoSave: true);
        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> ReassignRoomAsync(Guid id, ReassignFrontdeskRoomDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        if (input.FromRoomId == input.ToRoomId)
        {
            var sameBooking = await GetVerifiedBookingAsync(id, input.HotelId);
            return await BuildDetailDtoAsync(sameBooking);
        }

        var preBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        if (preBooking.BookingStatus != BookingStatus.PendingConfirmation &&
            preBooking.BookingStatus != BookingStatus.PendingPayment &&
            preBooking.BookingStatus != BookingStatus.Confirmed &&
            preBooking.BookingStatus != BookingStatus.CheckedIn)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition");
        }

        var targetRoomPre = await _roomRepository.GetAsync(input.ToRoomId);
        var lockRoomTypeId = await ResolveBookingRoomTypeIdAsync(preBooking) ?? targetRoomPre.RoomTypeId;

        using var _ = await _lockProvider.AcquireRoomTypeAndBookingLockAsync(input.HotelId, lockRoomTypeId, id);

        var booking = await GetVerifiedBookingAsync(id, input.HotelId);
        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        var existingAssignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var sourceAssign = existingAssignments.FirstOrDefault(a => a.RoomId == input.FromRoomId);
        if (sourceAssign == null)
        {
            throw new BusinessException("BookingHotel:ReassignSourceRoomNotAssigned");
        }

        if (existingAssignments.Any(a => a.RoomId == input.ToRoomId))
        {
            throw new BusinessException("BookingHotel:DuplicateRoomAssignmentRequested");
        }

        var sourceRoom = await _roomRepository.GetAsync(input.FromRoomId);
        var targetRoom = await _roomRepository.GetAsync(input.ToRoomId);
        if (targetRoom.HotelId != booking.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        var requiredRoomTypeId = await ResolveBookingRoomTypeIdAsync(booking);
        var isCheckedIn = booking.BookingStatus == BookingStatus.CheckedIn;
        _stayDomainService.ValidateRoomEligibleForAssignment(
            targetRoom,
            requiredRoomTypeId,
            requireReadyHousekeeping: isCheckedIn,
            allowOccupied: !isCheckedIn);

        var (plannedIn, plannedOut) = _stayDomainService.GetEffectivePlannedWindow(sourceAssign, hotel);
        await ValidateRoomScheduleFreeAsync(booking, hotel, targetRoom, plannedIn, plannedOut);

        sourceAssign.IsActive = false;
        await _roomAssignmentRepository.UpdateAsync(sourceAssign);

        var newAssignment = new RoomAssignment(
            GuidGenerator.Create(),
            booking.Id,
            targetRoom.Id,
            targetRoom.RoomTypeId,
            sourceAssign.FromDate,
            sourceAssign.ToDate,
            isActive: true,
            tenantId: CurrentTenant.Id,
            plannedCheckInDateTime: plannedIn,
            plannedCheckOutDateTime: plannedOut);
        await _roomAssignmentRepository.InsertAsync(newAssignment);

        if (!booking.RoomTypeId.HasValue)
        {
            booking.RoomTypeId = targetRoom.RoomTypeId;
        }
        booking.RoomAssignmentStatus = _stayDomainService.ResolveRoomAssignmentStatus(booking.RoomsCount, existingAssignments.Count);

        if (isCheckedIn)
        {
            targetRoom.OccupancyStatus = RoomOccupancyStatus.Occupied;
            await _roomRepository.UpdateAsync(targetRoom);
        }
        else if (targetRoom.OccupancyStatus == RoomOccupancyStatus.Vacant)
        {
            targetRoom.OccupancyStatus = RoomOccupancyStatus.Reserved;
            await _roomRepository.UpdateAsync(targetRoom);
        }

        var auditLog = new StayOperationAuditLog(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            hotelId: booking.HotelId,
            bookingId: booking.Id,
            bookingCode: booking.BookingCode,
            actionType: StayOperationAuditActionType.ReassignRoom,
            actorUserId: CurrentUser.Id ?? Guid.Empty,
            actorUserName: ResolveCurrentActorName(),
            actionTime: Clock.Now,
            beforeValueJson: JsonSerializer.Serialize(new { roomId = sourceRoom.Id, roomNumber = sourceRoom.RoomNumber }, JsonOptions),
            afterValueJson: JsonSerializer.Serialize(new { roomId = targetRoom.Id, roomNumber = targetRoom.RoomNumber }, JsonOptions),
            reason: input.Reason?.Trim());
        await _stayAuditLogRepository.InsertAsync(auditLog);

        await _bookingRepository.UpdateAsync(booking, autoSave: true);
        await RecalculateRoomOccupancyStatusAsync(sourceRoom.Id);

        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> UpdateAsync(Guid id, UpdateFrontdeskReservationDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var booking = await GetVerifiedBookingAsync(id, input.HotelId);

        if (booking.BookingStatus == BookingStatus.Cancelled ||
            booking.BookingStatus == BookingStatus.Rejected ||
            booking.BookingStatus == BookingStatus.Completed ||
            booking.BookingStatus == BookingStatus.NoShow)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition");
        }

        booking.GuestFullName = input.GuestFullName.Trim();
        booking.GuestPhone = input.GuestPhone.Trim();
        booking.GuestEmail = input.GuestEmail?.Trim() ?? string.Empty;
        booking.SpecialRequests = input.SpecialRequests?.Trim();
        booking.FrontdeskNotes = input.FrontdeskNotes?.Trim();

        await _bookingRepository.UpdateAsync(booking, autoSave: true);
        return await BuildDetailDtoAsync(booking);
    }

    [Authorize(BookingHotelPermissions.Bookings.Cancel)]
    public async Task<FrontdeskReservationDetailDto> CancelAsync(Guid id, CancelFrontdeskReservationDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var booking = await GetVerifiedBookingAsync(id, input.HotelId);

        var validReason = _stayDomainService.ValidateCanCancel(booking, input.Reason);

        var allPayments = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allPayments);
        var hotel = await _hotelRepository.FindAsync(booking.HotelId);
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel?.TimeZoneId);
        var stdCheckIn = hotel?.StandardCheckInTime ?? new TimeSpan(14, 0, 0);
        var (isRefundable, cutoffHours) = await ResolveRatePlanCancellationPolicyAsync(booking);
        var cancelEval = CustomerBookingDomainService.EvaluateCancellationRefund(
            booking,
            isRefundable,
            cutoffHours,
            stdCheckIn,
            hotelNow,
            paymentSummary.TotalPaidAmount);

        booking.BookingStatus = BookingStatus.Cancelled;
        booking.CancellationReason = validReason;
        booking.CancellationRefundDueAmount = cancelEval.RefundDueAmount;
        booking.CancellationRefundStatus = cancelEval.RefundDueAmount > 0m
            ? BookingRefundStatus.PendingRefund
            : BookingRefundStatus.None;
        booking.RoomAssignmentStatus = RoomAssignmentStatus.Unassigned;

        var activeAssignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var affectedRoomIds = new List<Guid>();
        foreach (var assign in activeAssignments)
        {
            assign.IsActive = false;
            await _roomAssignmentRepository.UpdateAsync(assign);
            affectedRoomIds.Add(assign.RoomId);
        }

        var pendingPayments = await _paymentTransactionRepository.GetListAsync(p =>
            p.BookingId == booking.Id && p.Status == PaymentTransactionStatus.Pending);
        if (pendingPayments.Count > 0)
        {
            _paymentDomainService.CancelPendingTransactionsForBooking(pendingPayments, validReason);
            foreach (var tx in pendingPayments)
            {
                await _paymentTransactionRepository.UpdateAsync(tx);
            }
        }

        await _bookingRepository.UpdateAsync(booking, autoSave: true);

        foreach (var roomId in affectedRoomIds.Distinct())
        {
            await RecalculateRoomOccupancyStatusAsync(roomId);
        }

        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> MarkPaidAsync(Guid id, MarkFrontdeskBookingPaidDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, input.HotelId);

        var allTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        _paymentDomainService.ValidateCanMarkPaidManually(booking, input.Method, allTransactions, input.Amount);

        var amountToRecord = _paymentDomainService.ResolveManualSettlementAmount(booking, allTransactions, input.Amount);
        var nowUtc = Clock.Now;
        var txCode = _paymentDomainService.GenerateTransactionCode(nowUtc);
        var processedByName = ResolveCurrentActorName();

        var tx = new PaymentTransaction(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            bookingId: booking.Id,
            hotelId: booking.HotelId,
            transactionCode: txCode,
            channel: PaymentChannel.FrontdeskManual,
            method: input.Method,
            amount: amountToRecord,
            currency: "VND",
            status: PaymentTransactionStatus.Pending);

        var pendingBefore = allTransactions.Where(p => p.Status == PaymentTransactionStatus.Pending).ToList();

        _paymentDomainService.ApplyFrontdeskManualPayment(
            booking: booking,
            transaction: tx,
            paidAtUtc: nowUtc,
            referenceCode: input.ReferenceCode,
            notes: input.Notes,
            processedByUserId: CurrentUser.Id,
            processedByUserName: processedByName,
            allBookingTransactions: allTransactions);

        await _paymentTransactionRepository.InsertAsync(tx);
        foreach (var other in pendingBefore.Where(p => p.Status == PaymentTransactionStatus.Cancelled))
        {
            await _paymentTransactionRepository.UpdateAsync(other);
        }
        await _bookingRepository.UpdateAsync(booking, autoSave: true);

        return await BuildDetailDtoAsync(booking);
    }

    [Authorize(BookingHotelPermissions.Bookings.CheckIn)]
    public async Task<PreviewFrontdeskCheckInResultDto> PreviewCheckInAsync(Guid id, PreviewFrontdeskCheckInInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var booking = await GetVerifiedBookingAsync(id, input.HotelId);
        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        var timing = _earlyCheckInDomainService.EvaluateCheckInTiming(booking, hotel, Clock.Now);
        var policy = _earlyCheckInDomainService.ResolveEffectivePolicy(hotel);

        var requiredRoomTypeId = await ResolveBookingRoomTypeIdAsync(booking);
        var roomType = requiredRoomTypeId.HasValue
            ? await _roomTypeRepository.FindAsync(requiredRoomTypeId.Value)
            : null;
        var roomsCount = Math.Max(1, booking.RoomsCount);
        var firstNightUnitPrice = _earlyCheckInDomainService.ResolveFirstNightUnitPrice(booking, roomType);

        var canProceed = timing.BlockReason == EarlyCheckInBlockReason.None;
        var blockReason = timing.BlockReason;
        EarlyCheckInFeeTier? matchedTier = null;
        decimal feePerRoom = 0m;
        decimal calculatedFee = 0m;

        if (canProceed && timing.IsEarlyCheckIn)
        {
            var feeCalc = _earlyCheckInDomainService.CalculateEarlyCheckInFee(
                policy,
                timing.HotelNowTime,
                firstNightUnitPrice,
                roomsCount);

            canProceed = feeCalc.CanProceed;
            blockReason = feeCalc.BlockReason;
            matchedTier = feeCalc.MatchedTier;
            feePerRoom = feeCalc.FeePerRoom;
            calculatedFee = feeCalc.TotalFee;
        }

        // Latest non-cancelled EarlyCheckIn OperationalApprovalTicket for this booking
        var bookingTickets = await _approvalTicketRepository.GetListAsync(t =>
            t.HotelId == booking.HotelId &&
            t.BookingId == booking.Id &&
            t.TicketType == ApprovalTicketType.EarlyCheckIn &&
            t.Status != ApprovalTicketStatus.Cancelled);

        var latestTicket = bookingTickets
            .OrderByDescending(t => t.Status == ApprovalTicketStatus.Approved)
            .ThenByDescending(t => t.CreationTime)
            .FirstOrDefault();

        var hasApprovedTicket = latestTicket?.Status == ApprovalTicketStatus.Approved;
        var effectiveFee = (timing.IsEarlyCheckIn && canProceed && !hasApprovedTicket)
            ? calculatedFee
            : 0m;

        var paymentTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var currentPayment = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions);
        var projectedTotalAmount = booking.TotalAmount + effectiveFee;
        var projectedPayment = _paymentDomainService.CalculatePaymentSummary(projectedTotalAmount, paymentTransactions);

        var canWaive = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException);

        // Evaluate room readiness & same-day conflicts
        var allHotelRooms = await _roomRepository.GetListAsync(r => r.HotelId == input.HotelId);
        var roomTypes = await _roomTypeRepository.GetListAsync(rt => rt.HotelId == input.HotelId);
        var roomTypeDict = roomTypes.ToDictionary(rt => rt.Id);

        var bookingActiveAssigns = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var assignedRoomIdSet = bookingActiveAssigns.Select(a => a.RoomId).ToHashSet();

        var (stdPlannedIn, stdPlannedOut) = bookingActiveAssigns.Count > 0
            ? _stayDomainService.GetEffectivePlannedWindow(bookingActiveAssigns[0], hotel)
            : _stayDomainService.ResolvePlannedWindow(booking.CheckInDate, booking.CheckOutDate, hotel);

        var effectiveStart = timing.IsEarlyCheckIn ? timing.HotelNow : stdPlannedIn;

        var candidateRooms = allHotelRooms
            .Where(r =>
                assignedRoomIdSet.Contains(r.Id) ||
                (!requiredRoomTypeId.HasValue || r.RoomTypeId == requiredRoomTypeId.Value))
            .ToList();

        var candidateRoomIds = candidateRooms.Select(r => r.Id).ToList();
        var activeAssignments = candidateRoomIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => candidateRoomIds.Contains(a.RoomId) && a.IsActive)
            : new List<RoomAssignment>();
        var activeClosures = candidateRoomIds.Count > 0
            ? await _roomClosureRepository.GetListAsync(c =>
                c.HotelId == input.HotelId &&
                candidateRoomIds.Contains(c.RoomId) &&
                (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active))
            : new List<RoomClosure>();

        var assignmentsByRoom = activeAssignments.GroupBy(a => a.RoomId).ToDictionary(g => g.Key, g => g.ToList());
        var closuresByRoom = activeClosures.GroupBy(c => c.RoomId).ToDictionary(g => g.Key, g => g.ToList());

        var evaluations = new List<(Room Room, CheckInRoomCandidateEvaluation Eval)>(candidateRooms.Count);
        var conflictingBookingIds = new HashSet<Guid>();

        foreach (var room in candidateRooms)
        {
            assignmentsByRoom.TryGetValue(room.Id, out var rAssigns);
            closuresByRoom.TryGetValue(room.Id, out var rClosures);
            var eval = _earlyCheckInDomainService.EvaluateRoomCandidateForCheckIn(
                room,
                requiredRoomTypeId,
                booking,
                hotel,
                effectiveStart,
                stdPlannedOut,
                rAssigns ?? (IEnumerable<RoomAssignment>)Array.Empty<RoomAssignment>(),
                rClosures ?? (IEnumerable<RoomClosure>)Array.Empty<RoomClosure>());

            evaluations.Add((room, eval));
            if (eval.ConflictingBookingId.HasValue)
            {
                conflictingBookingIds.Add(eval.ConflictingBookingId.Value);
            }
        }

        var conflictBookingMap = conflictingBookingIds.Count > 0
            ? (await _bookingRepository.GetListAsync(b => conflictingBookingIds.Contains(b.Id))).ToDictionary(b => b.Id)
            : new Dictionary<Guid, Booking>();

        var roomCandidates = evaluations
            .OrderByDescending(x => assignedRoomIdSet.Contains(x.Room.Id))
            .ThenByDescending(x => x.Eval.IsEligible)
            .ThenBy(x => x.Room.Floor)
            .ThenBy(x => x.Room.RoomNumber, StringComparer.OrdinalIgnoreCase)
            .Select(x =>
            {
                Booking? conflictBooking = null;
                if (x.Eval.ConflictingBookingId.HasValue)
                {
                    conflictBookingMap.TryGetValue(x.Eval.ConflictingBookingId.Value, out conflictBooking);
                }

                return new CheckInRoomCandidateDto
                {
                    RoomId = x.Room.Id,
                    RoomNumber = x.Room.RoomNumber,
                    Floor = x.Room.Floor,
                    Building = x.Room.Building,
                    RoomTypeId = x.Room.RoomTypeId,
                    RoomTypeName = roomTypeDict.TryGetValue(x.Room.RoomTypeId, out var rt) ? rt.Name : string.Empty,
                    OperationalStatus = x.Room.OperationalStatus,
                    OccupancyStatus = x.Room.OccupancyStatus,
                    HousekeepingStatus = x.Room.HousekeepingStatus,
                    IsAssignedToThisBooking = assignedRoomIdSet.Contains(x.Room.Id),
                    IsEligibleForCheckIn = x.Eval.IsEligible,
                    UnavailabilityReason = x.Eval.UnavailabilityReason,
                    ConflictingBookingCode = conflictBooking?.BookingCode,
                    ConflictingGuestName = conflictBooking?.GuestFullName,
                    ConflictingPlannedCheckOutTime = x.Eval.ConflictingPlannedCheckOutTime
                };
            })
            .ToList();

        var eligibleRoomCount = roomCandidates.Count(r => r.IsEligibleForCheckIn);
        if (canProceed && eligibleRoomCount < roomsCount)
        {
            canProceed = false;
            blockReason = EarlyCheckInBlockReason.InsufficientCleanRooms;
        }

        return new PreviewFrontdeskCheckInResultDto
        {
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            HotelTimeZoneId = string.IsNullOrWhiteSpace(hotel.TimeZoneId) ? HotelTimeZoneHelper.DefaultTimeZoneId : hotel.TimeZoneId,
            HotelNow = timing.HotelNow,
            StandardCheckInTime = EarlyCheckInDomainService.FormatHm(policy.StandardCheckInTime),
            EarliestAllowedCheckInTime = EarlyCheckInDomainService.FormatHm(policy.EarliestAllowedCheckInTime),
            AllowEarlyCheckIn = policy.AllowEarlyCheckIn,
            CheckInMode = timing.Mode,
            IsEarlyCheckIn = timing.IsEarlyCheckIn,
            EarlyCheckInMinutes = timing.EarlyCheckInMinutes,
            CanProceed = canProceed,
            BlockReason = blockReason,
            PolicyTiers = policy.Tiers.Select(MapTierDto).ToList(),
            MatchedTier = matchedTier != null ? MapTierDto(matchedTier) : null,
            RoomsCount = roomsCount,
            FirstNightUnitPrice = firstNightUnitPrice,
            FeePerRoom = feePerRoom,
            CalculatedEarlyCheckInFee = calculatedFee,
            EffectiveEarlyCheckInFee = effectiveFee,
            CurrentTotalAmount = booking.TotalAmount,
            ProjectedTotalAmount = projectedTotalAmount,
            TotalPaidAmount = currentPayment.TotalPaidAmount,
            CurrentOutstandingAmount = currentPayment.OutstandingAmount,
            ProjectedOutstandingAmount = projectedPayment.OutstandingAmount,
            ProjectedPaymentStatus = projectedPayment.DerivedPaymentStatus,
            CanWaiveEarlyCheckInFee = canWaive,
            HasApprovedWaiverTicket = hasApprovedTicket,
            ApprovalTicket = latestTicket == null
                ? null
                : new EarlyCheckInApprovalTicketSummaryDto
                {
                    Id = latestTicket.Id,
                    Status = latestTicket.Status,
                    Amount = latestTicket.Amount,
                    Reason = latestTicket.Reason,
                    RequestedByStaffName = latestTicket.RequestedByStaffName,
                    ReviewedByManagerName = latestTicket.ReviewedByManagerName,
                    ReviewedAt = latestTicket.ReviewedAt,
                    RejectionReason = latestTicket.RejectionReason,
                    CreationTime = latestTicket.CreationTime
                },
            EligibleRoomCount = eligibleRoomCount,
            RoomCandidates = roomCandidates
        };
    }

    [Authorize(BookingHotelPermissions.Bookings.CheckIn)]
    public async Task<FrontdeskReservationDetailDto> CheckInAsync(Guid id, FrontdeskCheckInDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var preBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        var preHotel = await _hotelRepository.GetAsync(input.HotelId);
        var preHotelToday = HotelTimeZoneHelper.GetHotelDate(Clock.Now, preHotel.TimeZoneId);

        _stayDomainService.ValidateCanCheckIn(preBooking, preHotelToday);
        var maskedIdentity = _stayDomainService.MaskIdentityNumber(input.IdentityNumber);

        var requestedRoomIds = new List<Guid>();
        if (input.RoomIds != null && input.RoomIds.Count > 0)
        {
            requestedRoomIds.AddRange(input.RoomIds);
        }
        else if (input.RoomId.HasValue && input.RoomId.Value != Guid.Empty)
        {
            requestedRoomIds.Add(input.RoomId.Value);
        }
        else
        {
            var preAssigns = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == preBooking.Id && a.IsActive);
            requestedRoomIds.AddRange(preAssigns.Select(a => a.RoomId));
        }

        if (requestedRoomIds.Distinct().Count() != requestedRoomIds.Count)
        {
            throw new BusinessException("BookingHotel:DuplicateRoomAssignmentRequested");
        }

        var requiredRoomsCount = Math.Max(1, preBooking.RoomsCount);
        if (requestedRoomIds.Count != requiredRoomsCount)
        {
            throw new BusinessException("BookingHotel:CheckInRequiresAllRoomsAssigned")
                .WithData("RoomsCount", requiredRoomsCount);
        }

        var lockRoomTypeId = await ResolveBookingRoomTypeIdAsync(preBooking)
            ?? (await _roomRepository.GetAsync(requestedRoomIds[0])).RoomTypeId;

        using var _ = await _lockProvider.AcquireRoomTypeAndBookingLockAsync(input.HotelId, lockRoomTypeId, id);

        using (var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var booking = await GetVerifiedBookingAsync(id, input.HotelId);
            var hotel = await _hotelRepository.GetAsync(input.HotelId);
            var nowUtc = Clock.Now;
            var timing = _earlyCheckInDomainService.EvaluateCheckInTiming(booking, hotel, nowUtc);

            _stayDomainService.ValidateCanCheckIn(booking, timing.HotelNow.Date);

            var paymentTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
            var paymentBefore = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions);
            var previousTotalAmount = booking.TotalAmount;
            var previousPaymentStatus = booking.PaymentStatus;
            var existingAssignmentsBefore = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
            var (plannedInBefore, _) = existingAssignmentsBefore.Count > 0
                ? _stayDomainService.GetEffectivePlannedWindow(existingAssignmentsBefore[0], hotel)
                : _stayDomainService.ResolvePlannedWindow(booking.CheckInDate, booking.CheckOutDate, hotel);

            bool isEarlyCheckIn = timing.IsEarlyCheckIn;
            int earlyCheckInMinutes = 0;
            decimal originalEarlyFee = 0m;
            decimal appliedEarlyFee = 0m;
            bool isWaived = false;
            string? waivedReason = null;
            Guid? waivedByUserId = null;
            string? waivedByUserName = null;
            Guid? approvalTicketId = null;
            EarlyCheckInFeeTier? matchedTier = null;

            if (isEarlyCheckIn)
            {
                var policy = _earlyCheckInDomainService.ResolveEffectivePolicy(hotel);
                var roomType = await _roomTypeRepository.FindAsync(lockRoomTypeId);
                var firstNightUnitPrice = _earlyCheckInDomainService.ResolveFirstNightUnitPrice(booking, roomType);
                var feeCalc = _earlyCheckInDomainService.CalculateEarlyCheckInFee(
                    policy,
                    timing.HotelNowTime,
                    firstNightUnitPrice,
                    requiredRoomsCount);

                if (!feeCalc.CanProceed)
                {
                    if (feeCalc.BlockReason == EarlyCheckInBlockReason.BeforeEarliestAllowedTime)
                    {
                        throw new BusinessException("BookingHotel:EarlyCheckInBeforeEarliestTime")
                            .WithData("HotelNowTime", EarlyCheckInDomainService.FormatHm(timing.HotelNowTime))
                            .WithData("EarliestAllowedTime", EarlyCheckInDomainService.FormatHm(policy.EarliestAllowedCheckInTime));
                    }

                    throw new BusinessException("BookingHotel:EarlyCheckInPolicyDisabled")
                        .WithData("StandardCheckInTime", EarlyCheckInDomainService.FormatHm(policy.StandardCheckInTime));
                }

                earlyCheckInMinutes = timing.EarlyCheckInMinutes;
                originalEarlyFee = feeCalc.TotalFee;
                appliedEarlyFee = feeCalc.TotalFee;
                matchedTier = feeCalc.MatchedTier;

                // Hybrid Waiver Resolution (FR-010 / BR-006)
                var approvedTickets = await _approvalTicketRepository.GetListAsync(t =>
                    t.HotelId == booking.HotelId &&
                    t.BookingId == booking.Id &&
                    t.TicketType == ApprovalTicketType.EarlyCheckIn &&
                    t.Status == ApprovalTicketStatus.Approved);

                var approvedTicket = input.ApprovalTicketId.HasValue
                    ? approvedTickets.FirstOrDefault(t => t.Id == input.ApprovalTicketId.Value)
                    : approvedTickets.OrderByDescending(t => t.ReviewedAt ?? t.CreationTime).FirstOrDefault();

                if (approvedTicket != null && originalEarlyFee > 0m)
                {
                    isWaived = true;
                    appliedEarlyFee = 0m;
                    approvalTicketId = approvedTicket.Id;
                    waivedByUserId = approvedTicket.ReviewedByManagerId;
                    waivedByUserName = approvedTicket.ReviewedByManagerName;
                    waivedReason = approvedTicket.Reason;
                }
                else if (input.WaiveEarlyCheckInFee)
                {
                    var canApproveException = await AuthorizationService.IsGrantedAsync(
                        BookingHotelPermissions.Bookings.ApproveException);
                    if (!canApproveException)
                    {
                        throw new AbpAuthorizationException("Not authorized to waive early check-in fee.");
                    }

                    waivedReason = _earlyCheckInDomainService.ValidateWaiveReason(input.EarlyCheckInWaiveReason);
                    if (originalEarlyFee > 0m)
                    {
                        isWaived = true;
                        appliedEarlyFee = 0m;
                        waivedByUserId = CurrentUser.Id;
                        waivedByUserName = ResolveCurrentActorName();
                    }
                }
                else if (originalEarlyFee > 0m)
                {
                    // BR-009 / FR-009: Stale-fee mismatch protection (skipped when waived)
                    if (!input.ExpectedEarlyCheckInFee.HasValue ||
                        Math.Abs(originalEarlyFee - input.ExpectedEarlyCheckInFee.Value) >= 1m)
                    {
                        throw new BusinessException("BookingHotel:EarlyCheckInFeeChanged")
                            .WithData("UpdatedFee", originalEarlyFee);
                    }

                    // FR-008: Guest agreement confirmation required
                    if (!input.GuestAgreedToEarlyCheckInFee)
                    {
                        throw new BusinessException("BookingHotel:EarlyCheckInGuestAgreementRequired");
                    }
                }
            }
            else if (input.WaiveEarlyCheckInFee)
            {
                var canApproveException = await AuthorizationService.IsGrantedAsync(
                    BookingHotelPermissions.Bookings.ApproveException);
                if (!canApproveException)
                {
                    throw new AbpAuthorizationException("Not authorized to waive early check-in fee.");
                }
            }

            await AssignRoomsInternalAsync(
                booking,
                hotel,
                requestedRoomIds,
                requireReadyHousekeeping: true,
                auditReason: null,
                recordAudit: false,
                overridePlannedCheckInDateTime: isEarlyCheckIn ? timing.HotelNow : null);

            booking.GuestFullName = input.GuestFullName.Trim();
            booking.GuestPhone = input.GuestPhone.Trim();
            booking.GuestEmail = input.GuestEmail?.Trim() ?? string.Empty;
            booking.GuestIdentityNumberMasked = maskedIdentity;
            booking.IsIdentityVerified = true;
            if (!string.IsNullOrWhiteSpace(input.FrontdeskNotes))
            {
                booking.FrontdeskNotes = input.FrontdeskNotes.Trim();
            }

            booking.BookingStatus = BookingStatus.CheckedIn;
            booking.ActualCheckInTime = nowUtc;

            if (isEarlyCheckIn)
            {
                booking.IsEarlyCheckIn = true;
                booking.EarlyCheckInMinutes = earlyCheckInMinutes;
                booking.EarlyCheckInOriginalFee = originalEarlyFee;
                booking.EarlyCheckInFee = appliedEarlyFee;
                booking.EarlyCheckInWaived = isWaived;
                booking.EarlyCheckInWaivedReason = waivedReason;
                booking.EarlyCheckInWaivedByUserId = waivedByUserId;
                booking.EarlyCheckInWaivedByUserName = waivedByUserName;
                booking.EarlyCheckInApprovalTicketId = approvalTicketId;

                if (appliedEarlyFee > 0m)
                {
                    // BR-007 / FR-011: Add surcharge to TotalAmount & recompute PaymentStatus; NEVER create PaymentTransaction
                    booking.TotalAmount += appliedEarlyFee;
                    booking.ExpectedPaymentAmount = booking.TotalAmount;
                    var updatedPayment = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions);
                    booking.PaymentStatus = updatedPayment.DerivedPaymentStatus;
                }
            }

            var checkedInRooms = await _roomRepository.GetListAsync(r => requestedRoomIds.Contains(r.Id));
            foreach (var targetRoom in checkedInRooms)
            {
                targetRoom.OccupancyStatus = RoomOccupancyStatus.Occupied;
                await _roomRepository.UpdateAsync(targetRoom, autoSave: false);
            }

            await _bookingRepository.UpdateAsync(booking, autoSave: false);

            if (isEarlyCheckIn)
            {
                var updatedPaymentAfter = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions);
                var assignedRoomNumbers = checkedInRooms
                    .Select(r => r.RoomNumber)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var auditLog = new StayOperationAuditLog(
                    id: GuidGenerator.Create(),
                    tenantId: booking.TenantId,
                    hotelId: booking.HotelId,
                    bookingId: booking.Id,
                    bookingCode: booking.BookingCode,
                    actionType: isWaived ? StayOperationAuditActionType.EarlyCheckInFeeWaived : StayOperationAuditActionType.EarlyCheckIn,
                    actorUserId: CurrentUser.Id ?? Guid.Empty,
                    actorUserName: ResolveCurrentActorName(),
                    actionTime: nowUtc,
                    beforeValueJson: JsonSerializer.Serialize(new
                    {
                        bookingStatus = BookingStatus.Confirmed.ToString(),
                        totalAmount = previousTotalAmount,
                        paymentStatus = previousPaymentStatus.ToString(),
                        outstandingAmount = paymentBefore.OutstandingAmount,
                        plannedCheckInDateTime = plannedInBefore
                    }, JsonOptions),
                    afterValueJson: JsonSerializer.Serialize(new
                    {
                        bookingStatus = BookingStatus.CheckedIn.ToString(),
                        hotelNow = timing.HotelNow,
                        earlyCheckInMinutes,
                        matchedTier = matchedTier != null ? MapTierDto(matchedTier) : null,
                        originalFee = originalEarlyFee,
                        appliedFee = appliedEarlyFee,
                        waived = isWaived,
                        approvalTicketId,
                        waivedByUserName,
                        totalAmount = booking.TotalAmount,
                        totalPaidAmount = updatedPaymentAfter.TotalPaidAmount,
                        outstandingAmount = updatedPaymentAfter.OutstandingAmount,
                        paymentStatus = booking.PaymentStatus.ToString(),
                        assignedRoomNumbers
                    }, JsonOptions),
                    reason: isWaived ? waivedReason : input.FrontdeskNotes?.Trim());

                await _stayAuditLogRepository.InsertAsync(auditLog, autoSave: false);
            }

            await uow.SaveChangesAsync();
            await uow.CompleteAsync();
        }

        var refreshedBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        return await BuildDetailDtoAsync(refreshedBooking);
    }

    [Authorize(BookingHotelPermissions.Bookings.CheckOut)]
    public async Task<FrontdeskCheckOutPreviewDto> PreviewCheckOutAsync(Guid id, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var booking = await GetVerifiedBookingAsync(id, hotelId);
        _stayDomainService.ValidateCanCheckOut(booking);

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var policy = CheckOutPolicyDomainService.ResolveHotelPolicy(hotel);
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId);
        var timing = _checkOutPolicyDomainService.EvaluateCheckOutTiming(
            booking.CheckOutDate,
            booking.ApprovedLateCheckOutTime,
            policy,
            hotelNow);

        var allTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allTransactions);
        var isNonRefundable = await ResolveIsNonRefundableRatePlanAsync(booking);

        var canWaive = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException);
        var canCheckoutWithDebt = await AuthorizationService.IsGrantedAsync(
            BookingHotelPermissions.Bookings.AllowCheckoutWithOutstandingBalance);

        var ticketType = timing.Mode == FrontdeskCheckOutMode.EarlyCheckOut
            ? ApprovalTicketType.EarlyCheckOut
            : ApprovalTicketType.LateCheckOut;
        var latestTicket = await FindLatestCheckOutApprovalTicketAsync(booking.Id, hotelId, ticketType);
        var hasApprovedTicket = latestTicket?.Status == ApprovalTicketStatus.Approved;

        var dto = new FrontdeskCheckOutPreviewDto
        {
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            Mode = timing.Mode,
            HotelNow = timing.HotelNow,
            StandardCheckOutTime = CheckOutPolicyDomainService.FormatHm(policy.StandardCheckOutTime),
            EffectiveCheckOutDeadline = timing.EffectiveDeadline,
            GraceMinutes = timing.GraceMinutes,
            OverdueMinutes = timing.OverdueMinutes,
            OverdueDays = timing.OverdueDays,
            RoomsCount = Math.Max(1, booking.RoomsCount),
            OriginalCheckOutDate = booking.CheckOutDate.Date,
            EffectiveCheckOutDate = booking.CheckOutDate.Date,
            IsNonRefundableRatePlan = isNonRefundable,
            EarlyCheckInFee = booking.EarlyCheckInFee,
            ExistingLateCheckOutFee = booking.LateCheckOutFee,
            CurrentTotalAmount = booking.TotalAmount,
            ProjectedTotalAmount = booking.TotalAmount,
            TotalPaidAmount = paymentSummary.TotalPaidAmount,
            ProjectedOutstandingAmount = paymentSummary.OutstandingAmount,
            ProjectedRefundDueAmount = 0m,
            CanWaiveFeeOrPenalty = canWaive,
            CanCheckoutWithOutstandingBalance = canCheckoutWithDebt,
            LatestApprovalTicket = latestTicket,
            LinkedGroupBookings = (await BuildLinkedStayGroupSummariesAsync(booking))
                .Where(x => x.BookingStatus == BookingStatus.CheckedIn ||
                            x.BookingStatus == BookingStatus.Confirmed ||
                            x.OutstandingAmount > 0m)
                .ToList()
        };

        if (timing.Mode == FrontdeskCheckOutMode.EarlyCheckOut)
        {
            var calc = _checkOutPolicyDomainService.CalculateEarlyCheckOut(
                booking,
                isNonRefundable,
                policy,
                hotelNow,
                paymentSummary.TotalPaidAmount,
                waivePenalty: hasApprovedTicket);

            dto.EffectiveCheckOutDate = calc.EffectiveCheckOutDate;
            dto.StayedNights = calc.StayedNights;
            dto.ReleasedNights = calc.ReleasedNights;
            dto.StayedNightsAmount = calc.StayedNightsAmount;
            dto.UnusedNightsAmount = calc.UnusedNightsAmount;
            dto.CalculatedEarlyCheckOutPenalty = calc.PenaltyAmount;
            dto.ProjectedTotalAmount = calc.ProjectedTotalAmount;
            dto.ProjectedOutstandingAmount = calc.ProjectedOutstandingAmount;
            dto.ProjectedRefundDueAmount = calc.ProjectedRefundDueAmount;
        }
        else if (timing.Mode == FrontdeskCheckOutMode.LateCheckOut)
        {
            var calc = _checkOutPolicyDomainService.CalculateLateCheckOutFee(
                booking,
                policy,
                hotelNow.TimeOfDay,
                overdueDays: timing.OverdueDays,
                waiveFee: hasApprovedTicket);

            dto.CalculatedLateCheckOutTotalFee = calc.TotalLateCheckOutFee;
            dto.CalculatedLateCheckOutDeltaFee = calc.DeltaFee;
            dto.ProjectedTotalAmount = booking.TotalAmount + calc.DeltaFee;
            dto.ProjectedOutstandingAmount = Math.Max(0m, dto.ProjectedTotalAmount - paymentSummary.TotalPaidAmount);
            dto.ProjectedRefundDueAmount = Math.Max(0m, paymentSummary.TotalPaidAmount - dto.ProjectedTotalAmount);
        }

        return dto;
    }

    public async Task<FrontdeskReservationDetailDto> CheckOutAsync(Guid id, FrontdeskCheckOutDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, input.HotelId);

        _stayDomainService.ValidateCanCheckOut(booking);

        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        var policy = CheckOutPolicyDomainService.ResolveHotelPolicy(hotel);
        var nowUtc = Clock.Now;
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(nowUtc, hotel.TimeZoneId);
        var timing = _checkOutPolicyDomainService.EvaluateCheckOutTiming(
            booking.CheckOutDate,
            booking.ApprovedLateCheckOutTime,
            policy,
            hotelNow);

        var allTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var initialSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allTransactions);
        var actorName = ResolveCurrentActorName();
        var actorId = CurrentUser.Id ?? Guid.Empty;

        // 1. Handle Early Check-out or Overdue Late Check-out financial adjustments before debt check
        if (timing.Mode == FrontdeskCheckOutMode.EarlyCheckOut)
        {
            var isNonRefundable = await ResolveIsNonRefundableRatePlanAsync(booking);
            var rawCalc = _checkOutPolicyDomainService.CalculateEarlyCheckOut(
                booking, isNonRefundable, policy, hotelNow, initialSummary.TotalPaidAmount, waivePenalty: false);

            var (waived, waiverTicketId, waivedById, waivedByName, waivedReason) = await ResolveHybridWaiverAsync(
                booking.Id,
                input.HotelId,
                ApprovalTicketType.EarlyCheckOut,
                input.WaiveFeeOrPenalty,
                input.WaiveReason,
                input.ApprovalTicketId,
                rawCalc.PenaltyAmount > 0m);

            var effectiveCalc = waived
                ? _checkOutPolicyDomainService.CalculateEarlyCheckOut(
                    booking, isNonRefundable, policy, hotelNow, initialSummary.TotalPaidAmount, waivePenalty: true)
                : rawCalc;

            if (input.ExpectedFeeOrPenaltyAmount.HasValue && input.ExpectedFeeOrPenaltyAmount.Value != effectiveCalc.PenaltyAmount)
            {
                throw new BusinessException("BookingHotel:CheckOutFeeChanged")
                    .WithData("Expected", input.ExpectedFeeOrPenaltyAmount.Value)
                    .WithData("Actual", effectiveCalc.PenaltyAmount);
            }

            if (input.ExpectedProjectedTotalAmount.HasValue && input.ExpectedProjectedTotalAmount.Value != effectiveCalc.ProjectedTotalAmount)
            {
                throw new BusinessException("BookingHotel:CheckOutFeeChanged")
                    .WithData("Expected", input.ExpectedProjectedTotalAmount.Value)
                    .WithData("Actual", effectiveCalc.ProjectedTotalAmount);
            }

            if (effectiveCalc.PenaltyAmount > 0m && !waived && !input.GuestConfirmedFeeOrPenalty)
            {
                throw new BusinessException("BookingHotel:CheckOutGuestConfirmationRequired");
            }

            var beforeEarly = JsonSerializer.Serialize(new
            {
                checkOutDate = booking.CheckOutDate,
                totalAmount = booking.TotalAmount,
                totalPaidAmount = initialSummary.TotalPaidAmount
            }, JsonOptions);

            booking.OriginalCheckOutDate = booking.CheckOutDate.Date;
            booking.CheckOutDate = hotelNow.Date > booking.CheckInDate.Date ? hotelNow.Date : booking.CheckInDate.Date;
            booking.IsEarlyCheckOut = true;
            booking.EarlyCheckOutReleasedNights = effectiveCalc.ReleasedNights;
            booking.EarlyCheckOutOriginalPenaltyAmount = rawCalc.PenaltyAmount;
            booking.EarlyCheckOutPenaltyAmount = effectiveCalc.PenaltyAmount;
            booking.EarlyCheckOutPenaltyWaived = waived;
            booking.EarlyCheckOutPenaltyWaivedReason = waivedReason;
            booking.EarlyCheckOutPenaltyWaivedByUserId = waivedById;
            booking.EarlyCheckOutPenaltyWaivedByUserName = waivedByName;
            booking.EarlyCheckOutApprovalTicketId = waiverTicketId;
            booking.TotalAmount = effectiveCalc.ProjectedTotalAmount;
            booking.EarlyCheckOutRefundDueAmount = effectiveCalc.ProjectedRefundDueAmount;
            booking.EarlyCheckOutRefundStatus = effectiveCalc.ProjectedRefundDueAmount > 0m
                ? BookingRefundStatus.PendingRefund
                : BookingRefundStatus.None;

            var afterEarly = JsonSerializer.Serialize(new
            {
                originalCheckOutDate = booking.OriginalCheckOutDate,
                newCheckOutDate = booking.CheckOutDate,
                releasedNights = booking.EarlyCheckOutReleasedNights,
                penaltyAmount = booking.EarlyCheckOutPenaltyAmount,
                waived,
                totalAmount = booking.TotalAmount,
                refundDueAmount = booking.EarlyCheckOutRefundDueAmount
            }, JsonOptions);

            await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
                id: GuidGenerator.Create(),
                tenantId: booking.TenantId,
                hotelId: booking.HotelId,
                bookingId: booking.Id,
                bookingCode: booking.BookingCode,
                actionType: waived
                    ? StayOperationAuditActionType.EarlyCheckOutPenaltyWaived
                    : StayOperationAuditActionType.EarlyCheckOut,
                actorUserId: actorId,
                actorUserName: actorName,
                actionTime: nowUtc,
                beforeValueJson: beforeEarly,
                afterValueJson: afterEarly,
                reason: waivedReason));
        }
        else if (timing.Mode == FrontdeskCheckOutMode.LateCheckOut)
        {
            var rawCalc = _checkOutPolicyDomainService.CalculateLateCheckOutFee(
                booking, policy, hotelNow.TimeOfDay, overdueDays: timing.OverdueDays, waiveFee: false);

            var (waived, waiverTicketId, waivedById, waivedByName, waivedReason) = await ResolveHybridWaiverAsync(
                booking.Id,
                input.HotelId,
                ApprovalTicketType.LateCheckOut,
                input.WaiveFeeOrPenalty,
                input.WaiveReason,
                input.ApprovalTicketId,
                rawCalc.DeltaFee > 0m);

            var effectiveDelta = waived ? 0m : rawCalc.DeltaFee;

            if (input.ExpectedFeeOrPenaltyAmount.HasValue && input.ExpectedFeeOrPenaltyAmount.Value != effectiveDelta)
            {
                throw new BusinessException("BookingHotel:CheckOutFeeChanged")
                    .WithData("Expected", input.ExpectedFeeOrPenaltyAmount.Value)
                    .WithData("Actual", effectiveDelta);
            }

            if (effectiveDelta > 0m && !waived && !input.GuestConfirmedFeeOrPenalty)
            {
                throw new BusinessException("BookingHotel:CheckOutGuestConfirmationRequired");
            }

            var beforeLate = JsonSerializer.Serialize(new
            {
                totalAmount = booking.TotalAmount,
                lateCheckOutFee = booking.LateCheckOutFee,
                overdueMinutes = timing.OverdueMinutes,
                overdueDays = timing.OverdueDays
            }, JsonOptions);

            booking.IsLateCheckOut = true;
            booking.LateCheckOutMinutes = timing.OverdueMinutes;
            booking.LateCheckOutOriginalFee = Math.Max(booking.LateCheckOutOriginalFee, rawCalc.TotalLateCheckOutFee);
            if (effectiveDelta > 0m)
            {
                booking.LateCheckOutFee += effectiveDelta;
                booking.TotalAmount += effectiveDelta;
            }
            if (waived)
            {
                booking.LateCheckOutWaived = true;
                booking.LateCheckOutWaivedReason = waivedReason;
                booking.LateCheckOutWaivedByUserId = waivedById;
                booking.LateCheckOutWaivedByUserName = waivedByName;
                booking.LateCheckOutApprovalTicketId = waiverTicketId;
            }

            var afterLate = JsonSerializer.Serialize(new
            {
                totalAmount = booking.TotalAmount,
                lateCheckOutFee = booking.LateCheckOutFee,
                deltaFee = effectiveDelta,
                waived,
                overdueMinutes = timing.OverdueMinutes,
                overdueDays = timing.OverdueDays
            }, JsonOptions);

            await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
                id: GuidGenerator.Create(),
                tenantId: booking.TenantId,
                hotelId: booking.HotelId,
                bookingId: booking.Id,
                bookingCode: booking.BookingCode,
                actionType: waived
                    ? StayOperationAuditActionType.LateCheckOutFeeWaived
                    : StayOperationAuditActionType.LateCheckOutCompleted,
                actorUserId: actorId,
                actorUserName: actorName,
                actionTime: nowUtc,
                beforeValueJson: beforeLate,
                afterValueJson: afterLate,
                reason: waivedReason));
        }

        // 2. Recompute final payment summary & enforce RM-017 outstanding balance check
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allTransactions);

        if (paymentSummary.OutstandingAmount > 0m)
        {
            var canCheckoutWithDebt = await AuthorizationService.IsGrantedAsync(
                BookingHotelPermissions.Bookings.AllowCheckoutWithOutstandingBalance);

            if (!canCheckoutWithDebt)
            {
                throw new BusinessException("BookingHotel:CheckoutOutstandingBalanceForbidden")
                    .WithData("OutstandingAmount", paymentSummary.OutstandingAmount);
            }

            if (!input.AllowWithOutstandingBalance)
            {
                throw new BusinessException("BookingHotel:CheckoutOutstandingBalanceConfirmationRequired")
                    .WithData("OutstandingAmount", paymentSummary.OutstandingAmount);
            }

            var validReason = _stayDomainService.ValidateOutstandingCheckoutReason(input.OutstandingBalanceReason);

            var beforeSnapshot = JsonSerializer.Serialize(new
            {
                bookingStatus = booking.BookingStatus.ToString(),
                paymentStatus = paymentSummary.DerivedPaymentStatus.ToString(),
                totalAmount = booking.TotalAmount,
                totalPaidAmount = paymentSummary.TotalPaidAmount,
                outstandingAmount = paymentSummary.OutstandingAmount
            }, JsonOptions);

            booking.PaymentStatus = paymentSummary.DerivedPaymentStatus;
            booking.OutstandingCheckoutReason = validReason;
            booking.OutstandingCheckoutApprovedByUserId = actorId;
            booking.OutstandingCheckoutApprovedByUserName = actorName;
            booking.OutstandingCheckoutTime = nowUtc;
            booking.OutstandingAmountAtCheckout = paymentSummary.OutstandingAmount;

            var afterSnapshot = JsonSerializer.Serialize(new
            {
                bookingStatus = BookingStatus.Completed.ToString(),
                paymentStatus = booking.PaymentStatus.ToString(),
                totalAmount = booking.TotalAmount,
                totalPaidAmount = paymentSummary.TotalPaidAmount,
                outstandingAmount = paymentSummary.OutstandingAmount,
                approvedByUserName = actorName
            }, JsonOptions);

            var auditLog = new StayOperationAuditLog(
                id: GuidGenerator.Create(),
                tenantId: booking.TenantId,
                hotelId: booking.HotelId,
                bookingId: booking.Id,
                bookingCode: booking.BookingCode,
                actionType: StayOperationAuditActionType.CheckoutWithOutstandingBalance,
                actorUserId: actorId,
                actorUserName: actorName,
                actionTime: nowUtc,
                beforeValueJson: beforeSnapshot,
                afterValueJson: afterSnapshot,
                reason: validReason);
            await _stayAuditLogRepository.InsertAsync(auditLog);
        }
        else
        {
            booking.PaymentStatus = paymentSummary.DerivedPaymentStatus;
        }

        booking.BookingStatus = BookingStatus.Completed;
        booking.ActualCheckOutTime = nowUtc;
        if (!string.IsNullOrWhiteSpace(input.FrontdeskNotes))
        {
            booking.FrontdeskNotes = input.FrontdeskNotes.Trim();
        }

        var activeAssignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var releasedRoomIds = new List<Guid>();
        foreach (var assign in activeAssignments)
        {
            if (booking.IsEarlyCheckOut)
            {
                assign.ToDate = booking.CheckOutDate.Date;
                assign.PlannedCheckOutDateTime = hotelNow;
            }
            else if (timing.Mode == FrontdeskCheckOutMode.LateCheckOut)
            {
                assign.PlannedCheckOutDateTime = hotelNow;
            }
            assign.IsActive = false;
            await _roomAssignmentRepository.UpdateAsync(assign);
            releasedRoomIds.Add(assign.RoomId);
        }

        await _bookingRepository.UpdateAsync(booking, autoSave: true);

        foreach (var roomId in releasedRoomIds.Distinct())
        {
            await RecalculateRoomOccupancyStatusAsync(roomId, setReadyAfterCheckOut: true);
        }

        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> ConfirmEarlyCheckOutRefundAsync(
        Guid id,
        Guid hotelId,
        ConfirmEarlyCheckOutRefundInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, hotelId);

        if (booking.BookingStatus != BookingStatus.Completed ||
            booking.EarlyCheckOutRefundStatus != BookingRefundStatus.PendingRefund ||
            booking.EarlyCheckOutRefundDueAmount <= 0m)
        {
            throw new BusinessException("BookingHotel:EarlyCheckOutRefundNotPending");
        }

        if (string.IsNullOrWhiteSpace(input.RefundMethod))
        {
            throw new BusinessException("BookingHotel:RefundMethodRequired");
        }

        var nowUtc = Clock.Now;
        var actorId = CurrentUser.Id ?? Guid.Empty;
        var actorName = ResolveCurrentActorName();

        var beforeJson = JsonSerializer.Serialize(new
        {
            refundStatus = booking.EarlyCheckOutRefundStatus.ToString(),
            refundDueAmount = booking.EarlyCheckOutRefundDueAmount
        }, JsonOptions);

        booking.EarlyCheckOutRefundStatus = BookingRefundStatus.Refunded;
        booking.EarlyCheckOutRefundedAt = nowUtc;
        booking.EarlyCheckOutRefundedByUserId = actorId;
        booking.EarlyCheckOutRefundedByUserName = actorName;
        booking.EarlyCheckOutRefundMethod = input.RefundMethod.Trim();
        booking.EarlyCheckOutRefundNotes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        var afterJson = JsonSerializer.Serialize(new
        {
            refundStatus = booking.EarlyCheckOutRefundStatus.ToString(),
            refundDueAmount = booking.EarlyCheckOutRefundDueAmount,
            refundMethod = booking.EarlyCheckOutRefundMethod,
            refundNotes = booking.EarlyCheckOutRefundNotes
        }, JsonOptions);

        await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            hotelId: booking.HotelId,
            bookingId: booking.Id,
            bookingCode: booking.BookingCode,
            actionType: StayOperationAuditActionType.EarlyCheckOutRefundConfirmed,
            actorUserId: actorId,
            actorUserName: actorName,
            actionTime: nowUtc,
            beforeValueJson: beforeJson,
            afterValueJson: afterJson,
            reason: booking.EarlyCheckOutRefundNotes ?? booking.EarlyCheckOutRefundMethod));

        await _bookingRepository.UpdateAsync(booking, autoSave: true);
        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> ConfirmCancellationRefundAsync(
        Guid id,
        Guid hotelId,
        ConfirmEarlyCheckOutRefundInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, hotelId);

        if (booking.BookingStatus != BookingStatus.Cancelled ||
            booking.CancellationRefundStatus != BookingRefundStatus.PendingRefund ||
            booking.CancellationRefundDueAmount <= 0m)
        {
            throw new BusinessException("BookingHotel:CancellationRefundNotPending");
        }

        if (string.IsNullOrWhiteSpace(input.RefundMethod))
        {
            throw new BusinessException("BookingHotel:RefundMethodRequired");
        }

        var nowUtc = Clock.Now;
        var actorId = CurrentUser.Id ?? Guid.Empty;
        var actorName = ResolveCurrentActorName();

        var beforeJson = JsonSerializer.Serialize(new
        {
            refundStatus = booking.CancellationRefundStatus.ToString(),
            refundDueAmount = booking.CancellationRefundDueAmount
        }, JsonOptions);

        booking.CancellationRefundStatus = BookingRefundStatus.Refunded;
        booking.CancellationRefundedAt = nowUtc;
        booking.CancellationRefundedByUserId = actorId;
        booking.CancellationRefundedByUserName = actorName;
        booking.CancellationRefundMethod = input.RefundMethod.Trim();
        booking.CancellationRefundNotes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        var afterJson = JsonSerializer.Serialize(new
        {
            refundStatus = booking.CancellationRefundStatus.ToString(),
            refundDueAmount = booking.CancellationRefundDueAmount,
            refundMethod = booking.CancellationRefundMethod,
            refundNotes = booking.CancellationRefundNotes
        }, JsonOptions);

        await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            hotelId: booking.HotelId,
            bookingId: booking.Id,
            bookingCode: booking.BookingCode,
            actionType: StayOperationAuditActionType.CancellationRefundConfirmed,
            actorUserId: actorId,
            actorUserName: actorName,
            actionTime: nowUtc,
            beforeValueJson: beforeJson,
            afterValueJson: afterJson,
            reason: booking.CancellationRefundNotes ?? booking.CancellationRefundMethod));

        await _bookingRepository.UpdateAsync(booking, autoSave: true);
        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskLateCheckOutPreviewDto> PreviewLateCheckOutAsync(
        Guid id,
        Guid hotelId,
        FrontdeskLateCheckOutPreviewInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var booking = await GetVerifiedBookingAsync(id, hotelId);
        _stayDomainService.ValidateCanCheckOut(booking);

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var policy = CheckOutPolicyDomainService.ResolveHotelPolicy(hotel);
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId);

        if (!CheckOutPolicyDomainService.TryParseTime(input.RequestedCheckOutTime, out var requestedTime))
        {
            throw new BusinessException("BookingHotel:InvalidRequestedCheckOutTime");
        }

        var stdTime = policy.StandardCheckOutTime;
        var requestedDateTime = booking.CheckOutDate.Date.Add(requestedTime);
        var standardCheckOutDateTime = booking.CheckOutDate.Date.Add(stdTime);
        var graceLimit = standardCheckOutDateTime.AddMinutes(policy.CheckOutGraceMinutes);

        var allTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allTransactions);
        var canWaive = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException);
        var latestTicket = await FindLatestCheckOutApprovalTicketAsync(booking.Id, hotelId, ApprovalTicketType.LateCheckOut);
        var hasApprovedTicket = latestTicket?.Status == ApprovalTicketStatus.Approved;

        var feeCalc = _checkOutPolicyDomainService.CalculateLateCheckOutFee(
            booking,
            policy,
            requestedTime,
            overdueDays: 0,
            waiveFee: hasApprovedTicket);

        var conflicts = await EvaluateLateCheckOutConflictsAsync(booking, hotel, standardCheckOutDateTime, requestedDateTime);

        var canApprove = true;
        string? blockReason = null;

        if (!policy.AllowLateCheckOut)
        {
            canApprove = false;
            blockReason = "BookingHotel:LateCheckOutDisabled";
        }
        else if (requestedTime <= stdTime || requestedTime > policy.LatestAllowedCheckOutTime)
        {
            canApprove = false;
            blockReason = "BookingHotel:LateCheckOutTimeOutOfRange";
        }
        else if (conflicts.Count > 0)
        {
            canApprove = false;
            blockReason = "BookingHotel:LateCheckOutRoomConflict";
        }

        var projectedTotal = booking.TotalAmount + feeCalc.DeltaFee;

        return new FrontdeskLateCheckOutPreviewDto
        {
            BookingId = booking.Id,
            CanApprove = canApprove,
            BlockReason = blockReason,
            RequestedCheckOutDateTime = requestedDateTime,
            StandardCheckOutTime = CheckOutPolicyDomainService.FormatHm(stdTime),
            LatestAllowedCheckOutTime = CheckOutPolicyDomainService.FormatHm(policy.LatestAllowedCheckOutTime),
            AllowLateCheckOut = policy.AllowLateCheckOut,
            TurnoverBufferMinutes = hotel.TurnoverBufferMinutes,
            LastNightUnitRate = feeCalc.LastNightUnitRate,
            RoomsCount = Math.Max(1, booking.RoomsCount),
            ExistingLateCheckOutFee = booking.LateCheckOutFee,
            CalculatedTotalLateCheckOutFee = feeCalc.TotalLateCheckOutFee,
            CalculatedDeltaFee = feeCalc.DeltaFee,
            ProjectedTotalAmount = projectedTotal,
            ProjectedOutstandingAmount = Math.Max(0m, projectedTotal - paymentSummary.TotalPaidAmount),
            CanWaiveFee = canWaive,
            CanCancelExistingLateCheckOut = booking.ApprovedLateCheckOutTime.HasValue && hotelNow <= graceLimit,
            ApprovedLateCheckOutTime = booking.ApprovedLateCheckOutTime.HasValue
                ? CheckOutPolicyDomainService.FormatHm(booking.ApprovedLateCheckOutTime.Value)
                : null,
            LatestApprovalTicket = latestTicket,
            Conflicts = conflicts
        };
    }

    public async Task<FrontdeskReservationDetailDto> ApproveLateCheckOutAsync(
        Guid id,
        Guid hotelId,
        FrontdeskApproveLateCheckOutInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, hotelId);
        _stayDomainService.ValidateCanCheckOut(booking);

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var policy = CheckOutPolicyDomainService.ResolveHotelPolicy(hotel);

        if (!policy.AllowLateCheckOut)
        {
            throw new BusinessException("BookingHotel:LateCheckOutDisabled");
        }

        if (!CheckOutPolicyDomainService.TryParseTime(input.RequestedCheckOutTime, out var requestedTime) ||
            requestedTime <= policy.StandardCheckOutTime ||
            requestedTime > policy.LatestAllowedCheckOutTime)
        {
            throw new BusinessException("BookingHotel:LateCheckOutTimeOutOfRange");
        }

        var standardCheckOutDateTime = booking.CheckOutDate.Date.Add(policy.StandardCheckOutTime);
        var requestedDateTime = booking.CheckOutDate.Date.Add(requestedTime);
        var conflicts = await EvaluateLateCheckOutConflictsAsync(booking, hotel, standardCheckOutDateTime, requestedDateTime);
        if (conflicts.Count > 0)
        {
            throw new BusinessException("BookingHotel:LateCheckOutRoomConflict");
        }

        var rawCalc = _checkOutPolicyDomainService.CalculateLateCheckOutFee(booking, policy, requestedTime, overdueDays: 0, waiveFee: false);
        var (waived, waiverTicketId, waivedById, waivedByName, waivedReason) = await ResolveHybridWaiverAsync(
            booking.Id,
            hotelId,
            ApprovalTicketType.LateCheckOut,
            input.WaiveFee,
            input.WaiveReason,
            null,
            rawCalc.DeltaFee > 0m);

        var effectiveDelta = waived ? 0m : rawCalc.DeltaFee;
        if (input.ExpectedDeltaFee != effectiveDelta)
        {
            throw new BusinessException("BookingHotel:CheckOutFeeChanged")
                .WithData("Expected", input.ExpectedDeltaFee)
                .WithData("Actual", effectiveDelta);
        }

        if (effectiveDelta > 0m && !waived && !input.GuestConfirmedFee)
        {
            throw new BusinessException("BookingHotel:CheckOutGuestConfirmationRequired");
        }

        var nowUtc = Clock.Now;
        var actorId = CurrentUser.Id ?? Guid.Empty;
        var actorName = ResolveCurrentActorName();

        var beforeJson = JsonSerializer.Serialize(new
        {
            approvedLateCheckOutTime = booking.ApprovedLateCheckOutTime?.ToString(),
            lateCheckOutFee = booking.LateCheckOutFee,
            totalAmount = booking.TotalAmount
        }, JsonOptions);

        booking.IsLateCheckOut = true;
        booking.ApprovedLateCheckOutTime = requestedTime;
        booking.LateCheckOutMinutes = (int)Math.Max(1, Math.Round((requestedTime - policy.StandardCheckOutTime).TotalMinutes));
        booking.LateCheckOutOriginalFee = Math.Max(booking.LateCheckOutOriginalFee, rawCalc.TotalLateCheckOutFee);
        if (effectiveDelta > 0m)
        {
            booking.LateCheckOutFee += effectiveDelta;
            booking.TotalAmount += effectiveDelta;
        }
        if (waived)
        {
            booking.LateCheckOutWaived = true;
            booking.LateCheckOutWaivedReason = waivedReason;
            booking.LateCheckOutWaivedByUserId = waivedById;
            booking.LateCheckOutWaivedByUserName = waivedByName;
            booking.LateCheckOutApprovalTicketId = waiverTicketId;
        }

        var allTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allTransactions);
        booking.PaymentStatus = paymentSummary.DerivedPaymentStatus;

        var activeAssignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        foreach (var assign in activeAssignments)
        {
            assign.PlannedCheckOutDateTime = requestedDateTime;
            await _roomAssignmentRepository.UpdateAsync(assign);
        }

        var afterJson = JsonSerializer.Serialize(new
        {
            approvedLateCheckOutTime = CheckOutPolicyDomainService.FormatHm(requestedTime),
            lateCheckOutFee = booking.LateCheckOutFee,
            deltaFee = effectiveDelta,
            waived,
            totalAmount = booking.TotalAmount,
            paymentStatus = booking.PaymentStatus.ToString()
        }, JsonOptions);

        await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            hotelId: booking.HotelId,
            bookingId: booking.Id,
            bookingCode: booking.BookingCode,
            actionType: waived
                ? StayOperationAuditActionType.LateCheckOutFeeWaived
                : StayOperationAuditActionType.LateCheckOutApproved,
            actorUserId: actorId,
            actorUserName: actorName,
            actionTime: nowUtc,
            beforeValueJson: beforeJson,
            afterValueJson: afterJson,
            reason: waivedReason));

        await _bookingRepository.UpdateAsync(booking, autoSave: true);
        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> CancelLateCheckOutAsync(Guid id, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, hotelId);
        _stayDomainService.ValidateCanCheckOut(booking);

        if (!booking.ApprovedLateCheckOutTime.HasValue)
        {
            throw new BusinessException("BookingHotel:NoApprovedLateCheckOutToCancel");
        }

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var policy = CheckOutPolicyDomainService.ResolveHotelPolicy(hotel);
        var nowUtc = Clock.Now;
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(nowUtc, hotel.TimeZoneId);
        var standardCheckOutDateTime = booking.CheckOutDate.Date.Add(policy.StandardCheckOutTime);
        var graceLimit = standardCheckOutDateTime.AddMinutes(policy.CheckOutGraceMinutes);

        if (hotelNow > graceLimit)
        {
            throw new BusinessException("BookingHotel:CannotCancelLateCheckOutAfterDeadline");
        }

        var beforeJson = JsonSerializer.Serialize(new
        {
            approvedLateCheckOutTime = CheckOutPolicyDomainService.FormatHm(booking.ApprovedLateCheckOutTime.Value),
            lateCheckOutFee = booking.LateCheckOutFee,
            totalAmount = booking.TotalAmount
        }, JsonOptions);

        booking.TotalAmount = Math.Max(0m, booking.TotalAmount - booking.LateCheckOutFee);
        booking.IsLateCheckOut = false;
        booking.ApprovedLateCheckOutTime = null;
        booking.LateCheckOutMinutes = 0;
        booking.LateCheckOutFee = 0m;
        booking.LateCheckOutOriginalFee = 0m;
        booking.LateCheckOutWaived = false;
        booking.LateCheckOutWaivedReason = null;
        booking.LateCheckOutWaivedByUserId = null;
        booking.LateCheckOutWaivedByUserName = null;
        booking.LateCheckOutApprovalTicketId = null;

        var allTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allTransactions);
        booking.PaymentStatus = paymentSummary.DerivedPaymentStatus;

        var activeAssignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        foreach (var assign in activeAssignments)
        {
            assign.PlannedCheckOutDateTime = standardCheckOutDateTime;
            await _roomAssignmentRepository.UpdateAsync(assign);
        }

        var actorId = CurrentUser.Id ?? Guid.Empty;
        var actorName = ResolveCurrentActorName();
        var afterJson = JsonSerializer.Serialize(new
        {
            totalAmount = booking.TotalAmount,
            paymentStatus = booking.PaymentStatus.ToString(),
            revertedToStandardTime = CheckOutPolicyDomainService.FormatHm(policy.StandardCheckOutTime)
        }, JsonOptions);

        await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            hotelId: booking.HotelId,
            bookingId: booking.Id,
            bookingCode: booking.BookingCode,
            actionType: StayOperationAuditActionType.LateCheckOutCancelled,
            actorUserId: actorId,
            actorUserName: actorName,
            actionTime: nowUtc,
            beforeValueJson: beforeJson,
            afterValueJson: afterJson,
            reason: null));

        await _bookingRepository.UpdateAsync(booking, autoSave: true);
        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskStayAlertsDto> GetStayAlertsAsync(Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var hotel = await _hotelRepository.GetAsync(hotelId);
        var policy = CheckOutPolicyDomainService.ResolveHotelPolicy(hotel);
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId);
        var hotelToday = hotelNow.Date;

        var bookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == hotelId &&
            ((b.BookingStatus == BookingStatus.CheckedIn && b.CheckOutDate <= hotelToday) ||
             (b.BookingStatus == BookingStatus.Confirmed && b.CheckInDate <= hotelToday)));

        var bookingIds = bookings.Select(b => b.Id).ToList();
        var activeAssigns = bookingIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => a.IsActive && bookingIds.Contains(a.BookingId))
            : new List<RoomAssignment>();
        var alertRoomGuests = bookingIds.Count > 0
            ? await _bookingRoomGuestRepository.GetListAsync(g => bookingIds.Contains(g.BookingId))
            : new List<BookingRoomGuest>();
        var alertPrimaryGuestDict = alertRoomGuests
            .GroupBy(g => g.BookingId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(x => x.RoomIndex).FirstOrDefault(x => x.RoomIndex == 1) ?? g.OrderBy(x => x.RoomIndex).First());

        var roomIds = activeAssigns.Select(a => a.RoomId).Distinct().ToList();
        var rooms = roomIds.Count > 0
            ? await _roomRepository.GetListAsync(r => roomIds.Contains(r.Id))
            : new List<Room>();
        var roomNumMap = rooms.ToDictionary(r => r.Id, r => r.RoomNumber);

        // Find same-day arriving bookings on those rooms to flag Critical overdue alerts
        var sameDayArrivals = roomIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a =>
                a.IsActive &&
                roomIds.Contains(a.RoomId) &&
                a.FromDate == hotelToday)
            : new List<RoomAssignment>();

        var arrivalBookingIds = sameDayArrivals.Select(a => a.BookingId).Distinct().ToList();
        var arrivalBookings = arrivalBookingIds.Count > 0
            ? (await _bookingRepository.GetListAsync(b =>
                arrivalBookingIds.Contains(b.Id) &&
                (b.BookingStatus == BookingStatus.Confirmed || b.BookingStatus == BookingStatus.PendingConfirmation || b.BookingStatus == BookingStatus.PendingPayment)))
                .ToDictionary(b => b.Id)
            : new Dictionary<Guid, Booking>();

        var items = new List<FrontdeskStayAlertItemDto>();
        var noShowCutoff = hotelToday.Add(hotel.StandardCheckInTime).AddHours(CheckOutPolicyDomainService.NoShowRiskHoursAfterStandardCheckIn);

        foreach (var b in bookings)
        {
            alertPrimaryGuestDict.TryGetValue(b.Id, out var alertPrimaryGuest);
            var isForSomeoneElse = b.IsBookingForSomeoneElse || (alertPrimaryGuest != null && !alertPrimaryGuest.IsSameAsBooker);
            var alertGuestName = ResolveStayingGuestName(b, alertPrimaryGuest);
            var (alertPhone, alertEmail) = ResolveStayingGuestContact(b, alertPrimaryGuest, isForSomeoneElse);
            var alertGuestContact = !string.IsNullOrWhiteSpace(alertPhone) ? alertPhone : alertEmail;

            var bAssigns = activeAssigns.Where(a => a.BookingId == b.Id).ToList();
            var bRoomNums = bAssigns
                .Select(a => roomNumMap.TryGetValue(a.RoomId, out var rn) ? rn : null)
                .Where(rn => !string.IsNullOrEmpty(rn))
                .Select(rn => rn!)
                .Distinct()
                .OrderBy(rn => rn, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (b.BookingStatus == BookingStatus.CheckedIn)
            {
                var effectiveTime = b.ApprovedLateCheckOutTime ?? policy.StandardCheckOutTime;
                var deadline = b.CheckOutDate.Date.Add(effectiveTime);
                var graceLimit = deadline.AddMinutes(policy.CheckOutGraceMinutes);

                if (hotelNow > graceLimit)
                {
                    var bRoomIdSet = bAssigns.Select(a => a.RoomId).ToHashSet();
                    var nextArrivalAssign = sameDayArrivals.FirstOrDefault(a =>
                        a.BookingId != b.Id &&
                        bRoomIdSet.Contains(a.RoomId) &&
                        arrivalBookings.ContainsKey(a.BookingId));
                    var hasNext = nextArrivalAssign != null;
                    var nextCode = hasNext ? arrivalBookings[nextArrivalAssign!.BookingId].BookingCode : null;

                    items.Add(new FrontdeskStayAlertItemDto
                    {
                        BookingId = b.Id,
                        BookingCode = b.BookingCode,
                        GuestFullName = alertGuestName,
                        GuestPhone = alertGuestContact,
                        RoomNumbers = bRoomNums,
                        AlertType = FrontdeskStayAlertType.OverdueCheckOut,
                        Severity = hasNext ? FrontdeskStayAlertSeverity.Critical : FrontdeskStayAlertSeverity.High,
                        DeadlineDateTime = deadline,
                        MinutesDelta = (int)Math.Max(1, Math.Ceiling((hotelNow - deadline).TotalMinutes)),
                        HasSameDayNextBooking = hasNext,
                        NextBookingCode = nextCode,
                        HasApprovedLateCheckOut = b.ApprovedLateCheckOutTime.HasValue
                    });
                }
                else if (b.CheckOutDate.Date == hotelToday)
                {
                    var minutesRemaining = (int)Math.Ceiling((deadline - hotelNow).TotalMinutes);
                    if (minutesRemaining <= policy.CheckOutAlertLeadMinutes)
                    {
                        items.Add(new FrontdeskStayAlertItemDto
                        {
                            BookingId = b.Id,
                            BookingCode = b.BookingCode,
                            GuestFullName = alertGuestName,
                            GuestPhone = alertGuestContact,
                            RoomNumbers = bRoomNums,
                            AlertType = FrontdeskStayAlertType.UpcomingCheckOut,
                            Severity = FrontdeskStayAlertSeverity.Warning,
                            DeadlineDateTime = deadline,
                            MinutesDelta = -Math.Max(0, minutesRemaining),
                            HasSameDayNextBooking = false,
                            HasApprovedLateCheckOut = b.ApprovedLateCheckOutTime.HasValue
                        });
                    }
                }
            }
            else if (b.BookingStatus == BookingStatus.Confirmed)
            {
                var isNoShowRisk = b.CheckInDate.Date < hotelToday ||
                                   (b.CheckInDate.Date == hotelToday && hotelNow >= noShowCutoff);
                if (isNoShowRisk)
                {
                    var checkInDeadline = b.CheckInDate.Date.Add(hotel.StandardCheckInTime);
                    items.Add(new FrontdeskStayAlertItemDto
                    {
                        BookingId = b.Id,
                        BookingCode = b.BookingCode,
                        GuestFullName = alertGuestName,
                        GuestPhone = alertGuestContact,
                        RoomNumbers = bRoomNums,
                        AlertType = FrontdeskStayAlertType.NoShowRisk,
                        Severity = FrontdeskStayAlertSeverity.Info,
                        DeadlineDateTime = checkInDeadline,
                        MinutesDelta = (int)Math.Max(1, Math.Ceiling((hotelNow - checkInDeadline).TotalMinutes)),
                        HasSameDayNextBooking = false,
                        HasApprovedLateCheckOut = false
                    });
                }
            }
        }

        var ordered = items
            .OrderByDescending(i => i.Severity)
            .ThenByDescending(i => i.MinutesDelta)
            .ToList();

        return new FrontdeskStayAlertsDto
        {
            HotelId = hotelId,
            HotelNow = hotelNow,
            TotalCount = ordered.Count,
            CriticalCount = ordered.Count(i => i.Severity == FrontdeskStayAlertSeverity.Critical),
            OverdueCount = ordered.Count(i => i.AlertType == FrontdeskStayAlertType.OverdueCheckOut),
            UpcomingCount = ordered.Count(i => i.AlertType == FrontdeskStayAlertType.UpcomingCheckOut),
            NoShowRiskCount = ordered.Count(i => i.AlertType == FrontdeskStayAlertType.NoShowRisk),
            Items = ordered
        };
    }

    private async Task<bool> ResolveIsNonRefundableRatePlanAsync(Booking booking)
    {
        var (isRefundable, _) = await ResolveRatePlanCancellationPolicyAsync(booking);
        return !isRefundable;
    }

    private async Task<(bool IsRefundable, int CancellationCutoffHours)> ResolveRatePlanCancellationPolicyAsync(Booking booking)
    {
        if (booking.RatePlanId.HasValue)
        {
            var rp = await _ratePlanRepository.FindAsync(booking.RatePlanId.Value);
            if (rp != null)
            {
                return (rp.IsRefundable, Math.Max(0, rp.CancellationCutoffHours));
            }
        }

        if (!string.IsNullOrWhiteSpace(booking.PricingSnapshotJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(booking.PricingSnapshotJson);
                var isRefundable = true;
                var cutoffHours = 0;

                if (doc.RootElement.TryGetProperty("isRefundable", out var prop) &&
                    (prop.ValueKind == JsonValueKind.True || prop.ValueKind == JsonValueKind.False))
                {
                    isRefundable = prop.GetBoolean();
                }

                if (doc.RootElement.TryGetProperty("cancellationCutoffHours", out var cutoffProp) &&
                    cutoffProp.ValueKind == JsonValueKind.Number &&
                    cutoffProp.TryGetInt32(out var parsedCutoff))
                {
                    cutoffHours = Math.Max(0, parsedCutoff);
                }

                return (isRefundable, cutoffHours);
            }
            catch
            {
                // Ignore malformed snapshot
            }
        }

        return (true, 0);
    }

    private async Task<CheckOutApprovalTicketSummaryDto?> FindLatestCheckOutApprovalTicketAsync(
        Guid bookingId,
        Guid hotelId,
        ApprovalTicketType ticketType)
    {
        var tickets = await _approvalTicketRepository.GetListAsync(t =>
            t.HotelId == hotelId &&
            t.BookingId == bookingId &&
            t.TicketType == ticketType);

        var latest = tickets
            .OrderByDescending(t => t.Status == ApprovalTicketStatus.Approved)
            .ThenByDescending(t => t.CreationTime)
            .FirstOrDefault();

        if (latest == null)
        {
            return null;
        }

        return new CheckOutApprovalTicketSummaryDto
        {
            TicketId = latest.Id,
            TicketType = latest.TicketType,
            Status = latest.Status,
            Amount = latest.Amount ?? 0m,
            Reason = latest.Reason,
            ReviewedByManagerName = latest.ReviewedByManagerName,
            ReviewedAt = latest.ReviewedAt,
            RejectionReason = latest.RejectionReason
        };
    }

    private async Task<(bool Waived, Guid? TicketId, Guid? WaivedById, string? WaivedByName, string? Reason)> ResolveHybridWaiverAsync(
        Guid bookingId,
        Guid hotelId,
        ApprovalTicketType ticketType,
        bool requestDirectWaive,
        string? directWaiveReason,
        Guid? explicitTicketId,
        bool hasPositiveFeeOrPenalty)
    {
        if (!hasPositiveFeeOrPenalty)
        {
            return (false, null, null, null, null);
        }

        // Check approved ticket first (Channel B)
        var tickets = await _approvalTicketRepository.GetListAsync(t =>
            t.HotelId == hotelId &&
            t.BookingId == bookingId &&
            t.TicketType == ticketType &&
            t.Status == ApprovalTicketStatus.Approved);

        var approvedTicket = explicitTicketId.HasValue
            ? tickets.FirstOrDefault(t => t.Id == explicitTicketId.Value)
            : tickets.OrderByDescending(t => t.ReviewedAt ?? t.CreationTime).FirstOrDefault();

        if (approvedTicket != null)
        {
            return (
                true,
                approvedTicket.Id,
                approvedTicket.ReviewedByManagerId,
                approvedTicket.ReviewedByManagerName,
                approvedTicket.Reason);
        }

        if (!requestDirectWaive)
        {
            return (false, null, null, null, null);
        }

        // Channel A: direct waiver requires ApproveException permission
        var canWaive = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException);
        if (!canWaive)
        {
            throw new AbpAuthorizationException("You do not have permission to waive check-out fees or penalties.");
        }

        var trimmed = directWaiveReason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length < 5)
        {
            throw new BusinessException("BookingHotel:WaiveReasonRequired");
        }

        return (true, null, CurrentUser.Id ?? Guid.Empty, ResolveCurrentActorName(), trimmed);
    }

    private async Task<List<LateCheckOutRoomConflictDto>> EvaluateLateCheckOutConflictsAsync(
        Booking booking,
        Hotel hotel,
        DateTime standardCheckOutDateTime,
        DateTime requestedCheckOutDateTime)
    {
        var activeAssigns = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        if (activeAssigns.Count == 0)
        {
            return new List<LateCheckOutRoomConflictDto>();
        }

        var assignedRoomIds = activeAssigns.Select(a => a.RoomId).Distinct().ToList();
        var hotelRooms = await _roomRepository.GetListAsync(r => r.HotelId == hotel.Id);
        var roomMap = hotelRooms.ToDictionary(r => r.Id);

        var allActiveHotelAssigns = await _roomAssignmentRepository.GetListAsync(a =>
            a.IsActive &&
            a.BookingId != booking.Id &&
            a.ToDate >= booking.CheckOutDate.Date);

        var otherBookingIds = allActiveHotelAssigns.Select(a => a.BookingId).Distinct().ToList();
        var otherBookings = otherBookingIds.Count > 0
            ? (await _bookingRepository.GetListAsync(b =>
                otherBookingIds.Contains(b.Id) &&
                (b.BookingStatus == BookingStatus.Confirmed ||
                 b.BookingStatus == BookingStatus.CheckedIn ||
                 b.BookingStatus == BookingStatus.PendingConfirmation ||
                 b.BookingStatus == BookingStatus.PendingPayment)))
                .ToDictionary(b => b.Id)
            : new Dictionary<Guid, Booking>();

        var activeClosures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == hotel.Id &&
            c.Status == RoomClosureStatus.Active);

        var conflicts = new List<LateCheckOutRoomConflictDto>();

        foreach (var assign in activeAssigns)
        {
            var roomNumber = roomMap.TryGetValue(assign.RoomId, out var rm) ? rm.RoomNumber : assign.RoomId.ToString();

            // 1. Check same-day next bookings on this room
            var roomOtherAssigns = allActiveHotelAssigns
                .Where(a => a.RoomId == assign.RoomId && otherBookings.ContainsKey(a.BookingId))
                .ToList();

            foreach (var nextAssign in roomOtherAssigns)
            {
                var nextBooking = otherBookings[nextAssign.BookingId];
                var (nextIn, nextOut) = _stayDomainService.GetEffectivePlannedWindow(nextAssign, hotel);
                if (_checkOutPolicyDomainService.HasSameDayConflictWithNextBooking(
                        requestedCheckOutDateTime,
                        hotel.TurnoverBufferMinutes,
                        nextIn) &&
                    nextOut > standardCheckOutDateTime)
                {
                    var replacements = new List<LateCheckOutReplacementRoomDto>();
                    if (nextBooking.BookingStatus == BookingStatus.Confirmed)
                    {
                        var candidateRooms = hotelRooms
                            .Where(r =>
                                r.Id != assign.RoomId &&
                                r.RoomTypeId == nextAssign.RoomTypeId &&
                                r.OperationalStatus == RoomOperationalStatus.Active &&
                                r.IsActive)
                            .OrderBy(r => r.RoomNumber, StringComparer.OrdinalIgnoreCase)
                            .ToList();

                        foreach (var cand in candidateRooms)
                        {
                            var candOverlapAssign = allActiveHotelAssigns.Any(a =>
                                a.RoomId == cand.Id &&
                                otherBookings.ContainsKey(a.BookingId) &&
                                a.BookingId != nextBooking.Id &&
                                _stayDomainService.GetEffectivePlannedWindow(a, hotel).Start < nextOut.AddMinutes(hotel.TurnoverBufferMinutes) &&
                                _stayDomainService.GetEffectivePlannedWindow(a, hotel).End.AddMinutes(hotel.TurnoverBufferMinutes) > nextIn);

                            var candOverlapCurrent = activeAssigns.Any(a =>
                                a.RoomId == cand.Id &&
                                a.PlannedCheckInDateTime < nextOut.AddMinutes(hotel.TurnoverBufferMinutes) &&
                                requestedCheckOutDateTime.AddMinutes(hotel.TurnoverBufferMinutes) > nextIn);

                            var candOverlapClosure = activeClosures.Any(c =>
                                c.RoomId == cand.Id &&
                                c.StartDate < nextOut &&
                                (c.EndDate ?? DateTime.MaxValue) > nextIn);

                            if (!candOverlapAssign && !candOverlapCurrent && !candOverlapClosure)
                            {
                                replacements.Add(new LateCheckOutReplacementRoomDto
                                {
                                    RoomId = cand.Id,
                                    RoomNumber = cand.RoomNumber,
                                    Floor = cand.Floor.ToString(),
                                    HousekeepingStatus = cand.HousekeepingStatus.ToString()
                                });
                            }
                        }
                    }

                    conflicts.Add(new LateCheckOutRoomConflictDto
                    {
                        RoomId = assign.RoomId,
                        RoomNumber = roomNumber,
                        ConflictType = "NextBooking",
                        NextBookingId = nextBooking.Id,
                        NextBookingCode = nextBooking.BookingCode,
                        NextGuestFullName = nextBooking.GuestFullName,
                        NextPlannedCheckInDateTime = nextIn,
                        ReplacementRooms = replacements
                    });
                }
            }

            // 2. Check active room closures on this room
            var roomClosures = activeClosures.Where(c => c.RoomId == assign.RoomId).ToList();
            foreach (var closure in roomClosures)
            {
                var closureEnd = closure.EndDate ?? DateTime.MaxValue;
                if (_checkOutPolicyDomainService.HasConflictWithClosure(
                        standardCheckOutDateTime,
                        requestedCheckOutDateTime,
                        hotel.TurnoverBufferMinutes,
                        closure.StartDate,
                        closureEnd))
                {
                    conflicts.Add(new LateCheckOutRoomConflictDto
                    {
                        RoomId = assign.RoomId,
                        RoomNumber = roomNumber,
                        ConflictType = "RoomClosure",
                        ClosureReason = closure.Reason
                    });
                }
            }
        }

        return conflicts;
    }

    [Authorize(BookingHotelPermissions.Bookings.ExtendStay)]
    public async Task<PreviewExtendStayResultDto> PreviewExtendStayAsync(Guid id, PreviewExtendStayInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var booking = await GetVerifiedBookingAsync(id, input.HotelId);
        var context = await LoadExtensionEvaluationContextAsync(
            booking,
            input.NewCheckOutDate,
            input.SelectedRatePlanId,
            input.UseStandardBaseRate);

        var paymentTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var currentPayment = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions);
        var projectedTotalAmount = booking.TotalAmount + context.Evaluation.AdditionalAmount;
        var projectedPayment = _paymentDomainService.CalculatePaymentSummary(projectedTotalAmount, paymentTransactions);

        var previewDto = MapPreviewResultDto(
            booking,
            context.Hotel,
            context.RoomType,
            context.Evaluation,
            currentPayment,
            projectedTotalAmount,
            projectedPayment);

        // FR-020: Append-only AuditLog for Preview / SelectAlternativeRatePlan without mutating Booking/Inventory
        var isAlternativeChoice =
            (input.SelectedRatePlanId.HasValue && input.SelectedRatePlanId != booking.RatePlanId) ||
            input.UseStandardBaseRate;

        var auditAction = isAlternativeChoice
            ? StayOperationAuditActionType.SelectAlternativeRatePlan
            : StayOperationAuditActionType.PreviewExtendStay;

        var auditLog = new StayOperationAuditLog(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            hotelId: booking.HotelId,
            bookingId: booking.Id,
            bookingCode: booking.BookingCode,
            actionType: auditAction,
            actorUserId: CurrentUser.Id ?? Guid.Empty,
            actorUserName: ResolveCurrentActorName(),
            actionTime: Clock.Now,
            beforeValueJson: JsonSerializer.Serialize(new
            {
                checkOutDate = booking.CheckOutDate.Date.ToString("yyyy-MM-dd"),
                totalAmount = booking.TotalAmount,
                ratePlanId = booking.RatePlanId,
                ratePlanCode = booking.RatePlanCode
            }, JsonOptions),
            afterValueJson: JsonSerializer.Serialize(new
            {
                newCheckOutDate = previewDto.NewCheckOutDate.Date.ToString("yyyy-MM-dd"),
                addedNights = previewDto.AddedNights,
                appliedRatePlanId = previewDto.AppliedRatePlan?.RatePlanId,
                appliedRatePlanCode = previewDto.AppliedRatePlan?.RatePlanCode,
                additionalAmount = previewDto.AdditionalAmount,
                projectedTotalAmount = previewDto.ProjectedTotalAmount,
                hasConflicts = previewDto.HasConflicts,
                canConfirm = previewDto.CanConfirm
            }, JsonOptions));

        await _stayAuditLogRepository.InsertAsync(auditLog, autoSave: true);
        return previewDto;
    }

    [Authorize(BookingHotelPermissions.Bookings.ExtendStay)]
    public async Task<FrontdeskReservationDetailDto> ExtendStayAsync(Guid id, ConfirmExtendStayInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        if (!input.GuestAgreedToNewCharges)
        {
            throw new BusinessException("BookingHotel:ExtendStayGuestAgreementRequired");
        }

        // Pre-resolve RoomTypeId to acquire deterministic RoomType -> Booking lock
        var preBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        var lockRoomTypeId = await ResolveBookingRoomTypeIdAsync(preBooking);
        if (!lockRoomTypeId.HasValue)
        {
            throw new BusinessException("BookingHotel:ExtendStayNoActiveRoomAssignment");
        }

        using var _ = await _lockProvider.AcquireRoomTypeAndBookingLockAsync(input.HotelId, lockRoomTypeId.Value, id);

        using (var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var booking = await GetVerifiedBookingAsync(id, input.HotelId);

            if (booking.CheckOutDate.Date != input.ExpectedCurrentCheckOutDate.Date)
            {
                throw new BusinessException("BookingHotel:ExtendStayStaleBookingState")
                    .WithData("CurrentCheckOutDate", booking.CheckOutDate.ToString("dd/MM/yyyy"));
            }

            var context = await LoadExtensionEvaluationContextAsync(
                booking,
                input.NewCheckOutDate,
                input.SelectedRatePlanId,
                input.UseStandardBaseRate);

            var eval = context.Evaluation;
            if (eval.HasConflicts)
            {
                throw new BusinessException("BookingHotel:ExtendStayConflictsDetected");
            }

            if (eval.RequiresAlternativeRatePlanSelection || eval.AppliedRatePlan == null)
            {
                throw new BusinessException("BookingHotel:ExtendStayRatePlanRequired");
            }

            if (Math.Abs(eval.AdditionalAmount - input.ExpectedAdditionalAmount) >= 1m)
            {
                throw new BusinessException("BookingHotel:ExtendStayPriceChanged")
                    .WithData("UpdatedAdditionalAmount", eval.AdditionalAmount);
            }

            var previousCheckOutDate = booking.CheckOutDate.Date;
            var previousTotalAmount = booking.TotalAmount;
            var previousPaymentStatus = booking.PaymentStatus;
            var previousRatePlanId = booking.RatePlanId;
            var newTotalAmount = previousTotalAmount + eval.AdditionalAmount;

            // Update Booking dates & financial totals (keep CheckInDate and previous nights intact)
            booking.CheckOutDate = eval.NewCheckOutDate;
            booking.TotalAmount = newTotalAmount;
            booking.ExpectedPaymentAmount = newTotalAmount;
            booking.PricingSnapshotJson = AppendExtendedNightsToPricingSnapshot(booking.PricingSnapshotJson, eval.DailyPrices);

            // Recompute PaymentStatus strictly from actual PaymentTransactions (never create PaymentTransaction here!)
            var paymentTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
            var updatedPaymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions);
            booking.PaymentStatus = updatedPaymentSummary.DerivedPaymentStatus;

            // Extend ALL active RoomAssignments of this booking atomically (BR-003)
            var extendedCheckOutDt = eval.NewCheckOutDate.Date.Add(context.Hotel.StandardCheckOutTime);
            foreach (var assign in context.BookingActiveAssignments)
            {
                assign.ToDate = eval.NewCheckOutDate;
                assign.PlannedCheckOutDateTime = extendedCheckOutDt;
                await _roomAssignmentRepository.UpdateAsync(assign, autoSave: false);
            }

            await _bookingRepository.UpdateAsync(booking, autoSave: false);

            var actorName = ResolveCurrentActorName();
            var actorId = CurrentUser.Id ?? Guid.Empty;
            var dailyBreakdownJson = JsonSerializer.Serialize(
                eval.DailyPrices.Select(d => new ExtendStayDailyPriceDto
                {
                    Date = d.Date,
                    UnitPrice = d.UnitPrice,
                    RoomsCount = d.RoomsCount,
                    LineTotal = d.LineTotal
                }).ToList(),
                JsonOptions);

            var extensionRecord = new BookingStayExtension(
                id: GuidGenerator.Create(),
                tenantId: booking.TenantId,
                hotelId: booking.HotelId,
                bookingId: booking.Id,
                previousCheckOutDate: previousCheckOutDate,
                newCheckOutDate: eval.NewCheckOutDate,
                addedNights: eval.AddedNights,
                roomsCount: eval.RoomsCount,
                previousRatePlanId: previousRatePlanId,
                appliedRatePlanId: eval.AppliedRatePlan.RatePlanId,
                ratePlanCodeSnapshot: eval.AppliedRatePlan.RatePlanCode,
                ratePlanNameSnapshot: eval.AppliedRatePlan.RatePlanName,
                isAlternativeRatePlan: eval.AppliedRatePlan.IsAlternative,
                dailyBreakdownJson: dailyBreakdownJson,
                previousTotalAmount: previousTotalAmount,
                additionalAmount: eval.AdditionalAmount,
                newTotalAmount: newTotalAmount,
                notes: input.Notes,
                processedByUserId: CurrentUser.Id,
                processedByUserName: actorName);

            await _stayExtensionRepository.InsertAsync(extensionRecord, autoSave: false);

            var confirmAuditLog = new StayOperationAuditLog(
                id: GuidGenerator.Create(),
                tenantId: booking.TenantId,
                hotelId: booking.HotelId,
                bookingId: booking.Id,
                bookingCode: booking.BookingCode,
                actionType: StayOperationAuditActionType.ConfirmExtendStay,
                actorUserId: actorId,
                actorUserName: actorName,
                actionTime: Clock.Now,
                beforeValueJson: JsonSerializer.Serialize(new
                {
                    checkOutDate = previousCheckOutDate.ToString("yyyy-MM-dd"),
                    totalAmount = previousTotalAmount,
                    paymentStatus = previousPaymentStatus.ToString(),
                    ratePlanId = previousRatePlanId
                }, JsonOptions),
                afterValueJson: JsonSerializer.Serialize(new
                {
                    checkOutDate = eval.NewCheckOutDate.ToString("yyyy-MM-dd"),
                    addedNights = eval.AddedNights,
                    roomsCount = eval.RoomsCount,
                    appliedRatePlanId = eval.AppliedRatePlan.RatePlanId,
                    appliedRatePlanCode = eval.AppliedRatePlan.RatePlanCode,
                    isAlternativeRatePlan = eval.AppliedRatePlan.IsAlternative,
                    additionalAmount = eval.AdditionalAmount,
                    totalAmount = newTotalAmount,
                    totalPaidAmount = updatedPaymentSummary.TotalPaidAmount,
                    outstandingAmount = updatedPaymentSummary.OutstandingAmount,
                    paymentStatus = booking.PaymentStatus.ToString()
                }, JsonOptions),
                reason: input.Notes);

            await _stayAuditLogRepository.InsertAsync(confirmAuditLog, autoSave: false);

            await uow.SaveChangesAsync();
            await uow.CompleteAsync();
        }

        var refreshedBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        return await BuildDetailDtoAsync(refreshedBooking);
    }

    public async Task<List<BookingStayExtensionDto>> GetStayExtensionsAsync(Guid id, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        await GetVerifiedBookingAsync(id, hotelId);

        var records = await _stayExtensionRepository.GetListAsync(x => x.BookingId == id);
        return records
            .OrderByDescending(x => x.CreationTime)
            .Select(MapStayExtensionDto)
            .ToList();
    }

    private async Task<ExtensionEvaluationContext> LoadExtensionEvaluationContextAsync(
        Booking booking,
        DateTime newCheckOutDate,
        Guid? selectedRatePlanId,
        bool useStandardBaseRate)
    {
        var hotel = await _hotelRepository.GetAsync(booking.HotelId);
        var bookingActiveAssignments = await _roomAssignmentRepository.GetListAsync(a =>
            a.BookingId == booking.Id && a.IsActive);

        _extensionDomainService.ValidateEligibility(booking, bookingActiveAssignments);
        _extensionDomainService.ValidateAndCalculateAddedNights(booking.CheckOutDate, newCheckOutDate);

        var resolvedRoomTypeId = booking.RoomTypeId
            ?? bookingActiveAssignments.First().RoomTypeId;
        var roomType = await _roomTypeRepository.GetAsync(resolvedRoomTypeId);

        var roomsForRoomType = await _roomRepository.GetListAsync(r =>
            r.HotelId == booking.HotelId && r.RoomTypeId == roomType.Id);

        var assignedRoomIds = bookingActiveAssignments.Select(a => a.RoomId).Distinct().ToList();
        var missingAssignedIds = assignedRoomIds.Except(roomsForRoomType.Select(r => r.Id)).ToList();
        var extraAssignedRooms = missingAssignedIds.Count > 0
            ? await _roomRepository.GetListAsync(r => missingAssignedIds.Contains(r.Id))
            : new List<Room>();

        var currentCheckOut = booking.CheckOutDate.Date;
        var targetCheckOut = newCheckOutDate.Date;

        var closures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == booking.HotelId &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
            c.StartDate < targetCheckOut &&
            (!c.EndDate.HasValue || c.EndDate.Value > currentCheckOut));

        var inventoryBookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == booking.HotelId &&
            (b.BookingStatus == BookingStatus.PendingConfirmation ||
             b.BookingStatus == BookingStatus.PendingPayment ||
             b.BookingStatus == BookingStatus.Confirmed ||
             b.BookingStatus == BookingStatus.CheckedIn) &&
            b.CheckInDate <= targetCheckOut &&
            b.CheckOutDate > currentCheckOut);

        var inventoryBookingIds = inventoryBookings.Select(b => b.Id).ToList();
        var hotelActiveAssignments = inventoryBookingIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a =>
                a.IsActive &&
                inventoryBookingIds.Contains(a.BookingId) &&
                a.FromDate <= targetCheckOut &&
                a.ToDate > currentCheckOut)
            : new List<RoomAssignment>();

        var masterRatePlans = await _ratePlanRepository.GetListAsync(rp => rp.TenantId == hotel.TenantId);
        var hotelRatePlans = await _hotelRatePlanRepository.GetListAsync(hp =>
            hp.HotelId == booking.HotelId && hp.RoomTypeId == roomType.Id);
        var priceOverrides = await _priceOverrideRepository.GetListAsync(o =>
            o.HotelId == booking.HotelId &&
            o.RoomTypeId == roomType.Id &&
            o.StartDate <= targetCheckOut &&
            o.EndDate >= currentCheckOut);

        var evaluation = _extensionDomainService.EvaluateExtension(
            booking: booking,
            roomType: roomType,
            hotelTenantId: hotel.TenantId,
            newCheckOutDate: targetCheckOut,
            selectedRatePlanId: selectedRatePlanId,
            useStandardBaseRate: useStandardBaseRate,
            bookingActiveAssignments: bookingActiveAssignments,
            roomsForRoomType: roomsForRoomType,
            allAssignedRooms: roomsForRoomType.Concat(extraAssignedRooms).ToList(),
            hotelClosures: closures,
            hotelInventoryBookings: inventoryBookings,
            hotelActiveAssignments: hotelActiveAssignments,
            tenantMasterRatePlans: masterRatePlans,
            hotelRatePlansForRoomType: hotelRatePlans,
            priceOverridesForRoomType: priceOverrides,
            standardCheckInTime: hotel.StandardCheckInTime,
            standardCheckOutTime: hotel.StandardCheckOutTime,
            turnoverBufferMinutes: hotel.TurnoverBufferMinutes);

        return new ExtensionEvaluationContext
        {
            Hotel = hotel,
            RoomType = roomType,
            BookingActiveAssignments = bookingActiveAssignments,
            Evaluation = evaluation
        };
    }

    private async Task<Booking> GetVerifiedBookingAsync(Guid id, Guid hotelId)
    {
        var booking = await _bookingRepository.GetAsync(id);
        if (booking.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }
        return booking;
    }

    private async Task<Guid?> ResolveBookingRoomTypeIdAsync(Booking booking)
    {
        if (booking.RoomTypeId.HasValue)
        {
            return booking.RoomTypeId.Value;
        }

        var existingAssigns = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id);
        var latest = existingAssigns.OrderByDescending(a => a.IsActive).ThenByDescending(a => a.CreationTime).FirstOrDefault();
        return latest?.RoomTypeId;
    }

    private async Task ValidateRoomScheduleFreeAsync(
        Booking booking,
        Hotel hotel,
        Room targetRoom,
        DateTime plannedIn,
        DateTime plannedOut)
    {
        var roomActiveAssignments = await _roomAssignmentRepository.GetListAsync(a => a.RoomId == targetRoom.Id && a.IsActive);
        var conflict = _stayDomainService.FindConflictingAssignment(
            plannedIn,
            plannedOut,
            roomActiveAssignments,
            booking.Id,
            hotel.TurnoverBufferMinutes,
            hotel);
        if (conflict != null)
        {
            var conflictBooking = await _bookingRepository.FindAsync(conflict.Assignment.BookingId);
            if (conflict.Status == TimelineTurnoverStatus.InsufficientBuffer)
            {
                throw new BusinessException("BookingHotel:RoomTurnoverBufferConflict")
                    .WithData("RoomNumber", targetRoom.RoomNumber)
                    .WithData("GapMinutes", conflict.GapMinutes)
                    .WithData("RequiredBufferMinutes", hotel.TurnoverBufferMinutes)
                    .WithData("ConflictingBookingCode", conflictBooking?.BookingCode ?? conflict.Assignment.BookingId.ToString());
            }

            throw new BusinessException("BookingHotel:FrontdeskRoomOverlapConflict")
                .WithData("RoomNumber", targetRoom.RoomNumber);
        }

        var closures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == booking.HotelId &&
            c.RoomId == targetRoom.Id &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active));
        if (_stayDomainService.HasOverlapWithClosures(plannedIn, plannedOut, closures))
        {
            throw new BusinessException("BookingHotel:FrontdeskRoomOverlapConflict")
                .WithData("RoomNumber", targetRoom.RoomNumber);
        }
    }

    private async Task AssignRoomsInternalAsync(
        Booking booking,
        Hotel hotel,
        IReadOnlyList<Guid> requestedRoomIds,
        bool requireReadyHousekeeping,
        string? auditReason,
        bool recordAudit,
        DateTime? overridePlannedCheckInDateTime = null)
    {
        var existingAssignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var existingByRoomId = existingAssignments.ToDictionary(a => a.RoomId);
        var requestedSet = requestedRoomIds.ToHashSet();

        var requiredRoomTypeId = await ResolveBookingRoomTypeIdAsync(booking);
        var (defaultPlannedIn, plannedOut) = existingAssignments.Count > 0
            ? _stayDomainService.GetEffectivePlannedWindow(existingAssignments[0], hotel)
            : _stayDomainService.ResolvePlannedWindow(booking.CheckInDate, booking.CheckOutDate, hotel);
        var plannedIn = overridePlannedCheckInDateTime ?? defaultPlannedIn;

        var targetRooms = requestedRoomIds.Count > 0
            ? await _roomRepository.GetListAsync(r => requestedRoomIds.Contains(r.Id))
            : new List<Room>();
        var targetRoomDict = targetRooms.ToDictionary(r => r.Id);

        if (targetRooms.Count != requestedRoomIds.Count)
        {
            throw new BusinessException("BookingHotel:FrontdeskRoomUnavailable");
        }

        foreach (var roomId in requestedRoomIds)
        {
            var targetRoom = targetRoomDict[roomId];
            if (targetRoom.HotelId != booking.HotelId)
            {
                throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
            }

            if (!requiredRoomTypeId.HasValue)
            {
                requiredRoomTypeId = targetRoom.RoomTypeId;
            }

            _stayDomainService.ValidateRoomEligibleForAssignment(
                targetRoom,
                requiredRoomTypeId,
                requireReadyHousekeeping: requireReadyHousekeeping,
                allowOccupied: !requireReadyHousekeeping || (existingByRoomId.ContainsKey(roomId) && booking.BookingStatus == BookingStatus.CheckedIn));

            await ValidateRoomScheduleFreeAsync(booking, hotel, targetRoom, plannedIn, plannedOut);
        }

        var oldRoomIds = new List<Guid>();
        var beforeRoomNumbers = new List<string>();
        if (existingAssignments.Count > 0)
        {
            var prevIds = existingAssignments.Select(a => a.RoomId).Distinct().ToList();
            var prevRooms = await _roomRepository.GetListAsync(r => prevIds.Contains(r.Id));
            beforeRoomNumbers = prevRooms
                .Select(r => r.RoomNumber)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // Deactivate only rooms removed from the selection (preserve untouched assignments)
        foreach (var oldAssign in existingAssignments)
        {
            if (!requestedSet.Contains(oldAssign.RoomId))
            {
                oldAssign.IsActive = false;
                await _roomAssignmentRepository.UpdateAsync(oldAssign);
                oldRoomIds.Add(oldAssign.RoomId);
            }
        }

        // Insert only newly added rooms
        foreach (var roomId in requestedRoomIds)
        {
            var targetRoom = targetRoomDict[roomId];
            if (!existingByRoomId.TryGetValue(roomId, out var preservedAssignment))
            {
                var newAssignment = new RoomAssignment(
                    GuidGenerator.Create(),
                    booking.Id,
                    targetRoom.Id,
                    targetRoom.RoomTypeId,
                    booking.CheckInDate,
                    booking.CheckOutDate,
                    isActive: true,
                    tenantId: CurrentTenant.Id,
                    plannedCheckInDateTime: plannedIn,
                    plannedCheckOutDateTime: plannedOut);
                await _roomAssignmentRepository.InsertAsync(newAssignment);
            }
            else if (overridePlannedCheckInDateTime.HasValue &&
                     preservedAssignment.PlannedCheckInDateTime != plannedIn)
            {
                preservedAssignment.PlannedCheckInDateTime = plannedIn;
                await _roomAssignmentRepository.UpdateAsync(preservedAssignment);
            }

            if (booking.BookingStatus == BookingStatus.CheckedIn)
            {
                targetRoom.OccupancyStatus = RoomOccupancyStatus.Occupied;
                await _roomRepository.UpdateAsync(targetRoom);
            }
            else if (targetRoom.OccupancyStatus == RoomOccupancyStatus.Vacant)
            {
                targetRoom.OccupancyStatus = RoomOccupancyStatus.Reserved;
                await _roomRepository.UpdateAsync(targetRoom);
            }
        }

        if (!booking.RoomTypeId.HasValue && requiredRoomTypeId.HasValue)
        {
            booking.RoomTypeId = requiredRoomTypeId.Value;
        }
        booking.RoomAssignmentStatus = _stayDomainService.ResolveRoomAssignmentStatus(booking.RoomsCount, requestedRoomIds.Count);

        if (recordAudit)
        {
            var afterRoomNumbers = targetRooms
                .Select(r => r.RoomNumber)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var auditLog = new StayOperationAuditLog(
                id: GuidGenerator.Create(),
                tenantId: booking.TenantId,
                hotelId: booking.HotelId,
                bookingId: booking.Id,
                bookingCode: booking.BookingCode,
                actionType: StayOperationAuditActionType.AssignRooms,
                actorUserId: CurrentUser.Id ?? Guid.Empty,
                actorUserName: ResolveCurrentActorName(),
                actionTime: Clock.Now,
                beforeValueJson: JsonSerializer.Serialize(new { roomNumbers = beforeRoomNumbers }, JsonOptions),
                afterValueJson: JsonSerializer.Serialize(new { roomNumbers = afterRoomNumbers, roomAssignmentStatus = booking.RoomAssignmentStatus.ToString() }, JsonOptions),
                reason: auditReason?.Trim());
            await _stayAuditLogRepository.InsertAsync(auditLog);
        }

        if (oldRoomIds.Count > 0 && CurrentUnitOfWork != null)
        {
            await CurrentUnitOfWork.SaveChangesAsync();
        }

        foreach (var oldRoomId in oldRoomIds.Distinct())
        {
            await RecalculateRoomOccupancyStatusAsync(oldRoomId);
        }
    }

    private async Task RecalculateRoomOccupancyStatusAsync(Guid roomId, bool setReadyAfterCheckOut = false)
    {
        var room = await _roomRepository.FindAsync(roomId);
        if (room == null)
        {
            return;
        }

        if (setReadyAfterCheckOut)
        {
            room.HousekeepingStatus = HousekeepingStatus.Clean;
        }

        if (room.OccupancyStatus == RoomOccupancyStatus.Blocked)
        {
            await _roomRepository.UpdateAsync(room);
            return;
        }

        var activeAssigns = await _roomAssignmentRepository.GetListAsync(a => a.RoomId == roomId && a.IsActive);
        if (activeAssigns.Count == 0)
        {
            room.OccupancyStatus = RoomOccupancyStatus.Vacant;
            await _roomRepository.UpdateAsync(room);
            return;
        }

        var bIds = activeAssigns.Select(a => a.BookingId).Distinct().ToList();
        var activeBookings = await _bookingRepository.GetListAsync(b => bIds.Contains(b.Id));

        if (activeBookings.Any(b => b.BookingStatus == BookingStatus.CheckedIn))
        {
            room.OccupancyStatus = RoomOccupancyStatus.Occupied;
        }
        else if (activeBookings.Any(b => b.BookingStatus == BookingStatus.Confirmed || b.BookingStatus == BookingStatus.PendingConfirmation))
        {
            room.OccupancyStatus = RoomOccupancyStatus.Reserved;
        }
        else
        {
            room.OccupancyStatus = RoomOccupancyStatus.Vacant;
        }

        await _roomRepository.UpdateAsync(room);
    }

    private async Task<FrontdeskReservationDetailDto> BuildDetailDtoAsync(Booking booking)
    {
        var hotel = await _hotelRepository.FindAsync(booking.HotelId);
        var assigns = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id);
        var activeAssigns = assigns.Where(a => a.IsActive).ToList();
        var activeAssign = activeAssigns.FirstOrDefault();
        var displayAssigns = _stayDomainService.ResolveDisplayAssignments(booking, assigns);
        var primaryDisplayAssign = displayAssigns.FirstOrDefault();
        var latestAssign = primaryDisplayAssign ?? assigns.OrderByDescending(a => a.LastModificationTime ?? a.CreationTime).FirstOrDefault();

        var displayRoomIds = displayAssigns.Select(a => a.RoomId).Distinct().ToList();
        var displayRooms = displayRoomIds.Count > 0
            ? await _roomRepository.GetListAsync(r => displayRoomIds.Contains(r.Id))
            : new List<Room>();
        var displayRoomDict = displayRooms.ToDictionary(r => r.Id);

        Room? assignedRoom = primaryDisplayAssign != null && displayRoomDict.TryGetValue(primaryDisplayAssign.RoomId, out var rFound)
            ? rFound
            : null;
        var assignedRoomItems = displayAssigns
            .Select(a =>
            {
                if (!displayRoomDict.TryGetValue(a.RoomId, out var rm))
                {
                    return null;
                }
                var (pIn, pOut) = _stayDomainService.GetEffectivePlannedWindow(a, hotel);
                var rmReady = _stayDomainService.ComputeRoomRackStatus(rm) is FrontdeskRoomRackStatus.Ready or FrontdeskRoomRackStatus.Reserved;
                return new FrontdeskAssignedRoomItemDto
                {
                    RoomId = rm.Id,
                    RoomNumber = rm.RoomNumber,
                    Floor = rm.Floor,
                    IsReadyForCheckIn = rmReady,
                    PlannedCheckInDateTime = pIn,
                    PlannedCheckOutDateTime = pOut
                };
            })
            .Where(x => x != null)
            .Select(x => x!)
            .GroupBy(x => x.RoomId)
            .Select(g => g.First())
            .OrderBy(x => x.RoomNumber, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var assignedRoomIds = assignedRoomItems.Select(x => x.RoomId).ToList();
        var assignedRoomNumbers = assignedRoomItems.Select(x => x.RoomNumber).ToList();
        var (plannedIn, plannedOut) = primaryDisplayAssign != null
            ? _stayDomainService.GetEffectivePlannedWindow(primaryDisplayAssign, hotel)
            : _stayDomainService.ResolvePlannedWindow(booking.CheckInDate, booking.CheckOutDate, hotel);

        var resolvedRoomTypeId = booking.RoomTypeId ?? latestAssign?.RoomTypeId ?? assignedRoom?.RoomTypeId;
        var roomType = resolvedRoomTypeId.HasValue ? await _roomTypeRepository.FindAsync(resolvedRoomTypeId.Value) : null;

        var isReady = booking.BookingStatus != BookingStatus.Completed &&
            activeAssigns.Count >= Math.Max(1, booking.RoomsCount) &&
            activeAssigns.All(a => displayRoomDict.TryGetValue(a.RoomId, out var rm) &&
                (_stayDomainService.ComputeRoomRackStatus(rm) is FrontdeskRoomRackStatus.Ready or FrontdeskRoomRackStatus.Reserved));

        var paymentTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions);
        var paymentDtos = paymentTransactions
            .OrderByDescending(p => p.CreationTime)
            .Select(BookingPaymentAppService.MapToDto)
            .ToList();

        var extensions = await _stayExtensionRepository.GetListAsync(e => e.BookingId == booking.Id);
        var extensionDtos = extensions
            .OrderByDescending(e => e.CreationTime)
            .Select(MapStayExtensionDto)
            .ToList();

        var auditLogs = await _stayAuditLogRepository.GetListAsync(l => l.BookingId == booking.Id);
        var auditLogDtos = auditLogs
            .OrderByDescending(l => l.ActionTime)
            .Select(MapAuditLogDto)
            .ToList();

        var canCheckoutWithOutstandingBalance = await AuthorizationService.IsGrantedAsync(
            BookingHotelPermissions.Bookings.AllowCheckoutWithOutstandingBalance);

        var roomGuests = (await _bookingRoomGuestRepository.GetListAsync(g => g.BookingId == booking.Id))
            .OrderBy(g => g.RoomIndex)
            .ToList();
        var primaryGuest = roomGuests.FirstOrDefault(g => g.RoomIndex == 1) ?? roomGuests.FirstOrDefault();
        var isForSomeoneElse = booking.IsBookingForSomeoneElse || (primaryGuest != null && !primaryGuest.IsSameAsBooker);
        var stayingGuestName = ResolveStayingGuestName(booking, primaryGuest);
        var (stayingGuestPhone, stayingGuestEmail) = ResolveStayingGuestContact(booking, primaryGuest, isForSomeoneElse);

        var hotelForCancel = await _hotelRepository.FindAsync(booking.HotelId);
        var hotelNowForCancel = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotelForCancel?.TimeZoneId);
        var stdCheckInForCancel = hotelForCancel?.StandardCheckInTime ?? new TimeSpan(14, 0, 0);
        var (isRefundable, cutoffHours) = await ResolveRatePlanCancellationPolicyAsync(booking);
        var cancelEval = CustomerBookingDomainService.EvaluateCancellationRefund(
            booking,
            isRefundable,
            cutoffHours,
            stdCheckInForCancel,
            hotelNowForCancel,
            paymentSummary.TotalPaidAmount);

        return new FrontdeskReservationDetailDto
        {
            Id = booking.Id,
            HotelId = booking.HotelId,
            BookingCode = booking.BookingCode,
            GuestId = booking.GuestId,
            GuestKey = _stayDomainService.NormalizeGuestKey(booking.GuestId, booking.GuestPhone, booking.Id),
            GuestFullName = stayingGuestName,
            GuestPhone = stayingGuestPhone,
            GuestEmail = stayingGuestEmail,
            IsBookingForSomeoneElse = isForSomeoneElse,
            BookerFullName = booking.GuestFullName,
            BookerPhone = booking.GuestPhone,
            BookerEmail = booking.GuestEmail,
            RoomGuests = roomGuests.Select(g => new FrontdeskBookingRoomGuestDto
            {
                RoomIndex = g.RoomIndex,
                GuestFullName = g.GuestFullName,
                GuestNationality = g.GuestNationality,
                GuestContactInfo = g.GuestContactInfo,
                IsSameAsBooker = g.IsSameAsBooker
            }).ToList(),
            GuestIdentityNumberMasked = booking.GuestIdentityNumberMasked,
            IsIdentityVerified = booking.IsIdentityVerified,
            RoomTypeId = resolvedRoomTypeId,
            RoomTypeName = roomType?.Name ?? string.Empty,
            AssignedRoomId = assignedRoom?.Id,
            AssignedRoomNumber = assignedRoom?.RoomNumber,
            AssignedRoomIds = assignedRoomIds,
            AssignedRoomNumbers = assignedRoomNumbers,
            AssignedRooms = assignedRoomItems,
            AssignedRoomFloor = assignedRoom?.Floor,
            AssignedRoomIsReady = isReady,
            RoomsCount = Math.Max(1, booking.RoomsCount),
            CheckInDate = booking.CheckInDate,
            CheckOutDate = booking.CheckOutDate,
            PlannedCheckInDateTime = plannedIn,
            PlannedCheckOutDateTime = plannedOut,
            ActualCheckInTime = booking.ActualCheckInTime,
            ActualCheckOutTime = booking.ActualCheckOutTime,
            BookingStatus = booking.BookingStatus,
            PaymentStatus = booking.PaymentStatus,
            RoomAssignmentStatus = booking.RoomAssignmentStatus,
            TotalAmount = booking.TotalAmount,
            DepositAmount = booking.DepositAmount,
            TotalPaidAmount = paymentSummary.TotalPaidAmount,
            OutstandingAmount = paymentSummary.OutstandingAmount,
            SpecialRequests = booking.SpecialRequests,
            FrontdeskNotes = booking.FrontdeskNotes,
            CancellationReason = booking.CancellationReason,
            IsRefundable = isRefundable,
            CancellationCutoffHours = cutoffHours,
            CancellationPolicyOutcome = cancelEval.PolicyOutcome,
            EstimatedCancellationRefundAmount = cancelEval.RefundDueAmount,
            CancellationRefundDueAmount = booking.CancellationRefundDueAmount,
            CancellationRefundStatus = booking.CancellationRefundStatus,
            CancellationRefundedAt = booking.CancellationRefundedAt,
            CancellationRefundedByUserName = booking.CancellationRefundedByUserName,
            CancellationRefundMethod = booking.CancellationRefundMethod,
            CancellationRefundNotes = booking.CancellationRefundNotes,
            RejectionReason = booking.RejectionReason,
            OutstandingCheckoutReason = booking.OutstandingCheckoutReason,
            OutstandingCheckoutApprovedByUserName = booking.OutstandingCheckoutApprovedByUserName,
            OutstandingCheckoutTime = booking.OutstandingCheckoutTime,
            OutstandingAmountAtCheckout = booking.OutstandingAmountAtCheckout,
            CanCheckoutWithOutstandingBalance = canCheckoutWithOutstandingBalance,
            IsEarlyCheckIn = booking.IsEarlyCheckIn,
            EarlyCheckInMinutes = booking.EarlyCheckInMinutes,
            EarlyCheckInFee = booking.EarlyCheckInFee,
            EarlyCheckInOriginalFee = booking.EarlyCheckInOriginalFee,
            EarlyCheckInWaived = booking.EarlyCheckInWaived,
            EarlyCheckInWaivedReason = booking.EarlyCheckInWaivedReason,
            EarlyCheckInWaivedByUserName = booking.EarlyCheckInWaivedByUserName,
            EarlyCheckInApprovalTicketId = booking.EarlyCheckInApprovalTicketId,
            IsEarlyCheckOut = booking.IsEarlyCheckOut,
            OriginalCheckOutDate = booking.OriginalCheckOutDate,
            EarlyCheckOutReleasedNights = booking.EarlyCheckOutReleasedNights,
            EarlyCheckOutPenaltyAmount = booking.EarlyCheckOutPenaltyAmount,
            EarlyCheckOutOriginalPenaltyAmount = booking.EarlyCheckOutOriginalPenaltyAmount,
            EarlyCheckOutPenaltyWaived = booking.EarlyCheckOutPenaltyWaived,
            EarlyCheckOutPenaltyWaivedReason = booking.EarlyCheckOutPenaltyWaivedReason,
            EarlyCheckOutPenaltyWaivedByUserName = booking.EarlyCheckOutPenaltyWaivedByUserName,
            EarlyCheckOutApprovalTicketId = booking.EarlyCheckOutApprovalTicketId,
            EarlyCheckOutRefundDueAmount = booking.EarlyCheckOutRefundDueAmount,
            EarlyCheckOutRefundStatus = booking.EarlyCheckOutRefundStatus,
            EarlyCheckOutRefundedAt = booking.EarlyCheckOutRefundedAt,
            EarlyCheckOutRefundedByUserName = booking.EarlyCheckOutRefundedByUserName,
            EarlyCheckOutRefundMethod = booking.EarlyCheckOutRefundMethod,
            EarlyCheckOutRefundNotes = booking.EarlyCheckOutRefundNotes,
            IsLateCheckOut = booking.IsLateCheckOut,
            ApprovedLateCheckOutTime = booking.ApprovedLateCheckOutTime.HasValue
                ? CheckOutPolicyDomainService.FormatHm(booking.ApprovedLateCheckOutTime.Value)
                : null,
            LateCheckOutMinutes = booking.LateCheckOutMinutes,
            LateCheckOutFee = booking.LateCheckOutFee,
            LateCheckOutOriginalFee = booking.LateCheckOutOriginalFee,
            LateCheckOutWaived = booking.LateCheckOutWaived,
            LateCheckOutWaivedReason = booking.LateCheckOutWaivedReason,
            LateCheckOutWaivedByUserName = booking.LateCheckOutWaivedByUserName,
            LateCheckOutApprovalTicketId = booking.LateCheckOutApprovalTicketId,
            CreationTime = booking.CreationTime,
            LastModificationTime = booking.LastModificationTime,
            PaymentTransactions = paymentDtos,
            StayExtensions = extensionDtos,
            StayAuditLogs = auditLogDtos,
            ParentBookingId = booking.ParentBookingId,
            ParentBookingCode = booking.ParentBookingId.HasValue
                ? (await _bookingRepository.FindAsync(booking.ParentBookingId.Value))?.BookingCode
                : null,
            LinkedBookings = await BuildLinkedStayGroupSummariesAsync(booking),
            RoomAdditions = (await _roomAdditionRepository.GetListAsync(a =>
                    a.ParentBookingId == booking.Id || a.LinkedBookingId == booking.Id))
                .OrderByDescending(a => a.CreationTime)
                .Select(MapRoomAdditionDto)
                .ToList()
        };
    }

    public async Task<PreviewAddRoomResultDto> PreviewAddRoomAsync(Guid id, PreviewAddRoomInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var parentBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        var eval = await EvaluateAddRoomAsync(
            parentBooking,
            input.RoomTypeId,
            input.SelectedRatePlanId,
            input.UseStandardBaseRate,
            input.CheckInDate,
            input.CheckOutDate,
            input.RoomsCount);

        return eval.Preview;
    }

    [Authorize(BookingHotelPermissions.Bookings.CheckIn)]
    public async Task<ConfirmAddRoomResultDto> ConfirmAddRoomAsync(Guid id, ConfirmAddRoomInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var preBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        using var _ = await _lockProvider.AcquireRoomTypeAndBookingLockAsync(input.HotelId, input.RoomTypeId, preBooking.Id);

        Guid? createdLinkedBookingId = null;
        BookingRoomAdditionDto additionDto;
        BookingRoomAdditionMode appliedMode;

        using (var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            var parentBooking = await GetVerifiedBookingAsync(id, input.HotelId);
            var eval = await EvaluateAddRoomAsync(
                parentBooking,
                input.RoomTypeId,
                input.SelectedRatePlanId,
                input.UseStandardBaseRate,
                input.CheckInDate,
                input.CheckOutDate,
                input.RoomsCount);

            if (!eval.Preview.CanAddRoom)
            {
                throw new BusinessException(eval.Preview.BlockReasonKey ?? "BookingHotel:AddRoomInventoryUnavailable");
            }

            _roomAdditionDomainService.ValidateConfirmationGuards(
                input.GuestAgreedToNewCharges,
                eval.Preview.AdditionalAmount,
                input.ExpectedAdditionalAmount);

            var selectedRoomIds = (input.SelectedRoomIds ?? new List<Guid>()).Distinct().ToList();
            _roomAdditionDomainService.ValidatePhysicalRoomSelection(
                eval.Preview.IsImmediateCheckIn,
                input.RoomsCount,
                selectedRoomIds);

            var selectableById = eval.Preview.PhysicalRoomOptions
                .ToDictionary(r => r.RoomId);

            var chosenRoomNumbers = new List<string>();
            foreach (var roomId in selectedRoomIds)
            {
                if (!selectableById.TryGetValue(roomId, out var option) || !option.IsSelectable)
                {
                    var roomNum = selectableById.TryGetValue(roomId, out var opt) ? opt.RoomNumber : roomId.ToString();
                    throw new BusinessException("BookingHotel:AddRoomPhysicalRoomUnavailable")
                        .WithData("0", roomNum);
                }
                chosenRoomNumbers.Add(option.RoomNumber);
            }

            var nowUtc = Clock.Now;
            var hotelNow = HotelTimeZoneHelper.GetHotelNow(nowUtc, eval.Hotel.TimeZoneId);
            var actorId = CurrentUser.Id ?? Guid.Empty;
            var actorName = ResolveCurrentActorName();
            var checkInDate = eval.Preview.CheckInDate.Date;
            var checkOutDate = eval.Preview.CheckOutDate.Date;
            var plannedCheckIn = eval.Preview.IsImmediateCheckIn
                ? hotelNow
                : checkInDate.Add(eval.Hotel.StandardCheckInTime);
            var plannedCheckOut = checkOutDate.Add(eval.Hotel.StandardCheckOutTime);
            var assignedRoomsSnapshot = chosenRoomNumbers.Count > 0
                ? string.Join(", ", chosenRoomNumbers)
                : null;
            var dailyJson = JsonSerializer.Serialize(eval.Preview.DailyPrices, JsonOptions);

            appliedMode = eval.Preview.Mode;

            if (appliedMode == BookingRoomAdditionMode.SameBookingMerge)
            {
                var beforeJson = JsonSerializer.Serialize(new
                {
                    roomsCount = parentBooking.RoomsCount,
                    totalAmount = parentBooking.TotalAmount,
                    paymentStatus = parentBooking.PaymentStatus.ToString()
                }, JsonOptions);

                var existingGuests = await _bookingRoomGuestRepository.GetListAsync(g => g.BookingId == parentBooking.Id);
                var nextRoomIndex = existingGuests.Count > 0 ? existingGuests.Max(g => g.RoomIndex) + 1 : parentBooking.RoomsCount + 1;

                foreach (var roomId in selectedRoomIds)
                {
                    var assign = new RoomAssignment(
                        GuidGenerator.Create(),
                        parentBooking.Id,
                        roomId,
                        eval.TargetRoomType.Id,
                        checkInDate,
                        checkOutDate,
                        isActive: true,
                        tenantId: parentBooking.TenantId,
                        plannedCheckInDateTime: plannedCheckIn,
                        plannedCheckOutDateTime: plannedCheckOut);
                    await _roomAssignmentRepository.InsertAsync(assign);
                }

                for (var i = 0; i < input.RoomsCount; i++)
                {
                    var guestInput = input.RoomGuests.ElementAtOrDefault(i);
                    var isSame = guestInput == null || guestInput.IsSameAsBooker || string.IsNullOrWhiteSpace(guestInput.GuestFullName);
                    var guestName = isSame ? parentBooking.GuestFullName : guestInput!.GuestFullName!.Trim();
                    var guestContact = isSame
                        ? (string.IsNullOrWhiteSpace(parentBooking.GuestPhone) ? parentBooking.GuestEmail : parentBooking.GuestPhone)
                        : guestInput!.GuestContactInfo?.Trim();
                    await _bookingRoomGuestRepository.InsertAsync(new BookingRoomGuest(
                        GuidGenerator.Create(),
                        parentBooking.Id,
                        nextRoomIndex + i,
                        guestName,
                        isSameAsBooker: isSame,
                        guestNationality: guestInput?.GuestNationality?.Trim(),
                        guestContactInfo: guestContact,
                        tenantId: parentBooking.TenantId));
                }

                parentBooking.RoomsCount = Math.Max(1, parentBooking.RoomsCount) + input.RoomsCount;
                parentBooking.TotalAmount += eval.Preview.AdditionalAmount;
                var parentPayments = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == parentBooking.Id);
                var updatedPaymentSummary = _paymentDomainService.CalculatePaymentSummary(parentBooking.TotalAmount, parentPayments);
                parentBooking.PaymentStatus = updatedPaymentSummary.TotalPaidAmount <= 0m
                    ? PaymentStatus.Unpaid
                    : updatedPaymentSummary.OutstandingAmount <= 0m
                        ? PaymentStatus.Paid
                        : PaymentStatus.PartiallyPaid;
                await _bookingRepository.UpdateAsync(parentBooking);

                var addition = new BookingRoomAddition(
                    GuidGenerator.Create(),
                    parentBooking.TenantId,
                    parentBooking.HotelId,
                    parentBooking.Id,
                    linkedBookingId: null,
                    linkedBookingCode: null,
                    BookingRoomAdditionMode.SameBookingMerge,
                    eval.TargetRoomType.Id,
                    eval.TargetRoomType.Name,
                    eval.Preview.SelectedRatePlanId,
                    eval.Preview.SelectedRatePlanCode,
                    eval.Preview.SelectedRatePlanName,
                    checkInDate,
                    checkOutDate,
                    eval.Preview.Nights,
                    input.RoomsCount,
                    assignedRoomsSnapshot,
                    dailyJson,
                    eval.Preview.AdditionalAmount,
                    input.Notes,
                    actorId,
                    actorName);
                await _roomAdditionRepository.InsertAsync(addition);

                var afterJson = JsonSerializer.Serialize(new
                {
                    mode = appliedMode.ToString(),
                    addedRoomsCount = input.RoomsCount,
                    assignedRoomNumbers = assignedRoomsSnapshot,
                    additionalAmount = eval.Preview.AdditionalAmount,
                    roomsCount = parentBooking.RoomsCount,
                    totalAmount = parentBooking.TotalAmount,
                    paymentStatus = parentBooking.PaymentStatus.ToString()
                }, JsonOptions);

                await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
                    GuidGenerator.Create(),
                    parentBooking.TenantId,
                    parentBooking.HotelId,
                    parentBooking.Id,
                    parentBooking.BookingCode,
                    StayOperationAuditActionType.AddRoomInHouse,
                    actorId,
                    actorName,
                    nowUtc,
                    beforeJson,
                    afterJson,
                    input.Notes));

                additionDto = MapRoomAdditionDto(addition);
            }
            else
            {
                var linkedCode = $"BH-{hotelNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
                var linkedStatus = eval.Preview.IsImmediateCheckIn ? BookingStatus.CheckedIn : BookingStatus.Confirmed;
                var linkedAssignStatus = selectedRoomIds.Count >= input.RoomsCount
                    ? RoomAssignmentStatus.Assigned
                    : RoomAssignmentStatus.Unassigned;

                var firstGuestInput = input.RoomGuests.FirstOrDefault();
                var isForSomeoneElse = firstGuestInput != null && !firstGuestInput.IsSameAsBooker && !string.IsNullOrWhiteSpace(firstGuestInput.GuestFullName);

                var linkedSnapshot = JsonSerializer.Serialize(new
                {
                    hotelName = eval.Hotel.Name,
                    hotelCity = eval.Hotel.City,
                    hotelAddress = eval.Hotel.Address,
                    hotelPhone = eval.Hotel.Phone,
                    hotelEmail = eval.Hotel.Email,
                    hotelStarRating = eval.Hotel.StarRating,
                    standardCheckInTime = CheckOutPolicyDomainService.FormatHm(eval.Hotel.StandardCheckInTime),
                    standardCheckOutTime = CheckOutPolicyDomainService.FormatHm(eval.Hotel.StandardCheckOutTime),
                    roomTypeName = eval.TargetRoomType.Name,
                    isRefundable = eval.SelectedRateOption?.IsRefundable ?? true,
                    cancellationCutoffHours = eval.SelectedRateOption?.CancellationCutoffHours ?? 0,
                    includesBreakfast = eval.SelectedRateOption?.IncludesBreakfast ?? false,
                    dailyPrices = eval.Preview.DailyPrices.Select(d => new
                    {
                        date = d.Date.ToString("yyyy-MM-dd"),
                        price = d.UnitPrice
                    }).ToList()
                }, JsonOptions);

                var linkedBooking = new Booking(
                    GuidGenerator.Create(),
                    parentBooking.HotelId,
                    linkedCode,
                    parentBooking.GuestFullName,
                    parentBooking.GuestPhone,
                    parentBooking.GuestEmail,
                    checkInDate,
                    checkOutDate,
                    eval.Preview.AdditionalAmount,
                    depositAmount: 0m,
                    bookingStatus: linkedStatus,
                    paymentStatus: PaymentStatus.Unpaid,
                    roomAssignmentStatus: linkedAssignStatus,
                    isDirectBooking: true,
                    guestIdentityNumberMasked: parentBooking.GuestIdentityNumberMasked,
                    specialRequests: null,
                    guestId: parentBooking.GuestId,
                    tenantId: parentBooking.TenantId,
                    roomTypeId: eval.TargetRoomType.Id)
                {
                    ParentBookingId = parentBooking.Id,
                    RatePlanId = eval.Preview.SelectedRatePlanId,
                    RatePlanCode = eval.Preview.SelectedRatePlanCode,
                    RatePlanName = eval.Preview.SelectedRatePlanName,
                    RoomsCount = input.RoomsCount,
                    AdultsCount = Math.Max(1, input.RoomsCount * Math.Min(2, Math.Max(1, eval.TargetRoomType.MaxOccupancy))),
                    ChildrenCount = 0,
                    BookerCountry = parentBooking.BookerCountry,
                    IsBookingForSomeoneElse = isForSomeoneElse,
                    IsIdentityVerified = parentBooking.IsIdentityVerified,
                    ActualCheckInTime = eval.Preview.IsImmediateCheckIn ? nowUtc : null,
                    ExpectedPaymentAmount = eval.Preview.AdditionalAmount,
                    PaymentPolicy = BookingPaymentPolicy.PayAtHotel,
                    PricingSnapshotJson = linkedSnapshot,
                    FrontdeskNotes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim()
                };

                await _bookingRepository.InsertAsync(linkedBooking);
                createdLinkedBookingId = linkedBooking.Id;

                foreach (var roomId in selectedRoomIds)
                {
                    var assign = new RoomAssignment(
                        GuidGenerator.Create(),
                        linkedBooking.Id,
                        roomId,
                        eval.TargetRoomType.Id,
                        checkInDate,
                        checkOutDate,
                        isActive: true,
                        tenantId: linkedBooking.TenantId,
                        plannedCheckInDateTime: plannedCheckIn,
                        plannedCheckOutDateTime: plannedCheckOut);
                    await _roomAssignmentRepository.InsertAsync(assign);
                }

                for (var i = 0; i < input.RoomsCount; i++)
                {
                    var guestInput = input.RoomGuests.ElementAtOrDefault(i);
                    var isSame = guestInput == null || guestInput.IsSameAsBooker || string.IsNullOrWhiteSpace(guestInput.GuestFullName);
                    var guestName = isSame ? parentBooking.GuestFullName : guestInput!.GuestFullName!.Trim();
                    var guestContact = isSame
                        ? (string.IsNullOrWhiteSpace(parentBooking.GuestPhone) ? parentBooking.GuestEmail : parentBooking.GuestPhone)
                        : guestInput!.GuestContactInfo?.Trim();
                    await _bookingRoomGuestRepository.InsertAsync(new BookingRoomGuest(
                        GuidGenerator.Create(),
                        linkedBooking.Id,
                        i + 1,
                        guestName,
                        isSameAsBooker: isSame,
                        guestNationality: guestInput?.GuestNationality?.Trim(),
                        guestContactInfo: guestContact,
                        tenantId: linkedBooking.TenantId));
                }

                var addition = new BookingRoomAddition(
                    GuidGenerator.Create(),
                    parentBooking.TenantId,
                    parentBooking.HotelId,
                    parentBooking.Id,
                    linkedBookingId: linkedBooking.Id,
                    linkedBookingCode: linkedBooking.BookingCode,
                    BookingRoomAdditionMode.LinkedBooking,
                    eval.TargetRoomType.Id,
                    eval.TargetRoomType.Name,
                    eval.Preview.SelectedRatePlanId,
                    eval.Preview.SelectedRatePlanCode,
                    eval.Preview.SelectedRatePlanName,
                    checkInDate,
                    checkOutDate,
                    eval.Preview.Nights,
                    input.RoomsCount,
                    assignedRoomsSnapshot,
                    dailyJson,
                    eval.Preview.AdditionalAmount,
                    input.Notes,
                    actorId,
                    actorName);
                await _roomAdditionRepository.InsertAsync(addition);

                var linkedAuditAfter = JsonSerializer.Serialize(new
                {
                    mode = appliedMode.ToString(),
                    parentBookingCode = parentBooking.BookingCode,
                    linkedBookingCode = linkedBooking.BookingCode,
                    roomTypeName = eval.TargetRoomType.Name,
                    addedRoomsCount = input.RoomsCount,
                    assignedRoomNumbers = assignedRoomsSnapshot,
                    checkInDate = checkInDate.ToString("yyyy-MM-dd"),
                    checkOutDate = checkOutDate.ToString("yyyy-MM-dd"),
                    additionalAmount = eval.Preview.AdditionalAmount,
                    linkedBookingStatus = linkedBooking.BookingStatus.ToString()
                }, JsonOptions);

                await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
                    GuidGenerator.Create(),
                    parentBooking.TenantId,
                    parentBooking.HotelId,
                    parentBooking.Id,
                    parentBooking.BookingCode,
                    StayOperationAuditActionType.AddRoomInHouse,
                    actorId,
                    actorName,
                    nowUtc,
                    null,
                    linkedAuditAfter,
                    input.Notes));

                await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
                    GuidGenerator.Create(),
                    linkedBooking.TenantId,
                    linkedBooking.HotelId,
                    linkedBooking.Id,
                    linkedBooking.BookingCode,
                    StayOperationAuditActionType.AddRoomInHouse,
                    actorId,
                    actorName,
                    nowUtc,
                    null,
                    linkedAuditAfter,
                    input.Notes));

                additionDto = MapRoomAdditionDto(addition);
            }

            await uow.SaveChangesAsync();

            foreach (var roomId in selectedRoomIds)
            {
                await RecalculateRoomOccupancyStatusAsync(roomId);
            }

            await uow.CompleteAsync();
        }

        var refreshedParent = await GetVerifiedBookingAsync(id, input.HotelId);
        var parentDetail = await BuildDetailDtoAsync(refreshedParent);
        FrontdeskReservationDetailDto? linkedDetail = null;
        if (createdLinkedBookingId.HasValue)
        {
            var refreshedLinked = await GetVerifiedBookingAsync(createdLinkedBookingId.Value, input.HotelId);
            linkedDetail = await BuildDetailDtoAsync(refreshedLinked);
        }

        return new ConfirmAddRoomResultDto
        {
            Mode = appliedMode,
            AdditionRecord = additionDto,
            ParentBooking = parentDetail,
            LinkedBooking = linkedDetail
        };
    }

    public async Task<List<BookingRoomAdditionDto>> GetRoomAdditionsAsync(Guid id, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var booking = await GetVerifiedBookingAsync(id, hotelId);
        var items = await _roomAdditionRepository.GetListAsync(a =>
            a.HotelId == hotelId && (a.ParentBookingId == booking.Id || a.LinkedBookingId == booking.Id));
        return items.OrderByDescending(a => a.CreationTime).Select(MapRoomAdditionDto).ToList();
    }

    private sealed class AddRoomEvaluationContext
    {
        public Hotel Hotel { get; init; } = null!;
        public RoomType TargetRoomType { get; init; } = null!;
        public ExtendStayRatePlanOptionDto? SelectedRateOption { get; init; }
        public PreviewAddRoomResultDto Preview { get; init; } = null!;
    }

    private async Task<AddRoomEvaluationContext> EvaluateAddRoomAsync(
        Booking parentBooking,
        Guid? requestedRoomTypeId,
        Guid? selectedRatePlanId,
        bool useStandardBaseRate,
        DateTime requestedCheckInDate,
        DateTime requestedCheckOutDate,
        int roomsCount)
    {
        var hotel = await _hotelRepository.GetAsync(parentBooking.HotelId);
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId);
        var hotelToday = hotelNow.Date;

        var nights = _roomAdditionDomainService.ValidateAdditionInputs(
            parentBooking,
            requestedCheckInDate,
            requestedCheckOutDate,
            roomsCount,
            hotelToday);

        var checkInDate = requestedCheckInDate.Date;
        var checkOutDate = requestedCheckOutDate.Date;
        var isImmediate = checkInDate == hotelToday;

        var allRoomTypes = (await _roomTypeRepository.GetListAsync(rt => rt.HotelId == hotel.Id))
            .OrderBy(rt => rt.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var parentRoomTypeId = await ResolveBookingRoomTypeIdAsync(parentBooking);
        var targetRoomTypeId = requestedRoomTypeId ?? parentRoomTypeId ?? allRoomTypes.FirstOrDefault()?.Id ?? Guid.Empty;
        var targetRoomType = allRoomTypes.FirstOrDefault(rt => rt.Id == targetRoomTypeId)
            ?? throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(RoomType), targetRoomTypeId);

        var allHotelRooms = await _roomRepository.GetListAsync(r => r.HotelId == hotel.Id);
        var allClosures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == hotel.Id && c.Status == RoomClosureStatus.Active);
        var allActiveBookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == hotel.Id &&
            (b.BookingStatus == BookingStatus.PendingConfirmation ||
             b.BookingStatus == BookingStatus.PendingPayment ||
             b.BookingStatus == BookingStatus.Confirmed ||
             b.BookingStatus == BookingStatus.CheckedIn));
        var activeBookingIdList = allActiveBookings.Select(b => b.Id).ToList();
        var allActiveAssignments = activeBookingIdList.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => activeBookingIdList.Contains(a.BookingId) && a.IsActive)
            : new List<RoomAssignment>();

        var roomTypeOptions = new List<AddRoomRoomTypeOptionDto>();
        foreach (var rt in allRoomTypes)
        {
            var avail = ComputeMinAvailableInventoryForRoomType(
                rt.Id,
                checkInDate,
                checkOutDate,
                allHotelRooms,
                allClosures,
                allActiveBookings,
                allActiveAssignments);

            roomTypeOptions.Add(new AddRoomRoomTypeOptionDto
            {
                RoomTypeId = rt.Id,
                RoomTypeName = rt.Name,
                MaxOccupancy = rt.MaxOccupancy,
                IsParentRoomType = parentRoomTypeId.HasValue && rt.Id == parentRoomTypeId.Value,
                AvailableRoomCount = avail
            });
        }

        var selectedRtOption = roomTypeOptions.First(x => x.RoomTypeId == targetRoomType.Id);
        var availableInventoryCount = selectedRtOption.AvailableRoomCount;

        // Build Rate Plan options using RM-011 pricing rules (with CTA on checkInDate & CTD on checkOutDate)
        var tenantPlans = (await _ratePlanRepository.GetListAsync(rp => rp.TenantId == hotel.TenantId))
            .OrderBy(rp => rp.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var hotelRatePlans = await _hotelRatePlanRepository.GetListAsync(hp =>
            hp.HotelId == hotel.Id && hp.RoomTypeId == targetRoomType.Id);
        var hotelPlanById = hotelRatePlans.GroupBy(hp => hp.RatePlanId).ToDictionary(g => g.Key, g => g.First());
        var priceOverrides = await _priceOverrideRepository.GetListAsync(o =>
            o.HotelId == hotel.Id && o.RoomTypeId == targetRoomType.Id);

        var ratePlanOptions = new List<ExtendStayRatePlanOptionDto>();
        foreach (var rp in tenantPlans)
        {
            hotelPlanById.TryGetValue(rp.Id, out var branchCfg);
            if (branchCfg != null && !branchCfg.IsActive)
            {
                continue;
            }

            if (targetRoomType.BasePrice <= 0m && (!branchCfg?.CustomBasePrice.HasValue ?? true))
            {
                continue;
            }

            var rpOverrides = priceOverrides.Where(o => o.RatePlanId == rp.Id).ToList();
            if (rpOverrides.Any(o => o.ContainsDate(checkInDate) && o.IsClosedToArrival) ||
                rpOverrides.Any(o => o.ContainsDate(checkOutDate) && o.IsClosedToDeparture))
            {
                continue;
            }

            var basePrice = _pricingDomainService.ResolveBranchBasePrice(
                targetRoomType.BasePrice,
                rp.DefaultPriceAdjustmentPercent,
                branchCfg?.CustomBasePrice);

            var dailyList = new List<ExtendStayDailyPriceDto>();
            var perRoomPrices = new List<decimal>();
            for (var d = checkInDate; d < checkOutDate; d = d.AddDays(1))
            {
                var ov = rpOverrides
                    .Where(o => o.ContainsDate(d))
                    .OrderByDescending(o => o.LastModificationTime ?? o.CreationTime)
                    .FirstOrDefault();
                var unitPrice = _pricingDomainService.ResolveDailyEffectivePrice(basePrice, ov);
                unitPrice = Math.Round(unitPrice / 1000m, 0, MidpointRounding.AwayFromZero) * 1000m;
                perRoomPrices.Add(unitPrice);
                dailyList.Add(new ExtendStayDailyPriceDto
                {
                    Date = d,
                    UnitPrice = unitPrice,
                    RoomsCount = roomsCount,
                    LineTotal = unitPrice * roomsCount
                });
            }

            var totalAmt = _roomAdditionDomainService.CalculateAdditionalAmount(perRoomPrices, roomsCount);
            ratePlanOptions.Add(new ExtendStayRatePlanOptionDto
            {
                RatePlanId = rp.Id,
                RatePlanCode = rp.Code,
                RatePlanName = rp.Name,
                Description = rp.Description,
                IsStandardBaseRate = false,
                IsAlternative = !(parentBooking.RatePlanId.HasValue && parentBooking.RatePlanId.Value == rp.Id),
                IncludesBreakfast = rp.IncludesBreakfast,
                IsRefundable = rp.IsRefundable,
                CancellationCutoffHours = rp.CancellationCutoffHours,
                DailyPrices = dailyList,
                SubTotalAmount = totalAmt,
                AdditionalAmount = totalAmt
            });
        }

        // Standard base rate fallback option if RoomType has BasePrice > 0
        if (targetRoomType.BasePrice > 0m)
        {
            var stdUnit = Math.Round(targetRoomType.BasePrice / 1000m, 0, MidpointRounding.AwayFromZero) * 1000m;
            var stdDaily = new List<ExtendStayDailyPriceDto>();
            var stdPerRoom = new List<decimal>();
            for (var d = checkInDate; d < checkOutDate; d = d.AddDays(1))
            {
                stdPerRoom.Add(stdUnit);
                stdDaily.Add(new ExtendStayDailyPriceDto
                {
                    Date = d,
                    UnitPrice = stdUnit,
                    RoomsCount = roomsCount,
                    LineTotal = stdUnit * roomsCount
                });
            }
            var stdTotal = _roomAdditionDomainService.CalculateAdditionalAmount(stdPerRoom, roomsCount);
            ratePlanOptions.Add(new ExtendStayRatePlanOptionDto
            {
                RatePlanId = null,
                RatePlanCode = BookingStayExtensionDomainService.StandardBaseRateCode,
                RatePlanName = "Standard Base Rate",
                IsStandardBaseRate = true,
                IsAlternative = true,
                IncludesBreakfast = false,
                IsRefundable = true,
                CancellationCutoffHours = 24,
                DailyPrices = stdDaily,
                SubTotalAmount = stdTotal,
                AdditionalAmount = stdTotal
            });
        }

        ExtendStayRatePlanOptionDto? chosenOption;
        if (useStandardBaseRate)
        {
            chosenOption = ratePlanOptions.FirstOrDefault(x => x.IsStandardBaseRate);
        }
        else if (selectedRatePlanId.HasValue)
        {
            chosenOption = ratePlanOptions.FirstOrDefault(x => x.RatePlanId == selectedRatePlanId.Value);
        }
        else
        {
            chosenOption = (parentBooking.RatePlanId.HasValue
                    ? ratePlanOptions.FirstOrDefault(x => x.RatePlanId == parentBooking.RatePlanId.Value)
                    : null)
                ?? ratePlanOptions.FirstOrDefault(x => !x.IsStandardBaseRate)
                ?? ratePlanOptions.FirstOrDefault();
        }

        var mode = _roomAdditionDomainService.ResolveAdditionMode(
            parentBooking,
            targetRoomType.Id,
            checkInDate,
            checkOutDate,
            chosenOption?.RatePlanId,
            chosenOption?.IsStandardBaseRate ?? useStandardBaseRate,
            hotelToday);

        // Evaluate physical rooms of targetRoomType
        var bufferMinutes = Math.Max(0, hotel.TurnoverBufferMinutes);
        var reqStart = isImmediate ? hotelNow : checkInDate.Add(hotel.StandardCheckInTime);
        var reqEnd = checkOutDate.Add(hotel.StandardCheckOutTime);
        var activeBookingById = allActiveBookings.ToDictionary(b => b.Id);

        var targetRooms = allHotelRooms
            .Where(r => r.RoomTypeId == targetRoomType.Id && r.OperationalStatus == RoomOperationalStatus.Active)
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var physicalOptions = new List<AddRoomPhysicalRoomOptionDto>();
        foreach (var room in targetRooms)
        {
            string? unavailableReason = null;

            var hasClosure = allClosures.Any(c =>
                c.RoomId == room.Id &&
                c.StartDate.Date < checkOutDate &&
                (!c.EndDate.HasValue || c.EndDate.Value.Date >= checkInDate));

            if (hasClosure)
            {
                unavailableReason = "Frontdesk:AddRoomRoomUnavailableClosed";
            }
            else if (isImmediate && room.OccupancyStatus == RoomOccupancyStatus.Occupied)
            {
                unavailableReason = "Frontdesk:AddRoomRoomUnavailableOccupied";
            }
            else if (isImmediate &&
                     room.HousekeepingStatus != HousekeepingStatus.Clean &&
                     room.HousekeepingStatus != HousekeepingStatus.Inspected)
            {
                unavailableReason = "Frontdesk:AddRoomRoomUnavailableNotClean";
            }
            else
            {
                var roomAssigns = allActiveAssignments.Where(a => a.RoomId == room.Id).ToList();
                foreach (var a in roomAssigns)
                {
                    if (!activeBookingById.TryGetValue(a.BookingId, out var otherBooking))
                    {
                        continue;
                    }

                    var (otherStart, otherEnd) = _stayDomainService.GetEffectivePlannedWindow(a, hotel);
                    var overlapsWithBuffer =
                        reqStart < otherEnd.AddMinutes(bufferMinutes) &&
                        otherStart < reqEnd.AddMinutes(bufferMinutes);

                    if (overlapsWithBuffer)
                    {
                        unavailableReason = "Frontdesk:AddRoomRoomUnavailableConflict";
                        break;
                    }
                }
            }

            physicalOptions.Add(new AddRoomPhysicalRoomOptionDto
            {
                RoomId = room.Id,
                RoomNumber = room.RoomNumber,
                Floor = room.Floor,
                HousekeepingStatus = room.HousekeepingStatus,
                OccupancyStatus = room.OccupancyStatus,
                IsSelectable = unavailableReason == null,
                UnavailableReasonKey = unavailableReason
            });
        }

        var selectableCount = physicalOptions.Count(p => p.IsSelectable);
        string? blockReasonKey = null;
        if (chosenOption == null)
        {
            blockReasonKey = "BookingHotel:AddRoomRatePlanUnavailable";
        }
        else if (availableInventoryCount < roomsCount)
        {
            blockReasonKey = "BookingHotel:AddRoomInventoryUnavailable";
        }
        else if (isImmediate && selectableCount < roomsCount)
        {
            blockReasonKey = "BookingHotel:AddRoomImmediateRoomsRequired";
        }

        var parentPayments = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == parentBooking.Id);
        var parentPaymentSummary = _paymentDomainService.CalculatePaymentSummary(parentBooking.TotalAmount, parentPayments);
        var additionalAmount = chosenOption?.AdditionalAmount ?? 0m;
        var projectedTotal = mode == BookingRoomAdditionMode.SameBookingMerge
            ? parentBooking.TotalAmount + additionalAmount
            : additionalAmount;
        var projectedOutstanding = mode == BookingRoomAdditionMode.SameBookingMerge
            ? Math.Max(0m, projectedTotal - parentPaymentSummary.TotalPaidAmount)
            : additionalAmount;

        var preview = new PreviewAddRoomResultDto
        {
            ParentBookingId = parentBooking.Id,
            ParentBookingCode = parentBooking.BookingCode,
            HotelTimeZoneId = hotel.TimeZoneId,
            HotelToday = hotelToday,
            CanAddRoom = blockReasonKey == null,
            BlockReasonKey = blockReasonKey,
            Mode = mode,
            IsImmediateCheckIn = isImmediate,
            RequiresPhysicalRoomSelection = isImmediate,
            SelectedRoomTypeId = targetRoomType.Id,
            SelectedRoomTypeName = targetRoomType.Name,
            CheckInDate = checkInDate,
            CheckOutDate = checkOutDate,
            Nights = nights,
            RoomsCount = roomsCount,
            AvailableInventoryCount = availableInventoryCount,
            SelectedRatePlanId = chosenOption?.RatePlanId,
            SelectedRatePlanCode = chosenOption?.RatePlanCode ?? string.Empty,
            SelectedRatePlanName = chosenOption?.RatePlanName ?? string.Empty,
            UseStandardBaseRate = chosenOption?.IsStandardBaseRate ?? useStandardBaseRate,
            RoomTypeOptions = roomTypeOptions,
            RatePlanOptions = ratePlanOptions,
            PhysicalRoomOptions = physicalOptions,
            DailyPrices = chosenOption?.DailyPrices ?? new List<ExtendStayDailyPriceDto>(),
            AdditionalAmount = additionalAmount,
            CurrentParentTotalAmount = parentBooking.TotalAmount,
            ProjectedTargetTotalAmount = projectedTotal,
            ProjectedTargetOutstandingAmount = projectedOutstanding
        };

        return new AddRoomEvaluationContext
        {
            Hotel = hotel,
            TargetRoomType = targetRoomType,
            SelectedRateOption = chosenOption,
            Preview = preview
        };
    }

    private static int ComputeMinAvailableInventoryForRoomType(
        Guid roomTypeId,
        DateTime checkInDate,
        DateTime checkOutDate,
        IReadOnlyList<Room> allHotelRooms,
        IReadOnlyList<RoomClosure> allClosures,
        IReadOnlyList<Booking> allActiveBookings,
        IReadOnlyList<RoomAssignment> allActiveAssignments)
    {
        var activeRooms = allHotelRooms
            .Where(r => r.RoomTypeId == roomTypeId && r.OperationalStatus == RoomOperationalStatus.Active)
            .ToList();
        if (activeRooms.Count == 0)
        {
            return 0;
        }

        var roomIds = activeRooms.Select(r => r.Id).ToHashSet();
        var activeBookingIds = allActiveBookings.Select(b => b.Id).ToHashSet();
        var minAvailable = int.MaxValue;

        for (var day = checkInDate.Date; day < checkOutDate.Date; day = day.AddDays(1))
        {
            var closedCount = allClosures
                .Where(c => roomIds.Contains(c.RoomId) && c.StartDate.Date <= day && (!c.EndDate.HasValue || c.EndDate.Value.Date >= day))
                .Select(c => c.RoomId)
                .Distinct()
                .Count();

            var usedByAssignments = allActiveAssignments
                .Where(a => roomIds.Contains(a.RoomId) && activeBookingIds.Contains(a.BookingId) && a.FromDate.Date <= day && a.ToDate.Date > day)
                .GroupBy(a => a.BookingId)
                .ToDictionary(g => g.Key, g => g.Count());

            var totalOccupiedOnDay = 0;
            foreach (var b in allActiveBookings)
            {
                var assignedForBookingOnDay = usedByAssignments.GetValueOrDefault(b.Id, 0);
                if (b.RoomTypeId == roomTypeId && b.CheckInDate.Date <= day && b.CheckOutDate.Date > day)
                {
                    totalOccupiedOnDay += Math.Max(Math.Max(1, b.RoomsCount), assignedForBookingOnDay);
                }
                else if (assignedForBookingOnDay > 0)
                {
                    totalOccupiedOnDay += assignedForBookingOnDay;
                }
            }

            var avail = Math.Max(0, activeRooms.Count - closedCount - totalOccupiedOnDay);
            if (avail < minAvailable)
            {
                minAvailable = avail;
            }
        }

        return minAvailable == int.MaxValue ? 0 : minAvailable;
    }

    private async Task<List<LinkedStayBookingSummaryDto>> BuildLinkedStayGroupSummariesAsync(Booking booking)
    {
        var rootId = booking.ParentBookingId ?? booking.Id;
        var groupBookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == booking.HotelId && (b.Id == rootId || b.ParentBookingId == rootId));

        var others = groupBookings.Where(b => b.Id != booking.Id).OrderBy(b => b.CreationTime).ToList();
        if (others.Count == 0)
        {
            return new List<LinkedStayBookingSummaryDto>();
        }

        var otherIds = others.Select(b => b.Id).ToList();
        var rtIds = others.Where(b => b.RoomTypeId.HasValue).Select(b => b.RoomTypeId!.Value).Distinct().ToList();
        var roomTypes = rtIds.Count > 0
            ? (await _roomTypeRepository.GetListAsync(rt => rtIds.Contains(rt.Id))).ToDictionary(rt => rt.Id)
            : new Dictionary<Guid, RoomType>();
        var assigns = await _roomAssignmentRepository.GetListAsync(a => otherIds.Contains(a.BookingId) && a.IsActive);
        var roomIds = assigns.Select(a => a.RoomId).Distinct().ToList();
        var rooms = roomIds.Count > 0
            ? (await _roomRepository.GetListAsync(r => roomIds.Contains(r.Id))).ToDictionary(r => r.Id)
            : new Dictionary<Guid, Room>();
        var payments = await _paymentTransactionRepository.GetListAsync(p => otherIds.Contains(p.BookingId));
        var paymentsByBooking = payments.GroupBy(p => p.BookingId).ToDictionary(g => g.Key, g => g.ToList());

        return others.Select(b =>
        {
            var rtName = b.RoomTypeId.HasValue && roomTypes.TryGetValue(b.RoomTypeId.Value, out var rt)
                ? rt.Name
                : string.Empty;
            var roomNums = assigns
                .Where(a => a.BookingId == b.Id && rooms.ContainsKey(a.RoomId))
                .Select(a => rooms[a.RoomId].RoomNumber)
                .Distinct()
                .OrderBy(n => n)
                .ToList();
            paymentsByBooking.TryGetValue(b.Id, out var bPays);
            var paySummary = _paymentDomainService.CalculatePaymentSummary(b.TotalAmount, bPays);

            return new LinkedStayBookingSummaryDto
            {
                BookingId = b.Id,
                BookingCode = b.BookingCode,
                IsParent = b.Id == rootId,
                RoomTypeName = rtName,
                RoomsCount = Math.Max(1, b.RoomsCount),
                AssignedRoomNumbers = roomNums.Count > 0 ? string.Join(", ", roomNums) : null,
                CheckInDate = b.CheckInDate,
                CheckOutDate = b.CheckOutDate,
                BookingStatus = b.BookingStatus,
                PaymentStatus = b.PaymentStatus,
                TotalAmount = b.TotalAmount,
                OutstandingAmount = paySummary.OutstandingAmount
            };
        }).ToList();
    }

    private static BookingRoomAdditionDto MapRoomAdditionDto(BookingRoomAddition a)
    {
        return new BookingRoomAdditionDto
        {
            Id = a.Id,
            ParentBookingId = a.ParentBookingId,
            LinkedBookingId = a.LinkedBookingId,
            LinkedBookingCode = a.LinkedBookingCode,
            Mode = a.Mode,
            RoomTypeId = a.RoomTypeId,
            RoomTypeNameSnapshot = a.RoomTypeNameSnapshot,
            RatePlanCodeSnapshot = a.RatePlanCodeSnapshot,
            RatePlanNameSnapshot = a.RatePlanNameSnapshot,
            CheckInDate = a.CheckInDate,
            CheckOutDate = a.CheckOutDate,
            Nights = a.Nights,
            AddedRoomsCount = a.AddedRoomsCount,
            AssignedRoomNumbersSnapshot = a.AssignedRoomNumbersSnapshot,
            AdditionalAmount = a.AdditionalAmount,
            Notes = a.Notes,
            ProcessedByUserName = a.ProcessedByUserName,
            CreationTime = a.CreationTime
        };
    }

    private static EarlyCheckInFeeTierDto MapTierDto(EarlyCheckInFeeTier tier)
    {
        return new EarlyCheckInFeeTierDto
        {
            FromTime = EarlyCheckInDomainService.FormatHm(tier.FromTime),
            ToTime = EarlyCheckInDomainService.FormatHm(tier.ToTime),
            FeeType = tier.FeeType,
            FeeValue = tier.FeeValue
        };
    }

    private string ResolveCurrentActorName()
    {
        if (!string.IsNullOrWhiteSpace(CurrentUser.Name))
        {
            return $"{CurrentUser.SurName} {CurrentUser.Name}".Trim();
        }

        return CurrentUser.UserName ?? CurrentUser.Email ?? "Staff";
    }

    private static string? AppendExtendedNightsToPricingSnapshot(
        string? existingJson,
        IReadOnlyList<ExtendStayDailyPrice> newNights)
    {
        if (string.IsNullOrWhiteSpace(existingJson) || newNights.Count == 0)
        {
            return existingJson;
        }

        try
        {
            using var doc = JsonDocument.Parse(existingJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return existingJson;
            }

            var map = new Dictionary<string, object?>();
            List<Dictionary<string, object?>>? dailyPrices = null;
            string dailyKey = "DailyPrices";

            foreach (var prop in root.EnumerateObject())
            {
                if (string.Equals(prop.Name, "DailyPrices", StringComparison.OrdinalIgnoreCase) &&
                    prop.Value.ValueKind == JsonValueKind.Array)
                {
                    dailyKey = prop.Name;
                    dailyPrices = new List<Dictionary<string, object?>>();
                    foreach (var item in prop.Value.EnumerateArray())
                    {
                        var dict = JsonSerializer.Deserialize<Dictionary<string, object?>>(item.GetRawText());
                        if (dict != null)
                        {
                            dailyPrices.Add(dict);
                        }
                    }
                }
                else
                {
                    map[prop.Name] = JsonSerializer.Deserialize<object?>(prop.Value.GetRawText());
                }
            }

            dailyPrices ??= new List<Dictionary<string, object?>>();
            foreach (var night in newNights)
            {
                dailyPrices.Add(new Dictionary<string, object?>
                {
                    ["Date"] = night.Date,
                    ["Price"] = night.UnitPrice
                });
            }

            map[dailyKey] = dailyPrices;
            return JsonSerializer.Serialize(map);
        }
        catch
        {
            return existingJson;
        }
    }

    internal static BookingStayExtensionDto MapStayExtensionDto(BookingStayExtension entity)
    {
        var breakdown = new List<ExtendStayDailyPriceDto>();
        if (!string.IsNullOrWhiteSpace(entity.DailyBreakdownJson))
        {
            try
            {
                breakdown = JsonSerializer.Deserialize<List<ExtendStayDailyPriceDto>>(entity.DailyBreakdownJson, JsonOptions)
                    ?? new List<ExtendStayDailyPriceDto>();
            }
            catch
            {
                breakdown = new List<ExtendStayDailyPriceDto>();
            }
        }

        return new BookingStayExtensionDto
        {
            Id = entity.Id,
            BookingId = entity.BookingId,
            HotelId = entity.HotelId,
            PreviousCheckOutDate = entity.PreviousCheckOutDate,
            NewCheckOutDate = entity.NewCheckOutDate,
            AddedNights = entity.AddedNights,
            RoomsCount = entity.RoomsCount,
            PreviousRatePlanId = entity.PreviousRatePlanId,
            AppliedRatePlanId = entity.AppliedRatePlanId,
            RatePlanCodeSnapshot = entity.RatePlanCodeSnapshot,
            RatePlanNameSnapshot = entity.RatePlanNameSnapshot,
            IsAlternativeRatePlan = entity.IsAlternativeRatePlan,
            DailyBreakdown = breakdown,
            PreviousTotalAmount = entity.PreviousTotalAmount,
            AdditionalAmount = entity.AdditionalAmount,
            NewTotalAmount = entity.NewTotalAmount,
            Notes = entity.Notes,
            ProcessedByUserId = entity.ProcessedByUserId,
            ProcessedByUserName = entity.ProcessedByUserName,
            CreationTime = entity.CreationTime
        };
    }

    internal static StayOperationAuditLogDto MapAuditLogDto(StayOperationAuditLog entity)
    {
        return new StayOperationAuditLogDto
        {
            Id = entity.Id,
            HotelId = entity.HotelId,
            BookingId = entity.BookingId,
            BookingCode = entity.BookingCode,
            ActionType = entity.ActionType,
            ActorUserId = entity.ActorUserId,
            ActorUserName = entity.ActorUserName,
            ActionTime = entity.ActionTime,
            BeforeValueJson = entity.BeforeValueJson,
            AfterValueJson = entity.AfterValueJson,
            Reason = entity.Reason
        };
    }

    private static PreviewExtendStayResultDto MapPreviewResultDto(
        Booking booking,
        Hotel hotel,
        RoomType roomType,
        ExtendStayEvaluationResult eval,
        BookingPaymentSummary currentPayment,
        decimal projectedTotalAmount,
        BookingPaymentSummary projectedPayment)
    {
        return new PreviewExtendStayResultDto
        {
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            HotelTimeZoneId = string.IsNullOrWhiteSpace(hotel.TimeZoneId) ? HotelTimeZoneHelper.DefaultTimeZoneId : hotel.TimeZoneId,
            CurrentCheckOutDate = eval.CurrentCheckOutDate,
            NewCheckOutDate = eval.NewCheckOutDate,
            AddedNights = eval.AddedNights,
            RoomsCount = eval.RoomsCount,
            RoomTypeId = roomType.Id,
            RoomTypeName = roomType.Name,
            AssignedRoomNumbers = eval.AssignedRoomNumbers,
            CanConfirm = eval.CanConfirm,
            HasConflicts = eval.HasConflicts,
            PhysicalRoomBookingConflicts = eval.PhysicalRoomBookingConflicts.Select(c => new ExtendStayRoomBookingConflictDto
            {
                RoomId = c.RoomId,
                RoomNumber = c.RoomNumber,
                ConflictingBookingId = c.ConflictingBookingId,
                ConflictingBookingCode = c.ConflictingBookingCode,
                ConflictingGuestName = c.ConflictingGuestName,
                ConflictingBookingStatus = c.ConflictingBookingStatus,
                CheckInDate = c.CheckInDate,
                CheckOutDate = c.CheckOutDate,
                ConflictStartDate = c.ConflictStartDate,
                ConflictEndDate = c.ConflictEndDate
            }).ToList(),
            RoomClosureConflicts = eval.RoomClosureConflicts.Select(c => new ExtendStayRoomClosureConflictDto
            {
                RoomId = c.RoomId,
                RoomNumber = c.RoomNumber,
                ClosureId = c.ClosureId,
                ClosureType = c.ClosureType,
                Reason = c.Reason,
                StartDate = c.StartDate,
                EndDate = c.EndDate
            }).ToList(),
            PhysicalRoomUnavailableIssues = eval.PhysicalRoomUnavailableIssues.Select(u => new ExtendStayRoomUnavailableIssueDto
            {
                RoomId = u.RoomId,
                RoomNumber = u.RoomNumber,
                OperationalStatus = u.OperationalStatus,
                OccupancyStatus = u.OccupancyStatus,
                Reason = u.Reason
            }).ToList(),
            InventoryShortageDays = eval.InventoryShortageDays.Select(s => new ExtendStayInventoryShortageDayDto
            {
                Date = s.Date,
                AvailableRooms = s.AvailableRooms,
                RequiredRooms = s.RequiredRooms
            }).ToList(),
            IsOriginalRatePlanValid = eval.IsOriginalRatePlanValid,
            OriginalRatePlanIssueReason = eval.OriginalRatePlanIssueReason,
            RequiresAlternativeRatePlanSelection = eval.RequiresAlternativeRatePlanSelection,
            AppliedRatePlan = eval.AppliedRatePlan != null ? MapRatePlanOptionDto(eval.AppliedRatePlan) : null,
            AlternativeRatePlans = eval.AlternativeRatePlans.Select(MapRatePlanOptionDto).ToList(),
            DailyPrices = eval.DailyPrices.Select(d => new ExtendStayDailyPriceDto
            {
                Date = d.Date,
                UnitPrice = d.UnitPrice,
                RoomsCount = d.RoomsCount,
                LineTotal = d.LineTotal
            }).ToList(),
            SubTotalAmount = eval.SubTotalAmount,
            ApplicableFees = eval.ApplicableFees,
            ApplicableDiscounts = eval.ApplicableDiscounts,
            AdditionalAmount = eval.AdditionalAmount,
            CurrentTotalAmount = booking.TotalAmount,
            ProjectedTotalAmount = projectedTotalAmount,
            TotalPaidAmount = currentPayment.TotalPaidAmount,
            CurrentOutstandingAmount = currentPayment.OutstandingAmount,
            ProjectedOutstandingAmount = projectedPayment.OutstandingAmount,
            ProjectedPaymentStatus = projectedPayment.DerivedPaymentStatus
        };
    }

    private static ExtendStayRatePlanOptionDto MapRatePlanOptionDto(ExtendStayRatePlanOption option)
    {
        return new ExtendStayRatePlanOptionDto
        {
            RatePlanId = option.RatePlanId,
            RatePlanCode = option.RatePlanCode,
            RatePlanName = option.RatePlanName,
            Description = option.Description,
            IsStandardBaseRate = option.IsStandardBaseRate,
            IsAlternative = option.IsAlternative,
            IncludesBreakfast = option.IncludesBreakfast,
            IsRefundable = option.IsRefundable,
            CancellationCutoffHours = option.CancellationCutoffHours,
            PaymentPolicy = option.PaymentPolicy,
            DailyPrices = option.DailyPrices.Select(d => new ExtendStayDailyPriceDto
            {
                Date = d.Date,
                UnitPrice = d.UnitPrice,
                RoomsCount = d.RoomsCount,
                LineTotal = d.LineTotal
            }).ToList(),
            SubTotalAmount = option.SubTotalAmount,
            ApplicableFees = option.ApplicableFees,
            ApplicableDiscounts = option.ApplicableDiscounts,
            AdditionalAmount = option.AdditionalAmount
        };
    }

    private static string ResolveStayingGuestName(Booking booking, BookingRoomGuest? primaryGuest)
    {
        if (primaryGuest != null && !string.IsNullOrWhiteSpace(primaryGuest.GuestFullName))
        {
            return primaryGuest.GuestFullName.Trim();
        }
        return booking.GuestFullName;
    }

    private static (string Phone, string Email) ResolveStayingGuestContact(
        Booking booking,
        BookingRoomGuest? primaryGuest,
        bool isForSomeoneElse)
    {
        if (!isForSomeoneElse)
        {
            return (booking.GuestPhone, booking.GuestEmail);
        }

        var contact = primaryGuest?.GuestContactInfo?.Trim();
        if (string.IsNullOrWhiteSpace(contact))
        {
            return (string.Empty, string.Empty);
        }

        return contact.Contains('@')
            ? (string.Empty, contact)
            : (contact, string.Empty);
    }

    private sealed class ExtensionEvaluationContext
    {
        public Hotel Hotel { get; init; } = null!;
        public RoomType RoomType { get; init; } = null!;
        public List<RoomAssignment> BookingActiveAssignments { get; init; } = new();
        public ExtendStayEvaluationResult Evaluation { get; init; } = null!;
    }
}
