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
using BookingHotel.Notifications;
using BookingHotel.Payments;
using BookingHotel.Permissions;
using BookingHotel.Promotions;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace BookingHotel.Frontdesk;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Bookings.Default)]
public partial class FrontdeskReservationAppService : FrontdeskAppServiceBase, IFrontdeskReservationAppService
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
    private readonly ICustomerNotificationPublisher? _notificationPublisher;
    private readonly NoShowProcessingService? _noShowProcessingService;
    private readonly IRepository<Promotion, Guid>? _promotionRepository;
    private readonly IRepository<PlatformPromotion, Guid>? _platformPromotionRepository;
    private readonly IRepository<RoomInventoryHold, Guid>? _roomInventoryHoldRepository;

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
        IStayInventoryLockProvider lockProvider,
        ICustomerNotificationPublisher? notificationPublisher = null,
        NoShowProcessingService? noShowProcessingService = null,
        IRepository<Promotion, Guid>? promotionRepository = null,
        IRepository<PlatformPromotion, Guid>? platformPromotionRepository = null,
        IRepository<RoomInventoryHold, Guid>? roomInventoryHoldRepository = null)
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
        _notificationPublisher = notificationPublisher;
        _noShowProcessingService = noShowProcessingService;
        _promotionRepository = promotionRepository;
        _platformPromotionRepository = platformPromotionRepository;
        _roomInventoryHoldRepository = roomInventoryHoldRepository;
    }

    private async Task NotifyCustomerAsync(
        Booking booking,
        CustomerNotificationEventType eventType,
        string dedupKey,
        Dictionary<string, string> parameters)
    {
        if (_notificationPublisher == null || (!booking.GuestId.HasValue && string.IsNullOrWhiteSpace(booking.GuestEmail)))
        {
            return;
        }

        if (!parameters.ContainsKey("bookingCode"))
        {
            parameters["bookingCode"] = booking.BookingCode;
        }

        if (!parameters.ContainsKey("hotelName"))
        {
            var hotel = await _hotelRepository.FindAsync(booking.HotelId);
            parameters["hotelName"] = hotel?.Name ?? "Booking Hotel";
        }

        await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
        {
            CustomerUserId = booking.GuestId,
            RecipientEmail = booking.GuestEmail,
            EventType = eventType,
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            HotelTenantId = booking.TenantId,
            HotelId = booking.HotelId,
            DeduplicationKey = dedupKey,
            Parameters = parameters
        });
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
            filtered = filtered.Where(b => b.CheckInDate.Date >= from);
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

        await NotifyCustomerAsync(
            booking,
            CustomerNotificationEventType.BookingConfirmedByHotel,
            CustomerNotificationDomainService.BuildBookingStatusDedupKey(CustomerNotificationEventType.BookingConfirmedByHotel, booking.Id),
            new Dictionary<string, string>
            {
                ["checkInDate"] = booking.CheckInDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)
            });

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
            ? await _lockProvider.AcquireRoomTypePhysicalRoomsAndBookingLockAsync(input.HotelId, lockRoomTypeId, requestedRoomIds, id)
            : await _lockProvider.AcquirePhysicalRoomsLockAsync(input.HotelId, requestedRoomIds);

        try
        {
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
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

            await _bookingRepository.UpdateAsync(booking, autoSave: false);
            await uow.SaveChangesAsync();
            await uow.CompleteAsync();
            return await BuildDetailDtoAsync(booking);
        }
        catch (AbpDbConcurrencyException)
        {
            throw new BusinessException("BookingHotel:PhysicalRoomConcurrencyConflict");
        }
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

        using var _ = await _lockProvider.AcquireRoomTypePhysicalRoomsAndBookingLockAsync(
            input.HotelId,
            lockRoomTypeId,
            new[] { input.FromRoomId, input.ToRoomId },
            id);

        Booking booking;
        Room sourceRoom;
        Room targetRoom;
        bool isCheckedIn;

        try
        {
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            booking = await GetVerifiedBookingAsync(id, input.HotelId);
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

            sourceRoom = await _roomRepository.GetAsync(input.FromRoomId);
            targetRoom = await _roomRepository.GetAsync(input.ToRoomId);
            if (targetRoom.HotelId != booking.HotelId)
            {
                throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
            }

            var requiredRoomTypeId = await ResolveBookingRoomTypeIdAsync(booking);
            isCheckedIn = booking.BookingStatus == BookingStatus.CheckedIn;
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

            await _bookingRepository.UpdateAsync(booking, autoSave: false);
            await RecalculateRoomOccupancyStatusAsync(sourceRoom.Id);
            await uow.SaveChangesAsync();
            await uow.CompleteAsync();
        }
        catch (AbpDbConcurrencyException)
        {
            throw new BusinessException("BookingHotel:PhysicalRoomConcurrencyConflict");
        }

        if (isCheckedIn)
        {
            await NotifyCustomerAsync(
                booking,
                CustomerNotificationEventType.RoomReassigned,
                CustomerNotificationDomainService.BuildRoomReassignedDedupKey(booking.Id, sourceRoom.RoomNumber, targetRoom.RoomNumber, Clock.Now),
                new Dictionary<string, string>
                {
                    ["oldRoomNumber"] = sourceRoom.RoomNumber,
                    ["newRoomNumber"] = targetRoom.RoomNumber
                });
        }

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

        var previousStatus = booking.BookingStatus;
        booking.BookingStatus = BookingStatus.Cancelled;
        booking.CancellationReason = validReason;
        booking.CancellationRefundDueAmount = cancelEval.RefundDueAmount;
        booking.CancellationRefundStatus = cancelEval.RefundDueAmount > 0m
            ? BookingRefundStatus.PendingRefund
            : BookingRefundStatus.None;
        booking.RoomAssignmentStatus = RoomAssignmentStatus.Unassigned;

        if (previousStatus != BookingStatus.Cancelled &&
            previousStatus != BookingStatus.Rejected &&
            booking.PromotionId.HasValue &&
            _promotionRepository != null)
        {
            var usedPromo = await _promotionRepository.FindAsync(booking.PromotionId.Value);
            if (usedPromo != null)
            {
                usedPromo.DecrementUsedCount(1);
                await _promotionRepository.UpdateAsync(usedPromo);
            }
        }

        if (previousStatus != BookingStatus.Cancelled &&
            previousStatus != BookingStatus.Rejected &&
            booking.PlatformPromotionId.HasValue &&
            _platformPromotionRepository != null)
        {
            using (CurrentTenant.Change(null))
            {
                var usedPlatformPromo = await _platformPromotionRepository.FindAsync(booking.PlatformPromotionId.Value);
                if (usedPlatformPromo != null)
                {
                    usedPlatformPromo.DecrementUsedCount(1);
                    await _platformPromotionRepository.UpdateAsync(usedPlatformPromo);
                }
            }
        }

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

        await NotifyCustomerAsync(
            booking,
            CustomerNotificationEventType.BookingCancelledByHotel,
            CustomerNotificationDomainService.BuildBookingStatusDedupKey(CustomerNotificationEventType.BookingCancelledByHotel, booking.Id),
            new Dictionary<string, string>
            {
                ["publicReason"] = string.IsNullOrWhiteSpace(validReason) ? "-" : validReason
            });

        if (booking.CancellationRefundStatus == BookingRefundStatus.PendingRefund && booking.CancellationRefundDueAmount > 0m)
        {
            await NotifyCustomerAsync(
                booking,
                CustomerNotificationEventType.RefundPendingRecorded,
                CustomerNotificationDomainService.BuildRefundDedupKey(CustomerNotificationEventType.RefundPendingRecorded, booking.Id, booking.CancellationRefundDueAmount),
                new Dictionary<string, string>
                {
                    ["refundAmount"] = CustomerNotificationDomainService.FormatVnd(booking.CancellationRefundDueAmount)
                });
        }

        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> MarkPaidAsync(Guid id, MarkFrontdeskBookingPaidDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, input.HotelId);

        var nowUtc = Clock.Now;
        var processedByName = ResolveCurrentActorName();

        // Nếu Lễ tân thu tiền bổ sung từ màn Check-out cho đơn quá giờ trả phòng (Overdue Late Check-out),
        // chốt khoản phụ thu trả phòng muộn vào Booking.TotalAmount trước khi đối chiếu công nợ & ghi nhận thanh toán.
        if (input.IncludePendingLateCheckOutFee && booking.BookingStatus == BookingStatus.CheckedIn)
        {
            var hotel = await _hotelRepository.GetAsync(input.HotelId);
            var policy = CheckOutPolicyDomainService.ResolveHotelPolicy(hotel);
            var hotelNow = HotelTimeZoneHelper.GetHotelNow(nowUtc, hotel.TimeZoneId);
            var timing = _checkOutPolicyDomainService.EvaluateCheckOutTiming(
                booking.CheckOutDate,
                booking.ApprovedLateCheckOutTime,
                policy,
                hotelNow);

            if (timing.Mode == FrontdeskCheckOutMode.LateCheckOut)
            {
                var latestTicket = await FindLatestCheckOutApprovalTicketAsync(
                    booking.Id,
                    input.HotelId,
                    ApprovalTicketType.LateCheckOut);
                var hasApprovedWaiver = latestTicket?.Status == ApprovalTicketStatus.Approved;

                var calc = _checkOutPolicyDomainService.CalculateLateCheckOutFee(
                    booking,
                    policy,
                    hotelNow.TimeOfDay,
                    overdueDays: timing.OverdueDays,
                    waiveFee: hasApprovedWaiver);

                if (!hasApprovedWaiver && calc.DeltaFee > 0m)
                {
                    var beforeLatePost = JsonSerializer.Serialize(new
                    {
                        totalAmount = booking.TotalAmount,
                        lateCheckOutFee = booking.LateCheckOutFee,
                        overdueMinutes = timing.OverdueMinutes,
                        overdueDays = timing.OverdueDays
                    }, JsonOptions);

                    booking.IsLateCheckOut = true;
                    booking.LateCheckOutMinutes = timing.OverdueMinutes;
                    booking.LateCheckOutOriginalFee = Math.Max(booking.LateCheckOutOriginalFee, calc.TotalLateCheckOutFee);
                    booking.LateCheckOutFee += calc.DeltaFee;
                    booking.TotalAmount += calc.DeltaFee;

                    var afterLatePost = JsonSerializer.Serialize(new
                    {
                        totalAmount = booking.TotalAmount,
                        lateCheckOutFee = booking.LateCheckOutFee,
                        deltaFee = calc.DeltaFee,
                        overdueMinutes = timing.OverdueMinutes,
                        overdueDays = timing.OverdueDays,
                        postedAtPaymentCollection = true
                    }, JsonOptions);

                    await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
                        id: GuidGenerator.Create(),
                        tenantId: booking.TenantId,
                        hotelId: booking.HotelId,
                        bookingId: booking.Id,
                        bookingCode: booking.BookingCode,
                        actionType: StayOperationAuditActionType.LateCheckOutApproved,
                        actorUserId: CurrentUser.Id ?? Guid.Empty,
                        actorUserName: processedByName,
                        actionTime: nowUtc,
                        beforeValueJson: beforeLatePost,
                        afterValueJson: afterLatePost,
                        reason: "Auto-posted overdue late check-out fee during frontdesk payment collection"));
                }
            }
        }

        var allTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        _paymentDomainService.ValidateCanMarkPaidManually(booking, input.Method, allTransactions, input.Amount);

        var amountToRecord = _paymentDomainService.ResolveManualSettlementAmount(booking, allTransactions, input.Amount);
        var txCode = _paymentDomainService.GenerateTransactionCode(nowUtc);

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

        var updatedSummaryAfterMarkPaid = _paymentDomainService.CalculatePaymentSummary(
            booking.TotalAmount,
            allTransactions.Append(tx).ToList());
        await NotifyCustomerAsync(
            booking,
            CustomerNotificationEventType.FrontdeskPaymentSettled,
            CustomerNotificationDomainService.BuildFrontdeskPaidDedupKey(booking.Id, tx.Id),
            new Dictionary<string, string>
            {
                ["amount"] = CustomerNotificationDomainService.FormatVnd(amountToRecord),
                ["outstandingAmount"] = CustomerNotificationDomainService.FormatVnd(updatedSummaryAfterMarkPaid.OutstandingAmount)
            });

        return await BuildDetailDtoAsync(booking);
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
}