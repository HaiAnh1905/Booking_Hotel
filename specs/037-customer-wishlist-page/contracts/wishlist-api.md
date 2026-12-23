# Hợp Đồng API: Customer Wishlist Page (`RM-037`)

## 1. Mở Rộng `CustomerFavoriteHotelController`
**Base Route:** `/api/app/customer/favorite-hotels`  
**Authorization:** `[Authorize]` — Zero IDOR (`CurrentUser.GetId()`).

| Method | Endpoint | Trạng thái | Mô tả |
| --- | --- | --- | --- |
| `GET` | `/api/app/customer/favorite-hotels` | Có sẵn (`RM-036`) | Trả về `List<Guid>` theo thứ tự `CreationTime DESC` (Mới lưu gần nhất) |
| `POST` | `/api/app/customer/favorite-hotels/{hotelId:guid}` | Có sẵn (`RM-036`) | Thêm khách sạn vào Wishlist (idempotent) |
| `DELETE` | `/api/app/customer/favorite-hotels/{hotelId:guid}` | Có sẵn (`RM-036`) | Gỡ 1 khách sạn khỏi Wishlist (idempotent) |
| `POST` | `/api/app/customer/favorite-hotels/sync` | Có sẵn (`RM-036`) | Gộp danh sách `localStorage` vào DB khi đăng nhập (idempotent) |
| `DELETE` | `/api/app/customer/favorite-hotels` | **Mới (`RM-037`)** | Xóa toàn bộ danh sách yêu thích của `CurrentUser.GetId()` (idempotent, trả `204 No Content`) |

## 2. Truy Vấn Chi Tiết & Giá Theo Ngày Cho Wishlist
Tái sử dụng `GET /api/app/public/hotels` (`PublicHotelController`):
- Truyền `hotelIds` = mảng ID từ `CustomerWishlistService.favoriteIds()`, kèm `checkInDate`, `checkOutDate`, `guests`, `rooms`, `maxResultCount = 50`.
- Tự động loại bỏ khách sạn tạm ngừng bán/chưa có phòng & gói giá hoạt động (`Q3`).
