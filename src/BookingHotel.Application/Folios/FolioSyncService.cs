using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Approvals;
using BookingHotel.Bookings;
using BookingHotel.Payments;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;

namespace BookingHotel.Folios;

/// <summary>
/// Ensures a 1-to-1 Folio exists for any Booking (lazy backfill for pre-RM-024 bookings)
/// and keeps automatic ledger entries (RoomCharge, StayExtension, AddedRoom, Early/Late/Penalty)
/// plus Booking.TotalAmount & PaymentStatus 100% consistent.
/// </summary>
public class FolioSyncService : ITransientDependency
{
    private readonly IRepository<Folio, Guid> _folioRepository;
    private readonly IRepository<FolioLineItem, Guid> _lineItemRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<BookingStayExtension, Guid> _stayExtensionRepository;
    private readonly IRepository<BookingRoomAddition, Guid> _roomAdditionRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly FolioDomainService _folioDomainService;
    private readonly BookingPaymentDomainService _paymentDomainService;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;

    public FolioSyncService(
        IRepository<Folio, Guid> folioRepository,
        IRepository<FolioLineItem, Guid> lineItemRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<BookingStayExtension, Guid> stayExtensionRepository,
        IRepository<BookingRoomAddition, Guid> roomAdditionRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        FolioDomainService folioDomainService,
        BookingPaymentDomainService paymentDomainService,
        IGuidGenerator guidGenerator,
        IClock clock)
    {
        _folioRepository = folioRepository;
        _lineItemRepository = lineItemRepository;
        _bookingRepository = bookingRepository;
        _stayExtensionRepository = stayExtensionRepository;
        _roomAdditionRepository = roomAdditionRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _folioDomainService = folioDomainService;
        _paymentDomainService = paymentDomainService;
        _guidGenerator = guidGenerator;
        _clock = clock;
    }

    public async Task<(Folio Folio, List<FolioLineItem> Items, List<PaymentTransaction> Payments)>
        EnsureAndSyncFolioForBookingAsync(Booking booking)
    {
        var nowUtc = _clock.Now.ToUniversalTime();
        var folio = await _folioRepository.FirstOrDefaultAsync(x => x.BookingId == booking.Id);
        var isNew = false;

        if (folio == null)
        {
            var folioId = _guidGenerator.Create();
            folio = new Folio(
                folioId,
                booking.TenantId,
                booking.HotelId,
                booking.Id,
                FolioDomainService.GenerateFolioNumber(nowUtc, folioId));
            await _folioRepository.InsertAsync(folio, autoSave: true);
            isNew = true;
        }

        var items = await _lineItemRepository.GetListAsync(x => x.FolioId == folio.Id);
        var extensions = await _stayExtensionRepository.GetListAsync(x => x.BookingId == booking.Id);
        var additions = await _roomAdditionRepository.GetListAsync(x =>
            x.ParentBookingId == booking.Id && x.Mode == BookingRoomAdditionMode.SameBookingMerge);
        var payments = await _paymentTransactionRepository.GetListAsync(x => x.BookingId == booking.Id);

        var itemsChanged = false;

        // 1. Auto-post StayExtensions (RM-017)
        foreach (var ext in extensions)
        {
            if (items.Any(i => i.ItemType == FolioLineItemType.StayExtension && i.SourceReferenceId == ext.Id))
            {
                continue;
            }

            var item = new FolioLineItem(
                _guidGenerator.Create(),
                booking.TenantId,
                booking.HotelId,
                folio.Id,
                FolioLineItemType.StayExtension,
                $"Gia hạn lưu trú (+{ext.AddedNights} đêm đến {ext.NewCheckOutDate:dd/MM/yyyy})",
                $"Stay Extension (+{ext.AddedNights} night(s) to {ext.NewCheckOutDate:MM/dd/yyyy})",
                ext.AddedNights,
                ext.AddedNights > 0 ? Math.Round(ext.AdditionalAmount / ext.AddedNights, 0) : ext.AdditionalAmount,
                ext.AdditionalAmount,
                ext.CreationTime,
                sourceReferenceId: ext.Id);
            await _lineItemRepository.InsertAsync(item, autoSave: false);
            items.Add(item);
            itemsChanged = true;
        }

        // 2. Auto-post SameBookingMerge Room Additions (RM-021)
        foreach (var add in additions)
        {
            if (items.Any(i => i.ItemType == FolioLineItemType.AddedRoom && i.SourceReferenceId == add.Id))
            {
                continue;
            }

            var item = new FolioLineItem(
                _guidGenerator.Create(),
                booking.TenantId,
                booking.HotelId,
                folio.Id,
                FolioLineItemType.AddedRoom,
                $"Đặt thêm phòng (+{add.AddedRoomsCount} phòng)",
                $"Additional Room (+{add.AddedRoomsCount} room(s))",
                add.AddedRoomsCount,
                add.AddedRoomsCount > 0 ? Math.Round(add.AdditionalAmount / add.AddedRoomsCount, 0) : add.AdditionalAmount,
                add.AdditionalAmount,
                add.CreationTime,
                sourceReferenceId: add.Id);
            await _lineItemRepository.InsertAsync(item, autoSave: false);
            items.Add(item);
            itemsChanged = true;
        }

        // 3. Auto-post EarlyCheckInFee (RM-019)
        if (booking.IsEarlyCheckIn && booking.EarlyCheckInFee > 0m)
        {
            var existingEarly = items.FirstOrDefault(i => i.ItemType == FolioLineItemType.EarlyCheckInFee && !i.IsVoided);
            if (existingEarly == null)
            {
                var item = new FolioLineItem(
                    _guidGenerator.Create(),
                    booking.TenantId,
                    booking.HotelId,
                    folio.Id,
                    FolioLineItemType.EarlyCheckInFee,
                    "Phụ thu nhận phòng sớm",
                    "Early Check-in Surcharge",
                    1,
                    booking.EarlyCheckInFee,
                    booking.EarlyCheckInFee,
                    booking.ActualCheckInTime ?? booking.CheckInDate,
                    sourceReferenceId: booking.Id);
                await _lineItemRepository.InsertAsync(item, autoSave: false);
                items.Add(item);
                itemsChanged = true;
            }
        }

        // 4. Auto-post LateCheckOutFee (RM-020)
        var existingLate = items.FirstOrDefault(i => i.ItemType == FolioLineItemType.LateCheckOutFee && !i.IsVoided);
        if (booking.IsLateCheckOut && booking.LateCheckOutFee > 0m)
        {
            if (existingLate == null)
            {
                var item = new FolioLineItem(
                    _guidGenerator.Create(),
                    booking.TenantId,
                    booking.HotelId,
                    folio.Id,
                    FolioLineItemType.LateCheckOutFee,
                    "Phụ thu trả phòng muộn",
                    "Late Check-out Surcharge",
                    1,
                    booking.LateCheckOutFee,
                    booking.LateCheckOutFee,
                    booking.CheckOutDate,
                    sourceReferenceId: booking.Id);
                await _lineItemRepository.InsertAsync(item, autoSave: false);
                items.Add(item);
                itemsChanged = true;
            }
            else if (existingLate.Amount != booking.LateCheckOutFee)
            {
                existingLate.UpdateAmountForAutoSync(booking.LateCheckOutFee, booking.LateCheckOutFee);
                await _lineItemRepository.UpdateAsync(existingLate, autoSave: false);
                itemsChanged = true;
            }
        }
        else if (existingLate != null && !booking.IsLateCheckOut)
        {
            existingLate.MarkVoided("Late check-out cancelled", null, nowUtc);
            await _lineItemRepository.UpdateAsync(existingLate, autoSave: false);
            itemsChanged = true;
        }

        // 5. Auto-post EarlyCheckOutPenalty (RM-020)
        if (booking.IsEarlyCheckOut && booking.EarlyCheckOutPenaltyAmount > 0m)
        {
            var existingPenalty = items.FirstOrDefault(i => i.ItemType == FolioLineItemType.EarlyCheckOutPenalty && !i.IsVoided);
            if (existingPenalty == null)
            {
                var item = new FolioLineItem(
                    _guidGenerator.Create(),
                    booking.TenantId,
                    booking.HotelId,
                    folio.Id,
                    FolioLineItemType.EarlyCheckOutPenalty,
                    "Phí trả phòng sớm",
                    "Early Check-out Charge",
                    1,
                    booking.EarlyCheckOutPenaltyAmount,
                    booking.EarlyCheckOutPenaltyAmount,
                    booking.ActualCheckOutTime ?? booking.CheckOutDate,
                    sourceReferenceId: booking.Id);
                await _lineItemRepository.InsertAsync(item, autoSave: false);
                items.Add(item);
                itemsChanged = true;
            }
        }

        // 6. Auto-post base RoomCharge if missing (derived so initial GrandTotal == Booking.TotalAmount)
        var existingRoomCharge = items.FirstOrDefault(i => i.ItemType == FolioLineItemType.RoomCharge && !i.IsVoided);
        if (existingRoomCharge == null)
        {
            var otherActiveCharges = items
                .Where(i => !i.IsVoided && i.ItemType != FolioLineItemType.RoomCharge)
                .Sum(i => i.Amount);
            var baseRoomAmount = Math.Max(0m, booking.TotalAmount - otherActiveCharges);
            var nights = Math.Max(1, (booking.CheckOutDate.Date - booking.CheckInDate.Date).Days);

            var roomItem = new FolioLineItem(
                _guidGenerator.Create(),
                booking.TenantId,
                booking.HotelId,
                folio.Id,
                FolioLineItemType.RoomCharge,
                $"Tiền phòng ({booking.RoomsCount} phòng · {nights} đêm)",
                $"Room Charge ({booking.RoomsCount} room(s) · {nights} night(s))",
                1,
                baseRoomAmount,
                baseRoomAmount,
                booking.CheckInDate,
                sourceReferenceId: booking.Id);
            await _lineItemRepository.InsertAsync(roomItem, autoSave: false);
            items.Add(roomItem);
            itemsChanged = true;
        }

        // 7. Recalculate totals & FolioStatus
        _folioDomainService.RecalculateTotals(folio, items);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(folio.GrandTotal, payments);
        var balanceDue = FolioDomainService.CalculateBalanceDue(folio.GrandTotal, paymentSummary.TotalPaidAmount);
        var settledAt = folio.SettledAt;
        folio.Status = _folioDomainService.ResolveFolioStatus(booking.BookingStatus, balanceDue, nowUtc, ref settledAt);
        folio.SettledAt = settledAt;

        if (isNew || itemsChanged)
        {
            await _folioRepository.UpdateAsync(folio, autoSave: true);
        }

        return (folio, items, payments);
    }

    public async Task SyncBookingFromFolioAsync(Booking booking, Folio folio, List<FolioLineItem> items, List<PaymentTransaction> payments)
    {
        var nowUtc = _clock.Now.ToUniversalTime();
        _folioDomainService.RecalculateTotals(folio, items);

        booking.TotalAmount = folio.GrandTotal;
        var summary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, payments);
        booking.PaymentStatus = summary.DerivedPaymentStatus;

        var balanceDue = FolioDomainService.CalculateBalanceDue(folio.GrandTotal, summary.TotalPaidAmount);
        var settledAt = folio.SettledAt;
        folio.Status = _folioDomainService.ResolveFolioStatus(booking.BookingStatus, balanceDue, nowUtc, ref settledAt);
        folio.SettledAt = settledAt;

        await _folioRepository.UpdateAsync(folio, autoSave: false);
        await _bookingRepository.UpdateAsync(booking, autoSave: true);
    }

    /// <summary>
    /// Automatically executes FolioLineItemVoid or FolioAdjustment when Hotel Manager approves an OperationalApprovalTicket.
    /// </summary>
    public async Task ApplyApprovedFolioTicketAsync(OperationalApprovalTicket ticket, Guid? approverUserId)
    {
        if (!ticket.FolioId.HasValue)
        {
            return;
        }

        var folio = await _folioRepository.FindAsync(ticket.FolioId.Value);
        if (folio == null)
        {
            return;
        }

        var booking = await _bookingRepository.FindAsync(folio.BookingId);
        if (booking == null)
        {
            return;
        }

        var items = await _lineItemRepository.GetListAsync(x => x.FolioId == folio.Id);
        var payments = await _paymentTransactionRepository.GetListAsync(x => x.BookingId == booking.Id);
        var nowUtc = _clock.Now.ToUniversalTime();

        if (ticket.TicketType == ApprovalTicketType.FolioLineItemVoid && ticket.FolioLineItemId.HasValue)
        {
            var target = items.FirstOrDefault(x => x.Id == ticket.FolioLineItemId.Value);
            if (target != null && !target.IsVoided)
            {
                target.MarkVoided(ticket.Reason, approverUserId, nowUtc, ticket.Id);
                await _lineItemRepository.UpdateAsync(target, autoSave: false);
                await SyncBookingFromFolioAsync(booking, folio, items, payments);
            }
        }
        else if (ticket.TicketType == ApprovalTicketType.FolioAdjustment && ticket.Amount.HasValue && ticket.Amount.Value > 0m)
        {
            var alreadyApplied = items.Any(x => x.ItemType == FolioLineItemType.ManualAdjustment && x.ApprovalTicketId == ticket.Id);
            if (!alreadyApplied)
            {
                var adjAmount = -Math.Abs(ticket.Amount.Value);
                var adjItem = new FolioLineItem(
                    _guidGenerator.Create(),
                    folio.TenantId,
                    folio.HotelId,
                    folio.Id,
                    FolioLineItemType.ManualAdjustment,
                    $"Giảm trừ đã duyệt: {ticket.Reason}",
                    $"Approved Adjustment: {ticket.Reason}",
                    1,
                    adjAmount,
                    adjAmount,
                    nowUtc,
                    approvalTicketId: ticket.Id);
                await _lineItemRepository.InsertAsync(adjItem, autoSave: false);
                items.Add(adjItem);
                await SyncBookingFromFolioAsync(booking, folio, items, payments);
            }
        }
    }
}
