# Data Model — RM-020 (Early Check-out, Late Check-out & Proactive Stay Alerts)

**Feature:** `020-early-late-checkout-management`  
**Date:** 2026-12-01  
**Database Engine:** SQL Server / PostgreSQL via EF Core Code-First Migration (`Add_Early_Late_CheckOut_Policy_And_Booking_Fields`)

---

## 1. Domain Enums (Mở rộng `BookingHotel.Domain.Shared`)

### 1.1. `BookingEnums.cs` (Mở rộng & Thêm mới)

| Enum | Values | Mô tả |
|------|--------|-------|
| `StayOperationAuditActionType` *(mở rộng)* | `EarlyCheckOut = 9`<br>`EarlyCheckOutPenaltyWaived = 10`<br>`EarlyCheckOutRefundConfirmed = 11`<br>`LateCheckOutApproved = 12`<br>`LateCheckOutCancelled = 13`<br>`LateCheckOutCompleted = 14`<br>`LateCheckOutFeeWaived = 15` | Nhật ký kiểm toán đầy đủ cho toàn bộ vòng đời Early/Late Check-out và xác nhận hoàn tiền thủ công. |
| `FrontdeskCheckOutMode` *(mới)* | `Standard = 0`<br>`EarlyCheckOut = 1`<br>`LateCheckOut = 2` | Phân loại chế độ trả phòng tại bước Xem trước Check-out. |
| `LateCheckOutFeeType` *(mới)* | `Free = 0`<br>`PercentageOfLastNight = 1`<br>`FixedPerRoom = 2` | Kiểu tính phụ thu của từng bậc khung giờ Trả phòng muộn. |
| `EarlyCheckOutPenaltyType` *(mới)* | `Free = 0`<br>`PercentageOfUnusedNights = 1`<br>`OneUnusedNight = 2` | Quy tắc phạt Trả phòng sớm cho gói Linh hoạt (gói Không hoàn hủy luôn giữ `100%` các đêm chưa ở). |
| `BookingRefundStatus` *(mới)* | `None = 0`<br>`PendingRefund = 1`<br>`Refunded = 2` | Trạng thái theo dõi hoàn tiền thủ công khi Early Check-out phát sinh thanh toán vượt (Q1). |
| `FrontdeskStayAlertType` *(mới)* | `OverdueCheckOut = 1`<br>`UpcomingCheckOut = 2`<br>`NoShowRisk = 3` | Phân loại 3 nhóm cảnh báo trên chuông thông báo Quầy Lễ tân. |
| `FrontdeskStayAlertSeverity` *(mới)* | `Info = 0`<br>`Warning = 1`<br>`High = 2`<br>`Critical = 3` | Mức độ ưu tiên hiển thị (`Critical` = quá giờ trả phòng có đơn kế tiếp nhận cùng ngày). |

### 1.2. `ApprovalEnums.cs` (Mở rộng)

| Enum | Values | Mô tả |
|------|--------|-------|
| `ApprovalTicketType` *(mở rộng)* | `LateCheckOut = 4` *(đã có)*<br>`EarlyCheckOut = 6` *(thêm mới)* | Tái sử dụng `LateCheckOut = 4` cho phiếu miễn phụ thu trả phòng muộn; thêm `EarlyCheckOut = 6` cho phiếu miễn phạt trả phòng sớm. |

---

## 2. Entity Extensions

### 2.1. `Hotel` (`AppHotels` — mở rộng)

| Column / Property | CLR Type | Constraints / Default | Mô tả |
|-------------------|----------|-----------------------|-------|
| `CheckOutGraceMinutes` | `int` | Default `15`, Range `0..60` | Số phút ân hạn sau `StandardCheckOutTime` (hoặc `ApprovedLateCheckOutTime`) chưa tính phụ thu trả muộn. |
| `CheckOutAlertLeadMinutes` | `int` | Default `60`, Range `15..180` | Ngưỡng số phút trước giờ trả phòng để kích hoạt cảnh báo "Sắp đến giờ trả phòng". |
| `AllowLateCheckOut` | `bool` | Default `true` | Bật/tắt cho phép đăng ký Trả phòng muộn tại cơ sở. |
| `LatestAllowedCheckOutTime` | `TimeSpan` | Default `21:00:00` | Mốc giờ trả phòng muộn tối đa được phép đăng ký trước (`> StandardCheckOutTime`). |
| `LateCheckOutTiersJson` | `string?` | MaxLength `4000`, JSON array | Danh sách bậc khung giờ nối tiếp phủ kín `[StandardCheckOutTime, LatestAllowedCheckOutTime)`: `[{ FromTime, ToTime, FeeType, FeeValue }]`. Mặc định 3 bậc: `Standard–15:00 (30%)`, `15:00–18:00 (50%)`, `18:00–21:00 (100%)`. |
| `EarlyCheckOutPenaltyType` | `EarlyCheckOutPenaltyType` | Default `Free (0)` | Quy tắc phạt trả sớm cho gói Linh hoạt. |
| `EarlyCheckOutPenaltyValue` | `decimal` | `decimal(18,2)`, Default `0` | Giá trị `%` (`0..100`) khi `EarlyCheckOutPenaltyType == PercentageOfUnusedNights`. |

**Validation Invariants (tại `CheckOutPolicyDomainService.ValidatePolicy`):**
- `CheckOutGraceMinutes` ∈ `[0, 60]`
- `CheckOutAlertLeadMinutes` ∈ `[15, 180]`
- Nếu `AllowLateCheckOut == true`:
  - `LatestAllowedCheckOutTime > StandardCheckOutTime` và `LatestAllowedCheckOutTime <= 23:59`
  - Có ít nhất 1 bậc phí; sau khi sắp xếp theo `FromTime`: `tier[0].FromTime == StandardCheckOutTime`, `tier[i].ToTime == tier[i+1].FromTime`, `tier[last].ToTime == LatestAllowedCheckOutTime`, mỗi bậc có `FromTime < ToTime`
  - `FeeType == Free` ⇒ `FeeValue == 0`; `PercentageOfLastNight` ⇒ `0 <= FeeValue <= 100`; `FixedPerRoom` ⇒ `FeeValue >= 0`
- Nếu `EarlyCheckOutPenaltyType == PercentageOfUnusedNights`: `0 <= EarlyCheckOutPenaltyValue <= 100`; ngược lại `EarlyCheckOutPenaltyValue == 0`.

### 2.2. `Booking` (`AppBookings` — mở rộng)

#### Nhóm Early Check-out & Manual Refund Tracking
| Column / Property | CLR Type | Constraints / Default | Mô tả |
|-------------------|----------|-----------------------|-------|
| `IsEarlyCheckOut` | `bool` | Default `false` | Cờ xác nhận đơn đã hoàn tất Trả phòng sớm. |
| `OriginalCheckOutDate` | `DateTime?` | Nullable | Ngày trả phòng dự kiến ban đầu trước khi rút ngắn. |
| `EarlyCheckOutReleasedNights` | `int` | Default `0` | Số đêm chưa sử dụng đã giải phóng về tồn kho. |
| `EarlyCheckOutPenaltyAmount` | `decimal` | `decimal(18,2)`, Default `0` | Phí phạt trả sớm thực tế áp dụng (hoặc tiền giữ lại với gói Non-Refundable). |
| `EarlyCheckOutOriginalPenaltyAmount` | `decimal` | `decimal(18,2)`, Default `0` | Phí phạt gốc trước khi miễn ngoại lệ (phục vụ đối soát). |
| `EarlyCheckOutPenaltyWaived` | `bool` | Default `false` | Cờ xác nhận phí phạt trả sớm đã được miễn ngoại lệ. |
| `EarlyCheckOutPenaltyWaivedReason` | `string?` | MaxLength `500` | Lý do miễn phạt ngoại lệ. |
| `EarlyCheckOutPenaltyWaivedByUserId` | `Guid?` | Nullable | ID người phê duyệt miễn phạt. |
| `EarlyCheckOutPenaltyWaivedByUserName` | `string?` | MaxLength `256` | Tên người phê duyệt miễn phạt. |
| `EarlyCheckOutApprovalTicketId` | `Guid?` | Nullable | Liên kết phiếu `OperationalApprovalTicket (EarlyCheckOut)` đã duyệt (nếu miễn qua phiếu). |
| `EarlyCheckOutRefundDueAmount` | `decimal` | `decimal(18,2)`, Default `0` | Số tiền cần hoàn cho khách (`max(0, TotalPaidAmount - NewTotalAmount)`). |
| `EarlyCheckOutRefundStatus` | `BookingRefundStatus` | Default `None (0)` | `None` / `PendingRefund` / `Refunded` (Q1). |
| `EarlyCheckOutRefundedAt` | `DateTime?` | Nullable | Thời điểm xác nhận đã hoàn tiền thủ công. |
| `EarlyCheckOutRefundedByUserId` | `Guid?` | Nullable | ID nhân viên xác nhận hoàn tiền. |
| `EarlyCheckOutRefundedByUserName` | `string?` | MaxLength `256` | Tên nhân viên xác nhận hoàn tiền. |
| `EarlyCheckOutRefundMethod` | `string?` | MaxLength `128` | Phương thức hoàn tiền (Tiền mặt / Chuyển khoản...). |
| `EarlyCheckOutRefundNotes` | `string?` | MaxLength `500` | Ghi chú đối soát hoàn tiền. |

#### Nhóm Late Check-out
| Column / Property | CLR Type | Constraints / Default | Mô tả |
|-------------------|----------|-----------------------|-------|
| `IsLateCheckOut` | `bool` | Default `false` | Cờ xác nhận đơn có đăng ký hoặc thực hiện Trả phòng muộn. |
| `ApprovedLateCheckOutTime` | `TimeSpan?` | Nullable | Mốc giờ trả phòng muộn đã được duyệt trước (trong ngày `CheckOutDate`). |
| `LateCheckOutMinutes` | `int` | Default `0` | Số phút trả muộn so với `StandardCheckOutTime` (khi đăng ký hoặc khi hoàn tất thực tế). |
| `LateCheckOutFee` | `decimal` | `decimal(18,2)`, Default `0` | Tổng phụ thu trả muộn thực tế đã cộng vào `TotalAmount`. |
| `LateCheckOutOriginalFee` | `decimal` | `decimal(18,2)`, Default `0` | Phụ thu gốc trước khi miễn ngoại lệ. |
| `LateCheckOutWaived` | `bool` | Default `false` | Cờ xác nhận phụ thu trả muộn được miễn ngoại lệ. |
| `LateCheckOutWaivedReason` | `string?` | MaxLength `500` | Lý do miễn phụ thu trả muộn. |
| `LateCheckOutWaivedByUserId` | `Guid?` | Nullable | ID người phê duyệt miễn phụ thu. |
| `LateCheckOutWaivedByUserName` | `string?` | MaxLength `256` | Tên người phê duyệt miễn phụ thu. |
| `LateCheckOutApprovalTicketId` | `Guid?` | Nullable | Liên kết phiếu `OperationalApprovalTicket (LateCheckOut)` đã duyệt (nếu miễn qua phiếu). |

---

## 3. State Transitions & Financial Invariants

### 3.1. Early Check-out State Transition
```
Booking (CheckedIn, HotelToday < CheckOutDate)
  ──[Confirm Early Check-out under StayInventoryLock]──►
    Booking.BookingStatus = Completed
    Booking.ActualCheckOutTime = utcNow
    Booking.OriginalCheckOutDate = oldCheckOutDate
    Booking.CheckOutDate = hotelToday (if hotelToday > CheckInDate else CheckInDate)
    Booking.IsEarlyCheckOut = true
    Booking.TotalAmount = StayedNightsAmount + AppliedEarlyCheckOutPenalty + EarlyCheckInFee
    if TotalPaidAmount > Booking.TotalAmount:
        Booking.EarlyCheckOutRefundDueAmount = TotalPaidAmount - Booking.TotalAmount
        Booking.EarlyCheckOutRefundStatus = PendingRefund
        Booking.PaymentStatus = Paid
    else:
        Recalculate PaymentStatus (Paid / PartiallyPaid / Unpaid)
    All active RoomAssignments: ToDate = Booking.CheckOutDate, PlannedCheckOutDateTime = hotelNow
    All assigned Rooms: OccupancyStatus = Vacant, HousekeepingStatus = Dirty
    Insert StayOperationAuditLog (EarlyCheckOut / EarlyCheckOutPenaltyWaived)
```

### 3.2. Late Check-out Registration & Cancellation Transition
```
Booking (CheckedIn)
  ──[Approve Late Check-out (no conflicts) under StayInventoryLock]──►
    Booking.IsLateCheckOut = true
    Booking.ApprovedLateCheckOutTime = requestedTime
    feeDelta = newEffectiveFee - oldLateCheckOutFee
    Booking.LateCheckOutFee += feeDelta
    Booking.TotalAmount += feeDelta (NO PaymentTransaction created)
    Recalculate PaymentStatus (e.g. Paid -> PartiallyPaid)
    All active RoomAssignments: PlannedCheckOutDateTime = Booking.CheckOutDate.Date + requestedTime
    Insert StayOperationAuditLog (LateCheckOutApproved / LateCheckOutFeeWaived)

Booking (CheckedIn, ApprovedLateCheckOutTime != null, hotelNow <= StandardCheckOutDateTime + Grace)
  ──[Cancel Late Check-out under StayInventoryLock]──►
    Booking.TotalAmount -= Booking.LateCheckOutFee
    Reset LateCheckOut fields (IsLateCheckOut = false, ApprovedLateCheckOutTime = null, LateCheckOutFee = 0, ...)
    Recalculate PaymentStatus
    All active RoomAssignments: PlannedCheckOutDateTime = Booking.CheckOutDate.Date + Hotel.StandardCheckOutTime
    Insert StayOperationAuditLog (LateCheckOutCancelled)
```

### 3.3. Manual Refund Confirmation Transition (Q1)
```
Booking (Completed, EarlyCheckOutRefundStatus == PendingRefund, EarlyCheckOutRefundDueAmount > 0)
  ──[Confirm Manual Refund]──►
    Booking.EarlyCheckOutRefundStatus = Refunded
    Booking.EarlyCheckOutRefundedAt = utcNow
    Booking.EarlyCheckOutRefundedByUserId / UserName = CurrentUser
    Booking.EarlyCheckOutRefundMethod / Notes = input
    Insert StayOperationAuditLog (EarlyCheckOutRefundConfirmed)
```

---

## 4. Migration & Backfill Strategy

- Tạo EF Core Migration: `Add_Early_Late_CheckOut_Policy_And_Booking_Fields`.
- Trong migration `Up()`:
  - Thêm các cột mới cho `AppHotels` và `AppBookings` với giá trị mặc định an toàn.
  - Thực thi SQL backfill điền `LateCheckOutTiersJson` mặc định 3 bậc (`StandardCheckOutTime–15:00: 30%`, `15:00–18:00: 50%`, `18:00–21:00: 100%`; fallback an toàn cho cơ sở có `StandardCheckOutTime >= 15:00`) cho tất cả bản ghi `AppHotels` hiện hữu có `LateCheckOutTiersJson IS NULL`.
- Áp dụng migration qua `BookingHotel.DbMigrator` (tuân thủ Hiến pháp III).
