using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Bookings;

public class StayOperationAuditLog : CreationAuditedEntity<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual Guid BookingId { get; set; }

    public virtual string BookingCode { get; set; } = string.Empty;

    public virtual StayOperationAuditActionType ActionType { get; set; }

    public virtual Guid ActorUserId { get; set; }

    public virtual string ActorUserName { get; set; } = string.Empty;

    public virtual DateTime ActionTime { get; set; }

    public virtual string? BeforeValueJson { get; set; }

    public virtual string? AfterValueJson { get; set; }

    public virtual string? Reason { get; set; }

    protected StayOperationAuditLog()
    {
    }

    public StayOperationAuditLog(
        Guid id,
        Guid? tenantId,
        Guid hotelId,
        Guid bookingId,
        string bookingCode,
        StayOperationAuditActionType actionType,
        Guid actorUserId,
        string actorUserName,
        DateTime actionTime,
        string? beforeValueJson = null,
        string? afterValueJson = null,
        string? reason = null)
        : base(id)
    {
        TenantId = tenantId;
        HotelId = hotelId;
        BookingId = bookingId;
        BookingCode = Check.NotNullOrWhiteSpace(bookingCode, nameof(bookingCode), 32);
        ActionType = actionType;
        ActorUserId = actorUserId;
        ActorUserName = string.IsNullOrWhiteSpace(actorUserName) ? "System" : actorUserName.Trim();
        ActionTime = actionTime;
        BeforeValueJson = Truncate(beforeValueJson, 4000);
        AfterValueJson = Truncate(afterValueJson, 4000);
        Reason = Truncate(reason, 1000);
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
