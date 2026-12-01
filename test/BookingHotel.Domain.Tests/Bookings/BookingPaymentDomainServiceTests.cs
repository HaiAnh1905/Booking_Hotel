using System;
using System.Collections.Generic;
using BookingHotel.Payments;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Bookings;

public class BookingPaymentDomainServiceTests
{
    private readonly BookingPaymentDomainService _paymentService = new();
    private readonly FrontdeskStayDomainService _stayService = new();

    private static Booking CreateBooking(
        BookingStatus status = BookingStatus.PendingPayment,
        PaymentStatus paymentStatus = PaymentStatus.Unpaid,
        BookingPaymentPolicy policy = BookingPaymentPolicy.PayOnline,
        decimal totalAmount = 1_000_000m,
        decimal expectedAmount = 1_000_000m,
        decimal depositAmount = 0m)
    {
        return new Booking(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BH-20261126-TEST01",
            "Nguyen Van A",
            "0981190805",
            "guest@example.com",
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 3),
            totalAmount,
            depositAmount,
            status,
            paymentStatus)
        {
            PaymentPolicy = policy,
            ExpectedPaymentAmount = expectedAmount
        };
    }

    private static PaymentTransaction CreatePendingTx(Booking booking, decimal amount)
    {
        return new PaymentTransaction(
            Guid.NewGuid(),
            booking.TenantId,
            booking.Id,
            booking.HotelId,
            "PAY-20261126-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            PaymentChannel.OnlineGateway,
            PaymentMethod.SimulatedOnline,
            amount);
    }

    private static PaymentTransaction CreateSucceededTx(Booking booking, decimal amount)
    {
        var tx = CreatePendingTx(booking, amount);
        tx.MarkSucceeded(DateTime.UtcNow, "GW1", "00", "NCB");
        return tx;
    }

    [Fact]
    public void CalculatePaymentSummary_ComputesStrictlyFromSucceededMinusRefunded_IgnoringDepositAmount()
    {
        var booking = CreateBooking(totalAmount: 1_500_000m, depositAmount: 999_999m);
        var tx1 = CreateSucceededTx(booking, 1_000_000m);
        var txRefund = new PaymentTransaction(
            Guid.NewGuid(), booking.TenantId, booking.Id, booking.HotelId,
            "REF-001", PaymentChannel.FrontdeskManual, PaymentMethod.Cash, 200_000m,
            status: PaymentTransactionStatus.Refunded);
        var txFailed = CreatePendingTx(booking, 500_000m);
        txFailed.MarkFailed("99", "Failed");

        var summary = _paymentService.CalculatePaymentSummary(booking.TotalAmount, new[] { tx1, txRefund, txFailed });

        summary.TotalPaidAmount.ShouldBe(800_000m);
        summary.OutstandingAmount.ShouldBe(700_000m);
        summary.DerivedPaymentStatus.ShouldBe(PaymentStatus.PartiallyPaid);
    }

    [Fact]
    public void ApplyOnlinePaymentSuccess_FullPayment_MarksPaidAndConfirmed()
    {
        var booking = CreateBooking(BookingStatus.PendingPayment, PaymentStatus.Unpaid, BookingPaymentPolicy.PayOnline, 900_000m, 900_000m);
        var tx = CreatePendingTx(booking, 900_000m);
        var otherPending = CreatePendingTx(booking, 900_000m);

        var summary = _paymentService.ApplyOnlinePaymentSuccess(
            booking, tx, 900_000m, DateTime.UtcNow, "VNP123", "00", "VNPAYQR",
            new[] { tx, otherPending });

        tx.Status.ShouldBe(PaymentTransactionStatus.Succeeded);
        tx.PaidAt.ShouldNotBeNull();
        booking.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        booking.BookingStatus.ShouldBe(BookingStatus.Confirmed);
        summary.TotalPaidAmount.ShouldBe(900_000m);
        summary.OutstandingAmount.ShouldBe(0m);
        otherPending.Status.ShouldBe(PaymentTransactionStatus.Cancelled);
    }

    [Fact]
    public void ApplyOnlinePaymentSuccess_DepositPolicy_MarksPartiallyPaidAndConfirmed()
    {
        var booking = CreateBooking(BookingStatus.PendingPayment, PaymentStatus.Unpaid, BookingPaymentPolicy.PayDeposit, 1_000_000m, 300_000m);
        var tx = CreatePendingTx(booking, 300_000m);

        var summary = _paymentService.ApplyOnlinePaymentSuccess(booking, tx, 300_000m, DateTime.UtcNow, "VNP456", "00", "NCB");

        booking.PaymentStatus.ShouldBe(PaymentStatus.PartiallyPaid);
        booking.BookingStatus.ShouldBe(BookingStatus.Confirmed);
        summary.TotalPaidAmount.ShouldBe(300_000m);
        summary.OutstandingAmount.ShouldBe(700_000m);
    }

    [Fact]
    public void ApplyOnlinePaymentSuccess_IsIdempotentWhenCalledTwice()
    {
        var booking = CreateBooking(BookingStatus.PendingPayment, PaymentStatus.Unpaid, BookingPaymentPolicy.PayOnline, 500_000m, 500_000m);
        var tx = CreatePendingTx(booking, 500_000m);
        var paidTime = new DateTime(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

        _paymentService.ApplyOnlinePaymentSuccess(booking, tx, 500_000m, paidTime, "VNP789", "00", "NCB");
        var summary = _paymentService.ApplyOnlinePaymentSuccess(booking, tx, 500_000m, paidTime.AddMinutes(5), "VNP789", "00", "NCB");

        booking.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        booking.BookingStatus.ShouldBe(BookingStatus.Confirmed);
        summary.TotalPaidAmount.ShouldBe(500_000m);
        tx.PaidAt.ShouldBe(paidTime);
    }

    [Fact]
    public void ApplyOnlinePaymentSuccess_AmountMismatch_ThrowsAndMarksFailed()
    {
        var booking = CreateBooking(BookingStatus.PendingPayment, PaymentStatus.Unpaid, BookingPaymentPolicy.PayOnline, 800_000m, 800_000m);
        var tx = CreatePendingTx(booking, 800_000m);

        var ex = Should.Throw<BusinessException>(() =>
            _paymentService.ApplyOnlinePaymentSuccess(booking, tx, 400_000m, DateTime.UtcNow, "VNPBAD", "00", "NCB"));

        ex.Code.ShouldBe("BookingHotel:PaymentAmountMismatch");
        tx.Status.ShouldBe(PaymentTransactionStatus.Failed);
        booking.PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
        booking.BookingStatus.ShouldBe(BookingStatus.PendingPayment);
    }

    [Fact]
    public void ApplyFrontdeskManualPayment_PartialAndFinalPayments_UpdatesStatusAccurately()
    {
        // Guest paid 1,000,000 initially, then extended +1,000,000 -> Total 2,000,000, Outstanding 1,000,000
        var booking = CreateBooking(BookingStatus.CheckedIn, PaymentStatus.PartiallyPaid, BookingPaymentPolicy.PayAtHotel, 2_000_000m, 2_000_000m);
        var initialTx = CreateSucceededTx(booking, 1_000_000m);

        // Overpayment rejected
        Should.Throw<BusinessException>(() =>
            _paymentService.ValidateCanMarkPaidManually(booking, PaymentMethod.Cash, new[] { initialTx }, requestedAmount: 1_200_000m))
            .Code.ShouldBe("BookingHotel:PaymentAmountExceedsOutstanding");

        // Partial payment 400,000 -> still PartiallyPaid, Outstanding 600,000
        var partialAmount = _paymentService.ResolveManualSettlementAmount(booking, new[] { initialTx }, requestedAmount: 400_000m);
        partialAmount.ShouldBe(400_000m);
        var partialTx = new PaymentTransaction(
            Guid.NewGuid(), booking.TenantId, booking.Id, booking.HotelId,
            "PAY-PART-1", PaymentChannel.FrontdeskManual, PaymentMethod.Cash, partialAmount);

        var summary1 = _paymentService.ApplyFrontdeskManualPayment(
            booking, partialTx, DateTime.UtcNow, null, "Thu đợt 1",
            Guid.NewGuid(), "Lễ tân 1", new[] { initialTx });

        booking.PaymentStatus.ShouldBe(PaymentStatus.PartiallyPaid);
        summary1.TotalPaidAmount.ShouldBe(1_400_000m);
        summary1.OutstandingAmount.ShouldBe(600_000m);

        // Final payment (null requestedAmount -> settles full remaining 600,000) -> Paid
        var finalAmount = _paymentService.ResolveManualSettlementAmount(booking, new[] { initialTx, partialTx }, requestedAmount: null);
        finalAmount.ShouldBe(600_000m);
        var finalTx = new PaymentTransaction(
            Guid.NewGuid(), booking.TenantId, booking.Id, booking.HotelId,
            "PAY-FINAL-2", PaymentChannel.FrontdeskManual, PaymentMethod.CardPos, finalAmount);

        var summary2 = _paymentService.ApplyFrontdeskManualPayment(
            booking, finalTx, DateTime.UtcNow, "POS-123", "Tất toán",
            Guid.NewGuid(), "Lễ tân 1", new[] { initialTx, partialTx });

        booking.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        summary2.TotalPaidAmount.ShouldBe(2_000_000m);
        summary2.OutstandingAmount.ShouldBe(0m);
    }

    [Fact]
    public void ValidateCanInitiateOnlinePayment_AllowsCheckedInAndCompletedWithOutstandingBalance()
    {
        var checkedIn = CreateBooking(BookingStatus.CheckedIn, PaymentStatus.PartiallyPaid, BookingPaymentPolicy.PayAtHotel, 1_500_000m, 1_500_000m);
        var paid1 = CreateSucceededTx(checkedIn, 1_000_000m);

        Should.NotThrow(() => _paymentService.ValidateCanInitiateOnlinePayment(checkedIn, new[] { paid1 }));
        _paymentService.ResolvePayableAmount(checkedIn, new[] { paid1 }).ShouldBe(500_000m);

        // Q3: Completed booking checked out with outstanding balance can still be settled online!
        var completedWithDebt = CreateBooking(BookingStatus.Completed, PaymentStatus.PartiallyPaid, BookingPaymentPolicy.PayAtHotel, 1_500_000m, 1_500_000m);
        var paid2 = CreateSucceededTx(completedWithDebt, 1_000_000m);
        Should.NotThrow(() => _paymentService.ValidateCanInitiateOnlinePayment(completedWithDebt, new[] { paid2 }));
        _paymentService.ResolvePayableAmount(completedWithDebt, new[] { paid2 }).ShouldBe(500_000m);
    }

    [Fact]
    public void ValidateCanInitiateOnlinePayment_WhenAlreadyPaid_Throws()
    {
        var booking = CreateBooking(BookingStatus.Confirmed, PaymentStatus.Paid, totalAmount: 1_000_000m);
        var paidTx = CreateSucceededTx(booking, 1_000_000m);

        var ex = Should.Throw<BusinessException>(() => _paymentService.ValidateCanInitiateOnlinePayment(booking, new[] { paidTx }));
        ex.Code.ShouldBe("BookingHotel:BookingAlreadyPaid");
    }

    [Fact]
    public void FrontdeskValidateCanCancel_PendingPayment_SucceedsAndCancelsPendingTransactions()
    {
        var booking = CreateBooking(BookingStatus.PendingPayment, PaymentStatus.Unpaid);
        var pendingTx = CreatePendingTx(booking, 1_000_000m);

        var reason = _stayService.ValidateCanCancel(booking, "Khach qua han thanh toan");
        reason.ShouldBe("Khach qua han thanh toan");

        _paymentService.CancelPendingTransactionsForBooking(new List<PaymentTransaction> { pendingTx }, reason);
        pendingTx.Status.ShouldBe(PaymentTransactionStatus.Cancelled);
    }
}
