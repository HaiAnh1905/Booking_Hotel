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
        if (preBooking.BookingStatus == BookingStatus.NoShow)
        {
            throw new BusinessException("BookingHotel:CannotCheckInNoShowBooking");
        }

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

        using var _ = await _lockProvider.AcquireRoomTypePhysicalRoomsAndBookingLockAsync(
            input.HotelId,
            lockRoomTypeId,
            requestedRoomIds,
            id);

        try
        {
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
        }
        catch (Volo.Abp.Data.AbpDbConcurrencyException)
        {
            throw new BusinessException("BookingHotel:PhysicalRoomConcurrencyConflict");
        }

        var refreshedBooking = await GetVerifiedBookingAsync(id, input.HotelId);
        var checkInDetail = await BuildDetailDtoAsync(refreshedBooking);

        var checkInEventType = refreshedBooking.IsEarlyCheckIn
            ? CustomerNotificationEventType.CheckedInEarly
            : CustomerNotificationEventType.CheckedInStandard;
        await NotifyCustomerAsync(
            refreshedBooking,
            checkInEventType,
            CustomerNotificationDomainService.BuildStayLifecycleDedupKey(checkInEventType, refreshedBooking.Id),
            new Dictionary<string, string>
            {
                ["roomNumbers"] = string.IsNullOrWhiteSpace(checkInDetail.AssignedRoomNumber) ? "-" : checkInDetail.AssignedRoomNumber,
                ["checkOutDate"] = refreshedBooking.CheckOutDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture),
                ["amount"] = CustomerNotificationDomainService.FormatVnd(refreshedBooking.EarlyCheckInFee),
                ["outstandingAmount"] = CustomerNotificationDomainService.FormatVnd(checkInDetail.OutstandingAmount)
            });

        return checkInDetail;
    }
}