using System;
using System.Collections.Generic;
using System.Linq;
using BookingHotel.PublicHotels;
using BookingHotel.Rooms;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Bookings;

public sealed class ExtendStayDailyPrice
{
    public DateTime Date { get; init; }
    public decimal UnitPrice { get; init; }
    public int RoomsCount { get; init; }
    public decimal LineTotal { get; init; }
}

public sealed class ExtendStayRatePlanOption
{
    public Guid? RatePlanId { get; init; }
    public string RatePlanCode { get; init; } = string.Empty;
    public string RatePlanName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool IsStandardBaseRate { get; init; }
    public bool IsAlternative { get; init; }
    public bool IncludesBreakfast { get; init; }
    public bool IsRefundable { get; init; }
    public int CancellationCutoffHours { get; init; }
    public PublicRatePaymentPolicy PaymentPolicy { get; init; } = PublicRatePaymentPolicy.PayAtHotel;
    public List<ExtendStayDailyPrice> DailyPrices { get; init; } = new();
    public decimal SubTotalAmount { get; init; }
    public decimal ApplicableFees { get; init; }
    public decimal ApplicableDiscounts { get; init; }
    public decimal AdditionalAmount { get; init; }
}

public sealed class ExtendStayRoomConflict
{
    public Guid RoomId { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public Guid ConflictingBookingId { get; init; }
    public string ConflictingBookingCode { get; init; } = string.Empty;
    public string ConflictingGuestName { get; init; } = string.Empty;
    public BookingStatus ConflictingBookingStatus { get; init; }
    public DateTime CheckInDate { get; init; }
    public DateTime CheckOutDate { get; init; }
    public DateTime ConflictStartDate { get; init; }
    public DateTime ConflictEndDate { get; init; }
}

public sealed class ExtendStayClosureConflict
{
    public Guid RoomId { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public Guid ClosureId { get; init; }
    public RoomClosureType ClosureType { get; init; }
    public string Reason { get; init; } = string.Empty;
    public DateTime StartDate { get; init; }
    public DateTime? EndDate { get; init; }
}

public sealed class ExtendStayRoomUnavailableIssue
{
    public Guid RoomId { get; init; }
    public string RoomNumber { get; init; } = string.Empty;
    public RoomOperationalStatus OperationalStatus { get; init; }
    public RoomOccupancyStatus OccupancyStatus { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public sealed class ExtendStayInventoryShortageDay
{
    public DateTime Date { get; init; }
    public int AvailableRooms { get; init; }
    public int RequiredRooms { get; init; }
}

public sealed class ExtendStayEvaluationResult
{
    public DateTime CurrentCheckOutDate { get; init; }
    public DateTime NewCheckOutDate { get; init; }
    public int AddedNights { get; init; }
    public int RoomsCount { get; init; }
    public List<string> AssignedRoomNumbers { get; init; } = new();
    public List<ExtendStayRoomConflict> PhysicalRoomBookingConflicts { get; init; } = new();
    public List<ExtendStayClosureConflict> RoomClosureConflicts { get; init; } = new();
    public List<ExtendStayRoomUnavailableIssue> PhysicalRoomUnavailableIssues { get; init; } = new();
    public List<ExtendStayInventoryShortageDay> InventoryShortageDays { get; init; } = new();
    public bool HasConflicts =>
        PhysicalRoomBookingConflicts.Count > 0 ||
        RoomClosureConflicts.Count > 0 ||
        PhysicalRoomUnavailableIssues.Count > 0 ||
        InventoryShortageDays.Count > 0;
    public bool IsOriginalRatePlanValid { get; init; }
    public ExtendStayRatePlanIssueReason OriginalRatePlanIssueReason { get; init; }
    public bool RequiresAlternativeRatePlanSelection { get; init; }
    public ExtendStayRatePlanOption? AppliedRatePlan { get; init; }
    public List<ExtendStayRatePlanOption> AlternativeRatePlans { get; init; } = new();
    public List<ExtendStayDailyPrice> DailyPrices => AppliedRatePlan?.DailyPrices ?? new List<ExtendStayDailyPrice>();
    public decimal SubTotalAmount => AppliedRatePlan?.SubTotalAmount ?? 0m;
    public decimal ApplicableFees => AppliedRatePlan?.ApplicableFees ?? 0m;
    public decimal ApplicableDiscounts => AppliedRatePlan?.ApplicableDiscounts ?? 0m;
    public decimal AdditionalAmount => AppliedRatePlan?.AdditionalAmount ?? 0m;
    public bool CanConfirm => !HasConflicts && AppliedRatePlan != null && !RequiresAlternativeRatePlanSelection;
}

public class BookingStayExtensionDomainService : DomainService
{
    public const int MaxExtensionNightsPerOperation = 30;
    public const string StandardBaseRateCode = "STANDARD";

    private readonly RoomPricingDomainService _pricingDomainService;

    public BookingStayExtensionDomainService(RoomPricingDomainService pricingDomainService)
    {
        _pricingDomainService = pricingDomainService;
    }

    public void ValidateEligibility(Booking booking, IReadOnlyList<RoomAssignment> activeAssignments)
    {
        Check.NotNull(booking, nameof(booking));

        if (booking.BookingStatus != BookingStatus.CheckedIn)
        {
            throw new BusinessException("BookingHotel:ExtendStayBookingNotCheckedIn")
                .WithData("CurrentStatus", booking.BookingStatus.ToString());
        }

        if (activeAssignments == null || activeAssignments.Count == 0 || !activeAssignments.Any(a => a.IsActive))
        {
            throw new BusinessException("BookingHotel:ExtendStayNoActiveRoomAssignment");
        }
    }

    public int ValidateAndCalculateAddedNights(DateTime currentCheckOutDate, DateTime newCheckOutDate)
    {
        var current = currentCheckOutDate.Date;
        var target = newCheckOutDate.Date;
        var addedNights = (target - current).Days;

        if (addedNights <= 0)
        {
            throw new BusinessException("BookingHotel:ExtendStayInvalidDateRange")
                .WithData("CurrentCheckOutDate", current.ToString("dd/MM/yyyy"));
        }

        if (addedNights > MaxExtensionNightsPerOperation)
        {
            throw new BusinessException("BookingHotel:ExtendStayMaxNightsExceeded")
                .WithData("MaxNights", MaxExtensionNightsPerOperation);
        }

        return addedNights;
    }

    public ExtendStayEvaluationResult EvaluateExtension(
        Booking booking,
        RoomType roomType,
        Guid? hotelTenantId,
        DateTime newCheckOutDate,
        Guid? selectedRatePlanId,
        bool useStandardBaseRate,
        IReadOnlyList<RoomAssignment> bookingActiveAssignments,
        IReadOnlyList<Room> roomsForRoomType,
        IReadOnlyList<Room> allAssignedRooms,
        IReadOnlyList<RoomClosure> hotelClosures,
        IReadOnlyList<Booking> hotelInventoryBookings,
        IReadOnlyList<RoomAssignment> hotelActiveAssignments,
        IReadOnlyList<RatePlan> tenantMasterRatePlans,
        IReadOnlyList<HotelRatePlan> hotelRatePlansForRoomType,
        IReadOnlyList<RoomPriceOverride> priceOverridesForRoomType,
        TimeSpan? standardCheckInTime = null,
        TimeSpan? standardCheckOutTime = null,
        int turnoverBufferMinutes = FrontdeskStayDomainService.DefaultTurnoverBufferMinutes)
    {
        Check.NotNull(booking, nameof(booking));
        Check.NotNull(roomType, nameof(roomType));

        var activeAssigns = bookingActiveAssignments.Where(a => a.IsActive).ToList();
        ValidateEligibility(booking, activeAssigns);

        var currentCheckOut = booking.CheckOutDate.Date;
        var targetCheckOut = newCheckOutDate.Date;
        var addedNights = ValidateAndCalculateAddedNights(currentCheckOut, targetCheckOut);
        var roomsCount = Math.Max(1, booking.RoomsCount);
        var requiredRoomsForInventory = Math.Max(roomsCount, activeAssigns.Count);

        var allRoomDict = roomsForRoomType
            .Concat(allAssignedRooms)
            .GroupBy(r => r.Id)
            .ToDictionary(g => g.Key, g => g.First());

        var inventoryBookingDict = hotelInventoryBookings
            .Where(b => IsInventoryHoldingBooking(b.BookingStatus))
            .ToDictionary(b => b.Id);

        var assignedRoomNumbers = activeAssigns
            .Select(a => allRoomDict.TryGetValue(a.RoomId, out var r) ? r.RoomNumber : a.RoomId.ToString())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // 1. Physical Room Operational Status, Closure Conflicts, and Booking Conflicts on [currentCheckOut, targetCheckOut)
        var roomUnavailableIssues = new List<ExtendStayRoomUnavailableIssue>();
        var closureConflicts = new List<ExtendStayClosureConflict>();
        var bookingConflicts = new List<ExtendStayRoomConflict>();

        foreach (var assign in activeAssigns)
        {
            if (!allRoomDict.TryGetValue(assign.RoomId, out var room))
            {
                roomUnavailableIssues.Add(new ExtendStayRoomUnavailableIssue
                {
                    RoomId = assign.RoomId,
                    RoomNumber = assign.RoomId.ToString(),
                    OperationalStatus = RoomOperationalStatus.OutOfService,
                    OccupancyStatus = RoomOccupancyStatus.Blocked,
                    Reason = "RoomNotFound"
                });
                continue;
            }

            if (!room.IsActive ||
                room.OperationalStatus == RoomOperationalStatus.UnderMaintenance ||
                room.OperationalStatus == RoomOperationalStatus.OutOfService ||
                room.OccupancyStatus == RoomOccupancyStatus.Blocked)
            {
                roomUnavailableIssues.Add(new ExtendStayRoomUnavailableIssue
                {
                    RoomId = room.Id,
                    RoomNumber = room.RoomNumber,
                    OperationalStatus = room.OperationalStatus,
                    OccupancyStatus = room.OccupancyStatus,
                    Reason = !string.IsNullOrWhiteSpace(room.OutOfServiceReason)
                        ? room.OutOfServiceReason!
                        : (!string.IsNullOrWhiteSpace(room.MaintenanceReason)
                            ? room.MaintenanceReason!
                            : room.OperationalStatus.ToString())
                });
            }

            // RoomClosure overlap on [currentCheckOut, targetCheckOut)
            var overlappingClosures = hotelClosures
                .Where(c =>
                    c.RoomId == room.Id &&
                    (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
                    c.StartDate.Date < targetCheckOut &&
                    (!c.EndDate.HasValue || c.EndDate.Value.Date > currentCheckOut))
                .OrderBy(c => c.StartDate)
                .ToList();

            foreach (var closure in overlappingClosures)
            {
                closureConflicts.Add(new ExtendStayClosureConflict
                {
                    RoomId = room.Id,
                    RoomNumber = room.RoomNumber,
                    ClosureId = closure.Id,
                    ClosureType = closure.ClosureType,
                    Reason = closure.Reason,
                    StartDate = closure.StartDate.Date,
                    EndDate = closure.EndDate?.Date
                });
            }

            // Other Booking active RoomAssignments on same physical room overlapping extended window (including turnover buffer)
            var checkInTime = standardCheckInTime ?? FrontdeskStayDomainService.DefaultCheckInTime;
            var checkOutTime = standardCheckOutTime ?? FrontdeskStayDomainService.DefaultCheckOutTime;
            var requiredBuffer = Math.Clamp(
                turnoverBufferMinutes,
                FrontdeskStayDomainService.MinTurnoverBufferMinutes,
                FrontdeskStayDomainService.MaxTurnoverBufferMinutes);
            var extendedStartDt = currentCheckOut.Add(checkOutTime);
            var extendedEndDt = targetCheckOut.Add(checkOutTime);

            var otherAssignsOnRoom = hotelActiveAssignments
                .Where(a =>
                {
                    if (!a.IsActive || a.RoomId != room.Id || a.BookingId == booking.Id)
                    {
                        return false;
                    }

                    if (a.FromDate.Date < targetCheckOut && a.ToDate.Date > currentCheckOut)
                    {
                        return true;
                    }

                    var otherStart = a.PlannedCheckInDateTime.Year >= 1900
                        ? a.PlannedCheckInDateTime
                        : a.FromDate.Date.Add(checkInTime);
                    var otherEnd = a.PlannedCheckOutDateTime.Year >= 1900
                        ? a.PlannedCheckOutDateTime
                        : a.ToDate.Date.Add(checkOutTime);

                    return extendedStartDt < otherEnd.AddMinutes(requiredBuffer) &&
                           otherStart < extendedEndDt.AddMinutes(requiredBuffer);
                })
                .OrderBy(a => a.FromDate)
                .ToList();

            foreach (var otherAssign in otherAssignsOnRoom)
            {
                if (!inventoryBookingDict.TryGetValue(otherAssign.BookingId, out var conflictingBooking))
                {
                    continue;
                }

                var overlapStart = otherAssign.FromDate.Date > currentCheckOut ? otherAssign.FromDate.Date : currentCheckOut;
                var overlapEnd = otherAssign.ToDate.Date < targetCheckOut ? otherAssign.ToDate.Date : targetCheckOut;
                if (overlapEnd < overlapStart)
                {
                    overlapEnd = overlapStart;
                }

                bookingConflicts.Add(new ExtendStayRoomConflict
                {
                    RoomId = room.Id,
                    RoomNumber = room.RoomNumber,
                    ConflictingBookingId = conflictingBooking.Id,
                    ConflictingBookingCode = conflictingBooking.BookingCode,
                    ConflictingGuestName = conflictingBooking.GuestFullName,
                    ConflictingBookingStatus = conflictingBooking.BookingStatus,
                    CheckInDate = conflictingBooking.CheckInDate.Date,
                    CheckOutDate = conflictingBooking.CheckOutDate.Date,
                    ConflictStartDate = overlapStart,
                    ConflictEndDate = overlapEnd
                });
            }
        }

        // 2. Per-Night RoomType Inventory Check for every night d in [currentCheckOut, targetCheckOut)
        var eligibleTypeRooms = roomsForRoomType
            .Where(r =>
                r.RoomTypeId == roomType.Id &&
                r.IsActive &&
                r.OperationalStatus != RoomOperationalStatus.UnderMaintenance &&
                r.OperationalStatus != RoomOperationalStatus.OutOfService &&
                r.OccupancyStatus != RoomOccupancyStatus.Blocked)
            .ToList();

        var eligibleTypeRoomIds = new HashSet<Guid>(eligibleTypeRooms.Select(r => r.Id));
        var otherInventoryBookings = inventoryBookingDict.Values
            .Where(b => b.Id != booking.Id)
            .ToList();
        var otherActiveAssignments = hotelActiveAssignments
            .Where(a => a.IsActive && a.BookingId != booking.Id && inventoryBookingDict.ContainsKey(a.BookingId))
            .ToList();

        var shortageDays = new List<ExtendStayInventoryShortageDay>();
        for (var night = currentCheckOut; night < targetCheckOut; night = night.AddDays(1))
        {
            var nextDay = night.AddDays(1);

            var closedRoomIdsOnNight = new HashSet<Guid>(
                hotelClosures
                    .Where(c =>
                        eligibleTypeRoomIds.Contains(c.RoomId) &&
                        (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
                        c.StartDate.Date < nextDay &&
                        (!c.EndDate.HasValue || c.EndDate.Value.Date > night))
                    .Select(c => c.RoomId));

            var assignsOnNight = otherActiveAssignments
                .Where(a => a.FromDate.Date < nextDay && a.ToDate.Date > night)
                .ToList();

            var busyTypeRoomIdsOnNight = new HashSet<Guid>(
                assignsOnNight
                    .Where(a => eligibleTypeRoomIds.Contains(a.RoomId))
                    .Select(a => a.RoomId));

            var assignedCountByBookingOnNight = assignsOnNight
                .GroupBy(a => a.BookingId)
                .ToDictionary(g => g.Key, g => g.Select(a => a.RoomId).Distinct().Count());

            var unavailablePhysicalIds = new HashSet<Guid>(closedRoomIdsOnNight);
            unavailablePhysicalIds.UnionWith(busyTypeRoomIdsOnNight);

            var remainingPhysical = Math.Max(0, eligibleTypeRooms.Count - unavailablePhysicalIds.Count);

            var unassignedOtherRoomsNeeded = otherInventoryBookings
                .Where(b =>
                    b.RoomTypeId == roomType.Id &&
                    b.CheckInDate.Date < nextDay &&
                    b.CheckOutDate.Date > night)
                .Sum(b =>
                {
                    var req = Math.Max(1, b.RoomsCount);
                    var assigned = assignedCountByBookingOnNight.GetValueOrDefault(b.Id, 0);
                    return Math.Max(0, req - assigned);
                });

            var availableOnNight = Math.Max(0, remainingPhysical - unassignedOtherRoomsNeeded);
            if (availableOnNight < requiredRoomsForInventory)
            {
                shortageDays.Add(new ExtendStayInventoryShortageDay
                {
                    Date = night,
                    AvailableRooms = availableOnNight,
                    RequiredRooms = requiredRoomsForInventory
                });
            }
        }

        // 3. Rate Plan Eligibility & Pricing Calculation (Q2: ignore CTA, enforce CTD on targetCheckOut)
        var (isOriginalValid, issueReason, originalOption, alternativeOptions) = EvaluateRatePlans(
            booking,
            roomType,
            hotelTenantId,
            currentCheckOut,
            targetCheckOut,
            roomsCount,
            tenantMasterRatePlans,
            hotelRatePlansForRoomType,
            priceOverridesForRoomType);

        ExtendStayRatePlanOption? appliedOption = null;
        var requiresAlternativeSelection = false;

        if (isOriginalValid && !selectedRatePlanId.HasValue && !useStandardBaseRate)
        {
            appliedOption = originalOption;
        }
        else if (isOriginalValid && selectedRatePlanId.HasValue && selectedRatePlanId.Value == booking.RatePlanId)
        {
            appliedOption = originalOption;
        }
        else if (selectedRatePlanId.HasValue)
        {
            var matched = alternativeOptions.FirstOrDefault(x => x.RatePlanId == selectedRatePlanId.Value);
            if (matched != null)
            {
                appliedOption = matched;
            }
            else if (isOriginalValid && originalOption != null && originalOption.RatePlanId == selectedRatePlanId.Value)
            {
                appliedOption = originalOption;
            }
            else
            {
                requiresAlternativeSelection = true;
            }
        }
        else if (useStandardBaseRate)
        {
            var matchedStandard = alternativeOptions.FirstOrDefault(x => x.IsStandardBaseRate);
            if (matchedStandard != null)
            {
                appliedOption = matchedStandard;
            }
            else
            {
                requiresAlternativeSelection = true;
            }
        }
        else
        {
            // Original rate plan is NOT valid and Receptionist has not explicitly chosen an alternative yet
            requiresAlternativeSelection = true;
        }

        return new ExtendStayEvaluationResult
        {
            CurrentCheckOutDate = currentCheckOut,
            NewCheckOutDate = targetCheckOut,
            AddedNights = addedNights,
            RoomsCount = roomsCount,
            AssignedRoomNumbers = assignedRoomNumbers,
            PhysicalRoomBookingConflicts = bookingConflicts,
            RoomClosureConflicts = closureConflicts,
            PhysicalRoomUnavailableIssues = roomUnavailableIssues,
            InventoryShortageDays = shortageDays,
            IsOriginalRatePlanValid = isOriginalValid,
            OriginalRatePlanIssueReason = issueReason,
            RequiresAlternativeRatePlanSelection = requiresAlternativeSelection,
            AppliedRatePlan = appliedOption,
            AlternativeRatePlans = alternativeOptions
        };
    }

    private (
        bool IsOriginalValid,
        ExtendStayRatePlanIssueReason IssueReason,
        ExtendStayRatePlanOption? OriginalOption,
        List<ExtendStayRatePlanOption> AlternativeOptions) EvaluateRatePlans(
        Booking booking,
        RoomType roomType,
        Guid? hotelTenantId,
        DateTime currentCheckOut,
        DateTime targetCheckOut,
        int roomsCount,
        IReadOnlyList<RatePlan> tenantMasterRatePlans,
        IReadOnlyList<HotelRatePlan> hotelRatePlansForRoomType,
        IReadOnlyList<RoomPriceOverride> priceOverridesForRoomType,
        TimeSpan? standardCheckInTime = null,
        TimeSpan? standardCheckOutTime = null,
        int turnoverBufferMinutes = FrontdeskStayDomainService.DefaultTurnoverBufferMinutes)
    {
        var tenantPlans = tenantMasterRatePlans
            .Where(rp => rp.TenantId == hotelTenantId)
            .OrderBy(rp => rp.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var hotelPlanLookup = hotelRatePlansForRoomType
            .Where(hp => hp.RoomTypeId == roomType.Id)
            .GroupBy(hp => hp.RatePlanId)
            .ToDictionary(g => g.Key, g => g.First());

        var validOptionsById = new Dictionary<Guid, ExtendStayRatePlanOption>();
        var alternativeOptions = new List<ExtendStayRatePlanOption>();

        foreach (var master in tenantPlans)
        {
            hotelPlanLookup.TryGetValue(master.Id, out var branchConfig);
            var isActive = branchConfig?.IsActive ?? true;
            if (!isActive)
            {
                continue;
            }

            if (roomType.BasePrice <= 0m && (!branchConfig?.CustomBasePrice.HasValue ?? true))
            {
                continue;
            }

            var planOverrides = priceOverridesForRoomType
                .Where(o => o.RoomTypeId == roomType.Id && o.RatePlanId == master.Id)
                .ToList();

            // Q2: Ignore CTA (guest already checked in), strictly enforce CTD on targetCheckOut
            var isBlockedByCtd = planOverrides.Any(o => o.ContainsDate(targetCheckOut) && o.IsClosedToDeparture);
            if (isBlockedByCtd)
            {
                continue;
            }

            var branchBasePrice = _pricingDomainService.ResolveBranchBasePrice(
                roomType.BasePrice,
                master.DefaultPriceAdjustmentPercent,
                branchConfig?.CustomBasePrice);

            var dailyPrices = BuildDailyPrices(currentCheckOut, targetCheckOut, roomsCount, branchBasePrice, planOverrides);
            var subTotal = dailyPrices.Sum(d => d.LineTotal);

            var isSameAsOriginal = booking.RatePlanId.HasValue && booking.RatePlanId.Value == master.Id;
            var option = new ExtendStayRatePlanOption
            {
                RatePlanId = master.Id,
                RatePlanCode = master.Code,
                RatePlanName = master.Name,
                Description = master.Description,
                IsStandardBaseRate = false,
                IsAlternative = !isSameAsOriginal,
                IncludesBreakfast = master.IncludesBreakfast,
                IsRefundable = master.IsRefundable,
                CancellationCutoffHours = master.CancellationCutoffHours,
                PaymentPolicy = ResolvePaymentPolicy(master.IsRefundable, master.Description),
                DailyPrices = dailyPrices,
                SubTotalAmount = subTotal,
                ApplicableFees = 0m,
                ApplicableDiscounts = 0m,
                AdditionalAmount = subTotal
            };

            validOptionsById[master.Id] = option;
            if (!isSameAsOriginal)
            {
                alternativeOptions.Add(option);
            }
        }

        // If no master RatePlan is available at all, expose explicit Standard Base Rate option (never applied silently!)
        if (validOptionsById.Count == 0 && roomType.BasePrice > 0m)
        {
            var dailyPrices = BuildDailyPrices(
                currentCheckOut,
                targetCheckOut,
                roomsCount,
                roomType.BasePrice,
                Array.Empty<RoomPriceOverride>());
            var subTotal = dailyPrices.Sum(d => d.LineTotal);

            alternativeOptions.Add(new ExtendStayRatePlanOption
            {
                RatePlanId = null,
                RatePlanCode = StandardBaseRateCode,
                RatePlanName = StandardBaseRateCode,
                Description = string.Empty,
                IsStandardBaseRate = true,
                IsAlternative = true,
                IncludesBreakfast = false,
                IsRefundable = true,
                CancellationCutoffHours = 24,
                PaymentPolicy = PublicRatePaymentPolicy.PayAtHotel,
                DailyPrices = dailyPrices,
                SubTotalAmount = subTotal,
                ApplicableFees = 0m,
                ApplicableDiscounts = 0m,
                AdditionalAmount = subTotal
            });
        }

        // Evaluate original Rate Plan reason
        if (!booking.RatePlanId.HasValue)
        {
            return (false, ExtendStayRatePlanIssueReason.MissingOriginalRatePlan, null, alternativeOptions);
        }

        var originalId = booking.RatePlanId.Value;
        if (validOptionsById.TryGetValue(originalId, out var validOriginal))
        {
            return (true, ExtendStayRatePlanIssueReason.None, validOriginal, alternativeOptions);
        }

        var masterOriginal = tenantPlans.FirstOrDefault(rp => rp.Id == originalId);
        if (masterOriginal == null)
        {
            return (false, ExtendStayRatePlanIssueReason.RatePlanDeleted, null, alternativeOptions);
        }

        if (hotelPlanLookup.TryGetValue(originalId, out var origBranchConfig) && !origBranchConfig.IsActive)
        {
            return (false, ExtendStayRatePlanIssueReason.RatePlanInactive, null, alternativeOptions);
        }

        var origOverrides = priceOverridesForRoomType
            .Where(o => o.RoomTypeId == roomType.Id && o.RatePlanId == originalId)
            .ToList();

        if (origOverrides.Any(o => o.ContainsDate(targetCheckOut) && o.IsClosedToDeparture))
        {
            return (false, ExtendStayRatePlanIssueReason.ClosedToDeparture, null, alternativeOptions);
        }

        return (false, ExtendStayRatePlanIssueReason.RatePlanInactive, null, alternativeOptions);
    }

    private List<ExtendStayDailyPrice> BuildDailyPrices(
        DateTime currentCheckOut,
        DateTime targetCheckOut,
        int roomsCount,
        decimal branchBasePrice,
        IReadOnlyList<RoomPriceOverride> planOverrides)
    {
        var list = new List<ExtendStayDailyPrice>();
        for (var d = currentCheckOut; d < targetCheckOut; d = d.AddDays(1))
        {
            var overrideOnDay = planOverrides.FirstOrDefault(o => o.ContainsDate(d));
            var unitPrice = _pricingDomainService.ResolveDailyEffectivePrice(branchBasePrice, overrideOnDay);
            list.Add(new ExtendStayDailyPrice
            {
                Date = d,
                UnitPrice = unitPrice,
                RoomsCount = roomsCount,
                LineTotal = unitPrice * roomsCount
            });
        }
        return list;
    }

    private static PublicRatePaymentPolicy ResolvePaymentPolicy(bool isRefundable, string? description)
    {
        if (!isRefundable)
        {
            return PublicRatePaymentPolicy.PrepayBeforeCheckIn;
        }

        if (!string.IsNullOrWhiteSpace(description))
        {
            var lower = description.ToLowerInvariant();
            if (lower.Contains("thanh toán trước") || lower.Contains("prepay") || lower.Contains("pay in advance"))
            {
                return PublicRatePaymentPolicy.PrepayBeforeCheckIn;
            }
        }

        return PublicRatePaymentPolicy.PayAtHotel;
    }

    public static bool IsInventoryHoldingBooking(BookingStatus status)
    {
        return status == BookingStatus.PendingConfirmation ||
               status == BookingStatus.PendingPayment ||
               status == BookingStatus.Confirmed ||
               status == BookingStatus.CheckedIn;
    }
}
