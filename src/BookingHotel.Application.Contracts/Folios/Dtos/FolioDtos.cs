using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BookingHotel.Bookings;
using BookingHotel.Payments;

namespace BookingHotel.Folios.Dtos;

public class HotelExtraServiceDto
{
    public Guid Id { get; set; }
    public Guid HotelId { get; set; }
    public string NameVi { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public ExtraServiceCategory Category { get; set; }
    public string UnitVi { get; set; } = string.Empty;
    public string UnitEn { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

public class CreateUpdateHotelExtraServiceDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    [StringLength(160)]
    public string NameVi { get; set; } = string.Empty;

    [Required]
    [StringLength(160)]
    public string NameEn { get; set; } = string.Empty;

    [Required]
    public ExtraServiceCategory Category { get; set; }

    [Required]
    [StringLength(40)]
    public string UnitVi { get; set; } = string.Empty;

    [Required]
    [StringLength(40)]
    public string UnitEn { get; set; } = string.Empty;

    [Range(0, 1000000000)]
    public decimal UnitPrice { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}

public class GetManagerExtraServicesInput
{
    [Required]
    public Guid HotelId { get; set; }
    public ExtraServiceCategory? Category { get; set; }
    public bool? IsActive { get; set; }
    public string? Keyword { get; set; }
}

public class GetFrontdeskFoliosInput
{
    [Required]
    public Guid HotelId { get; set; }
    public FolioStatus? Status { get; set; }
    public bool OnlyWithBalance { get; set; }
    public string? Keyword { get; set; }

    [Range(0, int.MaxValue)]
    public int SkipCount { get; set; } = 0;

    [Range(1, 100)]
    public int MaxResultCount { get; set; } = 20;
}

public class FrontdeskFolioListItemDto
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public string FolioNumber { get; set; } = string.Empty;
    public string BookingCode { get; set; } = string.Empty;
    public string GuestFullName { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public string? AssignedRoomNumbers { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public BookingStatus BookingStatus { get; set; }
    public FolioStatus Status { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidTotal { get; set; }
    public decimal BalanceDue { get; set; }
    public decimal OverpaidAmount { get; set; }
    public DateTime? SettledAt { get; set; }
    public DateTime CreationTime { get; set; }
}

public class FolioLineItemDto
{
    public Guid Id { get; set; }
    public FolioLineItemType ItemType { get; set; }
    public Guid? ExtraServiceId { get; set; }
    public ExtraServiceCategory? ExtraServiceCategory { get; set; }
    public string DescriptionVi { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public DateTime ServiceDate { get; set; }
    public string? InternalNotes { get; set; }
    public bool IsVoided { get; set; }
    public string? VoidReason { get; set; }
    public DateTime? VoidedAt { get; set; }
    public Guid? ApprovalTicketId { get; set; }
    public DateTime CreationTime { get; set; }
}

public class FolioPaymentItemDto
{
    public Guid Id { get; set; }
    public string TransactionCode { get; set; } = string.Empty;
    public PaymentChannel Channel { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public PaymentTransactionStatus Status { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreationTime { get; set; }
    public string? ReferenceCode { get; set; }
    public string? Notes { get; set; }
}

public class FolioPendingApprovalDto
{
    public Guid Id { get; set; }
    public int TicketType { get; set; }
    public Guid? FolioLineItemId { get; set; }
    public decimal? Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string RequestedByStaffName { get; set; } = string.Empty;
    public DateTime CreationTime { get; set; }
}

public class FrontdeskFolioDetailDto : FrontdeskFolioListItemDto
{
    public string HotelName { get; set; } = string.Empty;
    public string HotelAddress { get; set; } = string.Empty;
    public string HotelPhone { get; set; } = string.Empty;
    public string HotelEmail { get; set; } = string.Empty;
    public string GuestEmail { get; set; } = string.Empty;
    public string RoomTypeName { get; set; } = string.Empty;
    public decimal RoomChargesTotal { get; set; }
    public decimal ServiceChargesTotal { get; set; }
    public decimal FeeChargesTotal { get; set; }
    public decimal AdjustmentTotal { get; set; }
    public bool CanAddServiceCharge { get; set; }
    public List<FolioLineItemDto> LineItems { get; set; } = new();
    public List<FolioPaymentItemDto> Payments { get; set; } = new();
    public List<FolioPendingApprovalDto> PendingApprovals { get; set; } = new();
}

public class AddFolioServiceChargeDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid ExtraServiceId { get; set; }

    [Range(1, 99)]
    public int Quantity { get; set; } = 1;

    public DateTime? ServiceDate { get; set; }

    [StringLength(500)]
    public string? InternalNotes { get; set; }
}

public class VoidFolioLineItemDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    [StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class RequestFolioAdjustmentDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Range(1000, 1000000000)]
    public decimal Amount { get; set; }

    [Required]
    [StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class SettleFolioPaymentDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public PaymentMethod Method { get; set; }

    public decimal? Amount { get; set; }

    [StringLength(128)]
    public string? ReferenceCode { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}

public class RecordFolioRefundDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public PaymentMethod Method { get; set; }

    [Range(1000, 1000000000)]
    public decimal Amount { get; set; }

    [StringLength(128)]
    public string? ReferenceCode { get; set; }

    [Required]
    [StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class FolioActionResultDto
{
    public bool RequiresApproval { get; set; }
    public Guid? ApprovalTicketId { get; set; }
    public FrontdeskFolioDetailDto Folio { get; set; } = new();
}
