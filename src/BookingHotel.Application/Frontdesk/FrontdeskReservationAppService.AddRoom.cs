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
        using var _ = await _lockProvider.AcquireRoomTypePhysicalRoomsAndBookingLockAsync(
            input.HotelId,
            input.RoomTypeId,
            input.SelectedRoomIds ?? Enumerable.Empty<Guid>(),
            preBooking.Id);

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
        Booking? refreshedLinked = null;
        if (createdLinkedBookingId.HasValue)
        {
            refreshedLinked = await GetVerifiedBookingAsync(createdLinkedBookingId.Value, input.HotelId);
            linkedDetail = await BuildDetailDtoAsync(refreshedLinked);
        }

        if (appliedMode == BookingRoomAdditionMode.SameBookingMerge)
        {
            await NotifyCustomerAsync(
                refreshedParent,
                CustomerNotificationEventType.RoomAddedSameBooking,
                CustomerNotificationDomainService.BuildRoomAddedDedupKey(refreshedParent.Id, additionDto.Id),
                new Dictionary<string, string>
                {
                    ["roomsCount"] = additionDto.AddedRoomsCount.ToString(),
                    ["roomNumbers"] = string.IsNullOrWhiteSpace(additionDto.AssignedRoomNumbersSnapshot) ? "-" : additionDto.AssignedRoomNumbersSnapshot,
                    ["amount"] = CustomerNotificationDomainService.FormatVnd(additionDto.AdditionalAmount),
                    ["outstandingAmount"] = CustomerNotificationDomainService.FormatVnd(parentDetail.OutstandingAmount)
                });
        }
        else if (refreshedLinked != null && linkedDetail != null)
        {
            await NotifyCustomerAsync(
                refreshedLinked,
                CustomerNotificationEventType.RoomAddedLinkedBooking,
                CustomerNotificationDomainService.BuildRoomAddedDedupKey(refreshedLinked.Id, additionDto.Id),
                new Dictionary<string, string>
                {
                    ["bookingCode"] = refreshedParent.BookingCode,
                    ["linkedBookingCode"] = refreshedLinked.BookingCode,
                    ["roomTypeName"] = additionDto.RoomTypeNameSnapshot,
                    ["checkInDate"] = refreshedLinked.CheckInDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    ["checkOutDate"] = refreshedLinked.CheckOutDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    ["amount"] = CustomerNotificationDomainService.FormatVnd(additionDto.AdditionalAmount)
                });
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

        var utcNowForHolds = DateTime.UtcNow;
        var allActiveHolds = _roomInventoryHoldRepository != null
            ? await _roomInventoryHoldRepository.GetListAsync(h =>
                h.HotelId == hotel.Id &&
                h.Status == RoomInventoryHoldStatus.Active &&
                h.ExpiresAtUtc > utcNowForHolds &&
                h.CheckInDate < checkOutDate &&
                h.CheckOutDate > checkInDate)
            : new List<RoomInventoryHold>();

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
                allActiveAssignments,
                allActiveHolds);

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
        IReadOnlyList<RoomAssignment> allActiveAssignments,
        IReadOnlyList<RoomInventoryHold>? allActiveHolds = null)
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

            var heldOnDay = allActiveHolds != null
                ? allActiveHolds
                    .Where(h => h.RoomTypeId == roomTypeId && h.CheckInDate.Date <= day && h.CheckOutDate.Date > day)
                    .Sum(h => Math.Max(1, h.RoomsCount))
                : 0;

            var avail = Math.Max(0, activeRooms.Count - closedCount - totalOccupiedOnDay - heldOnDay);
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