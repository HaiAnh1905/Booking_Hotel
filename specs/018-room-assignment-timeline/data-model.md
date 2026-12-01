# Data Model: RM-018 — Room Assignment Timeline & Multi-Room Assignment

**Feature**: `018-room-assignment-timeline` | **Date**: 2026-11-30  
**Spec**: [spec.md](./spec.md)

---

## 1. Thay đổi Enum (`BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`)

### 1.1. `RoomAssignmentStatus`
```csharp
public enum RoomAssignmentStatus
{
    Unassigned = 1,
    Assigned = 2,
    PartiallyAssigned = 3
}
```
- `Unassigned (1)`: `activeAssignments.Count == 0`
- `PartiallyAssigned (3)`: `0 < activeAssignments.Count < Math.Max(1, booking.RoomsCount)`
- `Assigned (2)`: `activeAssignments.Count >= Math.Max(1, booking.RoomsCount)`

### 1.2. `StayOperationAuditActionType`
```csharp
public enum StayOperationAuditActionType
{
    PreviewExtendStay = 1,
    ConfirmExtendStay = 2,
    SelectAlternativeRatePlan = 3,
    CheckoutWithOutstandingBalance = 4,
    AssignRooms = 5,
    ReassignRoom = 6
}
```

### 1.3. `TimelineTurnoverStatus` (Domain.Shared / Contracts Enum mới)
```csharp
public enum TimelineTurnoverStatus
{
    Valid = 1,              // gapMinutes >= TurnoverBufferMinutes
    InsufficientBuffer = 2, // 0 <= gapMinutes < TurnoverBufferMinutes
    DirectOverlap = 3       // gapMinutes < 0
}
```

---

## 2. Thay đổi Thực thể (Entities & EF Core Schema)

### 2.1. `Hotel` (`AppHotels`)
File: `BookingHotel.Domain/Hotels/Hotel.cs` & `BookingHotelDbContext.cs`

| Cột / Thuộc tính | Kiểu C# | Kiểu SQL | Ràng buộc / Mặc định | Mô tả |
| --- | --- | --- | --- | --- |
| `TurnoverBufferMinutes` *(mới)* | `int` | `int` | `NOT NULL`, Default `60`, Range `0..240` | Thời gian đệm chuyển giao/dọn phòng tối thiểu giữa 2 Booking nối tiếp trên cùng 1 phòng vật lý. |
| `StandardCheckInTime` *(hiện có)* | `TimeSpan` | `time` | `NOT NULL`, Default `14:00:00` | Giờ nhận phòng tiêu chuẩn của khách sạn. |
| `StandardCheckOutTime` *(hiện có)* | `TimeSpan` | `time` | `NOT NULL`, Default `12:00:00` | Giờ trả phòng tiêu chuẩn của khách sạn. |
| `TimeZoneId` *(hiện có)* | `string` | `nvarchar(64)` | `NOT NULL`, Default `'Asia/Ho_Chi_Minh'` | Múi giờ chuẩn dùng tính ngày/giờ của khách sạn. |

### 2.2. `RoomAssignment` (`AppRoomAssignments`)
File: `BookingHotel.Domain/Bookings/RoomAssignment.cs` & `BookingHotelDbContext.cs`

| Cột / Thuộc tính | Kiểu C# | Kiểu SQL | Ràng buộc / Mặc định | Mô tả |
| --- | --- | --- | --- | --- |
| `Id` *(hiện có)* | `Guid` | `uniqueidentifier` | PK | Khóa chính |
| `TenantId` *(hiện có)* | `Guid?` | `uniqueidentifier` | Nullable | Cô lập Multi-Tenancy |
| `BookingId` *(hiện có)* | `Guid` | `uniqueidentifier` | `NOT NULL` | Tham chiếu Booking |
| `RoomId` *(hiện có)* | `Guid` | `uniqueidentifier` | `NOT NULL` | Tham chiếu Phòng vật lý |
| `RoomTypeId` *(hiện có)* | `Guid` | `uniqueidentifier` | `NOT NULL` | Tham chiếu Hạng phòng |
| `FromDate` *(hiện có)* | `DateTime` | `datetime2` | `NOT NULL` | Ngày nhận phòng |
| `ToDate` *(hiện có)* | `DateTime` | `datetime2` | `NOT NULL` | Ngày trả phòng |
| `PlannedCheckInDateTime` *(mới)* | `DateTime` | `datetime2` | `NOT NULL` | Thời điểm nhận phòng dự kiến (theo múi giờ khách sạn, mặc định `FromDate.Date + StandardCheckInTime`). |
| `PlannedCheckOutDateTime` *(mới)* | `DateTime` | `datetime2` | `NOT NULL` | Thời điểm trả phòng dự kiến (theo múi giờ khách sạn, mặc định `ToDate.Date + StandardCheckOutTime`). |
| `IsActive` *(hiện có)* | `bool` | `bit` | `NOT NULL`, Default `1` | Đang giữ/chiếm phòng hay đã giải phóng (do đổi phòng / check-out / hủy). |

#### Index bổ sung trên `AppRoomAssignments`
- `IX_AppRoomAssignments_Tenant_Room_Active_PlannedWindow`:
  `ON (TenantId, RoomId, IsActive, PlannedCheckInDateTime, PlannedCheckOutDateTime)` — tối ưu truy vấn Timeline theo khoảng ngày và kiểm tra xung đột theo phòng.

---

## 3. Chiến lược EF Core Migration & Backfill Tương thích Ngược (`EC-01`)

Migration: `Add_Room_Assignment_Timeline_And_Turnover_Buffer`
1. Thêm cột `TurnoverBufferMinutes` vào `AppHotels` với `defaultValue: 60`.
2. Thêm 2 cột `PlannedCheckInDateTime` và `PlannedCheckOutDateTime` vào `AppRoomAssignments` (ban đầu cho phép default tạm thời `0001-01-01`).
3. Chạy câu lệnh SQL backfill **idempotent** ngay trong `Up()`:
   ```sql
   UPDATE ra
   SET
       ra.PlannedCheckInDateTime = DATEADD(SECOND,
           DATEDIFF(SECOND, '00:00:00', COALESCE(h.StandardCheckInTime, '14:00:00')),
           CAST(CAST(ra.FromDate AS DATE) AS DATETIME2)),
       ra.PlannedCheckOutDateTime = DATEADD(SECOND,
           DATEDIFF(SECOND, '00:00:00', COALESCE(h.StandardCheckOutTime, '12:00:00')),
           CAST(CAST(ra.ToDate AS DATE) AS DATETIME2))
   FROM AppRoomAssignments ra
   INNER JOIN AppBookings b ON b.Id = ra.BookingId
   LEFT JOIN AppHotels h ON h.Id = b.HotelId
   WHERE ra.PlannedCheckInDateTime < '1900-01-01'
      OR ra.PlannedCheckOutDateTime < '1900-01-01';
   ```
4. Chuẩn hóa dữ liệu `AppBookings.RoomAssignmentStatus` hiện có cho các đơn nhiều phòng (`RoomsCount > 1`) nếu đang gán thiếu phòng:
   ```sql
   UPDATE b
   SET b.RoomAssignmentStatus = CASE
       WHEN cnt.ActiveCount = 0 THEN 1
       WHEN cnt.ActiveCount < CASE WHEN b.RoomsCount > 0 THEN b.RoomsCount ELSE 1 END THEN 3
       ELSE 2
   END
   FROM AppBookings b
   OUTER APPLY (
       SELECT COUNT(*) AS ActiveCount
       FROM AppRoomAssignments ra
       WHERE ra.BookingId = b.Id AND ra.IsActive = 1 AND ra.IsDeleted = 0
   ) cnt
   WHERE b.IsDeleted = 0
     AND b.BookingStatus IN (1, 2, 3, 8);
   ```
5. Tạo index `IX_AppRoomAssignments_Tenant_Room_Active_PlannedWindow`.

---

## 4. Ma trận Chuyển đổi Trạng thái & Bất biến (State Transitions & Invariants)

### 4.1. Trạng thái `Booking.RoomAssignmentStatus`

```text
                       Assign 1..(N-1) rooms (N > 1)
  [Unassigned (1)] ──────────────────────────────────► [PartiallyAssigned (3)]
        │  ▲                                                   │  ▲
        │  │ Unassign all (chỉ khi chưa CheckedIn)              │  │ Unassign xuống < N (chỉ khi chưa CheckedIn)
        │  └───────────────────────────────────────────────────┘  │
        │                                                         │ Assign đủ N phòng
        │ Assign đủ N phòng                                        ▼
        └───────────────────────────────────────────────────► [Assigned (2)]
```

- **Bất biến khi `BookingStatus == CheckedIn`**:
  - `activeAssignments.Count` **BẮT BUỘC** luôn bằng `Math.Max(1, booking.RoomsCount)` (`RoomAssignmentStatus == Assigned`).
  - Mọi yêu cầu `AssignRoomsAsync` gọi lên đơn `CheckedIn` đều bị từ chối với `BookingHotel:CheckedInBookingMustUseReassign`.
  - Chỉ cho phép `ReassignRoomAsync(FromRoomId, ToRoomId)` thay thế 1-đổi-1 sang phòng sạch/sẵn sàng cùng hạng.
- **Bất biến khi `CheckInAsync`**:
  - Số phòng bàn giao phải đúng bằng `Math.Max(1, booking.RoomsCount)`, không trùng ID, đúng `RoomTypeId`, tất cả phòng phải `Active` + `Clean/Inspected` + không `Occupied`/`Blocked` + không xung đột ngày-giờ/buffer/`RoomClosure`.
  - Khi thành công: toàn bộ `N` phòng chuyển `Room.OccupancyStatus = Occupied` trong cùng 1 transaction.
- **Bất biến khi `ExtendStayAsync` (`RM-017`)**:
  - Khi kéo dài `ToDate = newCheckOutDate`, cập nhật đồng bộ `PlannedCheckOutDateTime = newCheckOutDate.Date.Add(hotel.StandardCheckOutTime)` trên toàn bộ `RoomAssignment` đang hoạt động và kiểm tra xung đột với Booking kế tiếp có tính `TurnoverBufferMinutes`!
- **Bất biến khi `CancelAsync` / `RejectAsync` / `MarkNoShowAsync` / `CheckOutAsync`**:
  - Toàn bộ `RoomAssignment` đang hoạt động của Booking được đặt `IsActive = false`, trạng thái `OccupancyStatus` của tất cả các phòng vừa giải phóng được tính toán lại (`RecalculateRoomOccupancyStatusAsync`), và đối với `Cancel`/`Reject`/`NoShow` đặt `Booking.RoomAssignmentStatus = RoomAssignmentStatus.Unassigned`.
- **Đồng bộ khi `Hotel.StandardCheckInTime` / `StandardCheckOutTime` thay đổi**:
  - Các phân bổ mới tự động lấy mốc giờ chuẩn mới; các phân bổ tương lai chưa Check-in giữ nguyên hoặc đồng bộ theo khung giờ đã lưu (không làm gãy bất ngờ các khung giờ đã duyệt trước).
