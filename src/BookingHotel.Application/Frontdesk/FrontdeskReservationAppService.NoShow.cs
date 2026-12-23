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
    [Authorize(BookingHotelPermissions.Bookings.MarkNoShow)]
    public async Task<FrontdeskNoShowPreviewDto> PreviewNoShowAsync(Guid id, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        if (_noShowProcessingService == null)
        {
            throw new BusinessException("BookingHotel:ServiceUnavailable");
        }

        return await _noShowProcessingService.PreviewNoShowAsync(id, hotelId);
    }

    [Authorize(BookingHotelPermissions.Bookings.MarkNoShow)]
    public async Task<FrontdeskReservationDetailDto> MarkNoShowAsync(Guid id, MarkFrontdeskNoShowDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        if (_noShowProcessingService != null)
        {
            var actorId = CurrentUser.Id ?? Guid.Empty;
            var actorName = CurrentUser.UserName ?? CurrentUser.Name ?? "Receptionist";

            await _noShowProcessingService.ExecuteNoShowAsync(
                id,
                input.HotelId,
                input.Reason ?? string.Empty,
                isAutoNoShow: false,
                actorUserId: actorId,
                actorUserName: actorName,
                enforceStandardCheckInTimeGuard: true);

            var updated = await GetVerifiedBookingAsync(id, input.HotelId);
            return await BuildDetailDtoAsync(updated);
        }

        using var bookingLock = await _lockProvider.AcquireBookingLockAsync(id);
        var booking = await GetVerifiedBookingAsync(id, input.HotelId);

        if (booking.BookingStatus != BookingStatus.Confirmed)
        {
            throw new BusinessException("BookingHotel:CanOnlyMarkNoShowForConfirmedBooking");
        }

        if (Clock.Now.Date < booking.CheckInDate.Date)
        {
            throw new BusinessException("BookingHotel:CannotMarkNoShowBeforeCheckInDate");
        }

        var allPayments = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allPayments);

        var reason = string.IsNullOrWhiteSpace(input.Reason) ? "No-Show" : input.Reason.Trim();
        booking.BookingStatus = BookingStatus.NoShow;
        booking.RoomAssignmentStatus = RoomAssignmentStatus.Unassigned;
        booking.CancellationReason = reason;
        booking.PenaltyAmount = paymentSummary.TotalPaidAmount;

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
            _paymentDomainService.CancelPendingTransactionsForBooking(pendingPayments, reason);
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
            CustomerNotificationEventType.BookingMarkedNoShow,
            CustomerNotificationDomainService.BuildBookingStatusDedupKey(CustomerNotificationEventType.BookingMarkedNoShow, booking.Id),
            new Dictionary<string, string>());

        return await BuildDetailDtoAsync(booking);
    }

    public async Task<FrontdeskReservationDetailDto> SetLateArrivalHoldAsync(Guid id, SetLateArrivalHoldInput input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        if (_noShowProcessingService == null)
        {
            throw new BusinessException("BookingHotel:ServiceUnavailable");
        }

        var actorId = CurrentUser.Id ?? Guid.Empty;
        var actorName = CurrentUser.UserName ?? CurrentUser.Name ?? "Receptionist";
        await _noShowProcessingService.SetLateArrivalHoldAsync(id, input.HotelId, input, actorId, actorName);

        var updated = await GetVerifiedBookingAsync(id, input.HotelId);
        return await BuildDetailDtoAsync(updated);
    }

    public async Task<ReinstateNoShowPreviewDto> PreviewReinstateNoShowAsync(Guid id, Guid hotelId)
    {
        await CheckFrontdeskHotelAccessAsync(hotelId);
        if (_noShowProcessingService == null)
        {
            throw new BusinessException("BookingHotel:ServiceUnavailable");
        }

        var canDirectly = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException);
        return await _noShowProcessingService.PreviewReinstateNoShowAsync(id, hotelId, canDirectly);
    }

    public async Task<ReinstateNoShowResultDto> ReinstateNoShowAsync(Guid id, ReinstateNoShowInput input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);
        if (_noShowProcessingService == null)
        {
            throw new BusinessException("BookingHotel:ServiceUnavailable");
        }

        var canDirectly = await AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException);
        var actorId = CurrentUser.Id ?? Guid.Empty;
        var actorName = CurrentUser.UserName ?? CurrentUser.Name ?? "Receptionist";

        return await _noShowProcessingService.RequestOrExecuteReinstateAsync(
            id,
            input.HotelId,
            input.Reason,
            canDirectly,
            actorId,
            actorName);
    }
}