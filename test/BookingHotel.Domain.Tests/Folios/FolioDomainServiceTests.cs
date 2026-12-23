using System;
using System.Collections.Generic;
using BookingHotel.Bookings;
using BookingHotel.Folios;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Domain.Tests.Folios;

public class FolioDomainServiceTests
{
    private readonly FolioDomainService _service = new();

    [Fact]
    public void RecalculateTotals_Should_Ignore_Voided_Items_And_Subtract_Adjustments()
    {
        var hotelId = Guid.NewGuid();
        var folio = new Folio(Guid.NewGuid(), null, hotelId, Guid.NewGuid(), "FL-20261208-ABC123");
        var now = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

        var voidedService = new FolioLineItem(
            Guid.NewGuid(), null, hotelId, folio.Id, FolioLineItemType.ServiceCharge,
            "Giặt là", "Laundry", 1, 80000m, 80000m, now);
        voidedService.MarkVoided("Posted to wrong room", Guid.NewGuid(), now);

        var items = new List<FolioLineItem>
        {
            new(Guid.NewGuid(), null, hotelId, folio.Id, FolioLineItemType.RoomCharge, "Tiền phòng", "Room Charge", 1, 2000000m, 2000000m, now),
            new(Guid.NewGuid(), null, hotelId, folio.Id, FolioLineItemType.ServiceCharge, "Nước suối", "Water", 2, 25000m, 50000m, now),
            voidedService,
            new(Guid.NewGuid(), null, hotelId, folio.Id, FolioLineItemType.EarlyCheckInFee, "Nhận sớm", "Early Check-in", 1, 200000m, 200000m, now),
            new(Guid.NewGuid(), null, hotelId, folio.Id, FolioLineItemType.ManualAdjustment, "Giảm trừ", "Credit", 1, -100000m, -100000m, now)
        };

        _service.RecalculateTotals(folio, items);

        folio.RoomChargesTotal.ShouldBe(2000000m);
        folio.ServiceChargesTotal.ShouldBe(50000m);
        folio.FeeChargesTotal.ShouldBe(200000m);
        folio.AdjustmentTotal.ShouldBe(100000m);
        folio.GrandTotal.ShouldBe(2150000m);
    }

    [Fact]
    public void ValidateCanAddServiceCharge_Should_Allow_Confirmed_And_CheckedIn_And_Block_Completed()
    {
        var hotelId = Guid.NewGuid();
        var bookingId = Guid.NewGuid();
        var folio = new Folio(Guid.NewGuid(), null, hotelId, bookingId, "FL-20261208-000001");
        var svc = new HotelExtraService(Guid.NewGuid(), null, hotelId, "Nước", "Water", ExtraServiceCategory.Minibar, "Chai", "Bottle", 25000m);

        var checkedInBooking = new Booking(
            bookingId, hotelId, "BH-1", "Guest", "0900", "g@test.com",
            DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(1), 1000000m, 0m,
            BookingStatus.CheckedIn, PaymentStatus.Unpaid, RoomAssignmentStatus.Assigned);

        Should.NotThrow(() => _service.ValidateCanAddServiceCharge(folio, checkedInBooking, svc, 2));

        checkedInBooking.BookingStatus = BookingStatus.Confirmed;
        Should.NotThrow(() => _service.ValidateCanAddServiceCharge(folio, checkedInBooking, svc, 1));

        checkedInBooking.BookingStatus = BookingStatus.Completed;
        Should.Throw<BusinessException>(() => _service.ValidateCanAddServiceCharge(folio, checkedInBooking, svc, 1))
            .Code.ShouldBe("BookingHotel:FolioAddChargeInvalidBookingStatus");
    }

    [Fact]
    public void BalanceAndOverpaid_Should_Compute_Accurately_After_Void()
    {
        FolioDomainService.CalculateBalanceDue(2150000m, 2000000m).ShouldBe(150000m);
        FolioDomainService.CalculateOverpaidAmount(2150000m, 2000000m).ShouldBe(0m);

        // Customer paid 2,150,000 then a 80,000 item was voided -> GrandTotal = 2,070,000
        FolioDomainService.CalculateBalanceDue(2070000m, 2150000m).ShouldBe(0m);
        FolioDomainService.CalculateOverpaidAmount(2070000m, 2150000m).ShouldBe(80000m);
    }

    [Fact]
    public void ResolveFolioStatus_Should_Settle_Completed_ZeroBalance_And_Keep_Open_When_Outstanding()
    {
        var now = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
        DateTime? settledAt = null;

        _service.ResolveFolioStatus(BookingStatus.Completed, 100000m, now, ref settledAt).ShouldBe(FolioStatus.Open);
        settledAt.ShouldBeNull();

        _service.ResolveFolioStatus(BookingStatus.Completed, 0m, now, ref settledAt).ShouldBe(FolioStatus.Settled);
        settledAt.ShouldBe(now);

        _service.ResolveFolioStatus(BookingStatus.Cancelled, 0m, now, ref settledAt).ShouldBe(FolioStatus.Void);
    }
}
