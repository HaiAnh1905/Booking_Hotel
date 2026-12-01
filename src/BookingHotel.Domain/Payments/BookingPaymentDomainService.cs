using System;
using System.Collections.Generic;
using System.Linq;
using BookingHotel.Bookings;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Payments;

public sealed class BookingPaymentSummary
{
    public decimal TotalAmount { get; init; }
    public decimal TotalSucceededAmount { get; init; }
    public decimal TotalRefundedAmount { get; init; }
    public decimal TotalPaidAmount { get; init; }
    public decimal OutstandingAmount { get; init; }
    public PaymentStatus DerivedPaymentStatus { get; init; }
}

public class BookingPaymentDomainService : DomainService
{
    public BookingPaymentSummary CalculatePaymentSummary(
        decimal totalAmount,
        IEnumerable<PaymentTransaction>? transactions)
    {
        var normalizedTotal = Math.Max(0m, totalAmount);
        var list = transactions?.ToList() ?? new List<PaymentTransaction>();

        var succeededSum = list
            .Where(t => t.Status == PaymentTransactionStatus.Succeeded)
            .Sum(t => t.Amount);

        var refundedSum = list
            .Where(t => t.Status == PaymentTransactionStatus.Refunded)
            .Sum(t => t.Amount);

        var totalPaid = Math.Max(0m, succeededSum - refundedSum);
        var outstanding = Math.Max(0m, normalizedTotal - totalPaid);

        PaymentStatus derivedStatus;
        if (totalPaid <= 0m)
        {
            derivedStatus = PaymentStatus.Unpaid;
        }
        else if (totalPaid >= normalizedTotal && normalizedTotal > 0m)
        {
            derivedStatus = PaymentStatus.Paid;
        }
        else
        {
            derivedStatus = PaymentStatus.PartiallyPaid;
        }

        return new BookingPaymentSummary
        {
            TotalAmount = normalizedTotal,
            TotalSucceededAmount = succeededSum,
            TotalRefundedAmount = refundedSum,
            TotalPaidAmount = totalPaid,
            OutstandingAmount = outstanding,
            DerivedPaymentStatus = derivedStatus
        };
    }

    public decimal ResolvePayableAmount(
        Booking booking,
        IEnumerable<PaymentTransaction>? transactions = null)
    {
        Check.NotNull(booking, nameof(booking));

        var summary = CalculatePaymentSummary(booking.TotalAmount, transactions);
        if (summary.OutstandingAmount <= 0m)
        {
            throw new BusinessException("BookingHotel:BookingAlreadyPaid");
        }

        // Initial deposit payment (before any payment has succeeded and before check-in)
        if (summary.TotalPaidAmount <= 0m &&
            booking.PaymentPolicy == BookingPaymentPolicy.PayDeposit &&
            (booking.BookingStatus == BookingStatus.PendingPayment || booking.BookingStatus == BookingStatus.Confirmed) &&
            booking.ExpectedPaymentAmount > 0m &&
            booking.ExpectedPaymentAmount < booking.TotalAmount)
        {
            return booking.ExpectedPaymentAmount;
        }

        return summary.OutstandingAmount;
    }

    public decimal ResolveManualSettlementAmount(
        Booking booking,
        IEnumerable<PaymentTransaction>? transactions,
        decimal? requestedAmount = null)
    {
        Check.NotNull(booking, nameof(booking));

        var summary = CalculatePaymentSummary(booking.TotalAmount, transactions);
        if (summary.OutstandingAmount <= 0m)
        {
            throw new BusinessException("BookingHotel:BookingAlreadyPaid");
        }

        if (!requestedAmount.HasValue)
        {
            return summary.OutstandingAmount;
        }

        if (requestedAmount.Value <= 0m)
        {
            throw new BusinessException("BookingHotel:PaymentAmountInvalid");
        }

        if (requestedAmount.Value > summary.OutstandingAmount + 0.01m)
        {
            throw new BusinessException("BookingHotel:PaymentAmountExceedsOutstanding")
                .WithData("OutstandingAmount", summary.OutstandingAmount);
        }

        return Math.Min(requestedAmount.Value, summary.OutstandingAmount);
    }

    public void ValidateCanInitiateOnlinePayment(
        Booking booking,
        IEnumerable<PaymentTransaction>? transactions = null)
    {
        Check.NotNull(booking, nameof(booking));

        var summary = CalculatePaymentSummary(booking.TotalAmount, transactions);
        if (summary.OutstandingAmount <= 0m || booking.PaymentStatus == PaymentStatus.Paid && summary.OutstandingAmount <= 0m)
        {
            throw new BusinessException("BookingHotel:BookingAlreadyPaid");
        }

        // Q3: Allow online payment for PendingPayment, Confirmed, CheckedIn, and Completed (with outstanding balance)
        if (booking.BookingStatus != BookingStatus.PendingPayment &&
            booking.BookingStatus != BookingStatus.Confirmed &&
            booking.BookingStatus != BookingStatus.CheckedIn &&
            booking.BookingStatus != BookingStatus.Completed)
        {
            throw new BusinessException("BookingHotel:BookingNotEligibleForOnlinePayment")
                .WithData("CurrentStatus", booking.BookingStatus.ToString());
        }
    }

    public void ValidateCanMarkPaidManually(
        Booking booking,
        PaymentMethod method,
        IEnumerable<PaymentTransaction>? transactions = null,
        decimal? requestedAmount = null)
    {
        Check.NotNull(booking, nameof(booking));

        var summary = CalculatePaymentSummary(booking.TotalAmount, transactions);
        if (summary.OutstandingAmount <= 0m)
        {
            throw new BusinessException("BookingHotel:BookingAlreadyPaid");
        }

        if (booking.BookingStatus != BookingStatus.PendingPayment &&
            booking.BookingStatus != BookingStatus.Confirmed &&
            booking.BookingStatus != BookingStatus.CheckedIn &&
            booking.BookingStatus != BookingStatus.Completed)
        {
            throw new BusinessException("BookingHotel:FrontdeskInvalidBookingTransition")
                .WithData("CurrentStatus", booking.BookingStatus.ToString())
                .WithData("Action", "MarkPaid");
        }

        if (method != PaymentMethod.Cash &&
            method != PaymentMethod.BankTransfer &&
            method != PaymentMethod.CardPos)
        {
            throw new BusinessException("BookingHotel:PaymentMethodInvalid");
        }

        if (requestedAmount.HasValue)
        {
            if (requestedAmount.Value <= 0m)
            {
                throw new BusinessException("BookingHotel:PaymentAmountInvalid");
            }

            if (requestedAmount.Value > summary.OutstandingAmount + 0.01m)
            {
                throw new BusinessException("BookingHotel:PaymentAmountExceedsOutstanding")
                    .WithData("OutstandingAmount", summary.OutstandingAmount);
            }
        }
    }

    public string GenerateTransactionCode(DateTime nowUtc)
    {
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        return $"PAY-{nowUtc:yyyyMMdd}-{suffix}";
    }

    public BookingPaymentSummary ApplyOnlinePaymentSuccess(
        Booking booking,
        PaymentTransaction transaction,
        decimal verifiedAmount,
        DateTime paidAtUtc,
        string? gatewayTransactionNo,
        string? responseCode,
        string? bankCode,
        IEnumerable<PaymentTransaction>? allBookingTransactions = null)
    {
        Check.NotNull(booking, nameof(booking));
        Check.NotNull(transaction, nameof(transaction));

        var txList = allBookingTransactions?.ToList() ?? new List<PaymentTransaction>();
        if (!txList.Any(t => t.Id == transaction.Id))
        {
            txList.Add(transaction);
        }

        // Idempotent: if this transaction already succeeded, do not re-apply
        if (transaction.Status == PaymentTransactionStatus.Succeeded)
        {
            return CalculatePaymentSummary(booking.TotalAmount, txList);
        }

        if (Math.Abs(transaction.Amount - verifiedAmount) > 0.01m)
        {
            transaction.MarkFailed(responseCode ?? "04", "Verified amount mismatch");
            throw new BusinessException("BookingHotel:PaymentAmountMismatch");
        }

        transaction.MarkSucceeded(
            paidAt: paidAtUtc,
            gatewayTransactionNo: gatewayTransactionNo,
            gatewayResponseCode: responseCode ?? "00",
            gatewayBankCode: bankCode);

        var summary = CalculatePaymentSummary(booking.TotalAmount, txList);
        booking.PaymentStatus = summary.DerivedPaymentStatus;

        if (booking.BookingStatus == BookingStatus.PendingPayment)
        {
            booking.BookingStatus = BookingStatus.Confirmed;
        }

        CancelOtherPendingTransactions(transaction.Id, txList, "Superseded by succeeded payment");
        return summary;
    }

    public void ApplyOnlinePaymentFailure(
        PaymentTransaction transaction,
        string? responseCode,
        bool isUserCancelled,
        string? notes = null)
    {
        Check.NotNull(transaction, nameof(transaction));

        if (transaction.Status == PaymentTransactionStatus.Succeeded)
        {
            return;
        }

        if (isUserCancelled)
        {
            transaction.MarkCancelled(responseCode ?? "24", notes ?? "Cancelled by customer");
        }
        else
        {
            transaction.MarkFailed(responseCode ?? "99", notes ?? "Payment failed");
        }
    }

    public BookingPaymentSummary ApplyFrontdeskManualPayment(
        Booking booking,
        PaymentTransaction transaction,
        DateTime paidAtUtc,
        string? referenceCode,
        string? notes,
        Guid? processedByUserId,
        string? processedByUserName,
        IEnumerable<PaymentTransaction>? allBookingTransactions = null)
    {
        Check.NotNull(booking, nameof(booking));
        Check.NotNull(transaction, nameof(transaction));

        var txList = allBookingTransactions?.ToList() ?? new List<PaymentTransaction>();
        if (!txList.Any(t => t.Id == transaction.Id))
        {
            txList.Add(transaction);
        }

        transaction.MarkSucceeded(
            paidAt: paidAtUtc,
            gatewayResponseCode: "MANUAL",
            referenceCode: referenceCode,
            notes: notes,
            processedByUserId: processedByUserId,
            processedByUserName: processedByUserName);

        var summary = CalculatePaymentSummary(booking.TotalAmount, txList);
        booking.PaymentStatus = summary.DerivedPaymentStatus;

        if (booking.BookingStatus == BookingStatus.PendingPayment)
        {
            booking.BookingStatus = BookingStatus.Confirmed;
        }

        // Only cancel other pending online attempts if balance is now fully settled
        if (summary.OutstandingAmount <= 0m)
        {
            CancelOtherPendingTransactions(transaction.Id, txList, "Superseded by frontdesk manual settlement");
        }

        return summary;
    }

    public void CancelPendingTransactionsForBooking(
        IEnumerable<PaymentTransaction> pendingTransactions,
        string reason)
    {
        if (pendingTransactions == null)
        {
            return;
        }

        foreach (var tx in pendingTransactions)
        {
            if (tx.Status == PaymentTransactionStatus.Pending)
            {
                tx.MarkCancelled("BOOKING_CANCELLED", reason);
            }
        }
    }

    private static void CancelOtherPendingTransactions(
        Guid succeededTransactionId,
        IEnumerable<PaymentTransaction>? transactions,
        string reason)
    {
        if (transactions == null)
        {
            return;
        }

        foreach (var tx in transactions)
        {
            if (tx.Id != succeededTransactionId && tx.Status == PaymentTransactionStatus.Pending)
            {
                tx.MarkCancelled("SUPERSEDED", reason);
            }
        }
    }
}
