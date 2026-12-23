using System;
using System.Collections.Generic;
using System.Linq;
using BookingHotel.Bookings;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Folios;

public class FolioDomainService : DomainService
{
    public static string GenerateFolioNumber(DateTime utcNow, Guid folioId)
    {
        var suffix = folioId.ToString("N").Substring(0, 6).ToUpperInvariant();
        return $"FL-{utcNow:yyyyMMdd}-{suffix}";
    }

    /// <summary>
    /// Clarifications Q1 / BR-004: Extra services can only be posted on an Open folio
    /// for Confirmed or CheckedIn bookings; Completed/Cancelled/NoShow are strictly blocked.
    /// </summary>
    public void ValidateCanAddServiceCharge(Folio folio, Booking booking, HotelExtraService service, int quantity)
    {
        if (folio.Status != FolioStatus.Open)
        {
            throw new BusinessException("BookingHotel:FolioNotOpen");
        }

        if (booking.BookingStatus != BookingStatus.Confirmed &&
            booking.BookingStatus != BookingStatus.CheckedIn)
        {
            throw new BusinessException("BookingHotel:FolioAddChargeInvalidBookingStatus");
        }

        if (!service.IsActive)
        {
            throw new BusinessException("BookingHotel:ExtraServiceInactive");
        }

        if (service.HotelId != folio.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        if (quantity < 1 || quantity > 99)
        {
            throw new BusinessException("BookingHotel:InvalidFolioQuantity");
        }
    }

    public void ValidateCanModifyFolio(Folio folio)
    {
        if (folio.Status != FolioStatus.Open)
        {
            throw new BusinessException("BookingHotel:FolioNotOpen");
        }
    }

    public void RecalculateTotals(Folio folio, IEnumerable<FolioLineItem> items)
    {
        var active = items.Where(x => !x.IsVoided).ToList();

        var roomTotal = active
            .Where(x => x.ItemType is FolioLineItemType.RoomCharge or FolioLineItemType.StayExtension or FolioLineItemType.AddedRoom)
            .Sum(x => x.Amount);

        var serviceTotal = active
            .Where(x => x.ItemType == FolioLineItemType.ServiceCharge)
            .Sum(x => x.Amount);

        var feeTotal = active
            .Where(x => x.ItemType is FolioLineItemType.EarlyCheckInFee or FolioLineItemType.LateCheckOutFee or FolioLineItemType.EarlyCheckOutPenalty)
            .Sum(x => x.Amount);

        // ManualAdjustment items carry negative Amount (or positive credit represented as negative)
        var adjustmentTotal = active
            .Where(x => x.ItemType == FolioLineItemType.ManualAdjustment)
            .Sum(x => Math.Abs(x.Amount));

        folio.RoomChargesTotal = Math.Max(0m, roomTotal);
        folio.ServiceChargesTotal = Math.Max(0m, serviceTotal);
        folio.FeeChargesTotal = Math.Max(0m, feeTotal);
        folio.AdjustmentTotal = Math.Max(0m, adjustmentTotal);
        folio.GrandTotal = Math.Max(0m, folio.RoomChargesTotal + folio.ServiceChargesTotal + folio.FeeChargesTotal - folio.AdjustmentTotal);
    }

    public static decimal CalculateBalanceDue(decimal grandTotal, decimal totalPaidAmount)
    {
        return Math.Max(0m, grandTotal - totalPaidAmount);
    }

    public static decimal CalculateOverpaidAmount(decimal grandTotal, decimal totalPaidAmount)
    {
        return Math.Max(0m, totalPaidAmount - grandTotal);
    }

    public FolioStatus ResolveFolioStatus(BookingStatus bookingStatus, decimal balanceDue, DateTime utcNow, ref DateTime? settledAt)
    {
        if (bookingStatus is BookingStatus.Cancelled or BookingStatus.Rejected or BookingStatus.NoShow)
        {
            if (balanceDue <= 0m)
            {
                return FolioStatus.Void;
            }
            return FolioStatus.Open;
        }

        if (bookingStatus == BookingStatus.Completed && balanceDue <= 0m)
        {
            settledAt ??= utcNow;
            return FolioStatus.Settled;
        }

        return FolioStatus.Open;
    }
}
