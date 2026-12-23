using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BookingHotel.Approvals;
using BookingHotel.Concurrency;
using BookingHotel.Folios;
using BookingHotel.Frontdesk.Dtos;
using BookingHotel.Hotels;
using BookingHotel.Notifications;
using BookingHotel.Payments;
using BookingHotel.PublicHotels;
using BookingHotel.Rooms;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;

namespace BookingHotel.Bookings;

/// <summary>
/// Unified backend engine for No-Show preview, manual/automatic No-Show execution,
/// Late Arrival Hold management, and controlled No-Show Reinstatement with live inventory verification.
/// </summary>
public class NoShowProcessingService : ITransientDependency
{
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<RoomClosure, Guid> _roomClosureRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly IRepository<StayOperationAuditLog, Guid> _stayAuditLogRepository;
    private readonly IRepository<OperationalApprovalTicket, Guid> _approvalTicketRepository;
    private readonly NoShowDomainService _noShowDomainService;
    private readonly BookingPaymentDomainService _paymentDomainService;
    private readonly PublicHotelDiscoveryDomainService _discoveryDomainService;
    private readonly IStayInventoryLockProvider _lockProvider;
    private readonly FolioSyncService? _folioSyncService;
    private readonly ICustomerNotificationPublisher? _notificationPublisher;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;

    public NoShowProcessingService(
        IRepository<Booking, Guid> bookingRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<RoomClosure, Guid> roomClosureRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        IRepository<StayOperationAuditLog, Guid> stayAuditLogRepository,
        IRepository<OperationalApprovalTicket, Guid> approvalTicketRepository,
        NoShowDomainService noShowDomainService,
        BookingPaymentDomainService paymentDomainService,
        PublicHotelDiscoveryDomainService discoveryDomainService,
        IStayInventoryLockProvider lockProvider,
        IGuidGenerator guidGenerator,
        IClock clock,
        FolioSyncService? folioSyncService = null,
        ICustomerNotificationPublisher? notificationPublisher = null)
    {
        _bookingRepository = bookingRepository;
        _hotelRepository = hotelRepository;
        _roomRepository = roomRepository;
        _roomTypeRepository = roomTypeRepository;
        _roomClosureRepository = roomClosureRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _stayAuditLogRepository = stayAuditLogRepository;
        _approvalTicketRepository = approvalTicketRepository;
        _noShowDomainService = noShowDomainService;
        _paymentDomainService = paymentDomainService;
        _discoveryDomainService = discoveryDomainService;
        _lockProvider = lockProvider;
        _guidGenerator = guidGenerator;
        _clock = clock;
        _folioSyncService = folioSyncService;
        _notificationPublisher = notificationPublisher;
    }

    public async Task<FrontdeskNoShowPreviewDto> PreviewNoShowAsync(Guid bookingId, Guid hotelId)
    {
        var booking = await _bookingRepository.GetAsync(bookingId);
        if (booking.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(_clock.Now, hotel.TimeZoneId);
        var eligibility = _noShowDomainService.EvaluateManualNoShowEligibility(booking, hotel, hotelNow);

        var payments = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paySummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, payments);
        var effectivePaid = Math.Max(paySummary.TotalPaidAmount, booking.DepositAmount);

        var penaltyEval = _noShowDomainService.CalculateNoShowPenalty(booking, effectivePaid);

        var assignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var roomIds = assignments.Select(a => a.RoomId).Distinct().ToList();
        var rooms = roomIds.Count > 0
            ? await _roomRepository.GetListAsync(r => roomIds.Contains(r.Id))
            : new List<Room>();

        return new FrontdeskNoShowPreviewDto
        {
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            BookingStatus = booking.BookingStatus,
            CanMarkNoShow = eligibility.CanMarkNoShow,
            BlockReason = eligibility.BlockReasonCode,
            IsBeforeCutoff = eligibility.IsBeforeCutoff,
            EffectiveCutoffLocal = eligibility.EffectiveCutoffLocal,
            IsLateArrivalGuaranteed = booking.IsLateArrivalGuaranteed,
            LateArrivalHoldUntil = booking.LateArrivalHoldUntil,
            RatePlanName = penaltyEval.RatePlanName,
            IsRefundable = penaltyEval.IsRefundable,
            TotalAmount = booking.TotalAmount,
            TotalPaidAmount = effectivePaid,
            EstimatedPenaltyAmount = penaltyEval.PenaltyAmount,
            EstimatedRefundDueAmount = penaltyEval.RefundDueAmount,
            AssignedRoomNumbersToRelease = rooms.Select(r => r.RoomNumber).OrderBy(n => n).ToList()
        };
    }

    public async Task<NoShowExecutionResultDto> ExecuteNoShowAsync(
        Guid bookingId,
        Guid hotelId,
        string reason,
        bool isAutoNoShow,
        Guid actorUserId,
        string actorUserName,
        bool enforceStandardCheckInTimeGuard,
        bool waivePenalty = false,
        string? waivePenaltyReason = null,
        decimal? penaltyAmountOverride = null)
    {
        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(bookingId);

        var booking = await _bookingRepository.GetAsync(bookingId);
        if (booking.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        if (booking.BookingStatus != BookingStatus.Confirmed || booking.ActualCheckInTime.HasValue)
        {
            throw new BusinessException("BookingHotel:CanOnlyMarkNoShowForConfirmedBooking");
        }

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var nowUtc = _clock.Now.ToUniversalTime();
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(_clock.Now, hotel.TimeZoneId);

        if (enforceStandardCheckInTimeGuard)
        {
            var eligibility = _noShowDomainService.EvaluateManualNoShowEligibility(booking, hotel, hotelNow);
            if (!eligibility.CanMarkNoShow)
            {
                throw new BusinessException(eligibility.BlockReasonCode ?? "BookingHotel:CannotMarkNoShowBeforeCheckInTime");
            }
        }

        if (isAutoNoShow && !_noShowDomainService.IsPastAutoNoShowCutoff(booking, hotel, hotelNow))
        {
            throw new BusinessException("BookingHotel:CannotMarkNoShowBeforeCheckInTime");
        }

        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? "Auto No-Show after cut-off" : reason.Trim();
        if (!isAutoNoShow && trimmedReason.Length < 5)
        {
            throw new BusinessException("BookingHotel:NoShowReasonRequired");
        }

        var beforeSnapshot = JsonSerializer.Serialize(new
        {
            booking.BookingStatus,
            booking.PaymentStatus,
            booking.RoomAssignmentStatus,
            booking.PenaltyAmount
        });

        // 1. Release all active room assignments (only for this un-checked-in booking)
        var assignments = await _roomAssignmentRepository.GetListAsync(a => a.BookingId == booking.Id && a.IsActive);
        var releasedRoomIds = new List<Guid>();
        var releasedRoomNumbers = new List<string>();
        foreach (var assignment in assignments)
        {
            assignment.IsActive = false;
            await _roomAssignmentRepository.UpdateAsync(assignment, autoSave: false);
            releasedRoomIds.Add(assignment.RoomId);
            var room = await _roomRepository.FindAsync(assignment.RoomId);
            if (room != null)
            {
                releasedRoomNumbers.Add(room.RoomNumber);
            }
        }

        booking.RoomAssignmentStatus = RoomAssignmentStatus.Unassigned;

        // 2. Calculate penalty from Rate Plan snapshot
        var payments = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paySummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, payments);
        var effectivePaid = Math.Max(paySummary.TotalPaidAmount, booking.DepositAmount);
        var penaltyEval = _noShowDomainService.CalculateNoShowPenalty(booking, effectivePaid);

        decimal penaltyApplied;
        if (waivePenalty)
        {
            if (string.IsNullOrWhiteSpace(waivePenaltyReason))
            {
                throw new BusinessException("BookingHotel:WaivePenaltyReasonRequired");
            }

            penaltyApplied = Math.Max(0m, penaltyAmountOverride ?? 0m);
            booking.WaivePenaltyReason = waivePenaltyReason.Trim();
        }
        else if (penaltyAmountOverride.HasValue)
        {
            penaltyApplied = Math.Max(0m, penaltyAmountOverride.Value);
        }
        else
        {
            penaltyApplied = penaltyEval.PenaltyAmount;
        }

        var refundDue = Math.Max(0m, effectivePaid - penaltyApplied);

        booking.PenaltyAmount = penaltyApplied;
        booking.BookingStatus = BookingStatus.NoShow;
        booking.NoShowProcessedAt = nowUtc;
        booking.NoShowReason = trimmedReason.Length > 500 ? trimmedReason[..500] : trimmedReason;
        booking.IsAutoNoShow = isAutoNoShow;

        if (refundDue > 0m)
        {
            booking.CancellationRefundDueAmount = refundDue;
            booking.CancellationRefundStatus = BookingRefundStatus.PendingRefund;
        }

        await _bookingRepository.UpdateAsync(booking, autoSave: true);

        // 3. Recalculate occupancy for released physical rooms
        foreach (var roomId in releasedRoomIds.Distinct())
        {
            await RecalculateRoomOccupancyAfterReleaseAsync(roomId);
        }

        // 4. Sync Folio status (Void)
        if (_folioSyncService != null)
        {
            await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);
        }

        // 5. Write unified StayOperationAuditLog
        var afterSnapshot = JsonSerializer.Serialize(new
        {
            booking.BookingStatus,
            booking.PaymentStatus,
            booking.RoomAssignmentStatus,
            PenaltyAmountApplied = penaltyApplied,
            RefundDueAmount = refundDue,
            ReleasedRooms = releasedRoomNumbers,
            IsAutoNoShow = isAutoNoShow,
            RatePlanRefundable = penaltyEval.IsRefundable
        });

        await _stayAuditLogRepository.InsertAsync(
            new StayOperationAuditLog(
                _guidGenerator.Create(),
                booking.TenantId,
                booking.HotelId,
                booking.Id,
                booking.BookingCode,
                isAutoNoShow ? StayOperationAuditActionType.AutoNoShow : StayOperationAuditActionType.ManualNoShow,
                actorUserId,
                string.IsNullOrWhiteSpace(actorUserName) ? "System" : actorUserName,
                nowUtc,
                beforeSnapshot,
                afterSnapshot,
                trimmedReason),
            autoSave: true);

        // 6. Publish In-App + Email notification (RM-022 / RM-023)
        if (_notificationPublisher != null && (booking.GuestId.HasValue || !string.IsNullOrWhiteSpace(booking.GuestEmail)))
        {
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
                    ["hotelName"] = hotel.Name,
                    ["amount"] = CustomerNotificationDomainService.FormatVnd(penaltyApplied),
                    ["refundAmount"] = CustomerNotificationDomainService.FormatVnd(refundDue)
                }
            });
        }

        return new NoShowExecutionResultDto
        {
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            BookingStatus = booking.BookingStatus,
            PaymentStatus = booking.PaymentStatus,
            PenaltyAmountApplied = penaltyApplied,
            RefundDueAmount = refundDue,
            ReleasedRoomNumbers = releasedRoomNumbers.OrderBy(n => n).ToList(),
            ProcessedAt = nowUtc,
            IsAutoNoShow = isAutoNoShow
        };
    }

    public async Task SetLateArrivalHoldAsync(
        Guid bookingId,
        Guid hotelId,
        SetLateArrivalHoldInput input,
        Guid actorUserId,
        string actorUserName)
    {
        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(bookingId);

        var booking = await _bookingRepository.GetAsync(bookingId);
        if (booking.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        if (booking.BookingStatus != BookingStatus.Confirmed || booking.ActualCheckInTime.HasValue)
        {
            throw new BusinessException("BookingHotel:CanOnlyMarkNoShowForConfirmedBooking");
        }

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(_clock.Now, hotel.TimeZoneId);

        var beforeSnapshot = JsonSerializer.Serialize(new
        {
            booking.IsLateArrivalGuaranteed,
            booking.LateArrivalHoldUntil,
            booking.LateArrivalNotes
        });

        if (input.IsLateArrivalGuaranteed)
        {
            if (!input.HoldUntil.HasValue ||
                input.HoldUntil.Value <= hotelNow ||
                input.HoldUntil.Value.Date > booking.CheckOutDate.Date)
            {
                throw new BusinessException("BookingHotel:InvalidLateArrivalHoldTime");
            }

            booking.IsLateArrivalGuaranteed = true;
            booking.LateArrivalHoldUntil = input.HoldUntil.Value;
            booking.LateArrivalNotes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
        }
        else
        {
            booking.IsLateArrivalGuaranteed = false;
            booking.LateArrivalHoldUntil = null;
            booking.LateArrivalNotes = null;
        }

        await _bookingRepository.UpdateAsync(booking, autoSave: true);

        var afterSnapshot = JsonSerializer.Serialize(new
        {
            booking.IsLateArrivalGuaranteed,
            booking.LateArrivalHoldUntil,
            booking.LateArrivalNotes
        });

        await _stayAuditLogRepository.InsertAsync(
            new StayOperationAuditLog(
                _guidGenerator.Create(),
                booking.TenantId,
                booking.HotelId,
                booking.Id,
                booking.BookingCode,
                StayOperationAuditActionType.LateArrivalHoldRecorded,
                actorUserId,
                actorUserName,
                _clock.Now.ToUniversalTime(),
                beforeSnapshot,
                afterSnapshot,
                booking.LateArrivalNotes),
            autoSave: true);
    }

    public async Task<ReinstateNoShowPreviewDto> PreviewReinstateNoShowAsync(
        Guid bookingId,
        Guid hotelId,
        bool canReinstateDirectly)
    {
        var booking = await _bookingRepository.GetAsync(bookingId);
        if (booking.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var hotelToday = HotelTimeZoneHelper.GetHotelNow(_clock.Now, hotel.TimeZoneId).Date;
        var dateEval = _noShowDomainService.EvaluateReinstateDateEligibility(booking, hotelToday);

        var roomType = booking.RoomTypeId.HasValue
            ? await _roomTypeRepository.FindAsync(booking.RoomTypeId.Value)
            : null;

        var hasPendingTicket = await _approvalTicketRepository.AnyAsync(t =>
            t.HotelId == hotelId &&
            t.BookingId == booking.Id &&
            t.TicketType == ApprovalTicketType.NoShowReinstate &&
            t.Status == ApprovalTicketStatus.Pending);

        var roomsNeeded = Math.Max(1, booking.RoomsCount);
        var availableRooms = 0;
        var isAvailable = false;
        var unavailableReason = dateEval.BlockReasonCode;

        if (dateEval.CanReinstate && roomType != null)
        {
            availableRooms = await CountAvailableRoomsForWindowAsync(
                hotel.Id,
                roomType,
                dateEval.RemainingFromDate,
                dateEval.RemainingToDate);
            isAvailable = availableRooms >= roomsNeeded;
            if (!isAvailable)
            {
                unavailableReason = "BookingHotel:NoInventoryAvailableForReinstate";
            }
        }
        else if (dateEval.CanReinstate && roomType == null)
        {
            unavailableReason = "BookingHotel:NoInventoryAvailableForReinstate";
        }

        return new ReinstateNoShowPreviewDto
        {
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            RoomTypeName = roomType?.Name ?? string.Empty,
            RoomsCount = roomsNeeded,
            OriginalCheckInDate = booking.CheckInDate,
            OriginalCheckOutDate = booking.CheckOutDate,
            RemainingFromDate = dateEval.RemainingFromDate,
            RemainingToDate = dateEval.RemainingToDate,
            IsAvailable = isAvailable,
            AvailableRoomCount = availableRooms,
            CanReinstateDirectly = canReinstateDirectly,
            HasPendingApprovalTicket = hasPendingTicket,
            UnavailableReason = unavailableReason
        };
    }

    public async Task<ReinstateNoShowResultDto> RequestOrExecuteReinstateAsync(
        Guid bookingId,
        Guid hotelId,
        string reason,
        bool canReinstateDirectly,
        Guid actorUserId,
        string actorUserName)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length < 5)
        {
            throw new BusinessException("BookingHotel:NoShowReasonRequired");
        }

        var preview = await PreviewReinstateNoShowAsync(bookingId, hotelId, canReinstateDirectly);
        if (!preview.IsAvailable)
        {
            throw new BusinessException(preview.UnavailableReason ?? "BookingHotel:NoInventoryAvailableForReinstate");
        }

        if (canReinstateDirectly)
        {
            await ExecuteReinstateCoreAsync(bookingId, hotelId, trimmedReason, actorUserId, actorUserName);
            return new ReinstateNoShowResultDto
            {
                RequiresApproval = false,
                Reinstated = true,
                BookingStatus = BookingStatus.Confirmed
            };
        }

        if (preview.HasPendingApprovalTicket)
        {
            throw new BusinessException("BookingHotel:ApprovalTicketAlreadyExistsForBooking");
        }

        var booking = await _bookingRepository.GetAsync(bookingId);
        var ticket = new OperationalApprovalTicket(
            _guidGenerator.Create(),
            booking.HotelId,
            ApprovalTicketType.NoShowReinstate,
            actorUserId,
            string.IsNullOrWhiteSpace(actorUserName) ? "Receptionist" : actorUserName,
            trimmedReason,
            tenantId: booking.TenantId,
            bookingId: booking.Id,
            amount: booking.PenaltyAmount);

        await _approvalTicketRepository.InsertAsync(ticket, autoSave: true);

        return new ReinstateNoShowResultDto
        {
            RequiresApproval = true,
            ApprovalTicketId = ticket.Id,
            Reinstated = false,
            BookingStatus = booking.BookingStatus
        };
    }

    public async Task ApplyApprovedReinstateTicketAsync(
        OperationalApprovalTicket ticket,
        Guid approverUserId,
        string approverUserName)
    {
        if (!ticket.BookingId.HasValue)
        {
            return;
        }

        await ExecuteReinstateCoreAsync(
            ticket.BookingId.Value,
            ticket.HotelId,
            ticket.Reason,
            approverUserId,
            approverUserName);
    }

    private async Task ExecuteReinstateCoreAsync(
        Guid bookingId,
        Guid hotelId,
        string reason,
        Guid actorUserId,
        string actorUserName)
    {
        var bookingForType = await _bookingRepository.GetAsync(bookingId);
        if (bookingForType.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(bookingId);
        IDisposable? roomTypeLock = bookingForType.RoomTypeId.HasValue
            ? await _lockProvider.AcquireRoomTypeLockAsync(hotelId, bookingForType.RoomTypeId.Value)
            : null;

        try
        {
            var booking = await _bookingRepository.GetAsync(bookingId);
            var hotel = await _hotelRepository.GetAsync(hotelId);
            var hotelToday = HotelTimeZoneHelper.GetHotelNow(_clock.Now, hotel.TimeZoneId).Date;
            var dateEval = _noShowDomainService.EvaluateReinstateDateEligibility(booking, hotelToday);
            if (!dateEval.CanReinstate)
            {
                throw new BusinessException(dateEval.BlockReasonCode ?? "BookingHotel:CannotReinstateNonNoShowBooking");
            }

            if (!booking.RoomTypeId.HasValue)
            {
                throw new BusinessException("BookingHotel:NoInventoryAvailableForReinstate");
            }

            var roomType = await _roomTypeRepository.GetAsync(booking.RoomTypeId.Value);
            var availableRooms = await CountAvailableRoomsForWindowAsync(
                hotel.Id,
                roomType,
                dateEval.RemainingFromDate,
                dateEval.RemainingToDate);

            if (availableRooms < Math.Max(1, booking.RoomsCount))
            {
                throw new BusinessException("BookingHotel:NoInventoryAvailableForReinstate");
            }

            var beforeSnapshot = JsonSerializer.Serialize(new
            {
                booking.BookingStatus,
                booking.PenaltyAmount,
                booking.RoomAssignmentStatus,
                booking.CancellationRefundDueAmount,
                booking.CancellationRefundStatus
            });

            // Per Clarify Q1: keep original CheckInDate, CheckOutDate & TotalAmount; reset PenaltyAmount & Unassigned
            var nowUtc = _clock.Now.ToUniversalTime();
            booking.BookingStatus = BookingStatus.Confirmed;
            booking.RoomAssignmentStatus = RoomAssignmentStatus.Unassigned;
            booking.PenaltyAmount = 0m;
            booking.WaivePenaltyReason = null;
            booking.NoShowReinstatedAt = nowUtc;
            if (booking.CancellationRefundStatus == BookingRefundStatus.PendingRefund)
            {
                booking.CancellationRefundDueAmount = 0m;
                booking.CancellationRefundStatus = BookingRefundStatus.None;
            }

            await _bookingRepository.UpdateAsync(booking, autoSave: true);

            if (_folioSyncService != null)
            {
                await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);
            }

            var afterSnapshot = JsonSerializer.Serialize(new
            {
                booking.BookingStatus,
                booking.PenaltyAmount,
                booking.RoomAssignmentStatus,
                booking.NoShowReinstatedAt,
                RemainingFromDate = dateEval.RemainingFromDate,
                RemainingToDate = dateEval.RemainingToDate
            });

            await _stayAuditLogRepository.InsertAsync(
                new StayOperationAuditLog(
                    _guidGenerator.Create(),
                    booking.TenantId,
                    booking.HotelId,
                    booking.Id,
                    booking.BookingCode,
                    StayOperationAuditActionType.NoShowReinstated,
                    actorUserId,
                    string.IsNullOrWhiteSpace(actorUserName) ? "Manager" : actorUserName,
                    nowUtc,
                    beforeSnapshot,
                    afterSnapshot,
                    reason),
                autoSave: true);
        }
        finally
        {
            roomTypeLock?.Dispose();
        }
    }

    private async Task<int> CountAvailableRoomsForWindowAsync(
        Guid hotelId,
        RoomType roomType,
        DateTime fromDate,
        DateTime toDate)
    {
        var stayWindow = new NormalizedStayWindow
        {
            CheckInDate = fromDate.Date,
            CheckOutDate = toDate.Date,
            Nights = Math.Max(1, (toDate.Date - fromDate.Date).Days),
            Guests = 1,
            Rooms = 1
        };

        var rooms = await _roomRepository.GetListAsync(r => r.HotelId == hotelId && r.RoomTypeId == roomType.Id);
        var closures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == hotelId &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
            c.StartDate < stayWindow.CheckOutDate &&
            (!c.EndDate.HasValue || c.EndDate.Value > stayWindow.CheckInDate));

        var activeBookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == hotelId &&
            BookingStatusExtensions.InventoryOccupyingStatuses.Contains(b.BookingStatus) &&
            b.CheckInDate < stayWindow.CheckOutDate &&
            b.CheckOutDate > stayWindow.CheckInDate);

        var activeBookingIds = activeBookings.Select(b => b.Id).ToList();
        var activeAssignments = activeBookingIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a =>
                a.IsActive &&
                activeBookingIds.Contains(a.BookingId) &&
                a.FromDate < stayWindow.CheckOutDate &&
                a.ToDate > stayWindow.CheckInDate)
            : new List<RoomAssignment>();

        var availability = _discoveryDomainService.CalculateAvailableRoomCount(
            roomType,
            stayWindow,
            rooms,
            closures,
            activeBookings,
            activeAssignments);

        return availability.AvailableRoomCount;
    }

    private async Task RecalculateRoomOccupancyAfterReleaseAsync(Guid roomId)
    {
        var room = await _roomRepository.FindAsync(roomId);
        if (room == null || room.OccupancyStatus == RoomOccupancyStatus.Blocked)
        {
            return;
        }

        var remainingAssignments = await _roomAssignmentRepository.GetListAsync(a => a.RoomId == roomId && a.IsActive);
        if (remainingAssignments.Count == 0)
        {
            room.OccupancyStatus = RoomOccupancyStatus.Vacant;
            await _roomRepository.UpdateAsync(room, autoSave: true);
            return;
        }

        var bookingIds = remainingAssignments.Select(a => a.BookingId).Distinct().ToList();
        var bookings = await _bookingRepository.GetListAsync(b => bookingIds.Contains(b.Id));

        if (bookings.Any(b => b.BookingStatus == BookingStatus.CheckedIn))
        {
            room.OccupancyStatus = RoomOccupancyStatus.Occupied;
        }
        else if (bookings.Any(b =>
                     b.BookingStatus == BookingStatus.Confirmed ||
                     b.BookingStatus == BookingStatus.PendingConfirmation ||
                     b.BookingStatus == BookingStatus.PendingPayment))
        {
            room.OccupancyStatus = RoomOccupancyStatus.Reserved;
        }
        else
        {
            room.OccupancyStatus = RoomOccupancyStatus.Vacant;
        }

        await _roomRepository.UpdateAsync(room, autoSave: true);
    }
}
