using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Payments;

public class PaymentTransaction : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid BookingId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual string TransactionCode { get; set; } = string.Empty;

    public virtual PaymentChannel Channel { get; set; }

    public virtual PaymentMethod Method { get; set; }

    public virtual decimal Amount { get; set; }

    public virtual string Currency { get; set; } = "VND";

    public virtual PaymentTransactionStatus Status { get; set; } = PaymentTransactionStatus.Pending;

    public virtual string? GatewayTransactionNo { get; set; }

    public virtual string? GatewayResponseCode { get; set; }

    public virtual string? GatewayBankCode { get; set; }

    public virtual string? ReferenceCode { get; set; }

    public virtual string? Notes { get; set; }

    public virtual DateTime? PaidAt { get; set; }

    public virtual Guid? ProcessedByUserId { get; set; }

    public virtual string? ProcessedByUserName { get; set; }

    protected PaymentTransaction()
    {
    }

    public PaymentTransaction(
        Guid id,
        Guid? tenantId,
        Guid bookingId,
        Guid hotelId,
        string transactionCode,
        PaymentChannel channel,
        PaymentMethod method,
        decimal amount,
        string currency = "VND",
        PaymentTransactionStatus status = PaymentTransactionStatus.Pending)
        : base(id)
    {
        TenantId = tenantId;
        BookingId = bookingId;
        HotelId = hotelId;
        TransactionCode = Check.NotNullOrWhiteSpace(transactionCode, nameof(transactionCode), 64);
        Channel = channel;
        Method = method;
        Amount = amount;
        Currency = string.IsNullOrWhiteSpace(currency) ? "VND" : currency.Trim().ToUpperInvariant();
        Status = status;
    }

    public void MarkSucceeded(
        DateTime paidAt,
        string? gatewayTransactionNo = null,
        string? gatewayResponseCode = null,
        string? gatewayBankCode = null,
        string? referenceCode = null,
        string? notes = null,
        Guid? processedByUserId = null,
        string? processedByUserName = null)
    {
        Status = PaymentTransactionStatus.Succeeded;
        PaidAt = paidAt;
        if (!string.IsNullOrWhiteSpace(gatewayTransactionNo))
        {
            GatewayTransactionNo = gatewayTransactionNo.Trim();
        }
        if (!string.IsNullOrWhiteSpace(gatewayResponseCode))
        {
            GatewayResponseCode = gatewayResponseCode.Trim();
        }
        if (!string.IsNullOrWhiteSpace(gatewayBankCode))
        {
            GatewayBankCode = gatewayBankCode.Trim();
        }
        if (!string.IsNullOrWhiteSpace(referenceCode))
        {
            ReferenceCode = referenceCode.Trim();
        }
        if (!string.IsNullOrWhiteSpace(notes))
        {
            Notes = notes.Trim();
        }
        if (processedByUserId.HasValue)
        {
            ProcessedByUserId = processedByUserId;
        }
        if (!string.IsNullOrWhiteSpace(processedByUserName))
        {
            ProcessedByUserName = processedByUserName.Trim();
        }
    }

    public void MarkFailed(string? responseCode = null, string? notes = null)
    {
        Status = PaymentTransactionStatus.Failed;
        if (!string.IsNullOrWhiteSpace(responseCode))
        {
            GatewayResponseCode = responseCode.Trim();
        }
        if (!string.IsNullOrWhiteSpace(notes))
        {
            Notes = notes.Trim();
        }
    }

    public void MarkCancelled(string? responseCode = null, string? notes = null)
    {
        Status = PaymentTransactionStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(responseCode))
        {
            GatewayResponseCode = responseCode.Trim();
        }
        if (!string.IsNullOrWhiteSpace(notes))
        {
            Notes = notes.Trim();
        }
    }
}
