# Mô hình Dữ liệu (Data Model): Kiểm Soát Giờ Nhận Phòng Tiêu Chuẩn & Early Check-in (RM-019)

**Feature Branch:** `019-early-checkin-time-policy`  
**Ngày tạo:** 2026-11-30  
**Tham chiếu:** [spec.md](./spec.md) · [research.md](./research.md)

---

## 1. Các Enum Mới & Mở rộng (`BookingHotel.Domain.Shared`)

### 1.1. `EarlyCheckInFeeType` (Mới — `BookingHotel.Hotels` hoặc `BookingHotel.Bookings`)
```text
Free                   = 0   // Miễn phí nhận sớm (FeeValue bắt buộc = 0)
PercentageOfFirstNight = 1   // Tính theo % đơn giá đêm đầu tiên (0 <= FeeValue <= 100)
FixedPerRoom           = 2   // Số tiền cố định VNĐ mỗi phòng (FeeValue >= 0)
```

### 1.2. `FrontdeskCheckInMode` (Mới — `BookingHotel.Bookings`)
```text
Standard     = 0   // Nhận phòng theo giờ tiêu chuẩn (hoặc ngày thứ 2+ của kỳ lưu trú)
EarlyCheckIn = 1   // Nhận phòng sớm trong cùng ngày CheckInDate trước StandardCheckInTime
```

### 1.3. `EarlyCheckInBlockReason` (Mới — `BookingHotel.Bookings`)
```text
None                      = 0  // Không bị chặn bởi chính sách giờ
BeforeArrivalDate         = 1  // Chưa đến ngày nhận phòng (HotelToday < CheckInDate)
AfterCheckOutDate         = 2  // Đã quá/đúng ngày trả phòng (HotelToday >= CheckOutDate)
InvalidBookingStatus      = 3  // Booking không ở trạng thái Confirmed
PolicyDisabled            = 4  // Khách sạn tắt AllowEarlyCheckIn
BeforeEarliestAllowedTime = 5  // Thời điểm hiện tại sớm hơn EarliestAllowedCheckInTime (chặn cứng)
NoMatchingFeeTier         = 6  // Không tìm thấy bậc phí khớp (an toàn phòng ngừa)
InsufficientCleanRooms    = 7  // Không đủ RoomsCount phòng sạch & không xung đột
```

### 1.4. `CheckInRoomUnavailabilityReason` (Mới — `BookingHotel.Bookings`)
```text
None                    = 0  // Phòng sẵn sàng nhận ngay
RoomInactiveOrClosed    = 1  // Phòng ngừng hoạt động / bảo trì / ngừng phục vụ / bị chặn
RoomOccupied            = 2  // Phòng đang có khách (Occupied)
RoomNotClean            = 3  // Phòng đang Dirty hoặc Cleaning
RoomClosureOverlap      = 4  // Trùng lịch đóng phòng (RoomClosure Pending/Active)
SameDayBookingConflict  = 5  // Trùng lịch Booking khác còn hiệu lực (Confirmed/CheckedIn) cùng ngày / trong kỳ lưu trú
RoomTypeMismatch        = 6  // Không đúng hạng phòng của Booking
```

### 1.5. `StayOperationAuditActionType` (Mở rộng — `src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`)
```text
PreviewExtendStay              = 1
ConfirmExtendStay              = 2
SelectAlternativeRatePlan      = 3
CheckoutWithOutstandingBalance = 4
AssignRooms                    = 5
ReassignRoom                   = 6
EarlyCheckIn                   = 7  // [MỚI RM-019] Hoàn tất Early Check-in (miễn phí theo bậc hoặc có phụ thu)
EarlyCheckInFeeWaived          = 8  // [MỚI RM-019] Hoàn tất Early Check-in có miễn phụ thu ngoại lệ (trực tiếp hoặc qua phiếu duyệt)
```

---

## 2. Mở rộng Thực thể `Hotel` (`AppHotels`)

| Cột / Thuộc tính | Kiểu C# | Kiểu SQL Server | Bắt buộc | Mặc định | Mô tả & Ràng buộc |
|---|---|---|---|---|---|
| `AllowEarlyCheckIn` | `bool` | `bit` | Có | `true` | Bật/tắt chính sách nhận phòng sớm cùng ngày cấp cơ sở |
| `EarliestAllowedCheckInTime` | `TimeSpan` | `time` | Có | `06:00:00` | Mốc giờ sớm nhất được phép nhận phòng sớm (`< StandardCheckInTime` khi bật) |
| `EarlyCheckInTiersJson` | `string?` | `nvarchar(4000)` | Không | JSON 2 bậc chuẩn | Danh sách JSON các bậc `EarlyCheckInFeeTier` sắp xếp tăng dần theo `FromTime` |

### 2.1. Cấu trúc Value Object `EarlyCheckInFeeTier` (lưu trong `EarlyCheckInTiersJson`)

```json
[
  {
    "fromTime": "06:00",
    "toTime": "10:00",
    "feeType": 1,
    "feeValue": 50
  },
  {
    "fromTime": "10:00",
    "toTime": "14:00",
    "feeType": 1,
    "feeValue": 25
  }
]
```

### 2.2. Quy tắc Khởi tạo Mặc định & Backfill Migration (theo Session 2026-11-30 Q5)
- Với cơ sở có `StandardCheckInTime > 10:00` (mặc định `14:00`):
  - `AllowEarlyCheckIn = true`, `EarliestAllowedCheckInTime = 06:00`
  - Bậc 1: `06:00 → 10:00`, `PercentageOfFirstNight`, `50`
  - Bậc 2: `10:00 → StandardCheckInTime`, `PercentageOfFirstNight`, `25`
- Với cơ sở có `06:00 < StandardCheckInTime <= 10:00`:
  - `AllowEarlyCheckIn = true`, `EarliestAllowedCheckInTime = 06:00`
  - Bậc 1 duy nhất: `06:00 → StandardCheckInTime`, `PercentageOfFirstNight`, `25`
- Với cơ sở có `StandardCheckInTime <= 06:00`:
  - `AllowEarlyCheckIn = false`, `EarliestAllowedCheckInTime = 00:00`, `EarlyCheckInTiersJson = "[]"`
- EF Core Migration `Up()` chạy câu lệnh SQL `UPDATE AppHotels SET EarlyCheckInTiersJson = ... WHERE EarlyCheckInTiersJson IS NULL` tính động theo cột `StandardCheckInTime` của từng bản ghi hiện hữu (không hardcode giá trị tĩnh cho cơ sở có giờ nhận phòng khác `14:00`).

### 2.3. Quy tắc Kiểm tra Hợp lệ (`FR-004`)
Khi `AllowEarlyCheckIn == true`:
1. `EarliestAllowedCheckInTime >= TimeSpan.Zero && EarliestAllowedCheckInTime < StandardCheckInTime`.
2. Danh sách bậc có ít nhất `1` phần tử (`tiers.Count >= 1`, tối đa `12` bậc).
3. Sắp xếp tăng dần theo `FromTime`:
   - Mỗi bậc có `FromTime < ToTime`.
   - `tiers[0].FromTime == EarliestAllowedCheckInTime`.
   - Với mọi `i` từ `0` đến `tiers.Count - 2`: `tiers[i].ToTime == tiers[i + 1].FromTime` (liên tục tuyệt đối, không trùng lặp, không bỏ trống).
   - `tiers[tiers.Count - 1].ToTime == StandardCheckInTime`.
4. Kiểm tra `FeeType` & `FeeValue`:
   - `Free`: `FeeValue == 0`.
   - `PercentageOfFirstNight`: `0 <= FeeValue <= 100`.
   - `FixedPerRoom`: `FeeValue >= 0` và `FeeValue <= 100_000_000`.

---

## 3. Mở rộng Thực thể `Booking` (`AppBookings`)

| Cột / Thuộc tính | Kiểu C# | Kiểu SQL Server | Bắt buộc | Mặc định | Mô tả & Ràng buộc |
|---|---|---|---|---|---|
| `IsEarlyCheckIn` | `bool` | `bit` | Có | `false` | `true` nếu Booking hoàn tất Check-in trước `StandardCheckInTime` trong ngày `CheckInDate` |
| `EarlyCheckInMinutes` | `int` | `int` | Có | `0` | Số phút nhận sớm trước `StandardCheckInTime` (làm tròn lên theo phút, `>= 1` khi `IsEarlyCheckIn = true`) |
| `EarlyCheckInFee` | `decimal` | `decimal(18,2)` | Có | `0` | Phụ thu thực tế cộng vào `Booking.TotalAmount` (`0` nếu miễn phí theo bậc hoặc được miễn ngoại lệ) |
| `EarlyCheckInOriginalFee` | `decimal` | `decimal(18,2)` | Có | `0` | Phụ thu gốc theo biểu phí máy chủ tính trước khi miễn ngoại lệ (đối soát thất thoát/miễn phí) |
| `EarlyCheckInWaived` | `bool` | `bit` | Có | `false` | `true` nếu phụ thu gốc `> 0` nhưng đã được miễn ngoại lệ (trực tiếp hoặc qua phiếu duyệt) |
| `EarlyCheckInWaivedReason` | `string?` | `nvarchar(1000)` | Không | `null` | Lý do miễn phụ thu (`>= 5` ký tự khi `EarlyCheckInWaived = true`; KHÔNG lộ sang cổng Khách hàng) |
| `EarlyCheckInWaivedByUserId` | `Guid?` | `uniqueidentifier` | Không | `null` | `UserId` của Quản lý miễn trực tiếp hoặc `ReviewedByManagerId` từ phiếu đã duyệt |
| `EarlyCheckInWaivedByUserName` | `string?` | `nvarchar(256)` | Không | `null` | Tên hiển thị người duyệt miễn phí (KHÔNG lộ sang cổng Khách hàng) |
| `EarlyCheckInApprovalTicketId` | `Guid?` | `uniqueidentifier` | Không | `null` | Liên kết tới `AppOperationalApprovalTickets.Id` khi miễn qua luồng phiếu `OperationalApprovalTicket (EarlyCheckIn)` |

### 3.1. Index bổ sung trên `AppBookings`
- `IX_AppBookings_EarlyCheckInApprovalTicketId` (non-unique filtered index `WHERE [EarlyCheckInApprovalTicketId] IS NOT NULL`) hỗ trợ tra cứu đối soát giữa phiếu phê duyệt và Booking.

---

## 4. Tương tác với các Thực thể Hiện hữu

### 4.1. `RoomAssignment` (`AppRoomAssignments` — Tái sử dụng từ `RM-018`)
- Không thay đổi schema.
- Khi xác nhận **Early Check-in** lúc `hotelNow` (giờ địa phương của khách sạn):
  - Mọi `RoomAssignment` đang `IsActive = true` thuộc Booking được cập nhật `PlannedCheckInDateTime = hotelNow` trong cùng giao dịch nguyên tử (`FR-013`).
  - `PlannedCheckOutDateTime` giữ nguyên (`CheckOutDate + StandardCheckOutTime`).
  - Lịch phân bổ phòng (`FrontdeskRoomTimelineAppService`) tự động vẽ thanh Booking bắt đầu đúng `hotelNow` (`SC-005`).

### 4.2. `OperationalApprovalTicket` (`AppOperationalApprovalTickets` — Tái sử dụng sẵn có)
- Không thay đổi schema (đã có `BookingId`, `HotelId`, `TicketType = ApprovalTicketType.EarlyCheckIn`, `Status`, `Amount`, `Reason`, `ReviewedByManagerId`, `ReviewedByManagerName`, `ReviewedAt`, `RejectionReason`, và index `IX_AppOperationalApprovalTickets_BookingId`).
- Quy tắc khớp phiếu khi Preview & Confirm Early Check-in:
  - Truy vấn phiếu có `HotelId == booking.HotelId && BookingId == booking.Id && TicketType == ApprovalTicketType.EarlyCheckIn && Status != ApprovalTicketStatus.Cancelled`, sắp xếp mới nhất theo `CreationTime DESC`.
  - Phiếu có hiệu lực miễn phí khi `Status == ApprovalTicketStatus.Approved` (và nếu client truyền `ApprovalTicketId`, phải khớp đúng `ticket.Id`).
  - Trong `OperationalApprovalAppService.CreateAsync`: bổ sung xác thực quyền chi nhánh (`EnsureUserHasAccessToHotelAsync`), lý do tối thiểu 5 ký tự, và chặn tạo thêm phiếu `EarlyCheckIn` nếu Booking đó đang có phiếu `EarlyCheckIn` ở trạng thái `Pending` hoặc `Approved`.

### 4.3. `StayOperationAuditLog` (`AppStayOperationAuditLogs`)
- Không thay đổi schema; mở rộng `ActionType` với `EarlyCheckIn = 7` và `EarlyCheckInFeeWaived = 8`.
- Snapshot JSON chuẩn:
  - `BeforeValueJson`: `{ bookingStatus, totalAmount, paymentStatus, outstandingAmount, plannedCheckInDateTime, assignedRoomNumbers }`
  - `AfterValueJson`: `{ bookingStatus: "CheckedIn", hotelNow, earlyCheckInMinutes, matchedTier, originalFee, appliedFee, waived, approvalTicketId, waivedByUserName, totalAmount, totalPaidAmount, outstandingAmount, paymentStatus, assignedRoomNumbers }`
  - `Reason`: lý do miễn phí (khi `EarlyCheckInWaived = true`) hoặc `input.FrontdeskNotes` (nếu có).

### 4.4. `PaymentTransaction` (`AppPaymentTransactions`)
- **Bất biến tài chính (`BR-007` / `FR-011`):** Thao tác Early Check-in **tuyệt đối không** tạo bản ghi `PaymentTransaction`.
- Công thức đồng bộ tài chính:
  - `NewTotalAmount = OldTotalAmount + EffectiveEarlyCheckInFee`
  - `ExpectedPaymentAmount = NewTotalAmount`
  - `PaymentSummary = BookingPaymentDomainService.CalculatePaymentSummary(NewTotalAmount, ExistingBookingPaymentTransactions)`
  - `Booking.PaymentStatus = PaymentSummary.DerivedPaymentStatus`
  - Ví dụ:
    - Đơn `Paid` (`1.000.000 / 1.000.000`) + phí `300.000` → `TotalAmount = 1.300.000`, `OutstandingAmount = 300.000`, `PaymentStatus = PartiallyPaid`.
    - Đơn `Unpaid` (`0 / 1.000.000`) + phí `200.000` → `TotalAmount = 1.200.000`, `OutstandingAmount = 1.200.000`, `PaymentStatus = Unpaid`.

---

## 5. Sơ đồ Luồng Trạng thái & Tính phí (State & Fee Decision Flow)

```text
CheckIn / Preview Request (BookingId, HotelId, RoomIds?)
  │
  ├─► [1] Verify HotelAccess & BookingStatus == Confirmed
  ├─► [2] Convert Clock.Now -> hotelNow (Hotel.TimeZoneId)
  │     ├─ hotelNow.Date < CheckInDate  ──► BLOCK (FrontdeskCheckInBeforeArrivalDate)
  │     ├─ hotelNow.Date >= CheckOutDate ──► BLOCK (FrontdeskCheckInAfterCheckOutDate)
  │     ├─ hotelNow.Date > CheckInDate OR hotelNow.TimeOfDay >= StandardCheckInTime
  │     │     └──► Mode = Standard (Fee = 0, EarlyCheckInMinutes = 0)
  │     └─ hotelNow.Date == CheckInDate AND hotelNow.TimeOfDay < StandardCheckInTime
  │           └──► Mode = EarlyCheckIn
  │                 ├─ !AllowEarlyCheckIn ──► HARD BLOCK (PolicyDisabled)
  │                 ├─ hotelNowTime < EarliestAllowedCheckInTime ──► HARD BLOCK (BeforeEarliestAllowedTime)
  │                 └─ Match Tier [FromTime, ToTime)
  │                       ├─ Resolve FirstNightUnitPrice (Snapshot -> Avg -> RoomType.BasePrice)
  │                       ├─ FeePerRoom = RoundTo1000(rawPerRoom)
  │                       ├─ CalculatedFee = FeePerRoom * RoomsCount
  │                       ├─ Check OperationalApprovalTicket (EarlyCheckIn, BookingId)
  │                       │     ├─ Found Approved Ticket ──► Waived = true, EffectiveFee = 0
  │                       │     ├─ Direct Waive requested ──► Require ApproveException (else 403) + Reason >= 5 chars ──► Waived = true, EffectiveFee = 0
  │                       │     └─ Not Waived ──► EffectiveFee = CalculatedFee
  │                       │           ├─ Confirm only: verify ExpectedEarlyCheckInFee == CalculatedFee (else EarlyCheckInFeeChanged)
  │                       │           └─ Confirm only: if EffectiveFee > 0 require GuestAgreedToEarlyCheckInFee == true
  │                       └─ Evaluate Room Readiness (Active, Clean/Inspected, !Occupied, !Closure, !ActiveOtherBookingOverlap)
  │                             └─ Prev booking Completed (IsActive=false) + Room Clean/Inspected ──► ELIGIBLE IMMEDIATELY (BR-004)
  │
  └─► [3] Confirm Atomic UoW (under RoomType + Booking Lock):
        ├─ Update/Insert RoomAssignments (PlannedCheckInDateTime = hotelNow if EarlyCheckIn)
        ├─ Mark Rooms Occupied
        ├─ Update Booking (Status=CheckedIn, ActualCheckInTime, EarlyCheckIn*, TotalAmount, ExpectedPaymentAmount, PaymentStatus)
        ├─ Insert StayOperationAuditLog (EarlyCheckIn / EarlyCheckInFeeWaived)
        └─ Commit (0 PaymentTransaction created)
```
