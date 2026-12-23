# Mô Hình Dữ Liệu: Trang Danh Sách Yêu Thích & Wishlist Khách Hàng (RM-037)

**Feature:** `037-customer-wishlist-page`  
**Database Migrations:** **0** (`Q1` — tái sử dụng hoàn toàn bảng `AppCustomerFavoriteHotels` từ `RM-036`)

---

## 1. Thực Thể Tái Sử Dụng (`CustomerFavoriteHotel`)
- **Bảng:** `AppCustomerFavoriteHotels` (Host-level, không `IMultiTenant`).
- **Trường:** `Id` (`Guid`), `UserId` (`Guid`, Required), `HotelId` (`Guid`, Required), `CreationTime` (`DateTime`), `CreatorId` (`Guid?`).
- **Indexes:**
  - `UX_AppCustomerFavoriteHotels_UserId_HotelId (UserId, HotelId)` (Unique)
  - `IX_AppCustomerFavoriteHotels_UserId (UserId)`
- **Thao tác mới trong `RM-037`:**
  - `ClearAllAsync()`: truy vấn toàn bộ bản ghi `f => f.UserId == CurrentUser.GetId()` và gọi `DeleteManyAsync(items, autoSave: true)`.

## 2. Dữ Liệu Hiển Thị & So Sánh trên `/wishlist`
Tái sử dụng 100% `PublicHotelSummaryDto` từ `GET /api/app/public/hotels?hotelIds=...&checkInDate=...&checkOutDate=...&guests=...&rooms=...&maxResultCount=50`:
- Thông tin thẻ gọn: `id`, `name`, `starRating`, `city`, `address`, `thumbnailUrl`, `amenities`, `reviewScore`, `reviewCount`, `hasBookableRooms`, `availableRoomCount`, `startingNightlyPrice`, `isTaxAndFeeIncluded`.
- Dữ liệu bổ sung cho Modal So sánh (`Q2`): `hasFreeCancellation`, `hasBreakfastIncluded`, `hasPayAtHotel`, danh sách đầy đủ `amenities`.
- Thứ tự *"Mới lưu gần nhất"*: giữ chính xác thứ tự chỉ số từ `wishlist.favoriteIds()` (được Backend sắp xếp `OrderByDescending(f => f.CreationTime)` cho người dùng đăng nhập và chèn đầu mảng cho `localStorage`).
