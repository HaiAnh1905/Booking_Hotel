using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Bookings;

public class BookingRoomAdditionDomainService : DomainService
{
    public const int MinRoomsCount = 1;
    public const int MaxRoomsCount = 10;
    public const int MinNights = 1;
    public const int MaxNights = 30;

    public BookingRoomAdditionMode ResolveAdditionMode(
        Booking parentBooking,
        Guid targetRoomTypeId,
        DateTime additionCheckInDate,
        DateTime additionCheckOutDate,
        Guid? appliedRatePlanId,
        bool useStandardBaseRate,
        DateTime hotelToday)
    {
        Check.NotNull(parentBooking, nameof(parentBooking));

        var sameRoomType = parentBooking.RoomTypeId.HasValue && parentBooking.RoomTypeId.Value == targetRoomTypeId;
        var sameCheckInDateToday =
            additionCheckInDate.Date == parentBooking.CheckInDate.Date &&
            additionCheckInDate.Date == hotelToday.Date;
        var sameCheckOutDate = additionCheckOutDate.Date == parentBooking.CheckOutDate.Date;
        var sameRatePlan =
            !useStandardBaseRate &&
            ((!parentBooking.RatePlanId.HasValue && !appliedRatePlanId.HasValue) ||
             (parentBooking.RatePlanId.HasValue && appliedRatePlanId.HasValue && parentBooking.RatePlanId.Value == appliedRatePlanId.Value));

        return sameRoomType && sameCheckInDateToday && sameCheckOutDate && sameRatePlan
            ? BookingRoomAdditionMode.SameBookingMerge
            : BookingRoomAdditionMode.LinkedBooking;
    }

    public int ValidateAdditionInputs(
        Booking parentBooking,
        DateTime additionCheckInDate,
        DateTime additionCheckOutDate,
        int roomsCount,
        DateTime hotelToday)
    {
        Check.NotNull(parentBooking, nameof(parentBooking));

        if (parentBooking.BookingStatus != BookingStatus.CheckedIn)
        {
            throw new BusinessException("BookingHotel:AddRoomRequiresCheckedIn");
        }

        if (roomsCount < MinRoomsCount || roomsCount > MaxRoomsCount)
        {
            throw new BusinessException("BookingHotel:AddRoomInvalidRoomsCount");
        }

        var checkIn = additionCheckInDate.Date;
        var checkOut = additionCheckOutDate.Date;
        var nights = (checkOut - checkIn).Days;

        if (checkIn < hotelToday.Date || nights < MinNights || nights > MaxNights)
        {
            throw new BusinessException("BookingHotel:AddRoomInvalidDateRange");
        }

        return nights;
    }

    public void ValidatePhysicalRoomSelection(
        bool isImmediateCheckIn,
        int requiredRoomsCount,
        IReadOnlyCollection<Guid> selectedRoomIds)
    {
        var distinctCount = selectedRoomIds?.Distinct().Count() ?? 0;

        if (distinctCount > requiredRoomsCount)
        {
            throw new BusinessException("BookingHotel:AddRoomSelectedRoomsExceedCount");
        }

        if (isImmediateCheckIn && distinctCount != requiredRoomsCount)
        {
            throw new BusinessException("BookingHotel:AddRoomImmediateRoomsRequired")
                .WithData("0", requiredRoomsCount);
        }
    }

    public void ValidateConfirmationGuards(
        bool guestAgreedToNewCharges,
        decimal recalculatedAdditionalAmount,
        decimal expectedAdditionalAmount)
    {
        if (!guestAgreedToNewCharges)
        {
            throw new BusinessException("BookingHotel:AddRoomGuestAgreementRequired");
        }

        if (Math.Abs(recalculatedAdditionalAmount - expectedAdditionalAmount) > 0.01m)
        {
            throw new BusinessException("BookingHotel:AddRoomPriceChanged");
        }
    }

    public decimal CalculateAdditionalAmount(
        IReadOnlyList<decimal> perRoomNightlyPrices,
        int roomsCount)
    {
        if (perRoomNightlyPrices == null || perRoomNightlyPrices.Count == 0 || roomsCount <= 0)
        {
            return 0m;
        }

        // Clarify Q2: Zero Early Check-in fee applied for in-house room addition;
        // pure dynamic nightly rates rounded to nearest 1,000 VND.
        var rawTotal = perRoomNightlyPrices.Sum() * roomsCount;
        return Math.Round(rawTotal / 1000m, 0, MidpointRounding.AwayFromZero) * 1000m;
    }
}
