using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BookingHotel.Payments;

public class BookingPaymentTransactionDto
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public string TransactionCode { get; set; } = string.Empty;
    public PaymentChannel Channel { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "VND";
    public PaymentTransactionStatus Status { get; set; }
    public string? GatewayTransactionNo { get; set; }
    public string? GatewayResponseCode { get; set; }
    public string? GatewayBankCode { get; set; }
    public string? ReferenceCode { get; set; }
    public string? Notes { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? ProcessedByUserName { get; set; }
    public DateTime CreationTime { get; set; }
}

public class InitiateBookingPaymentDto
{
    [Required]
    public Guid BookingId { get; set; }

    [StringLength(64)]
    public string? BankCode { get; set; }
}

public class InitiateBookingPaymentResultDto
{
    public Guid TransactionId { get; set; }
    public string TransactionCode { get; set; } = string.Empty;
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "VND";
    public string ProviderMode { get; set; } = "Simulated";
    public string PaymentUrl { get; set; } = string.Empty;
}

public class CompleteSimulatedPaymentDto
{
    [Required]
    [StringLength(64)]
    public string TransactionCode { get; set; } = string.Empty;

    [Required]
    [StringLength(256)]
    public string Signature { get; set; } = string.Empty;

    [Required]
    [StringLength(32)]
    public string Outcome { get; set; } = "Success";

    [StringLength(64)]
    public string? BankCode { get; set; }
}

public class CompleteSimulatedPaymentResultDto
{
    public string ReturnUrl { get; set; } = string.Empty;
}

public class VerifyPaymentReturnDto
{
    [Required]
    public Dictionary<string, string> QueryParameters { get; set; } = new();
}

public class VerifyPaymentReturnResultDto
{
    public bool IsSuccess { get; set; }
    public bool IsSignatureValid { get; set; }
    public string TransactionCode { get; set; } = string.Empty;
    public Guid? BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "VND";
    public PaymentTransactionStatus TransactionStatus { get; set; }
    public int BookingStatus { get; set; }
    public int PaymentStatus { get; set; }
    public string? ResponseCode { get; set; }
    public string? GatewayTransactionNo { get; set; }
    public string? BankCode { get; set; }
    public DateTime? PaidAt { get; set; }
    public string MessageKey { get; set; } = string.Empty;
}

public class VnPayIpnResponseDto
{
    public string RspCode { get; set; } = "99";
    public string Message { get; set; } = "Unknown error";
}
