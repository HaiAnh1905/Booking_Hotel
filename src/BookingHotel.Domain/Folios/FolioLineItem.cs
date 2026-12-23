using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Folios;

/// <summary>
/// Immutable accounting ledger entry belonging to a Folio.
/// Never hard-deleted or soft-deleted; corrections use MarkVoided or negative ManualAdjustment.
/// </summary>
public class FolioLineItem : CreationAuditedEntity<Guid>, IMultiTenant
{
    public const int MaxDescriptionLength = 256;
    public const int MaxNotesLength = 500;

    public Guid? TenantId { get; set; }
    public Guid HotelId { get; private set; }
    public Guid FolioId { get; private set; }
    public FolioLineItemType ItemType { get; private set; }
    public Guid? ExtraServiceId { get; private set; }
    public ExtraServiceCategory? ExtraServiceCategory { get; private set; }
    public Guid? SourceReferenceId { get; private set; }
    public string DescriptionVi { get; private set; } = string.Empty;
    public string DescriptionEn { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Amount { get; private set; }
    public DateTime ServiceDate { get; private set; }
    public string? InternalNotes { get; private set; }
    public bool IsVoided { get; private set; }
    public string? VoidReason { get; private set; }
    public DateTime? VoidedAt { get; private set; }
    public Guid? VoidedByUserId { get; private set; }
    public Guid? ApprovalTicketId { get; private set; }

    protected FolioLineItem()
    {
    }

    public FolioLineItem(
        Guid id,
        Guid? tenantId,
        Guid hotelId,
        Guid folioId,
        FolioLineItemType itemType,
        string descriptionVi,
        string descriptionEn,
        int quantity,
        decimal unitPrice,
        decimal amount,
        DateTime serviceDate,
        Guid? extraServiceId = null,
        ExtraServiceCategory? extraServiceCategory = null,
        Guid? sourceReferenceId = null,
        string? internalNotes = null,
        Guid? approvalTicketId = null)
        : base(id)
    {
        if (quantity < 1)
        {
            throw new BusinessException("BookingHotel:InvalidFolioQuantity");
        }

        TenantId = tenantId;
        HotelId = hotelId;
        FolioId = folioId;
        ItemType = itemType;
        DescriptionVi = Check.NotNullOrWhiteSpace(descriptionVi, nameof(descriptionVi), MaxDescriptionLength).Trim();
        DescriptionEn = Check.NotNullOrWhiteSpace(descriptionEn, nameof(descriptionEn), MaxDescriptionLength).Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
        Amount = amount;
        ServiceDate = serviceDate;
        ExtraServiceId = extraServiceId;
        ExtraServiceCategory = extraServiceCategory;
        SourceReferenceId = sourceReferenceId;
        InternalNotes = string.IsNullOrWhiteSpace(internalNotes)
            ? null
            : Check.Length(internalNotes.Trim(), nameof(internalNotes), MaxNotesLength);
        ApprovalTicketId = approvalTicketId;
        IsVoided = false;
    }

    public void UpdateAmountForAutoSync(decimal newUnitPrice, decimal newAmount, string? newDescriptionVi = null, string? newDescriptionEn = null)
    {
        UnitPrice = newUnitPrice;
        Amount = newAmount;
        if (!string.IsNullOrWhiteSpace(newDescriptionVi))
        {
            DescriptionVi = Check.Length(newDescriptionVi.Trim(), nameof(newDescriptionVi), MaxDescriptionLength) ?? DescriptionVi;
        }
        if (!string.IsNullOrWhiteSpace(newDescriptionEn))
        {
            DescriptionEn = Check.Length(newDescriptionEn.Trim(), nameof(newDescriptionEn), MaxDescriptionLength) ?? DescriptionEn;
        }
    }

    public void MarkVoided(string reason, Guid? voidedByUserId, DateTime utcNow, Guid? approvalTicketId = null)
    {
        if (IsVoided)
        {
            throw new BusinessException("BookingHotel:FolioLineItemAlreadyVoided");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new BusinessException("BookingHotel:FolioVoidReasonRequired");
        }

        IsVoided = true;
        VoidReason = Check.Length(reason.Trim(), nameof(reason), MaxNotesLength);
        VoidedByUserId = voidedByUserId;
        VoidedAt = utcNow;
        if (approvalTicketId.HasValue)
        {
            ApprovalTicketId = approvalTicketId;
        }
    }
}
