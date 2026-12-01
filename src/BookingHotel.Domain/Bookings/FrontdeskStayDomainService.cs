using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BookingHotel.Hotels;
using BookingHotel.Rooms;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Bookings;

public sealed record TurnoverGapEvaluation(
    int GapMinutes,
    int ShortfallMinutes,
    TimelineTurnoverStatus Status);

public sealed record AssignmentTimeConflict(
    RoomAssignment Assignment,
    DateTime ExistingStart,
    DateTime ExistingEnd,
    int GapMinutes,
    int ShortfallMinutes,
    TimelineTurnoverStatus Status,
    string Direction);

public class FrontdeskStayDomainService : DomainService
{
    public static readonly TimeSpan DefaultCheckInTime = new(14, 0, 0);
    public static readonly TimeSpan DefaultCheckOutTime = new(12, 0, 0);
    public const int DefaultTurnoverBufferMinutes = 60;
    public const int MinTurnoverBufferMinutes = 0;
    public const int MaxTurnoverBufferMinutes = 240;

    private static readonly Regex ValidMaskedPattern = new(@"^\*{2,}[A-Za-z0-9]{4}$", RegexOptions.Compiled);
    private static readonly Regex DigitsOnlyRegex = new(@"\D+", RegexOptions.Compiled);

    public string MaskIdentityNumber(string? rawIdentity)
    {
        if (string.IsNullOrWhiteSpace(rawIdentity))
        {
            throw new BusinessException("BookingHotel:FrontdeskIdentityRequired");
        }

        var trimmed = rawIdentity.Trim().Replace(" ", string.Empty);
        if (trimmed.Length < 6 || trimmed.Length > 32)
        {
            throw new BusinessException("BookingHotel:FrontdeskIdentityRequired");
        }

        if (ValidMaskedPattern.IsMatch(trimmed))
        {
            return trimmed.ToUpperInvariant();
        }

        var visibleTail = trimmed[^4..].ToUpperInvariant();
        var maskLength = Math.Max(4, trimmed.Length - 4);
        return new string('*', maskLength) + visibleTail;
    }

    public void ValidateCanConfirm(Booking booking)
    {
        if (booking.BookingStatus != BookingStatus.PendingConfirmation)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition")
                .WithData("CurrentStatus", booking.BookingStatus.ToString())
                .WithData("Action", "Confirm");
        }
    }

    public string ValidateCanCancel(Booking booking, string? reason)
    {
        if (booking.BookingStatus != BookingStatus.PendingConfirmation &&
            booking.BookingStatus != BookingStatus.PendingPayment &&
            booking.BookingStatus != BookingStatus.Confirmed)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition")
                .WithData("CurrentStatus", booking.BookingStatus.ToString())
                .WithData("Action", "Cancel");
        }

        var trimmed = reason?.Trim() ?? string.Empty;
        if (trimmed.Length < 5)
        {
            throw new BusinessException("BookingHotel:FrontdeskCancelReasonRequired");
        }

        return trimmed.Length > 1000 ? trimmed[..1000] : trimmed;
    }

    public void ValidateCanCheckIn(Booking booking, DateTime? currentDate = null)
    {
        if (booking.BookingStatus != BookingStatus.Confirmed)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition")
                .WithData("CurrentStatus", booking.BookingStatus.ToString())
                .WithData("Action", "CheckIn");
        }

        var today = (currentDate ?? DateTime.Today).Date;
        if (today < booking.CheckInDate.Date)
        {
            throw new BusinessException("BookingHotel:FrontdeskCheckInBeforeArrivalDate")
                .WithData("CheckInDate", booking.CheckInDate.ToString("dd/MM/yyyy"));
        }

        if (today >= booking.CheckOutDate.Date)
        {
            throw new BusinessException("BookingHotel:FrontdeskCheckInAfterCheckOutDate")
                .WithData("CheckOutDate", booking.CheckOutDate.ToString("dd/MM/yyyy"));
        }
    }

    public void ValidateCanCheckOut(Booking booking)
    {
        if (booking.BookingStatus != BookingStatus.CheckedIn)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition")
                .WithData("CurrentStatus", booking.BookingStatus.ToString())
                .WithData("Action", "CheckOut");
        }
    }

    public string ValidateOutstandingCheckoutReason(string? reason)
    {
        var trimmed = reason?.Trim() ?? string.Empty;
        if (trimmed.Length < 5)
        {
            throw new BusinessException("BookingHotel:CheckoutOutstandingReasonRequired");
        }

        return trimmed.Length > 1000 ? trimmed[..1000] : trimmed;
    }

    public void ValidateRoomEligibleForAssignment(
        Room room,
        Guid? requiredRoomTypeId,
        bool requireReadyHousekeeping = false,
        bool allowOccupied = false)
    {
        if (requiredRoomTypeId.HasValue && room.RoomTypeId != requiredRoomTypeId.Value)
        {
            throw new BusinessException("BookingHotel:FrontdeskRoomTypeMismatch")
                .WithData("RoomNumber", room.RoomNumber);
        }

        if (!room.IsActive ||
            room.OperationalStatus == RoomOperationalStatus.UnderMaintenance ||
            room.OperationalStatus == RoomOperationalStatus.OutOfService ||
            room.OccupancyStatus == RoomOccupancyStatus.Blocked)
        {
            throw new BusinessException("BookingHotel:FrontdeskRoomUnavailable")
                .WithData("RoomNumber", room.RoomNumber);
        }

        if (!allowOccupied && room.OccupancyStatus == RoomOccupancyStatus.Occupied)
        {
            throw new BusinessException("BookingHotel:FrontdeskRoomUnavailable")
                .WithData("RoomNumber", room.RoomNumber);
        }

        if (requireReadyHousekeeping &&
            (room.HousekeepingStatus == HousekeepingStatus.Dirty ||
             room.HousekeepingStatus == HousekeepingStatus.Cleaning))
        {
            throw new BusinessException("BookingHotel:FrontdeskRoomUnavailable")
                .WithData("RoomNumber", room.RoomNumber);
        }
    }

    public (DateTime PlannedCheckIn, DateTime PlannedCheckOut) ResolvePlannedWindow(
        DateTime fromDate,
        DateTime toDate,
        Hotel? hotel = null)
    {
        var checkInTime = hotel?.StandardCheckInTime ?? DefaultCheckInTime;
        var checkOutTime = hotel?.StandardCheckOutTime ?? DefaultCheckOutTime;
        var plannedIn = fromDate.Date.Add(checkInTime);
        var plannedOut = toDate.Date.Add(checkOutTime);
        if (plannedOut <= plannedIn)
        {
            plannedOut = toDate.Date.AddDays(1).Add(checkOutTime);
        }
        return (plannedIn, plannedOut);
    }

    public (DateTime Start, DateTime End) GetEffectivePlannedWindow(
        RoomAssignment assignment,
        Hotel? hotel = null)
    {
        if (assignment.PlannedCheckInDateTime.Year >= 1900 &&
            assignment.PlannedCheckOutDateTime.Year >= 1900 &&
            assignment.PlannedCheckOutDateTime > assignment.PlannedCheckInDateTime)
        {
            return (assignment.PlannedCheckInDateTime, assignment.PlannedCheckOutDateTime);
        }

        return ResolvePlannedWindow(assignment.FromDate, assignment.ToDate, hotel);
    }

    public TurnoverGapEvaluation ComputeTurnoverGap(
        DateTime previousCheckOut,
        DateTime nextCheckIn,
        int turnoverBufferMinutes)
    {
        var requiredBuffer = Math.Clamp(turnoverBufferMinutes, MinTurnoverBufferMinutes, MaxTurnoverBufferMinutes);
        var gapMinutes = (int)Math.Floor((nextCheckIn - previousCheckOut).TotalMinutes);

        if (gapMinutes < 0)
        {
            return new TurnoverGapEvaluation(gapMinutes, requiredBuffer - gapMinutes, TimelineTurnoverStatus.DirectOverlap);
        }

        if (gapMinutes < requiredBuffer)
        {
            return new TurnoverGapEvaluation(gapMinutes, requiredBuffer - gapMinutes, TimelineTurnoverStatus.InsufficientBuffer);
        }

        return new TurnoverGapEvaluation(gapMinutes, 0, TimelineTurnoverStatus.Valid);
    }

    public AssignmentTimeConflict? FindConflictingAssignment(
        DateTime start,
        DateTime end,
        IEnumerable<RoomAssignment> activeAssignments,
        Guid excludeBookingId,
        int turnoverBufferMinutes,
        Hotel? hotel = null)
    {
        var requiredBuffer = Math.Clamp(turnoverBufferMinutes, MinTurnoverBufferMinutes, MaxTurnoverBufferMinutes);
        AssignmentTimeConflict? worst = null;

        foreach (var existing in activeAssignments)
        {
            if (!existing.IsActive || existing.BookingId == excludeBookingId)
            {
                continue;
            }

            var (exStart, exEnd) = GetEffectivePlannedWindow(existing, hotel);
            if (!(start < exEnd.AddMinutes(requiredBuffer) && exStart < end.AddMinutes(requiredBuffer)))
            {
                continue;
            }

            string direction;
            TurnoverGapEvaluation eval;
            if (start < exEnd && exStart < end)
            {
                var overlapMins = (int)Math.Ceiling((MinDateTime(end, exEnd) - MaxDateTime(start, exStart)).TotalMinutes);
                direction = "Overlap";
                eval = new TurnoverGapEvaluation(-Math.Max(1, overlapMins), requiredBuffer + Math.Max(1, overlapMins), TimelineTurnoverStatus.DirectOverlap);
            }
            else if (end <= exStart)
            {
                direction = "Next";
                eval = ComputeTurnoverGap(end, exStart, requiredBuffer);
            }
            else
            {
                direction = "Previous";
                eval = ComputeTurnoverGap(exEnd, start, requiredBuffer);
            }

            var candidate = new AssignmentTimeConflict(
                existing,
                exStart,
                exEnd,
                eval.GapMinutes,
                eval.ShortfallMinutes,
                eval.Status,
                direction);

            if (worst == null ||
                candidate.Status > worst.Status ||
                (candidate.Status == worst.Status && candidate.GapMinutes < worst.GapMinutes))
            {
                worst = candidate;
            }
        }

        return worst;
    }

    public bool HasDateTimeOverlapWithBuffer(
        DateTime start,
        DateTime end,
        IEnumerable<RoomAssignment> activeAssignments,
        Guid excludeBookingId,
        int turnoverBufferMinutes,
        Hotel? hotel = null)
    {
        return FindConflictingAssignment(start, end, activeAssignments, excludeBookingId, turnoverBufferMinutes, hotel) != null;
    }

    public RoomAssignmentStatus ResolveRoomAssignmentStatus(int roomsCount, int activeAssignedCount)
    {
        var requiredRooms = Math.Max(1, roomsCount);
        if (activeAssignedCount <= 0)
        {
            return RoomAssignmentStatus.Unassigned;
        }

        return activeAssignedCount >= requiredRooms
            ? RoomAssignmentStatus.Assigned
            : RoomAssignmentStatus.PartiallyAssigned;
    }

    public (int StandardGapMinutes, bool ExceedsStandardGap) ValidateTurnoverBuffer(
        int bufferMinutes,
        TimeSpan standardCheckIn,
        TimeSpan standardCheckOut,
        bool confirmExceedStandardGap)
    {
        if (bufferMinutes < MinTurnoverBufferMinutes || bufferMinutes > MaxTurnoverBufferMinutes)
        {
            throw new BusinessException("BookingHotel:TurnoverBufferOutOfRange")
                .WithData("MinMinutes", MinTurnoverBufferMinutes)
                .WithData("MaxMinutes", MaxTurnoverBufferMinutes);
        }

        var standardGapMinutes = Math.Max(0, (int)Math.Floor((standardCheckIn - standardCheckOut).TotalMinutes));
        var exceeds = bufferMinutes > standardGapMinutes;
        if (exceeds && !confirmExceedStandardGap)
        {
            throw new BusinessException("BookingHotel:TurnoverBufferExceedsStandardGapConfirmationRequired")
                .WithData("TurnoverBufferMinutes", bufferMinutes)
                .WithData("StandardGapMinutes", standardGapMinutes);
        }

        return (standardGapMinutes, exceeds);
    }

    private static DateTime MinDateTime(DateTime a, DateTime b) => a <= b ? a : b;
    private static DateTime MaxDateTime(DateTime a, DateTime b) => a >= b ? a : b;

    public bool HasOverlapWithAssignments(
        DateTime fromDate,
        DateTime toDate,
        IEnumerable<RoomAssignment> activeAssignments,
        Guid excludeBookingId)
    {
        return activeAssignments.Any(a =>
            a.IsActive &&
            a.BookingId != excludeBookingId &&
            a.FromDate < toDate &&
            a.ToDate > fromDate);
    }

    public bool HasOverlapWithClosures(
        DateTime fromDate,
        DateTime toDate,
        IEnumerable<RoomClosure> closures)
    {
        return closures.Any(c =>
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
            c.StartDate < toDate &&
            (!c.EndDate.HasValue || c.EndDate.Value > fromDate));
    }

    public FrontdeskRoomRackStatus ComputeRoomRackStatus(Room room)
    {
        if (!room.IsActive ||
            room.OperationalStatus == RoomOperationalStatus.UnderMaintenance ||
            room.OperationalStatus == RoomOperationalStatus.OutOfService ||
            room.OccupancyStatus == RoomOccupancyStatus.Blocked)
        {
            return FrontdeskRoomRackStatus.Unavailable;
        }

        if (room.OccupancyStatus == RoomOccupancyStatus.Occupied)
        {
            return FrontdeskRoomRackStatus.Occupied;
        }

        if (room.OccupancyStatus == RoomOccupancyStatus.Reserved)
        {
            return FrontdeskRoomRackStatus.Reserved;
        }

        if (room.HousekeepingStatus == HousekeepingStatus.Dirty ||
            room.HousekeepingStatus == HousekeepingStatus.Cleaning)
        {
            return FrontdeskRoomRackStatus.NotReady;
        }

        return FrontdeskRoomRackStatus.Ready;
    }

    public List<RoomAssignment> ResolveDisplayAssignments(
        Booking booking,
        IReadOnlyList<RoomAssignment>? allAssignments)
    {
        if (allAssignments == null || allAssignments.Count == 0)
        {
            return new List<RoomAssignment>();
        }

        var activeAssigns = allAssignments.Where(a => a.IsActive).ToList();
        if (activeAssigns.Count > 0)
        {
            return activeAssigns;
        }

        // Khi Booking đã hoàn tất (Completed), các RoomAssignment đã được giải phóng (IsActive = false)
        // để trả phòng vật lý về trạng thái trống. Cần giữ lại phòng khách đã lưu trú cuối cùng khi Check-out để hiển thị.
        if (booking.BookingStatus == BookingStatus.Completed)
        {
            var ordered = allAssignments
                .OrderByDescending(a => a.LastModificationTime ?? a.CreationTime)
                .ThenByDescending(a => a.CreationTime)
                .ToList();

            var expectedRooms = Math.Max(1, booking.RoomsCount);
            if (ordered[0].LastModificationTime is { } checkoutReleaseTime)
            {
                return ordered
                    .Where(a => a.LastModificationTime.HasValue &&
                                Math.Abs((a.LastModificationTime.Value - checkoutReleaseTime).TotalSeconds) <= 5)
                    .GroupBy(a => a.RoomId)
                    .Select(g => g.First())
                    .Take(expectedRooms)
                    .ToList();
            }

            return ordered
                .GroupBy(a => a.RoomId)
                .Select(g => g.First())
                .Take(expectedRooms)
                .ToList();
        }

        return new List<RoomAssignment>();
    }

    public string NormalizeGuestKey(Guid? guestId, string? phone, Guid fallbackBookingId)
    {
        if (guestId.HasValue && guestId.Value != Guid.Empty)
        {
            return $"id:{guestId.Value:N}";
        }

        var digits = DigitsOnlyRegex.Replace(phone ?? string.Empty, string.Empty);
        if (!string.IsNullOrWhiteSpace(digits))
        {
            return $"phone:{digits}";
        }

        return $"booking:{fallbackBookingId:N}";
    }
}
