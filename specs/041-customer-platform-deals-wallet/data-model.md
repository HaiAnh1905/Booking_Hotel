# Mô Hình Dữ Liệu (Data Model): Nhận Ưu Đãi Nền Tảng, Ví Voucher & Cộng Dồn Khi Đặt Phòng (RM-041)

**Feature:** `041-customer-platform-deals-wallet` (`RM-041`)  
**Ngày tạo:** 2026-12-22  
**EF Core Migration:** 1 Migration duy nhất — `Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields`

---

## 1. Thực Thể Mới (Cấp Host): `CustomerClaimedPromotion`

- **Namespace:** `BookingHotel.Promotions`
- **Base Class:** `CreationAuditedEntity<Guid>` (có sẵn `Id`, `CreationTime` = thời điểm nhận ưu đãi, `CreatorId`).
- **Multi-Tenancy:** **KHÔNG** implement `IMultiTenant` (bảng Host toàn cục giống `CustomerFavoriteHotel` và `PlatformPromotion`).
- **Bảng CSDL:** `AppCustomerClaimedPromotions`

| Thuộc tính | Kiểu C# | Cấu hình EF Core / DB | Ràng buộc nghiệp vụ |
| --- | --- | --- | --- |
| `Id` | `Guid` | PK | Khóa chính ABP |
| `UserId` | `Guid` | `UNIQUEIDENTIFIER`, Required | ID tài khoản Khách hàng (`CurrentUser.GetId()`) — Zero IDOR |
| `PlatformPromotionId` | `Guid` | `UNIQUEIDENTIFIER`, Required, FK → `AppPlatformPromotions.Id` (`DeleteBehavior.Restrict`) | Tham chiếu ưu đãi nền tảng đã nhận |
| `CreationTime` | `DateTime` | `DATETIME2`, Required | Thời điểm bấm Nhận ưu đãi |

### Chỉ Mục (Indexes)
1. **`UX_AppCustomerClaimedPromotions_User_Promo` (Unique Index):** `(UserId, PlatformPromotionId)` — Chống nhận trùng 100% ở tầng CSDL.
2. **`IX_AppCustomerClaimedPromotions_User`:** `(UserId, CreationTime)` — Tối ưu tải Ví ưu đãi của tôi theo thứ tự mới nhận nhất.

---

## 2. Mở Rộng Thực Thể: `Booking` (`AppBookings`)

Bổ sung 3 cột snapshot bất biến phục vụ đối soát tài chính tách bạch giữa Nền tảng và Khách sạn (`Q2: Custom`):

| Thuộc tính | Kiểu C# | Cấu hình EF Core / DB | Ý nghĩa nghiệp vụ |
| --- | --- | --- | --- |
| `PlatformPromotionId` | `Guid?` | `UNIQUEIDENTIFIER`, Nullable | Tham chiếu `AppPlatformPromotions.Id` tại thời điểm đặt |
| `PlatformPromotionCode` | `string?` | `NVARCHAR(32)`, Nullable | Snapshot mã ưu đãi nền tảng đã áp dụng |
| `PlatformDiscountAmount` | `decimal` | `DECIMAL(18,2)`, Required, Default `0` | Số tiền giảm do Nền tảng tài trợ (tính trên `AfterHotel`) |

### Chỉ Mục Bổ Sung Trên `AppBookings`
- **`IX_AppBookings_PlatformPromotion_Guest` (Filtered Index):** `(PlatformPromotionId, GuestId)` với filter `[PlatformPromotionId] IS NOT NULL AND [IsDeleted] = 0` — Đếm nhanh số lượt đã dùng của từng khách (`MaxUsagePerCustomer`, loại trừ đơn `Cancelled` và `Rejected`).

### Bất Biến Tài Chính Trên `Booking`
```text
OriginalTotalAmount           = Giá phòng gốc trước mọi mã giảm giá
DiscountAmount                = Giảm giá Khách sạn (tính trên OriginalTotalAmount)
AfterHotel                    = OriginalTotalAmount - DiscountAmount
PlatformDiscountAmount        = Ưu đãi Nền tảng (tính trên AfterHotel)
TotalAmount                   = OriginalTotalAmount - DiscountAmount - PlatformDiscountAmount
TotalAmount                  >= 10.000 ₫ (khi có áp mã giảm giá)
```

---

## 3. Enum Trạng Thái Ví Cá Nhân (`CustomerWalletVoucherStatus`)

Khai báo trong `BookingHotel.Domain.Shared/Promotions/PromotionEnums.cs`:
- `Available = 1` — **Có thể dùng:** Ưu đãi đang `Active` (hoặc `Scheduled` sắp mở hiệu lực), chưa hết hạn, chưa hết lượt tổng và khách hàng chưa đạt trần `MaxUsagePerCustomer`.
- `Used = 2` — **Đã sử dụng:** Khách hàng đã dùng hết số lượt cho phép của bản thân (`MaxUsagePerCustomer.HasValue && customerUsedCount >= MaxUsagePerCustomer.Value`), hoặc đã sử dụng ít nhất 1 lần và không còn lượt cá nhân.
- `ExpiredOrExhausted = 3` — **Hết hạn / Hết lượt:** Ưu đãi đã bị `Paused`, `Expired`, `Exhausted` hoặc bị xóa mềm (`IsDeleted`).

---

## 4. Mã Lỗi Nghiệp Vụ Mới (`vi.json` & `en.json`)

- `BookingHotel:PlatformPromotionNotFound` — Mã ưu đãi nền tảng không tồn tại.
- `BookingHotel:PlatformPromotionNotClaimed` — Bạn cần bấm "Nhận ưu đãi" vào Ví ưu đãi trước khi áp dụng mã nền tảng này (`Q1: B`).
- `BookingHotel:PlatformPromotionCannotClaim` — Ưu đãi nền tảng này hiện không khả dụng để nhận (tạm ngưng, đã hết hạn hoặc hết lượt).
- `BookingHotel:PromotionStackFinalAmountBelowMinimum` — Không thể kết hợp hai mã giảm giá vì tổng thanh toán cuối cùng nhỏ hơn 10.000 ₫ (`Q2: Custom`).
- `BookingHotel:CustomerOnlyDealsAction` — Chỉ tài khoản Khách hàng mới có thể nhận ưu đãi vào Ví cá nhân.
