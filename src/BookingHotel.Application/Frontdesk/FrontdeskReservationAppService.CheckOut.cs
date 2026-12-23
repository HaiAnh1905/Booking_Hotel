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

    [Authorize(BookingHotelPermissions.Bookings.CheckOut)]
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

        await NotifyCustomerAsync(
            booking,
            CustomerNotificationEventType.CheckedOutCompleted,
            CustomerNotificationDomainService.BuildStayLifecycleDedupKey(CustomerNotificationEventType.CheckedOutCompleted, booking.Id),
            new Dictionary<string, string>());

        if (booking.IsEarlyCheckOut &&
            booking.EarlyCheckOutRefundStatus == BookingRefundStatus.PendingRefund &&
            booking.EarlyCheckOutRefundDueAmount > 0m)
        {
            await NotifyCustomerAsync(
                booking,
                CustomerNotificationEventType.RefundPendingRecorded,
                CustomerNotificationDomainService.BuildRefundDedupKey(CustomerNotificationEventType.RefundPendingRecorded, booking.Id, booking.EarlyCheckOutRefundDueAmount),
                new Dictionary<string, string>
                {
                    ["refundAmount"] = CustomerNotificationDomainService.FormatVnd(booking.EarlyCheckOutRefundDueAmount)
                });
        }

        return await BuildDetailDtoAsync(booking);
    }

    [Authorize(BookingHotelPermissions.Bookings.CheckOut)]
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

        // A8 (Spec 020 FR-005 & 017 US4 AC-001): Ghi nhận giao dịch hoàn vào sổ PaymentTransaction
        var refundTx = new PaymentTransaction(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            bookingId: booking.Id,
            hotelId: booking.HotelId,
            transactionCode: $"RFD-{nowUtc:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            channel: PaymentChannel.FrontdeskManual,
            method: ParseRefundPaymentMethod(input.RefundMethod),
            amount: booking.EarlyCheckOutRefundDueAmount,
            currency: "VND",
            status: PaymentTransactionStatus.Refunded)
        {
            PaidAt = nowUtc,
            ProcessedByUserId = actorId,
            ProcessedByUserName = actorName,
            Notes = string.IsNullOrWhiteSpace(booking.EarlyCheckOutRefundNotes)
                ? $"Early check-out refund ({booking.EarlyCheckOutRefundMethod})"
                : booking.EarlyCheckOutRefundNotes
        };
        await _paymentTransactionRepository.InsertAsync(refundTx, autoSave: false);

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

        await NotifyCustomerAsync(
            booking,
            CustomerNotificationEventType.RefundCompleted,
            CustomerNotificationDomainService.BuildRefundDedupKey(CustomerNotificationEventType.RefundCompleted, booking.Id, booking.EarlyCheckOutRefundDueAmount),
            new Dictionary<string, string>
            {
                ["refundAmount"] = CustomerNotificationDomainService.FormatVnd(booking.EarlyCheckOutRefundDueAmount)
            });

        return await BuildDetailDtoAsync(booking);
    }

    [Authorize(BookingHotelPermissions.Bookings.Cancel)]
    public async Task<FrontdeskReservationDetailDto> ConfirmCancellationRefundAsync(
        Guid id,
        Guid hotelId,
        ConfirmEarlyCheckOutRefundInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, hotelId);

        if ((booking.BookingStatus != BookingStatus.Cancelled && booking.BookingStatus != BookingStatus.NoShow) ||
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

        // A8 (Spec 020 FR-005 & 017 US4 AC-001): Ghi nhận giao dịch hoàn vào sổ PaymentTransaction
        var cancelRefundTx = new PaymentTransaction(
            id: GuidGenerator.Create(),
            tenantId: booking.TenantId,
            bookingId: booking.Id,
            hotelId: booking.HotelId,
            transactionCode: $"RFD-{nowUtc:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            channel: PaymentChannel.FrontdeskManual,
            method: ParseRefundPaymentMethod(input.RefundMethod),
            amount: booking.CancellationRefundDueAmount,
            currency: "VND",
            status: PaymentTransactionStatus.Refunded)
        {
            PaidAt = nowUtc,
            ProcessedByUserId = actorId,
            ProcessedByUserName = actorName,
            Notes = string.IsNullOrWhiteSpace(booking.CancellationRefundNotes)
                ? $"{booking.BookingStatus} refund ({booking.CancellationRefundMethod})"
                : booking.CancellationRefundNotes
        };
        await _paymentTransactionRepository.InsertAsync(cancelRefundTx, autoSave: false);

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

        await NotifyCustomerAsync(
            booking,
            CustomerNotificationEventType.RefundCompleted,
            CustomerNotificationDomainService.BuildRefundDedupKey(CustomerNotificationEventType.RefundCompleted, booking.Id, booking.CancellationRefundDueAmount),
            new Dictionary<string, string>
            {
                ["refundAmount"] = CustomerNotificationDomainService.FormatVnd(booking.CancellationRefundDueAmount)
            });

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

    [Authorize(BookingHotelPermissions.Bookings.CheckOut)]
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
        var lateDetail = await BuildDetailDtoAsync(booking);
        var lateTimeStr = booking.ApprovedLateCheckOutTime.HasValue
            ? CheckOutPolicyDomainService.FormatHm(booking.ApprovedLateCheckOutTime.Value)
            : "-";

        await NotifyCustomerAsync(
            booking,
            CustomerNotificationEventType.LateCheckOutApproved,
            CustomerNotificationDomainService.BuildLateCheckOutDedupKey(CustomerNotificationEventType.LateCheckOutApproved, booking.Id, lateTimeStr),
            new Dictionary<string, string>
            {
                ["effectiveCheckOutTime"] = $"{lateTimeStr} {booking.CheckOutDate:dd/MM/yyyy}",
                ["amount"] = CustomerNotificationDomainService.FormatVnd(booking.LateCheckOutFee),
                ["outstandingAmount"] = CustomerNotificationDomainService.FormatVnd(lateDetail.OutstandingAmount)
            });

        return lateDetail;
    }

    [Authorize(BookingHotelPermissions.Bookings.CheckOut)]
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

        await NotifyCustomerAsync(
            booking,
            CustomerNotificationEventType.LateCheckOutCancelled,
            CustomerNotificationDomainService.BuildLateCheckOutDedupKey(CustomerNotificationEventType.LateCheckOutCancelled, booking.Id, nowUtc.ToString("yyyyMMddHHmmss")),
            new Dictionary<string, string>
            {
                ["effectiveCheckOutTime"] = $"{CheckOutPolicyDomainService.FormatHm(policy.StandardCheckOutTime)} {booking.CheckOutDate:dd/MM/yyyy}"
            });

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

    private static PaymentMethod ParseRefundPaymentMethod(string? refundMethod)
    {
        if (string.IsNullOrWhiteSpace(refundMethod))
        {
            return PaymentMethod.Cash;
        }

        if (Enum.TryParse<PaymentMethod>(refundMethod.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        var normalized = refundMethod.Trim().ToLowerInvariant();
        if (normalized.Contains("bank") || normalized.Contains("transfer") || normalized.Contains("chuyển khoản"))
        {
            return PaymentMethod.BankTransfer;
        }
        if (normalized.Contains("card") || normalized.Contains("thẻ") || normalized.Contains("pos"))
        {
            return PaymentMethod.CardPos;
        }

        return PaymentMethod.Cash;
    }
}