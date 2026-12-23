using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace BookingHotel.PublicHotels;

/// <summary>
/// Thực thể cấp Host lưu danh sách khách sạn yêu thích (Wishlist) của khách hàng (RM-036 / Q1).
/// Không implement IMultiTenant để khách hàng Host có thể lưu khách sạn thuộc mọi Tenant.
/// </summary>
public class CustomerFavoriteHotel : CreationAuditedEntity<Guid>
{
    public virtual Guid UserId { get; set; }

    public virtual Guid HotelId { get; set; }

    protected CustomerFavoriteHotel()
    {
    }

    public CustomerFavoriteHotel(Guid id, Guid userId, Guid hotelId)
        : base(id)
    {
        UserId = userId;
        HotelId = hotelId;
    }
}
