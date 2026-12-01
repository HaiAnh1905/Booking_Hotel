# Mô Hình Dữ Liệu: RM-014 Đặt Phòng Khách Hàng

**Tính năng**: `015-customer-booking-checkout`  
**Ngày**: 2026-11-26

---

## 1. Cập Nhật Enum (`BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`)

### `BookingStatus` (mở rộng — giữ nguyên toàn bộ giá trị số hiện có)
| Giá trị | Tên | Mô tả |
| --- | --- | --- |
| 1 | `PendingConfirmation` | Trạng thái ban đầu cho đơn `PayAtHotel` chờ khách sạn xác nhận (giữ chỗ phòng trống). |
| 2 | `Confirmed` | Đã được khách sạn/lễ tân xác nhận (giữ chỗ phòng trống). |
| 3 | `CheckedIn` | Khách đang lưu trú tại khách sạn (giữ chỗ phòng trống). |
| 4 | `Completed` | Đã hoàn tất kỳ lưu trú sau khi trả phòng. |
| 5 | `Rejected` | Bị khách sạn từ chối. |
| 6 | `Cancelled` | Đơn đã hủy. |
| 7 | `NoShow` | Khách không đến nhận phòng. |
| **8** | **`PendingPayment`** | **MỚI** — Trạng thái ban đầu cho các đơn yêu cầu thanh toán trước (`PayOnline`, `PayDeposit`, `PayFullAmount`) đang chờ thanh toán (giữ chỗ phòng trống). |

### `BookingPaymentPolicy` (enum mới)
| Giá trị | Tên | Mô tả |
| --- | --- | --- |
| 1 | `PayAtHotel` | Không thanh toán trực tuyến lúc đặt; `PaymentStatus` ghi nhận là `Unpaid`. |
| 2 | `PayOnline` | Yêu cầu thanh toán trực tuyến; `BookingStatus` = `PendingPayment`, `PaymentStatus` = `Unpaid`. |
| 3 | `PayDeposit` | Yêu cầu thanh toán tiền đặt cọc (mặc định **30% tổng tiền đơn**, làm tròn đến 1.000 VNĐ: `Math.Round(TotalAmount * 0.30m / 1000m, MidpointRounding.AwayFromZero) * 1000m`); `BookingStatus` = `PendingPayment`, `PaymentStatus` = `Unpaid`. |
| 4 | `PayFullAmount` | Yêu cầu thanh toán toàn bộ trước; `BookingStatus` = `PendingPayment`, `PaymentStatus` = `Unpaid`. |

*(Enum `PaymentStatus` hiện có: `Unpaid = 1`, `PartiallyPaid = 2`, `Paid = 3`, `Refunded = 4` — giữ nguyên.)*

---

## 2. Mở Rộng Thực Thể & Bảng Mới

### 2.1 `Booking` (`AppBookings` — mở rộng tại `BookingHotel.Domain/Bookings/Booking.cs`)
Giữ nguyên toàn bộ các cột hiện có. Các cột bổ sung (đều có giá trị mặc định an toàn tương thích ngược với dữ liệu cũ):

| Thuộc tính | Kiểu | Ràng buộc / Mặc định | Mục đích |
| --- | --- | --- | --- |
| `RatePlanId` | `Guid?` | Nullable | Liên kết `RatePlan` đã chọn (null nếu dùng giá gốc Standard Base Rate). |
| `RatePlanCode` | `string` | MaxLength(32), mặc định `""` | Ảnh chụp mã gói giá (ví dụ `BB`, `STANDARD`). |
| `RatePlanName` | `string` | MaxLength(128), mặc định `""` | Ảnh chụp tên hiển thị gói giá. |
| `RoomsCount` | `int` | Bắt buộc, mặc định `1` | Số lượng phòng đặt (`1..10`). |
| `AdultsCount` | `int` | Bắt buộc, mặc định `2` | Số lượng người lớn (`1..20`). |
| `ChildrenCount` | `int` | Bắt buộc, mặc định `0` | Số lượng trẻ em (`0..10`). |
| `BookerCountry` | `string?` | MaxLength(128), nullable | Quốc gia / Quốc tịch người đặt (tùy chọn). |
| `IsBookingForSomeoneElse` | `bool` | Bắt buộc, mặc định `false` | Đánh dấu người đặt không phải người lưu trú. |
| `PaymentPolicy` | `BookingPaymentPolicy` | Bắt buộc, mặc định `PayAtHotel` | Chính sách thanh toán của gói giá lúc đặt. |
| `ExpectedPaymentAmount` | `decimal` | Precision(18,2), mặc định `0` | Số tiền cần thanh toán theo chính sách (tiền cọc hoặc toàn bộ). |
| `IdempotencyKey` | `string?` | MaxLength(64), nullable | Chống tạo trùng đơn khi khách nhấn đúp hoặc retry. |
| `PricingSnapshotJson` | `string?` | MaxLength(4000), nullable | Ảnh chụp JSON bất biến gồm giá từng đêm, bữa sáng, hạn hủy, giờ nhận/trả phòng và thông tin khách sạn. |
| `RoomGuests` | `ICollection<BookingRoomGuest>` | Quan hệ 1-Nhiều (Cascade) | Danh sách khách lưu trú khai báo theo từng phòng (Phòng 1..N). |

**Chỉ mục (Indexes) mới trên `AppBookings`**:
- `IX_AppBookings_GuestId_CreationTime` trên `(GuestId, CreationTime)` — tăng tốc truy vấn **My Bookings**.
- `UX_AppBookings_Guest_IdempotencyKey` unique index trên `(GuestId, IdempotencyKey)` lọc `WHERE [IdempotencyKey] IS NOT NULL AND [IsDeleted] = 0`.

### 2.2 `BookingRoomGuest` (`AppBookingRoomGuests` — thực thể mới tại `BookingHotel.Domain/Bookings/BookingRoomGuest.cs`)
Kế thừa `FullAuditedEntity<Guid>, IMultiTenant`.

| Thuộc tính | Kiểu | Ràng buộc | Mục đích |
| --- | --- | --- | --- |
| `Id` | `Guid` | Khóa chính (PK) | Mã định danh bản ghi. |
| `TenantId` | `Guid?` | Nullable | Khớp với `Booking.TenantId` của đơn cha. |
| `BookingId` | `Guid` | FK → `AppBookings.Id` (Cascade), Bắt buộc | Đơn đặt phòng cha. |
| `RoomIndex` | `int` | Bắt buộc (`1..10`) | Số thứ tự phòng (Phòng 1, Phòng 2, ...). |
| `GuestFullName` | `string` | Bắt buộc, MaxLength(128) | Họ và tên khách lưu trú tại phòng này (Phòng 1 bắt buộc; Phòng 2..N nếu bỏ trống sẽ tự mặc định theo người đặt hoặc khách chính Phòng 1 khi đặt hộ). |
| `GuestNationality` | `string?` | MaxLength(128), nullable | Quốc tịch khách lưu trú (tùy chọn). |
| `GuestContactInfo` | `string?` | MaxLength(128), nullable | Thông tin liên hệ khách lưu trú (tùy chọn). |
| `IsSameAsBooker` | `bool` | Bắt buộc, mặc định `true` | Đánh dấu khách phòng này trùng với người đặt. |

**Chỉ mục mới trên `AppBookingRoomGuests`**:
- `IX_AppBookingRoomGuests_Booking_RoomIndex` unique index trên `(BookingId, RoomIndex)` lọc `WHERE [IsDeleted] = 0`.

---

## 3. Luồng Chuyển Đổi Trạng Thái

```text
[Xác thực lựa chọn lưu trú] (chưa tạo bản ghi DB)
        │
        ▼ (Khách rà soát Booking Review + đồng ý điều khoản/chính sách)
┌──────────────────────────────┐
│ Xác thực chuẩn xác phía BE   │
│ (Phòng trống + Giá +         │
│  CTA/CTD + Hợp lệ khách)     │
└──────────────┬───────────────┘
               │
      ┌────────┴────────┐
      │                 │
      ▼ (PayAtHotel)    ▼ (PayOnline / PayDeposit / PayFullAmount)
PendingConfirmation   PendingPayment
(Thanh toán: Unpaid)  (Thanh toán: Unpaid)
      │
      ▼ (Lễ tân xử lý - RM-012)
Confirmed → CheckedIn → Completed
```

---

## 4. Kế Hoạch Migration

- Một EF Core Code-First Migration duy nhất: `Add_Customer_Booking_Checkout_Fields_And_RoomGuests`.
- Áp dụng qua `BookingHotel.DbMigrator` / `dotnet ef database update`.
- Tương thích ngược 100% với toàn bộ dữ liệu `AppBookings` hiện có từ RM-008 / RM-012.
