# Mô hình Dữ liệu: Đặt Thêm Phòng Trong Thời Gian Đang Lưu Trú (RM-021)

**Feature Branch:** `021-add-room-in-house-stay`  
**Ngày:** 2026-12-01  
**Tầng:** `BookingHotel.Domain.Shared` + `BookingHotel.Domain` + `BookingHotel.EntityFrameworkCore`

---

## 1. Enums mới & mở rộng (`BookingEnums.cs`)

### 1.1. `BookingRoomAdditionMode` (Mới)
```csharp
public enum BookingRoomAdditionMode
{
    SameBookingMerge = 1, // Gộp trực tiếp vào đơn gốc
    LinkedBooking = 2     // Tạo đơn liên kết gắn ParentBookingId
}
```

### 1.2. `StayOperationAuditActionType` (Mở rộng)
- Bổ sung giá trị mới:
  - `AddRoomInHouse = 17` (sau `CancellationRefundConfirmed = 16`).

---

## 2. Mở rộng Entity `Booking` (`AppBookings`)

| Cột / Property | Kiểu dữ liệu | Ràng buộc | Mô tả |
|---|---|---|---|
| `ParentBookingId` | `Guid?` | Nullable, Index `IX_AppBookings_ParentBookingId` (filtered `IS NOT NULL`) | Tham chiếu đến `Booking.Id` của đơn gốc (`CheckedIn`) đối với các đơn được tạo theo chế độ `LinkedBooking`. `null` với đơn gốc hoặc đơn thông thường. |

- **Quan hệ:** Self-referencing logical FK (`LinkedBooking.ParentBookingId -> ParentBooking.Id`). Không dùng `ON DELETE CASCADE` (dùng `Restrict` / logical reference như các bảng khác trong `BookingHotelDbContext` để tránh multiple cascade paths trên SQL Server).
- **Kế thừa khi tạo `LinkedBooking`:**
  - `TenantId = parent.TenantId`, `HotelId = parent.HotelId`
  - `GuestId = parent.GuestId` (Clarify Q3)
  - `GuestFullName = parent.GuestFullName`, `GuestPhone = parent.GuestPhone`, `GuestEmail = parent.GuestEmail`, `BookerCountry = parent.BookerCountry`
  - `IsIdentityVerified = parent.IsIdentityVerified`, `GuestIdentityNumberMasked = parent.GuestIdentityNumberMasked`
  - `IsDirectBooking = true` (đặt tại quầy trong kỳ lưu trú)
  - `PaymentStatus = PaymentStatus.Unpaid`, `DepositAmount = 0m` (`BR-006`: 0 giao dịch thanh toán tự động)
  - `BookingStatus = CheckInDate == hotelToday ? BookingStatus.CheckedIn : BookingStatus.Confirmed`
  - `ActualCheckInTime = CheckInDate == hotelToday ? nowUtc : null`
  - `IsEarlyCheckIn = false`, `EarlyCheckInFee = 0m` (Clarify Q2)

---

## 3. Entity mới: `BookingRoomAddition` (`AppBookingRoomAdditions`)

Kế thừa `FullAuditedAggregateRoot<Guid>, IMultiTenant` (nhất quán 100% với `BookingStayExtension`).

| Property | Kiểu C# | SQL Server | Mô tả |
|---|---|---|---|
| `TenantId` | `Guid?` | `uniqueidentifier NULL` | Multi-tenancy |
| `HotelId` | `Guid` | `uniqueidentifier NOT NULL` | Chi nhánh khách sạn |
| `ParentBookingId` | `Guid` | `uniqueidentifier NOT NULL` | Đơn gốc đang `CheckedIn` nơi khởi tạo thao tác |
| `LinkedBookingId` | `Guid?` | `uniqueidentifier NULL` | Đơn liên kết mới tạo (nếu `Mode == LinkedBooking`; `null` nếu `SameBookingMerge`) |
| `LinkedBookingCode` | `string?` | `nvarchar(64) NULL` | Mã booking của đơn liên kết (snapshot hiển thị nhanh) |
| `Mode` | `BookingRoomAdditionMode` | `int NOT NULL` | `SameBookingMerge` (1) hoặc `LinkedBooking` (2) |
| `RoomTypeId` | `Guid` | `uniqueidentifier NOT NULL` | Hạng phòng được đặt thêm |
| `RoomTypeNameSnapshot` | `string` | `nvarchar(256) NOT NULL` | Tên hạng phòng tại thời điểm thêm |
| `AppliedRatePlanId` | `Guid?` | `uniqueidentifier NULL` | Gói giá áp dụng (`null` nếu dùng giá chuẩn cơ sở) |
| `RatePlanCodeSnapshot` | `string` | `nvarchar(32) NOT NULL` | Mã gói giá snapshot |
| `RatePlanNameSnapshot` | `string` | `nvarchar(256) NOT NULL` | Tên gói giá snapshot |
| `CheckInDate` | `DateTime` | `datetime2 NOT NULL` | Ngày nhận phòng thêm (date-only) |
| `CheckOutDate` | `DateTime` | `datetime2 NOT NULL` | Ngày trả phòng thêm (date-only) |
| `Nights` | `int` | `int NOT NULL` | Số đêm (`CheckOutDate - CheckInDate`, `1..30`) |
| `AddedRoomsCount` | `int` | `int NOT NULL` | Số lượng phòng thêm (`1..10`) |
| `AssignedRoomNumbersSnapshot` | `string?` | `nvarchar(500) NULL` | Danh sách số phòng đã gán (ví dụ `"202, 203"`) |
| `DailyBreakdownJson` | `string` | `nvarchar(max) NOT NULL` | Bảng kê chi tiết giá từng đêm (JSON) |
| `AdditionalAmount` | `decimal` | `decimal(18,2) NOT NULL` | Tổng chi phí phát sinh đã làm tròn `1.000 VNĐ` |
| `Notes` | `string?` | `nvarchar(1000) NULL` | Ghi chú nội bộ của Lễ tân (ẩn khỏi Customer Portal) |
| `ProcessedByUserId` | `Guid?` | `uniqueidentifier NULL` | ID nhân viên Lễ tân thực hiện |
| `ProcessedByUserName` | `string?` | `nvarchar(256) NULL` | Tên nhân viên Lễ tân thực hiện (ẩn khỏi Customer Portal) |

### Indexes trên `AppBookingRoomAdditions`
- `IX_AppBookingRoomAdditions_HotelId_ParentBookingId` (`HotelId`, `ParentBookingId`)
- `IX_AppBookingRoomAdditions_LinkedBookingId` (`LinkedBookingId`) filtered `[LinkedBookingId] IS NOT NULL`

---

## 4. Tái sử dụng Entities hiện có

- **`RoomAssignment` (`AppRoomAssignments`):**
  - `SameBookingMerge`: Thêm `AddedRoomsCount` bản ghi `RoomAssignment` (`IsActive = true`) gắn `BookingId = parentBooking.Id`, `FromDate = checkInDate`, `ToDate = checkOutDate`, `PlannedCheckInDateTime = hotelNow`, `PlannedCheckOutDateTime = checkOutDate.Add(hotel.StandardCheckOutTime)`.
  - `LinkedBooking`: Thêm `SelectedRoomIds.Count` bản ghi `RoomAssignment` gắn `BookingId = linkedBooking.Id` với `PlannedCheckInDateTime = isImmediate ? hotelNow : checkInDate.Add(hotel.StandardCheckInTime)`.
- **`BookingRoomGuest` (`AppBookingRoomGuests`):**
  - `SameBookingMerge`: Thêm bản ghi với `RoomIndex` tiếp nối `maxExistingRoomIndex + 1..`.
  - `LinkedBooking`: Thêm bản ghi với `RoomIndex = 1..AddedRoomsCount`.
- **`Room` (`AppRooms`):**
  - Gọi `RecalculateRoomOccupancyStatusAsync(roomId)` cho mọi phòng vừa được gán → tự động chuyển `Occupied` (nếu nhận ngay) hoặc `Reserved` (nếu nhận từ ngày sau).
- **`StayOperationAuditLog` (`AppStayOperationAuditLogs`):**
  - Ghi `ActionType = StayOperationAuditActionType.AddRoomInHouse` cho đơn gốc (và thêm 1 bản ghi cho đơn liên kết nếu `Mode == LinkedBooking`).

---

## 5. Validation & Invariants (Domain Service: `BookingRoomAdditionDomainService`)

1. `parentBooking.BookingStatus == BookingStatus.CheckedIn` (`BookingHotel:AddRoomRequiresCheckedIn`).
2. `checkInDate >= hotelToday` và `checkOutDate > checkInDate`, `nights` trong `[1, 30]` (`BookingHotel:AddRoomInvalidDateRange`).
3. `roomsCount` trong `[1, 10]` (`BookingHotel:AddRoomInvalidRoomsCount`).
4. Chế độ `SameBookingMerge` ⇔ `targetRoomTypeId == parentBooking.RoomTypeId && checkInDate == parentBooking.CheckInDate.Date && checkInDate == hotelToday && checkOutDate == parentBooking.CheckOutDate.Date && appliedRatePlanId == parentBooking.RatePlanId`.
5. Nếu `checkInDate == hotelToday`: bắt buộc `selectedRoomIds.Count == roomsCount` và 100% phòng sạch/không xung đột (`BookingHotel:AddRoomImmediateRoomsRequired`).
6. Nếu `checkInDate > hotelToday`: `selectedRoomIds.Count <= roomsCount` và 100% phòng được chọn không xung đột (`BookingHotel:AddRoomSelectedRoomsExceedCount`).
7. Chống lệch giá: `Math.Abs(recalculatedAdditionalAmount - input.ExpectedAdditionalAmount) > 0.01m` → throw `BookingHotel:AddRoomPriceChanged`.
8. Xác nhận khách đồng ý chi phí: `!input.GuestAgreedToNewCharges` → throw `BookingHotel:AddRoomGuestAgreementRequired`.
