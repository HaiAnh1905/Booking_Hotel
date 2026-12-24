# Mô Hình Dữ Liệu (Phase 1): RM-042 Khóa Phòng Đồng Thời

**Feature:** `042-concurrent-room-locking` | **Date:** 2026-12-23  
**Migration duy nhất:** `Add_Room_Inventory_Holds_And_Assignment_Concurrency`

---

## 1. Hằng Số & Enum (`BookingHotel.Domain.Shared/Bookings/RoomInventoryHoldConsts.cs`)

```csharp
public static class RoomInventoryHoldConsts
{
    public const int DefaultHoldDurationMinutes = 10;          // Q1: A
    public const int WarningThresholdSeconds = 120;            // Cảnh báo khi còn <= 2 phút
    public const int DefaultLockTimeoutSeconds = 10;           // Q3: A
    public const int DefaultCleanupIntervalSeconds = 30;
    public const int MaxSessionKeyLength = 128;
    public const int MaxReleaseReasonLength = 256;
}

public enum RoomInventoryHoldStatus
{
    Active = 1,      // Đang giữ phòng (chỉ chiếm tồn kho khi ExpiresAtUtc > UtcNow)
    Converted = 2,   // Đã chuyển đổi nguyên tử thành Booking chính thức
    Released = 3,    // Đã nhả chủ động (khách rời trang, hủy, hoặc Q2:A tự thay thế bằng phiên mới)
    Expired = 4      // Đã quá hạn 10 phút (Worker hoặc kiểm tra trực tiếp đánh dấu)
}
```

---

## 2. Thực Thể Mới: `RoomInventoryHold` (`BookingHotel.Domain/Bookings/RoomInventoryHold.cs`)

Kế thừa `FullAuditedAggregateRoot<Guid>` (tự động có `ConcurrencyStamp`, `CreationTime`, `IsDeleted`...), triển khai `IMultiTenant` (`TenantId = hotel.TenantId` đồng nhất với `Booking`).

| Trường | Kiểu C# | Ràng buộc DB | Mô tả |
| --- | --- | --- | --- |
| `Id` | `Guid` | PK | Định danh phiên giữ phòng (`HoldId`) |
| `TenantId` | `Guid?` | Nullable | `TenantId` của `Hotel` (hỗ trợ cả Tenant Frontdesk lẫn Host Customer) |
| `HotelId` | `Guid` | Required, Indexed | Khách sạn đang giữ phòng |
| `RoomTypeId` | `Guid` | Required, Indexed | Hạng phòng đang giữ |
| `RatePlanId` | `Guid?` | Nullable | Gói giá khách đang chọn (tham khảo) |
| `UserId` | `Guid` | Required, Indexed | Tài khoản Khách hàng (`Customer`) sở hữu phiên giữ phòng |
| `CheckInDate` | `DateTime` | Required (`date`) | Ngày nhận phòng |
| `CheckOutDate` | `DateTime` | Required (`date`) | Ngày trả phòng |
| `RoomsCount` | `int` | Required (`>= 1`) | Số lượng phòng đang giữ tạm |
| `Status` | `RoomInventoryHoldStatus` | Required | `Active (1)` / `Converted (2)` / `Released (3)` / `Expired (4)` |
| `ExpiresAtUtc` | `DateTime` | Required, Indexed | Thời điểm hết hạn theo đồng hồ máy chủ UTC (`Created + 10m`) |
| `ConvertedBookingId` | `Guid?` | Nullable | Mã `Booking.Id` sau khi chuyển đổi nguyên tử (`Status = Converted`) |
| `ReleasedAtUtc` | `DateTime?` | Nullable | Thời điểm nhả / hết hạn / chuyển đổi |
| `ReleaseReason` | `string?` | MaxLength(256) | Lý do (`ConvertedToBooking`, `ReplacedByNewHold`, `CustomerReleased`, `Expired`) |

### Quy tắc bất biến & Hành vi Domain trên `RoomInventoryHold`
- `MatchesSelection(Guid hotelId, Guid roomTypeId, DateTime checkIn, DateTime checkOut, int roomsCount)`: kiểm tra trùng chính xác khoảng ngày (`Date`), hạng phòng và số lượng phòng.
- `IsCurrentlyActive(DateTime utcNow)`: `Status == Active && ExpiresAtUtc > utcNow`.
- `UpdateSelection(DateTime checkIn, DateTime checkOut, int roomsCount, Guid? ratePlanId)`: cập nhật khi khách đổi ngày/gói giá ngay trên `/booking` (bảo toàn mốc `ExpiresAtUtc` tránh gian lận gia hạn vô tận).
- `MarkConverted(Guid bookingId, DateTime utcNow)`: chuyển `Active -> Converted`, gán `ConvertedBookingId`, `ReleasedAtUtc = utcNow`, `ReleaseReason = "ConvertedToBooking"`.
- `MarkReleased(string reason, DateTime utcNow)`: chuyển `Active -> Released`, gán `ReleasedAtUtc`, `ReleaseReason`.
- `MarkExpired(DateTime utcNow)`: chuyển `Active -> Expired`, gán `ReleasedAtUtc`, `ReleaseReason = "Expired"`.

### Cấu hình Bảng & Chỉ Mục (`AppRoomInventoryHolds`)
- **Table:** `AppRoomInventoryHolds`
- **Index 1 (Truy vấn tồn kho nhanh):** `IX_AppRoomInventoryHolds_Inventory` trên `(HotelId, RoomTypeId, Status, ExpiresAtUtc)` với filter `[IsDeleted] = 0` (trên SQL Server) hoặc index chuẩn trên mọi provider.
- **Index 2 (Thực thi Q2:A tối đa 1 Hold / User):** `IX_AppRoomInventoryHolds_User_Status` trên `(UserId, Status, ExpiresAtUtc)`.
- **Index 3 (Worker dọn hết hạn):** `IX_AppRoomInventoryHolds_Status_ExpiresAtUtc` trên `(Status, ExpiresAtUtc)`.

---

## 3. Mở Rộng Thực Thể Hiện Hữu: `RoomAssignment`

- Triển khai thêm `IHasConcurrencyStamp` trên `BookingHotel.Domain/Bookings/RoomAssignment.cs`:
  ```csharp
  public virtual string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
  ```
- Trong `BookingHotelDbContextModelCreatingExtensions` / `BookingHotelDbContext`:
  ```csharp
  b.Property(x => x.ConcurrencyStamp).IsConcurrencyToken().HasMaxLength(40);
  ```
- Bảo đảm EF Core phát hiện mọi cập nhật đồng thời trên cùng bản ghi phân bổ phòng vật lý song song với khóa `sp_getapplock` theo `PhysicalRoom`.

---

## 4. Máy Trạng Thái Vòng Đời Hold (`State Transitions`)

```text
[Khách vào /booking]
        │
        ▼ (AcquireRoomTypeLock + Kiểm tra còn phòng)
   ┌─────────┐
   │ Active  │ ────(F5 cùng lựa chọn)────► Giữ nguyên Active (không reset ExpiresAtUtc)
   │ (10 ph) │ ────(Đổi ngày trên /booking còn phòng)────► Cập nhật Active (nhả đêm cũ)
   └────┬────┘
        │
        ├──(Bấm Xác nhận đặt phòng)──────────────────► [Converted] ──► Booking tạo nguyên tử
        │                                                               (Nếu trả trước -> 15 ph Payment Hold)
        ├──(Khách rời trang / Mở đặt phòng khác Q2:A)► [Released]  ──► Nhả kho tức thì + SignalR
        │
        └──(Quá 10 phút / Background Worker)─────────► [Expired]   ──► Nhả kho tức thì + SignalR
```
