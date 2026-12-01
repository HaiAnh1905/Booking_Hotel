# Hợp Đồng API (API Contracts): Gia Hạn Lưu Trú Tại Quầy Lễ Tân (RM-017)

**Feature Branch**: `017-frontdesk-extend-stay`  
**Ngày tạo**: 2026-11-27  
**Quy chuẩn**: RESTful JSON qua ABP Controllers (`BookingHotel.HttpApi`), mọi yêu cầu tài chính & chuyển trạng thái đều do Backend thẩm định (`Backend-Authoritative`).

---

## 1. Frontdesk Extend Stay APIs (`/api/app/frontdesk/reservations`)

### 1.1. Preview Gia Hạn Lưu Trú
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/extend-stay/preview`
- **Authorization**: `[Authorize(BookingHotelPermissions.Bookings.ExtendStay)]` + `CheckFrontdeskHotelAccessAsync(input.HotelId)`
- **Side Effects**: Không chỉnh sửa `Booking`, `RoomAssignment`, `PaymentTransaction` hoặc tồn kho; chỉ ghi 1 bản ghi `StayOperationAuditLog` (`PreviewExtendStay` hoặc `SelectAlternativeRatePlan` khi lễ tân chọn gói thay thế).

#### Request Body (`PreviewExtendStayInputDto`)
```json
{
  "hotelId": "4d5e8241-1111-2222-3333-444455556666",
  "newCheckOutDate": "2026-11-30",
  "selectedRatePlanId": null,
  "useStandardBaseRate": false
}
```
| Trường | Kiểu | Validation | Mô tả |
|---|---|---|---|
| `hotelId` | `Guid` | `[Required]` | ID khách sạn hiện tại |
| `newCheckOutDate` | `DateTime` | `[Required]` | Ngày Check-out mới (`> CurrentCheckOutDate`, tối đa `+30` đêm) |
| `selectedRatePlanId` | `Guid?` | Optional | ID Rate Plan thay thế khi gói gốc không khả dụng |
| `useStandardBaseRate` | `bool` | Optional (default `false`) | Chọn tường minh giá cơ bản hạng phòng (chỉ hợp lệ khi chi nhánh không còn gói Rate Plan nào khả dụng) |

#### Response Body (`PreviewExtendStayResultDto`)
```json
{
  "bookingId": "a1b2c3d4-...",
  "bookingCode": "BH-20261127-A1B2C3",
  "hotelTimeZoneId": "Asia/Ho_Chi_Minh",
  "currentCheckOutDate": "2026-11-28T00:00:00",
  "newCheckOutDate": "2026-11-30T00:00:00",
  "addedNights": 2,
  "roomsCount": 1,
  "roomTypeId": "rt-...",
  "roomTypeName": "Deluxe Double",
  "assignedRoomNumbers": ["201"],
  "canConfirm": false,
  "hasConflicts": true,
  "physicalRoomBookingConflicts": [
    {
      "roomId": "room-201",
      "roomNumber": "201",
      "conflictingBookingId": "bk-other",
      "conflictingBookingCode": "BH-20261128-XYZ123",
      "conflictingGuestName": "Trần Văn B",
      "conflictingBookingStatus": 2,
      "checkInDate": "2026-11-28T00:00:00",
      "checkOutDate": "2026-11-29T00:00:00",
      "conflictStartDate": "2026-11-28T00:00:00",
      "conflictEndDate": "2026-11-29T00:00:00"
    }
  ],
  "roomClosureConflicts": [],
  "physicalRoomUnavailableReasons": [],
  "inventoryShortageDays": [],
  "isOriginalRatePlanValid": true,
  "originalRatePlanIssueReason": 0,
  "requiresAlternativeRatePlanSelection": false,
  "appliedRatePlan": {
    "ratePlanId": "rp-...",
    "ratePlanCode": "STANDARD",
    "ratePlanName": "Gói Tiêu Chuẩn Linh Hoạt",
    "isStandardBaseRate": false,
    "isAlternative": false,
    "includesBreakfast": false,
    "isRefundable": true,
    "cancellationCutoffHours": 24,
    "paymentPolicy": 1
  },
  "alternativeRatePlans": [],
  "dailyPrices": [
    { "date": "2026-11-28T00:00:00", "unitPrice": 450000, "roomsCount": 1, "lineTotal": 450000 },
    { "date": "2026-11-29T00:00:00", "unitPrice": 550000, "roomsCount": 1, "lineTotal": 550000 }
  ],
  "subTotalAmount": 1000000,
  "applicableFees": 0,
  "applicableDiscounts": 0,
  "additionalAmount": 1000000,
  "currentTotalAmount": 900000,
  "projectedTotalAmount": 1900000,
  "totalPaidAmount": 900000,
  "currentOutstandingAmount": 0,
  "projectedOutstandingAmount": 1000000,
  "projectedPaymentStatus": 2
}
```

---

### 1.2. Xác Nhận Gia Hạn Lưu Trú
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/extend-stay`
- **Authorization**: `[Authorize(BookingHotelPermissions.Bookings.ExtendStay)]` + `CheckFrontdeskHotelAccessAsync(input.HotelId)`
- **Concurrency & Atomicity**: Khóa `(HotelId, RoomTypeId)` → Khóa `BookingId` → `UnitOfWork(requiresNew: true, isTransactional: true)` → Kiểm tra lại toàn bộ điều kiện trước khi cập nhật.

#### Request Body (`ConfirmExtendStayInputDto`)
```json
{
  "hotelId": "4d5e8241-1111-2222-3333-444455556666",
  "expectedCurrentCheckOutDate": "2026-11-28",
  "newCheckOutDate": "2026-11-30",
  "selectedRatePlanId": null,
  "useStandardBaseRate": false,
  "expectedAdditionalAmount": 1000000,
  "guestAgreedToNewCharges": true,
  "notes": "Khách gia hạn thêm 2 đêm công tác"
}
```
| Trường | Kiểu | Validation | Mô tả |
|---|---|---|---|
| `hotelId` | `Guid` | `[Required]` | ID khách sạn |
| `expectedCurrentCheckOutDate` | `DateTime` | `[Required]` | Chống gửi trùng / dữ liệu cũ |
| `newCheckOutDate` | `DateTime` | `[Required]` | Ngày Check-out mới |
| `selectedRatePlanId` | `Guid?` | Optional | Bắt buộc nếu gói gốc không khả dụng và không dùng Standard Base Rate |
| `useStandardBaseRate` | `bool` | Optional | Chỉ chấp nhận khi không còn Rate Plan active khả dụng |
| `expectedAdditionalAmount` | `decimal` | `[Range(0, double.MaxValue)]` | Đối chiếu với giá Backend tính lại (không dùng làm giá lưu trữ!) |
| `guestAgreedToNewCharges` | `bool` | Phải bằng `true` | Xác nhận khách đã đồng ý chi phí phát sinh (`US2 AC-001`) |
| `notes` | `string?` | `[StringLength(1000)]` | Ghi chú gia hạn |

#### Response Body
- Trả về `FrontdeskReservationDetailDto` đã cập nhật đầy đủ (`CheckOutDate`, `TotalAmount`, `ExpectedPaymentAmount`, `TotalPaidAmount`, `OutstandingAmount`, `PaymentStatus`, `StayExtensions`).

#### Mã Lỗi Nghiệp Vụ (Error Codes)
| Error Code | HTTP | Khi nào phát sinh |
|---|---|---|
| `BookingHotel:ExtendStayBookingNotCheckedIn` | 403/400 | Booking không ở trạng thái `CheckedIn` |
| `BookingHotel:ExtendStayNoActiveRoomAssignment` | 403/400 | Booking không có `RoomAssignment` đang hoạt động |
| `BookingHotel:ExtendStayInvalidDateRange` | 403/400 | `NewCheckOutDate <= CurrentCheckOutDate` |
| `BookingHotel:ExtendStayMaxNightsExceeded` | 403/400 | `AddedNights > 30` |
| `BookingHotel:ExtendStayStaleBookingState` | 409/403 | `ExpectedCurrentCheckOutDate` không khớp (đã bị gia hạn ở phiên khác) |
| `BookingHotel:ExtendStayConflictsDetected` | 409/403 | Còn xung đột phòng vật lý, Room Closure hoặc thiếu tồn kho RoomType |
| `BookingHotel:ExtendStayRatePlanRequired` | 403/400 | Rate Plan gốc không còn hiệu lực mà chưa chọn Rate Plan thay thế hợp lệ |
| `BookingHotel:ExtendStayPriceChanged` | 409/403 | Giá Backend tính lại khác `ExpectedAdditionalAmount` (bắt buộc Preview lại) |
| `BookingHotel:ExtendStayGuestAgreementRequired` | 403/400 | `GuestAgreedToNewCharges == false` |

---

### 1.3. Lấy Lịch Sử Gia Hạn Của Một Booking
- **Endpoint**: `GET /api/app/frontdesk/reservations/{id}/extensions?hotelId={hotelId}`
- **Authorization**: `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckFrontdeskHotelAccessAsync(hotelId)`
- **Response**: `List<BookingStayExtensionDto>` (sắp xếp giảm dần theo `CreationTime`).

---

## 2. Mở Rộng API Thanh Toán Bổ Sung & Check-out Công Nợ

### 2.1. Ghi Nhận Thanh Toán Bổ Sung Tại Quầy (`Q1`)
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/mark-paid` *(cập nhật từ RM-016)*
- **Request Body (`MarkFrontdeskBookingPaidDto`)**:
```json
{
  "hotelId": "4d5e8241-1111-2222-3333-444455556666",
  "method": 3,
  "amount": 500000,
  "referenceCode": "POS-20261127-01",
  "notes": "Khách thanh toán trước 500k phần gia hạn"
}
```
- **Quy tắc mới**:
  - `amount`: tùy chọn (`decimal?`). Nếu `null` → mặc định thu trọn `OutstandingAmount`. Nếu có giá trị → kiểm tra `amount > 0` và `amount <= OutstandingAmount` (vượt quá ném `BookingHotel:PaymentAmountExceedsOutstanding`).
  - Cho phép trên `PendingPayment`, `Confirmed`, `CheckedIn`, và **`Completed`** (nếu `OutstandingAmount > 0`).
  - Tính lại `TotalPaidAmount`, `OutstandingAmount` và `PaymentStatus` (`Unpaid` / `PartiallyPaid` / `Paid`) thuần từ `AppPaymentTransactions`.

### 2.2. Check-out Có Kiểm Soát Công Nợ (`US5`, `FR-013`, `FR-014`)
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/check-out` *(cập nhật)*
- **Request Body (`FrontdeskCheckOutDto`)**:
```json
{
  "hotelId": "4d5e8241-1111-2222-3333-444455556666",
  "frontdeskNotes": "Khách bàn giao chìa khóa đầy đủ",
  "allowWithOutstandingBalance": true,
  "outstandingBalanceReason": "Công ty ABC cam kết chuyển khoản thanh toán sau trong 3 ngày"
}
```
- **Mã Lỗi Mới**:
  - `BookingHotel:CheckoutOutstandingBalanceForbidden`: Còn công nợ nhưng tài khoản không có quyền `BookingHotel.Bookings.AllowCheckoutWithOutstandingBalance`.
  - `BookingHotel:CheckoutOutstandingBalanceConfirmationRequired`: Có quyền ngoại lệ nhưng chưa xác nhận `allowWithOutstandingBalance = true`.
  - `BookingHotel:CheckoutOutstandingReasonRequired`: Lý do ngoại lệ trống hoặc `< 5` ký tự.

---

## 3. Mở Rộng DTO & API Quản Lý (`ManagerBookingController`) (`Q5`)

### 3.1. Cập nhật `ManagerBookingDto`
Bổ sung các trường công nợ, lịch sử gia hạn và audit log:
- `TotalPaidAmount` (`decimal`)
- `OutstandingAmount` (`decimal`)
- `OutstandingCheckoutReason` (`string?`), `OutstandingCheckoutApprovedByUserName` (`string?`), `OutstandingCheckoutTime` (`DateTime?`), `OutstandingAmountAtCheckout` (`decimal?`)
- `StayExtensions` (`List<BookingStayExtensionDto>`) *(trả đầy đủ ở `GetAsync`)*
- `StayAuditLogs` (`List<StayOperationAuditLogDto>`) *(trả đầy đủ ở `GetAsync`)*

### 3.2. API Tra Cứu Nhật Ký Kiểm Toán Lưu Trú Theo Khách Sạn (`FR-020`, `Q5`)
- **Endpoint**: `GET /api/app/manager/bookings/stay-audit-logs`
- **Authorization**: `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckHotelManagerAccessAsync(input.HotelId)`
- **Query Parameters (`GetStayOperationAuditLogsInputDto`)**:
  - `hotelId` (`Guid`, required)
  - `bookingId` (`Guid?`, optional)
  - `actionType` (`StayOperationAuditActionType?`, optional)
  - `fromDate` (`DateTime?`, optional)
  - `toDate` (`DateTime?`, optional)
  - `keyword` (`string?`, optional — lọc theo `BookingCode` hoặc `ActorUserName`)
  - `skipCount`, `maxResultCount` (phân trang ABP)
- **Response**: `PagedResultDto<StayOperationAuditLogDto>`

---

## 4. Mở Rộng Customer Portal APIs (`US4 AC-005`, `Q3`)

### 4.1. `CustomerBookingSummaryDto` & `CustomerBookingDetailDto`
- Bổ sung `TotalPaidAmount` (`decimal`), `OutstandingAmount` (`decimal`), và `StayExtensions` (`List<CustomerBookingStayExtensionDto>` trên Detail DTO).
- `CanPayOnline` (tính ở Backend hoặc suy từ `OutstandingAmount > 0` và `BookingStatus in [PendingPayment, Confirmed, CheckedIn, Completed]`).

### 4.2. `POST /api/app/booking-payments/initiate` (`BookingPaymentController`)
- Mở rộng điều kiện trạng thái: cho phép `PendingPayment`, `Confirmed`, **`CheckedIn`**, và **`Completed`** khi `OutstandingAmount > 0`.
- Số tiền khởi tạo giao dịch luôn được Backend tính lại trực tiếp từ `AppPaymentTransactions` bên trong `BookingLock`.
