using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Concurrency;
using BookingHotel.Frontdesk;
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
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Manager.Bookings;

[Authorize(BookingHotelPermissions.Bookings.Default)]
public class ManagerBookingAppService : ManagerAppServiceBase, IManagerBookingAppService
{
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<RoomClosure, Guid> _roomClosureRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly IRepository<BookingStayExtension, Guid> _stayExtensionRepository;
    private readonly IRepository<BookingRoomAddition, Guid> _roomAdditionRepository;
    private readonly IRepository<StayOperationAuditLog, Guid> _stayAuditLogRepository;
    private readonly BookingPaymentDomainService _paymentDomainService;
    private readonly FrontdeskStayDomainService _stayDomainService;
    private readonly IStayInventoryLockProvider _lockProvider;
    private readonly ICustomerNotificationPublisher? _notificationPublisher;
    private readonly NoShowProcessingService? _noShowProcessingService;
    private readonly IStaffNotificationPublisher? _staffNotificationPublisher;
    private readonly IRepository<Promotion, Guid>? _promotionRepository;
    private readonly IRepository<PlatformPromotion, Guid>? _platformPromotionRepository;

    public ManagerBookingAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<RoomClosure, Guid> roomClosureRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        IRepository<BookingStayExtension, Guid> stayExtensionRepository,
        IRepository<BookingRoomAddition, Guid> roomAdditionRepository,
        IRepository<StayOperationAuditLog, Guid> stayAuditLogRepository,
        BookingPaymentDomainService paymentDomainService,
        FrontdeskStayDomainService stayDomainService,
        IStayInventoryLockProvider lockProvider,
        ICustomerNotificationPublisher? notificationPublisher = null,
        NoShowProcessingService? noShowProcessingService = null,
        IStaffNotificationPublisher? staffNotificationPublisher = null,
        IRepository<Promotion, Guid>? promotionRepository = null,
        IRepository<PlatformPromotion, Guid>? platformPromotionRepository = null)
        : base(userHotelAssignmentRepository)
    {
        _hotelRepository = hotelRepository;
        _bookingRepository = bookingRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _roomRepository = roomRepository;
        _roomTypeRepository = roomTypeRepository;
        _roomClosureRepository = roomClosureRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _stayExtensionRepository = stayExtensionRepository;
        _roomAdditionRepository = roomAdditionRepository;
        _stayAuditLogRepository = stayAuditLogRepository;
        _paymentDomainService = paymentDomainService;
        _stayDomainService = stayDomainService;
        _lockProvider = lockProvider;
        _notificationPublisher = notificationPublisher;
        _noShowProcessingService = noShowProcessingService;
        _staffNotificationPublisher = staffNotificationPublisher;
        _promotionRepository = promotionRepository;
        _platformPromotionRepository = platformPromotionRepository;
    }

    public async Task<PagedResultDto<ManagerBookingDto>> GetListAsync(GetManagerBookingsInputDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var query = await _bookingRepository.GetQueryableAsync();
        query = query.Where(b => b.HotelId == input.HotelId);

        if (!string.IsNullOrWhiteSpace(input.BookingCode))
        {
            query = query.Where(b => b.BookingCode.Contains(input.BookingCode));
        }

        if (!string.IsNullOrWhiteSpace(input.GuestKeyword))
        {
            query = query.Where(b => b.GuestFullName.Contains(input.GuestKeyword) || b.GuestPhone.Contains(input.GuestKeyword));
        }

        if (input.BookingStatus.HasValue)
        {
            query = query.Where(b => b.BookingStatus == input.BookingStatus.Value);
        }

        if (input.PaymentStatus.HasValue)
        {
            query = query.Where(b => b.PaymentStatus == input.PaymentStatus.Value);
        }

        if (input.FromDate.HasValue)
        {
            query = query.Where(b => b.CheckInDate >= input.FromDate.Value);
        }

        if (input.ToDate.HasValue)
        {
            query = query.Where(b => b.CheckOutDate <= input.ToDate.Value);
        }

        var totalCount = query.Count();

        var bookings = query.OrderByDescending(b => b.CreationTime)
            .Skip(input.SkipCount)
            .Take(input.MaxResultCount)
            .ToList();

        var bookingIds = bookings.Select(b => b.Id).ToList();
        var allAssignments = bookingIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => bookingIds.Contains(a.BookingId))
            : new List<RoomAssignment>();
        var assignmentsByBooking = allAssignments.GroupBy(a => a.BookingId).ToDictionary(g => g.Key, g => g.ToList());
        var paymentTransactions = bookingIds.Count > 0
            ? await _paymentTransactionRepository.GetListAsync(p => bookingIds.Contains(p.BookingId))
            : new List<PaymentTransaction>();
        var paymentsByBooking = paymentTransactions.GroupBy(p => p.BookingId).ToDictionary(g => g.Key, g => g.ToList());

        var roomIds = allAssignments.Select(a => a.RoomId).Distinct().ToList();
        var rooms = roomIds.Count > 0 ? await _roomRepository.GetListAsync(r => roomIds.Contains(r.Id)) : new List<Room>();
        var roomDict = rooms.ToDictionary(r => r.Id);

        var roomTypeIds = allAssignments.Select(a => a.RoomTypeId)
            .Concat(bookings.Where(b => b.RoomTypeId.HasValue).Select(b => b.RoomTypeId!.Value))
            .Distinct()
            .ToList();
        var roomTypes = roomTypeIds.Count > 0 ? await _roomTypeRepository.GetListAsync(rt => roomTypeIds.Contains(rt.Id)) : new List<RoomType>();
        var hotel = await _hotelRepository.GetAsync(input.HotelId);

        var items = new List<ManagerBookingDto>();
        foreach (var b in bookings)
        {
            assignmentsByBooking.TryGetValue(b.Id, out var bAssigns);
            var displayAssigns = _stayDomainService.ResolveDisplayAssignments(b, bAssigns);
            var assignedRoomNumbers = displayAssigns
                .Select(a => roomDict.TryGetValue(a.RoomId, out var rm) ? rm.RoomNumber : null)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var assignedRoomNumber = assignedRoomNumbers.Count > 0 ? string.Join(", ", assignedRoomNumbers) : null;
            var latestAssign = displayAssigns.FirstOrDefault() ?? bAssigns?.OrderByDescending(a => a.LastModificationTime ?? a.CreationTime).FirstOrDefault();
            var resolvedRoomTypeId = b.RoomTypeId ?? latestAssign?.RoomTypeId;
            var roomType = resolvedRoomTypeId.HasValue ? roomTypes.FirstOrDefault(rt => rt.Id == resolvedRoomTypeId.Value) : null;
            paymentsByBooking.TryGetValue(b.Id, out var bPayments);
            var paymentSummary = _paymentDomainService.CalculatePaymentSummary(b.TotalAmount, bPayments);

            items.Add(new ManagerBookingDto
            {
                Id = b.Id,
                HotelId = b.HotelId,
                BookingCode = b.BookingCode,
                GuestFullName = b.GuestFullName,
                GuestPhone = b.GuestPhone,
                GuestEmail = b.GuestEmail,
                GuestIdentityNumberMasked = b.GuestIdentityNumberMasked,
                RoomTypeName = roomType?.Name ?? "Standard",
                AssignedRoomNumber = assignedRoomNumber,
                RoomsCount = Math.Max(1, b.RoomsCount),
                CheckInDate = b.CheckInDate,
                CheckOutDate = b.CheckOutDate,
                ActualCheckInTime = b.ActualCheckInTime,
                ActualCheckOutTime = b.ActualCheckOutTime,
                TotalAmount = b.TotalAmount,
                DepositAmount = b.DepositAmount,
                TotalPaidAmount = paymentSummary.TotalPaidAmount,
                OutstandingAmount = paymentSummary.OutstandingAmount,
                BookingStatus = b.BookingStatus,
                PaymentStatus = b.PaymentStatus,
                RoomAssignmentStatus = b.RoomAssignmentStatus,
                CanMarkNoShow = CanMarkNoShowBooking(b, hotel),
                IsDirectBooking = b.IsDirectBooking,
                ContractNotes = b.ContractNotes,
                SpecialRequests = b.SpecialRequests,
                RejectionReason = b.RejectionReason,
                WaivePenaltyReason = b.WaivePenaltyReason,
                PenaltyAmount = b.PenaltyAmount,
                OutstandingCheckoutReason = b.OutstandingCheckoutReason,
                OutstandingCheckoutApprovedByUserName = b.OutstandingCheckoutApprovedByUserName,
                OutstandingCheckoutTime = b.OutstandingCheckoutTime,
                OutstandingAmountAtCheckout = b.OutstandingAmountAtCheckout,
                IsEarlyCheckIn = b.IsEarlyCheckIn,
                EarlyCheckInMinutes = b.EarlyCheckInMinutes,
                EarlyCheckInFee = b.EarlyCheckInFee,
                EarlyCheckInOriginalFee = b.EarlyCheckInOriginalFee,
                EarlyCheckInWaived = b.EarlyCheckInWaived,
                EarlyCheckInWaivedReason = b.EarlyCheckInWaivedReason,
                EarlyCheckInWaivedByUserName = b.EarlyCheckInWaivedByUserName,
                EarlyCheckInApprovalTicketId = b.EarlyCheckInApprovalTicketId,
                IsEarlyCheckOut = b.IsEarlyCheckOut,
                OriginalCheckOutDate = b.OriginalCheckOutDate,
                EarlyCheckOutReleasedNights = b.EarlyCheckOutReleasedNights,
                EarlyCheckOutPenaltyAmount = b.EarlyCheckOutPenaltyAmount,
                EarlyCheckOutOriginalPenaltyAmount = b.EarlyCheckOutOriginalPenaltyAmount,
                EarlyCheckOutPenaltyWaived = b.EarlyCheckOutPenaltyWaived,
                EarlyCheckOutPenaltyWaivedReason = b.EarlyCheckOutPenaltyWaivedReason,
                EarlyCheckOutPenaltyWaivedByUserName = b.EarlyCheckOutPenaltyWaivedByUserName,
                EarlyCheckOutApprovalTicketId = b.EarlyCheckOutApprovalTicketId,
                EarlyCheckOutRefundDueAmount = b.EarlyCheckOutRefundDueAmount,
                EarlyCheckOutRefundStatus = b.EarlyCheckOutRefundStatus,
                EarlyCheckOutRefundedAt = b.EarlyCheckOutRefundedAt,
                EarlyCheckOutRefundedByUserName = b.EarlyCheckOutRefundedByUserName,
                EarlyCheckOutRefundMethod = b.EarlyCheckOutRefundMethod,
                EarlyCheckOutRefundNotes = b.EarlyCheckOutRefundNotes,
                IsLateCheckOut = b.IsLateCheckOut,
                ApprovedLateCheckOutTime = b.ApprovedLateCheckOutTime.HasValue
                    ? CheckOutPolicyDomainService.FormatHm(b.ApprovedLateCheckOutTime.Value)
                    : null,
                LateCheckOutMinutes = b.LateCheckOutMinutes,
                LateCheckOutFee = b.LateCheckOutFee,
                LateCheckOutOriginalFee = b.LateCheckOutOriginalFee,
                LateCheckOutWaived = b.LateCheckOutWaived,
                LateCheckOutWaivedReason = b.LateCheckOutWaivedReason,
                LateCheckOutWaivedByUserName = b.LateCheckOutWaivedByUserName,
                LateCheckOutApprovalTicketId = b.LateCheckOutApprovalTicketId,
                CreationTime = b.CreationTime
            });
        }

        return new PagedResultDto<ManagerBookingDto>(totalCount, items);
    }

    public async Task<ManagerBookingDto> GetAsync(Guid id, Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var b = await _bookingRepository.GetAsync(id);
        if (b.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        var allAssigns = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == b.Id);
        var displayAssigns = _stayDomainService.ResolveDisplayAssignments(b, allAssigns);
        var displayRoomIds = displayAssigns.Select(a => a.RoomId).Distinct().ToList();
        var displayRooms = displayRoomIds.Count > 0
            ? await _roomRepository.GetListAsync(r => displayRoomIds.Contains(r.Id))
            : new List<Room>();
        var displayRoomDict = displayRooms.ToDictionary(r => r.Id);
        var assignedRoomNumbers = displayAssigns
            .Select(a => displayRoomDict.TryGetValue(a.RoomId, out var rm) ? rm.RoomNumber : null)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var assignedRoomNumber = assignedRoomNumbers.Count > 0 ? string.Join(", ", assignedRoomNumbers) : null;
        var latestAssign = displayAssigns.FirstOrDefault() ?? allAssigns.OrderByDescending(a => a.LastModificationTime ?? a.CreationTime).FirstOrDefault();
        var resolvedRoomTypeId = b.RoomTypeId ?? latestAssign?.RoomTypeId;
        var roomType = resolvedRoomTypeId.HasValue ? await _roomTypeRepository.FindAsync(resolvedRoomTypeId.Value) : null;

        var paymentTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == b.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(b.TotalAmount, paymentTransactions);

        var extensions = await _stayExtensionRepository.GetListAsync(e => e.BookingId == b.Id);
        var auditLogs = await _stayAuditLogRepository.GetListAsync(l => l.BookingId == b.Id);
        var hotel = await _hotelRepository.GetAsync(hotelId);

        return new ManagerBookingDto
        {
            Id = b.Id,
            HotelId = b.HotelId,
            BookingCode = b.BookingCode,
            GuestFullName = b.GuestFullName,
            GuestPhone = b.GuestPhone,
            GuestEmail = b.GuestEmail,
            GuestIdentityNumberMasked = b.GuestIdentityNumberMasked,
            RoomTypeName = roomType?.Name ?? "Standard",
            AssignedRoomNumber = assignedRoomNumber,
            RoomsCount = Math.Max(1, b.RoomsCount),
            CheckInDate = b.CheckInDate,
            CheckOutDate = b.CheckOutDate,
            ActualCheckInTime = b.ActualCheckInTime,
            ActualCheckOutTime = b.ActualCheckOutTime,
            TotalAmount = b.TotalAmount,
            DepositAmount = b.DepositAmount,
            TotalPaidAmount = paymentSummary.TotalPaidAmount,
            OutstandingAmount = paymentSummary.OutstandingAmount,
            BookingStatus = b.BookingStatus,
            PaymentStatus = b.PaymentStatus,
            RoomAssignmentStatus = b.RoomAssignmentStatus,
            CanMarkNoShow = CanMarkNoShowBooking(b, hotel),
            IsDirectBooking = b.IsDirectBooking,
            ContractNotes = b.ContractNotes,
            SpecialRequests = b.SpecialRequests,
            RejectionReason = b.RejectionReason,
            WaivePenaltyReason = b.WaivePenaltyReason,
            PenaltyAmount = b.PenaltyAmount,
            OutstandingCheckoutReason = b.OutstandingCheckoutReason,
            OutstandingCheckoutApprovedByUserName = b.OutstandingCheckoutApprovedByUserName,
            OutstandingCheckoutTime = b.OutstandingCheckoutTime,
            OutstandingAmountAtCheckout = b.OutstandingAmountAtCheckout,
            IsEarlyCheckIn = b.IsEarlyCheckIn,
            EarlyCheckInMinutes = b.EarlyCheckInMinutes,
            EarlyCheckInFee = b.EarlyCheckInFee,
            EarlyCheckInOriginalFee = b.EarlyCheckInOriginalFee,
            EarlyCheckInWaived = b.EarlyCheckInWaived,
            EarlyCheckInWaivedReason = b.EarlyCheckInWaivedReason,
            EarlyCheckInWaivedByUserName = b.EarlyCheckInWaivedByUserName,
            EarlyCheckInApprovalTicketId = b.EarlyCheckInApprovalTicketId,
            IsEarlyCheckOut = b.IsEarlyCheckOut,
            OriginalCheckOutDate = b.OriginalCheckOutDate,
            EarlyCheckOutReleasedNights = b.EarlyCheckOutReleasedNights,
            EarlyCheckOutPenaltyAmount = b.EarlyCheckOutPenaltyAmount,
            EarlyCheckOutOriginalPenaltyAmount = b.EarlyCheckOutOriginalPenaltyAmount,
            EarlyCheckOutPenaltyWaived = b.EarlyCheckOutPenaltyWaived,
            EarlyCheckOutPenaltyWaivedReason = b.EarlyCheckOutPenaltyWaivedReason,
            EarlyCheckOutPenaltyWaivedByUserName = b.EarlyCheckOutPenaltyWaivedByUserName,
            EarlyCheckOutApprovalTicketId = b.EarlyCheckOutApprovalTicketId,
            EarlyCheckOutRefundDueAmount = b.EarlyCheckOutRefundDueAmount,
            EarlyCheckOutRefundStatus = b.EarlyCheckOutRefundStatus,
            EarlyCheckOutRefundedAt = b.EarlyCheckOutRefundedAt,
            EarlyCheckOutRefundedByUserName = b.EarlyCheckOutRefundedByUserName,
            EarlyCheckOutRefundMethod = b.EarlyCheckOutRefundMethod,
            EarlyCheckOutRefundNotes = b.EarlyCheckOutRefundNotes,
            IsLateCheckOut = b.IsLateCheckOut,
            ApprovedLateCheckOutTime = b.ApprovedLateCheckOutTime.HasValue
                ? CheckOutPolicyDomainService.FormatHm(b.ApprovedLateCheckOutTime.Value)
                : null,
            LateCheckOutMinutes = b.LateCheckOutMinutes,
            LateCheckOutFee = b.LateCheckOutFee,
            LateCheckOutOriginalFee = b.LateCheckOutOriginalFee,
            LateCheckOutWaived = b.LateCheckOutWaived,
            LateCheckOutWaivedReason = b.LateCheckOutWaivedReason,
            LateCheckOutWaivedByUserName = b.LateCheckOutWaivedByUserName,
            LateCheckOutApprovalTicketId = b.LateCheckOutApprovalTicketId,
            CreationTime = b.CreationTime,
            ParentBookingId = b.ParentBookingId,
            ParentBookingCode = b.ParentBookingId.HasValue
                ? (await _bookingRepository.FindAsync(b.ParentBookingId.Value))?.BookingCode
                : null,
            LinkedBookings = await BuildManagerLinkedBookingsAsync(b),
            RoomAdditions = (await _roomAdditionRepository.GetListAsync(a =>
                    a.ParentBookingId == b.Id || a.LinkedBookingId == b.Id))
                .OrderByDescending(a => a.CreationTime)
                .Select(a => new BookingRoomAdditionDto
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
                })
                .ToList(),
            StayExtensions = extensions
                .OrderByDescending(e => e.CreationTime)
                .Select(FrontdeskReservationAppService.MapStayExtensionDto)
                .ToList(),
            StayAuditLogs = auditLogs
                .OrderByDescending(l => l.ActionTime)
                .Select(FrontdeskReservationAppService.MapAuditLogDto)
                .ToList()
        };
    }

    private async Task<List<LinkedStayBookingSummaryDto>> BuildManagerLinkedBookingsAsync(Booking booking)
    {
        var rootId = booking.ParentBookingId ?? booking.Id;
        var groupBookings = await _bookingRepository.GetListAsync(x =>
            x.HotelId == booking.HotelId && (x.Id == rootId || x.ParentBookingId == rootId));
        var others = groupBookings.Where(x => x.Id != booking.Id).OrderBy(x => x.CreationTime).ToList();
        if (others.Count == 0)
        {
            return new List<LinkedStayBookingSummaryDto>();
        }

        var otherIds = others.Select(x => x.Id).ToList();
        var rtIds = others.Where(x => x.RoomTypeId.HasValue).Select(x => x.RoomTypeId!.Value).Distinct().ToList();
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

        return others.Select(x =>
        {
            var rtName = x.RoomTypeId.HasValue && roomTypes.TryGetValue(x.RoomTypeId.Value, out var rt) ? rt.Name : string.Empty;
            var roomNums = assigns.Where(a => a.BookingId == x.Id && rooms.ContainsKey(a.RoomId))
                .Select(a => rooms[a.RoomId].RoomNumber).Distinct().OrderBy(n => n).ToList();
            paymentsByBooking.TryGetValue(x.Id, out var bPays);
            var paySummary = _paymentDomainService.CalculatePaymentSummary(x.TotalAmount, bPays);
            return new LinkedStayBookingSummaryDto
            {
                BookingId = x.Id,
                BookingCode = x.BookingCode,
                IsParent = x.Id == rootId,
                RoomTypeName = rtName,
                RoomsCount = Math.Max(1, x.RoomsCount),
                AssignedRoomNumbers = roomNums.Count > 0 ? string.Join(", ", roomNums) : null,
                CheckInDate = x.CheckInDate,
                CheckOutDate = x.CheckOutDate,
                BookingStatus = x.BookingStatus,
                PaymentStatus = x.PaymentStatus,
                TotalAmount = x.TotalAmount,
                OutstandingAmount = paySummary.OutstandingAmount
            };
        }).ToList();
    }

    public async Task<DirectBookingAvailabilityDto> GetDirectBookingAvailabilityAsync(
        Guid hotelId,
        Guid roomTypeId,
        DateTime checkInDate,
        DateTime checkOutDate)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        if (checkOutDate.Date <= checkInDate.Date)
        {
            throw new UserFriendlyException(L["Manager:Booking:InvalidStayDates"]);
        }

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var (totalActiveRooms, availableRooms, _) = await EvaluateDirectBookingAvailabilityAsync(
            hotel,
            roomTypeId,
            checkInDate,
            checkOutDate,
            excludeBookingId: null);

        return new DirectBookingAvailabilityDto
        {
            RoomTypeId = roomTypeId,
            TotalActiveRooms = totalActiveRooms,
            AvailableRooms = availableRooms
        };
    }

    [Authorize(BookingHotelPermissions.Bookings.Create)]
    public async Task<ManagerBookingDto> CreateDirectBookingAsync(CreateDirectBookingDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        if (input.CheckOutDate.Date <= input.CheckInDate.Date)
        {
            throw new UserFriendlyException(L["Manager:Booking:InvalidStayDates"]);
        }

        var targetRoomCount = Math.Max(1, input.NumberOfRooms);
        var nights = Math.Max(1, (input.CheckOutDate.Date - input.CheckInDate.Date).Days);
        var totalAmount = targetRoomCount * input.AgreedRatePerNight * nights;

        if (input.DepositAmountReceived < 0 || (totalAmount > 0 && input.DepositAmountReceived > totalAmount))
        {
            throw new UserFriendlyException(L["Manager:Booking:DepositExceedsTotal"]);
        }

        var paymentStatus = PaymentStatus.Unpaid;
        if (input.DepositAmountReceived >= totalAmount && totalAmount > 0)
        {
            paymentStatus = PaymentStatus.Paid;
        }
        else if (input.DepositAmountReceived > 0)
        {
            paymentStatus = PaymentStatus.PartiallyPaid;
        }

        var maskedIdentity = string.Empty;
        if (!string.IsNullOrWhiteSpace(input.GuestIdentityNumber))
        {
            var raw = input.GuestIdentityNumber.Trim();
            maskedIdentity = raw.Length > 4 ? "***-***-" + raw[^4..] : raw;
        }

        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        var (plannedIn, plannedOut) = _stayDomainService.ResolvePlannedWindow(input.CheckInDate, input.CheckOutDate, hotel);
        var bookingId = GuidGenerator.Create();
        var bookingCode = $"BK-{Clock.Now:yyyyMMdd}-DIR-{Random.Shared.Next(100, 999)}";
        var assignedRoomNumbers = new List<string>();
        Booking booking;

        using (await _lockProvider.AcquireRoomTypeAndBookingLockAsync(input.HotelId, input.RoomTypeId, bookingId))
        {
            var (totalActiveRooms, availableRooms, freePhysicalRooms) = await EvaluateDirectBookingAvailabilityAsync(
                hotel,
                input.RoomTypeId,
                input.CheckInDate,
                input.CheckOutDate,
                excludeBookingId: bookingId);

            if (targetRoomCount > availableRooms)
            {
                throw new UserFriendlyException(
                    L["Manager:Booking:InsufficientRoomsAvailable", availableRooms, totalActiveRooms]);
            }

            booking = new Booking(
                bookingId,
                input.HotelId,
                bookingCode,
                input.GuestFullName,
                input.GuestPhone,
                input.GuestEmail ?? string.Empty,
                input.CheckInDate,
                input.CheckOutDate,
                totalAmount,
                input.DepositAmountReceived,
                BookingStatus.Confirmed,
                paymentStatus,
                RoomAssignmentStatus.Unassigned,
                isDirectBooking: true,
                guestIdentityNumberMasked: maskedIdentity,
                specialRequests: input.SpecialRequests,
                tenantId: CurrentTenant.Id,
                roomTypeId: input.RoomTypeId
            )
            {
                RoomsCount = targetRoomCount,
                ExpectedPaymentAmount = totalAmount,
                ContractNotes = input.ContractNotes
            };

            await _bookingRepository.InsertAsync(booking);

            // A1: Ghi nhận PaymentTransaction khi Direct Booking có thu tiền đặt cọc/thanh toán trước
            if (input.DepositAmountReceived > 0m)
            {
                var nowUtc = Clock.Now;
                var tx = new PaymentTransaction(
                    id: GuidGenerator.Create(),
                    tenantId: CurrentTenant.Id,
                    bookingId: booking.Id,
                    hotelId: booking.HotelId,
                    transactionCode: _paymentDomainService.GenerateTransactionCode(nowUtc),
                    channel: PaymentChannel.FrontdeskManual,
                    method: PaymentMethod.Cash,
                    amount: input.DepositAmountReceived,
                    currency: "VND",
                    status: PaymentTransactionStatus.Pending);

                tx.MarkSucceeded(
                    paidAt: nowUtc,
                    gatewayResponseCode: "DIRECT",
                    notes: "Direct booking upfront payment",
                    processedByUserId: CurrentUser.Id,
                    processedByUserName: CurrentUser.Name ?? CurrentUser.UserName);

                await _paymentTransactionRepository.InsertAsync(tx);
            }

            foreach (var r in freePhysicalRooms.Take(targetRoomCount))
            {
                var assignment = new RoomAssignment(
                    GuidGenerator.Create(),
                    booking.Id,
                    r.Id,
                    input.RoomTypeId,
                    input.CheckInDate,
                    input.CheckOutDate,
                    isActive: true,
                    tenantId: CurrentTenant.Id,
                    plannedCheckInDateTime: plannedIn,
                    plannedCheckOutDateTime: plannedOut);
                await _roomAssignmentRepository.InsertAsync(assignment);

                if (r.OccupancyStatus == RoomOccupancyStatus.Vacant)
                {
                    r.OccupancyStatus = RoomOccupancyStatus.Reserved;
                    await _roomRepository.UpdateAsync(r);
                }

                assignedRoomNumbers.Add(r.RoomNumber);
            }

            booking.RoomAssignmentStatus = _stayDomainService.ResolveRoomAssignmentStatus(targetRoomCount, assignedRoomNumbers.Count);
            await _bookingRepository.UpdateAsync(booking, autoSave: true);
        }

        var assignedRoomNumber = assignedRoomNumbers.Count > 0
            ? string.Join(", ", assignedRoomNumbers.OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            : null;

        var roomType = await _roomTypeRepository.FindAsync(input.RoomTypeId);

        if (_staffNotificationPublisher != null)
        {
            await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
            {
                TargetRole = StaffNotificationTargetRole.Receptionist,
                TenantId = booking.TenantId,
                HotelId = booking.HotelId,
                Category = StaffNotificationCategory.Booking,
                EventType = StaffNotificationEventType.NewBookingReceived,
                Severity = StaffNotificationSeverity.Info,
                Parameters = new Dictionary<string, string?>
                {
                    ["bookingCode"] = booking.BookingCode,
                    ["guestName"] = booking.GuestFullName,
                    ["roomsCount"] = booking.RoomsCount.ToString(),
                    ["checkIn"] = booking.CheckInDate.ToString("dd/MM/yyyy"),
                    ["checkOut"] = booking.CheckOutDate.ToString("dd/MM/yyyy"),
                    ["hotelName"] = hotel.Name
                },
                ActionUrl = $"/frontdesk/reservations?bookingId={booking.Id}",
                RelatedEntityId = booking.Id,
                DeduplicationKey = $"staff-rcp:direct-booking:{booking.Id}"
            });
        }

        await PublishHotelRealtimeAsync(
            booking.HotelId,
            BookingHotel.Realtime.RealtimeEventType.BookingCreated,
            BookingHotel.Realtime.RealtimeModules.Bookings,
            booking.Id,
            "DirectBookingCreated",
            includeTenant: true);

        return new ManagerBookingDto
        {
            Id = booking.Id,
            HotelId = booking.HotelId,
            BookingCode = booking.BookingCode,
            GuestFullName = booking.GuestFullName,
            GuestPhone = booking.GuestPhone,
            GuestEmail = booking.GuestEmail,
            GuestIdentityNumberMasked = booking.GuestIdentityNumberMasked,
            RoomTypeName = roomType?.Name ?? "Standard",
            AssignedRoomNumber = assignedRoomNumber,
            CheckInDate = booking.CheckInDate,
            CheckOutDate = booking.CheckOutDate,
            TotalAmount = booking.TotalAmount,
            DepositAmount = booking.DepositAmount,
            TotalPaidAmount = input.DepositAmountReceived,
            OutstandingAmount = Math.Max(0m, booking.TotalAmount - input.DepositAmountReceived),
            RoomsCount = Math.Max(1, booking.RoomsCount),
            BookingStatus = booking.BookingStatus,
            PaymentStatus = booking.PaymentStatus,
            RoomAssignmentStatus = booking.RoomAssignmentStatus,
            CanMarkNoShow = CanMarkNoShowBooking(booking, hotel),
            IsDirectBooking = booking.IsDirectBooking,
            ContractNotes = booking.ContractNotes,
            SpecialRequests = booking.SpecialRequests,
            CreationTime = booking.CreationTime
        };
    }

    [Authorize(BookingHotelPermissions.Bookings.ApproveException)]
    public async Task<ManagerBookingDto> ConfirmAsync(Guid id, Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var booking = await _bookingRepository.GetAsync(id);
        if (booking.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        if (booking.BookingStatus != BookingStatus.PendingConfirmation)
        {
            throw new BusinessException("BookingHotel:CannotConfirmNonPendingBooking");
        }

        booking.BookingStatus = BookingStatus.Confirmed;
        await _bookingRepository.UpdateAsync(booking);

        if (_notificationPublisher != null && booking.GuestId.HasValue)
        {
            var hotel = await _hotelRepository.FindAsync(booking.HotelId);
            await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
            {
                CustomerUserId = booking.GuestId,
                EventType = CustomerNotificationEventType.BookingConfirmedByHotel,
                BookingId = booking.Id,
                BookingCode = booking.BookingCode,
                HotelTenantId = booking.TenantId,
                HotelId = booking.HotelId,
                DeduplicationKey = CustomerNotificationDomainService.BuildBookingStatusDedupKey(
                    CustomerNotificationEventType.BookingConfirmedByHotel, booking.Id),
                Parameters = new Dictionary<string, string>
                {
                    ["bookingCode"] = booking.BookingCode,
                    ["hotelName"] = hotel?.Name ?? "Booking Hotel",
                    ["checkInDate"] = booking.CheckInDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)
                }
            });
        }

        return await GetAsync(id, hotelId);
    }

    [Authorize(BookingHotelPermissions.Bookings.ApproveException)]
    public async Task<ManagerBookingDto> RejectAsync(Guid id, RejectBookingDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var booking = await _bookingRepository.GetAsync(id);
        if (booking.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        if (booking.BookingStatus != BookingStatus.PendingConfirmation)
        {
            throw new BusinessException("BookingHotel:CannotRejectNonPendingBooking");
        }

        var previousStatus = booking.BookingStatus;
        booking.BookingStatus = BookingStatus.Rejected;
        booking.RejectionReason = input.Reason;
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
        var releasedRoomIds = new List<Guid>();
        foreach (var a in activeAssignments)
        {
            a.IsActive = false;
            await _roomAssignmentRepository.UpdateAsync(a);
            releasedRoomIds.Add(a.RoomId);
        }

        await _bookingRepository.UpdateAsync(booking, autoSave: true);

        foreach (var roomId in releasedRoomIds.Distinct())
        {
            await RecalculateRoomOccupancyAfterReleaseAsync(roomId);
        }

        if (_notificationPublisher != null && booking.GuestId.HasValue)
        {
            var hotel = await _hotelRepository.FindAsync(booking.HotelId);
            await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
            {
                CustomerUserId = booking.GuestId,
                EventType = CustomerNotificationEventType.BookingCancelledByHotel,
                BookingId = booking.Id,
                BookingCode = booking.BookingCode,
                HotelTenantId = booking.TenantId,
                HotelId = booking.HotelId,
                DeduplicationKey = CustomerNotificationDomainService.BuildBookingStatusDedupKey(
                    CustomerNotificationEventType.BookingCancelledByHotel, booking.Id),
                Parameters = new Dictionary<string, string>
                {
                    ["bookingCode"] = booking.BookingCode,
                    ["hotelName"] = hotel?.Name ?? "Booking Hotel",
                    ["publicReason"] = string.IsNullOrWhiteSpace(input.Reason) ? "-" : input.Reason.Trim()
                }
            });
        }

        return await GetAsync(id, input.HotelId);
    }

    [Authorize(BookingHotelPermissions.Bookings.ApproveException)]
    public async Task<NoShowResultDto> MarkNoShowAsync(Guid id, MarkNoShowDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        if (_noShowProcessingService != null)
        {
            var managerId = CurrentUser.Id ?? Guid.Empty;
            var managerName = CurrentUser.UserName ?? CurrentUser.Name ?? "Manager";
            var reason = !string.IsNullOrWhiteSpace(input.WaivePenaltyReason)
                ? input.WaivePenaltyReason.Trim()
                : "Manager confirmed No-Show";

            var result = await _noShowProcessingService.ExecuteNoShowAsync(
                id,
                input.HotelId,
                reason,
                isAutoNoShow: false,
                actorUserId: managerId,
                actorUserName: managerName,
                enforceStandardCheckInTimeGuard: true,
                waivePenalty: input.WaivePenalty,
                waivePenaltyReason: input.WaivePenaltyReason,
                penaltyAmountOverride: input.PenaltyAmountOverride);

            var delegatedAuditMsg = $"[AUDIT] Manager {managerName} ({managerId}) processed No-Show for booking {result.BookingCode}. WaivePenalty={input.WaivePenalty}, Reason={input.WaivePenaltyReason}, PenaltyApplied={result.PenaltyAmountApplied:N0} VNĐ, Refund={result.RefundDueAmount:N0} VNĐ.";

            return new NoShowResultDto
            {
                BookingId = result.BookingId,
                BookingStatus = result.BookingStatus,
                PaymentStatus = result.PaymentStatus,
                PenaltyAmountApplied = result.PenaltyAmountApplied,
                RefundAmountInitiated = result.RefundDueAmount,
                ReleasedRoomNumbers = result.ReleasedRoomNumbers,
                AuditMessage = delegatedAuditMsg
            };
        }

        var booking = await _bookingRepository.GetAsync(id);
        if (booking.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        if (booking.BookingStatus != BookingStatus.Confirmed)
        {
            throw new BusinessException("BookingHotel:CanOnlyMarkNoShowForConfirmedBooking");
        }

        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        if (!CanMarkNoShowBooking(booking, hotel))
        {
            throw new BusinessException("BookingHotel:NoShowBeforeStandardCheckInTime");
        }

        // 1. Giải phóng các phân phòng (Release Room Assignments)
        var assignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == id && a.IsActive);
        var releasedRooms = new List<string>();
        var releasedRoomIds = new List<Guid>();
        foreach (var a in assignments)
        {
            a.IsActive = false;
            await _roomAssignmentRepository.UpdateAsync(a);
            releasedRoomIds.Add(a.RoomId);
            var room = await _roomRepository.FindAsync(a.RoomId);
            if (room != null)
            {
                releasedRooms.Add(room.RoomNumber);
            }
        }

        if (releasedRoomIds.Count > 0 && CurrentUnitOfWork != null)
        {
            await CurrentUnitOfWork.SaveChangesAsync();
        }
        foreach (var roomId in releasedRoomIds.Distinct())
        {
            await RecalculateRoomOccupancyAfterReleaseAsync(roomId);
        }

        // 2. Quyết toán tiền phạt No-Show
        decimal penaltyApplied;
        if (input.WaivePenalty)
        {
            if (string.IsNullOrWhiteSpace(input.WaivePenaltyReason))
            {
                throw new BusinessException("BookingHotel:WaivePenaltyReasonRequired");
            }

            penaltyApplied = input.PenaltyAmountOverride ?? 0m;
            booking.WaivePenaltyReason = input.WaivePenaltyReason;
        }
        else
        {
            penaltyApplied = input.PenaltyAmountOverride ?? booking.DepositAmount;
        }

        var refundInitiated = Math.Max(0m, booking.DepositAmount - penaltyApplied);

        booking.PenaltyAmount = penaltyApplied;
        booking.BookingStatus = BookingStatus.NoShow;
        if (refundInitiated > 0)
        {
            booking.PaymentStatus = PaymentStatus.Refunded;
        }

        await _bookingRepository.UpdateAsync(booking);

        if (_notificationPublisher != null && booking.GuestId.HasValue)
        {
            var notifyHotel = await _hotelRepository.FindAsync(booking.HotelId);
            await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
            {
                CustomerUserId = booking.GuestId,
                EventType = CustomerNotificationEventType.BookingMarkedNoShow,
                BookingId = booking.Id,
                BookingCode = booking.BookingCode,
                HotelTenantId = booking.TenantId,
                HotelId = booking.HotelId,
                DeduplicationKey = CustomerNotificationDomainService.BuildBookingStatusDedupKey(
                    CustomerNotificationEventType.BookingMarkedNoShow, booking.Id),
                Parameters = new Dictionary<string, string>
                {
                    ["bookingCode"] = booking.BookingCode,
                    ["hotelName"] = notifyHotel?.Name ?? "Booking Hotel"
                }
            });
        }

        var auditMsg = $"[AUDIT] Manager {CurrentUser.UserName} ({CurrentUser.Id}) processed No-Show for booking {booking.BookingCode}. WaivePenalty={input.WaivePenalty}, Reason={input.WaivePenaltyReason}, PenaltyApplied={penaltyApplied:N0} VNĐ, Refund={refundInitiated:N0} VNĐ.";

        return new NoShowResultDto
        {
            BookingId = booking.Id,
            BookingStatus = booking.BookingStatus,
            PaymentStatus = booking.PaymentStatus,
            PenaltyAmountApplied = penaltyApplied,
            RefundAmountInitiated = refundInitiated,
            ReleasedRoomNumbers = releasedRooms,
            AuditMessage = auditMsg
        };
    }

    public async Task<PagedResultDto<StayOperationAuditLogDto>> GetStayAuditLogsAsync(GetStayOperationAuditLogsInputDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var query = await _stayAuditLogRepository.GetQueryableAsync();
        query = query.Where(x => x.HotelId == input.HotelId);

        if (input.BookingId.HasValue)
        {
            query = query.Where(x => x.BookingId == input.BookingId.Value);
        }

        if (input.ActionType.HasValue)
        {
            query = query.Where(x => x.ActionType == input.ActionType.Value);
        }

        if (input.FromDate.HasValue)
        {
            var from = input.FromDate.Value.Date;
            query = query.Where(x => x.ActionTime >= from);
        }

        if (input.ToDate.HasValue)
        {
            var toExclusive = input.ToDate.Value.Date.AddDays(1);
            query = query.Where(x => x.ActionTime < toExclusive);
        }

        if (!string.IsNullOrWhiteSpace(input.Keyword))
        {
            var kw = input.Keyword.Trim();
            query = query.Where(x => x.BookingCode.Contains(kw) || x.ActorUserName.Contains(kw));
        }

        var totalCount = await AsyncExecuter.CountAsync(query);
        var maxCount = input.MaxResultCount > 0 ? Math.Min(input.MaxResultCount, 100) : 20;
        var items = await AsyncExecuter.ToListAsync(
            query.OrderByDescending(x => x.ActionTime)
                .Skip(Math.Max(0, input.SkipCount))
                .Take(maxCount));

        return new PagedResultDto<StayOperationAuditLogDto>(
            totalCount,
            items.Select(FrontdeskReservationAppService.MapAuditLogDto).ToList());
    }

    private async Task RecalculateRoomOccupancyAfterReleaseAsync(Guid roomId)
    {
        var room = await _roomRepository.FindAsync(roomId);
        if (room == null || room.OccupancyStatus == RoomOccupancyStatus.Blocked)
        {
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

    private async Task<(int TotalActiveRooms, int AvailableRooms, List<Room> FreePhysicalRooms)> EvaluateDirectBookingAvailabilityAsync(
        Hotel hotel,
        Guid roomTypeId,
        DateTime checkInDate,
        DateTime checkOutDate,
        Guid? excludeBookingId)
    {
        var (plannedIn, plannedOut) = _stayDomainService.ResolvePlannedWindow(checkInDate, checkOutDate, hotel);
        var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId).Date;
        var startDate = checkInDate.Date;
        var endDate = checkOutDate.Date;

        var candidateRooms = (await _roomRepository.GetListAsync(r =>
            r.HotelId == hotel.Id &&
            r.RoomTypeId == roomTypeId &&
            r.IsActive &&
            r.OperationalStatus == RoomOperationalStatus.Active &&
            r.OccupancyStatus != RoomOccupancyStatus.Blocked))
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (candidateRooms.Count == 0)
        {
            return (0, 0, new List<Room>());
        }

        var candidateIds = candidateRooms.Select(r => r.Id).ToList();
        var existingActiveAssigns = await _roomAssignmentRepository.GetListAsync(a =>
            candidateIds.Contains(a.RoomId) && a.IsActive);
        var assignsByRoom = existingActiveAssigns
            .GroupBy(a => a.RoomId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var closures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == hotel.Id &&
            candidateIds.Contains(c.RoomId) &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active));
        var closuresByRoom = closures
            .GroupBy(c => c.RoomId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Kiểm tra thêm các đơn đang CheckedIn quá hạn trả phòng (overstayed) vẫn chiếm phòng hôm nay
        var activeBookingsOfType = await _bookingRepository.GetListAsync(b =>
            b.HotelId == hotel.Id &&
            b.RoomTypeId == roomTypeId &&
            (b.BookingStatus == BookingStatus.PendingConfirmation ||
             b.BookingStatus == BookingStatus.PendingPayment ||
             b.BookingStatus == BookingStatus.Confirmed ||
             b.BookingStatus == BookingStatus.CheckedIn));

        var overlappingBookings = activeBookingsOfType
            .Where(b => (!excludeBookingId.HasValue || b.Id != excludeBookingId.Value) &&
                        ((b.CheckInDate.Date < endDate && b.CheckOutDate.Date > startDate) ||
                         (b.BookingStatus == BookingStatus.CheckedIn &&
                          b.CheckOutDate.Date <= hotelToday &&
                          startDate <= hotelToday)))
            .ToList();

        var overstayedBookingIds = overlappingBookings
            .Where(b => b.BookingStatus == BookingStatus.CheckedIn && b.CheckOutDate.Date <= hotelToday)
            .Select(b => b.Id)
            .ToHashSet();

        var freePhysicalRooms = new List<Room>();
        foreach (var r in candidateRooms)
        {
            if (assignsByRoom.TryGetValue(r.Id, out var rAssigns))
            {
                if (rAssigns.Any(a => overstayedBookingIds.Contains(a.BookingId)) && startDate <= hotelToday)
                {
                    continue;
                }

                if (_stayDomainService.HasDateTimeOverlapWithBuffer(
                    plannedIn,
                    plannedOut,
                    rAssigns,
                    excludeBookingId ?? Guid.Empty,
                    hotel.TurnoverBufferMinutes,
                    hotel))
                {
                    continue;
                }
            }

            if (closuresByRoom.TryGetValue(r.Id, out var rClosures) &&
                _stayDomainService.HasOverlapWithClosures(plannedIn, plannedOut, rClosures))
            {
                continue;
            }

            freePhysicalRooms.Add(r);
        }

        // Trừ các suất phòng của những đơn đang hoạt động trong khoảng ngày nhưng chưa được gán phòng vật lý
        var assignedCountByBooking = existingActiveAssigns
            .GroupBy(a => a.BookingId)
            .ToDictionary(g => g.Key, g => g.Count());

        var unassignedOccupiedSlots = 0;
        foreach (var b in overlappingBookings)
        {
            var requested = Math.Max(1, b.RoomsCount);
            var assigned = assignedCountByBooking.GetValueOrDefault(b.Id, 0);
            if (requested > assigned)
            {
                unassignedOccupiedSlots += requested - assigned;
            }
        }

        var availableRooms = Math.Max(0, freePhysicalRooms.Count - unassignedOccupiedSlots);
        return (candidateRooms.Count, availableRooms, freePhysicalRooms);
    }

    private bool CanMarkNoShowBooking(Booking booking, Hotel hotel)
    {
        if (booking.BookingStatus != BookingStatus.Confirmed)
        {
            return false;
        }

        var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId);
        var standardCheckInAt = booking.CheckInDate.Date.Add(hotel.StandardCheckInTime);
        return hotelNow >= standardCheckInAt;
    }

    public async Task<List<ManagerAvailableRoomDto>> GetAvailableRoomsAsync(Guid id, Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var booking = await _bookingRepository.GetAsync(id);
        if (booking.HotelId != hotelId)
        {
            throw new UserFriendlyException("Đơn đặt phòng không thuộc cơ sở khách sạn hiện tại.");
        }

        if (booking.BookingStatus != BookingStatus.Confirmed && booking.BookingStatus != BookingStatus.CheckedIn)
        {
            return new List<ManagerAvailableRoomDto>();
        }

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var (plannedIn, plannedOut) = _stayDomainService.ResolvePlannedWindow(
            booking.CheckInDate, booking.CheckOutDate, hotel);

        var allRooms = await _roomRepository.GetListAsync(r =>
            r.HotelId == hotelId &&
            r.IsActive &&
            r.OperationalStatus == RoomOperationalStatus.Active &&
            r.OccupancyStatus != RoomOccupancyStatus.Blocked);

        var roomTypes = await _roomTypeRepository.GetListAsync(rt => rt.HotelId == hotelId);
        var roomTypeDict = roomTypes.ToDictionary(rt => rt.Id);

        var currentAssignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var currentAssignedRoomIds = currentAssignments.Select(a => a.RoomId).ToHashSet();

        Guid? currentRoomTypeId = booking.RoomTypeId ?? currentAssignments.FirstOrDefault()?.RoomTypeId;
        var currentBasePrice = currentRoomTypeId.HasValue && roomTypeDict.TryGetValue(currentRoomTypeId.Value, out var curRt)
            ? curRt.BasePrice
            : 0m;

        var candidateRoomIds = allRooms.Select(r => r.Id).ToList();
        var activeAssigns = candidateRoomIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => candidateRoomIds.Contains(a.RoomId) && a.IsActive && a.BookingId != booking.Id)
            : new List<RoomAssignment>();
        var assignsByRoom = activeAssigns.GroupBy(a => a.RoomId).ToDictionary(g => g.Key, g => g.ToList());

        var activeClosures = candidateRoomIds.Count > 0
            ? await _roomClosureRepository.GetListAsync(c => candidateRoomIds.Contains(c.RoomId) && c.Status == RoomClosureStatus.Active)
            : new List<RoomClosure>();
        var closuresByRoom = activeClosures.GroupBy(c => c.RoomId).ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<ManagerAvailableRoomDto>();
        foreach (var room in allRooms)
        {
            if (currentAssignedRoomIds.Contains(room.Id))
            {
                continue;
            }

            if (booking.BookingStatus == BookingStatus.CheckedIn && room.OccupancyStatus == RoomOccupancyStatus.Occupied)
            {
                continue;
            }

            if (assignsByRoom.TryGetValue(room.Id, out var rAssigns) &&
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

            roomTypeDict.TryGetValue(room.RoomTypeId, out var rt);
            var basePrice = rt?.BasePrice ?? 0m;
            var isSame = currentRoomTypeId.HasValue && room.RoomTypeId == currentRoomTypeId.Value;

            result.Add(new ManagerAvailableRoomDto
            {
                RoomId = room.Id,
                RoomNumber = room.RoomNumber,
                Floor = room.Floor,
                RoomTypeId = room.RoomTypeId,
                RoomTypeName = rt?.Name ?? string.Empty,
                BasePrice = basePrice,
                IsSameRoomType = isSame,
                IsUpgrade = !isSame && basePrice > currentBasePrice
            });
        }

        return result
            .OrderByDescending(x => x.IsSameRoomType)
            .ThenBy(x => x.BasePrice)
            .ThenBy(x => x.Floor)
            .ThenBy(x => x.RoomNumber, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<ManagerBookingDto> ReassignRoomAsync(Guid id, ManagerReassignRoomDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var booking = await _bookingRepository.GetAsync(id);
        if (booking.HotelId != input.HotelId)
        {
            throw new UserFriendlyException("Đơn đặt phòng không thuộc cơ sở khách sạn hiện tại.");
        }

        if (booking.BookingStatus != BookingStatus.Confirmed && booking.BookingStatus != BookingStatus.CheckedIn)
        {
            throw new UserFriendlyException("Chỉ hỗ trợ đổi phòng cho đơn ở trạng thái Đã xác nhận hoặc Đang lưu trú.");
        }

        var hotel = await _hotelRepository.GetAsync(input.HotelId);
        var (plannedIn, plannedOut) = _stayDomainService.ResolvePlannedWindow(
            booking.CheckInDate, booking.CheckOutDate, hotel);

        var newRoom = await _roomRepository.GetAsync(input.NewRoomId);
        if (newRoom.HotelId != input.HotelId || !newRoom.IsActive || newRoom.OperationalStatus != RoomOperationalStatus.Active)
        {
            throw new UserFriendlyException($"Phòng {newRoom.RoomNumber} hiện không sẵn sàng khai thác.");
        }

        var otherAssigns = await _roomAssignmentRepository.GetListAsync(a =>
            a.RoomId == newRoom.Id && a.IsActive && a.BookingId != booking.Id);
        if (_stayDomainService.HasDateTimeOverlapWithBuffer(
            plannedIn, plannedOut, otherAssigns, booking.Id, hotel.TurnoverBufferMinutes, hotel))
        {
            throw new UserFriendlyException($"Phòng {newRoom.RoomNumber} đã có lịch đặt trùng trong khoảng thời gian lưu trú.");
        }

        var closures = await _roomClosureRepository.GetListAsync(c =>
            c.RoomId == newRoom.Id && c.Status == RoomClosureStatus.Active);
        if (_stayDomainService.HasOverlapWithClosures(plannedIn, plannedOut, closures))
        {
            throw new UserFriendlyException($"Phòng {newRoom.RoomNumber} có lịch đóng phòng / bảo trì trùng thời gian lưu trú.");
        }

        var currentAssignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        if (currentAssignments.Any(a => a.RoomId == newRoom.Id))
        {
            throw new UserFriendlyException($"Đơn đặt phòng hiện đã được gán phòng {newRoom.RoomNumber}.");
        }

        var targetAssignment = input.CurrentRoomId.HasValue
            ? currentAssignments.FirstOrDefault(a => a.RoomId == input.CurrentRoomId.Value)
            : currentAssignments.FirstOrDefault();

        var oldRoomNumber = string.Empty;
        if (targetAssignment != null)
        {
            var oldRoom = await _roomRepository.FindAsync(targetAssignment.RoomId);
            if (oldRoom != null)
            {
                oldRoomNumber = oldRoom.RoomNumber;
                if (oldRoom.OccupancyStatus == RoomOccupancyStatus.Occupied)
                {
                    oldRoom.HousekeepingStatus = HousekeepingStatus.Dirty;
                }
                if (oldRoom.OccupancyStatus == RoomOccupancyStatus.Occupied || oldRoom.OccupancyStatus == RoomOccupancyStatus.Reserved)
                {
                    oldRoom.OccupancyStatus = RoomOccupancyStatus.Vacant;
                    await _roomRepository.UpdateAsync(oldRoom);
                }
            }

            targetAssignment.RoomId = newRoom.Id;
            targetAssignment.RoomTypeId = newRoom.RoomTypeId;
            await _roomAssignmentRepository.UpdateAsync(targetAssignment);
        }
        else
        {
            var newAssign = new RoomAssignment(
                GuidGenerator.Create(),
                booking.Id,
                newRoom.Id,
                newRoom.RoomTypeId,
                booking.CheckInDate,
                booking.CheckOutDate,
                isActive: true,
                tenantId: CurrentTenant.Id,
                plannedCheckInDateTime: plannedIn,
                plannedCheckOutDateTime: plannedOut);
            await _roomAssignmentRepository.InsertAsync(newAssign);
            booking.RoomAssignmentStatus = booking.RoomsCount <= 1
                ? RoomAssignmentStatus.Assigned
                : RoomAssignmentStatus.PartiallyAssigned;
            await _bookingRepository.UpdateAsync(booking);
        }

        if (booking.BookingStatus == BookingStatus.CheckedIn)
        {
            newRoom.OccupancyStatus = RoomOccupancyStatus.Occupied;
            await _roomRepository.UpdateAsync(newRoom);
        }
        else if (booking.BookingStatus == BookingStatus.Confirmed && newRoom.OccupancyStatus == RoomOccupancyStatus.Vacant)
        {
            newRoom.OccupancyStatus = RoomOccupancyStatus.Reserved;
            await _roomRepository.UpdateAsync(newRoom);
        }

        // Gửi thông báo cho Khách hàng nếu là đổi từ phòng cũ sang phòng mới
        if (_notificationPublisher != null && booking.GuestId.HasValue && !string.IsNullOrWhiteSpace(oldRoomNumber))
        {
            await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
            {
                CustomerUserId = booking.GuestId,
                EventType = CustomerNotificationEventType.RoomReassigned,
                BookingId = booking.Id,
                BookingCode = booking.BookingCode,
                HotelTenantId = booking.TenantId,
                HotelId = booking.HotelId,
                DeduplicationKey = CustomerNotificationDomainService.BuildRoomReassignedDedupKey(
                    booking.Id,
                    oldRoomNumber,
                    newRoom.RoomNumber,
                    Clock.Now),
                Parameters = new Dictionary<string, string>
                {
                    ["bookingCode"] = booking.BookingCode,
                    ["hotelName"] = hotel.Name,
                    ["oldRoomNumber"] = oldRoomNumber,
                    ["newRoomNumber"] = newRoom.RoomNumber
                }
            });
        }

        await PublishHotelRealtimeAsync(
            input.HotelId,
            BookingHotel.Realtime.RealtimeEventType.RoomStatusChanged,
            BookingHotel.Realtime.RealtimeModules.Rooms,
            newRoom.Id,
            "ManagerRoomReassigned");
        await PublishHotelRealtimeAsync(
            input.HotelId,
            BookingHotel.Realtime.RealtimeEventType.BookingRoomChanged,
            BookingHotel.Realtime.RealtimeModules.Bookings,
            booking.Id,
            "ManagerRoomReassigned");

        return await GetAsync(booking.Id, input.HotelId);
    }
}
