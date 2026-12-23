using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Approvals;
using BookingHotel.Bookings;
using BookingHotel.Concurrency;
using BookingHotel.Folios.Dtos;
using BookingHotel.Frontdesk;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Notifications;
using BookingHotel.Payments;
using BookingHotel.Permissions;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Folios;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Folios.View)]
public class FrontdeskFolioAppService : FrontdeskAppServiceBase, IFrontdeskFolioAppService
{
    private readonly IRepository<Folio, Guid> _folioRepository;
    private readonly IRepository<FolioLineItem, Guid> _lineItemRepository;
    private readonly IRepository<HotelExtraService, Guid> _extraServiceRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly IRepository<OperationalApprovalTicket, Guid> _approvalTicketRepository;
    private readonly FolioDomainService _folioDomainService;
    private readonly FolioSyncService _folioSyncService;
    private readonly BookingPaymentDomainService _paymentDomainService;
    private readonly IStayInventoryLockProvider _lockProvider;
    private readonly ICustomerNotificationPublisher? _notificationPublisher;

    public FrontdeskFolioAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Folio, Guid> folioRepository,
        IRepository<FolioLineItem, Guid> lineItemRepository,
        IRepository<HotelExtraService, Guid> extraServiceRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        IRepository<OperationalApprovalTicket, Guid> approvalTicketRepository,
        FolioDomainService folioDomainService,
        FolioSyncService folioSyncService,
        BookingPaymentDomainService paymentDomainService,
        IStayInventoryLockProvider lockProvider,
        ICustomerNotificationPublisher? notificationPublisher = null)
        : base(userHotelAssignmentRepository)
    {
        _folioRepository = folioRepository;
        _lineItemRepository = lineItemRepository;
        _extraServiceRepository = extraServiceRepository;
        _bookingRepository = bookingRepository;
        _hotelRepository = hotelRepository;
        _roomTypeRepository = roomTypeRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _roomRepository = roomRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _approvalTicketRepository = approvalTicketRepository;
        _folioDomainService = folioDomainService;
        _folioSyncService = folioSyncService;
        _paymentDomainService = paymentDomainService;
        _lockProvider = lockProvider;
        _notificationPublisher = notificationPublisher;
    }

    public async Task<PagedResultDto<FrontdeskFolioListItemDto>> GetListAsync(GetFrontdeskFoliosInput input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        // Lazy backfill: ensure recent/active bookings in this hotel have a Folio (EC-01)
        var recentBookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == input.HotelId &&
            (b.BookingStatus == BookingStatus.Confirmed ||
             b.BookingStatus == BookingStatus.CheckedIn ||
             b.BookingStatus == BookingStatus.Completed));

        var existingFolioBookingIds = (await _folioRepository.GetListAsync(f => f.HotelId == input.HotelId))
            .Select(f => f.BookingId)
            .ToHashSet();

        foreach (var b in recentBookings.Where(b => !existingFolioBookingIds.Contains(b.Id)).Take(50))
        {
            await _folioSyncService.EnsureAndSyncFolioForBookingAsync(b);
        }

        var folios = await _folioRepository.GetListAsync(f => f.HotelId == input.HotelId);
        if (folios.Count == 0)
        {
            return new PagedResultDto<FrontdeskFolioListItemDto>(0, new List<FrontdeskFolioListItemDto>());
        }

        var bookingIds = folios.Select(f => f.BookingId).Distinct().ToList();
        var bookings = (await _bookingRepository.GetListAsync(b => bookingIds.Contains(b.Id)))
            .ToDictionary(b => b.Id);

        var payments = await _paymentTransactionRepository.GetListAsync(p => bookingIds.Contains(p.BookingId));
        var paymentsByBooking = payments.GroupBy(p => p.BookingId).ToDictionary(g => g.Key, g => g.ToList());

        var roomNumbersByBooking = await ResolveRoomNumbersByBookingAsync(bookingIds);

        var rows = new List<FrontdeskFolioListItemDto>();
        foreach (var f in folios)
        {
            if (!bookings.TryGetValue(f.BookingId, out var b))
            {
                continue;
            }

            var bPayments = paymentsByBooking.TryGetValue(b.Id, out var pList) ? pList : new List<PaymentTransaction>();
            var summary = _paymentDomainService.CalculatePaymentSummary(f.GrandTotal, bPayments);
            var balanceDue = FolioDomainService.CalculateBalanceDue(f.GrandTotal, summary.TotalPaidAmount);
            var overpaid = FolioDomainService.CalculateOverpaidAmount(f.GrandTotal, summary.TotalPaidAmount);

            if (input.Status.HasValue && f.Status != input.Status.Value)
            {
                continue;
            }

            if (input.OnlyWithBalance && balanceDue <= 0m)
            {
                continue;
            }

            roomNumbersByBooking.TryGetValue(b.Id, out var roomNums);

            if (!string.IsNullOrWhiteSpace(input.Keyword))
            {
                var kw = input.Keyword.Trim();
                var matches = f.FolioNumber.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || b.BookingCode.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || b.GuestFullName.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(roomNums) && roomNums.Contains(kw, StringComparison.OrdinalIgnoreCase));
                if (!matches)
                {
                    continue;
                }
            }

            rows.Add(new FrontdeskFolioListItemDto
            {
                Id = f.Id,
                BookingId = b.Id,
                FolioNumber = f.FolioNumber,
                BookingCode = b.BookingCode,
                GuestFullName = b.GuestFullName,
                GuestPhone = b.GuestPhone,
                AssignedRoomNumbers = roomNums,
                CheckInDate = b.CheckInDate,
                CheckOutDate = b.CheckOutDate,
                BookingStatus = b.BookingStatus,
                Status = f.Status,
                GrandTotal = f.GrandTotal,
                PaidTotal = summary.TotalPaidAmount,
                BalanceDue = balanceDue,
                OverpaidAmount = overpaid,
                SettledAt = f.SettledAt,
                CreationTime = f.CreationTime
            });
        }

        var ordered = rows.OrderByDescending(x => x.CreationTime).ToList();
        var paged = ordered
            .Skip(Math.Max(0, input.SkipCount))
            .Take(Math.Clamp(input.MaxResultCount, 1, 100))
            .ToList();

        return new PagedResultDto<FrontdeskFolioListItemDto>(ordered.Count, paged);
    }

    public async Task<FrontdeskFolioDetailDto> GetAsync(Guid id, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var folio = await _folioRepository.GetAsync(id);
        if (folio.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        var booking = await _bookingRepository.GetAsync(folio.BookingId);
        var (syncedFolio, items, payments) = await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);
        return await BuildDetailDtoAsync(syncedFolio, booking, items, payments);
    }

    public async Task<FrontdeskFolioDetailDto> GetByBookingAsync(Guid bookingId, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var booking = await _bookingRepository.GetAsync(bookingId);
        if (booking.HotelId != hotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        var (syncedFolio, items, payments) = await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);
        return await BuildDetailDtoAsync(syncedFolio, booking, items, payments);
    }

    public async Task<List<HotelExtraServiceDto>> GetActiveServicesAsync(Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        var list = await _extraServiceRepository.GetListAsync(x => x.HotelId == hotelId && x.IsActive);
        return list
            .OrderBy(x => x.Category)
            .ThenBy(x => x.NameVi)
            .Select(ManagerExtraServiceAppService.MapToDto)
            .ToList();
    }

    [Authorize(BookingHotelPermissions.Folios.AddCharge)]
    public async Task<FrontdeskFolioDetailDto> AddServiceChargeAsync(Guid id, AddFolioServiceChargeDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var folio = await _folioRepository.GetAsync(id);
        if (folio.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(folio.BookingId);
        var booking = await _bookingRepository.GetAsync(folio.BookingId);
        var (syncedFolio, items, payments) = await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);

        var service = await _extraServiceRepository.GetAsync(input.ExtraServiceId);
        _folioDomainService.ValidateCanAddServiceCharge(syncedFolio, booking, service, input.Quantity);

        var amount = Math.Round(service.UnitPrice * input.Quantity, 0, MidpointRounding.AwayFromZero);
        var serviceDate = input.ServiceDate?.Date ?? Clock.Now.Date;

        var lineItem = new FolioLineItem(
            GuidGenerator.Create(),
            booking.TenantId,
            booking.HotelId,
            syncedFolio.Id,
            FolioLineItemType.ServiceCharge,
            $"{service.NameVi} ({service.UnitVi})",
            $"{service.NameEn} ({service.UnitEn})",
            input.Quantity,
            service.UnitPrice,
            amount,
            serviceDate,
            extraServiceId: service.Id,
            extraServiceCategory: service.Category,
            internalNotes: input.InternalNotes);

        await _lineItemRepository.InsertAsync(lineItem, autoSave: false);
        items.Add(lineItem);

        await _folioSyncService.SyncBookingFromFolioAsync(booking, syncedFolio, items, payments);
        await PublishHotelRealtimeAsync(
            booking.HotelId,
            BookingHotel.Realtime.RealtimeEventType.BookingPaymentUpdated,
            BookingHotel.Realtime.RealtimeModules.Bookings,
            booking.Id,
            "FolioServiceChargeAdded");
        return await BuildDetailDtoAsync(syncedFolio, booking, items, payments);
    }

    public async Task<FolioActionResultDto> VoidLineItemAsync(Guid id, Guid lineItemId, VoidFolioLineItemDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var folio = await _folioRepository.GetAsync(id);
        if (folio.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(folio.BookingId);
        var booking = await _bookingRepository.GetAsync(folio.BookingId);
        var (syncedFolio, items, payments) = await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);
        _folioDomainService.ValidateCanModifyFolio(syncedFolio);

        var lineItem = items.FirstOrDefault(x => x.Id == lineItemId)
            ?? throw new BusinessException("BookingHotel:FolioLineItemNotFound");

        if (lineItem.ItemType == FolioLineItemType.RoomCharge)
        {
            throw new BusinessException("BookingHotel:CannotVoidBaseRoomCharge");
        }

        if (lineItem.IsVoided)
        {
            throw new BusinessException("BookingHotel:FolioLineItemAlreadyVoided");
        }

        var canApproveDirectly = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException);
        if (canApproveDirectly)
        {
            lineItem.MarkVoided(input.Reason, CurrentUser.Id, Clock.Now.ToUniversalTime());
            await _lineItemRepository.UpdateAsync(lineItem, autoSave: false);
            await _folioSyncService.SyncBookingFromFolioAsync(booking, syncedFolio, items, payments);

            return new FolioActionResultDto
            {
                RequiresApproval = false,
                Folio = await BuildDetailDtoAsync(syncedFolio, booking, items, payments)
            };
        }

        var staffName = CurrentUser.Name ?? CurrentUser.UserName ?? "Receptionist";
        var ticket = new OperationalApprovalTicket(
            GuidGenerator.Create(),
            booking.HotelId,
            ApprovalTicketType.FolioLineItemVoid,
            CurrentUser.Id ?? Guid.Empty,
            staffName,
            input.Reason.Trim(),
            tenantId: booking.TenantId,
            bookingId: booking.Id,
            folioId: syncedFolio.Id,
            amount: lineItem.Amount)
        {
            FolioLineItemId = lineItem.Id
        };

        await _approvalTicketRepository.InsertAsync(ticket, autoSave: true);

        return new FolioActionResultDto
        {
            RequiresApproval = true,
            ApprovalTicketId = ticket.Id,
            Folio = await BuildDetailDtoAsync(syncedFolio, booking, items, payments)
        };
    }

    public async Task<FolioActionResultDto> RequestAdjustmentAsync(Guid id, RequestFolioAdjustmentDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var folio = await _folioRepository.GetAsync(id);
        if (folio.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(folio.BookingId);
        var booking = await _bookingRepository.GetAsync(folio.BookingId);
        var (syncedFolio, items, payments) = await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);
        _folioDomainService.ValidateCanModifyFolio(syncedFolio);

        var canApproveDirectly = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException);
        if (canApproveDirectly)
        {
            var adjAmount = -Math.Abs(Math.Round(input.Amount, 0, MidpointRounding.AwayFromZero));
            var adjItem = new FolioLineItem(
                GuidGenerator.Create(),
                booking.TenantId,
                booking.HotelId,
                syncedFolio.Id,
                FolioLineItemType.ManualAdjustment,
                $"Giảm trừ: {input.Reason.Trim()}",
                $"Adjustment: {input.Reason.Trim()}",
                1,
                adjAmount,
                adjAmount,
                Clock.Now.ToUniversalTime(),
                internalNotes: input.Reason.Trim());

            await _lineItemRepository.InsertAsync(adjItem, autoSave: false);
            items.Add(adjItem);
            await _folioSyncService.SyncBookingFromFolioAsync(booking, syncedFolio, items, payments);

            return new FolioActionResultDto
            {
                RequiresApproval = false,
                Folio = await BuildDetailDtoAsync(syncedFolio, booking, items, payments)
            };
        }

        var staffName = CurrentUser.Name ?? CurrentUser.UserName ?? "Receptionist";
        var ticket = new OperationalApprovalTicket(
            GuidGenerator.Create(),
            booking.HotelId,
            ApprovalTicketType.FolioAdjustment,
            CurrentUser.Id ?? Guid.Empty,
            staffName,
            input.Reason.Trim(),
            tenantId: booking.TenantId,
            bookingId: booking.Id,
            folioId: syncedFolio.Id,
            amount: Math.Round(input.Amount, 0, MidpointRounding.AwayFromZero));

        await _approvalTicketRepository.InsertAsync(ticket, autoSave: true);

        return new FolioActionResultDto
        {
            RequiresApproval = true,
            ApprovalTicketId = ticket.Id,
            Folio = await BuildDetailDtoAsync(syncedFolio, booking, items, payments)
        };
    }

    [Authorize(BookingHotelPermissions.Folios.Settle)]
    public async Task<FrontdeskFolioDetailDto> SettlePaymentAsync(Guid id, SettleFolioPaymentDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var folio = await _folioRepository.GetAsync(id);
        if (folio.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(folio.BookingId);
        var booking = await _bookingRepository.GetAsync(folio.BookingId);
        var (syncedFolio, items, payments) = await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);

        _paymentDomainService.ValidateCanMarkPaidManually(booking, input.Method, payments, input.Amount);
        var amountToRecord = _paymentDomainService.ResolveManualSettlementAmount(booking, payments, input.Amount);
        var nowUtc = Clock.Now;
        var txCode = _paymentDomainService.GenerateTransactionCode(nowUtc);
        var actorName = CurrentUser.Name ?? CurrentUser.UserName ?? "Frontdesk";

        var tx = new PaymentTransaction(
            GuidGenerator.Create(),
            booking.TenantId,
            booking.Id,
            booking.HotelId,
            txCode,
            PaymentChannel.FrontdeskManual,
            input.Method,
            amountToRecord,
            "VND",
            PaymentTransactionStatus.Pending);

        _paymentDomainService.ApplyFrontdeskManualPayment(
            booking,
            tx,
            nowUtc,
            input.ReferenceCode,
            input.Notes,
            CurrentUser.Id,
            actorName,
            payments);

        await _paymentTransactionRepository.InsertAsync(tx, autoSave: false);
        payments.Add(tx);

        await _folioSyncService.SyncBookingFromFolioAsync(booking, syncedFolio, items, payments);

        if (_notificationPublisher != null && (booking.GuestId.HasValue || !string.IsNullOrWhiteSpace(booking.GuestEmail)))
        {
            var hotel = await _hotelRepository.FindAsync(booking.HotelId);
            var updatedSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, payments);
            await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
            {
                CustomerUserId = booking.GuestId,
                RecipientEmail = booking.GuestEmail,
                EventType = CustomerNotificationEventType.FrontdeskPaymentSettled,
                BookingId = booking.Id,
                BookingCode = booking.BookingCode,
                HotelTenantId = booking.TenantId,
                HotelId = booking.HotelId,
                DeduplicationKey = CustomerNotificationDomainService.BuildFrontdeskPaidDedupKey(booking.Id, tx.Id),
                Parameters = new Dictionary<string, string>
                {
                    ["bookingCode"] = booking.BookingCode,
                    ["hotelName"] = hotel?.Name ?? "Booking Hotel",
                    ["amount"] = CustomerNotificationDomainService.FormatVnd(amountToRecord),
                    ["outstandingAmount"] = CustomerNotificationDomainService.FormatVnd(updatedSummary.OutstandingAmount)
                }
            });
        }

        return await BuildDetailDtoAsync(syncedFolio, booking, items, payments);
    }

    [Authorize(BookingHotelPermissions.Folios.Refund)]
    public async Task<FrontdeskFolioDetailDto> RecordRefundAsync(Guid id, RecordFolioRefundDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        var folio = await _folioRepository.GetAsync(id);
        if (folio.HotelId != input.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(folio.BookingId);
        var booking = await _bookingRepository.GetAsync(folio.BookingId);
        var (syncedFolio, items, payments) = await _folioSyncService.EnsureAndSyncFolioForBookingAsync(booking);

        var summary = _paymentDomainService.CalculatePaymentSummary(syncedFolio.GrandTotal, payments);
        var overpaid = FolioDomainService.CalculateOverpaidAmount(syncedFolio.GrandTotal, summary.TotalPaidAmount);
        if (overpaid <= 0m || input.Amount > overpaid)
        {
            throw new BusinessException("BookingHotel:RefundExceedsOverpaidAmount");
        }

        var nowUtc = Clock.Now;
        var txCode = _paymentDomainService.GenerateTransactionCode(nowUtc);
        var actorName = CurrentUser.Name ?? CurrentUser.UserName ?? "Frontdesk";

        var refundTx = new PaymentTransaction(
            GuidGenerator.Create(),
            booking.TenantId,
            booking.Id,
            booking.HotelId,
            txCode,
            PaymentChannel.FrontdeskManual,
            input.Method,
            Math.Round(input.Amount, 0, MidpointRounding.AwayFromZero),
            "VND",
            PaymentTransactionStatus.Refunded)
        {
            PaidAt = nowUtc,
            ReferenceCode = input.ReferenceCode?.Trim(),
            Notes = input.Reason.Trim(),
            ProcessedByUserId = CurrentUser.Id,
            ProcessedByUserName = actorName
        };

        await _paymentTransactionRepository.InsertAsync(refundTx, autoSave: false);
        payments.Add(refundTx);

        await _folioSyncService.SyncBookingFromFolioAsync(booking, syncedFolio, items, payments);

        if (_notificationPublisher != null && (booking.GuestId.HasValue || !string.IsNullOrWhiteSpace(booking.GuestEmail)))
        {
            var hotel = await _hotelRepository.FindAsync(booking.HotelId);
            await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
            {
                CustomerUserId = booking.GuestId,
                RecipientEmail = booking.GuestEmail,
                EventType = CustomerNotificationEventType.RefundCompleted,
                BookingId = booking.Id,
                BookingCode = booking.BookingCode,
                HotelTenantId = booking.TenantId,
                HotelId = booking.HotelId,
                DeduplicationKey = CustomerNotificationDomainService.BuildRefundDedupKey(
                    CustomerNotificationEventType.RefundCompleted, booking.Id, refundTx.Amount),
                Parameters = new Dictionary<string, string>
                {
                    ["bookingCode"] = booking.BookingCode,
                    ["hotelName"] = hotel?.Name ?? "Booking Hotel",
                    ["refundAmount"] = CustomerNotificationDomainService.FormatVnd(refundTx.Amount)
                }
            });
        }

        return await BuildDetailDtoAsync(syncedFolio, booking, items, payments);
    }

    private async Task<FrontdeskFolioDetailDto> BuildDetailDtoAsync(
        Folio folio,
        Booking booking,
        List<FolioLineItem> items,
        List<PaymentTransaction> payments)
    {
        var hotel = await _hotelRepository.FindAsync(booking.HotelId);
        var roomType = booking.RoomTypeId.HasValue ? await _roomTypeRepository.FindAsync(booking.RoomTypeId.Value) : null;
        var roomNumsMap = await ResolveRoomNumbersByBookingAsync(new[] { booking.Id });
        roomNumsMap.TryGetValue(booking.Id, out var roomNums);

        var summary = _paymentDomainService.CalculatePaymentSummary(folio.GrandTotal, payments);
        var balanceDue = FolioDomainService.CalculateBalanceDue(folio.GrandTotal, summary.TotalPaidAmount);
        var overpaid = FolioDomainService.CalculateOverpaidAmount(folio.GrandTotal, summary.TotalPaidAmount);

        var pendingTickets = await _approvalTicketRepository.GetListAsync(t =>
            t.FolioId == folio.Id && t.Status == ApprovalTicketStatus.Pending);

        return new FrontdeskFolioDetailDto
        {
            Id = folio.Id,
            BookingId = booking.Id,
            FolioNumber = folio.FolioNumber,
            BookingCode = booking.BookingCode,
            GuestFullName = booking.GuestFullName,
            GuestPhone = booking.GuestPhone,
            GuestEmail = booking.GuestEmail,
            AssignedRoomNumbers = roomNums,
            RoomTypeName = roomType?.Name ?? string.Empty,
            HotelName = hotel?.Name ?? "Booking Hotel",
            HotelAddress = hotel?.Address ?? string.Empty,
            HotelPhone = hotel?.Phone ?? string.Empty,
            HotelEmail = hotel?.Email ?? string.Empty,
            CheckInDate = booking.CheckInDate,
            CheckOutDate = booking.CheckOutDate,
            BookingStatus = booking.BookingStatus,
            Status = folio.Status,
            RoomChargesTotal = folio.RoomChargesTotal,
            ServiceChargesTotal = folio.ServiceChargesTotal,
            FeeChargesTotal = folio.FeeChargesTotal,
            AdjustmentTotal = folio.AdjustmentTotal,
            GrandTotal = folio.GrandTotal,
            PaidTotal = summary.TotalPaidAmount,
            BalanceDue = balanceDue,
            OverpaidAmount = overpaid,
            SettledAt = folio.SettledAt,
            CreationTime = folio.CreationTime,
            CanAddServiceCharge = folio.Status == FolioStatus.Open &&
                (booking.BookingStatus == BookingStatus.Confirmed || booking.BookingStatus == BookingStatus.CheckedIn),
            LineItems = items
                .OrderBy(i => i.CreationTime)
                .Select(i => new FolioLineItemDto
                {
                    Id = i.Id,
                    ItemType = i.ItemType,
                    ExtraServiceId = i.ExtraServiceId,
                    ExtraServiceCategory = i.ExtraServiceCategory,
                    DescriptionVi = i.DescriptionVi,
                    DescriptionEn = i.DescriptionEn,
                    Quantity = i.Quantity,
                    UnitPrice = i.UnitPrice,
                    Amount = i.Amount,
                    ServiceDate = i.ServiceDate,
                    InternalNotes = i.InternalNotes,
                    IsVoided = i.IsVoided,
                    VoidReason = i.VoidReason,
                    VoidedAt = i.VoidedAt,
                    ApprovalTicketId = i.ApprovalTicketId,
                    CreationTime = i.CreationTime
                })
                .ToList(),
            Payments = payments
                .OrderByDescending(p => p.CreationTime)
                .Select(p => new FolioPaymentItemDto
                {
                    Id = p.Id,
                    TransactionCode = p.TransactionCode,
                    Channel = p.Channel,
                    Method = p.Method,
                    Amount = p.Amount,
                    Status = p.Status,
                    PaidAt = p.PaidAt,
                    CreationTime = p.CreationTime,
                    ReferenceCode = p.ReferenceCode,
                    Notes = p.Notes
                })
                .ToList(),
            PendingApprovals = pendingTickets
                .OrderByDescending(t => t.CreationTime)
                .Select(t => new FolioPendingApprovalDto
                {
                    Id = t.Id,
                    TicketType = (int)t.TicketType,
                    FolioLineItemId = t.FolioLineItemId,
                    Amount = t.Amount,
                    Reason = t.Reason,
                    RequestedByStaffName = t.RequestedByStaffName,
                    CreationTime = t.CreationTime
                })
                .ToList()
        };
    }

    private async Task<Dictionary<Guid, string>> ResolveRoomNumbersByBookingAsync(IEnumerable<Guid> bookingIds)
    {
        var ids = bookingIds.Distinct().ToList();
        var result = new Dictionary<Guid, string>();
        if (ids.Count == 0) return result;

        var assignments = await _roomAssignmentRepository.GetListAsync(a => ids.Contains(a.BookingId) && a.IsActive);
        var roomIds = assignments.Select(a => a.RoomId).Distinct().ToList();
        if (roomIds.Count == 0) return result;

        var roomDict = (await _roomRepository.GetListAsync(r => roomIds.Contains(r.Id)))
            .ToDictionary(r => r.Id, r => r.RoomNumber);

        foreach (var grp in assignments.GroupBy(a => a.BookingId))
        {
            var nums = grp
                .Select(a => roomDict.TryGetValue(a.RoomId, out var num) ? num : null)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct()
                .OrderBy(n => n);
            result[grp.Key] = string.Join(", ", nums);
        }

        return result;
    }
}
