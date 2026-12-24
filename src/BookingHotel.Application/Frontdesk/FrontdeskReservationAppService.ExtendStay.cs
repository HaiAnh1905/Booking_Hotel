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
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace BookingHotel.Frontdesk;


public partial class FrontdeskReservationAppService
{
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

        // Pre-resolve RoomTypeId & assigned physical rooms to acquire deterministic RoomType -> PhysicalRooms -> Booking lock
        var preBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        var lockRoomTypeId = await ResolveBookingRoomTypeIdAsync(preBooking);
        if (!lockRoomTypeId.HasValue)
        {
            throw new BusinessException("BookingHotel:ExtendStayNoActiveRoomAssignment");
        }

        var preAssignedRoomIds = (await _roomAssignmentRepository.GetListAsync(a => a.BookingId == id && a.IsActive))
            .Select(a => a.RoomId)
            .Distinct()
            .ToList();

        using var _ = await _lockProvider.AcquireRoomTypePhysicalRoomsAndBookingLockAsync(
            input.HotelId,
            lockRoomTypeId.Value,
            preAssignedRoomIds,
            id);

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

            // RM-017 / RM-020: Nếu đơn đã duyệt Trả phòng muộn cho ngày trả cũ, tự động hoàn tác phụ thu trả muộn
            // để tránh tính trùng cả phí Late Check-out lẫn tiền đêm gia hạn mới.
            if (booking.IsLateCheckOut)
            {
                var reversedLateCheckOutFee = booking.LateCheckOutFee;
                if (reversedLateCheckOutFee > 0m)
                {
                    newTotalAmount = Math.Max(0m, newTotalAmount - reversedLateCheckOutFee);
                }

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
            }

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
        var extendedDetail = await BuildDetailDtoAsync(refreshedBooking);

        await NotifyCustomerAsync(
            refreshedBooking,
            CustomerNotificationEventType.StayExtended,
            CustomerNotificationDomainService.BuildStayExtendedDedupKey(refreshedBooking.Id, GuidGenerator.Create()),
            new Dictionary<string, string>
            {
                ["nightsCount"] = extendedDetail.StayExtensions.FirstOrDefault()?.AddedNights.ToString() ?? "1",
                ["newCheckOutDate"] = refreshedBooking.CheckOutDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture),
                ["amount"] = CustomerNotificationDomainService.FormatVnd(extendedDetail.StayExtensions.FirstOrDefault()?.AdditionalAmount ?? 0m),
                ["outstandingAmount"] = CustomerNotificationDomainService.FormatVnd(extendedDetail.OutstandingAmount)
            });

        return extendedDetail;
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

        // RM-042: Trừ các phiên giữ phòng tạm thời (Soft Hold) đang hoạt động cho các đêm gia hạn mới
        if (!evaluation.HasConflicts && _roomInventoryHoldRepository != null)
        {
            var utcNow = DateTime.UtcNow;
            var activeHolds = await _roomInventoryHoldRepository.GetListAsync(h =>
                h.HotelId == booking.HotelId &&
                h.RoomTypeId == roomType.Id &&
                h.Status == RoomInventoryHoldStatus.Active &&
                h.ExpiresAtUtc > utcNow &&
                h.CheckInDate < targetCheckOut &&
                h.CheckOutDate > currentCheckOut);

            if (activeHolds.Count > 0)
            {
                var activePhysicalCount = roomsForRoomType.Count(r =>
                    r.IsActive &&
                    r.OperationalStatus == RoomOperationalStatus.Active);

                for (var day = currentCheckOut.Date; day < targetCheckOut.Date; day = day.AddDays(1))
                {
                    var heldCount = activeHolds
                        .Where(h => h.CheckInDate.Date <= day && h.CheckOutDate.Date > day)
                        .Sum(h => Math.Max(1, h.RoomsCount));
                    if (heldCount <= 0)
                    {
                        continue;
                    }

                    var closedCount = closures
                        .Where(c => c.StartDate.Date <= day && (!c.EndDate.HasValue || c.EndDate.Value.Date >= day))
                        .Select(c => c.RoomId)
                        .Distinct()
                        .Count();
                    var bookedCount = inventoryBookings
                        .Where(b =>
                            b.Id != booking.Id &&
                            b.RoomTypeId == roomType.Id &&
                            b.CheckInDate.Date <= day &&
                            b.CheckOutDate.Date > day)
                        .Sum(b => Math.Max(1, b.RoomsCount));

                    var requiredRooms = Math.Max(1, bookingActiveAssignments.Count);
                    var remainingForExtension = activePhysicalCount - closedCount - bookedCount - heldCount;
                    if (remainingForExtension < requiredRooms)
                    {
                        evaluation.InventoryShortageDays.Add(new ExtendStayInventoryShortageDay
                        {
                            Date = day,
                            AvailableRooms = Math.Max(0, remainingForExtension),
                            RequiredRooms = requiredRooms
                        });
                    }
                }
            }
        }

        return new ExtensionEvaluationContext
        {
            Hotel = hotel,
            RoomType = roomType,
            BookingActiveAssignments = bookingActiveAssignments,
            Evaluation = evaluation
        };
    }
}